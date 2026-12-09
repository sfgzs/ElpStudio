using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class InspectionPlannerSampleTests
{
    [Fact]
    public void InspectionPlannerSampleDemonstratesSelectionControlsAndGeneratesPlanActions()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "InspectionPlannerDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "TreeView" && control.TreeViewNodes.Count > 0);
        Assert.Contains(form.Controls, control => control.Type == "ListView" && control.Items.Contains("检查急停", StringComparison.Ordinal));
        Assert.Contains(form.Controls, control => control.Type == "DatePicker" && control.SelectionChangedHandler == "刷新选择摘要");
        Assert.Contains(form.Controls, control => control.Type == "Calendar" && control.CalendarFirstDayOfWeek == "Monday");
        Assert.Contains(form.Controls, control => control.Type == "MultilineTextBox" && control.Name == "计划清单");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new TreeView", generated);
        Assert.Contains("new ListView", generated);
        Assert.Contains("new DatePicker", generated);
        Assert.Contains("new System.Windows.Controls.Calendar", generated);
        Assert.Contains("Epl_登记巡检计划()", generated);
        Assert.Contains("已登记：", generated);
        Assert.Contains("清空计划清单", generated);
    }
}
