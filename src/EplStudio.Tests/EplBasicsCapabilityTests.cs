using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 20 阶段：EPL 数值、数学、数组与集合语言能力回归。
/// 覆盖本轮新增的 Math / Convert 中文别名 / Array 静态工具 / 泛型集合类型与
/// 中文实例方法 / 文本键字典索引，以及两个教学案例与计划书的清单与文档。
/// 真实构建 + 控制台 --all 实跑由 verification-temp/verify_epl_basics.py 负责。
/// </summary>
public sealed class EplBasicsCapabilityTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static TranspileResult Tpl(string src) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram());

    // ------------------------------------------------------------ 数学
    [Fact]
    public void 数学函数_中文别名映射到SystemMath()
    {
        TranspileResult r = Tpl(
            "小数 值 = 数学.四舍五入(1.6); 小数 下 = 数学.向下取整(2.9); " +
            "小数 上 = 数学.向上取整(2.1); 整数 绝 = 数学.绝对值(-7); " +
            "小数 方 = 数学.平方根(9); 小数 幂 = 数学.幂运算(2, 10);");
        Assert.Contains("global::System.Math.Round(", r.CSharp);
        Assert.Contains("global::System.Math.Floor(", r.CSharp);
        Assert.Contains("global::System.Math.Ceiling(", r.CSharp);
        Assert.Contains("global::System.Math.Abs(", r.CSharp);
        Assert.Contains("global::System.Math.Sqrt(", r.CSharp);
        Assert.Contains("global::System.Math.Pow(", r.CSharp);
    }

    [Fact]
    public void 数学函数_CSharp原名与常量可用()
    {
        TranspileResult r = Tpl(
            "小数 保留 = Math.Round(3.14159, 2); 小数 圆周率 = 数学.圆周率; " +
            "小数 自然常数 = 数学.自然常数; 整数 大 = 数学.取较大值(3, 9); " +
            "整数 小 = 数学.取较小值(3, 9); 整数 符 = 数学.取符号(-5);");
        Assert.Contains("global::System.Math.Round(3.14159, 2)", r.CSharp);
        Assert.Contains("global::System.Math.PI", r.CSharp);
        Assert.Contains("global::System.Math.E", r.CSharp);
        Assert.Contains("global::System.Math.Max(", r.CSharp);
        Assert.Contains("global::System.Math.Min(", r.CSharp);
        Assert.Contains("global::System.Math.Sign(", r.CSharp);
    }

    // ------------------------------------------------------------ 转换
    [Fact]
    public void 转换_中文别名映射到Convert并保留进制重载()
    {
        TranspileResult r = Tpl(
            "整数 甲 = 转换.转整数(\"42\"); 小数 乙 = 转换.转小数(\"3.5\"); " +
            "文本 丙 = 转换.转文本(42); 文本 丁 = 转换.转文本(255, 16); " +
            "整数 戊 = Convert.ToInt32(\"7\");");
        Assert.Contains("Convert.ToInt32(", r.CSharp);
        Assert.Contains("Convert.ToDouble(", r.CSharp);
        Assert.Contains("Convert.ToString(Convert.ToInt32(255", r.CSharp);
        Assert.Contains("string 丙", r.CSharp);
    }

    // ------------------------------------------------------------ 数组
    [Fact]
    public void 数组静态工具_排序反转查找清空()
    {
        TranspileResult r = Tpl(
            "整数[] 甲 = { 5, 2, 9, 1 }; 数组.排序(甲); 数组.反转(甲); " +
            "整数 位 = 数组.查找位置(甲, 5); 逻辑 有 = 数组.存在(甲, 5); 数组.清空(甲);");
        Assert.Contains("global::System.Array.Sort(甲)", r.CSharp);
        Assert.Contains("global::System.Array.Reverse(甲)", r.CSharp);
        Assert.Contains("global::System.Array.IndexOf(甲, 5)", r.CSharp);
        Assert.Contains("global::System.Array.Clear(甲, 0, 甲.Length)", r.CSharp);
    }

    [Fact]
    public void 数组存在_按IndexOf大于等于零实现()
    {
        TranspileResult r = Tpl("整数[] 甲 = { 1, 2 }; 逻辑 有 = 数组.存在(甲, 2);");
        Assert.Contains("global::System.Array.IndexOf(甲, 2) >= 0", r.CSharp);
    }

    // ------------------------------------------------------------ 集合类型
    [Fact]
    public void 集合类型别名_中英文都归一化()
    {
        TranspileResult r = Tpl(
            "列表<整数> 甲 = new 列表<整数>(); 字典<文本, 整数> 乙 = new 字典<文本, 整数>(); " +
            "集合<整数> 丙 = new 集合<整数>(); 队列<文本> 丁 = new 队列<文本>(); " +
            "堆栈<文本> 戊 = new 堆栈<文本>(); List<int> 己 = new List<int>();");
        Assert.Contains("List<int> 甲 = new List<int>()", r.CSharp);
        Assert.Contains("Dictionary<string, int> 乙 = new Dictionary<string, int>()", r.CSharp);
        Assert.Contains("HashSet<int> 丙 = new HashSet<int>()", r.CSharp);
        Assert.Contains("Queue<string> 丁 = new Queue<string>()", r.CSharp);
        Assert.Contains("Stack<string> 戊 = new Stack<string>()", r.CSharp);
        Assert.Contains("List<int> 己 = new List<int>()", r.CSharp);
    }

    [Fact]
    public void 集合实例方法_中文别名与CSharp原名都可用()
    {
        TranspileResult r = Tpl(
            "列表<整数> 表 = new 列表<整数>(); 表.添加(1); 表.批量添加(new 整数[] { 2, 3 }); " +
            "表.移除(2); 表.按位置移除(0); 表.包含(1); 表.查找位置(1); 表.排序(); 表.反转(); " +
            "整数 数量 = 表.数量; 表.清空(); List<int> 乙 = new List<int>(); 乙.Add(1); 乙.Sort();");
        Assert.Contains("表.Add(", r.CSharp);
        Assert.Contains("表.AddRange(", r.CSharp);
        Assert.Contains("表.Remove(", r.CSharp);
        Assert.Contains("表.RemoveAt(", r.CSharp);
        Assert.Contains("表.Contains(", r.CSharp);
        Assert.Contains("表.IndexOf(", r.CSharp);
        Assert.Contains("表.Sort()", r.CSharp);
        Assert.Contains("表.Reverse()", r.CSharp);
        Assert.Contains("表.Count", r.CSharp);
        Assert.Contains("表.Clear()", r.CSharp);
        Assert.Contains("乙.Add(", r.CSharp);
    }

    [Fact]
    public void 字典队列堆栈_中文实例方法映射到对应成员()
    {
        TranspileResult r = Tpl(
            "字典<文本, 整数> 分数 = new 字典<文本, 整数>(); 分数.判断键存在(\"甲\"); " +
            "队列<文本> 队 = new 队列<文本>(); 队.入队(\"A\"); 队.出队(); 队.查看(); " +
            "堆栈<文本> 栈 = new 堆栈<文本>(); 栈.入栈(\"X\"); 栈.出栈(); 栈.查看();");
        Assert.Contains("分数.ContainsKey(", r.CSharp);
        Assert.Contains("队.Enqueue(", r.CSharp);
        Assert.Contains("队.Dequeue()", r.CSharp);
        Assert.Contains("队.Peek()", r.CSharp);
        Assert.Contains("栈.Push(", r.CSharp);
        Assert.Contains("栈.Pop()", r.CSharp);
        Assert.Contains("栈.Peek()", r.CSharp);
    }

    // ------------------------------------------------------------ 索引修复
    [Fact]
    public void 字典文本键_字面量与文本变量不再强制转整数()
    {
        TranspileResult r = Tpl(
            "字典<文本, 整数> 分数 = new 字典<文本, 整数>(); 分数[\"甲\"] = 90; " +
            "文本 键 = \"乙\"; 整数 值 = 分数[键];");
        Assert.Contains("分数[\"甲\"] = 90", r.CSharp);
        Assert.Contains("分数[键]", r.CSharp);
        Assert.DoesNotContain("Convert.ToInt32(\"甲\")", r.CSharp);
        Assert.DoesNotContain("Convert.ToInt32(键)", r.CSharp);
    }

    [Fact]
    public void 数组数值索引_仍按整数处理()
    {
        TranspileResult r = Tpl("整数[] 甲 = { 1, 2 }; 整数 首 = 甲[0];");
        Assert.Contains("甲[Convert.ToInt32(0, CultureInfo.InvariantCulture)]", r.CSharp);
    }

    // ------------------------------------------------------------ 参数校验
    [Fact]
    public void 参数个数与未知方法_明确报异常()
    {
        Assert.Contains("取较大值", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("整数 甲 = 数学.取较大值(1);")).Message);
        Assert.Contains("数学不支持方法", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("小数 甲 = 数学.不存在();")).Message);
        Assert.Contains("数组不支持方法", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("整数[] 甲 = { 1 }; 数组.不存在(甲);")).Message);
        Assert.Contains("需要 2 个参数", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("整数[] 甲 = { 1 }; 整数 位 = 数组.查找位置(甲);")).Message);
    }

    // ------------------------------------------------------------ 案例清单
    private static readonly string[] SuiteForms =
    {
        "MainForm", "数值与数学Lab", "转换与格式化Lab", "数组工具Lab",
        "列表操作Lab", "字典与集合Lab", "队列与边界Lab", "格式化进阶Lab",
    };

    [Fact]
    public void 工作台_八个窗体与文件齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplBasicsSuiteWorkbench");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "project.json")));
        string[] forms = project.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(x => x.GetString()!).ToArray();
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
    public void 工作台_控件名与事件全局唯一()
    {
        string dir = Path.Combine(SamplesRoot, "EplBasicsSuiteWorkbench", "forms");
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
                         + "\n" + File.ReadAllText(Path.Combine(SamplesRoot, "EplBasicsSuiteWorkbench", "main.e"));
        foreach (string handler in handlers)
            Assert.Contains("子程序 " + handler + "(", allCode);
    }

    [Fact]
    public void 控制台课程_十课入口与自测约定齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplBasicsLessons");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "project.json")));
        Assert.Equal("console", project.RootElement.GetProperty("OutputType").GetString());
        string main = File.ReadAllText(Path.Combine(dir, "main.e"));
        for (int i = 1; i <= 10; i++)
        {
            Assert.Contains("子程序 第" + i + "课()", main);
            Assert.Contains("第" + i + "课();", main);
        }
        Assert.Contains("--all", main);
        Assert.Contains("[通过]", main);
        Assert.Contains("TryParse", main);
        Assert.Contains("数学.四舍五入", main);
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
    }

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
            Assert.Contains("Header=\"EPL 数值、数学与集合能力实训（推荐）\"", xaml);
            Assert.Contains("Tag=\"EplBasicsSuiteWorkbench\"", xaml);
            Assert.Contains("Tag=\"EplBasicsLessons\"", xaml);
        }

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("M. EPL 数值、数学与集合能力实训", index);
        Assert.Contains("EplBasicsSuiteWorkbench", index);
        Assert.Contains("EplBasicsLessons", index);

        string course = File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 20 阶段", course);

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());
    }

    [Fact]
    public void 语言规范_记录数值数学集合能力与整套清单归档()
    {
        string? specPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "语言规范.md"));
        if (!File.Exists(specPath)) return;
        string spec = File.ReadAllText(specPath);
        Assert.Contains("### 数值、数学与集合能力", spec);
        Assert.Contains("数学.圆周率", spec);
        Assert.Contains("数组.排序", spec);
        Assert.Contains("队列<>", spec);
        Assert.Contains("整套基础清单的能力归档", spec);
    }

    [Fact]
    public void 计划书_存在且含处置分类进度标记()
    {
        string? planPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "ELP完善计划书.md"));
        if (!File.Exists(planPath)) return;
        string plan = File.ReadAllText(planPath);
        // v4 结构：资产盘点 / 界面化路线图 / 执行清单 / 验证记录 / T01–T33 附录。
        Assert.Contains("## 二、资产盘点", plan);
        Assert.Contains("## 三、界面化总路线图", plan);
        Assert.Contains("## 七、执行清单", plan);
        Assert.Contains("## 八、验证记录", plan);
        Assert.Contains("## 附 A：T01–T33 处置表", plan);
        Assert.Contains("- [ ] **阶段 33", plan);
        Assert.Contains("T33", plan);

        // v3 原文归档仍保留既有结构与已完成步骤，避免历史记录丢失。
        string archivePath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "archive", "ELP完善计划书-v3.md"));
        Assert.True(File.Exists(archivePath), "v3 计划书应归档到 docs/archive/ELP完善计划书-v3.md");
        string archive = File.ReadAllText(archivePath);
        Assert.Contains("## 二、处置分类", archive);
        Assert.Contains("- [x] **步骤 1**", archive);
    }
}
