using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ToolboxInputControlsLabSampleTests
{
    [Fact]
    public void SampleTranspilesInputValidationAndSelectionControlsWithoutRevealingPassword()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ToolboxInputControlsLab");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工具箱输入控件与表单校验实训", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "PasswordBox" && control.Name == "口令");
        Assert.Equal(2, form.Controls.Count(control => control.Type == "CheckBox"));
        Assert.Equal(2, form.Controls.Count(control => control.Type == "RadioButton"));
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "运行环境");
        Assert.Contains(form.Controls, control => control.Type == "ListBox" && control.Name == "数据范围");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("case PasswordBox passwordBox: passwordBox.Password", generated);
        Assert.Contains("口令值 == \"\"", generated);
        Assert.Contains("Epl_GetControlProperty(\"数据范围\", \"SelectedItem\")", generated);
        Assert.Contains("Epl_GetControlProperty(\"运行环境\", \"SelectedItem\")", generated);
        Assert.Contains("Epl_GetControlProperty(\"历史查询\", \"IsChecked\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"数据范围\", \"SelectedIndex\", 0)", generated);
        Assert.DoesNotContain("\"口令：\" + 口令值", generated);
        Assert.Contains("Epl_校验请求", generated);
        Assert.Contains("Epl_重置演示", generated);
    }
}
