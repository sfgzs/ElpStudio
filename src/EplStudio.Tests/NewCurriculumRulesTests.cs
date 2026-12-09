using AsyncPitfallsLab;
using CsvXmlSerializationLab;
using DelegatesAndEventsLab;
using DesignPatternsLab;
using DesignerDataGridWorkbench;
using DesignerLocalizationWorkbench;
using DesignerMultiWindowWorkbench;
using DesignerMvvmWorkbench;
using DesignerTrendWorkbench;
using DiagnosticsAndPerformanceLab;
using EplToCSharpTranslationLab;
using GlobalizationLab;
using MemoryAndDisposalLab;
using ModernCSharpSyntaxLab;
using PackagingAndCiLab;
using ReflectionAndAttributesLab;
using SecurityByDesignLab;
using SignalRRealtimeWorkbench;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TestingAdvancedLab;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 12–15 阶段新增案例的规则层行为测试。所有规则都是纯函数或内存对象，
/// 不启动窗口、不访问网络、文件或真实设备。
/// </summary>
public sealed class NewCurriculumRulesTests
{
    // ---------- P0 设计器案例族 ----------
    [Fact]
    public void WorkOrderGridRules_ValidateCompleteAndFilter()
    {
        Assert.False(WorkOrderGridRules.TryValidate("", "更换轴承", out string error));
        Assert.Equal("设备编号不能为空", error);
        Assert.True(WorkOrderGridRules.TryValidate("P-101", "更换轴承", out _));

        var rows = new List<WorkOrderRow>
        {
            new() { 设备编号 = "P-101", 描述 = "更换轴承", 状态 = WorkOrderGridRules.Pending },
            new() { 设备编号 = "P-102", 描述 = "校准", 状态 = WorkOrderGridRules.Done }
        };
        // 完成前：一条已完成、一条待处理，onlyOpen 只保留待处理。
        Assert.Single(WorkOrderGridRules.Filter(rows, "已完成", false));
        Assert.Single(WorkOrderGridRules.Filter(rows, "全部", true));
        Assert.Equal(2, WorkOrderGridRules.Filter(rows, "全部", false).Count);

        WorkOrderGridRules.Complete(rows[0]);
        Assert.Equal("已完成", rows[0].状态);
        Assert.Equal(2, WorkOrderGridRules.Filter(rows, "已完成", false).Count);
        Assert.Empty(WorkOrderGridRules.Filter(rows, "全部", true));
    }

    [Fact]
    public void NavigationRules_LoginDetailAndCloseWarning()
    {
        Assert.True(NavigationRules.TryLogin("学员01", out _));
        Assert.False(NavigationRules.TryLogin("  ", out string error));
        Assert.Equal("用户名不能为空", error);
        Assert.Contains("学员01", NavigationRules.Welcome("学员01"));
        Assert.Contains("P-101", NavigationRules.FormatDetail("P-101 更换轴承"));
        Assert.Equal("尚未选择工单。", NavigationRules.FormatDetail(""));
        Assert.True(NavigationRules.ShouldWarnBeforeClose(true, false));
        Assert.False(NavigationRules.ShouldWarnBeforeClose(true, true));
    }

    [Fact]
    public void MvvmRules_AndViewModel_ProduceSameResult()
    {
        Assert.Contains("不能为空", MvvmRules.Evaluate(""));
        Assert.Contains("已受理设备 P-101", MvvmRules.Evaluate("P-101"));

        var viewModel = new WorkOrderViewModel { Input = "P-101" };
        viewModel.Submit.Execute(null);
        Assert.Contains("已受理设备 P-101", viewModel.Result);
    }

    [Fact]
    public void TrendRules_AreDeterministicAndMapToCanvas()
    {
        Assert.Equal(TrendRules.NextValue(3, 0), TrendRules.NextValue(3, 0));
        Assert.NotEqual(TrendRules.NextValue(3, 0), TrendRules.NextValue(3, 2));
        Assert.True(TrendRules.IsAlarm(31));
        Assert.False(TrendRules.IsAlarm(29));
        Assert.Equal("23.5 °C", TrendRules.Format(23.5));

        var points = TrendRules.ToPoints(new[] { 0.0, 20.0, 40.0 }, 100, 50);
        Assert.Equal(3, points.Count);
        Assert.Equal(0.0, points[0].X);
        Assert.Equal(50.0, points[0].Y);
        Assert.Equal(0.0, points[2].Y);
        Assert.Empty(TrendRules.ToPoints(Array.Empty<double>(), 100, 50));
    }

