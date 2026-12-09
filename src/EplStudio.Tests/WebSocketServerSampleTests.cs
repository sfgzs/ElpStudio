using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WebSocketServerSampleTests
{
    [Fact]
    public void WebSocketServerSample_ParsesAndTranspilesServerAndClientComponents()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "WebSocketServerDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition server = Assert.Single(form.Controls, control => control.Type == "WebSocketServer");
        Assert.Equal("127.0.0.1", server.WebSocketServerBindAddress);
        Assert.Equal(19094, server.WebSocketServerPort);
        Assert.Contains(form.Controls, control => control.Type == "WebSocketClient" && control.WebSocketUrl == "ws://127.0.0.1:19094/");
        Assert.Contains(form.Controls, control => control.Name == "启动服务" && control.ClickHandler == "启动服务端");
        Assert.Contains(form.Controls, control => control.Name == "处理请求" && control.ClickHandler == "处理请求");
        Assert.Contains(form.Controls, control => control.Name == "停止服务" && control.ClickHandler == "停止服务端");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new WebSocketServerComponent { BindAddress = \"127.0.0.1\", Port = 19094, TimeoutMs = 5000 }", generated);
        Assert.Contains("Epl_GetWebSocketServer(\"服务端\").Start()", generated);
        Assert.Contains("Epl_GetWebSocketServer(\"服务端\").WaitForClient()", generated);
        Assert.Contains("Epl_GetWebSocketServer(\"服务端\").ReceiveText()", generated);
        Assert.Contains("Epl_GetWebSocketServer(\"服务端\").SendText", generated);
        Assert.Contains("Epl_GetWebSocketServer(\"服务端\").Stop()", generated);
        Assert.Contains("自动释放", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }
}
