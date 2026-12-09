using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 中文属性别名与“代码优先”运行优先级的回归测试。
/// 中文写法（组件.地址 / 组件.端口 / 定时器.间隔）必须转译成真实属性赋值，
/// 且代码赋值生成在设计器属性初始化之后，从而覆盖属性面板中的值。
/// </summary>
public sealed class ComponentChinesePropertyTests
{
    private static (string Generated, FormDefinition Form) Transpile(string caseName, string code)
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", caseName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        // 必须带上案例真实源码，否则窗体的 ClickHandler 校验会因为处理器不存在而失败。
        string sampleSource = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e")) + Environment.NewLine;
        var program = new Parser(new Lexer(sampleSource + code).Tokenize()).ParseProgram();
        if (caseName == "MqttTestBench")
        {
            (string multiFormGenerated, _) = EplProjectTestHelper.TranspileProject(caseName, code);
            return (multiFormGenerated, form);
        }
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        return (generated, form);
    }

    [Fact]
    public void EtherNetIpChineseAddressAndPortMapToRealProperties()
    {
        var (generated, _) = Transpile("EtherNetIPLoopback",
            "子程序 设置() { PLC.地址 = \"127.0.0.1\"; PLC.端口 = 44818; PLC.超时 = 3000; }");

        Assert.Contains("Epl_GetCipClient(\"PLC\").RemoteAddress =", generated);
        Assert.Contains("Epl_GetCipClient(\"PLC\").Port =", generated);
        Assert.Contains("Epl_GetCipClient(\"PLC\").TimeoutMs =", generated);
    }

    [Fact]
    public void ModbusChineseAddressAndPortMapToRealProperties()
    {
        var (generated, _) = Transpile("ModbusTestBench",
            "子程序 设置() { ModbusClient.地址 = \"192.168.1.10\"; ModbusClient.端口 = 1502; }");

        Assert.Contains("Epl_GetModbus(\"ModbusClient\").RemoteAddress =", generated);
        Assert.Contains("Epl_GetModbus(\"ModbusClient\").Port =", generated);
    }

    [Fact]
    public void MqttChineseAddressIsHostNotRemoteAddress()
    {
        var (generated, _) = Transpile("MqttTestBench",
            "子程序 设置() { MqttClient.地址 = \"127.0.0.1\"; MqttClient.端口 = 18883; }");

        Assert.Contains("Epl_GetMqtt(\"MqttClient\").Host =", generated);
        Assert.Contains("Epl_GetMqtt(\"MqttClient\").Port =", generated);
        Assert.DoesNotContain("Epl_GetMqtt(\"MqttClient\").RemoteAddress", generated);
    }

    [Fact]
    public void OmronChineseAddressAndPortMapToFinsProperties()
    {
        var (generated, _) = Transpile("OmronFinsDemo",
            "子程序 设置() { FinsUdp.地址 = \"10.0.0.1\"; FinsUdp.端口 = 9600; }");

        Assert.Contains("Epl_GetOmronFinsUdp(\"FinsUdp\").RemoteAddress =", generated);
        Assert.Contains("Epl_GetOmronFinsUdp(\"FinsUdp\").RemotePort =", generated);
    }

    [Fact]
    public void OpcUaChineseAddressMapsToEndpointUrl()
    {
        var (generated, _) = Transpile("SiemensOpcUa",
            "子程序 设置() { SiemensUa.地址 = \"opc.tcp://127.0.0.1:4840\"; }");

        Assert.Contains("Epl_GetOpcUaClient(\"SiemensUa\").EndpointUrl =", generated);
    }

    [Fact]
    public void TimerIntervalCanBeWrittenInCodeWithChineseAliases()
    {
        var (generated, _) = Transpile("CanBusDemo",
            "子程序 设置() { 轮询定时器.间隔 = 500; 轮询定时器.时间 = 1000; 轮询定时器.间隔 += 100; }");

        Assert.Contains("Epl_GetTimer(\"轮询定时器\").IntervalMs = Convert.ToInt32(500", generated);
        Assert.Contains("Epl_GetTimer(\"轮询定时器\").IntervalMs = Convert.ToInt32(1000", generated);
        Assert.Contains("Epl_GetTimer(\"轮询定时器\").IntervalMs + Convert.ToInt32(100", generated);
    }

    [Fact]
    public void CodeAssignmentTakesPrecedenceOverDesignerProperties()
    {
        var (generated, _) = Transpile("EtherNetIPLoopback",
            "子程序 设置() { PLC.地址 = \"127.0.0.1\"; }");

        int designerInit = generated.IndexOf("RemoteAddress = \"127.0.0.1\"", StringComparison.Ordinal);
        int codeAssignment = generated.IndexOf("Epl_GetCipClient(\"PLC\").RemoteAddress =", StringComparison.Ordinal);
        Assert.True(designerInit >= 0, "设计器属性初始化缺失。");
        Assert.True(codeAssignment > designerInit, "代码赋值必须发生在设计器初始化之后，才能覆盖属性面板的值。");
    }
}
