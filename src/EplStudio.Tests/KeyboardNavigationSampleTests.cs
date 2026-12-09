using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class KeyboardNavigationSampleTests
{
    [Fact]
    public void KeyboardNavigationSampleDefinesAndGeneratesAnExplicitFocusableOrder()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "KeyboardNavigationDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;

        DesignerControlDefinition[] focusableControls = form.Controls
            .Where(control => control.IsTabStop)
            .OrderBy(control => control.TabIndex)
            .ToArray();
        Assert.Equal(new[] { "姓名输入", "提交按钮", "清空按钮" }, focusableControls.Select(control => control.Name));
        Assert.Equal(new[] { 1, 2, 3 }, focusableControls.Select(control => control.TabIndex));
        Assert.All(form.Controls.Where(control => control.Type is "Label" or "TextBlock"),
            control => Assert.False(control.IsTabStop));

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("KeyboardNavigation.SetTabIndex(eplControl3, 1);", generated);
        Assert.Contains("KeyboardNavigation.SetTabIndex(eplControl4, 2);", generated);
        Assert.Contains("KeyboardNavigation.SetTabIndex(eplControl5, 3);", generated);
        Assert.Contains("KeyboardNavigation.SetIsTabStop(eplControl0, false);", generated);
        Assert.Contains("KeyboardNavigation.SetIsTabStop(eplControl1, false);", generated);
        Assert.Contains("KeyboardNavigation.SetIsTabStop(eplControl2, false);", generated);
        Assert.Contains("已提交：", generated);
        Assert.Contains("已清空。", generated);
    }
}
