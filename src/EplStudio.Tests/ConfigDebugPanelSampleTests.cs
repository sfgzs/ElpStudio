using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ConfigDebugPanelSampleTests
{
    [Fact]
    public void ConfigDebugPanelUsesSandboxedJsonSettingsAndExposesLoadSaveFeedback()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ConfigDebugPanel");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("ConfigPanelData", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Equal("加载配置", form.LoadedHandler);
        Assert.Contains(form.Controls, control => control.Name == "重新加载按钮" && control.ClickHandler == "加载配置");
        Assert.Contains(form.Controls, control => control.Name == "保存按钮" && control.ClickHandler == "保存配置");
        Assert.Contains(form.Controls, control => control.Name == "安全说明" && control.Text.Contains("沙箱", StringComparison.Ordinal));

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new FileManagerComponent", generated);
        Assert.Contains(".ReadJsonValue(", generated);
        Assert.Contains(".WriteJsonValue(", generated);
        Assert.Contains("\"timeoutMs\"", generated);
        Assert.Contains("配置加载失败：", generated);
        Assert.Contains("配置保存失败：", generated);
        Assert.DoesNotContain("HttpClient", generated, StringComparison.Ordinal);
    }
}
