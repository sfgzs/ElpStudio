using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Server;

namespace EplStudio.Runtime;

public sealed class MqttComponent : IDisposable
{
    public const int MaximumMessageBytes = 10 * 1024 * 1024;

    private readonly MqttFactory _factory = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _rpcResponses = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, RpcRoute> _rpcRoutes = new(StringComparer.Ordinal);
    private readonly object _messageLock = new();
    private IMqttClient? _client;
    private MqttServer? _server;
    private byte[]? _lastMessageBytes;
    private bool _hasReceivedMessage;
    private string _lastTopic = string.Empty;
    private string _lastPayload = string.Empty;
    private string _lastFileName = string.Empty;
    private string _lastRpcRequestId = string.Empty;
    private string _lastRpcMethod = string.Empty;
    private string _lastRpcPayload = string.Empty;
    private string _lastError = string.Empty;
    private bool _disposed;

    public event EventHandler? MessageReceived;

    public string Role { get; set; } = "Client";
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 1883;
    public int TimeoutMs { get; set; } = 5000;
    public string ClientId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string RpcTopicPrefix { get; set; } = "epl/rpc";
    /// <summary>是否使用 TLS/SSL 加密连接（仅 Client 角色，通常配 8883 端口）。</summary>
    public bool UseTls { get; set; }
    /// <summary>TLS 允许自签名/不受信任证书（仅用于测试，生产环境请勿开启）。</summary>
    public bool AllowUntrustedCertificates { get; set; }
    /// <summary>发布与订阅使用的 QoS 等级：0 最多一次、1 至少一次、2 恰好一次。</summary>
    public int QosLevel { get; set; } = 1;
    /// <summary>发布时是否设置保留标志（Retained）：新订阅者会立即收到最后一条保留消息。</summary>
    public bool Retained { get; set; }
    /// <summary>连接保活间隔（秒），0 表示不保活。</summary>
    public int KeepAliveSeconds { get; set; } = 15;
    /// <summary>遗嘱主题：客户端异常掉线时 Broker 代发的消息主题，需在 Open() 之前设置。</summary>
    public string LastWillTopic { get; set; } = "";
    /// <summary>遗嘱内容。</summary>
    public string LastWillPayload { get; set; } = "";
    /// <summary>遗嘱 QoS 等级（0/1/2）。</summary>
    public int LastWillQos { get; set; } = 1;
    /// <summary>遗嘱是否为保留消息。</summary>
    public bool LastWillRetained { get; set; }
    public bool IsConnected => _client?.IsConnected == true;
    public bool IsRunning => _server is not null;
    public bool IsOpen => Role.Equals("Server", StringComparison.OrdinalIgnoreCase) ? IsRunning : IsConnected;
    public string LastTopic { get { lock (_messageLock) return _lastTopic; } }
    public string LastPayload { get { lock (_messageLock) return _lastPayload; } }
    public string LastFileName { get { lock (_messageLock) return _lastFileName; } }
    public string LastRpcRequestId { get { lock (_messageLock) return _lastRpcRequestId; } }
    public string LastRpcMethod { get { lock (_messageLock) return _lastRpcMethod; } }
    public string LastRpcPayload { get { lock (_messageLock) return _lastRpcPayload; } }
    public string LastError { get { lock (_messageLock) return _lastError; } }

