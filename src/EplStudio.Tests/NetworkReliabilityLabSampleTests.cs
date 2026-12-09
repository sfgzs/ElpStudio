using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class NetworkReliabilityLabSampleTests
{
    [Fact]
    public void ReliabilityLab_UsesBoundedLoopbackServicesAndLocalSimulations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "NetworkReliabilityLab");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("NetworkReliabilityLab", Path.GetFileName(sampleDirectory));
        Assert.Contains(form.Controls, control => control.Type == "Timer" && control.TickHandler == "检查心跳");
        Assert.Contains(form.Controls, control => control.ClickHandler == "验证HTTPS证书");
        Assert.Contains(form.Controls, control => control.ClickHandler == "处理本机REST请求");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new TimerComponent(1000)", generated);
        Assert.Contains("LocalRestServerFunctions.Start(Convert.ToInt32(19095", generated);
        Assert.Contains("LocalRestServerFunctions.HandleOneRequest", generated);
        Assert.Contains("NetworkFunctions.HttpGetText", generated);
        Assert.Contains("TCP 字节流分帧演练", source, StringComparison.Ordinal);
        Assert.Contains("定长帧", source, StringComparison.Ordinal);
        Assert.Contains("长度前缀", source, StringComparison.Ordinal);
        Assert.Contains("心跳事件日志", source, StringComparison.Ordinal);
        Assert.Contains("模拟重连退避", source, StringComparison.Ordinal);
        Assert.Contains("本机REST故障配置", source, StringComparison.Ordinal);
        Assert.Contains("本机TLS测试服务启动", source, StringComparison.Ordinal);
        Assert.Contains("本机回环分帧演练", source, StringComparison.Ordinal);
        Assert.Contains("本机 TCP 多帧发送", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")), StringComparison.Ordinal);
        Assert.Contains("127.0.0.1", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")), StringComparison.Ordinal);
    }
}
