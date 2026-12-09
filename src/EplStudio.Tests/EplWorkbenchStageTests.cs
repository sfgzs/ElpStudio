using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 阶段 34–43 界面化补齐：9 个新工作台的清单、控件/事件、多窗体转译、菜单/文档/版本。
/// 真实 CompilerHost 构建由 verification-temp/verify_epl_*.py 负责。
/// </summary>
public sealed class EplWorkbenchStageTests
{
    private sealed record Workbench(string Name, int FormCount, string Stage, string Marker, string[] Forms);

    private static readonly Workbench[] Workbenches =
    {
        new("EplVisionSuiteWorkbench", 6, "第 34 阶段", "帧",
            new[] { "MainForm", "触发配置Lab", "帧预览Lab", "结果判定Lab", "阈值与重试Lab", "硬件边界Lab" }),
        new("EplDesktopInteractionSuiteWorkbench", 6, "第 35 阶段", "剪贴板",
            new[] { "MainForm", "文件选择Lab", "拖拽模拟Lab", "剪贴板Lab", "开机自启Lab", "单实例与通知Lab" }),
        new("EplSyntaxSuiteWorkbench", 8, "第 36 阶段", "假如",
            new[] { "MainForm", "变量与类型Lab", "运算符与转换Lab", "条件与假如Lab", "循环Lab",
                    "方法与递归Lab", "数组与集合Lab", "综合练习Lab" }),
        new("EplOopSuiteWorkbench", 6, "第 37 阶段", "结构体",
            new[] { "MainForm", "类与对象Lab", "结构体与值语义Lab", "枚举与状态机Lab",
                    "接口与多态Lab", "属性与索引器Lab" }),
        new("EplDiagnosticsSuiteWorkbench", 6, "第 38 阶段", "正则",
            new[] { "MainForm", "异常分类Lab", "捕获与最后Lab", "线程Lab", "定时器Lab", "正则测试Lab" }),
        new("EplReportSuiteWorkbench", 5, "第 39 阶段", "分页报表文本",
            new[] { "MainForm", "分页文本Lab", "HTML预览Lab", "CSV导出Lab", "打印预览Lab" }),
        new("EplBoundarySuiteWorkbench", 5, "第 40 阶段", "T01",
            new[] { "MainForm", "能力对照Lab", "常见坑速查Lab", "编译错误门诊Lab", "自测范式Lab" }),
        new("EplCollectionAdvancedSuiteWorkbench", 5, "第 41 阶段", "判断键存在",
            new[] { "MainForm", "自定义排序Lab", "字典遍历与TryGetValueLab", "去重统计Lab", "遍历删除边界Lab" }),
        new("EplUnsafeInteropWorkbench", 4, "第 43 阶段", "sizeof",
            new[] { "MainForm", "sizeof与typeofLab", "API调用Lab", "指针与固定边界Lab" }),
    };

    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    public static IEnumerable<object[]> Names() => Workbenches.Select(w => new object[] { w.Name });