    public void Open()
    {
        ThrowIfDisposed();
        ValidateConfiguration();
        try
        {
            if (Role.Equals("Server", StringComparison.OrdinalIgnoreCase))
            {
                if (_server is not null) throw new InvalidOperationException("MQTT broker 已经启动。");
                if (!IPAddress.TryParse(Host, out IPAddress? bindAddress) || bindAddress.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                    throw new ArgumentException("Broker 监听地址必须是有效的 IPv4 地址；默认仅监听 127.0.0.1。", nameof(Host));
                MqttServerOptions options = new MqttServerOptionsBuilder()
                    .WithDefaultEndpoint()
                    .WithDefaultEndpointBoundIPAddress(bindAddress)
                    .WithDefaultEndpointPort(Port)
                    .Build();
                _server = _factory.CreateMqttServer(options);
                Wait(_server.StartAsync());
            }
            else
            {
                if (_client?.IsConnected == true) throw new InvalidOperationException("MQTT 客户端已经连接。");
                _client ??= _factory.CreateMqttClient();
                _client.ApplicationMessageReceivedAsync -= Client_ApplicationMessageReceivedAsync;
                _client.ApplicationMessageReceivedAsync += Client_ApplicationMessageReceivedAsync;
                var options = new MqttClientOptionsBuilder()
                    .WithTcpServer(Host, Port)
                    .WithClientId(string.IsNullOrWhiteSpace(ClientId) ? $"epl-{Guid.NewGuid():N}" : ClientId.Trim())
                    .WithCleanSession()
                    .WithTimeout(TimeSpan.FromMilliseconds(TimeoutMs));
                if (!string.IsNullOrEmpty(Username)) options.WithCredentials(Username, Password);
                // 保活间隔：0 表示不保活（WithNoKeepAlive），否则按秒数设置。
                if (KeepAliveSeconds <= 0) options.WithNoKeepAlive();
                else options.WithKeepAlivePeriod(TimeSpan.FromSeconds(KeepAliveSeconds));
                // 遗嘱消息：客户端异常掉线时由 Broker 代发，必须在连接前设置。
                if (!string.IsNullOrWhiteSpace(LastWillTopic))
                {
                    options.WithWillTopic(LastWillTopic.Trim())
                           .WithWillPayload(LastWillPayload ?? string.Empty)
                           .WithWillQualityOfServiceLevel(ToQos(LastWillQos))
                           .WithWillRetain(LastWillRetained);
                }
                // TLS/SSL 加密连接，通常配 8883 端口。
                if (UseTls)
                {
                    // MqttClientTlsOptionsBuilder 是流式 API：UseTls/WithAllowUntrustedCertificates 都是方法，
                    // 不是属性赋值；AllowUntrustedCertificates 同时忽略证书链错误（自签证书场景）。
                    options.WithTlsOptions(tls => tls
                        .UseTls(true)
                        .WithAllowUntrustedCertificates(AllowUntrustedCertificates)
                        .WithIgnoreCertificateChainErrors(AllowUntrustedCertificates));
                }
                Wait(_client.ConnectAsync(options.Build()));
            }
            SetLastError(string.Empty);
        }
        catch (Exception ex)
        {
            SetLastError(ex.Message);
            throw;
        }
    }

    public void Close()
    {
        if (_client?.IsConnected == true) Wait(_client.DisconnectAsync());
        if (_server is not null)
        {
            MqttServer server = _server;
            _server = null;
            Wait(server.StopAsync());
            server.Dispose();
        }
        _rpcResponses.Clear();
        _rpcRoutes.Clear();
    }

    public void Subscribe(string topic)
    {
        EnsureClientConnected();
        ValidateFilter(topic);
        Wait(_client!.SubscribeAsync(topic, ToQos(QosLevel)));
    }

    /// <summary>取消订阅指定主题筛选。</summary>
    public void Unsubscribe(string topic)
    {
        EnsureClientConnected();
        ValidateFilter(topic);
        Wait(_client!.UnsubscribeAsync(topic));
    }

    public void Publish(string topic, string payload)
    {
        EnsureClientConnected();
        ValidateTopic(topic);
        ArgumentNullException.ThrowIfNull(payload);
        byte[] bytes = Encoding.UTF8.GetBytes(payload);
        if (bytes.Length > MaximumMessageBytes) throw new InvalidDataException($"MQTT 消息超过 {MaximumMessageBytes} 字节上限。");
        Wait(_client!.PublishAsync(new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(bytes)
            .WithQualityOfServiceLevel(ToQos(QosLevel))
            .WithRetainFlag(Retained)
            .Build()));
    }

    public void EnableRpcServer()
    {
        ValidateTopic(RpcTopicPrefix);
        Subscribe($"{RpcTopicPrefix}/+/request");
    }

    public string RequestRpc(string method, string payload)
    {
        EnsureClientConnected();
        ValidateTopic(RpcTopicPrefix);
        ValidateTopicSegment(method, nameof(method));
        string correlationId = Guid.NewGuid().ToString("N");
        string responseTopic = $"{RpcTopicPrefix}/client/{correlationId}/response/{correlationId}";
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_rpcResponses.TryAdd(responseTopic, completion)) throw new InvalidOperationException("无法分配唯一的 MQTT RPC 响应主题。");
        try
        {
            Subscribe(responseTopic);
            byte[] request = JsonSerializer.SerializeToUtf8Bytes(new RpcRequest(correlationId, responseTopic, payload));
            Wait(_client!.PublishAsync(new MqttApplicationMessageBuilder()
                .WithTopic($"{RpcTopicPrefix}/{method}/request")
                .WithPayload(request)
                .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
                .Build()));
            return completion.Task.WaitAsync(TimeSpan.FromMilliseconds(TimeoutMs)).GetAwaiter().GetResult();
        }
        catch (TimeoutException ex)
        {
            SetLastError($"MQTT RPC“{method}”等待响应超时（{TimeoutMs} 毫秒）。");
            throw new TimeoutException(LastError, ex);
        }
        finally
        {
            _rpcResponses.TryRemove(responseTopic, out _);
            Wait(_client!.UnsubscribeAsync(responseTopic));
        }
    }

