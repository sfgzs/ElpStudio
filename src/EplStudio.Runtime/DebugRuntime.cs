using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace EplStudio.Runtime;

public sealed record DebugValueSnapshot(string Type, string Value);
public sealed record DebugStackFrame(string Function, string FilePath, int Line);

public static class DebugRuntime
{
    private const string PipeEnvironmentVariable = "EPLSTUDIO_DEBUG_PIPE";
    private static readonly object Gate = new();
    private static readonly object InitializationGate = new();
    private static readonly object CheckpointGate = new();
    private static readonly object PipeWriteGate = new();
    private static readonly HashSet<(string FilePath, int Line)> Breakpoints = new(new BreakpointComparer());
    private static readonly BlockingCollection<DebugCommand> Commands = new();
    private static NamedPipeClientStream? _pipe;
    private static bool _initialized;
    private static string _stepMode = "continue";
    private static int _stepTargetDepth;
    [ThreadStatic] private static int _callDepth;
    [ThreadStatic] private static List<DebugStackFrame>? _callStack;

    public static void EnterFunction(string function)
    {
        _callDepth++;
        (_callStack ??= new List<DebugStackFrame>()).Add(new DebugStackFrame(function, string.Empty, 0));
    }

    public static void ExitFunction()
    {
        if (_callDepth > 0) _callDepth--;
        if (_callStack is { Count: > 0 }) _callStack.RemoveAt(_callStack.Count - 1);
    }

    public static void Checkpoint(int line, string filePath, string function, Func<IReadOnlyDictionary<string, object?>?>? variables = null)
    {
        lock (CheckpointGate)
            CheckpointCore(line, filePath, function, variables);
    }

    private static void CheckpointCore(int line, string filePath, string function, Func<IReadOnlyDictionary<string, object?>?>? variables)
    {
        EnsureConnected();
        if (_pipe is null) return;

        bool breakpointHit;
        lock (Gate)
        {
            if (_callStack is { Count: > 0 })
                _callStack[^1] = new DebugStackFrame(function, filePath, line);
            breakpointHit = Breakpoints.Contains((filePath, line));
        }
        bool stepHit = _stepMode switch
        {
            "stepInto" => true,
            "stepOver" => _callDepth <= _stepTargetDepth,
            "stepOut" => _callDepth <= _stepTargetDepth,
            _ => false,
        };
        if (!breakpointHit && !stepHit) return;

        _stepMode = "continue";
        Dictionary<string, DebugValueSnapshot> snapshot = (variables?.Invoke() ?? new Dictionary<string, object?>())
            .ToDictionary(pair => pair.Key, pair => FormatDebugValue(pair.Value), StringComparer.Ordinal);
        DebugStackFrame[] stack = _callStack?.ToArray() ?? Array.Empty<DebugStackFrame>();
        WritePipeLine(JsonSerializer.Serialize(new DebugLocation(filePath, line, function, snapshot, stack)));
        DebugCommand debugCommand = Commands.Take();
        if (debugCommand.Error is not null) throw new IOException(debugCommand.Error);
        string? command = debugCommand.Command;
        if (command is not ("continue" or "step" or "stepInto" or "stepOver" or "stepOut"))
            throw new InvalidDataException("收到未知的 EplStudio 调试命令。");
        _stepMode = command == "step" ? "stepInto" : command;
        _stepTargetDepth = command switch
        {
            "stepOver" => _callDepth,
            "stepOut" => _callDepth - 1,
            _ => 0,
        };
    }

    private static DebugValueSnapshot FormatDebugValue(object? value)
    {
        if (value is null) return new DebugValueSnapshot("null", "null");
        Type type = value.GetType();
        if (value is Array array)
        {
            string[] items = array.Cast<object?>().Take(20).Select(FormatDebugScalar).ToArray();
            string suffix = array.Length > items.Length ? ", …" : "";
            return new DebugValueSnapshot(type.Name, $"[{string.Join(", ", items)}{suffix}]");
        }
        return new DebugValueSnapshot(type.Name, FormatDebugScalar(value));
    }