    [Theory]
    [MemberData(nameof(Names))]
    public void 工作台清单与窗体齐全(string name)
    {
        Workbench spec = Workbenches.Single(w => w.Name == name);
        string directory = Path.Combine(SamplesRoot, name);
        Assert.True(Directory.Exists(directory), "缺少工作台目录：" + name);

        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "project.json")));
        JsonElement root = project.RootElement;
        Assert.Equal(name, root.GetProperty("Name").GetString());
        Assert.Equal("1.0.0", root.GetProperty("Version").GetString());
        Assert.Equal("window", root.GetProperty("OutputType").GetString());
        Assert.Equal("epl", root.GetProperty("Language").GetString());
        Assert.Equal("MainForm", root.GetProperty("MainFormName").GetString());
        string[] forms = root.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();
        Assert.Equal(spec.Forms, forms);

        string readme = File.ReadAllText(Path.Combine(directory, "README.md"));
        foreach (string word in new[] { "学习目标", "子窗口", "多窗口", "边界", "自动验证" })
            Assert.Contains(word, readme);

        foreach (string formName in spec.Forms)
        {
            string jsonPath = Path.Combine(directory, "forms", formName + ".json");
            string ePath = Path.Combine(directory, "forms", formName + ".e");
            Assert.True(File.Exists(jsonPath), $"{name} 缺少 {formName}.json");
            Assert.True(File.Exists(ePath), $"{name} 缺少 {formName}.e");
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(jsonPath))!;
            Assert.Equal(formName, form.Name);
            Assert.True(form.Controls.Count >= 8, $"{name}/{formName} 控件数量不足（{form.Controls.Count}）");
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void 控件事件与多窗体转译完整(string name)
    {
        Workbench spec = Workbenches.Single(w => w.Name == name);
        string directory = Path.Combine(SamplesRoot, name);
        var allControls = new HashSet<string>(StringComparer.Ordinal);
        var handlers = new HashSet<string>(StringComparer.Ordinal);
        var forms = new List<FormDefinition>();

        foreach (string formName in spec.Forms)
        {
            string jsonPath = Path.Combine(directory, "forms", formName + ".json");
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(jsonPath))!;
            forms.Add(form);
            var formControls = new HashSet<string>(StringComparer.Ordinal);
            foreach (var control in form.Controls)
            {
                Assert.True(allControls.Add(control.Name),
                    $"{name} 控件名重复：{control.Name}（多窗体工程必须全局唯一）");
                formControls.Add(control.Name);
                Collect(handlers, control.ClickHandler);
                Collect(handlers, control.SelectionChangedHandler);
                Collect(handlers, control.TextChangedHandler);
                Collect(handlers, control.CustomEventHandler);
                Collect(handlers, control.ChangedHandler);
            }
            Collect(handlers, form.LoadedHandler);

            string eplForm = File.ReadAllText(Path.Combine(directory, "forms", formName + ".e"));
            foreach (Match match in Regex.Matches(eplForm, "控件文本\\(\"([^\"]+)\"\\)"))
                Assert.True(formControls.Contains(match.Groups[1].Value),
                    $"{formName}.e 引用的控件不存在：{match.Groups[1].Value}");
            foreach (Match match in Regex.Matches(eplForm, "设置控件文本\\(\"([^\"]+)\""))
                Assert.True(formControls.Contains(match.Groups[1].Value),
                    $"{formName}.e 引用的控件不存在：{match.Groups[1].Value}");
        }

        string epl = CombineEpl(directory);
        foreach (string handler in handlers)
            Assert.Contains("子程序 " + handler + "(", epl);

        ProgramNode program = new Parser(new Lexer(epl).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm").CSharp;
        Assert.Contains("Epl_ShowForm(", generated);
        Assert.Contains(spec.Marker, epl);
    }

    [Fact]
    public void 菜单文档版本同步()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;

        string menu = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("Header=\"EPL 界面化补齐实训（推荐）\"", menu);
        Assert.Contains("Header=\"EPL 语言能力工作台（推荐）\"", menu);
        foreach (Workbench spec in Workbenches)
            Assert.Contains("Tag=\"" + spec.Name + "\"", menu);

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("P. EPL 界面化补齐工作台", index);
        Assert.Contains("Q. EPL 语言能力工作台", index);
        foreach (Workbench spec in Workbenches)
            Assert.Contains(spec.Name, index);

        string course = File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 34–43 阶段", course);
        foreach (Workbench spec in Workbenches)
            Assert.Contains(spec.Name, course);

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());

        string planPath = Path.Combine(repositoryRoot, "docs", "ELP完善计划书.md");
        if (File.Exists(planPath))
        {
            string plan = File.ReadAllText(planPath);
            foreach (Workbench spec in Workbenches)
                Assert.Contains(spec.Name, plan);
        }
    }

    private static void Collect(HashSet<string> handlers, string? handler)
    {
        if (!string.IsNullOrWhiteSpace(handler))
            handlers.Add(handler.Trim());
    }

    private static string CombineEpl(string directory)
    {
        var builder = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("引用 ", StringComparison.Ordinal) && !seen.Add(trimmed))
                    continue;
                builder.AppendLine(line);
            }
        }
        return builder.ToString();
    }

    private static string? FindRepositoryRoot()
    {
        string directory = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            directory = Path.GetFullPath(Path.Combine(directory, ".."));
            if (File.Exists(Path.Combine(directory, "src", "EplStudio.App", "MainWindow.xaml")))
                return directory;
        }
        return null;
    }
}