    public void ReplyRpc(string correlationId, string payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        ArgumentNullException.ThrowIfNull(payload);
        EnsureClientConnected();
        if (!_rpcRoutes.TryRemove(correlationId, out RpcRoute? route))
            throw new InvalidOperationException("找不到该 MQTT RPC 请求的响应路由，可能已过期或已回复。");
        if (route.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new TimeoutException("MQTT RPC 请求已超过五分钟有效期，拒绝发送迟到的响应。");
        Publish(route.ResponseTopic, payload);
    }

    public void PublishFile(string filePath, string topic)
    {
        EnsureClientConnected();
        ValidateTopic(topic);
        string fullPath = Path.GetFullPath(filePath);
        var file = new FileInfo(fullPath);
        if (!file.Exists) throw new FileNotFoundException("找不到要发送的文件。", fullPath);
        if (file.Length > MaximumMessageBytes) throw new InvalidDataException($"文件超过 MQTT 单条消息上限 {MaximumMessageBytes} 字节。");
        byte[] bytes = File.ReadAllBytes(fullPath);
        if (bytes.Length > MaximumMessageBytes) throw new InvalidDataException($"文件超过 MQTT 单条消息上限 {MaximumMessageBytes} 字节。");
        string name = Path.GetFileName(fullPath);
        ValidateFileName(name);
        string fileTopic = $"{topic.TrimEnd('/')}/{name}";
        Wait(_client!.PublishAsync(new MqttApplicationMessageBuilder()
            .WithTopic(fileTopic)
            .WithPayload(bytes)
            .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
            .Build()));
    }

    public string SaveLastFile(string destinationDirectory)
    {
        byte[] bytes;
        string fileName;
        lock (_messageLock)
        {
            if (!_hasReceivedMessage || _lastMessageBytes is null)
                throw new InvalidOperationException("当前没有可保存的 MQTT 文件消息。");
            bytes = _lastMessageBytes.ToArray();
            fileName = _lastFileName;
        }
        ValidateFileName(fileName);
        string root = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(root);
        string destination = Path.GetFullPath(Path.Combine(root, fileName));
        string rootPrefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("MQTT 文件名不能写入目标目录之外。");
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(bytes);
        return destination;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Close();
        _client?.Dispose();
        _client = null;
        _disposed = true;
    }

    private Task Client_ApplicationMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        byte[] payload = args.ApplicationMessage.PayloadSegment.ToArray();
        if (payload.Length > MaximumMessageBytes)
            throw new InvalidDataException($"收到的 MQTT 消息超过 {MaximumMessageBytes} 字节上限。");

        string topic = args.ApplicationMessage.Topic;
        string text = Encoding.UTF8.GetString(payload);
        if (_rpcResponses.TryGetValue(topic, out TaskCompletionSource<string>? completion))
            completion.TrySetResult(text);
        else if (topic.StartsWith(RpcTopicPrefix + "/", StringComparison.Ordinal) && topic.EndsWith("/request", StringComparison.Ordinal))
            HandleRpcRequest(topic, payload);

        lock (_messageLock)
        {
            _lastTopic = topic;
            _lastPayload = text;
            _lastMessageBytes = payload;
            _hasReceivedMessage = true;
            _lastFileName = topic[(topic.LastIndexOf('/') + 1)..];
        }
        MessageReceived?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void HandleRpcRequest(string topic, byte[] payload)
    {
        RpcRequest? request = JsonSerializer.Deserialize<RpcRequest>(payload);
        if (request is null || string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.ResponseTopic))
            throw new InvalidDataException("收到格式无效的 MQTT RPC 请求。");
        ValidateTopic(request.ResponseTopic);
        string[] topicSegments = topic.Split('/');
        string[] prefixSegments = RpcTopicPrefix.Split('/');
        if (topicSegments.Length != prefixSegments.Length + 2 ||
            !topicSegments.Take(prefixSegments.Length).SequenceEqual(prefixSegments, StringComparer.Ordinal) ||
            !string.Equals(topicSegments[^1], "request", StringComparison.Ordinal))
            throw new InvalidDataException("收到格式无效的 MQTT RPC 请求主题。");
        string[] responseSegments = request.ResponseTopic.Split('/');
        if (responseSegments.Length != prefixSegments.Length + 4 ||
            !responseSegments.Take(prefixSegments.Length).SequenceEqual(prefixSegments, StringComparer.Ordinal) ||
            responseSegments[prefixSegments.Length] != "client" ||
            string.IsNullOrWhiteSpace(responseSegments[prefixSegments.Length + 1]) ||
            responseSegments[prefixSegments.Length + 2] != "response" ||
            responseSegments[prefixSegments.Length + 3] != request.Id)
            throw new InvalidDataException("MQTT RPC 响应主题必须属于对应 RPC 前缀且包含匹配的 correlation ID。");
        DateTimeOffset expires = DateTimeOffset.UtcNow.AddMinutes(5);
        if (_rpcRoutes.Count >= 256)
        {
            foreach (KeyValuePair<string, RpcRoute> route in _rpcRoutes)
                if (route.Value.ExpiresAt <= DateTimeOffset.UtcNow) _rpcRoutes.TryRemove(route.Key, out _);
            if (_rpcRoutes.Count >= 256) throw new InvalidOperationException("待处理 MQTT RPC 请求已达到 256 个上限。");
        }
        if (!_rpcRoutes.TryAdd(request.Id, new RpcRoute(request.ResponseTopic, expires)))
            throw new InvalidDataException("MQTT RPC correlation ID 已经使用，拒绝覆盖现有响应路由。");
        lock (_messageLock)
        {
            _lastRpcRequestId = request.Id;
            _lastRpcMethod = topicSegments[^2];
            _lastRpcPayload = request.Payload;
        }
    }

