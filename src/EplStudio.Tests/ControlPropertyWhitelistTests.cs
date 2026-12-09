using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 工业看板属性白名单：布局 / 外观 / 范围 / 只读 / 可见性 / 边框 / 数据源
/// 可以从 EPL 代码读写（中文别名与英文名都映射到同一属性）。
/// </summary>
public sealed class ControlPropertyWhitelistTests
{
    private static FormDefinition FormWith(params DesignerControlDefinition[] controls)
    {
        var form = new FormDefinition { Name = "MainForm" };
        foreach (DesignerControlDefinition control in controls)
            form.Controls.Add(control);
        return form;
    }

    private static TranspileResult Tpl(string src, FormDefinition form) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram(), form);

    private static FormDefinition DashboardForm() => FormWith(
        new DesignerControlDefinition { Type = "TextBlock", Name = "读数" },
        new DesignerControlDefinition { Type = "ProgressBar", Name = "进度", Minimum = 0, Maximum = 100, Value = 0 },
        new DesignerControlDefinition { Type = "Ellipse", Name = "状态灯" },
        new DesignerControlDefinition { Type = "Border", Name = "卡片" },
        new DesignerControlDefinition { Type = "DataGrid", Name = "明细" },
        new DesignerControlDefinition { Type = "TextBox", Name = "备注" },
        new DesignerControlDefinition { Type = "GroupBox", Name = "分组" });

    [Fact]
    public void 布局与外观属性_读写映射()
    {
        TranspileResult r = Tpl(
            "读数.宽度 = 240; 读数.高度 = 60; 读数.透明度 = 0.8; 读数.字号 = 32; 读数.字重 = \"Bold\";\n" +
            "读数.宽度 = 读数.宽度 + 10;\n" +
            "分组.边框颜色 = \"#FFD0D5DD\"; 分组.边框粗细 = \"1\";\n" +
            "卡片.背景 = \"#FFFFFFFF\"; 卡片.边框颜色 = \"#FF145DA0\";\n" +
            "状态灯.填充 = \"#FF00AA00\"; 状态灯.宽度 = 18;",
            DashboardForm());

        Assert.Contains("Epl_SetControlProperty(\"读数\", \"Width\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"读数\", \"Height\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"读数\", \"Opacity\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"读数\", \"FontSize\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"读数\", \"FontWeight\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"分组\", \"BorderBrush\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"分组\", \"BorderThickness\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"卡片\", \"Background\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"状态灯\", \"Fill\",", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"读数\", \"Width\")", r.CSharp);
        Assert.Contains("Epl_ValidateLength", r.CSharp);
        Assert.Contains("Epl_ParseFontWeight", r.CSharp);
        Assert.Contains("Epl_ParseThickness", r.CSharp);
    }

    [Fact]
    public void 范围只读可见性属性_读写映射()
    {
        TranspileResult r = Tpl(
            "进度.最小值 = 0; 进度.最大值 = 120; 进度.值 = 88;\n" +
            "备注.只读 = 真; 明细.只读 = 假;\n" +
            "读数.可见性 = \"Collapsed\"; 文本 状态 = 读数.可见性;\n" +
            "小数 上限 = 进度.最大值;",
            DashboardForm());

        Assert.Contains("Epl_SetControlProperty(\"进度\", \"Minimum\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"进度\", \"Maximum\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"进度\", \"Value\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"备注\", \"IsReadOnly\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"明细\", \"IsReadOnly\",", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"读数\", \"Visibility\",", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"读数\", \"Visibility\")", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"进度\", \"Maximum\")", r.CSharp);
        Assert.Contains("Epl_ParseVisibility", r.CSharp);
    }

    [Fact]
    public void 数据源属性_读写映射()
    {
        TranspileResult r = Tpl(
            "列表<文本> 行 = new 列表<文本>();\n行.添加(\"A\");\n明细.数据源 = 行;\n明细.数据源 = 空值;",
            DashboardForm());

        Assert.Contains("Epl_SetControlProperty(\"明细\", \"ItemsSource\",", r.CSharp);
    }

    [Fact]
    public void 文本块前景读取与类型边界()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "TextBlock", Name = "读数" },
            new DesignerControlDefinition { Type = "Label", Name = "标题" });
        TranspileResult r = Tpl("文本 色 = 读数.前景; 标题.字号 = 20;", form);
        Assert.Contains("Epl_GetControlProperty(\"读数\", \"Foreground\")", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"标题\", \"FontSize\",", r.CSharp);

        Exception error = Assert.ThrowsAny<Exception>(() => Tpl("标题.最小值 = 0;", form));
        Assert.Contains("不支持属性", error.Message);
    }
}
