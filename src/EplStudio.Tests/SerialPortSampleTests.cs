using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using System.Text.Json;
using Xunit;

namespace EplStudio.Tests;

public sealed class SerialPortSampleTests
{
    [Fact]
    public void SerialPortSample_ParsesAndTranspilesConfiguredComponentAndReceivedHandler()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "SerialPortDemo");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("1.1.0", project.RootElement.GetProperty("Version").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition portSelector = Assert.Single(form.Controls, control => control.Type == "ComboBox" && control.Name == "端口选择");
        Assert.Equal(0, portSelector.SelectedIndex);
        Assert.Contains(form.Controls, control => control.Name == "使用提示" && control.Text.Contains("从下拉框选择", StringComparison.Ordinal));
        Assert.DoesNotContain(form.Controls, control => control.Name == "可用端口列表");
        DesignerControlDefinition serialPort = Assert.Single(form.Controls, control => control.Type == "SerialPort");
        Assert.Equal("COM1", serialPort.SerialPortName);
        Assert.Equal(9600, serialPort.SerialBaudRate);
        Assert.Equal(8, serialPort.SerialDataBits);
        Assert.Equal("None", serialPort.SerialParity);
        Assert.Equal("One", serialPort.SerialStopBits);
        Assert.Equal("收到数据", serialPort.SerialReceivedHandler);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e")) + Environment.NewLine +
            "串口1.BaudRate = 19200; 文本 可用端口 = 串口1.AvailablePortNames; 文本[] 可用端口数组 = 串口1.AvailablePortNamesArray; 串口1.ClearInputBuffer(); 串口1.ReadLine();";
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new SerialPortComponent { PortName = \"COM1\", BaudRate = 9600, DataBits = 8, Parity = \"None\", StopBits = \"One\", Handshake = \"None\"", generated);
        Assert.Contains("Epl_GetSerialPort(\"串口1\").AvailablePortNamesArray", generated);
        Assert.Contains("Epl_SetControlProperty(\"端口选择\", \"ItemsSource\", Epl_GetSerialPort(\"串口1\").AvailablePortNamesArray);", generated);
        Assert.Contains("Epl_GetSerialPort(\"串口1\").PortName = Convert.ToString", generated);
        Assert.Contains("Epl_SetControlProperty(\"端口选择\", \"SelectedIndex\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"端口选择\", \"IsEnabled\", false);", generated);
        Assert.Contains("Epl_SetControlProperty(\"端口选择\", \"IsEnabled\", true);", generated);
        Assert.Contains("eplSerialPort", generated);
        Assert.Contains("new Action(() => Epl_收到数据())", generated);
        Assert.Contains("Epl_GetSerialPort(\"串口1\").WriteLine", generated);
        Assert.Contains("Epl_GetSerialPort(\"串口1\").SendHex", generated);
        Assert.Contains("SerialPortComponent serialPort = EplSerialPorts[key]", generated);
        Assert.Contains("serialPort.Dispose();", generated);
        Assert.Contains("ReadExistingText()", generated);
    }
}
