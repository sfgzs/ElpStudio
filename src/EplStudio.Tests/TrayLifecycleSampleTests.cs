using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class TrayLifecycleSampleTests
{
    [Fact]
    public void TrayLifecycleSampleHasExplicitRestoreExitAndVisibleDisclosure()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "TrayLifecycleDemo");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("TrayLifecycleDemo", project.RootElement.GetProperty("Name").GetString());
        Assert.Equal("1.2.0", project.RootElement.GetProperty("Version").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Name == "常驻说明" && control.Text.Contains("关闭此窗口会隐藏到托盘", StringComparison.Ordinal));
        Assert.Contains(form.Controls, control => control.Name == "退出按钮" && control.ClickHandler == "退出应用");
        Assert.Contains(form.Controls, control => control.Name == "信息图标按钮" && control.ClickHandler == "使用信息图标");
        Assert.Contains(form.Controls, control => control.Name == "默认图标按钮" && control.ClickHandler == "使用默认图标");
        Assert.Contains(form.Controls, control => control.Name == "图标说明" && control.Text.Contains("自行添加", StringComparison.Ordinal));

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        int trayEnableCall = generated.IndexOf("Epl_EnableTray(Convert.ToString(\"MainForm\"", StringComparison.Ordinal);
        int closeToTrayCall = generated.IndexOf("Epl_CloseToTray(Convert.ToString(\"MainForm\"", StringComparison.Ordinal);
        Assert.True(trayEnableCall >= 0 && closeToTrayCall > trayEnableCall);
        Assert.Contains("resources\\\\Icons\\\\EplStudio.ico", generated);
        Assert.Contains("EplApplicationIconPath = Path.GetFullPath", generated);
        Assert.Contains("if (File.Exists(EplApplicationIconPath)) return new System.Drawing.Icon(EplApplicationIconPath);", generated);
        Assert.Contains("Epl_AddTrayMenuItem(\"显示主窗口\", () => Epl_显示窗口())", generated);
        Assert.Contains("Epl_AddTrayMenuItem(\"隐藏主窗口\", () => Epl_隐藏窗口())", generated);
        Assert.Contains("Epl_AddTrayMenuItem(\"恢复软件图标\", () => Epl_使用默认图标())", generated);
        Assert.Contains("Epl_AddTrayMenuItem(\"退出应用\", () => Epl_退出应用())", generated);
        Assert.Contains("Epl_AddTrayMenuSeparator();", generated);
        Assert.Contains("trayIcon.DoubleClick", generated);
        Assert.DoesNotContain("menu.Items.Add(\"显示\"", generated);
        Assert.DoesNotContain("menu.Items.Add(\"退出\"", generated);
        Assert.Contains("Epl_SetTrayIcon(\"information\")", generated);
        Assert.Contains("Epl_SetTrayIcon(\"warning\")", generated);
        Assert.Contains("Epl_SetTrayIcon(\"error\")", generated);
        Assert.Contains("Epl_SetTrayIcon(\"default\")", generated);
        Assert.Contains("case \"warning\": case \"警告\"", generated);
        Assert.Contains("window.Closed += (_, _) => { trayIcon.Visible = false; trayIcon.Dispose(); menu.Dispose();", generated);
        Assert.Contains("Epl_PerformWindowAction(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"退出\")", generated);
    }
}
