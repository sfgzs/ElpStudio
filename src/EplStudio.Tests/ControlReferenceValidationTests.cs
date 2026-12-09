using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 控件名写死在 EPL 代码里时，必须在编译期核对窗体定义；
/// 运行期即使控件缺失也只能降级提示，不能抛未处理异常把整个程序关掉。
/// </summary>
public sealed class ControlReferenceValidationTests
{
    private static (string Generated, FormDefinition Form) TranspileSiemens(string extraCode)
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "SiemensOpcUa");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e")) + Environment.NewLine +
            extraCode;
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        return (generated, form);
    }

    [Fact]
    public void MissingControlNameFailsAtCompileTimeWithAvailableNames()
    {
        TranspileException error = Assert.Throws<TranspileException>(() =>
            TranspileSiemens("子程序 缺失控件测试() { 设置控件文本(\"不存在的统计文本\", \"x\"); }"));

        Assert.Contains("找不到窗体控件", error.Message, StringComparison.Ordinal);
        Assert.Contains("不存在的统计文本", error.Message, StringComparison.Ordinal);
        Assert.Contains("统计文本", error.Message, StringComparison.Ordinal);
        Assert.Contains("操作日志", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ExistingControlNameCompilesAndRuntimeOnlyWarns()
    {
        var (generated, _) = TranspileSiemens("子程序 统计测试() { 设置控件文本(\"统计文本\", \"读取 0 · 写入 0\"); }");

        Assert.Contains("Epl_SetControlText(\"统计文本\"", generated, StringComparison.Ordinal);
        Assert.Contains("Epl_WarnMissingControl", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("throw new InvalidOperationException($\"找不到控件：{name}\")", generated, StringComparison.Ordinal);
        // 即使别处仍抛出“找不到控件”，调度器也只记日志、继续运行，不再弹致命对话框并关闭程序。
        Assert.Contains("StartsWith(\"找不到控件：\", StringComparison.Ordinal)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void SubscribeToMissingControlFailsAtCompileTime()
    {
        TranspileException error = Assert.Throws<TranspileException>(() =>
            TranspileSiemens("子程序 订阅控件测试() { SiemensUa.SubscribeToControl(\"i=85\", \"不存在的订阅控件\"); }"));

        Assert.Contains("找不到窗体控件", error.Message, StringComparison.Ordinal);
        Assert.Contains("不存在的订阅控件", error.Message, StringComparison.Ordinal);
    }
}
