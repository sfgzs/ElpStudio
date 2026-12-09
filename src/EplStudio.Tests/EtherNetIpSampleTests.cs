using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using System.Text.Json;
using Xunit;

namespace EplStudio.Tests;

public sealed class EtherNetIpSampleTests
{
    [Fact]
    public void ExternalSimulatorSampleUsesLocal44818AndOptInWrites()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "EtherNetIPLoopback");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition component = Assert.Single(form.Controls, control => control.Type == "CipCommunication");
        DesignerControlDefinition readAddress = Assert.Single(form.Controls, control => control.Name == "读取地址");
        DesignerControlDefinition writeAddress = Assert.Single(form.Controls, control => control.Name == "写入地址");
        DesignerControlDefinition writeCapacity = Assert.Single(form.Controls, control => control.Name == "写入容量");
        DesignerControlDefinition addressExamples = Assert.Single(form.Controls, control => control.Name == "地址示例列表");
        Assert.Equal("EtherNet/IP 仿真器读写教学案例", form.Title);
        Assert.Equal("A1[0]", readAddress.Text);
        Assert.Equal("B", writeAddress.Text);
        Assert.Equal("100", writeCapacity.Text);
        Assert.Contains("B — DINT", addressExamples.Items, StringComparison.Ordinal);
        Assert.DoesNotContain("Program:MainProgram.Counter", addressExamples.Items, StringComparison.Ordinal);
        Assert.Equal("127.0.0.1", component.RemoteAddress);
        Assert.Equal(44818, component.Port);
        Assert.False(component.AllowWrites);
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("2.6.0", project.RootElement.GetProperty("Version").GetString());
        Assert.Contains(form.Controls, control => control.Name == "连接按钮" && control.ClickHandler == "连接");
        Assert.Contains(form.Controls, control => control.Name == "启用写入按钮" && control.ClickHandler == "启用写入");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        TranspileResult result = new CSharpTranspiler().Transpile(program, form);

        Assert.Contains("new CipTagComponent { RemoteAddress = \"127.0.0.1\", Port = 44818, TimeoutMs = 3000, BoolAsInt = false, AllowWrites = false }", result.CSharp);
        Assert.Contains(".ReadBoolTag(标签)", result.CSharp);
        Assert.Contains(".ReadSInt8Tag(标签)", result.CSharp);
        Assert.Contains(".ReadInt16Tag(标签)", result.CSharp);
        Assert.Contains(".ReadInt32Tag(标签)", result.CSharp);
        Assert.Contains(".ReadSingleTag(标签)", result.CSharp);
        Assert.Contains(".ReadByteTag(标签)", result.CSharp);
        Assert.Contains(".ReadUInt16Tag(标签)", result.CSharp);
        Assert.Contains(".ReadInt64Tag(标签)", result.CSharp);
        Assert.Contains(".ReadStringTag(标签, \"UTF-8\")", result.CSharp);
        Assert.Contains(".DescribeTag(标签, Convert.ToUInt16(元素数, CultureInfo.CurrentCulture))", result.CSharp);
        Assert.Contains("EnableLoopbackSimulatorWrites()", result.CSharp);
        Assert.Contains("Epl_CipWriteInt16(\"PLC\", 标签, 目标值)", result.CSharp);
        Assert.Contains("Epl_CipWriteSingle(\"PLC\", 标签, 目标值)", result.CSharp);
        Assert.Contains("Epl_CipWriteByte(\"PLC\", 标签, 目标值)", result.CSharp);
        Assert.Contains("Epl_CipWriteUInt16(\"PLC\", 标签, 目标值)", result.CSharp);
        Assert.Contains("Epl_CipWriteInt64(\"PLC\", 标签, 目标值)", result.CSharp);
        Assert.Contains("Epl_CipWriteString(\"PLC\", 标签, 目标值, \"ASCII\", 容量)", result.CSharp);
        foreach (string handler in new[] { "写BOOL真", "写BOOL假", "写SINT", "写INT", "写DINT", "写REAL", "写BYTE", "写USHORT", "写LONG", "写STRING" })
        {
            int start = source.IndexOf($"子程序 {handler}()", StringComparison.Ordinal);
            Assert.True(start >= 0, $"Missing write handler {handler}.");
            int end = source.IndexOf("子程序 ", start + 1, StringComparison.Ordinal);
            if (end < 0) end = source.Length;
            string body = source[start..end];
            int enable = body.IndexOf("PLC.EnableLoopbackSimulatorWrites();", StringComparison.Ordinal);
            int write = body.IndexOf("PLC.Write", StringComparison.Ordinal);
            Assert.True(enable >= 0 && write > enable, $"{handler} must enable local simulator writes before sending its write request.");
        }
        Assert.Contains("写入并回读通过", source);
        Assert.Contains("不再依赖属性面板", form.Controls.Single(control => control.Name == "顶部说明").Text);
        Assert.DoesNotContain("44819", source);
        Assert.DoesNotContain("LocalSimulator", source);
        Assert.False(File.Exists(Path.Combine(sampleDirectory, "LocalSimulator", "LocalSimulator.csproj")));
    }
}
