#nullable enable annotations
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NetworkDebugWorkbench;

public sealed class MainWindow : Window
{
    private const int MaximumTcpFrameLength = NetworkProtocolRules.MaximumTcpFrameLength;
    private const int MaximumUdpDatagramLength = NetworkProtocolRules.MaximumUdpDatagramLength;
    private const int DefaultPort = 19095;
    private readonly TextBox _addressInput = new() { Text = "127.0.0.1", MinWidth = 160 };
    private readonly TextBox _portInput = new() { Text = DefaultPort.ToString(), Width = 82 };
    private readonly TextBox _timeoutInput = new() { Text = "3000", Width = 82 };
    private readonly ComboBox _protocolInput = new() { MinWidth = 115 };
    private readonly ComboBox _formatInput = new() { MinWidth = 105 };
    private readonly TextBox _payloadInput = new() { AcceptsReturn = true, MinHeight = 76, Text = "Hello from EplStudio C#" };
    private readonly TextBox _logOutput = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        FontFamily = new FontFamily("Consolas"),
    };
    private readonly TextBlock _status = new() { Text = "本机回环默认安全；启动回显服务后即可测试。", TextWrapping = TextWrapping.Wrap };
    private readonly Button _serverButton = new() { Content = "启动本机回显服务", MinWidth = 150, Padding = new Thickness(10, 6, 10, 6) };
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _serverTask;
    private CancellationTokenSource? _serverCancellation;
    private SavedSession? _lastSession;

    public MainWindow()
    {
        Title = "C# NuGet 网络调试工作台 - EplStudio";
        Width = 900;
        Height = 680;
        MinWidth = 760;
        MinHeight = 570;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _protocolInput.Items.Add("TCP（长度前缀）");
        _protocolInput.Items.Add("UDP（单数据报）");
        _protocolInput.SelectedIndex = 0;
        _formatInput.Items.Add("文本（UTF-8）");
        _formatInput.Items.Add("HEX（原始字节）");
        _formatInput.SelectedIndex = 0;
        _serverButton.Click += ToggleLocalServer;
        Closed += OnWindowClosed;

        var layout = new Grid { Margin = new Thickness(20) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var heading = new StackPanel();
        heading.Children.Add(new TextBlock { Text = "C# NuGet 网络调试工作台", FontSize = 24, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock
        {
            Text = "System.IO.Pipelines · TCP 分帧 · UDP 数据报 · 文本 / HEX",
            Margin = new Thickness(0, 5, 0, 0),
            Foreground = new SolidColorBrush(Color.FromRgb(86, 98, 115)),
        });
        layout.Children.Add(heading);

        var connectionSettings = new WrapPanel { Margin = new Thickness(0, 20, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        AddField(connectionSettings, "目标 IPv4", _addressInput);
        AddField(connectionSettings, "端口", _portInput);
        AddField(connectionSettings, "超时 ms", _timeoutInput);
        AddField(connectionSettings, "传输", _protocolInput);
        AddField(connectionSettings, "格式", _formatInput);
        Grid.SetRow(connectionSettings, 1);
        layout.Children.Add(connectionSettings);

        var payloadLabel = new TextBlock { Text = "发送载荷", Margin = new Thickness(0, 16, 0, 6), FontWeight = FontWeights.SemiBold };
        Grid.SetRow(payloadLabel, 2);
        layout.Children.Add(payloadLabel);
        _payloadInput.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _payloadInput.FontFamily = new FontFamily("Consolas");
        _payloadInput.Padding = new Thickness(8);
        Grid.SetRow(_payloadInput, 3);
        layout.Children.Add(_payloadInput);

        var actions = new WrapPanel { Margin = new Thickness(0, 14, 0, 10) };
        AddAction(actions, _serverButton);
        AddAction(actions, CreateButton("发送", SendCurrentAsync));
        AddAction(actions, CreateButton("保存会话", SaveSessionAsync));
        AddAction(actions, CreateButton("重放上次发送", ReplayLastAsync));
        Grid.SetRow(actions, 4);
        layout.Children.Add(actions);

        var logLabel = new TextBlock { Text = "时间戳日志", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 6) };
        Grid.SetRow(logLabel, 5);
        layout.Children.Add(logLabel);
        _logOutput.Padding = new Thickness(8);
        Grid.SetRow(_logOutput, 6);
        layout.Children.Add(_logOutput);

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_status, Dock.Bottom);
        _status.Margin = new Thickness(20, 0, 20, 14);
        _status.Foreground = new SolidColorBrush(Color.FromRgb(52, 89, 134));
        root.Children.Add(_status);
        root.Children.Add(layout);
        Content = root;
        AppendLog("提示：默认仅连接 127.0.0.1；服务端只绑定 loopback。不要输入未经授权的目标或敏感载荷。");
    }

    private static void AddField(Panel panel, string label, Control control)
    {
        var field = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 14, 6) };
        field.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4), FontWeight = FontWeights.SemiBold });
        field.Children.Add(control);
        panel.Children.Add(field);
    }

    private static Button CreateButton(string label, Func<Task> action)
    {
        var button = new Button { Content = label, MinWidth = 112, Padding = new Thickness(10, 6, 10, 6) };
        button.Click += async (_, _) => await action();
        return button;
    }

    private void AddAction(WrapPanel panel, Button button)
    {
        button.Margin = new Thickness(0, 0, 8, 0);
        panel.Children.Add(button);
    }

    private async void ToggleLocalServer(object sender, RoutedEventArgs e)
    {
        if (_serverCancellation is not null)
        {
            await StopLocalServerAsync();
            return;
        }

        _serverCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _serverButton.Content = "停止本机回显服务";
        _serverTask = RunLocalEchoServiceAsync(_serverCancellation);
        await Task.Yield();
    }

    private async Task RunLocalEchoServiceAsync(CancellationTokenSource serverCancellation)
    {
        CancellationToken cancellationToken = serverCancellation.Token;
        TcpListener? tcpListener = null;
        UdpClient? udpListener = null;
        try
        {
            tcpListener = new TcpListener(IPAddress.Loopback, DefaultPort);
            udpListener = new UdpClient(new IPEndPoint(IPAddress.Loopback, DefaultPort));
            tcpListener.Start();
            SetStatus($"本机 TCP/UDP 回显服务只监听 127.0.0.1:{DefaultPort}。");
            AppendLog($"启动本机回显服务：TCP/UDP 127.0.0.1:{DefaultPort}");
            Task tcpTask = RunTcpEchoLoopAsync(tcpListener, cancellationToken);
            Task udpTask = RunUdpEchoLoopAsync(udpListener, cancellationToken);
            await Task.WhenAll(tcpTask, udpTask);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (SocketException ex) when (cancellationToken.IsCancellationRequested)
        {
            AppendLog($"本机服务已停止：{ex.Message}");
        }
        catch (Exception ex)
        {
            AppendLog($"本机回显服务错误：{ex.Message}");
            SetStatus($"本机服务错误：{ex.Message}");
        }
        finally
        {
            tcpListener?.Stop();
            udpListener?.Dispose();
            await Dispatcher.InvokeAsync(() =>
            {
                _serverButton.Content = "启动本机回显服务";
                if (ReferenceEquals(_serverCancellation, serverCancellation))
                {
                    _serverCancellation.Dispose();
                    _serverCancellation = null;
                }
                _serverTask = null;
            });
        }
    }

    private async Task RunTcpEchoLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken);
            await using NetworkStream stream = client.GetStream();
            var reader = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));
            var writer = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));
            try
            {
                while (true)
                {
                    byte[]? frame = await ReadFrameAsync(reader, cancellationToken);
                    if (frame is null) break;
                    await WriteFrameAsync(writer, frame, cancellationToken);
                }
            }
            finally
            {
                await reader.CompleteAsync();
                await writer.CompleteAsync();
            }
        }
    }

    private static async Task RunUdpEchoLoopAsync(UdpClient listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            UdpReceiveResult received = await listener.ReceiveAsync(cancellationToken);
            await listener.SendAsync(received.Buffer, received.RemoteEndPoint, cancellationToken);
        }
    }

    private async Task SendCurrentAsync()
    {
        try
        {
            SavedSession session = ReadCurrentSession();
            _lastSession = session;
            await SendAsync(session, _lifetime.Token);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or SocketException or IOException or OperationCanceledException or InvalidOperationException)
        {
            SetStatus($"发送失败：{ex.Message}");
            AppendLog($"发送失败：{ex.Message}");
        }
    }

    private async Task ReplayLastAsync()
    {
        SavedSession? session = _lastSession ?? LoadSavedSession();
        if (session is null)
        {
            SetStatus("没有可重放的会话。先发送并保存一条记录。");
            return;
        }

        string summary = $"{session.Protocol} → {session.Address}:{session.Port}，{session.Format}，{session.Payload.Length} 个载荷字符";
        if (MessageBox.Show(this, $"重放会再次发送真实网络流量：\n{summary}\n\n确认目标已获授权？", "确认网络重放", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            AppendLog("已取消会话重放。");
            return;
        }

        try
        {
            _lastSession = session;
            await SendAsync(session, _lifetime.Token);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or SocketException or IOException or OperationCanceledException or InvalidOperationException)
        {
            SetStatus($"重放失败：{ex.Message}");
            AppendLog($"重放失败：{ex.Message}");
        }
    }

    private SavedSession ReadCurrentSession()
    {
        if (!int.TryParse(_portInput.Text, out int port) || port is < 1 or > 65535)
            throw new ArgumentException("端口必须在 1 到 65535 之间。");
        if (!int.TryParse(_timeoutInput.Text, out int timeout) || timeout is < 100 or > 120_000)
            throw new ArgumentException("超时必须在 100 到 120000 毫秒之间。");
        if (!IPAddress.TryParse(_addressInput.Text.Trim(), out IPAddress? address) || address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("请输入有效的 IPv4 地址；本案例不接受主机名或 IPv6 地址。");

        string protocol = _protocolInput.SelectedIndex == 1 ? "UDP" : "TCP";
        string format = _formatInput.SelectedIndex == 1 ? "HEX" : "TEXT";
        string payload = _payloadInput.Text;
        byte[] bytes = EncodePayload(payload, format);
        int maximumLength = protocol == "TCP" ? MaximumTcpFrameLength : MaximumUdpDatagramLength;
        if (bytes.Length > maximumLength)
            throw new ArgumentException($"{protocol} 载荷超过本案例上限 {maximumLength} 字节。");
        return new SavedSession(protocol, address.ToString(), port, timeout, format, payload);
    }

    private async Task SendAsync(SavedSession session, CancellationToken lifetimeToken)
    {
        byte[] payload = ValidateAndEncodeSession(session);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
        timeout.CancelAfter(session.TimeoutMs);
        var endpoint = new IPEndPoint(IPAddress.Parse(session.Address), session.Port);
        string outgoing = FormatBytes(payload);
        AppendLog($"TX {session.Protocol} {endpoint} {session.Format} {outgoing}");
        SetStatus($"正在向 {endpoint} 发送 {payload.Length} 字节…");

        byte[] response;
        if (session.Protocol == "TCP")
        {
            using var client = new TcpClient(AddressFamily.InterNetwork);
            await client.ConnectAsync(endpoint.Address, endpoint.Port, timeout.Token);
            await using NetworkStream stream = client.GetStream();
            var writer = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));
            var reader = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));
            try
            {
                await WriteFrameAsync(writer, payload, timeout.Token);
                response = await ReadFrameAsync(reader, timeout.Token)
                    ?? throw new EndOfStreamException("TCP 对端关闭连接，未返回完整帧。");
            }
            finally
            {
                await writer.CompleteAsync();
                await reader.CompleteAsync();
            }
        }
        else
        {
            using var client = new UdpClient(AddressFamily.InterNetwork);
            client.Connect(endpoint);
            await client.SendAsync(payload, timeout.Token);
            UdpReceiveResult received = await client.ReceiveAsync(timeout.Token);
            response = received.Buffer;
        }

        string incoming = FormatBytes(response);
        string decoded = session.Format == "TEXT" ? Encoding.UTF8.GetString(response) : "HEX";
        AppendLog($"RX {session.Protocol} {session.Format} {incoming}");
        if (session.Format == "TEXT") AppendLog($"解码文本：{decoded}");
        SetStatus($"收发完成：发送 {payload.Length} 字节，接收 {response.Length} 字节。");
    }

    private static async Task WriteFrameAsync(PipeWriter writer, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        if (payload.Length > MaximumTcpFrameLength)
            throw new InvalidDataException($"TCP 帧超过 {MaximumTcpFrameLength} 字节上限。");
        Memory<byte> frame = writer.GetMemory(sizeof(int) + payload.Length);
        NetworkProtocolRules.BuildFrameHeader(payload.Length).CopyTo(frame.Span[..sizeof(int)]);
        payload.Span.CopyTo(frame.Span[sizeof(int)..]);
        writer.Advance(sizeof(int) + payload.Length);
        FlushResult result = await writer.FlushAsync(cancellationToken);
        if (result.IsCanceled) throw new OperationCanceledException(cancellationToken);
        if (result.IsCompleted) throw new EndOfStreamException("TCP 写入端已关闭。");
    }

    private static async Task<byte[]?> ReadFrameAsync(PipeReader reader, CancellationToken cancellationToken)
    {
        while (true)
        {
            ReadResult result = await reader.ReadAsync(cancellationToken);
            ReadOnlySequence<byte> buffer = result.Buffer;
            if (buffer.Length >= sizeof(int))
            {
                byte[] header = buffer.Slice(0, sizeof(int)).ToArray();
                int frameLength;
                try
                {
                    frameLength = NetworkProtocolRules.ParseFrameLength(header);
                }
                catch (InvalidDataException)
                {
                    reader.AdvanceTo(buffer.End);
                    throw;
                }
                long requiredLength = sizeof(int) + (long)frameLength;
                if (buffer.Length >= requiredLength)
                {
                    byte[] payload = buffer.Slice(sizeof(int), frameLength).ToArray();
                    SequencePosition consumed = buffer.GetPosition(requiredLength);
                    reader.AdvanceTo(consumed);
                    return payload;
                }
            }

            if (result.IsCompleted)
            {
                reader.AdvanceTo(buffer.End);
                if (buffer.IsEmpty) return null;
                throw new EndOfStreamException("TCP 对端关闭时只收到不完整帧。");
            }
            reader.AdvanceTo(buffer.Start, buffer.End);
        }
    }

    private static byte[] EncodePayload(string payload, string format) =>
        NetworkProtocolRules.EncodePayload(payload, format);

    private static byte[] ValidateAndEncodeSession(SavedSession session)
    {
        NetworkProtocolRules.ValidateSession(
            session.Protocol, session.Address, session.Port, session.TimeoutMs, session.Format, session.Payload);
        return EncodePayload(session.Payload, session.Format);
    }

    private static string FormatBytes(byte[] bytes) => NetworkProtocolRules.FormatBytes(bytes);

    private Task SaveSessionAsync()
    {
        try
        {
            SavedSession session = _lastSession ?? ReadCurrentSession();
            string path = GetSessionPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            _lastSession = session;
            SetStatus($"会话已保存：{path}");
            AppendLog($"已保存最近一次会话配置：{path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidOperationException)
        {
            SetStatus($"保存会话失败：{ex.Message}");
            AppendLog($"保存会话失败：{ex.Message}");
        }
        return Task.CompletedTask;
    }

    private SavedSession? LoadSavedSession()
    {
        string path = GetSessionPath();
        if (!File.Exists(path)) return null;
        try
        {
            SavedSession? session = JsonSerializer.Deserialize<SavedSession>(File.ReadAllText(path, Encoding.UTF8));
            if (session is null) throw new InvalidDataException("会话文件内容为空。");
            return session;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            SetStatus($"读取保存会话失败：{ex.Message}");
            AppendLog($"读取保存会话失败：{ex.Message}");
            return null;
        }
    }

    private static string GetSessionPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EplStudio", "CSharpNetworkDebugWorkbench", "last-session.json");

    private void AppendLog(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.InvokeAsync(() => AppendLog(message));
            return;
        }
        _logOutput.AppendText($"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] {message}{Environment.NewLine}");
        _logOutput.ScrollToEnd();
    }

    private void SetStatus(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.InvokeAsync(() => SetStatus(message));
            return;
        }
        _status.Text = message;
    }

    private async Task StopLocalServerAsync()
    {
        CancellationTokenSource? cancellation = _serverCancellation;
        if (cancellation is null) return;
        cancellation.Cancel();
        if (_serverTask is not null) await _serverTask;
        SetStatus("本机回显服务已停止。");
        AppendLog("本机回显服务已停止。");
    }

    private async void OnWindowClosed(object? sender, EventArgs e)
    {
        _lifetime.Cancel();
        await StopLocalServerAsync();
        _lifetime.Dispose();
    }

    private sealed record SavedSession(string Protocol, string Address, int Port, int TimeoutMs, string Format, string Payload);
}
