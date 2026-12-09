using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class BorderlessWindowSampleTests
{
    [Fact]
    public void 无边框窗体案例提供可缩放标题栏按钮和主题切换()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "BorderlessWindowDemo");
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", project.RootElement.GetProperty("MainFormName").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(formsDirectory, "MainForm.json")))!;
        Assert.Equal("None", form.WindowStyle);
        Assert.Equal("CanResize", form.ResizeMode);
        Assert.Contains(form.Controls, control => control.ClickHandler == "最小化窗口");
        Assert.Contains(form.Controls, control => control.ClickHandler == "切换最大化");
        Assert.Contains(form.Controls, control => control.ClickHandler == "关闭窗口");
        Assert.Contains(form.Controls, control => control.ClickHandler == "切换主题");

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("WindowStyle = WindowStyle.None", generated);
        Assert.Contains("ResizeMode = ResizeMode.CanResize", generated);
        Assert.Contains("Epl_SetFormDrag(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_PerformWindowAction(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"切换最大化\");", generated);
        Assert.Contains("Epl_SetFormTheme(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"浅色\");", generated);
        Assert.Contains("Epl_SetFormTheme(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"深色\");", generated);
    }
}
