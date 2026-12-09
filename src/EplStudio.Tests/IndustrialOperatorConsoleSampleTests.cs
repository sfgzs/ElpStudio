using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialOperatorConsoleSampleTests
{
    [Fact]
    public void OperatorConsoleSampleTranspilesToggleRepeatScrollbarAlarmAndStatusBarInteractions()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialOperatorConsole");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "ToggleButton" && control.Name == "运行开关");
        Assert.Contains(form.Controls, control => control.Type == "RepeatButton" && control.RepeatButtonIntervalMs == 120);
        Assert.Contains(form.Controls, control => control.Type == "ScrollBar" && control.CustomEventName == "ValueChanged");
        Assert.Contains(form.Controls, control => control.Type == "Expander" && control.IsExpanded);
        Assert.Contains(form.Controls, control => control.Type == "StatusBar");

        ProgramNode program = new Parser(new Lexer(
            File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplControl", generated);
        Assert.Contains("ValueChanged += (_, _) => Epl_刷新设定读数()", generated);
        Assert.Contains("Epl_GetControlProperty(\"运行开关\", \"IsChecked\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"速度设定\", \"Value\"", generated);
        Assert.Contains("Epl_GetControlProperty(\"速度设定\", \"Value\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"报警详情\", \"IsExpanded\", true)", generated);
        Assert.Contains("case \"IsExpanded\" when control is Expander expander", generated);
        Assert.Contains("StatusBar statusBar => string.Join", generated);
        Assert.Contains("case StatusBar statusBar when statusBar.Items.Count > 0", generated);
        Assert.Contains("安全边界：所有开关", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")));
    }
}
