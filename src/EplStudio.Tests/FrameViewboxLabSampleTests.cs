using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class FrameViewboxLabSampleTests
{
    [Fact]
    public void SampleDemonstratesNestedFrameViewboxCanvasAndSeparatorControls()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "FrameViewboxLab");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("Frame、Viewbox、Canvas 与 Separator 容器实训", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "Frame");
        Assert.Contains(form.Controls, control => control.Type == "Viewbox");
        Assert.Contains(form.Controls, control => control.Type == "Canvas");
        Assert.Contains(form.Controls, control => control.Type == "Separator");
        Assert.Equal("说明框架", Assert.Single(form.Controls, control => control.Name == "框架内容").ParentName);
        Assert.Equal("框架内容", Assert.Single(form.Controls, control => control.Name == "框架按钮").ParentName);
        Assert.Equal("缩放容器", Assert.Single(form.Controls, control => control.Name == "缩放卡片").ParentName);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new Frame", generated);
        Assert.Contains("case Frame frame: frame.Content = child;", generated);
        Assert.Contains("new Viewbox", generated);
        Assert.Contains("case Viewbox viewbox: viewbox.Child = child;", generated);
        Assert.Contains("Epl_CreateCanvas", generated);
        Assert.Contains("Canvas.SetLeft(child, x); Canvas.SetTop(child, y);", generated);
        Assert.Contains("new Separator", generated);
        Assert.Contains("Epl_框架命令", generated);
    }
}
