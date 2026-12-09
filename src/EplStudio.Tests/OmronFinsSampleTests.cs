using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class OmronFinsSampleTests
{
    [Fact]
    public void SampleDefinesUdpTcpComponentsAndExplicitWriteAuthorization()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Samples", "OmronFinsDemo");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "project.json")));
        Assert.Equal("欧姆龙 FINS UDP/TCP 教学案例", project.RootElement.GetProperty("Name").GetString());
        Assert.Equal("1.3.0", project.RootElement.GetProperty("Version").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(Path.Combine(directory, "forms", "MainForm.json")))!;
        DesignerControlDefinition udp = Assert.Single(form.Controls, control => control.Type == "OmronFinsUdp");
        DesignerControlDefinition tcp = Assert.Single(form.Controls, control => control.Type == "OmronFinsTcp");
        Assert.False(udp.OmronFinsAllowWrites);
        Assert.False(tcp.OmronFinsAllowWrites);
        Assert.Equal("127.0.0.1", udp.OmronFinsRemoteAddress);
        Assert.Equal(9600, udp.OmronFinsPort);
        Assert.Contains(form.Controls, control => control.Type == "CheckBox" && control.Name == "写入授权" && !control.IsChecked);
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "传输方式" && control.Items == "UDP;TCP");
        Assert.Contains(form.Controls, control => control.Type == "GroupBox" && control.Name == "读取测试框");
        Assert.Contains(form.Controls, control => control.Type == "GroupBox" && control.Name == "写入测试框");
        Assert.Contains(form.Controls, control => control.Type == "TabControl" && control.Name == "教学分页");
        Assert.Contains(form.Controls, control => control.Type == "RadioButton" && control.Name == "十六进制输出");
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "读取类型" && control.Items.Contains("REAL"));
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "写入类型" && control.Items.Contains("DINT"));
        Assert.Equal(form.Controls.Count, form.Controls.Select(control => control.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(form.Controls, control => control.ParentName == "教学分页" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.ParentName == "教学分页" && control.ParentTabIndex == 2);

        Assert.Contains(form.Controls, control => control.Name == "地址示例TIM" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例CNT" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例IR" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例DR" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例CF" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例CIO位" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "地址示例EMBank" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "批量读按钮" && control.ClickHandler == "批量读字");
        Assert.Contains(form.Controls, control => control.Name == "统计文本");
        Assert.Contains(form.Controls, control => control.Name == "操作日志");

        string source = File.ReadAllText(Path.Combine(directory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(directory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        TranspileResult result = new CSharpTranspiler().Transpile(program, form);

        Assert.Contains("new OmronFinsUdpComponent", result.CSharp);
        Assert.Contains("new OmronFinsTcpComponent", result.CSharp);
        Assert.Contains("Epl_GetOmronFinsUdp", result.CSharp);
        Assert.Contains("Epl_GetOmronFinsTcp", result.CSharp);
        Assert.Contains("连接设备", source);
        Assert.Contains("读取设备", source);
        Assert.Contains("写入设备", source);
        Assert.Contains("回读值", source);
        Assert.Contains("写入已确认", source);
        Assert.Contains("BOOL 写入校验失败", result.CSharp);
        Assert.Contains("当前连接参数", source);
        Assert.Contains("连接参数已更改", source);
        Assert.Contains("格式化字十六进制", source);
        Assert.DoesNotContain("Convert.ToString(字, 16)", source);
        Assert.Contains(".AllowWrites = Convert.ToBoolean(false", result.CSharp);
        Assert.Contains(".DestinationNode = Convert.ToByte", result.CSharp);
        Assert.Contains(".RemoteAddress = Convert.ToString", result.CSharp);
        Assert.Contains(".TimeoutMs = Convert.ToInt32", result.CSharp);
        Assert.Contains("格式化字十六进制", result.CSharp);
        Assert.Contains(".ReadBoolean(", result.CSharp);
        Assert.Contains(".ReadInt16(", result.CSharp);
        Assert.Contains(".ReadUInt32(", result.CSharp);
        Assert.Contains(".ReadSingle(", result.CSharp);
        Assert.Contains(".WriteBoolean(", result.CSharp);
        Assert.Contains("OmronFinsDataTypes.ParseBoolean(值)", result.CSharp);
        Assert.Contains(".WriteInt32(", result.CSharp);
        Assert.Contains(".WriteSingle(", result.CSharp);
        Assert.Contains("PLC 已返回写入成功应答，但回读失败", result.CSharp);
    }
}
