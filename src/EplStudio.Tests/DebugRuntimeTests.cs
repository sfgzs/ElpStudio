using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class DebugRuntimeTests
{
    [Fact]
    public async Task Checkpoint_运行时同步断点并支持步进()
    {
        string pipeName = "EplStudio-Test-" + Guid.NewGuid().ToString("N");
        string filePath = Path.GetFullPath("debug-test.e");
        string? originalPipe = Environment.GetEnvironmentVariable("EPLSTUDIO_DEBUG_PIPE");
        await using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        Environment.SetEnvironmentVariable("EPLSTUDIO_DEBUG_PIPE", pipeName);

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Task execution = Task.Run(() =>
            {
                DebugRuntime.Checkpoint(4, filePath, "主程序", () => new Dictionary<string, object?> { ["计数"] = 42 });
                DebugRuntime.EnterFunction("子程序");
                DebugRuntime.Checkpoint(10, filePath, "子程序");
                DebugRuntime.EnterFunction("嵌套子程序");
                DebugRuntime.Checkpoint(20, filePath, "嵌套子程序");
                DebugRuntime.ExitFunction();
                DebugRuntime.Checkpoint(11, filePath, "子程序");
                DebugRuntime.EnterFunction("嵌套子程序");
                DebugRuntime.Checkpoint(20, filePath, "嵌套子程序");
                DebugRuntime.Checkpoint(20, filePath, "嵌套子程序");
                DebugRuntime.ExitFunction();
                DebugRuntime.Checkpoint(11, filePath, "子程序");
                DebugRuntime.ExitFunction();
                DebugRuntime.Checkpoint(5, filePath, "主程序");
                bool snapshotFactoryCalled = false;
                DebugRuntime.Checkpoint(6, filePath, "主程序", () =>
                {
                    snapshotFactoryCalled = true;
                    return new Dictionary<string, object?>();
                });
                Assert.False(snapshotFactoryCalled);
            });

            await server.WaitForConnectionAsync(timeout.Token);
            using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
            using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            await writer.WriteLineAsync(JsonSerializer.Serialize(new[] { new { FilePath = filePath, Line = 4 } }));

            Task<DebugLocation> firstHitTask = ReadLocationAsync(reader, timeout.Token);
            Task firstCompleted = await Task.WhenAny(firstHitTask, execution);
            if (ReferenceEquals(firstCompleted, execution)) await execution;
            DebugLocation firstHit = await firstHitTask;
            Assert.Equal(4, firstHit.Line);
            Assert.Equal(filePath, firstHit.FilePath);
            Assert.Equal("主程序", firstHit.Function);
            Assert.Equal("Int32", firstHit.Variables!["计数"].Type);
            Assert.Equal("42", firstHit.Variables["计数"].Value);
            await writer.WriteLineAsync(JsonSerializer.Serialize(new
            {
                kind = "command",
                command = "continue",
                breakpoints = new[] { new { FilePath = filePath, Line = 10 } },
            }));

            DebugLocation liveBreakpoint = await ReadLocationAsync(reader, timeout.Token);
            Assert.Equal(10, liveBreakpoint.Line);
            Assert.Equal(new[] { "子程序" }, liveBreakpoint.Stack!.Select(frame => frame.Function));
            await writer.WriteLineAsync(JsonSerializer.Serialize(new
            {
                kind = "command",
                command = "stepInto",
                breakpoints = Array.Empty<object>(),
            }));

            DebugLocation steppedInto = await ReadLocationAsync(reader, timeout.Token);
            Assert.Equal(20, steppedInto.Line);
            Assert.Equal(new[] { "子程序", "嵌套子程序" }, steppedInto.Stack!.Select(frame => frame.Function));
            await writer.WriteLineAsync("{\"command\":\"stepOver\"}");

            DebugLocation steppedOutOfNested = await ReadLocationAsync(reader, timeout.Token);
            Assert.Equal(11, steppedOutOfNested.Line);
            Assert.Equal(new[] { "子程序" }, steppedOutOfNested.Stack!.Select(frame => frame.Function));
            await writer.WriteLineAsync("{\"command\":\"stepOut\"}");

            DebugLocation steppedOut = await ReadLocationAsync(reader, timeout.Token);
            Assert.Equal(5, steppedOut.Line);
            Assert.Empty(steppedOut.Stack!);
            await writer.WriteLineAsync("{\"command\":\"continue\"}");
            await execution.WaitAsync(timeout.Token);
        }
        finally
        {
            Environment.SetEnvironmentVariable("EPLSTUDIO_DEBUG_PIPE", originalPipe);
        }
    }

    private static async Task<DebugLocation> ReadLocationAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        string payload = await reader.ReadLineAsync(cancellationToken)
            ?? throw new EndOfStreamException("调试运行时关闭了管道。");
        return JsonSerializer.Deserialize<DebugLocation>(payload)
            ?? throw new InvalidDataException("调试运行时发送了无效的断点消息。");
    }

    private sealed record DebugValue(string Type, string Value);
    private sealed record DebugStackFrame(string Function, string FilePath, int Line);
    private sealed record DebugLocation(string FilePath, int Line, string Function, Dictionary<string, DebugValue>? Variables, DebugStackFrame[]? Stack);
}
