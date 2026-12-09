using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ProgrammingFundamentalsCourseSampleTests
{
    [Fact]
    public void EPL课程样例可解析转译并覆盖基础练习()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "姓名输入");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "分数输入");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "第一个整数输入");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "第二个整数输入");
        Assert.Contains(form.Controls, control => control.ClickHandler == "运行基础练习");
        Assert.Contains(form.Controls, control => control.ClickHandler == "运行运算练习");
        Assert.Contains(form.Controls, control => control.ClickHandler == "显示数据库选型");
        DesignerControlDefinition courseStatusBar = Assert.Single(form.Controls,
            control => control.Type == "StatusBar" && control.Name == "课程状态栏");
        Assert.Equal(form.Height, courseStatusBar.Y + courseStatusBar.Height);
        Assert.Equal("NoResize", form.ResizeMode);
        Assert.False(form.Resizable);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("class 学习者", generated);
        Assert.Contains("List<string>", generated);
        Assert.Contains("Epl_运行基础练习", generated);
        Assert.Contains("catch (Exception", generated);
        Assert.Contains("Epl_取得评价", generated);
        Assert.Contains("foreach (int 样本分数 in", generated);
        Assert.Contains("(左数 + 右数)", generated);
        Assert.Contains("(左数 - 右数)", generated);
        Assert.Contains("(左数 * 右数)", generated);
        Assert.Contains("(左数 / 右数)", generated);
        Assert.Contains("(左数 % 右数)", generated);
        Assert.Contains("自增演示++;", generated);
        Assert.Contains("自减演示--;", generated);
        Assert.Contains("(左数 * 1.0)", generated);
        Assert.Contains("右数 == 0", generated);
        Assert.Contains("Epl_显示数据库选型", generated);
        Assert.Contains("NoSQL", source);
        Assert.Contains("MongoDB.Driver", source);
        Assert.Contains("StackExchange.Redis", source);
        Assert.Contains("Microsoft.Azure.Cosmos", source);
        Assert.Contains("Cassandra", source);
        Assert.Contains("RavenDB", source);
        Assert.Contains("InfluxDB", source);
        Assert.Contains("TimescaleDB", source);
        Assert.Contains("Npgsql", source);
        Assert.Contains("EF Core InMemory", source);
        Assert.Contains("Microsoft.EntityFrameworkCore.InMemory", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }

    [Fact]
    public void 打开已安装的旧课程会创建新版副本并保留旧文件()
    {
        string userSamples = Path.Combine(Path.GetTempPath(), "EplStudio-CourseUpgradeTests", Guid.NewGuid().ToString("N"));
        string oldSample = Path.Combine(userSamples, "ProgrammingFundamentalsCourse");
        Directory.CreateDirectory(oldSample);
        File.WriteAllText(Path.Combine(oldSample, "project.json"), JsonSerializer.Serialize(new
        {
            Name = "EPL 编程基础与应用课程",
            Version = "1.0.0",
            EntryFile = "main.e"
        }));
        File.WriteAllText(Path.Combine(oldSample, "my-notes.txt"), "保留旧笔记");

        try
        {
            // 版本从内置课程清单动态读取，避免每次升级课程版本都要改这条断言。
            string installedVersion = ProjectManifestStore.Read(
                Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse", "project.json")).Version;
            string openedPath = LearningSampleStore.GetWritableSamplePath(
                Path.Combine(AppContext.BaseDirectory, "Samples"), userSamples, "ProgrammingFundamentalsCourse");

            Assert.Equal(Path.Combine(userSamples, "ProgrammingFundamentalsCourse-v" + installedVersion), openedPath);
            Assert.Equal("保留旧笔记", File.ReadAllText(Path.Combine(oldSample, "my-notes.txt")));
            Assert.True(File.Exists(Path.Combine(openedPath, "CSharpBasics", "Program.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "CSharpBasics", "WorkOrderDomain.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "CSharpBasics", "CourseSettings.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "AspNetStarter", "CourseApi.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "SqliteDataAccess", "SqliteWorkOrderStore.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "NetworkDebugWorkbench", "MainWindow.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "OrmComparison", "DapperWorkOrderStore.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "IndustrialWebWorkbench", "IndustrialWebApi.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "UnitTestingBasics", "PricingRules.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "ConcurrencyWorkshop", "ConcurrencyRules.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "EfCoreMigrationsLab", "MigrationRunner.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "ModbusTcpLoopback", "ModbusProtocolRules.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "CSharpDesignerWorkbench", "MainForm.cs")));
            Assert.True(File.Exists(Path.Combine(openedPath, "CSharpDesignerWorkbench", "forms", "MainForm.json")));
            foreach (string caseDirectory in new[] { "CSharpBasics", "AdvancedTopics", "NetworkDebugWorkbench", "AspNetStarter", "SqliteDataAccess", "OrmComparison", "IndustrialWebWorkbench", "UnitTestingBasics", "ConcurrencyWorkshop", "EfCoreMigrationsLab", "ModbusTcpLoopback", "CSharpDesignerWorkbench", "IndustrialDesktop", "CapstoneWorkshop", "DesignerDataGridWorkbench", "DesignerMultiWindowWorkbench", "DesignerMvvmWorkbench", "DesignerTrendWorkbench", "DesignerLocalizationWorkbench", "DelegatesAndEventsLab", "ModernCSharpSyntaxLab", "AsyncPitfallsLab", "MemoryAndDisposalLab", "ReflectionAndAttributesLab", "DesignPatternsLab", "TestingAdvancedLab", "DiagnosticsAndPerformanceLab", "SecurityByDesignLab", "PackagingAndCiLab", "EplToCSharpTranslationLab", "SignalRRealtimeWorkbench", "CsvXmlSerializationLab", "GlobalizationLab", "LocalizationCourse", "UpdateAndVersioningLab", "MachineVisionLab", "DesktopInteractionLab", "ArchitectureLayersLab" })
            {
                Assert.True(File.Exists(Path.Combine(openedPath, caseDirectory, "project.json")));
            }
            Assert.False(File.Exists(Path.Combine(openedPath, "OrmComparison", "OrmComparison.csproj")));
            Assert.Equal(installedVersion, ProjectManifestStore.Read(Path.Combine(openedPath, "project.json")).Version);
            Assert.Equal(installedVersion, ProjectManifestStore.Read(Path.Combine(openedPath, "project.json")).Version);
        }
        finally
        {
            if (Directory.Exists(userSamples)) Directory.Delete(userSamples, recursive: true);
        }
    }

    [Fact]
    public void 课程清单包含全部主题和可运行的CSharp进阶及Web样例()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");
        string readme = File.ReadAllText(Path.Combine(sampleDirectory, "README.md"));
        for (int topic = 1; topic <= 15; topic++)
            Assert.Contains($"| {topic} |", readme);
        Assert.Contains("CSharpBasics/README.md", readme);
        Assert.Contains("CSharp学习路线.md", readme);
        Assert.Contains("Microsoft.EntityFrameworkCore.InMemory", readme);

        string csharpGuide = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "README.md"));
        Assert.Contains("EplStudio 原生 C# 工程", csharpGuide);
        Assert.Contains("按 F5", csharpGuide);
        Assert.Contains("不依赖 Visual Studio `.csproj`", csharpGuide);
        Assert.Contains("13 个可独立运行", csharpGuide);
        Assert.Contains("EplNuGetPackageDemo", csharpGuide);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "CSharp学习路线.md")));

        string catalog = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "README.md"));
        Assert.Contains("### H. C# 与 .NET", catalog);
        Assert.Contains("NuGetPackageDemo", catalog);
        Assert.Contains("EplNuGetPackageDemo", catalog);
        string csharpPlan = File.ReadAllText(Path.Combine(sampleDirectory, "CSharp学习路线.md"));
        Assert.Contains("13 个可选主题", csharpPlan);
        Assert.Contains("第 3 阶段：文件、JSON、配置与 NuGet（首轮已完成）", csharpPlan);
        Assert.Contains("第 6 阶段：桌面应用与工业边界（首轮已完成）", csharpPlan);
        Assert.Contains("第 7 阶段：调试、打包和综合实训（首轮已完成）", csharpPlan);
        Assert.Contains("第 8 阶段：ORM 对照与数据访问扩展（首轮已完成）", csharpPlan);
        Assert.Contains("第 9 阶段：Web、数据库与工业应用融合（首轮已完成）", csharpPlan);
        Assert.Contains("第 10 阶段：测试、并发、迁移与工业协议补齐（首轮已完成）", csharpPlan);
        Assert.Contains("第 11 阶段：C# 工程使用窗口设计器（首轮已完成）", csharpPlan);

        foreach (string caseDirectory in new[] { "AdvancedTopics", "NetworkDebugWorkbench", "UnitTestingBasics", "ConcurrencyWorkshop", "EfCoreMigrationsLab", "ModbusTcpLoopback" })
        {
            Assert.True(File.Exists(Path.Combine(sampleDirectory, caseDirectory, "README.md")));
        }
        Assert.Contains("System.Text.Json", csharpPlan);
        Assert.Contains("整数溢出", csharpPlan);
        Assert.Contains("测试 provider，不是关系型数据库", readme);

        foreach (string caseDirectory in new[] { "CSharpBasics", "AdvancedTopics", "NetworkDebugWorkbench", "AspNetStarter", "SqliteDataAccess", "OrmComparison", "IndustrialWebWorkbench", "UnitTestingBasics", "ConcurrencyWorkshop", "EfCoreMigrationsLab", "ModbusTcpLoopback", "CSharpDesignerWorkbench", "IndustrialDesktop", "CapstoneWorkshop" })
        {
            EplProject csharpProject = ProjectManifestStore.Read(Path.Combine(sampleDirectory, caseDirectory, "project.json"));
            Assert.Equal("csharp", csharpProject.Language);
            Assert.Equal("net8.0", csharpProject.TargetFramework.Replace("-windows", "", StringComparison.OrdinalIgnoreCase));
            Assert.True(File.Exists(Path.Combine(sampleDirectory, caseDirectory, csharpProject.EntryFile)));
        }
        Assert.False(File.Exists(Path.Combine(sampleDirectory, "OrmComparison", "OrmComparison.csproj")));
        EplProject networkDebugProject = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "NetworkDebugWorkbench", "project.json"));
        Assert.Equal("window", networkDebugProject.OutputType);
        Assert.Contains(networkDebugProject.NuGetPackages, package => package.Id == "System.IO.Pipelines");
        string networkDebugView = File.ReadAllText(Path.Combine(sampleDirectory, "NetworkDebugWorkbench", "MainWindow.cs"));
        string networkProtocolRules = File.ReadAllText(Path.Combine(sampleDirectory, "NetworkDebugWorkbench", "NetworkProtocolRules.cs"));
        Assert.Contains("PipeReader.Create", networkDebugView);
        Assert.Contains("NetworkProtocolRules.ParseFrameLength", networkDebugView);
        Assert.Contains("BinaryPrimitives.ReadInt32BigEndian", networkProtocolRules);
        Assert.Contains("IPAddress.Loopback", networkDebugView);
        Assert.Contains("HEX", networkDebugView);
        Assert.Contains("ReplayLastAsync", networkDebugView);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "NetworkDebugWorkbench", "README.md")));
        string basicCode = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "Program.cs"));
        Assert.Contains("Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", basicCode);
        Assert.Contains("--lesson", basicCode);
        Assert.Contains("--all", basicCode);
        Assert.Contains("1-13", basicCode);
        string courseLessons = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "CourseLessons.cs"));
        Assert.Contains("Console.ReadLine()", courseLessons);
        Assert.Contains("counter++", courseLessons);
        Assert.Contains("counter--", courseLessons);
        Assert.Contains("TryReadScore", courseLessons);
        Assert.Contains("Array.Empty<int>()", courseLessons);
        Assert.Contains("switch (day)", courseLessons);
        Assert.Contains("CSharpBasicsRules.TryReadScore", courseLessons);
        Assert.Contains("CSharpBasicsRules.GradeFor", courseLessons);
        Assert.Contains("class Student", courseLessons);
        Assert.Contains("interface IGreeter", courseLessons);
        Assert.Contains("课程自测失败", courseLessons);
        Assert.Contains("WorkOrders()", courseLessons);
        Assert.Contains("FileJsonAndConfiguration()", courseLessons);
        Assert.Contains("System.Text.Json", courseLessons);
        Assert.Contains("13 个可独立运行", csharpGuide);

        string workOrderCode = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "WorkOrderDomain.cs"));
        Assert.Contains("IWorkOrderRepository<T>", workOrderCode);
        Assert.Contains("abstract class MaintenanceOrder", workOrderCode);
        Assert.Contains("class RepairOrder", workOrderCode);
        string rulesCode = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "CSharpBasicsRules.cs"));
        Assert.Contains("CourseSettings", rulesCode);
        Assert.Contains("TryParseSettings", rulesCode);
        string settingsCode = File.ReadAllText(Path.Combine(sampleDirectory, "CSharpBasics", "CourseSettings.cs"));
        Assert.Contains("RetryCount", settingsCode);
        Assert.Contains("Features", settingsCode);

        string nugetCode = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "NuGetPackageDemo", "main.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", nugetCode);
        Assert.Contains("System.Text.Json.JsonSerializer.Deserialize<Student>", nugetCode);
        Assert.Contains("JsonConvert.DeserializeObject<Student>", nugetCode);
        Assert.Contains("SequenceEqual", nugetCode);
        Assert.Contains("JsonReaderException", nugetCode);

        string consoleHostCode = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "EplStudio.App", "MainWindow.xaml.cs"));
        Assert.Contains("StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)", consoleHostCode);
        string advancedCode = File.ReadAllText(Path.Combine(sampleDirectory, "AdvancedTopics", "Program.cs"));
        string advancedRules = File.ReadAllText(Path.Combine(sampleDirectory, "AdvancedTopics", "AdvancedTopicRules.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", advancedCode);
        Assert.Contains("AdvancedTopicRules.FormatPassingScores", advancedCode);
        Assert.Contains("AdvancedTopicRules.RoundTripTempFileAsync", advancedCode);
        Assert.Contains("OperationCanceledException", advancedCode);
        Assert.Contains("CancellationToken", advancedCode);
        Assert.Contains(".Where(", advancedRules);
        Assert.Contains("Echo<T>", advancedRules);
        Assert.Contains("await File.WriteAllTextAsync", advancedRules);
        Assert.Contains("finally", advancedRules);
        Assert.Contains("override string Describe()", advancedRules);

        string webCode = File.ReadAllText(Path.Combine(sampleDirectory, "AspNetStarter", "CourseApi.cs"));
        Assert.Contains("MapGet(\"/api/course\"", webCode);
        Assert.Contains("MapPost(\"/api/work-orders\"", webCode);
        Assert.Contains("ReadFromJsonAsync", webCode);
        Assert.Contains("Results.ValidationProblem", webCode);
        Assert.Contains("Status415UnsupportedMediaType", webCode);
        Assert.Contains("127.0.0.1:5080", webCode);
        string webEntry = File.ReadAllText(Path.Combine(sampleDirectory, "AspNetStarter", "Program.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", webEntry);
        Assert.Contains("--self-test", webEntry);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "AspNetStarter", "README.md")));

        string databaseEntry = File.ReadAllText(Path.Combine(sampleDirectory, "SqliteDataAccess", "Program.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", databaseEntry);
        string databaseCode = File.ReadAllText(Path.Combine(sampleDirectory, "SqliteDataAccess", "SqliteWorkOrderStore.cs"));
        Assert.Contains("PRAGMA user_version", databaseCode);
        Assert.Contains("VALUES ($deviceId, $description, $createdAtUtc)", databaseCode);
        Assert.Contains("transaction.Commit()", databaseCode);
        Assert.Contains("SqliteDataReader", databaseCode);
        Assert.Contains("SqliteDataAccess/README.md", readme);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "SqliteDataAccess", "README.md")));

        string desktopViewModel = File.ReadAllText(Path.Combine(sampleDirectory, "IndustrialDesktop", "EquipmentViewModel.cs"));
        Assert.Contains("INotifyPropertyChanged", desktopViewModel);
        Assert.Contains("CancellationTokenSource", desktopViewModel);
        Assert.Contains("IEquipmentSimulator", desktopViewModel);
        Assert.Contains("Task.Delay", desktopViewModel);
        Assert.Contains("IndustrialDesktop/README.md", readme);
        string capstoneReadme = File.ReadAllText(Path.Combine(sampleDirectory, "CapstoneWorkshop", "README.md"));
        Assert.Contains("appsettings.json", capstoneReadme);
        Assert.Contains("EplStudio 原生 `project.json`", capstoneReadme);
        Assert.DoesNotContain("dotnet publish", capstoneReadme);
        string capstoneProgram = File.ReadAllText(Path.Combine(sampleDirectory, "CapstoneWorkshop", "Program.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", capstoneProgram);
        Assert.Contains("Host.CreateApplicationBuilder(new HostApplicationBuilderSettings", capstoneProgram);
        Assert.Contains("ContentRootPath = Environment.CurrentDirectory", capstoneProgram);
        Assert.Contains("AddSingleton<WorkshopRunner>", capstoneProgram);
        string capstoneRunner = File.ReadAllText(Path.Combine(sampleDirectory, "CapstoneWorkshop", "WorkshopRunner.cs"));
        Assert.Contains("LogInformation", capstoneRunner);
        Assert.Contains("AddBatch", capstoneRunner);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "CapstoneWorkshop", "project.json")));
        string desktopReadme = File.ReadAllText(Path.Combine(sampleDirectory, "IndustrialDesktop", "README.md"));
        Assert.Contains("设备点检模拟台", desktopReadme);
        Assert.Contains("IndustrialDesktop/README.md", readme);
        string desktopView = File.ReadAllText(Path.Combine(sampleDirectory, "IndustrialDesktop", "MainWindow.cs"));
        Assert.Contains("Mode = BindingMode.OneWay", desktopView);
        Assert.Contains("ItemsControl.ItemsSourceProperty", desktopView);
        Assert.Contains("EquipmentViewModel.StartCommand", desktopView);
        Assert.True(File.Exists(Path.Combine(sampleDirectory, "IndustrialDesktop", "README.md")));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("60", 60)]
    [InlineData("100", 100)]
    [InlineData(" 42 ", 42)]
    public void CSharp基础成绩解析接受范围内整数(string input, int expected)
    {
        Assert.True(CSharpBasicsRules.TryReadScore(input, out int actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("2147483648")]
    public void CSharp基础成绩解析拒绝无效输入(string? input)
    {
        Assert.False(CSharpBasicsRules.TryReadScore(input, out _));
    }

    [Theory]
    [InlineData(0, "待加强")]
    [InlineData(59, "待加强")]
    [InlineData(60, "合格")]
    [InlineData(89, "合格")]
    [InlineData(90, "优秀")]
    [InlineData(100, "优秀")]
    public void CSharp基础成绩等级分界正确(int score, string expected)
    {
        Assert.Equal(expected, CSharpBasicsRules.GradeFor(score));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void CSharp基础成绩等级拒绝范围外分数(int score)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CSharpBasicsRules.GradeFor(score));
    }

    [Fact]
    public void CSharp基础除法练习拒绝除数为零()
    {
        Assert.Equal("除数为零，拒绝执行除法", CSharpBasicsRules.DescribeDivision(10, 0));
        Assert.Equal("商：3，余数：1", CSharpBasicsRules.DescribeDivision(10, 3));
    }

    [Fact]
    public void CSharp基础设置解析保留有效字段并规范名称()
    {
        const string json = """
            { "application": "  本地课程  ", "retryCount": 3, "features": ["保存", "查询"] }
            """;

        Assert.True(CSharpBasicsRules.TryParseSettings(json, out CourseSettings? settings));
        Assert.NotNull(settings);
        Assert.Equal("本地课程", settings.Application);
        Assert.Equal(3, settings.RetryCount);
        Assert.Equal(new[] { "保存", "查询" }, settings.Features);
    }

    [Theory]
    [InlineData("{ malformed")]
    [InlineData("")]
    [InlineData("""{"retryCount":3,"features":[]}""")]
    [InlineData("""{"application":"课","retryCount":-1,"features":[]}""")]
    [InlineData("""{"application":"课","retryCount":11,"features":[]}""")]
    [InlineData("""{"application":"课","retryCount":1,"features":[null]}""")]
    public void CSharp基础设置解析拒绝无效或越界配置(string json)
    {
        Assert.False(CSharpBasicsRules.TryParseSettings(json, out CourseSettings? settings));
        Assert.Null(settings);
    }

    [Fact]
    public void CSharp工单仓储组合筛选并保留多态实例()
    {
        var repository = new InMemoryWorkOrderRepository<MaintenanceOrder>();
        var pump = new Device("P-101", "循环泵");
        var conveyor = new Device("C-204", "输送机");
        var repairOrder = new RepairOrder(pump, "轴承温度偏高");
        var inspectionOrder = new InspectionOrder(conveyor, "班前点检");
        var earlierOrder = new InspectionOrder(new Device("A-010", "空压机"), "压力表点检");

        repository.Add(repairOrder);
        repository.Add(inspectionOrder);
        repository.Add(earlierOrder);
        repairOrder.Complete();

        IReadOnlyList<MaintenanceOrder> openOrders = repository.GetOpenOrders();
        Assert.Equal(3, repository.GetAll().Count);
        Assert.Equal(MaintenanceStatus.Completed, repairOrder.Status);
        Assert.Collection(openOrders,
            order => Assert.IsType<InspectionOrder>(order),
            order => Assert.IsType<InspectionOrder>(order));
        Assert.Equal(new[] { "A-010", "C-204" }, openOrders.Select(order => order.Device.Id));
    }

    [Fact]
    public void CSharp工单模型拒绝空设备字段和空白描述()
    {
        Assert.Throws<ArgumentException>(() => new Device(" ", "循环泵"));
        Assert.Throws<ArgumentException>(() => new Device("P-101", " "));
        Assert.Throws<ArgumentException>(() => new RepairOrder(new Device("P-101", "循环泵"), " "));
        Assert.Throws<ArgumentNullException>(() => new RepairOrder(null!, "维修"));
    }

    [Fact]
    public void CSharp工单仓储拒绝重复未完成工单并允许完成后重建()
    {
        var repository = new InMemoryWorkOrderRepository<MaintenanceOrder>();
        var firstOrder = new RepairOrder(new Device("P-101", "循环泵"), "轴承温度偏高");
        repository.Add(firstOrder);

        var duplicate = new RepairOrder(new Device("p-101", "循环泵"), " 轴承温度偏高 ");
        Assert.Throws<InvalidOperationException>(() => repository.Add(duplicate));

        firstOrder.Complete();
        repository.Add(duplicate);
        Assert.Equal(2, repository.GetAll().Count);
        Assert.Single(repository.GetOpenOrders());
    }
}