    private static string FormatDebugScalar(object? value) => value is null
        ? "null"
        : value is string or char or bool or byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal or DateTime or DateTimeOffset or TimeSpan or Guid or Enum
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
            : $"<{value.GetType().Name}>";

    private static void EnsureConnected()
    {
        lock (InitializationGate)
            EnsureConnectedCore();
    }

    private static void EnsureConnectedCore()
    {
        if (_initialized) return;
        _initialized = true;
        string? pipeName = Environment.GetEnvironmentVariable(PipeEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(pipeName)) return;

        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        bool connected = false;
        try
        {
            pipe.Connect(15000);
            var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
            string? configuration = reader.ReadLine();
            if (configuration is null) throw new IOException("EplStudio 未发送断点配置。");
            List<DebugBreakpoint> breakpoints = JsonSerializer.Deserialize<List<DebugBreakpoint>>(configuration)
                ?? throw new InvalidDataException("EplStudio 断点配置无效。");

            lock (Gate)
                ReplaceBreakpoints(breakpoints);
            _pipe = pipe;
            connected = true;
            _ = Task.Run(() => ReadCommandsAsync(reader));
        }
        finally
        {
            if (!connected) pipe.Dispose();
        }
    }

    private static async Task ReadCommandsAsync(StreamReader reader)
    {
        try
        {
            while (true)
            {
                string? payload = await reader.ReadLineAsync();
                if (payload is null) throw new IOException("EplStudio 调试会话已断开。");

                using JsonDocument document = JsonDocument.Parse(payload);
                JsonElement root = document.RootElement;
                string? kind = root.TryGetProperty("kind", out JsonElement kindElement) ? kindElement.GetString() : null;
                if (kind == "breakpoints" || kind == "command")
                {
                    if (root.TryGetProperty("breakpoints", out JsonElement breakpointElement))
                    {
                        List<DebugBreakpoint> updated = breakpointElement.Deserialize<List<DebugBreakpoint>>()
                            ?? throw new InvalidDataException("EplStudio 断点更新无效。");
                        lock (Gate)
                            ReplaceBreakpoints(updated);
                    }

                    if (kind == "breakpoints")
                    {
                        string? requestId = root.TryGetProperty("requestId", out JsonElement requestElement)
                            ? requestElement.GetString()
                            : null;
                        WritePipeLine(JsonSerializer.Serialize(new { kind = "breakpointsUpdated", requestId }));
                        continue;
                    }
                }

                string? command = root.TryGetProperty("command", out JsonElement commandElement)
                    ? commandElement.GetString()
                    : null;
                Commands.Add(new DebugCommand(command));
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or ObjectDisposedException)
        {
            Commands.Add(new DebugCommand(null, ex.Message));
        }
    }

    private static void ReplaceBreakpoints(IEnumerable<DebugBreakpoint> breakpoints)
    {
        Breakpoints.Clear();
        foreach (DebugBreakpoint breakpoint in breakpoints)
            if (breakpoint.Line > 0 && !string.IsNullOrWhiteSpace(breakpoint.FilePath))
                Breakpoints.Add((breakpoint.FilePath, breakpoint.Line));
    }

    private static void WritePipeLine(string payload)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(payload + "\n");
        lock (PipeWriteGate)
            _pipe!.WriteAsync(bytes).AsTask().GetAwaiter().GetResult();
    }

    private sealed record DebugBreakpoint(string FilePath, int Line);
    private sealed record DebugCommand(string? Command, string? Error = null);
    private sealed record DebugLocation(string FilePath, int Line, string Function, Dictionary<string, DebugValueSnapshot> Variables, DebugStackFrame[] Stack);

    private sealed class BreakpointComparer : IEqualityComparer<(string FilePath, int Line)>
    {
        public bool Equals((string FilePath, int Line) x, (string FilePath, int Line) y) =>
            x.Line == y.Line && StringComparer.OrdinalIgnoreCase.Equals(x.FilePath, y.FilePath);

        public int GetHashCode((string FilePath, int Line) value) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(value.FilePath), value.Line);
    }
}
