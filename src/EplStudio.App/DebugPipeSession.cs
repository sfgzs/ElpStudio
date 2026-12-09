using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace EplStudio.App;

public sealed record DebugBreakpoint(string FilePath, int Line);
public sealed record DebugValueSnapshot(string Type, string Value);
public sealed record DebugStackFrame(string Function, string FilePath, int Line);
public sealed record DebugLocation(string FilePath, int Line, string Function, Dictionary<string, DebugValueSnapshot>? Variables = null, DebugStackFrame[]? Stack = null);
public sealed record DebugVariableRow(string Name, string Type, string Value);
public sealed record DebugWatchRow(string Expression, string Value);

public sealed class DebugPipeSession : IAsyncDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private IReadOnlyList<DebugBreakpoint> _breakpoints;
    private readonly Func<DebugLocation, Task> _onBreak;
    private readonly Action<Exception> _onError;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _gate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private StreamWriter? _writer;
    private TaskCompletionSource<string>? _pendingCommand;
    private Task? _worker;

    public DebugPipeSession(IReadOnlyList<DebugBreakpoint> breakpoints, Func<DebugLocation, Task> onBreak, Action<Exception> onError)
    {
        PipeName = "EplStudio-Debug-" + Guid.NewGuid().ToString("N");
        _pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _breakpoints = breakpoints;
        _onBreak = onBreak;
        _onError = onError;
    }

    public string PipeName { get; }

    public void Start() => _worker = RunAsync();

    public bool Resume(string command)
    {
        lock (_gate)
            return _pendingCommand?.TrySetResult(command) ?? false;
    }

    public void UpdateBreakpoints(IReadOnlyList<DebugBreakpoint> breakpoints)
    {
        bool shouldSendUpdate;
        lock (_gate)
        {
            _breakpoints = breakpoints.ToArray();
            shouldSendUpdate = _writer is not null && _pendingCommand is null;
        }
        if (shouldSendUpdate) _ = SendBreakpointUpdateAsync();
    }

    private async Task SendBreakpointUpdateAsync()
    {
        try
        {
            await _writeLock.WaitAsync(_cancellation.Token);
            try
            {
                StreamWriter? writer;
                IReadOnlyList<DebugBreakpoint> breakpoints;
                lock (_gate)
                {
                    writer = _writer;
                    breakpoints = _breakpoints.ToArray();
                }
                if (writer is not null)
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new
                    {
                        kind = "breakpoints",
                        requestId = Guid.NewGuid().ToString("N"),
                        breakpoints,
                    }));
            }
            finally { _writeLock.Release(); }
        }
        catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            if (!_cancellation.IsCancellationRequested) _onError(ex);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await _pipe.WaitForConnectionAsync(_cancellation.Token);
            using var reader = new StreamReader(_pipe, Encoding.UTF8, leaveOpen: true);
            using var writer = new StreamWriter(_pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            await _writeLock.WaitAsync(_cancellation.Token);
            try
            {
                IReadOnlyList<DebugBreakpoint> initialBreakpoints;
                lock (_gate) initialBreakpoints = _breakpoints.ToArray();
                await writer.WriteLineAsync(JsonSerializer.Serialize(initialBreakpoints));
                lock (_gate) _writer = writer;
                IReadOnlyList<DebugBreakpoint> latestBreakpoints;
                lock (_gate) latestBreakpoints = _breakpoints.ToArray();
                if (!initialBreakpoints.SequenceEqual(latestBreakpoints))
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { kind = "breakpoints", requestId = Guid.NewGuid().ToString("N"), breakpoints = latestBreakpoints }));
            }
            finally { _writeLock.Release(); }

            while (!_cancellation.IsCancellationRequested)
            {
                string? payload = await reader.ReadLineAsync(_cancellation.Token);
                if (payload is null) break;
                using (JsonDocument document = JsonDocument.Parse(payload))
                {
                    if (document.RootElement.TryGetProperty("kind", out JsonElement kindElement) &&
                        kindElement.GetString() == "breakpointsUpdated") continue;
                }
                DebugLocation? location = JsonSerializer.Deserialize<DebugLocation>(payload);
                if (location is null) throw new InvalidDataException("调试进程发送了无效的断点消息。");

                var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (_gate) _pendingCommand = pending;
                await _onBreak(location);
                string command = await pending.Task.WaitAsync(_cancellation.Token);
                lock (_gate)
                {
                    if (ReferenceEquals(_pendingCommand, pending)) _pendingCommand = null;
                }
                await _writeLock.WaitAsync(_cancellation.Token);
                try
                {
                    IReadOnlyList<DebugBreakpoint> breakpoints;
                    lock (_gate) breakpoints = _breakpoints.ToArray();
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { kind = "command", command, breakpoints }));
                }
                finally { _writeLock.Release(); }
            }
        }
        catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
        {
            if (!_cancellation.IsCancellationRequested) _onError(ex);
        }
        finally
        {
            lock (_gate)
            {
                _pendingCommand?.TrySetCanceled();
                _pendingCommand = null;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cancellation.Cancel();
        _pipe.Dispose();
        if (_worker is not null)
        {
            try { await _worker; }
            catch (OperationCanceledException) when (_cancellation.IsCancellationRequested) { }
        }
        _cancellation.Dispose();
    }
}
