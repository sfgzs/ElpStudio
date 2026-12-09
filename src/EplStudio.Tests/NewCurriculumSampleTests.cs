using System.Text.Json;
using System.Text.RegularExpressions;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 12–15 阶段新增案例的清单验证：工程元数据、设计器窗体、STA 入口、
/// 菜单注册、课程版本与三份索引文档是否同步。
/// </summary>
public sealed class NewCurriculumSampleTests
{
    private static readonly string[] Designers =
    {
        "DesignerDataGridWorkbench", "DesignerMultiWindowWorkbench", "DesignerMvvmWorkbench",
        "DesignerTrendWorkbench", "DesignerLocalizationWorkbench"
    };

    private static readonly string[] Consoles =
    {
        "DelegatesAndEventsLab", "ModernCSharpSyntaxLab", "AsyncPitfallsLab",
        "MemoryAndDisposalLab", "ReflectionAndAttributesLab", "DesignPatternsLab",
        "TestingAdvancedLab", "DiagnosticsAndPerformanceLab", "SecurityByDesignLab",
        "PackagingAndCiLab", "EplToCSharpTranslationLab", "SignalRRealtimeWorkbench",
        "CsvXmlSerializationLab", "GlobalizationLab", "LocalizationCourse", "UpdateAndVersioningLab", "MachineVisionLab", "DesktopInteractionLab", "ArchitectureLayersLab"
    };

    private static string CourseRoot =>
        Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");

    private static IEnumerable<string> All => Designers.Concat(Consoles);

