using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialMimicPanelSampleTests
{
    [Fact]
    public void MimicPanelSampleTranspilesShapesAndRuntimeFillStrokeChanges()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialMimicPanel");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        Assert.Equal("1.1.1", manifest.RootElement.GetProperty("Version").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "Rectangle" && control.Name == "设备机架");
        Assert.Contains(form.Controls, control => control.Type == "Ellipse" && control.Name == "运行灯");
        Assert.Contains(form.Controls, control => control.Type == "Line" && control.Name == "流程箭头");
        Assert.Contains(form.Controls, control => control.Type == "Polyline" && control.Name == "模拟曲线");
        Assert.Contains(form.Controls, control => control.Type == "Polygon" && control.Name == "泵体");
        Assert.Contains(form.Controls, control => control.Type == "Path" && control.Name == "报警符号");
        Assert.Equal("NoResize", form.ResizeMode);
        Assert.False(form.Resizable);
        Assert.Contains(form.Controls, control => control.ClickHandler == "确认报警");
        DesignerControlDefinition statusBar = Assert.Single(form.Controls,
            control => control.Type == "StatusBar" && control.Name == "状态栏");
        Assert.Equal(form.Height, statusBar.Y + statusBar.Height);

        ProgramNode program = new Parser(new Lexer(
            File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("case \"Fill\" when control is System.Windows.Shapes.Shape shape", generated);
        Assert.Contains("case \"Stroke\" when control is System.Windows.Shapes.Shape shape", generated);
        Assert.Contains("Epl_SetControlProperty(\"运行灯\", \"Fill\", \"#FF24A148\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"报警符号\", \"Fill\", \"#FFE5484D\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"流程箭头\", \"Stroke\", \"#FFB42318\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"启动按钮\", \"IsEnabled\"", generated);
        Assert.Contains("new System.Windows.Shapes.Path { Data = Geometry.Parse", generated);
        Assert.Contains("状态同时由文字、形状和颜色表达", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")));

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.Contains("如果 (设备状态 == \"故障\")", source);
        Assert.Contains("如果 (设备状态 != \"运行\")", source);
        Assert.Contains("报警已确认 = 真;", source);
        Assert.Contains("故障仍处于活动状态", source);
        Assert.Contains("子程序 确认报警()", source);
        Assert.Contains("更新设备视图();", source);
    }
}
