using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using System.Text.Json;
using Xunit;

namespace EplStudio.Tests;

public sealed class CanBusSampleTests
{
    [Fact]
    public void CanBusSample_ParsesAndTranspilesReceiveOnlyPcanConfiguration()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "CanBusDemo");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition canBus = Assert.Single(form.Controls, control => control.Type == "CanBus");
        Assert.Equal("PCAN_USBBUS1", canBus.CanBusChannel);
        Assert.Equal(500, canBus.CanBusBitrateKbps);
        Assert.False(canBus.CanBusAllowTransmit);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new CanBusComponent { Channel = \"PCAN_USBBUS1\", BitrateKbps = 500, ReadTimeoutMs = 1000, AllowTransmit = false }", generated);
        Assert.Contains("Epl_GetCanBus(\"CAN1\").TryReceive()", generated);
        Assert.Contains("CanBusComponent canBus = EplCanBuses[key]", generated);
        Assert.Contains("canBus.Dispose();", generated);
        Assert.Contains("Dispatcher.BeginInvoke(new Action(() =>", generated);
        Assert.Contains("Epl_轮询帧();", generated);
        // 组件默认仍为只读（AllowTransmit = false）；教学发送演示在发送前临时启用、发送后立即恢复只读。
        Assert.Contains("new CanBusComponent { Channel = \"PCAN_USBBUS1\", BitrateKbps = 500, ReadTimeoutMs = 1000, AllowTransmit = false }", generated);
        Assert.Contains("Epl_GetCanBus(\"CAN1\").AllowTransmit = Convert.ToBoolean(true, CultureInfo.CurrentCulture);", generated);
        Assert.Contains("Epl_GetCanBus(\"CAN1\").AllowTransmit = Convert.ToBoolean(false, CultureInfo.CurrentCulture);", generated);
        Assert.Contains("Epl_GetCanBus(\"CAN1\").SendFrame(", generated);
        Assert.Contains("Epl_GetCanBus(\"CAN1\").SendExtendedFrame(", generated);
    }
}
