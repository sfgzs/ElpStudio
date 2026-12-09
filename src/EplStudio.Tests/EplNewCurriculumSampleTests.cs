using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 16 阶段新增的 12 个 EPL 教学案例：清单、语法转译与关键 API 回归。
/// 案例本体位于 samples/&lt;Name&gt;/，由 EplStudio.Tests.csproj 的通配 Content 复制到 Samples/。
/// 真实构建与 --all 实跑由 verification-temp/verify_epl_new_samples.py 负责。
/// </summary>
public sealed class EplNewCurriculumSampleTests
{
    private static readonly (string Name, string OutputType, string[] GeneratedMarkers)[] Cases =
    {
        ("EplDesignerPropertyWorkbench", "window", new[]
        {
            "Epl_SetFormProperty(", "Epl_GetFormProperty(",
            "\"标题\"", "\"窗口尺寸策略\"", "\"画布水平滚动条\"", "\"画布垂直滚动条\"", "\"主题\"",
        }),
        ("EplSyntaxLessons", "console", new[]
        {
            "[通过]", "switch", "while", "for", "foreach", "~", "is int", "int?",
        }),
        ("EplOopTypesLab", "console", new[]
        {
            "struct", "enum", "interface", "public", "int?",
        }),
        ("EplExceptionHandlingLab", "console", new[]
        {
            "try", "catch", "finally", "Convert.ToInt32", "ArgumentException",
        }),
        ("EplThreadingLab", "console", new[]
        {
            "new global::System.Threading.Thread(", "工作线程.Join()",
            "global::System.Threading.Thread.Sleep(", "global::System.Threading.Thread.Yield(", "ManagedThreadId",
        }),
        ("EplRegexLab", "console", new[]
        {
            "Regex.IsMatch", "Regex.Match", "Regex.Replace", "Regex.Split",
        }),
        ("EplReportPrintLab", "console", new[]
        {
            "ReportFunctions.ExportPagedText(", "ReportFunctions.ExportHtmlPreview(", "ReportFunctions.ExportCsv(",
        }),
        ("EplUnsafeInteropLab", "console", new[]
        {
            "sizeof(", "typeof(", "kernel32.dll", "int*", "fixed",
        }),
        ("EplWindowRuntimeLab", "window", new[]
        {
            "Epl_EnableTray(", "Epl_CloseToTray(", "Epl_SetFormDrag(", "Epl_BindFormShortcut(",
            "Epl_RememberFormState(", "Epl_PerformWindowAction(", "Epl_SetFormProperty(",
        }),
        ("EplCaseSelfTestLab", "console", new[]
        {
            "[通过]", "[待补]", "--self-test", "65535",
        }),
        ("EplCapabilityBoundaryLab", "console", new[]
        {
            "[结论]", "必须切到 C#", "async/await", "Epl_条目(16",
        }),
        ("EplCompileErrorClinic", "console", new[]
        {
            "CS1061", "CS0501", "CS0246", "CS8632", "MouseLeftButtonUp",
        }),
    };

    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static string CaseDirectory(string name) => Path.Combine(SamplesRoot, name);

    public static IEnumerable<object[]> CaseNames() =>
        Cases.Select(c => new object[] { c.Name });

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void 案例清单与可复现文档齐全(string name)
    {
        string directory = CaseDirectory(name);
        Assert.True(Directory.Exists(directory), $"缺少案例目录：{name}");

        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "project.json")));
        JsonElement root = project.RootElement;
        Assert.Equal(name, root.GetProperty("Name").GetString());
        Assert.Equal("1.0.0", root.GetProperty("Version").GetString());
        Assert.Equal("epl", root.GetProperty("Language").GetString());
        Assert.Equal("main.e", root.GetProperty("EntryFile").GetString());

        string expectedOutput = Cases.Single(c => c.Name == name).OutputType;
        Assert.Equal(expectedOutput, root.GetProperty("OutputType").GetString());

        Assert.True(File.Exists(Path.Combine(directory, "main.e")));
        string readme = File.ReadAllText(Path.Combine(directory, "README.md"));
        Assert.Contains("学习目标", readme);
        Assert.Contains("自动验证", readme);
        Assert.True(readme.Length > 300, $"{name} 的 README 过于简略");

        if (expectedOutput == "window")
        {
            Assert.Contains("MainForm", root.GetProperty("FormNames").ToString());
            Assert.Equal("MainForm", root.GetProperty("MainFormName").GetString());
            Assert.True(File.Exists(Path.Combine(directory, "forms", "MainForm.json")));
            Assert.True(File.Exists(Path.Combine(directory, "forms", "MainForm.e")));
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(directory, "forms", "MainForm.json")))!;
            Assert.Equal("MainForm", form.Name);
            Assert.True(form.Controls.Count >= 8, $"{name} 窗体控件数量不足");
        }
        else
        {
            string entry = File.ReadAllText(Path.Combine(directory, "main.e"));
            Assert.Contains("--all", entry);
            Assert.Contains("[通过]", entry);
        }
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void 案例EPL源码可转译且包含关键API(string name)
    {
        string directory = CaseDirectory(name);
        var spec = Cases.Single(c => c.Name == name);

        string combined = string.Join(Environment.NewLine,
            Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => File.ReadAllText(p)));
        Assert.True(combined.Length > 100, $"{name} 的 EPL 源码为空");

        ProgramNode program = new Parser(new Lexer(combined).Tokenize()).ParseProgram();
        string generated;
        if (spec.OutputType == "window")
        {
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(directory, "forms", "MainForm.json")))!;
            generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        }
        else
        {
            generated = new CSharpTranspiler().Transpile(program).CSharp;
        }

        Assert.True(generated.Length > 500, $"{name} 生成代码异常短");
        foreach (string marker in spec.GeneratedMarkers)
            Assert.Contains(marker, generated);
    }

    [Fact]
    public void 窗体运行时案例的托盘启用顺序先于隐藏到托盘()
    {
        string generated = Transpile("EplWindowRuntimeLab");
        int enable = generated.IndexOf("Epl_EnableTray(", StringComparison.Ordinal);
        int close = generated.IndexOf("Epl_CloseToTray(", StringComparison.Ordinal);
        Assert.True(enable >= 0 && close >= 0, "缺少托盘相关调用");
        Assert.True(enable < close, "必须先 启用系统托盘，再 关闭时隐藏到托盘");
    }

    [Fact]
    public void 索引与课程文档同步列出全部新案例()
    {
        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        string course = File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        foreach (var (name, _, _) in Cases)
        {
            Assert.Contains(name, index);
            Assert.Contains(name, course);
        }

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());
    }

    [Fact]
    public void 教学菜单注册全部新案例()
    {
        // 源码文件不一定随测试输出复制；存在时校验，不存在时跳过，避免脆弱的路径依赖。
        string? source = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        if (!File.Exists(source)) return;

        string xaml = File.ReadAllText(source);
        Assert.Contains("Header=\"EPL 控制台速查与回归（可选）\"", xaml);
        foreach (var (name, _, _) in Cases)
            Assert.Contains($"Tag=\"{name}\"", xaml);
    }

    private static string Transpile(string name)
    {
        string directory = CaseDirectory(name);
        string combined = string.Join(Environment.NewLine,
            Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => File.ReadAllText(p)));
        ProgramNode program = new Parser(new Lexer(combined).Tokenize()).ParseProgram();
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(directory, "forms", "MainForm.json")))!;
        return new CSharpTranspiler().Transpile(program, form).CSharp;
    }
}
