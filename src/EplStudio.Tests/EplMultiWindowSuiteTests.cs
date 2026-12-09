using System.Text;
using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 17 阶段的 7 个 EPL 多窗口综合工作台：清单、窗体定义、全局唯一性、
/// 事件绑定、多窗体转译、菜单与文档回归。
/// 真实构建由 verification-temp/verify_epl_suites.py 负责。
/// </summary>
public sealed class EplMultiWindowSuiteTests
{
    private sealed record Suite(string Name, int FormCount, string[] Merged);

    private static readonly Suite[] Suites =
    {
        new("EplNetworkSuiteWorkbench", 6, new[]
        {
            "NetworkBasicsDemo", "NetworkReliabilityLab", "WebSocketClientDemo",
            "WebSocketPersistentClientDemo", "WebSocketServerDemo", "HttpProxyDemo",
            "HttpResumeDownloadDemo", "FtpClientDemo", "MailClientDemo",
        }),
        new("EplProtocolSuiteWorkbench", 6, new[]
        {
            "SerialPortDemo", "ModbusTestBench", "ModbusCrcWorkbench", "MqttTestBench",
            "SiemensOpcUa", "OmronFinsDemo", "EtherNetIPLoopback", "CanBusDemo",
            "DeviceParameterAssistant",
        }),
        new("EplDataSuiteWorkbench", 6, new[]
        {
            "CsvDataGridDemo", "DatabaseTableViewerDemo", "SqliteAssetLedger",
            "DatabaseSelectionWorkbench", "RemoteDatabaseConnectivityLab", "AdminPortalWorkbench",
        }),
        new("EplIndustrialBusinessSuiteWorkbench", 6, new[]
        {
            "IndustrialOperatorConsole", "IndustrialMimicPanel", "IndustrialAlarmEventDemo",
            "IndustrialMaintenanceWorkOrderDemo", "IndustrialOeeAndonDemo",
            "IndustrialEnergyMonitoringDemo", "TemperaturePressureTrend",
            "IndustrialHistorianDemo", "IndustrialSpcQualityDemo",
            "IndustrialRecipeBatchTraceDemo", "IndustrialWorkOrderQualityLab",
            "InspectionPlannerDemo", "IndustrialMultiWindowSolution",
        }),
        new("EplWindowUiSuiteWorkbench", 6, new[]
        {
            "ContainerLayoutLab", "FrameViewboxLab", "BorderlessWindowDemo",
            "KeyboardNavigationDemo", "WizardDemo", "CloseConfirmationDemo",
            "InputValidationDemo", "ToolboxCommandBarsDemo", "ConfigDebugPanel",
            "窗口互相跳转示例", "TrayLifecycleDemo",
        }),
        new("EplMediaGameSuiteWorkbench", 5, new[]
        {
            "ImageViewerLab", "MediaAnnotationDemo", "OpenCvImageProcessing",
            "CrystalRescue2D", "MarsMazeQuest", "MarsGreenhouseLab",
            "StarWordQuest", "ArithmeticBlitz",
        }),
        new("EplCapabilitySuiteWorkbench", 7, new[]
        {
            "EplSyntaxLessons", "EplOopTypesLab", "EplExceptionHandlingLab",
            "EplThreadingLab", "EplRegexLab", "EplReportPrintLab",
            "EplDesignerPropertyWorkbench", "EplWindowRuntimeLab",
            "EplUnsafeInteropLab", "EplCaseSelfTestLab",
            "EplCapabilityBoundaryLab", "EplCompileErrorClinic",
        }),
    };

    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    private static string SuiteDirectory(string name) => Path.Combine(SamplesRoot, name);

    public static IEnumerable<object[]> SuiteNames() => Suites.Select(s => new object[] { s.Name });

