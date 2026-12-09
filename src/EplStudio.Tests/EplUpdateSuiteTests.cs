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
/// 第 33 阶段：EplUpdateSuiteWorkbench（程序更新与版本管理，6 窗）。
/// 覆盖清单、控件名交叉校验、事件处理器、多窗体导航转译、菜单/文档/版本。
/// 真实 CompilerHost 构建由 verification-temp/verify_epl_update.py 负责。
/// </summary>
public sealed class EplUpdateSuiteTests
{
    private const string SampleName = "EplUpdateSuiteWorkbench";

    private static readonly string[] ExpectedForms =
    {
        "MainForm", "版本比较Lab", "检查更新Lab", "哈希校验Lab", "备份回滚Lab", "发布清单Lab",
    };

    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");
    private static string SampleDirectory => Path.Combine(SamplesRoot, SampleName);

    [Fact]
    public void 工作台清单与六个窗体齐全()
    {
        Assert.True(Directory.Exists(SampleDirectory), $"缺少工作台目录：{SampleName}");

        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(SampleDirectory, "project.json")));
        JsonElement root = project.RootElement;
        Assert.Equal(SampleName, root.GetProperty("Name").GetString());
        Assert.Equal("1.0.0", root.GetProperty("Version").GetString());
        Assert.Equal("window", root.GetProperty("OutputType").GetString());
        Assert.Equal("epl", root.GetProperty("Language").GetString());
        Assert.Equal("main.e", root.GetProperty("EntryFile").GetString());
        Assert.Equal("MainForm", root.GetProperty("MainFormName").GetString());

        string[] forms = root.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();
        Assert.Equal(ExpectedForms, forms);

        Assert.True(File.Exists(Path.Combine(SampleDirectory, "main.e")));
        string readme = File.ReadAllText(Path.Combine(SampleDirectory, "README.md"));
        foreach (string word in new[] { "学习目标", "子窗口", "多窗口", "边界", "自动验证" })
            Assert.Contains(word, readme);

        foreach (string formName in ExpectedForms)
        {
            string jsonPath = Path.Combine(SampleDirectory, "forms", formName + ".json");
            string ePath = Path.Combine(SampleDirectory, "forms", formName + ".e");
            Assert.True(File.Exists(jsonPath), $"缺少 {formName}.json");
            Assert.True(File.Exists(ePath), $"缺少 {formName}.e");

            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(jsonPath))!;
            Assert.Equal(formName, form.Name);
            Assert.True(form.Controls.Count >= 8, $"{formName} 控件数量不足（{form.Controls.Count}）");
        }
    }

    [Fact]
    public void 控件名全局唯一且代码页引用一致()
    {
        var allControls = new HashSet<string>(StringComparer.Ordinal);
        var controlsByForm = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (string formName in ExpectedForms)
        {
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(SampleDirectory, "forms", formName + ".json")))!;
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var control in form.Controls)
            {
                Assert.True(allControls.Add(control.Name),
                    $"{SampleName} 控件名重复：{control.Name}（多窗体工程必须全局唯一）");
                names.Add(control.Name);
            }
            controlsByForm[formName] = names;
        }

        foreach (string formName in ExpectedForms)
        {
            string epl = File.ReadAllText(Path.Combine(SampleDirectory, "forms", formName + ".e"));
            var referenced = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in Regex.Matches(epl, "控件文本\\(\"([^\"]+)\"\\)"))
                referenced.Add(match.Groups[1].Value);
            foreach (Match match in Regex.Matches(epl, "设置控件文本\\(\"([^\"]+)\""))
                referenced.Add(match.Groups[1].Value);

            foreach (string name in referenced)
                Assert.True(controlsByForm[formName].Contains(name),
                    $"{formName}.e 引用的控件不存在于窗体 JSON：{name}");
        }
    }

    [Fact]
    public void 事件处理器完整且多窗体导航可转译()
    {
        var handlers = new HashSet<string>(StringComparer.Ordinal);
        var forms = new List<FormDefinition>();

        foreach (string formName in ExpectedForms)
        {
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(SampleDirectory, "forms", formName + ".json")))!;
            forms.Add(form);

            foreach (var control in form.Controls)
            {
                Collect(handlers, control.ClickHandler);
                Collect(handlers, control.SelectionChangedHandler);
                Collect(handlers, control.TextChangedHandler);
                Collect(handlers, control.CustomEventHandler);
                Collect(handlers, control.ChangedHandler);
            }
            Collect(handlers, form.LoadedHandler);
        }

        string epl = CombineEpl(SampleDirectory);
        Assert.True(epl.Length > 500, "EPL 源码为空");
        foreach (string handler in handlers)
            Assert.Contains("子程序 " + handler + "(", epl);

        ProgramNode program = new Parser(new Lexer(epl).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm").CSharp;
        Assert.Contains("Epl_ShowForm(", generated);
        Assert.Contains("CryptoFunctions.Sha256Hex", generated);
        Assert.Contains("SelectionChanged +=", generated);
        Assert.Contains("CompareTo", generated);
    }

    [Fact]
    public void 菜单文档与课程版本同步()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;

        string menu = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("Header=\"EPL 界面化补齐实训（推荐）\"", menu);
        Assert.Contains("Tag=\"" + SampleName + "\"", menu);

        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("P. EPL 界面化补齐工作台", index);
        Assert.Contains(SampleName, index);

        string course = File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("第 33 阶段", course);
        Assert.Contains(SampleName, course);

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());

        string planPath = Path.Combine(repositoryRoot, "docs", "ELP完善计划书.md");
        if (File.Exists(planPath))
        {
            string plan = File.ReadAllText(planPath);
            Assert.Contains(SampleName, plan);
            Assert.Contains("- [x] **阶段 33", plan);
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
        var seenReferences = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("引用 ", StringComparison.Ordinal) && !seenReferences.Add(trimmed))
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
