using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ModbusSampleTests
{
    [Fact]
    public void SampleInitializesLoopbackServerAndClientAndTranspilesModbusCalls()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ModbusTestBench");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("1.3.0", manifest.RootElement.GetProperty("Version").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("Modbus 工业通讯测试台 · 实设备 / 本地仿真", form.Title);
        Assert.All(form.Controls.Where(control => control.Type == "GroupBox"), control => Assert.Empty(control.Items));
        DesignerControlDefinition[] components = form.Controls.Where(control => control.Type == "Modbus").ToArray();
        Assert.Equal(2, components.Length);
        DesignerControlDefinition server = Assert.Single(components, control => control.Name == "ModbusServer");
        Assert.Equal("Server", server.ModbusConnectionMode);
        Assert.Equal("TCP", server.ModbusTransportType);
        Assert.Equal(1502, server.ModbusPort);
        DesignerControlDefinition client = Assert.Single(components, control => control.Name == "ModbusClient");
        Assert.Equal("Client", client.ModbusConnectionMode);
        Assert.False(client.ModbusAllowWrites);
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "读取数据");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "读线圈");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "写保持寄存器");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "写线圈");
        Assert.Contains(form.Controls, control => control.Type == "CheckBox" && control.Name == "写入授权" && !control.IsChecked);
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "读取地址" && control.Text == "100");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "目标地址输入" && !control.IsReadOnly && control.Text == "127.0.0.1");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "端口输入" && control.Text == "502");
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "传输方式输入" && control.Items == "TCP;UDP;RTU");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "连接仿真从站");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.Contains("ModbusServer.Open()", source);
        Assert.Contains("ModbusClient.Open()", source);
        Assert.DoesNotContain("ModbusServer.Close()", source);
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new ModbusComponent { ConnectionMode = \"Server\", TransportType = \"TCP\"", generated);
        Assert.Contains("new ModbusComponent { ConnectionMode = \"Client\", TransportType = \"TCP\"", generated);
        Assert.Contains("Epl_GetModbus(\"ModbusServer\").SetHoldingRegister", generated);
        Assert.Contains("Epl_GetModbus(\"ModbusClient\").ReadHoldingRegister", generated);
        Assert.Contains("Epl_GetModbus(\"ModbusClient\").TransportType = Convert.ToString", generated);
        Assert.Contains("Epl_GetModbus(\"ModbusClient\").Port = Convert.ToInt32", generated);
        Assert.Contains("Convert.ToByte", generated);
        Assert.Contains("Epl_GetControlProperty(\"写入授权\", \"IsChecked\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"写入授权\", \"IsChecked\", false)", generated);
        Assert.Contains("AllowWrites = false", generated);
        Assert.Contains("EplModbusComponents", generated);
        Assert.Contains("modbus.Dispose();", generated);
    }
}