    private void EnsureClientConnected()
    {
        ThrowIfDisposed();
        if (!Role.Equals("Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("当前 MQTT 组件是 Broker Server；请使用 Client 角色执行发布、订阅、RPC 和文件传输。");
        if (_client?.IsConnected != true) throw new InvalidOperationException("MQTT 客户端尚未连接，请先调用 Open()。");
    }

    private void ValidateConfiguration()
    {
        if (Role is not ("Client" or "Server")) throw new InvalidOperationException("MQTT 角色只支持 Client 或 Server。");
        if (string.IsNullOrWhiteSpace(Host)) throw new ArgumentException("MQTT 地址不能为空。", nameof(Host));
        if (Port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(Port), "MQTT 端口须为 1 到 65535。");
        if (TimeoutMs is < 100 or > 120_000) throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "MQTT 超时须为 100 到 120000 毫秒。");
        if (QosLevel is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(QosLevel), "MQTT QoS 等级只能是 0、1 或 2。");
        if (KeepAliveSeconds is < 0 or > 3600) throw new ArgumentOutOfRangeException(nameof(KeepAliveSeconds), "MQTT 保活间隔须为 0 到 3600 秒。");
    }

    private static void ValidateTopic(string topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        if (topic.Contains('#') || topic.Contains('+')) throw new ArgumentException("MQTT 发布主题不能包含通配符 # 或 +。", nameof(topic));
    }

    private static void ValidateFilter(string topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        string[] segments = topic.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i].Contains('#') && (segments[i] != "#" || i != segments.Length - 1))
                throw new ArgumentException("MQTT 多层通配符 # 只能单独出现在主题筛选末尾。", nameof(topic));
            if (segments[i].Contains('+') && segments[i] != "+")
                throw new ArgumentException("MQTT 单层通配符 + 必须单独占据一个主题层级。", nameof(topic));
        }
    }

    private static void ValidateTopicSegment(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.Contains('/') || value.Contains('#') || value.Contains('+'))
            throw new ArgumentException("值必须是单个 MQTT 主题层级，不能包含 /、# 或 +。", parameterName);
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or ".." ||
            Path.GetFileName(fileName) != fileName || fileName.EndsWith('.') || fileName.EndsWith(' ') ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains('/') || fileName.Contains('\\'))
            throw new InvalidDataException("MQTT 文件名无效；只允许使用单个安全文件名，不接受目录或路径穿越。");
        string deviceName = fileName.Split('.')[0];
        if (new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" }.Contains(deviceName, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("MQTT 文件名不能使用 Windows 设备保留名称。");
    }

    private void Wait(Task task) => task.WaitAsync(TimeSpan.FromMilliseconds(TimeoutMs)).GetAwaiter().GetResult();

    private void Wait<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromMilliseconds(TimeoutMs)).GetAwaiter().GetResult();

    /// <summary>把 0/1/2 转成 MQTTnet QoS 等级；越界直接报错，避免静默降级。</summary>
    private static MQTTnet.Protocol.MqttQualityOfServiceLevel ToQos(int level) => level switch
    {
        0 => MQTTnet.Protocol.MqttQualityOfServiceLevel.AtMostOnce,
        1 => MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce,
        2 => MQTTnet.Protocol.MqttQualityOfServiceLevel.ExactlyOnce,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "MQTT QoS 等级只能是 0、1 或 2。"),
    };

    private void SetLastError(string message)
    {
        lock (_messageLock) _lastError = message;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MqttComponent));
    }

    private sealed record RpcRequest(string Id, string ResponseTopic, string Payload);
    private sealed record RpcRoute(string ResponseTopic, DateTimeOffset ExpiresAt);
}