    [Theory]
    [MemberData(nameof(SuiteNames))]
    public void 工作台清单与可复现文档齐全(string name)
    {
        string directory = SuiteDirectory(name);
        Assert.True(Directory.Exists(directory), $"缺少工作台目录：{name}");

        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "project.json")));
        JsonElement root = project.RootElement;
        Assert.Equal(name, root.GetProperty("Name").GetString());
        // 工业业务工作台在 2026-12-07 完成看板化改造，版本升到 1.1.0；其余套件仍为 1.0.0。
        string expectedVersion = name == "EplIndustrialBusinessSuiteWorkbench" ? "1.1.0" : "1.0.0";
        Assert.Equal(expectedVersion, root.GetProperty("Version").GetString());
        Assert.Equal("window", root.GetProperty("OutputType").GetString());
        Assert.Equal("epl", root.GetProperty("Language").GetString());
        Assert.Equal("main.e", root.GetProperty("EntryFile").GetString());
        Assert.Equal("MainForm", root.GetProperty("MainFormName").GetString());

        string[] formNames = root.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();
        Suite spec = Suites.Single(s => s.Name == name);
        Assert.Equal(spec.FormCount, formNames.Length);
        Assert.Contains("MainForm", formNames);

        Assert.True(File.Exists(Path.Combine(directory, "main.e")));
        string readme = File.ReadAllText(Path.Combine(directory, "README.md"));
        Assert.Contains("学习目标", readme);
        Assert.Contains("自动验证", readme);
        Assert.Contains("多窗口", readme);
        foreach (string merged in spec.Merged)
            Assert.Contains(merged, readme);
    }

    [Theory]
    [MemberData(nameof(SuiteNames))]
    public void 窗体定义一一对应且控件与事件全局唯一(string name)
    {
        string directory = SuiteDirectory(name);
        using JsonDocument project = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "project.json")));
        string[] formNames = project.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(e => e.GetString()!).ToArray();

        var allControls = new HashSet<string>(StringComparer.Ordinal);
        var allHandlers = new HashSet<string>(StringComparer.Ordinal);
        var forms = new List<FormDefinition>();

        foreach (string formName in formNames)
        {
            string jsonPath = Path.Combine(directory, "forms", formName + ".json");
            string ePath = Path.Combine(directory, "forms", formName + ".e");
            Assert.True(File.Exists(jsonPath), $"{name} 缺少 {formName}.json");
            Assert.True(File.Exists(ePath), $"{name} 缺少 {formName}.e");

            FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(jsonPath))!;
            Assert.Equal(formName, form.Name);
            Assert.True(form.Controls.Count >= 8,
                $"{name}/{formName} 控件数量不足（{form.Controls.Count}）");
            forms.Add(form);

            foreach (var control in form.Controls)
            {
                Assert.True(allControls.Add(control.Name),
                    $"{name} 控件名重复：{control.Name}（多窗体工程必须全局唯一）");
                CollectHandler(allHandlers, control.ClickHandler);
                CollectHandler(allHandlers, control.CustomEventHandler);
                CollectHandler(allHandlers, control.TextChangedHandler);
                CollectHandler(allHandlers, control.SelectionChangedHandler);
                CollectHandler(allHandlers, control.TickHandler);
                CollectHandler(allHandlers, control.ChangedHandler);
                foreach (string h in control.ItemClickHandlers)
                    CollectHandler(allHandlers, h);
            }

            CollectHandler(allHandlers, form.LoadedHandler);
            CollectHandler(allHandlers, form.ClosingHandler);
            CollectHandler(allHandlers, form.ClosedHandler);
        }

        string epl = CombineEpl(directory);
        Assert.True(epl.Length > 500, $"{name} 的 EPL 源码为空");
        foreach (string handler in allHandlers)
            Assert.Contains("子程序 " + handler + "(", epl);

        // 多窗体转译：所有窗体一起传入，导航语句应生成 Epl_ShowForm。
        ProgramNode program = new Parser(new Lexer(epl).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm").CSharp;
        Assert.Contains("Epl_ShowForm(", generated);
        Assert.Contains("MainForm", generated);
    }

    [Fact]
    public void 教学菜单注册全部综合工作台()
    {
        string? source = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        if (!File.Exists(source)) return;

        string xaml = File.ReadAllText(source);
        Assert.Contains("Header=\"EPL 多窗口综合实训（推荐入口）\"", xaml);
        foreach (Suite s in Suites)
            Assert.Contains($"Tag=\"{s.Name}\"", xaml);
    }

    [Fact]
    public void 索引与课程文档列出全部工作台并同步版本()
    {
        string index = File.ReadAllText(Path.Combine(SamplesRoot, "README.md"));
        string course = File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "README.md"));
        Assert.Contains("J. EPL 多窗口综合实训", index);
        Assert.Contains("第 17 阶段", course);
        foreach (Suite s in Suites)
        {
            Assert.Contains(s.Name, index);
            Assert.Contains(s.Name, course);
        }

        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", "project.json")));
        Assert.Equal("1.8.0", project.RootElement.GetProperty("Version").GetString());
    }

    [Fact]
    public void 被合并案例的README都有归并指引()
    {
        foreach (Suite s in Suites)
        {
            foreach (string merged in s.Merged)
            {
                string path = Path.Combine(SamplesRoot, merged, "README.md");
                Assert.True(File.Exists(path), $"缺少被合并案例 README：{merged}");
                string text = File.ReadAllText(path);
                Assert.Contains("已并入综合工作台", text);
                Assert.Contains(s.Name, text);
            }
        }
    }

    private static void CollectHandler(HashSet<string> all, string? handler)
    {
        if (!string.IsNullOrWhiteSpace(handler))
            all.Add(handler.Trim());
    }

    private static string CombineEpl(string directory)
    {
        var sb = new StringBuilder();
        var seenRefs = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string trimmed = line.Trim();
                // 每个 .e 都重复声明引用列表；合并成单一程序时只保留一份。
                if (trimmed.StartsWith("引用 ", StringComparison.Ordinal) && !seenRefs.Add(trimmed))
                    continue;
                sb.AppendLine(line);
            }
        }
        return sb.ToString();
    }
}
