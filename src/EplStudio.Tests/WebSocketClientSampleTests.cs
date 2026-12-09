using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WebSocketClientSampleTests
{
    [Fact]
    public void WebSocketSample_ParsesAndTranspilesManualRequestAction()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "WebSocketClientDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("初始化", form.LoadedHandler);
        Assert.Contains(form.Controls, control => control.Name == "发送按钮" && control.ClickHandler == "发送请求");
        Assert.Contains(form.Controls, control => control.Name == "服务器地址");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("WebSocketFunctions.RequestText", generated);
        Assert.Contains("WebSocket 请求失败", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e")));
        Assert.Contains("1 MiB", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }
}
