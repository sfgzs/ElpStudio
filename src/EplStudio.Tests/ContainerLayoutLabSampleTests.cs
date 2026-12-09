using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ContainerLayoutLabSampleTests
{
    [Fact]
    public void SampleLoadsNestedLayoutContainersAndTranspilesActions()
    {
        string packagedSamplesDirectory = Path.Combine(AppContext.BaseDirectory, "Samples");
        string sampleDirectory = Path.Combine(packagedSamplesDirectory, "ContainerLayoutLab");
        Assert.True(LearningSampleStore.IsPackagedSampleAvailable(packagedSamplesDirectory, "ContainerLayoutLab"));
        Assert.False(LearningSampleStore.IsPackagedSampleAvailable(packagedSamplesDirectory, ".."));
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("容器与嵌套布局实训 · 父子控件与自适应排布", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "Grid" && control.Name == "内容网格");
        Assert.Contains(form.Controls, control => control.Type == "DockPanel" && control.Name == "页眉停靠栏");
        Assert.Contains(form.Controls, control => control.Type == "WrapPanel" && control.Name == "换行演示区");
        Assert.Contains(form.Controls, control => control.Type == "UniformGrid" && control.Name == "均匀网格区");
        Assert.Contains(form.Controls, control => control.Type == "ScrollViewer" && control.Name == "滚动演示区");

        Assert.Equal("内容网格", Assert.Single(form.Controls, control => control.Name == "编辑卡片").ParentName);
        Assert.Equal("编辑卡片", Assert.Single(form.Controls, control => control.Name == "编辑卡片内容").ParentName);
        Assert.Equal("编辑卡片内容", Assert.Single(form.Controls, control => control.Name == "名称输入").ParentName);
        Assert.Equal(0, Assert.Single(form.Controls, control => control.Name == "编辑卡片").GridRow);
        Assert.Equal(0, Assert.Single(form.Controls, control => control.Name == "编辑卡片").GridColumn);
        Assert.Equal("Right", Assert.Single(form.Controls, control => control.Name == "页眉操作按钮").DockPanelDock);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_CreateGrid(new Grid", generated);
        Assert.Contains("Grid.SetRow(child, targetRow); Grid.SetColumn(child, targetColumn)", generated);
        Assert.Contains("case ScrollViewer viewer: viewer.Content = child;", generated);
        Assert.Contains("case Border border: border.Child = child;", generated);
        Assert.Contains("DockPanel.SetDock(child, dock); dockPanel.Children.Add(child);", generated);
        Assert.Contains("Epl_应用名称", generated);
        Assert.Contains("Epl_显示布局提示", generated);
        Assert.Contains("Epl_显示均匀网格提示", generated);
    }
}
