using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class NetworkBasicsSampleTests
{
    [Fact]
    public void NetworkSample_ParsesAndTranspilesTheLessonAndLoopbackComponents()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "NetworkBasicsDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("NetworkBasicsDemo", Path.GetFileName(sampleDirectory));
        Assert.Equal("1.2.0", manifest.RootElement.GetProperty("Version").GetString());
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());
        string catalog = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "网络通讯案例导航.md"));
        string[] networkingSamples =
        [
            "NetworkBasicsDemo", "NetworkReliabilityLab", "SiemensOpcUa", "HttpProxyDemo", "HttpResumeDownloadDemo", "FtpClientDemo",
            "MailClientDemo", "WebSocketClientDemo", "WebSocketPersistentClientDemo", "WebSocketServerDemo",
        ];
        foreach (string sample in networkingSamples)
        {
            Assert.Contains($"{sample}/README.md", catalog, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Samples", sample, "README.md")));
        }

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "TcpServer" && control.Name == "TCP服务器" && control.RemoteAddress == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Type == "TcpClient" && control.Name == "TCP客户端" && control.RemoteAddress == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "启动TCP服务器");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "TCP发送内容" && control.Text == "你好，TCP 服务器！");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "TCP一键回环");
        Assert.Contains(form.Controls, control => control.Name == "TCP目标地址" && control.Text == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Name == "TCP数据格式" && control.Text == "TEXT");
        Assert.Contains(form.Controls, control => control.Name == "UDP绑定地址" && control.Text == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Type == "FileManager" && control.Name == "调试记录文件");
        Assert.Contains(form.Controls, control => control.ClickHandler == "发送TCP");
        Assert.Contains(form.Controls, control => control.ClickHandler == "重放上次发送");
        Assert.Contains(form.Controls, control => control.Name == "TCP目标地址" && control.Text == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Name == "TCP数据格式" && control.Text == "TEXT");
        Assert.Contains(form.Controls, control => control.Name == "UDP绑定地址" && control.Text == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Type == "FileManager" && control.Name == "调试记录文件");
        Assert.Contains(form.Controls, control => control.ClickHandler == "发送TCP");
        Assert.Contains(form.Controls, control => control.ClickHandler == "重放上次发送");
        Assert.Contains(form.Controls, control => control.ClickHandler == "UDP本机回环");
        Assert.Contains(form.Controls, control => control.ClickHandler == "发送GET");
        Assert.Contains(form.Controls, control => control.Name == "请求方法" && control.Text == "PATCH");
        Assert.Contains(form.Controls, control => control.Name == "请求头");
        Assert.Contains(form.Controls, control => control.ClickHandler == "发送自定义请求");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("NetworkFunctions.ResolveHostName", generated);
        Assert.Contains("NetworkFunctions.PingHost", generated);
        Assert.Contains("NetworkFunctions.GetLocalIpAddresses()", generated);
        Assert.Contains("NetworkFunctions.HttpGetText", generated);
        Assert.Contains("NetworkFunctions.HttpPostText", generated);
        Assert.Contains("NetworkFunctions.HttpRequestText", generated);
        Assert.Contains("NetworkFunctions.HttpDownloadFile", generated);
        Assert.Contains("NetworkFunctions.UdpBroadcastText", generated);
        Assert.Contains("NetworkFunctions.UdpReceiveText", generated);
        Assert.Contains("NetworkFunctions.UdpSendHex", generated);
        Assert.Contains("NetworkFunctions.UdpReceiveHex", generated);
        Assert.Contains("NetworkFunctions.UdpLoopbackText", generated);
        Assert.Contains("NetworkFunctions.UdpLoopbackHex", generated);
        Assert.Contains("NetworkFunctions.UdpSendBytes", generated);
        Assert.Contains("NetworkFunctions.LocalTimestamp()", generated);
        Assert.Contains("Epl_GetTcpClient(\"TCP客户端\").SendBytes", generated);
        Assert.Contains("Epl_GetTcpClient(\"TCP客户端\").SendHex", generated);
        Assert.Contains("Epl_GetTcpServer(\"TCP服务器\").ReceiveHex", generated);
        Assert.Contains("last-transport.txt", generated);
        Assert.Contains("last-payload.txt", generated);
        Assert.Contains("Epl_GetTcpClient(\"TCP客户端\").SendLine", generated);
        Assert.Contains("Epl_GetTcpServer(\"TCP服务器\").DisconnectClient()", generated);
        Assert.Contains("TCP 回环完成：", generated);
        Assert.Contains("new TcpServerComponent { BindAddress = \"127.0.0.1\", Port = 19091, TimeoutMs = 3000 }", generated);
        Assert.Contains("new TcpClientComponent { RemoteAddress = \"127.0.0.1\", Port = 19091, TimeoutMs = 3000 }", generated);
        Assert.Contains("Epl_GetTcpServer(\"TCP服务器\").TimeoutMs = Convert.ToInt32", generated);
        Assert.Contains("Epl_GetTcpServer(\"TCP服务器\").WaitForClient()", generated);
        Assert.Contains("Epl_GetTcpClient(\"TCP客户端\").SendLine", generated);
        Assert.Contains("X-Request-Id: demo-1", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")), StringComparison.Ordinal);
    }
}