    [Fact]
    public void LocalizationRules_SwitchTextAndKeepUtcStable()
    {
        Assert.Equal("多语言与区域格式", LocalizationRules.GetText("Title", "中文"));
        Assert.Equal("Language applied: ", LocalizationRules.GetText("Applied", "English"));
        Assert.Equal("中文", LocalizationRules.NormalizeLanguage("未知"));
        Assert.Equal("1,234.50 USD", LocalizationRules.FormatAmount(1234.50m, "English"));
        var utc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal("2026-01-01 00:00:00 UTC", LocalizationRules.FormatUtc(utc));
    }

    // ---------- P1 语言核心 ----------
    [Fact]
    public void DelegateRules_CoverLambdaMulticastAndEvents()
    {
        Assert.Equal(49, DelegateRules.Apply(7, x => x * x));
        Assert.Equal(20, DelegateRules.InvokeAll(2, x => x + 3, x => x * 4));
        Assert.Equal(50, DelegateRules.ComposeLastResult(5, x => x + 1, x => x * 10));
        Assert.Equal(new[] { "A", "B" }, DelegateRules.RunActions(("A", () => { }), ("B", () => { })));
        Assert.Contains("Click", DelegateRules.DescribeRoutedEvent(true));

        var source = new SignalSource();
        Action<string> handler = _ => { };
        source.Signal += handler;
        Assert.Equal(1, source.SubscriberCount);
        source.Signal -= handler;
        Assert.Equal(0, source.SubscriberCount);
    }

    [Fact]
    public void ModernSyntaxRules_CoverRecordsPatternsIteratorsAndSpan()
    {
        var a = new DeviceReading("P-101", 23.5);
        var b = new DeviceReading("P-101", 23.5);
        Assert.True(ModernSyntaxRules.IsRecordValueEqual(a, b));
        Assert.Equal("正常", ModernSyntaxRules.Classify(23.5));
        Assert.Equal("偏高", ModernSyntaxRules.Classify(35));
        Assert.Equal("非数值", ModernSyntaxRules.Classify(double.NaN));
        Assert.Equal("空引用", ModernSyntaxRules.Describe(null));
        Assert.Equal("文本：阀门", ModernSyntaxRules.Describe("阀门"));
        Assert.Equal(new[] { 0, 1, 4, 9 }, ModernSyntaxRules.Iterate(4).ToArray());
        Assert.Equal(10, ModernSyntaxRules.SumSpan(new[] { 1, 2, 3, 4 }));
        Assert.Equal(42, ModernSyntaxRules.ParseNullable("42"));
        Assert.Null(ModernSyntaxRules.ParseNullable("abc"));
    }

    [Fact]
    public async Task AsyncRules_CoverCancellationStreamValueTaskAndTimeout()
    {
        using var cts = new CancellationTokenSource();
        Assert.Equal("完成：1 ms", await AsyncRules.LoadAsync(1, cts.Token));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AsyncRules.LoadAsync(50, cts.Token));

        var items = new List<int>();
        await foreach (int value in AsyncRules.StreamAsync(4)) items.Add(value);
        Assert.Equal(new[] { 0, 1, 4, 9 }, items);
        Assert.Equal(42, await AsyncRules.ComputeAsync(21));

