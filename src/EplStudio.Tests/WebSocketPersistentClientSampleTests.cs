using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WebSocketPersistentClientSampleTests
{
    [Fact]
    public void PersistentWebSocketSample_ParsesAndTranspilesDesignerComponentOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "WebSocketPersistentClientDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition component = Assert.Single(form.Controls, control => control.Type == "WebSocketClient");
        Assert.Equal("ws://127.0.0.1:19093/", component.WebSocketUrl);
        Assert.Contains(form.Controls, control => control.Name == "连接按钮" && control.ClickHandler == "连接服务器");
        Assert.Contains(form.Controls, control => control.Name == "接收按钮" && control.ClickHandler == "接收文本");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new WebSocketClientComponent { Url = \"ws://127.0.0.1:19093/\", TimeoutMs = 5000 }", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"长连接\").Connect()", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"长连接\").SendText", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"长连接\").ReceiveText()", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"长连接\").Disconnect()", generated);
        Assert.Contains("自动释放", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }
}
