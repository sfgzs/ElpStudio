using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 18 阶段：EPL 字符串语言能力回归。
/// 覆盖词法/语法层新增的插值、逐字、原始字符串与空合并，转译器扩展的
/// 实例/静态方法、格式串与编码转换，以及两个教学案例的清单与文档。
/// 真实构建 + 控制台 --all 实跑由 verification-temp/verify_epl_strings.py 负责。
/// </summary>
public sealed class EplStringCapabilityTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static TranspileResult Tpl(string src) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram());

    // ------------------------------------------------------------ 字面量
    [Fact]
    public void 插值_展开为拼接且洞内表达式递归转译()
    {
        TranspileResult r = Tpl(
            "文本 名称 = \"EplStudio\"; 小数 价格 = 12.345; " +
            "文本 行 = $\"名称={名称}，价格={价格.ToString(\"F2\")}\";");
        Assert.Contains("global::System.String.Concat(", r.CSharp);
        Assert.Contains("(名称)", r.CSharp);
        Assert.Contains("价格.ToString(\"F2\")", r.CSharp);
    }

    [Fact]
    public void 插值_双写花括号输出字面花括号()
    {
        TranspileResult r = Tpl("文本 名称 = \"X\"; 文本 花 = $\"{{左}} {名称} {{右}}\";");
        Assert.Contains("\"{左} \"", r.CSharp);
        Assert.Contains("\" {右}\"", r.CSharp);
        Assert.Contains("(名称)", r.CSharp);
    }

    [Fact]
    public void 逐字字符串_反斜杠不转义()
    {
        TranspileResult r = Tpl("文本 路径 = @\"C:\\temp\\文件.txt\";");
        Assert.Contains("@\"C:\\temp\\文件.txt\"", r.CSharp);
    }

    [Fact]
    public void 原始字符串_按逐字语义生成且双引号写两遍()
    {
        TranspileResult r = Tpl("文本 原始 = \"\"\"含 \"引号\" 和 \\ 反斜杠\"\"\";");
        Assert.Contains("@\"含 \"\"引号\"\" 和 \\ 反斜杠\"", r.CSharp);
    }

    [Fact]
    public void 插值加逐字组合_洞与逐字段同时生效()
    {
        TranspileResult r = Tpl("文本 名称 = \"X\"; 文本 组合 = $@\"C:\\temp\\{名称}\";");
        Assert.Contains("@\"C:\\temp\\\"", r.CSharp);
        Assert.Contains("(名称)", r.CSharp);
    }

    [Fact]
    public void 空合并_转译为CSharp双问号且保持右结合()
    {
        TranspileResult r = Tpl(
            "文本? 可空 = 空值; 文本 回退 = 可空 ?? \"默认值\"; " +
            "文本 链 = 可空 ?? \"甲\" ?? \"乙\";");
        Assert.Contains("(可空 ?? \"默认值\")", r.CSharp);
        Assert.Contains(" ?? ", r.CSharp);
    }

    [Fact]
    public void 既有语法回归_普通字符串空条件与三元不受影响()
    {
        TranspileResult r = Tpl(
            "文本 文 = \"普通\\n换行\"; 整数? 可空 = 空值; " +
            "文本 结 = 可空?.ToString() ?? \"空\"; 整数 大 = 5 > 3 ? 5 : 3;");
        Assert.Contains("?.ToString()", r.CSharp);
        Assert.Contains(" ?? ", r.CSharp);
        Assert.Contains(" ? 5 : 3", r.CSharp);
        Assert.Contains("普通\\n换行", r.CSharp);
    }

    // ------------------------------------------------------------ 格式化与静态方法
    [Fact]
    public void ToString_接受一个格式串参数()
    {
        TranspileResult r = Tpl(
            "小数 价格 = 12.345; 文本 甲 = 价格.ToString(\"F2\"); " +
            "日期时间 时刻 = Convert.ToDateTime(\"2026-12-06 13:14:52\"); " +
            "文本 乙 = 时刻.ToString(\"yyyy-MM-dd HH:mm:ss\");");
        Assert.Contains("价格.ToString(\"F2\")", r.CSharp);
        Assert.Contains("时刻.ToString(\"yyyy-MM-dd HH:mm:ss\")", r.CSharp);
    }

    [Fact]
    public void 静态文本入口_映射到SystemString()
    {
        TranspileResult r = Tpl(
            "逻辑 空 = 文本.判空(\"\"); 逻辑 白 = 文本.判空白(\"  \"); " +
            "文本 格 = 文本.格式化(\"{0}-{1}\", \"A\", 1); " +
            "文本 拼 = 文本.拼接(\"A\", \"B\"); " +
            "文本[] 项 = { \"A\", \"B\" }; 文本 连 = 文本.连接(\"-\", 项); " +
            "整数 比 = 文本.比较(\"a\", \"A\", 真); 文本 空文 = 文本.空文本;");
        Assert.Contains("global::System.String.IsNullOrEmpty(\"\")", r.CSharp);
        Assert.Contains("global::System.String.IsNullOrWhiteSpace(\"  \")", r.CSharp);
        Assert.Contains("global::System.String.Format(", r.CSharp);
        Assert.Contains("global::System.String.Concat(\"A\", \"B\")", r.CSharp);
        Assert.Contains("global::System.String.Join(\"-\", 项)", r.CSharp);
        Assert.Contains("global::System.String.Compare(\"a\", \"A\", true)", r.CSharp);
        Assert.Contains("string.Empty", r.CSharp);
    }

    [Fact]
    public void 编码转换_映射到Encoding静态方法()
    {
        TranspileResult r = Tpl(
            "字节集 数据 = 编码.UTF8.取字节(\"中文\"); " +
            "文本 还原 = 编码.UTF8.取文本(数据); " +
            "整数 数 = 编码.UTF8.取字节数(\"中文\");");
        Assert.Contains("global::System.Text.Encoding.UTF8.GetBytes(\"中文\")", r.CSharp);
        Assert.Contains("global::System.Text.Encoding.UTF8.GetString(数据)", r.CSharp);
        Assert.Contains("global::System.Text.Encoding.UTF8.GetByteCount(\"中文\")", r.CSharp);
    }

    // ------------------------------------------------------------ 实例方法
    [Fact]
    public void 新增实例方法_全部映射到对应CSharp方法()
    {
        TranspileResult r = Tpl(
            "文本 源 = \"A,B,C\"; 文本[] 段 = 源.Split(\",\"); " +
            "整数 末 = 源.LastIndexOf(\",\"); 文本 左 = 源.PadLeft(8, '0'); " +
            "文本 右 = 源.PadRight(8, '.'); 文本 规范 = 源.Normalize(\"FormC\"); " +
            "逻辑 相等 = 源.Equals(\"A,B,C\"); 整数 比较 = 源.CompareTo(\"A,B,D\"); " +
            "文本 插入 = 源.Insert(0, \"X\"); 文本 移除 = 源.Remove(0, 2); " +
            "文本 大写 = 源.ToUpperInvariant(); 字符[] 字符 = 源.ToCharArray();");
        Assert.Contains("源.Split(\",\")", r.CSharp);
        Assert.Contains("源.LastIndexOf(\",\")", r.CSharp);
        Assert.Contains("源.PadLeft(8, '0')", r.CSharp);
        Assert.Contains("源.PadRight(8, '.')", r.CSharp);
        Assert.Contains("global::System.Text.NormalizationForm.FormC", r.CSharp);
        Assert.Contains("源.Equals(\"A,B,C\")", r.CSharp);
        Assert.Contains("源.CompareTo(\"A,B,D\")", r.CSharp);
        Assert.Contains("源.Insert(0, \"X\")", r.CSharp);
        Assert.Contains("源.Remove(0, 2)", r.CSharp);
        Assert.Contains("源.ToUpperInvariant()", r.CSharp);
        Assert.Contains("源.ToCharArray()", r.CSharp);
    }

    [Fact]
    public void 中文别名_映射到同一批方法()
    {
        TranspileResult r = Tpl(
            "文本 源 = \"A,B,C\"; 逻辑 含 = 源.包含(\"B\"); " +
            "整数 位 = 源.查找末位置(\",\"); 文本 截 = 源.截取(0, 3); " +
            "文本 换 = 源.替换(\",\", \"|\"); 文本 大 = 源.转大写();");
        Assert.Contains(".Contains(\"B\")", r.CSharp);
        Assert.Contains(".LastIndexOf(\",\")", r.CSharp);
        Assert.Contains(".Substring(0, 3)", r.CSharp);
        Assert.Contains(".Replace(\",\", \"|\")", r.CSharp);
        Assert.Contains(".ToUpper()", r.CSharp);
    }

    // ------------------------------------------------------------ 真实 bug 修复
    [Fact]
    public void 字符串别名与Length_不再被误判为窗体控件()
    {
        TranspileResult r = Tpl(
            "字符串 别名 = \"别名变量\"; 文本 净 = 别名.Trim(); " +
            "整数 长 = 别名.Length; 字节集 数据 = 编码.UTF8.取字节(\"中文\"); " +
            "整数 字节数 = 数据.Length;");
        Assert.Contains("string 别名", r.CSharp);
        Assert.Contains("别名.Trim()", r.CSharp);
        Assert.Contains("别名.Length", r.CSharp);
        Assert.Contains("数据.Length", r.CSharp);
    }

    // ------------------------------------------------------------ 参数校验
    [Fact]
    public void 参数个数与枚举白名单_错误用法明确报异常()
    {
        // 转译器把诊断包装成带行列的 TranspileException（继承 InvalidOperationException）。
        Assert.Contains("Split", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("文本 源 = \"A,B\"; 文本[] 段 = 源.Split();")).Message);
        Assert.Contains("ToString", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("小数 值 = 1.0; 文本 文 = 值.ToString(\"F2\", \"X\");")).Message);
        Assert.Contains("规范化形式", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("文本 源 = \"A\"; 文本 规范 = 源.Normalize(\"Bad\");")).Message);
        Assert.Contains("不支持字符串方法", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("文本 源 = \"A\"; 文本 文 = 源.不存在();")).Message);
        Assert.Contains("Split", Assert.ThrowsAny<InvalidOperationException>(
            () => Tpl("文本 源 = \"A\"; 文本[] 段 = 源.分割(\",\", \"|\");")).Message);
    }

    // ------------------------------------------------------------ 案例清单
    private static readonly string[] SuiteForms =
    {
        "MainForm", "取值与查找Lab", "提取与拆分Lab", "整理与对齐Lab",
        "插值与格式化Lab", "拼接与比较Lab", "编码与空值Lab",
    };

    [Fact]
    public void 字符串工作台_工程清单与窗体文件齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplStringSuiteWorkbench");
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        string[] forms = project.RootElement.GetProperty("FormNames")
            .EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(SuiteForms.Length, forms.Length);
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
    public void 字符串工作台_控件名与事件全局唯一()
    {
        string dir = Path.Combine(SamplesRoot, "EplStringSuiteWorkbench", "forms");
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
                         + "\n" + File.ReadAllText(Path.Combine(SamplesRoot, "EplStringSuiteWorkbench", "main.e"));
        foreach (string handler in handlers)
            Assert.Contains("子程序 " + handler + "(", allCode);
    }

    [Fact]
    public void 控制台课程_清单与十课入口齐全()
    {
        string dir = Path.Combine(SamplesRoot, "EplStringLessons");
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
        Assert.Contains("TryParse", main);
        Assert.True(File.Exists(Path.Combine(dir, "README.md")));
    }

    [Fact]
    public void 菜单与索引文档注册字符串案例并同步版本()
    {
        string? xamlPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        if (File.Exists(xamlPath))
        {
            string xaml = File.ReadAllText(xamlPath);
            Assert.Contains("Header=\"EPL 字符串能力实训（推荐）\"", xaml);
            Assert.Contains("Tag=\"EplStringSuiteWorkbench\"", xaml);
            Assert.Contains("Tag=\"EplStringLessons\"", xaml);
        }

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("K. EPL 字符串能力实训", index);
        Assert.Contains("EplStringSuiteWorkbench", index);
        Assert.Contains("EplStringLessons", index);

        string course = File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 18 阶段", course);
        Assert.Contains("EplStringSuiteWorkbench", course);

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());
    }

    [Fact]
    public void 语言规范_记录字符串能力与新字面量边界()
    {
        string? specPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "docs", "语言规范.md"));
        if (!File.Exists(specPath)) return;
        string spec = File.ReadAllText(specPath);
        Assert.Contains("### 字符串能力", spec);
        Assert.Contains("LastIndexOf", spec);
        Assert.Contains("PadLeft", spec);
        Assert.Contains("空合并 `??`", spec);
        Assert.Contains("原始字符串", spec);
        Assert.DoesNotContain("逐字字符串、插值字符串和原始字符串字面量暂不支持", spec);
    }
}
