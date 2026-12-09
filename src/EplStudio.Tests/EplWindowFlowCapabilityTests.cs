using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 21 阶段：EPL 窗口流、消息框与传值语言能力回归。
/// 覆盖本轮新增的 5 个弹窗函数、消息框枚举直通（含中文别名）与
/// MessageBox.Show 静态直通，以及两个教学案例与文档、版本、菜单。
/// 真实构建 + 控制台 --all 实跑由 verification-temp/verify_epl_windowflow.py 负责。
/// </summary>
public sealed class EplWindowFlowCapabilityTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static TranspileResult TplForm(string src, string formName = "MainForm")
    {
        var program = new Parser(new Lexer(src).Tokenize()).ParseProgram();
        return new CSharpTranspiler().Transpile(program, new FormDefinition { Name = formName });
    }

    private static TranspileResult TplConsole(string src) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram());

    /// <summary>转译期的业务错误可能被 TranspileException 包装；解包取 InvalidOperationException。</summary>
    private static InvalidOperationException Thrown(string src, bool windowMode = true)
    {
        Exception error = windowMode
            ? Assert.ThrowsAny<Exception>(() => TplForm(src))
            : Assert.ThrowsAny<Exception>(() => TplConsole(src));
        InvalidOperationException? result = error as InvalidOperationException ?? error.InnerException as InvalidOperationException;
        Assert.NotNull(result);
        return result!;
    }

    // ------------------------------------------------------------ 弹窗函数
    [Fact]
    public void 弹出询问与确认_返回逻辑并封装按钮图标()
    {
        TranspileResult r = TplForm(
            "逻辑 同意 = 弹出询问(\"确认吗\"); 逻辑 确定 = 弹出确认(\"保存吗\", \"我的标题\");");
        Assert.Contains("(System.Windows.MessageBox.Show(\"确认吗\", \"询问\", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)", r.CSharp);
        Assert.Contains("(System.Windows.MessageBox.Show(\"保存吗\", \"我的标题\", MessageBoxButton.OKCancel, MessageBoxImage.Information) == MessageBoxResult.OK)", r.CSharp);
    }

    [Fact]
    public void 弹出警告错误提示_封装对应图标()
    {
        TranspileResult r = TplForm(
            "弹出警告(\"温度超阈值\"); 弹出错误(\"连接失败\", \"网络\"); 弹出提示(\"完成\");");
        Assert.Contains("System.Windows.MessageBox.Show(\"温度超阈值\", \"警告\", MessageBoxButton.OK, MessageBoxImage.Warning)", r.CSharp);
        Assert.Contains("System.Windows.MessageBox.Show(\"连接失败\", \"网络\", MessageBoxButton.OK, MessageBoxImage.Error)", r.CSharp);
        Assert.Contains("System.Windows.MessageBox.Show(\"完成\", \"提示\", MessageBoxButton.OK, MessageBoxImage.Information)", r.CSharp);
    }

    [Fact]
    public void 弹窗函数_控制台程序明确报错()
    {
        InvalidOperationException error = Thrown("弹出询问(\"确认吗\");", windowMode: false);
        Assert.Contains("窗口程序", error.Message);
    }

    [Fact]
    public void 弹出询问_参数个数受限()
    {
        Assert.Contains("参数", Thrown("弹出询问();").Message);
        Assert.Contains("参数", Thrown("弹出询问(\"甲\", \"乙\", \"丙\");").Message);
    }

    // ------------------------------------------------------------ 枚举直通
    [Fact]
    public void 消息框枚举_英文原名直通()
    {
        TranspileResult r = TplForm(
            "逻辑 选是 = 信息框(\"问\", \"题\", MessageBoxButton.YesNoCancel, MessageBoxImage.Question) == MessageBoxResult.Yes;");
        Assert.Contains("global::System.Windows.MessageBoxButton.YesNoCancel", r.CSharp);
        Assert.Contains("global::System.Windows.MessageBoxImage.Question", r.CSharp);
        Assert.Contains("global::System.Windows.MessageBoxResult.Yes", r.CSharp);
    }

    [Fact]
    public void 消息框枚举_中文别名映射到英文成员()
    {
        TranspileResult r = TplForm(
            "逻辑 甲 = 信息框(\"问\", \"题\", 消息框按钮.是否, 消息框图标.警告) == 消息框结果.否;");
        Assert.Contains("global::System.Windows.MessageBoxButton.YesNo", r.CSharp);
        Assert.Contains("global::System.Windows.MessageBoxImage.Warning", r.CSharp);
        Assert.Contains("global::System.Windows.MessageBoxResult.No", r.CSharp);
    }

    [Fact]
    public void 消息框枚举_非法成员给出明确报错()
    {
        Assert.Contains("不支持成员", Thrown("逻辑 甲 = 消息框结果.随便;").Message);
    }

    [Fact]
    public void MessageBoxShow静态调用_一到四参直通()
    {
        TranspileResult r = TplForm("MessageBox.Show(\"只有消息\"); 信息框(\"消息\", \"标题\");");
        Assert.Contains("System.Windows.MessageBox.Show(\"只有消息\")", r.CSharp);
        Assert.Contains("System.Windows.MessageBox.Show(", r.CSharp);
        Assert.Contains("参数", Thrown("MessageBox.Show();").Message);
        Assert.Contains("参数", Thrown("MessageBox.Show(\"甲\", \"乙\", MessageBoxButton.OK, MessageBoxImage.Error, \"多余\");").Message);
    }

    // ------------------------------------------------------------ 案例文件
    [Fact]
    public void 工作台_七个窗体与绑定样式齐备()
    {
        string dir = Path.Combine(SamplesRoot, "EplWindowFlowSuiteWorkbench");
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        Assert.Equal("window", project.RootElement.GetProperty("OutputType").GetString());
        var formNames = project.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(x => x.GetString()!).ToList();
        Assert.Equal(7, formNames.Count);
        Assert.Contains("消息框Lab", formNames);
        Assert.Contains("自定义弹窗Lab", formNames);
        Assert.Contains("绑定样式Lab", formNames);

        string bindingJson = File.ReadAllText(
            Path.Combine(dir, "forms", "绑定样式Lab.json"));
        Assert.Contains("\"BindingSource\": \"绑源\"", bindingJson);
        Assert.Contains("\"BindingMode\": \"TwoWay\"", bindingJson);

        string suiteCode = string.Join("\n", Directory.GetFiles(
            Path.Combine(dir, "forms"), "*.e").Select(File.ReadAllText));
        foreach (string marker in new[] { "弹出询问(", "弹出确认(", "弹出警告(", "弹出错误(", "弹出提示(",
                     "MessageBoxButton.YesNoCancel", "MessageBoxResult.Yes", "总记录(", "设置窗体属性(",
                     "设置窗体透明度(", "InitializeWindow" })
            Assert.Contains(marker, suiteCode);

        var controlNames = new HashSet<string>(StringComparer.Ordinal);
        var handlers = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(Path.Combine(dir, "forms"), "*.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (JsonElement c in doc.RootElement.GetProperty("Controls").EnumerateArray())
            {
                Assert.True(controlNames.Add(c.GetProperty("Name").GetString()!), "控件名重复");
                if (c.TryGetProperty("ClickHandler", out JsonElement h))
                    handlers.Add(h.GetString()!);
                if (c.TryGetProperty("BindingSource", out JsonElement b))
                    handlers.Add("__binding__" + b.GetString()!);
            }
            if (doc.RootElement.TryGetProperty("LoadedHandler", out JsonElement loaded))
                handlers.Add(loaded.GetString()!);
        }
        string allCode = suiteCode + "\n" + File.ReadAllText(Path.Combine(dir, "main.e"));
        foreach (string handler in handlers.Where(h => !h.StartsWith("__binding__")))
            Assert.Contains("子程序 " + handler + "(", allCode);
        foreach (string source in handlers.Where(h => h.StartsWith("__binding__"))
                     .Select(h => h["__binding__".Length..]))
            Assert.True(controlNames.Contains(source), "绑定来源控件不存在：" + source);
    }

    [Fact]
    public void 控制台课程_十课入口与自测约定齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplWindowFlowLessons");
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        Assert.Equal("console", project.RootElement.GetProperty("OutputType").GetString());
        string main = File.ReadAllText(Path.Combine(dir, "main.e"));
        for (int i = 1; i <= 10; i++)
        {
            Assert.Contains("课" + ToChinese(i) + "()", main);
        }
        Assert.Contains("主入口();", main);
        Assert.Contains("[通过]", main);
        Assert.Contains("弹出询问", main);
        Assert.Contains("DialogResult", main);
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
    }

    private static string ToChinese(int i) => i switch
    {
        1 => "一", 2 => "二", 3 => "三", 4 => "四", 5 => "五",
        6 => "六", 7 => "七", 8 => "八", 9 => "九", 10 => "十",
        _ => i.ToString(),
    };

    // ------------------------------------------------------------ 文档 / 菜单 / 版本 / 计划书
    [Fact]
    public void 菜单与索引文档注册案例并同步版本()
    {
        string? xamlPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        if (File.Exists(xamlPath))
        {
            string xaml = File.ReadAllText(xamlPath);
            Assert.Contains("Header=\"EPL 窗口流与传值实训（推荐）\"", xaml);
            Assert.Contains("Tag=\"EplWindowFlowSuiteWorkbench\"", xaml);
            Assert.Contains("Tag=\"EplWindowFlowLessons\"", xaml);
        }

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("N. EPL 窗口流与传值实训", index);
        Assert.Contains("EplWindowFlowSuiteWorkbench", index);
        Assert.Contains("EplWindowFlowLessons", index);

        string course = File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 21 阶段", course);
    }

    [Fact]
    public void 语言规范_记录消息框与窗口流能力()
    {
        string? specPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "语言规范.md"));
        if (!File.Exists(specPath)) return;
        string spec = File.ReadAllText(specPath);
        Assert.Contains("### 消息框与窗口流能力", spec);
        Assert.Contains("弹出询问", spec);
        Assert.Contains("消息框按钮", spec);
        Assert.Contains("BindingSource", spec);
    }

    [Fact]
    public void 计划书_记录第21阶段窗口流清单()
    {
        string? planPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "ELP完善计划书.md"));
        if (!File.Exists(planPath)) return;
        string plan = File.ReadAllText(planPath);
        Assert.Contains("第 21 阶段", plan);
        Assert.Contains("弹出询问", plan);
    }
}
