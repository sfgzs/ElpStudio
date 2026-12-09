using System.Text.Json;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 19 阶段：EPL DateTime / TimeSpan / DateTimeOffset 语言能力回归。
/// 覆盖类型别名、静态属性、实例属性/方法白名单（含中文别名）、
/// TryParseExact、TimeSpan.FromXxx 与 DateTimeOffset 转换，
/// 以及两个教学案例的清单、菜单与文档。
/// 真实构建 + 控制台 --all 实跑由 verification-temp/verify_epl_datetime.py 负责。
/// </summary>
public sealed class EplDateTimeCapabilityTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static TranspileResult Tpl(string src) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram());

    // ------------------------------------------------------------ 转译能力
    [Fact]
    public void 静态当前时间三态_转译为DateTime静态属性()
    {
        TranspileResult r = Tpl(
            "日期时间 现在 = 日期时间.当前; 日期时间 世界 = 日期时间.UTC; " +
            "日期时间 今天 = 日期时间.今天;");
        Assert.Contains("global::System.DateTime.Now", r.CSharp);
        Assert.Contains("global::System.DateTime.UtcNow", r.CSharp);
        Assert.Contains("global::System.DateTime.Today", r.CSharp);
    }

    [Fact]
    public void 时间值类型别名_生成对应CSharp值类型()
    {
        TranspileResult r = Tpl(
            "日期时间 甲 = 日期时间.今天; 时间 乙 = 日期时间.今天; " +
            "时间间隔 丙 = 时间间隔.零; TimeSpan 丁 = TimeSpan.Zero; " +
            "带时区时间 戊 = 带时区时间.当前; DateTimeOffset 己 = DateTimeOffset.UtcNow;");
        Assert.Contains("DateTime 甲", r.CSharp);
        Assert.Contains("DateTime 乙", r.CSharp);
        Assert.Contains("TimeSpan 丙", r.CSharp);
        Assert.Contains("TimeSpan 丁", r.CSharp);
        Assert.Contains("DateTimeOffset 戊", r.CSharp);
        Assert.Contains("DateTimeOffset 己", r.CSharp);
    }

    [Fact]
    public void 实例属性中文别名_映射到CSharp属性()
    {
        TranspileResult r = Tpl(
            "日期时间 时刻 = 日期时间.今天; " +
            "整数 年 = 时刻.年; 整数 月 = 时刻.月; 整数 日 = 时刻.日; " +
            "整数 时 = 时刻.时; 整数 分 = 时刻.分; 整数 秒 = 时刻.秒; " +
            "整数 星期 = 时刻.星期; 整数 年内 = 时刻.年内第几天;");
        foreach (string member in new[] { ".Year", ".Month", ".Day", ".Hour", ".Minute",
                                          ".Second", ".DayOfWeek", ".DayOfYear" })
            Assert.Contains(member, r.CSharp);
    }

    [Fact]
    public void Add系列与Subtract_转译为对应方法()
    {
        TranspileResult r = Tpl(
            "日期时间 时刻 = 日期时间.今天; " +
            "日期时间 明年 = 时刻.加年(1); 日期时间 下月 = 时刻.加月(1); " +
            "日期时间 明天 = 时刻.加天(1); 日期时间 加时 = 时刻.加小时(2); " +
            "日期时间 加分 = 时刻.加分(10); 日期时间 加秒 = 时刻.加秒(5); " +
            "时间间隔 差 = 时刻.时间差(明天);");
        foreach (string method in new[] { ".AddYears(", ".AddMonths(", ".AddDays(",
                                          ".AddHours(", ".AddMinutes(", ".AddSeconds(", ".Subtract(" })
            Assert.Contains(method, r.CSharp);
    }

    [Fact]
    public void TimeSpan属性与FromXxx_转译正确()
    {
        TranspileResult r = Tpl(
            "时间间隔 一天半 = 时间间隔.由天数创建(1.5); " +
            "时间间隔 三小时 = 时间间隔.由小时数创建(3); " +
            "时间间隔 九十分钟 = 时间间隔.由分钟数创建(90); " +
            "小数 总天 = 一天半.总天数; 小数 总时 = 一天半.总小时数; " +
            "小数 总分 = 三小时.总分钟数; 整数 天 = 一天半.天数; " +
            "时间间隔 合计 = 三小时.加上(九十分钟); " +
            "时间间隔 负 = 三小时.取反(); 时间间隔 正 = 负.绝对值();");
        Assert.Contains("global::System.TimeSpan.FromDays(", r.CSharp);
        Assert.Contains("global::System.TimeSpan.FromHours(", r.CSharp);
        Assert.Contains("global::System.TimeSpan.FromMinutes(", r.CSharp);
        foreach (string member in new[] { ".TotalDays", ".TotalHours", ".TotalMinutes",
                                          ".Days", ".Add(", ".Negate(", ".Duration(" })
            Assert.Contains(member, r.CSharp);
    }

    [Fact]
    public void ToString格式串_时间变量最多一个参数()
    {
        TranspileResult r = Tpl(
            "日期时间 时刻 = 日期时间.今天; " +
            "文本 日期 = 时刻.ToString(\"yyyy-MM-dd\"); " +
            "文本 完整 = 时刻.ToString(\"yyyy-MM-dd HH:mm:ss\"); " +
            "文本 月名 = 时刻.ToString(\"MMMM\"); " +
            "文本 无格式 = 时刻.ToString();");
        Assert.Contains("ToString(\"yyyy-MM-dd\")", r.CSharp);
        Assert.Contains("ToString(\"yyyy-MM-dd HH:mm:ss\")", r.CSharp);
        Assert.Contains("ToString(\"MMMM\")", r.CSharp);
        Assert.Contains(".ToString()", r.CSharp);
    }

    [Fact]
    public void Parse与TryParse与按格式解析_转译正确()
    {
        TranspileResult r = Tpl(
            "日期时间 结果 = 日期时间.今天; " +
            "日期时间 直接 = 日期时间.Parse(\"2026-12-06\"); " +
            "逻辑 安全 = 日期时间.TryParse(\"2026-12-06\", 结果); " +
            "逻辑 精确 = 日期时间.按格式解析(\"2026/12/06\", \"yyyy/MM/dd\", 结果);");
        Assert.Contains("DateTime.Parse(", r.CSharp);
        Assert.Contains("DateTime.TryParse(", r.CSharp);
        Assert.Contains("DateTime.TryParseExact(", r.CSharp);
        Assert.Contains("CultureInfo.InvariantCulture", r.CSharp);
        Assert.Contains("DateTimeStyles.None", r.CSharp);
    }

    [Fact]
    public void DateTimeOffset_时区与本地UTC转换()
    {
        TranspileResult r = Tpl(
            "带时区时间 本地 = 带时区时间.当前; " +
            "带时区时间 世界 = 带时区时间.UTC; " +
            "时间间隔 偏移 = 本地.时区偏移; " +
            "带时区时间 本地化 = 世界.转本地时间(); " +
            "带时区时间 世界化 = 本地.转UTC时间(); " +
            "日期时间 无时区 = 本地.无时区时间; " +
            "日期时间 UTC时刻 = 本地.UTC时间;");
        Assert.Contains("global::System.DateTimeOffset.Now", r.CSharp);
        Assert.Contains("global::System.DateTimeOffset.UtcNow", r.CSharp);
        Assert.Contains(".Offset", r.CSharp);
        Assert.Contains(".ToLocalTime()", r.CSharp);
        Assert.Contains(".ToUniversalTime()", r.CSharp);
        Assert.Contains(".DateTime", r.CSharp);
        Assert.Contains(".UtcDateTime", r.CSharp);
    }

    [Fact]
    public void 静态工具_闰年月天数比较与边界值()
    {
        TranspileResult r = Tpl(
            "逻辑 闰 = 日期时间.是否闰年(2024); " +
            "整数 天 = 日期时间.月天数(2024, 2); " +
            "日期时间 甲 = 日期时间.最小值; 日期时间 乙 = 日期时间.最大值; " +
            "时间间隔 零 = 时间间隔.零; " +
            "整数 比较 = 日期时间.比较(甲, 乙);");
        Assert.Contains(".IsLeapYear(", r.CSharp);
        Assert.Contains(".DaysInMonth(", r.CSharp);
        Assert.Contains(".Compare(", r.CSharp);
        Assert.Contains("global::System.DateTime.MinValue", r.CSharp);
        Assert.Contains("global::System.DateTime.MaxValue", r.CSharp);
        Assert.Contains("global::System.TimeSpan.Zero", r.CSharp);
    }

    [Fact]
    public void 链式尾段属性_星期ToString映射为DayOfWeek()
    {
        TranspileResult r = Tpl(
            "日期时间 时刻 = 日期时间.今天; 文本 星期 = 时刻.星期.ToString();");
        Assert.Contains(".DayOfWeek.ToString()", r.CSharp);
    }

    [Fact]
    public void 时间变量不被误判为窗体控件属性()
    {
        TranspileResult r = Tpl(
            "日期时间 时刻 = 日期时间.今天; 整数 年 = 时刻.年; " +
            "文本 源 = \"ABC\"; 整数 长度 = 源.Length;");
        Assert.Contains(".Year", r.CSharp);
        Assert.DoesNotContain("Epl_GetControlProperty(\"时刻\"", r.CSharp);
    }

    [Fact]
    public void 参数个数与成员白名单_错误用法明确报异常()
    {
        // 转译器把诊断包装成带行列的 TranspileException（继承 InvalidOperationException）。
        Assert.Contains("时间变量", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("日期时间 时刻 = 日期时间.今天; 文本 文 = 时刻.不存在();")).Message);
        Assert.Contains("时间类型", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("日期时间 时刻 = 日期时间.不存在;")).Message);
        Assert.Contains("按格式解析", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("日期时间 结果 = 日期时间.今天; 逻辑 好 = 日期时间.按格式解析(\"2026/12/06\", \"yyyy/MM/dd\");")).Message);
        Assert.Contains("ToString", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("日期时间 时刻 = 日期时间.今天; 文本 文 = 时刻.ToString(\"A\", \"B\");")).Message);
        Assert.Contains("需要 1 个参数", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("日期时间 时刻 = 日期时间.今天; 日期时间 结果 = 时刻.加天();")).Message);
    }

    // ------------------------------------------------------------ 案例清单
    private static readonly string[] SuiteForms =
    {
        "MainForm", "当前时间与属性Lab", "增加时间Lab", "时间差与间隔Lab",
        "格式化显示Lab", "解析转换Lab", "时区与偏移Lab",
    };

    [Fact]
    public void 时间工作台_清单与窗体文件齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplDateTimeSuiteWorkbench");
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        string[] forms = project.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();
        Assert.Equal(SuiteForms, forms);
        Assert.Equal("MainForm", project.RootElement.GetProperty("MainFormName").GetString());
        Assert.Equal("window", project.RootElement.GetProperty("OutputType").GetString());
        foreach (string form in forms)
        {
            Assert.True(File.Exists(Path.Combine(dir, "forms", form + ".json")), "缺少窗体 JSON：" + form);
            Assert.True(File.Exists(Path.Combine(dir, "forms", form + ".e")), "缺少窗体代码：" + form);
        }
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
        Assert.True(File.Exists(Path.Combine(dir, "main.e")));
    }

    [Fact]
    public void 时间工作台_控件名与事件全局唯一()
    {
        string dir = Path.Combine(SamplesRoot, "EplDateTimeSuiteWorkbench", "forms");
        var controlNames = new HashSet<string>(StringComparer.Ordinal);
        var handlers = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(dir, "*.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (JsonElement c in doc.RootElement.GetProperty("Controls").EnumerateArray())
            {
                string name = c.GetProperty("Name").GetString()!;
                Assert.True(controlNames.Add(name), "控件名重复：" + name);
                if (c.TryGetProperty("ClickHandler", out JsonElement h))
                    handlers.Add(h.GetString()!);
            }
            if (doc.RootElement.TryGetProperty("LoadedHandler", out JsonElement loaded))
                handlers.Add(loaded.GetString()!);
        }
        string allCode = string.Join("\n", Directory.GetFiles(dir, "*.e").Select(File.ReadAllText))
                         + "\n" + File.ReadAllText(Path.Combine(SamplesRoot, "EplDateTimeSuiteWorkbench", "main.e"));
        foreach (string handler in handlers)
            Assert.Contains("子程序 " + handler + "(", allCode);
    }

    [Fact]
    public void 控制台课程_清单与十课入口齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplDateTimeLessons");
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        Assert.Equal("console", project.RootElement.GetProperty("OutputType").GetString());
        string main = File.ReadAllText(Path.Combine(dir, "main.e"));
        for (int i = 1; i <= 10; i++)
        {
            Assert.Contains("子程序 第" + i + "课()", main);
            Assert.Contains("第" + i + "课();", main);
        }
        Assert.Contains("--all", main);
        Assert.Contains("[通过]", main);
        Assert.Contains("按格式解析", main);
        Assert.Contains("带时区时间", main);
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
    }

    [Fact]
    public void 菜单与索引文档注册时间案例并同步版本()
    {
        string? xamlPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        if (File.Exists(xamlPath))
        {
            string xaml = File.ReadAllText(xamlPath);
            Assert.Contains("Header=\"EPL 时间与日期能力实训（推荐）\"", xaml);
            Assert.Contains("Tag=\"EplDateTimeSuiteWorkbench\"", xaml);
            Assert.Contains("Tag=\"EplDateTimeLessons\"", xaml);
        }

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("L. EPL 时间与日期能力实训", index);
        Assert.Contains("EplDateTimeSuiteWorkbench", index);
        Assert.Contains("EplDateTimeLessons", index);

        string course = File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 19 阶段", course);
        Assert.Contains("EplDateTimeSuiteWorkbench", course);

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());
    }

    [Fact]
    public void 语言规范_记录时间能力与边界()
    {
        string? specPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "docs", "语言规范.md"));
        if (!File.Exists(specPath)) return;
        string spec = File.ReadAllText(specPath);
        Assert.Contains("### 时间与日期能力", spec);
        Assert.Contains("按格式解析", spec);
        Assert.Contains("带时区时间", spec);
        Assert.Contains("不能直接链式取属性", spec);
    }
}
