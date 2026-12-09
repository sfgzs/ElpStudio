using EplStudio.Language.Ast;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class ProcessDiagnosticsTests
{
    [Fact]
    public void RunToCompletion_ReturnsExitCodeAndCapturedOutput()
    {
        if (!OperatingSystem.IsWindows()) return;
        string executable = Environment.GetEnvironmentVariable("COMSPEC") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");

        IReadOnlyList<string> result = ProcessDiagnostics.RunToCompletion(executable, new[] { "/d", "/c", "echo process-output" }, 5000);

        Assert.Equal("false", result[0]);
        Assert.Equal("false", result[1]);
        Assert.Equal("0", result[2]);
        Assert.Contains("process-output", result[3]);
        Assert.Equal(string.Empty, result[4]);
    }

    [Fact]
    public void RunToCompletion_KillsTimedOutChildTree()
    {
        if (!OperatingSystem.IsWindows()) return;
        string executable = Environment.GetEnvironmentVariable("COMSPEC") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");

        IReadOnlyList<string> result = ProcessDiagnostics.RunToCompletion(executable, new[] { "/d", "/c", "ping 127.0.0.1 -n 6 -w 1000 >nul" }, 300);

        Assert.Equal("true", result[0]);
        Assert.Equal("true", result[1]);
        Assert.True(result[2] is "-1" or "1" or "0");
    }

    [Fact]
    public void RunToCompletion_RejectsMissingExecutableInvalidTimeoutAndOversizedArguments()
    {
        Assert.Throws<FileNotFoundException>(() => ProcessDiagnostics.RunToCompletion(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProcessDiagnostics.RunToCompletion(Environment.ProcessPath!, new[] { "--help" }, 99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProcessDiagnostics.RunToCompletion(Environment.ProcessPath!, new[] { "--help" }, 10000, 0));
        Assert.Throws<ArgumentException>(() => ProcessDiagnostics.RunToCompletion(Environment.ProcessPath!, new object[] { 123 }));
    }

    [Fact]
    public void GetProcessSnapshot_ReturnsReadOnlyRowsWithinConfiguredLimit()
    {
        IReadOnlyList<string> snapshot = ProcessDiagnostics.GetProcessSnapshot(10);

        Assert.InRange(snapshot.Count, 0, 10);
        Assert.All(snapshot, row =>
        {
            string[] fields = row.Split('\t');
            Assert.Equal(7, fields.Length);
            Assert.True(int.TryParse(fields[0], out int processId));
            Assert.True(processId > 0);
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => ProcessDiagnostics.GetProcessSnapshot(0));
    }

    [Fact]
    public void EplProcessDiagnosticsCommandsTranspileToRuntimeApis()
    {
        ProgramNode program = new Parser(new Lexer("变量 快照 = 查询进程快照(50); 文本[] 参数 = [\"--help\"]; 变量 结果 = 运行受控进程(\"dotnet.exe\", 参数, 5000, 1048576); 逻辑 已终止 = 终止进程树(1234);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("ProcessDiagnostics.GetProcessSnapshot(", generated);
        Assert.Contains("ProcessDiagnostics.RunToCompletion(", generated);
        Assert.Contains("ProcessDiagnostics.KillProcessTree(", generated);
    }
}
