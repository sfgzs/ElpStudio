using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class HttpResumeDownloadSampleTests
{
    [Fact]
    public void HttpResumeSample_ParsesAndTranspilesResumeDownloadCommands()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "HttpResumeDownloadDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Name == "直连续传" && control.ClickHandler == "开始直连续传");
        Assert.Contains(form.Controls, control => control.Name == "代理续传" && control.ClickHandler == "开始代理续传");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("NetworkFunctions.HttpResumeDownloadFile", generated);
        Assert.Contains("NetworkFunctions.HttpProxyResumeDownloadFile", generated);
        Assert.Contains("断点续传下载失败", generated);
    }
}
