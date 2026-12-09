using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class SiemensOpcUaSampleTests
{
    [Fact]
    public void SiemensSampleUsesRealOpcUaClientAndExplicitlyAuthorizedWrites()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "SiemensOpcUa");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition client = Assert.Single(form.Controls, control => control.Type == "OpcUaClient");
        Assert.Equal("Siemens OPC UA 读写教学案例", form.Title);
        Assert.Equal("opc.tcp://127.0.0.1:4840", client.OpcUaEndpointUrl);
        Assert.Equal(5000, client.TimeoutMs);
        Assert.False(client.AllowWrites);
        Assert.Contains(form.Controls, control => control.Name == "连接按钮" && control.ClickHandler == "连接");
        Assert.Contains(form.Controls, control => control.Name == "启动模拟服务器按钮" && control.ClickHandler == "启动本机模拟服务器");
        Assert.Contains(form.Controls, control => control.Name == "停止模拟服务器按钮" && control.ClickHandler == "停止本机模拟服务器");
        Assert.Contains(form.Controls, control => control.Name == "浏览节点按钮" && control.ClickHandler == "浏览节点");
        Assert.Contains(form.Controls, control => control.Name == "订阅节点按钮" && control.ClickHandler == "订阅节点");
        Assert.Contains(form.Controls, control => control.Name == "取消订阅按钮" && control.ClickHandler == "取消订阅");
        Assert.Contains(form.Controls, control => control.Name == "启用写入按钮" && control.ClickHandler == "显式启用写入");
        // 代码里的“更新统计”会写这个控件；窗体必须真实声明，否则运行到 Loaded 时才会崩。
        Assert.Contains(form.Controls, control => control.Name == "统计文本" && control.Type == "TextBlock");

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("1.1.1", project.RootElement.GetProperty("Version").GetString());

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new OpcUaClientComponent { EndpointUrl = \"opc.tcp://127.0.0.1:4840\", TimeoutMs = 5000, UseSecurity = false, TrustServerCertificate = false, AllowWrites = false }", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").Connect()", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").StartDemoServer()", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").StopDemoServer()", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").ReadBool(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").ReadInt32(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").ReadString(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").BrowseNodeDescriptions(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").SubscribeToControl(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty, (global::System.Action<global::EplStudio.Runtime.Communication.OpcUaValueChangedEventArgs>)(change =>", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").Unsubscribe(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").WriteValue(Convert.ToString(nodeId, CultureInfo.CurrentCulture) ?? string.Empty, true)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").AllowWrites = Convert.ToBoolean(true, CultureInfo.CurrentCulture)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").Disconnect()", generated);
        Assert.Contains("127.0.0.1:4840", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")), StringComparison.Ordinal);
        Assert.Contains("只绑定", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")), StringComparison.Ordinal);
        Assert.DoesNotContain("Simulator", source, StringComparison.OrdinalIgnoreCase);
    }
}
