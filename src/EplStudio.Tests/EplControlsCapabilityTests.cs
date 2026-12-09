using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 22 阶段：EPL 选择与输入控件（下拉框 / 勾选 / 单选 / 列表 / 滑条 / 进度 / 日期）
/// 语言能力回归：属性读写（选择索引 / 选择项 / 选中 / 值 / 文本）、
/// 事件绑定（SelectionChangedHandler / ClickHandler / ValueChanged）与边界。
/// 真实构建由 verification-temp/verify_epl_controls.py 纳入回归。
/// </summary>
public sealed class EplControlsCapabilityTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static FormDefinition FormWith(params DesignerControlDefinition[] controls)
    {
        var form = new FormDefinition { Name = "MainForm" };
        foreach (DesignerControlDefinition control in controls)
            form.Controls.Add(control);
        return form;
    }

    private static TranspileResult Tpl(string src, FormDefinition form) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram(), form);

    private static InvalidOperationException Thrown(string src, FormDefinition form)
    {
        Exception error = Assert.ThrowsAny<Exception>(() => Tpl(src, form));
        InvalidOperationException? result = error as InvalidOperationException ?? error.InnerException as InvalidOperationException;
        Assert.NotNull(result);
        return result!;
    }

    // ------------------------------------------------------------ 下拉框
    [Fact]
    public void 下拉框_选择索引与选择项读写()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "ComboBox", Name = "方案框", Items = "方案A|方案B|方案C" });
        TranspileResult r = Tpl(
            "整数 索引 = 方案框.选择索引; 文本 项 = 方案框.选择项; 方案框.选择索引 = 2;", form);
        Assert.Contains("Epl_GetControlProperty(\"方案框\", \"SelectedIndex\")", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"方案框\", \"SelectedItem\")", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"方案框\", \"SelectedIndex\"", r.CSharp);
    }

    [Fact]
    public void 下拉框_事件绑定与选中项文本读取()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "ComboBox", Name = "方案框", Items = "A|B", SelectionChangedHandler = "方案变化" });
        TranspileResult r = Tpl(
            "子程序 方案变化() { 文本 s = 控件文本(\"方案框\"); }\n方案变化();", form);
        Assert.Contains(".SelectionChanged += (_, _) => Epl_方案变化();", r.CSharp);
    }

    // ------------------------------------------------------------ 勾选与单选
    [Fact]
    public void 勾选框_选中读写与Click事件()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "CheckBox", Name = "自动勾", Text = "自动启动", ClickHandler = "勾变化" });
        TranspileResult r = Tpl(
            "逻辑 状态 = 自动勾.选中; 自动勾.选中 = 真;\n子程序 勾变化() { }\n勾变化();", form);
        Assert.Contains("Epl_GetControlProperty(\"自动勾\", \"IsChecked\")", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"自动勾\", \"IsChecked\"", r.CSharp);
        Assert.Contains(".Click += (_, _) => Epl_勾变化();", r.CSharp);
    }

    [Fact]
    public void 单选按钮_互斥组与Click事件()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "RadioButton", Name = "白班选", Text = "白班", ClickHandler = "班组变化" });
        TranspileResult r = Tpl(
            "子程序 班组变化() { 逻辑 选中 = 白班选.选中; }\n班组变化();", form);
        Assert.Contains("GroupName = \"EplRadioGroup\"", r.CSharp);
        Assert.Contains(".Click += (_, _) => Epl_班组变化();", r.CSharp);
    }

    [Fact]
    public void 勾选框_ChangedHandler属于文件监视控件_明确报错()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "CheckBox", Name = "勾", ChangedHandler = "勾变化" });
        InvalidOperationException error = Thrown("子程序 勾变化() { }\n勾变化();", form);
        Assert.Contains("文件变化事件", error.Message);
    }

    // ------------------------------------------------------------ 列表
    [Fact]
    public void 列表_选择索引读写与多选模式()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "ListBox", Name = "服务器列表", Items = "主|备|测", SelectedIndex = 1, SelectionChangedHandler = "列变化" });
        TranspileResult r = Tpl(
            "服务器列表.选择索引 = -1;\n子程序 列变化() { 文本 项 = 服务器列表.选择项; }\n列变化();", form);
        Assert.Contains("SelectionMode = System.Windows.Controls.SelectionMode.Single", r.CSharp);
        Assert.Contains(".SelectionChanged += (_, _) => Epl_列变化();", r.CSharp);
        Assert.Contains("Epl_SetControlProperty(\"服务器列表\", \"SelectedIndex\"", r.CSharp);
    }

    // ------------------------------------------------------------ 滑条与进度
    [Fact]
    public void 滑条_值读写与ValueChanged联动()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "Slider", Name = "温度滑条", Minimum = 0, Maximum = 100, Value = 60,
                CustomEventName = "ValueChanged", CustomEventHandler = "滑值变化" },
            new DesignerControlDefinition { Type = "ProgressBar", Name = "加载进度", Value = 30 });
        TranspileResult r = Tpl(
            "温度滑条.值 = 80; 加载进度.值 = 温度滑条.值;\n子程序 滑值变化() { }\n滑值变化();", form);
        Assert.Contains("Epl_SetControlProperty(\"温度滑条\", \"Value\"", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"温度滑条\", \"Value\")", r.CSharp);
        Assert.Contains(".ValueChanged += (_, _) => Epl_滑值变化();", r.CSharp);
        Assert.Contains("new System.Windows.Controls.ProgressBar", r.CSharp);
    }

    [Fact]
    public void 滑条_不支持SelectedIndex属性_明确报错()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "Slider", Name = "滑条" });
        InvalidOperationException error = Thrown("滑条.选择索引 = 2;", form);
        Assert.Contains("不支持属性", error.Message);
    }

    // ------------------------------------------------------------ 日期
    [Fact]
    public void 日期控件_事件映射到SelectedDateChanged()
    {
        FormDefinition form = FormWith(
            new DesignerControlDefinition { Type = "DatePicker", Name = "出发日期", Text = "2026-12-25", SelectionChangedHandler = "日变化" });
        TranspileResult r = Tpl(
            "文本 日期 = 出发日期.文本;\n子程序 日变化() { }\n日变化();", form);
        Assert.Contains(".SelectedDateChanged += (_, _) => Epl_日变化();", r.CSharp);
        Assert.Contains("Epl_GetControlProperty(\"出发日期\", \"Text\")", r.CSharp);
    }

    // ------------------------------------------------------------ 教学案例工程
    [Fact]
    public void 控件实训工作台_七个窗体齐备()
    {
        string suite = Path.Combine(SamplesRoot, "EplControlsSuiteWorkbench");
        string[] forms =
        [
            "MainForm", "下拉框Lab", "勾选单选Lab", "列表Lab", "滑条进度Lab", "日期Lab", "综合表单Lab"
        ];
        foreach (string name in forms)
        {
            Assert.True(File.Exists(Path.Combine(suite, "forms", name + ".json")), name + ".json 缺失");
            Assert.True(File.Exists(Path.Combine(suite, "forms", name + ".e")), name + ".e 缺失");
        }
        string project = File.ReadAllText(Path.Combine(suite, "project.json"));
        Assert.Contains("\"EplControlsSuiteWorkbench\"", project);
        Assert.Contains("\"OutputType\": \"window\"", project);
        foreach (string name in forms.Skip(1))
            Assert.Contains("\"" + name + "\"", project);
    }

    [Fact]
    public void 控件概念课_八课自测与辅助函数齐备()
    {
        string lessons = Path.Combine(SamplesRoot, "EplControlsLessons");
        Assert.True(File.Exists(Path.Combine(lessons, "main.e")));
        string source = File.ReadAllText(Path.Combine(lessons, "main.e"));
        for (int i = 1; i <= 8; i++)
            Assert.Contains("【课 " + i + "】", source);
        Assert.Contains("子程序 总取长度", source);
        Assert.Contains("自测汇总", source);
        Assert.DoesNotContain("总登记日志.Contains", source); // 控制台模式静态变量方法调用须先拷贝局部变量
    }
}
