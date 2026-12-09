using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class InputValidationSampleTests
{
    [Fact]
    public void InputValidationSampleReportsInvalidStatesAndOnlyShowsSuccessAfterRangeChecks()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "InputValidationDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Name == "操作状态");
        Assert.Contains(form.Controls, control => control.Name == "验证按钮" && control.ClickHandler == "验证端口");

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("int.TryParse(输入值, out 端口)", generated);
        Assert.Contains("端口不能为空", generated);
        Assert.Contains("端口必须是有效整数", generated);
        Assert.Contains("端口范围必须是 1 到 65535", generated);
        Assert.Contains("验证成功：端口 ", generated);
        int parseCheck = generated.IndexOf("int.TryParse(输入值, out 端口)", StringComparison.Ordinal);
        int lowerBoundCheck = generated.IndexOf("端口 < 1", StringComparison.Ordinal);
        int upperBoundCheck = generated.IndexOf("端口 > 65535", StringComparison.Ordinal);
        int successMessage = generated.IndexOf("验证成功：端口 ", StringComparison.Ordinal);
        Assert.True(parseCheck >= 0 && lowerBoundCheck > parseCheck && upperBoundCheck > lowerBoundCheck && successMessage > upperBoundCheck);
    }
}