        string timeout = await AsyncRules.WithTimeoutAsync(new TaskCompletionSource<string>().Task, 20);
        Assert.StartsWith("超时", timeout);
        Assert.Contains("死锁", AsyncRules.DescribeDeadlock());
        Assert.Contains("async void", AsyncRules.DescribeAsyncVoid());
    }

    [Fact]
    public void MemoryRules_CoverDisposalCopySemanticsAndStack()
    {
        Assert.True(MemoryRules.UsingDisposes(_ => { }));
        Assert.Contains("仍是 1", MemoryRules.ValueTypeCopy());
        Assert.Contains("也变成 99", MemoryRules.ReferenceTypeCopy());
        Assert.Equal(55, MemoryRules.SumStack(10));
        Assert.Throws<ArgumentOutOfRangeException>(() => MemoryRules.SumStack(0));
        Assert.True(MemoryRules.MeasureAllocation(100) > 0);
        Assert.True(MemoryRules.BoxingBytes(100) > 0);
    }

    [Fact]
    public void ReflectionRules_ValidateByAttributeAndDiscoverPlugins()
    {
        Assert.Single(ReflectionRules.Validate(new DeviceRecord { DeviceId = "", Description = "更换轴承" }));
        Assert.Empty(ReflectionRules.Validate(new DeviceRecord { DeviceId = "P-101", Description = "更换轴承" }));
        Assert.Contains("DeviceValidator", ReflectionRules.DiscoverValidatorTypes(typeof(DeviceValidator).Assembly));
        Assert.Contains("DeviceRecord", ReflectionRules.Describe(typeof(DeviceRecord)));
    }

    [Fact]
    public void PatternRules_CoverStrategyRepositoryAndDecorator()
    {
        Assert.Equal(100m, PatternRules.Quote("regular", 100m));
        Assert.Equal(90m, PatternRules.Quote("vip", 100m));
        Assert.Throws<ArgumentException>(() => PatternRules.Quote("unknown", 100m));

        IWorkOrderRepository repository = new InMemoryWorkOrderRepository();
        repository.Add(new WorkOrder("P-101", "更换轴承"));
        repository.Add(new WorkOrder("P-102", "校准", "已完成"));
        Assert.Single(PatternRules.PendingOrders(repository));

        var logged = new LoggingRepository(new InMemoryWorkOrderRepository());
        logged.Add(new WorkOrder("P-103", "清理滤网"));
        logged.FindByStatus("待处理");
        Assert.Equal(2, logged.Calls.Count);
        Assert.Equal("Add:P-103", logged.Calls[0]);
    }

    // ---------- P2 工程实践 ----------
    [Fact]
    public void TestingRules_ServiceUsesInjectedFakeAndClock()
    {
        var store = new FakeWorkOrderStore();
        var clock = new FixedClock(new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc));
        var service = new WorkOrderService(store, clock);
        Assert.StartsWith("已登记 P-101 @2026-01-01 08:00:00", service.Register("P-101"));
        Assert.StartsWith("重复", service.Register("P-101"));
        Assert.Equal(1, store.SaveCalls);
        Assert.Throws<ArgumentException>(() => service.Register("  "));

        var failing = new FakeWorkOrderStore { FailOnSave = true };
        var failingService = new WorkOrderService(failing, clock);
        Assert.Throws<InvalidOperationException>(() => failingService.Register("P-102"));
        Assert.Empty(failing.Items);
        Assert.Contains("覆盖率", TestingRules.DescribeCoverage());
    }

    [Fact]
    public void DiagnosticsRules_RedactSecretsAndMeasure()
    {
        string redacted = DiagnosticsRules.Redact("password=abc123 token=Bearer-XYZ");
        Assert.DoesNotContain("abc123", redacted);
        Assert.DoesNotContain("Bearer-XYZ", redacted);

        var sink = new MemoryLogSink();
        var logger = new StructuredLogger(sink);
        logger.Info("设备 P-101 点检完成", new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc));
        logger.Error("写入失败", DateTime.UtcNow);
        Assert.Equal(2, sink.Entries.Count);
        Assert.EndsWith("Z", sink.Entries[0].TimestampUtc);

        var measurement = DiagnosticsRules.Measure(() => { var list = new List<int>(); for (int i = 0; i < 100; i++) list.Add(i); });
        Assert.True(measurement.Milliseconds >= 0);
        Assert.True(measurement.AllocatedBytes > 0);
    }

    [Fact]
    public void SecurityRules_ParameterizePathsAndHashPasswords()
    {
        const string evil = "' OR 1=1 --";
        var query = SecurityRules.BuildQuery("WorkOrders", evil);
        Assert.DoesNotContain(evil, query.Sql);
        Assert.Equal(evil, query.Parameters["@deviceId"]);
        Assert.True(SecurityRules.UserInputAbsentFromSql(query, evil));
        Assert.Throws<ArgumentException>(() => SecurityRules.BuildQuery("Orders; DROP TABLE Users", "x"));

        string root = Path.Combine(Path.GetTempPath(), "epl-safe-root");
        Assert.True(SecurityRules.IsSafePath(root, "data/orders.csv"));
        Assert.False(SecurityRules.IsSafePath(root, "../../etc/passwd"));

        byte[] salt = new byte[16];
        byte[] hash = SecurityRules.HashPassword("Epl@2026", salt);
        Assert.Equal(32, hash.Length);
        Assert.True(SecurityRules.VerifyPassword("Epl@2026", salt, hash));
        Assert.False(SecurityRules.VerifyPassword("wrong", salt, hash));
        Assert.DoesNotContain("hunter2", SecurityRules.RedactSecrets("password=hunter2"));
    }

    [Fact]
    public void ReleaseChecklistRules_EvaluateWithoutTouchingFileSystem()
    {
        const string manifest = "{\"Language\": \"csharp\", \"Version\": \"1.0.0\", \"EntryFile\": \"Program.cs\"}";
        var good = ReleaseChecklistRules.Evaluate(
            new[] { "project.json", "README.md", "Program.cs", "FooRules.cs" }, manifest);
        Assert.True(good.All(i => i.Passed));
        Assert.Equal(8, good.Count);

        var bad = ReleaseChecklistRules.Evaluate(new[] { "Program.cs" }, "{}");
        Assert.False(bad.All(i => i.Passed));
        Assert.Contains("PublishSingleFile", ReleaseChecklistRules.DescribePublish());
        Assert.Contains("门禁", ReleaseChecklistRules.DescribeGate());
    }

    // ---------- P3 扩展与对照 ----------
    [Fact]
    public void TranslationMap_IsCompleteAndExplainsBoundary()
    {
        Assert.True(TranslationMap.Count >= 15);
        Assert.True(TranslationMap.IsComplete());
        Assert.NotNull(TranslationMap.Find("LINQ"));
        Assert.Null(TranslationMap.Find("不存在的主题"));
        Assert.Contains("子集", TranslationMap.DescribeBoundary());
    }

    [Fact]
    public async Task RealtimeHub_BroadcastsToEverySubscriber()
    {
        var hub = new RealtimeHub();
        var readers = new List<System.Threading.Channels.ChannelReader<string>>
        {
            hub.Subscribe(), hub.Subscribe(), hub.Subscribe()
        };
        hub.Publish("P-101 | 24.0 | 08:00:01");
        hub.Stop();
        int total = 0;
        foreach (var reader in readers)
            await foreach (string _ in reader.ReadAllAsync()) total++;
        Assert.Equal(3, total);
        Assert.Throws<InvalidOperationException>(() => hub.Subscribe());
        Assert.Contains("23.5", RealtimeRules.Format("设备A", 23.5,
            new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc)));
        Assert.True(RealtimeRules.TryParseSample("P-1|24.5", out string device, out double value));
        Assert.Equal("P-1", device);
        Assert.Equal(24.5, value);
    }

    [Fact]
    public void SerializationRules_RoundTripCsvXmlAndBom()
    {
        string csv = CsvRules.ToCsv(new[]
        {
            new[] { "设备编号", "描述" },
            new[] { "P-101", "更换轴承,含逗号" },
            new[] { "P-102", "含\"引号\"" }
        });
        var rows = CsvRules.FromCsv(csv);
        Assert.Equal(3, rows.Count);
        Assert.Equal("更换轴承,含逗号", rows[1][1]);
        Assert.Equal("含\"引号\"", rows[2][1]);

        string xml = XmlRules.ToXml(new[] { ("P-101", "更换轴承"), ("P-102", "校准") });
        var items = XmlRules.FromXml(xml);
        Assert.Equal(2, items.Count);
        Assert.Equal("P-101", items[0].DeviceId);

        byte[] withBom = EncodingRules.EncodeUtf8("设备编号,描述", true);
        byte[] withoutBom = EncodingRules.EncodeUtf8("设备编号,描述", false);
        Assert.True(EncodingRules.HasUtf8Bom(withBom));
        Assert.False(EncodingRules.HasUtf8Bom(withoutBom));
        Assert.Equal("设备编号,描述", EncodingRules.DecodeUtf8(withBom));
        Assert.Equal("设备编号,描述", EncodingRules.DecodeUtf8(withoutBom));
    }

    [Fact]
    public void GlobalizationRules_ShowRegionalDifferencesAndUtcOffset()
    {
        Assert.Equal("1,234.50", GlobalizationRules.FormatNumber(1234.5m, "en-US"));
        Assert.Equal("1.234,50", GlobalizationRules.FormatNumber(1234.5m, "de-DE"));
        var utc = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        Assert.Contains("16:00", GlobalizationRules.FormatOffset(utc, 8));
        Assert.Equal(5, GlobalizationRules.Sort(new[] { "Äpfel", "Apfel", "Zebra", "苹果", "Banana" }, "de-DE").Count);
        Assert.Contains("InvariantCulture", GlobalizationRules.DescribeInvariant());
    }
}
