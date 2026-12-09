using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WindowsStartupSampleTests
{
    [Fact]
    public void StartupSampleIsUserInitiatedAndDocumentsAllScopes()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "WindowsStartupDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("1.2.1", manifest.RootElement.GetProperty("Version").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("Windows 开机自启管理 · 明确授权 / 可撤销", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "写入当前用户注册表");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "写入全部用户注册表");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "写入启动文件夹");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "取消当前用户自启");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "取消全部用户自启");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "查询进程快照演示");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.True(string.IsNullOrEmpty(form.LoadedHandler), "Opening the sample must not silently enable startup.");
        Assert.Contains("示例_设置当前用户自启()", source);
        Assert.Contains("示例_设置全部用户自启()", source);
        Assert.DoesNotContain("变量 自启注册表项", source);
        Assert.DoesNotContain("变量 自启项目名称", source);
        Assert.Contains("注册表写入文本(\"HKCU\", \"Software\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Run\", \"WindowsStartupDemo\"", source, StringComparison.Ordinal);
        Assert.Contains("注册表删除值(\"HKLM\", \"Software\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Run\", \"WindowsStartupDemo\")", source, StringComparison.Ordinal);
        Assert.Contains("示例_设置启动文件夹自启()", source);
        Assert.Contains("示例_取消当前用户自启()", source);
        Assert.Contains("示例_取消全部用户自启()", source);
        Assert.Contains("示例_运行受控进程演示()", source);
        Assert.Contains("示例_运行进程超时演示()", source);
        Assert.Contains("查询进程快照演示()", source);
        Assert.Contains("引用 main;", source);

        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        Assert.Contains("WindowsSystemSupport.WriteRegistryString", generated);
        Assert.Contains("WindowsSystemSupport.DeleteRegistryValue", generated);
        Assert.Contains("WindowsSystemSupport.GetSpecialFolderPath", generated);
        Assert.Contains("WindowsSystemSupport.CreateShortcut", generated);
        Assert.Contains("WindowsSystemSupport.DeleteShortcut", generated);
        Assert.Contains("WindowsStartupDemo", generated);
        Assert.Contains("ProcessDiagnostics.GetProcessSnapshot", generated);
        Assert.Contains("ProcessDiagnostics.RunToCompletion", generated);
    }

    [Fact]
    public void WindowsSystemSupportCallsAreAvailableOutsideFormPrograms()
    {
        ProgramNode program = new Parser(new Lexer(
            "注册表读取文本(\"HKCU\", \"Software\\\\Demo\", \"Name\", \"Guest\"); " +
            "注册表写入文本(\"HKCU\", \"Software\\\\Demo\", \"Name\", \"Alice\"); " +
            "注册表读取整数(\"HKCU\", \"Software\\\\Demo\", \"Count\", 3); " +
            "注册表写入整数(\"HKCU\", \"Software\\\\Demo\", \"Count\", 4); " +
            "注册表值存在(\"HKCU\", \"Software\\\\Demo\", \"Name\"); " +
            "注册表删除值(\"HKCU\", \"Software\\\\Demo\", \"Name\"); " +
            "取特殊目录(\"启动\"); 取执行文件名(); " +
            "创建快捷方式(\"link.lnk\", \"target.exe\"); 删除快捷方式(\"link.lnk\");"
        ).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, new FormDefinition()).CSharp;

        Assert.Contains("WindowsSystemSupport.ReadRegistryString", generated);
        Assert.Contains("WindowsSystemSupport.WriteRegistryString", generated);
        Assert.Contains("WindowsSystemSupport.ReadRegistryInteger", generated);
        Assert.Contains("WindowsSystemSupport.WriteRegistryInteger", generated);
        Assert.Contains("WindowsSystemSupport.RegistryValueExists", generated);
        Assert.Contains("WindowsSystemSupport.DeleteRegistryValue", generated);
        Assert.Contains("WindowsSystemSupport.GetSpecialFolderPath", generated);
        Assert.Contains("WindowsSystemSupport.GetExecutablePath()", generated);
        Assert.Contains("WindowsSystemSupport.CreateShortcut", generated);
        Assert.Contains("WindowsSystemSupport.DeleteShortcut", generated);
    }

    [Fact]
    public void WindowsRegistrySupportRejectsUnknownRoots()
    {
        Assert.Throws<ArgumentException>(() =>
            EplStudio.Runtime.WindowsSystemSupport.ReadRegistryString("INVALID", "Software\\Demo", "Name"));
    }
}
