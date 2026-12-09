using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class DeviceParameterAssistantSampleTests
{
    [Fact]
    public void DeviceParameterAssistantRoutesControlsToTheirTabPagesAndStaysOffline()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "DeviceParameterAssistant");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition tabs = Assert.Single(form.Controls, control => control.Type == "TabControl");
        Assert.Equal(0, tabs.SelectedIndex);
        Assert.Equal(3, tabs.Items.Split(';').Length);
        Assert.Equal("DeviceParameterData", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Name == "设备地址输入" && control.ParentTabIndex == 0);
        Assert.Contains(form.Controls, control => control.Name == "通信超时输入" && control.ParentTabIndex == 1);
        Assert.Contains(form.Controls, control => control.Name == "报警阈值输入" && control.ParentTabIndex == 2);

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("tabs.Items[parentTabIndex] is TabItem { Content: Canvas tabCanvas }", generated);
        Assert.Contains("\"参数页\", 24, 24, 0, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Contains("\"参数页\", 24, 24, 1, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Contains("\"参数页\", 24, 24, 2, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Contains(".ReadJsonValue(", generated);
        Assert.Contains(".WriteJsonValue(", generated);
        Assert.DoesNotContain("new ModbusComponent", generated);
        Assert.DoesNotContain("new SerialPortComponent", generated);
        Assert.DoesNotContain("new TcpClientComponent(", generated);
    }

    [Fact]
    public void TranspilerRejectsNestedControlWithOutOfRangeTabPageIndex()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition { Type = "TabControl", Name = "Pages", Items = "One;Two", SelectedIndex = 0 },
                new DesignerControlDefinition { Type = "TextBox", Name = "InvalidPageControl", ParentName = "Pages", ParentTabIndex = 2 },
            },
        };
        ProgramNode program = new Parser(new Lexer(string.Empty).Tokenize()).ParseProgram();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("InvalidPageControl", error.Message);
        Assert.Contains("索引 2 超出范围", error.Message);
    }
}
