using System.Text.Json;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 工业通讯案例的地址、端口、超时等参数必须能在界面上编辑，并由案例代码写回组件；
/// 只改属性面板、代码不读取的旧做法不再允许回归。
/// </summary>
public sealed class IndustrialEndpointParameterTests
{
    private static string SampleDirectory(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static FormDefinition ReadForm(string name) =>
        JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(SampleDirectory(name), "forms", "MainForm.json")))!;

    private static string ReadFormSource(string name) =>
        File.ReadAllText(Path.Combine(SampleDirectory(name), "forms", "MainForm.e"));

    private static List<FormDefinition> ReadAllForms(string name)
    {
        using JsonDocument manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(SampleDirectory(name), "project.json")));
        return manifest.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(formName => JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(SampleDirectory(name), "forms", formName.GetString() + ".json")))!)
            .ToList();
    }

    [Fact]
    public void EtherNetIpTargetIsReadFromInputsAndWrittenToComponent()
    {
        FormDefinition form = ReadForm("EtherNetIPLoopback");
        Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == "目标IP输入" && !c.IsReadOnly);
        Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == "端口输入" && !c.IsReadOnly);
        Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == "超时输入" && !c.IsReadOnly);
        Assert.Contains(form.Controls, c => c.Type == "Button" && c.ClickHandler == "应用目标");

        string source = ReadFormSource("EtherNetIPLoopback");
        Assert.Contains("PLC.地址 = 地址文本;", source);
        Assert.Contains("PLC.端口 = 端口值;", source);
        Assert.Contains("PLC.超时 = 超时值;", source);
        Assert.Contains("整数.TryParse(端口文本, 端口值)", source);
        Assert.Contains("PLC.EnableLoopbackSimulatorWrites()", source);
    }

    [Fact]
    public void SiemensEndpointAndTimeoutAreAppliedFromInputs()
    {
        FormDefinition form = ReadForm("SiemensOpcUa");
        Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == "超时输入" && !c.IsReadOnly);
        string source = ReadFormSource("SiemensOpcUa");
        Assert.Contains("SiemensUa.地址 = 端点文本;", source);
        Assert.Contains("SiemensUa.超时 = 超时值;", source);
    }

    [Fact]
    public void SerialAdvancedParametersAreAppliedFromInputs()
    {
        FormDefinition form = ReadForm("SerialPortDemo");
        foreach (string name in new[] { "读超时输入", "写超时输入", "编码选择", "换行选择", "DTR流控", "RTS流控" })
            Assert.Contains(form.Controls, c => c.Name == name);

        string source = ReadFormSource("SerialPortDemo");
        Assert.Contains("串口1.ReadTimeoutMs = 读超时;", source);
        Assert.Contains("串口1.WriteTimeoutMs = 写超时;", source);
        Assert.Contains("串口1.EncodingName = 编码;", source);
        Assert.Contains("串口1.NewLine =", source);
        Assert.Contains("串口1.DtrEnable =", source);
        Assert.Contains("串口1.RtsEnable =", source);
    }

    [Fact]
    public void CanReceiveTimeoutIsAppliedFromInput()
    {
        FormDefinition form = ReadForm("CanBusDemo");
        Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == "接收超时输入" && !c.IsReadOnly);
        Assert.Contains("CAN1.ReadTimeoutMs = 超时值;", ReadFormSource("CanBusDemo"));
    }

    [Fact]
    public void ModbusSupportsRtuSerialParameters()
    {
        FormDefinition form = ReadForm("ModbusTestBench");
        foreach (string name in new[] { "串口输入", "波特率输入", "数据位输入", "校验输入", "停止位输入" })
            Assert.Contains(form.Controls, c => c.Type == "TextBox" && c.Name == name && !c.IsReadOnly);

        string source = ReadFormSource("ModbusTestBench");
        Assert.Contains("ModbusClient.SerialPortName = 控件文本(\"串口输入\");", source);
        Assert.Contains("ModbusClient.BaudRate = Convert.ToInt32(控件文本(\"波特率输入\"));", source);
        Assert.Contains("ModbusClient.DataBits = Convert.ToInt32(控件文本(\"数据位输入\"));", source);
        Assert.Contains("ModbusClient.Parity = 控件文本(\"校验输入\");", source);
        Assert.Contains("ModbusClient.StopBits = 控件文本(\"停止位输入\");", source);
        Assert.Contains("\"TCP;UDP;RTU\"", File.ReadAllText(Path.Combine(SampleDirectory("ModbusTestBench"), "forms", "MainForm.json")));
    }

    [Fact]
    public void OmronFinsAppliesAllConnectionParameters()
    {
        FormDefinition form = ReadForm("OmronFinsDemo");
        Assert.Contains(form.Controls, c => c.Type == "Button" && c.ClickHandler == "应用参数");
        string source = ReadFormSource("OmronFinsDemo");
        Assert.Contains("FinsUdp.端口 = 端口值;", source);
        Assert.Contains("FinsTcp.端口 = 端口值;", source);
        Assert.Contains("FinsUdp.DestinationNode = 目标节点值;", source);
        Assert.Contains("FinsTcp.ServiceId = 服务ID值;", source);
        Assert.Contains("整数.TryParse(控件文本(\"端口\"), 端口值)", source);
    }

    [Fact]
    public void MqttBrokerAndClientEndpointsComeFromInputs()
    {
        List<FormDefinition> forms = ReadAllForms("MqttTestBench");
        var controls = forms.SelectMany(form => form.Controls).ToList();
        foreach (string name in new[]
                 {
                     "代理地址输入", "代理端口输入", "客户端地址输入", "客户端端口输入",
                     "客户端标识输入", "订阅主题输入", "发布主题输入"
                 })
            Assert.Contains(controls, c => c.Type == "TextBox" && c.Name == name && !c.IsReadOnly);
        Assert.Contains(controls, c => c.Type == "Button" && c.ClickHandler == "应用连接参数");

        string source = ReadFormSource("MqttTestBench");
        Assert.Contains("MqttBroker.地址 = 主机;", source);
        Assert.Contains("MqttBroker.端口 = 端口值;", source);
        Assert.Contains("MqttClient.地址 = 主机;", source);
        Assert.Contains("MqttClient.端口 = 端口值;", source);
        Assert.Contains("MqttClient.ClientId = 客户端ID;", source);
        Assert.Contains("MqttRpcServer.ClientId = 客户端ID + \"-rpc\";", source);
        Assert.Contains("MqttClient.Subscribe(订阅主题);", source);
        Assert.Contains("MqttClient.Publish(主题", source);
    }
}
