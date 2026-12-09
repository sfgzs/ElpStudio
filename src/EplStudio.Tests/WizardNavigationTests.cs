using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WizardNavigationTests
{
    [Fact]
    public void WizardCommandsValidateTabControlAndGenerateBoundedNavigation()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition { Type = "TabControl", Name = "步骤向导", Items = "开始;确认", SelectedIndex = 0 },
                new DesignerControlDefinition { Type = "Button", Name = "普通按钮" },
            },
        };
        ProgramNode program = new Parser(new Lexer(
            "设置向导模式(\"步骤向导\", 真); " +
            "变量 前进 = 向导下一步(\"步骤向导\"); " +
            "变量 后退 = 向导上一步(\"步骤向导\"); " +
            "变量 跳转 = 向导跳转到页(\"步骤向导\", 1); " +
            "变量 当前 = 向导当前页(\"步骤向导\"); " +
            "变量 总数 = 向导页数(\"步骤向导\");"
        ).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_SetWizardMode(\"步骤向导\", Convert.ToBoolean(true, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("Epl_MoveWizardPage(\"步骤向导\", 1)", generated);
        Assert.Contains("Epl_MoveWizardPage(\"步骤向导\", -1)", generated);
        Assert.Contains("Epl_GoToWizardPage(\"步骤向导\", Convert.ToInt32(1, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("Epl_GetWizardPageIndex(\"步骤向导\")", generated);
        Assert.Contains("Epl_GetWizardPageCount(\"步骤向导\")", generated);
        Assert.Contains("nextIndex >= tabs.Items.Count) return false;", generated);
        Assert.Contains("pageIndex < 0 || pageIndex >= tabs.Items.Count) return false;", generated);
        Assert.Contains("item.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible", generated);

        TranspileException wrongControl = Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            new Parser(new Lexer("向导下一步(\"普通按钮\");").Tokenize()).ParseProgram(), form));
        Assert.Contains("不是 TabControl", wrongControl.Message);
    }

    [Fact]
    public void TabControlPagesAreRealContainersWithoutPlaceholderContent()
    {
        var form = new FormDefinition
        {
            Controls =
            {
                new DesignerControlDefinition { Type = "TabControl", Name = "页面", Items = "第一步;第二步", SelectedIndex = 0 },
                new DesignerControlDefinition { Type = "Button", Name = "第二页按钮", Text = "继续", ParentName = "页面", ParentTabIndex = 1, X = 12, Y = 16 },
            },
        };
        ProgramNode program = new Parser(new Lexer(string.Empty).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains($"new TabItem {{ Header = \"第一步\", Content = new Canvas(), Foreground = (Brush)new BrushConverter().ConvertFromString(\"{DesignerDefaults.FormForeground}\")! }}", generated);
        Assert.DoesNotContain("第一步 内容", generated, StringComparison.Ordinal);
        Assert.Contains(", \"页面\", 12, 16, 1, -1, -1, 1, 1, Dock.Left);", generated);
    }

    [Fact]
    public void WizardTeachingSampleLoadsAndTranspiles()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "WizardDemo");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("WizardDemo", project.RootElement.GetProperty("Name").GetString());
        Assert.Equal("1.0.1", project.RootElement.GetProperty("Version").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_SetWizardMode(\"步骤向导\", Convert.ToBoolean(true, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("Epl_MoveWizardPage(\"步骤向导\", 1)", generated);
        Assert.Contains("Epl_MoveWizardPage(\"步骤向导\", -1)", generated);
        Assert.Contains("Epl_GoToWizardPage(\"步骤向导\", Convert.ToInt32(2, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("Epl_更新向导状态", generated);
        Assert.Contains("new TabControl", generated);
        Assert.Contains($"new TabItem {{ Header = \"准备\", Content = new Canvas(), Foreground = (Brush)new BrushConverter().ConvertFromString(\"{DesignerDefaults.FormForeground}\")! }}", generated);
        Assert.Contains($"Foreground = (Brush)new BrushConverter().ConvertFromString(\"{DesignerDefaults.FormForeground}\")!", generated);
        Assert.DoesNotContain("Foreground = eplWindow.Foreground", generated);
        Assert.DoesNotContain("准备 内容", generated, StringComparison.Ordinal);
        Assert.Contains(", \"步骤向导\", 24, 20, 0, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Contains(", \"步骤向导\", 24, 20, 1, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Contains(", \"步骤向导\", 24, 20, 2, -1, -1, 1, 1, Dock.Left);", generated);
        Assert.Equal(3, form.Controls.Count(control => control.ParentName == "步骤向导" && control.ParentTabIndex == 0));
        Assert.Equal(4, form.Controls.Count(control => control.ParentName == "步骤向导" && control.ParentTabIndex == 1));
        Assert.Equal(2, form.Controls.Count(control => control.ParentName == "步骤向导" && control.ParentTabIndex == 2));
        Assert.Contains("开始前准备", generated);
        Assert.Contains("任务名称输入", generated);
        Assert.Contains("流程已完成", generated);
    }
}
