using System.Text.Json;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>第 27 阶段：EPL 语言版多语言教学案例的清单、转译契约与菜单注册。</summary>
public sealed class EplLocalizationSampleTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    [Fact]
    public void 分课案例_八课与自检齐备()
    {
        string dir = Path.Combine(SamplesRoot, "EplLocalizationLessons");
        Assert.True(File.Exists(Path.Combine(dir, "main.e")));
        string source = File.ReadAllText(Path.Combine(dir, "main.e"));
        for (int lesson = 1; lesson <= 8; lesson++)
            Assert.Contains($"子程序 第{lesson}课()", source);
        Assert.Contains("文本.格式化", source);
        Assert.Contains("[通过]", source);
        Assert.Contains("[失败]", source);
        Assert.Contains("--all", source);
        Assert.True(File.ReadAllText(Path.Combine(dir, "README.md")).Length > 200);

        using JsonDocument manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        Assert.Equal("epl", manifest.RootElement.GetProperty("Language").GetString());
        Assert.Equal("console", manifest.RootElement.GetProperty("OutputType").GetString());
    }

    [Fact]
    public void 多窗口案例_四窗体与共享取译文()
    {
        string dir = Path.Combine(SamplesRoot, "EplLocalizationSuiteWorkbench");
        using JsonDocument manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(dir, "project.json")));
        string[] forms = manifest.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();
        Assert.Equal(4, forms.Length);
        foreach (string form in forms)
        {
            Assert.True(File.Exists(Path.Combine(dir, "forms", form + ".json")), form + " 布局缺失");
            Assert.True(File.Exists(Path.Combine(dir, "forms", form + ".e")), form + " 代码页缺失");
        }
        string main = File.ReadAllText(Path.Combine(dir, "main.e"));
        Assert.Contains("静态变量 总当前子窗", main);
        Assert.Contains("子程序 取译文", main);
        foreach (string file in Directory.GetFiles(Path.Combine(dir, "forms"), "*.e"))
            Assert.Contains("引用 main;", File.ReadAllText(file));
    }

    [Fact]
    public void 代码页引用的控件名必须在对应窗体中存在()
    {
        string dir = Path.Combine(SamplesRoot, "EplLocalizationSuiteWorkbench", "forms");
        foreach (string codeFile in Directory.GetFiles(dir, "*.e"))
        {
            string formName = Path.GetFileNameWithoutExtension(codeFile);
            string layout = Path.Combine(dir, formName + ".json");
            Assert.True(File.Exists(layout), formName + " 缺布局文件");
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(layout));
            var names = document.RootElement.GetProperty("Controls").EnumerateArray()
                .Select(c => c.GetProperty("Name").GetString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string code = File.ReadAllText(codeFile);
            var refs = System.Text.RegularExpressions.Regex.Matches(code,
                "设置控件文本\\(\"([^\"]+)\"|控件文本\\(\"([^\"]+)\"")
                .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Distinct();
            foreach (string reference in refs)
                Assert.True(names.Contains(reference), $"{formName} 引用了不存在的控件：{reference}");
        }
    }

    [Fact]
    public void 生成代码_多语言子程序与控件文本调用()
    {
        string dir = Path.Combine(SamplesRoot, "EplLocalizationLessons");
        string source = File.ReadAllText(Path.Combine(dir, "main.e"));
        TranspileResult result = new CSharpTranspiler().Transpile(
            new Parser(new Lexer(source).Tokenize()).ParseProgram());
        Assert.Contains("Epl_取译文", result.CSharp);
        Assert.Contains("String.Format", result.CSharp);
        Assert.Contains("Contains(\"{0}\")", result.CSharp);
    }

    [Fact]
    public void 菜单与索引_登记EPL多语言案例()
    {
        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        Assert.Contains("EplLocalizationLessons", index);
        Assert.Contains("EplLocalizationSuiteWorkbench", index);

        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "EplStudio.sln")))
            root = root.Parent;
        if (root is null) return;
        string xaml = File.ReadAllText(Path.Combine(root.FullName, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("Tag=\"EplLocalizationSuiteWorkbench\"", xaml);
        Assert.Contains("Tag=\"EplLocalizationLessons\"", xaml);
    }
}
