using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class HttpProxySampleTests
{
    [Fact]
    public void HttpProxySample_ParsesAndTranspilesProxyCalls()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "HttpProxyDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Name == "代理地址");
        Assert.Contains(form.Controls, control => control.Name == "Get按钮" && control.ClickHandler == "发送代理GET");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("NetworkFunctions.HttpProxyRequestText", generated);
        Assert.Contains("NetworkFunctions.HttpProxyDownloadFile", generated);
        Assert.Contains("代理 GET 失败", generated);
        Assert.Contains("不要把用户名、密码或令牌", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")));
    }
}