    [Fact]
    public void AllNewSamplesHaveManifestProgramAndReadme()
    {
        foreach (string caseName in All)
        {
            string directory = Path.Combine(CourseRoot, caseName);
            Assert.True(Directory.Exists(directory), caseName + " 目录缺失");

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(directory, "project.json")));
            JsonElement manifest = document.RootElement;
            Assert.Equal("csharp", manifest.GetProperty("Language").GetString());
            Assert.Equal("1.0.0", manifest.GetProperty("Version").GetString());
            Assert.Equal("Program.cs", manifest.GetProperty("EntryFile").GetString());
            Assert.Equal("net8.0", manifest.GetProperty("TargetFramework").GetString());
            Assert.Equal(Designers.Contains(caseName) ? "window" : "console",
                manifest.GetProperty("OutputType").GetString());
            Assert.True(File.Exists(Path.Combine(directory, "Program.cs")), caseName + " 缺 Program.cs");
            Assert.True(File.ReadAllText(Path.Combine(directory, "README.md")).Length > 200,
                caseName + " README 过短");
        }
    }

    [Fact]
    public void DesignerSamplesHaveFormsCodeBehindAndStaEntry()
    {
        foreach (string caseName in Designers)
        {
            string directory = Path.Combine(CourseRoot, caseName);
            string[] forms = Directory.GetFiles(Path.Combine(directory, "forms"), "*.json");
            Assert.NotEmpty(forms);
            foreach (string formFile in forms)
            {
                FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                    File.ReadAllText(formFile))!;
                Assert.False(string.IsNullOrWhiteSpace(form.Name));
                Assert.NotEmpty(form.Controls);
                Assert.True(File.Exists(Path.Combine(directory, form.Name + ".cs")),
                    caseName + " 缺 " + form.Name + ".cs");
            }

            string program = File.ReadAllText(Path.Combine(directory, "Program.cs"));
            Assert.Contains("[STAThread]", program);
            Assert.Contains("new Application()", program);
            bool hasInitializeComponent = Directory.GetFiles(directory, "*.cs")
                .Any(file => File.ReadAllText(file).Contains("InitializeComponent();"));
            Assert.True(hasInitializeComponent, caseName + " code-behind 未调用 InitializeComponent()");
        }
    }

    [Fact]
    public void DesignerFormsAdaptWindowToContentSoScrollbarsAreNotUnconditional()
    {
        // 课程里每个设计器窗体都曾把窗口外框尺寸直接当成画布尺寸，导致运行窗口
        // 无条件出现水平/垂直滚动条。这里扫描全部 forms/*.json，确认生成代码
        // 都带上了与 EPL 窗口一致的自适应策略。
        foreach (string caseName in Designers)
        {
            string formsDir = Path.Combine(CourseRoot, caseName, "forms");
            foreach (string formFile in Directory.GetFiles(formsDir, "*.json"))
            {
                FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                    File.ReadAllText(formFile))!;
                string source = DesignerFormCodeGenerator.Generate([form]);
                if (form.WindowState is "Maximized" or "Minimized")
                {
                    Assert.Contains("this.SizeToContent = SizeToContent.Manual;", source);
                    continue;
                }
                Assert.Contains("this.SizeToContent = SizeToContent.WidthAndHeight;", source);
                Assert.Contains(
                    "this.ContentRendered += (_, _) => this.SizeToContent = SizeToContent.Manual;", source);
                Assert.Contains("SystemParameters.WorkArea.Width < 设计画布.Width + 48", source);
            }
        }
    }

    [Fact]
    public void ConsoleSamplesHaveSeparateRulesSource()
    {
        foreach (string caseName in Consoles)
        {
            string directory = Path.Combine(CourseRoot, caseName);
            string[] sources = Directory.GetFiles(directory, "*.cs");
            Assert.True(sources.Length >= 2,
                caseName + " 应把可测规则拆到独立源码文件");
            string program = File.ReadAllText(Path.Combine(directory, "Program.cs"));
            Assert.Contains("Console.OutputEncoding", program);
        }
    }

    [Fact]
    public void CourseVersionIsBumpedSoUserCopiesReceiveTheUpdate()
    {
        string manifest = File.ReadAllText(Path.Combine(CourseRoot, "project.json"));
        using JsonDocument document = JsonDocument.Parse(manifest);
        string version = document.RootElement.GetProperty("Version").GetString() ?? "";
        Assert.True(Version.Parse(version) > new Version(1, 5, 0),
            "课程版本必须高于 1.5.0，否则同版本用户副本会被复用而收不到修复。");
    }

    [Fact]
    public void IndexAndCourseDocumentsListAllNewSamples()
    {
        string index = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "README.md"));
        string course = File.ReadAllText(Path.Combine(CourseRoot, "README.md"));
        string plan = File.ReadAllText(Path.Combine(CourseRoot, "CSharp学习路线.md"));
        foreach (string caseName in All)
        {
            Assert.Contains(caseName, index);
            Assert.Contains(caseName, course);
            Assert.Contains(caseName, plan);
        }
        Assert.Contains("第 12 阶段", plan);
        Assert.Contains("第 15 阶段", plan);
    }

    [Fact]
    public void MainWindowRegistersAllNewSamples()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return; // 独立测试运行环境没有源码树时跳过
        string menu = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml"));
        foreach (string caseName in All)
            Assert.Contains(caseName + @"\project.json", menu);
    }

    [Fact]
    public void DesignerDoubleClickUsesTheSameEventFieldAsGenerator()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;
        string source = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml.cs"));
        // C# 工程双击 CheckBox 必须写 ChangedHandler（生成器绑 Click 的来源），
        // 否则会写成 ClickHandler 而生成器不认，控件静默失效。
        Assert.Contains("csharpCheckBox", source);
        Assert.Contains("control.ChangedHandler = handlerName", source);
    }

    [Fact]
    public void AllCourseSourcesWithNullableAnnotationsDeclareAnnotationContext()
    {
        // 实时诊断会对整个编译（包含所有源文件）报告 CS8632，因此每个含可空注解的
        // 源码文件都必须显式启用注解上下文；未重建编译宿主的旧版本 IDE 也依赖这层保障。
        int checkedFiles = 0;
        foreach (string file in Directory.EnumerateFiles(CourseRoot, "*.cs", SearchOption.AllDirectories))
        {
            // 只看相对课程目录的部分：CourseRoot 自身位于测试输出的 bin/Debug 下，
            // 用整条路径判断 bin/obj 会把所有源码都误过滤掉。
            string relative = Path.GetRelativePath(CourseRoot, file);
            string[] segments = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Contains("bin") || segments.Contains("obj")) continue;
            string source = File.ReadAllText(file);
            if (!Regex.IsMatch(source, @"[A-Za-z0-9_]\?")) continue;
            checkedFiles++;
            Assert.Contains("#nullable enable annotations", source);
        }
        Assert.True(checkedFiles >= 40, $"应扫描到课程中大量使用可空注解的源码文件，实际 {checkedFiles} 个。");
    }

    [Fact]
    public void WritableCourseCopyShipsTheNullableAnnotationFix()
    {
        // 版本升级必须把修复真正送到用户文档目录下的新副本，而不是只改内置样例。
        string userSamples = Path.Combine(Path.GetTempPath(), "EplStudio-NullableUpgradeTests", Guid.NewGuid().ToString("N"));
        string oldSample = Path.Combine(userSamples, "ProgrammingFundamentalsCourse");
        Directory.CreateDirectory(oldSample);
        File.WriteAllText(Path.Combine(oldSample, "project.json"),
            "{\"Name\":\"old\",\"Version\":\"1.0.0\",\"EntryFile\":\"main.e\"}");
        try
        {
            string installedVersion = EplStudio.App.ProjectManifestStore.Read(
                Path.Combine(CourseRoot, "project.json")).Version;
            string openedPath = EplStudio.App.LearningSampleStore.GetWritableSamplePath(
                Path.Combine(AppContext.BaseDirectory, "Samples"), userSamples, "ProgrammingFundamentalsCourse");
            Assert.Contains("-v" + installedVersion, openedPath);
            string program = File.ReadAllText(Path.Combine(openedPath, "AsyncPitfallsLab", "Program.cs"));
            Assert.Contains("#nullable enable annotations", program);
            Assert.Contains("string? line = Console.ReadLine();", program);
        }
        finally
        {
            if (Directory.Exists(userSamples)) Directory.Delete(userSamples, recursive: true);
        }
    }

    [Fact]
    public void CompilerHostUsesSharedNullableContextForAllCompilations()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;
        string host = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.CompilerHost", "Program.cs"));
        // 未显式声明时只启用注解上下文：string? 合法（无 CS8632），且不打开可空性分析告警。
        Assert.Contains("private static NullableContextOptions ResolveNullableContext(BuildRequest request)", host);
        Assert.Contains("return NullableContextOptions.Annotations;", host);
        Assert.Contains("\"enable\" => NullableContextOptions.Enable,", host);
        Assert.Contains("\"disable\" => NullableContextOptions.Disable,", host);
        // 补全/实时诊断、EPL 转译编译、C# 正式构建三处编译选项必须共用同一解析结果。
        Assert.Contains("NullableContextOptions nullableOptions = ResolveNullableContext(request);", host);
        Assert.Contains("nullableContextOptions: nullableOptions", host);
        Assert.Equal(2, Regex.Matches(host, @"nullableContextOptions: ResolveNullableContext\(request\)").Count);
    }

    [Fact]
    public void CourseFormsDefaultToAutoSizingAndAutoScrollbars()
    {
        // 课程样例 JSON 不含新字段，反序列化必须得到默认 Auto，保证旧副本行为零回归。
        int forms = 0;
        foreach (string file in Directory.EnumerateFiles(CourseRoot, "*.json", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(CourseRoot, file);
            string[] segments = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Contains("bin") || segments.Contains("obj")) continue;
            if (!relative.Replace('\\', '/').Contains("/forms/")) continue;
            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(file))!;
            Assert.Equal("Auto", form.SizeToContentMode);
            Assert.Equal("Auto", form.CanvasHorizontalScrollBarVisibility);
            Assert.Equal("Auto", form.CanvasVerticalScrollBarVisibility);
            forms++;
        }
        Assert.True(forms >= 9, $"应扫描到全部设计器窗体，实际 {forms} 个。");
    }

    [Fact]
    public void PropertyPanelExposesWindowSizingScrollBarsAndDiagnostics()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;
        string xaml = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("FormSizeToContentModeBox", xaml);
        Assert.Contains("FormCanvasHorizontalScrollBarBox", xaml);
        Assert.Contains("FormCanvasVerticalScrollBarBox", xaml);
        Assert.Contains("FormSizeDiagnosticsText", xaml);
        Assert.Contains("FormContentBoundsText", xaml);
        Assert.Contains("宽度（画布/客户区）", xaml);

        string code = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml.cs"));
        Assert.Contains("_form.SizeToContentMode = sizeToContentMode", code);
        Assert.Contains("_form.CanvasHorizontalScrollBarVisibility = horizontalVisibility", code);
        Assert.Contains("_form.CanvasVerticalScrollBarVisibility = verticalVisibility", code);
        Assert.Contains("UpdateFormSizeDiagnostics()", code);
        Assert.Contains("\"Auto\" or \"Manual\" or \"Width\" or \"Height\"", code);

        string snapshot = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "DesignerFormSnapshot.cs"));
        Assert.Contains("target.SizeToContentMode = snapshot.SizeToContentMode", snapshot);
        Assert.Contains("target.CanvasHorizontalScrollBarVisibility = snapshot.CanvasHorizontalScrollBarVisibility", snapshot);
        Assert.Contains("target.CanvasVerticalScrollBarVisibility = snapshot.CanvasVerticalScrollBarVisibility", snapshot);
    }

    [Fact]
    public void BothGenerationPathsHonorNewFormProperties()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;
        string csharpGenerator = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.Language", "Compiler", "DesignerFormCodeGenerator.cs"));
        Assert.Contains("SizeToContentValue(form.SizeToContentMode)", csharpGenerator);
        Assert.Contains("ScrollBarValue(form.CanvasHorizontalScrollBarVisibility)", csharpGenerator);
        Assert.Contains("ScrollBarValue(form.CanvasVerticalScrollBarVisibility)", csharpGenerator);

        string eplTranspiler = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.Language", "Transpiler", "CSharpTranspiler.cs"));
        Assert.Contains("form.SizeToContentMode", eplTranspiler);
        Assert.Contains("form.CanvasHorizontalScrollBarVisibility", eplTranspiler);
        Assert.Contains("form.CanvasVerticalScrollBarVisibility", eplTranspiler);
    }

    [Fact]
    public void DesignPreviewRendersWindowStylesLive()
    {
        string? repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null) return;

        string xaml = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("DesignerVerticalScrollBar", xaml);
        Assert.Contains("DesignerHorizontalScrollBar", xaml);
        Assert.Contains("DesignerVerticalScrollThumb", xaml);
        Assert.Contains("DesignerHorizontalScrollThumb", xaml);
        Assert.Contains("DesignerSizeStrategyBadge", xaml);
        Assert.Contains("DesignerSizeStrategyText", xaml);
        Assert.Contains("DesignerScrollCorner", xaml);
        Assert.Contains("DesignerCanvasViewportGrid", xaml);

        string code = File.ReadAllText(Path.Combine(repositoryRoot, "src", "EplStudio.App", "MainWindow.xaml.cs"));
        Assert.Contains("DesignerScrollBarPreviewRules.Resolve(_form, contentWidth, contentHeight)", code);
        Assert.Contains("ApplyDesignerScrollBarPreview(preview)", code);
        Assert.Contains("_designerPreviewScrollWidth", code);
        Assert.Contains("GetDesignerContentBounds()", code);

        string rules = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.App", "DesignerScrollBarPreviewRules.cs"));
        Assert.Contains("NonClientHeight = 39", rules);
        Assert.Contains("ScrollBarThickness = 17", rules);
        Assert.Contains("ShouldShow", rules);

        string csproj = File.ReadAllText(
            Path.Combine(repositoryRoot, "src", "EplStudio.Tests", "EplStudio.Tests.csproj"));
        Assert.Contains("DesignerScrollBarPreviewRules.cs", csproj);
    }

    [Fact]
    public void PropertyPanelShowsCodeForEveryDesignerProperty()
    {
        string? root = FindRepositoryRoot();
        Assert.NotNull(root);
        string xaml = File.ReadAllText(Path.Combine(root!, "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("代码控制（运行期读写全部属性）", xaml);
        Assert.Contains("x:Name=\"DesignerCodePropertyBox\"", xaml);
        Assert.Contains("x:Name=\"DesignerCodePreviewBox\"", xaml);
        Assert.Contains("CopyDesignerCode_Click", xaml);
        Assert.Contains("CopyAllDesignerCode_Click", xaml);
        Assert.Contains("设计器.Set / 设计器.Get", xaml);

        string code = File.ReadAllText(Path.Combine(root!, "src", "EplStudio.App", "MainWindow.xaml.cs"));
        Assert.Contains("DesignerPropertyCatalog.FormProperties", code);
        Assert.Contains("DesignerPropertyCatalog.ReadDesignValues(_form)", code);
        Assert.Contains("设计器.Set(\\\"", code);
        Assert.Contains("EnsureDesignerCodePropertyItems()", code);
        Assert.Contains("UpdateDesignerCodePreview()", code);
    }

    [Fact]
    public void EplPathCanControlAllFormPropertiesFromCode()
    {
        string? root = FindRepositoryRoot();
        Assert.NotNull(root);
        string transpiler = File.ReadAllText(
            Path.Combine(root!, "src", "EplStudio.Language", "Transpiler", "CSharpTranspiler.cs"));
        Assert.Contains("\"设置窗体属性\" when _formMode", transpiler);
        Assert.Contains("\"取窗体属性\" when _formMode", transpiler);
        Assert.Contains("private static void Epl_SetFormProperty(string name, string property, object? value)", transpiler);
        Assert.Contains("private static string Epl_GetFormProperty(string name, string property)", transpiler);
        Assert.Contains("\\\"窗口尺寸策略\\\" or \\\"SizeToContentMode\\\"", transpiler);
        Assert.Contains("\\\"画布水平滚动条\\\" or \\\"CanvasHorizontalScrollBarVisibility\\\"", transpiler);
        Assert.Contains("\\\"画布垂直滚动条\\\" or \\\"CanvasVerticalScrollBarVisibility\\\"", transpiler);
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
