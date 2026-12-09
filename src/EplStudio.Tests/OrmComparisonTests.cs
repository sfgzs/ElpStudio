using EplStudio.App;
using OrmComparison;
using Xunit;

namespace EplStudio.Tests;

public sealed class OrmComparisonTests
{
    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"epl-orm-comparison-{Guid.NewGuid():N}.sqlite");

    private static OrmComparison.WorkOrderDraft[] SampleDrafts(DateTime now) =>
    [
        WorkOrderRules.Normalize("P-101", "更换轴承", now),
        WorkOrderRules.Normalize("C-204", "检查护罩", now.AddMinutes(1)),
        WorkOrderRules.Normalize("A-010", "压力表校验", now.AddMinutes(2))
    ];

    [Fact]
    public void EF与Dapper对同一批工单返回一致字段()
    {
        string efPath = NewDatabasePath();
        string dapperPath = NewDatabasePath();
        try
        {
            var efStore = new EfCoreWorkOrderStore(efPath);
            var dapperStore = new DapperWorkOrderStore(dapperPath);
            efStore.Initialize();
            efStore.Initialize();
            dapperStore.Initialize();
            dapperStore.Initialize();

            DateTime now = DateTime.UtcNow;
            OrmComparison.WorkOrderDraft[] drafts = SampleDrafts(now);
            efStore.AddBatch(drafts);
            dapperStore.AddBatch(drafts);

            IReadOnlyList<WorkOrderEntity> efRecords = efStore.GetAll();
            IReadOnlyList<WorkOrderEntity> dapperRecords = dapperStore.GetAll();

            Assert.Equal(3, efRecords.Count);
            Assert.Equal(3, dapperRecords.Count);
            Assert.Equal(new[] { "P-101", "C-204", "A-010" }, efRecords.Select(record => record.DeviceId));
            Assert.Equal(new[] { "P-101", "C-204", "A-010" }, dapperRecords.Select(record => record.DeviceId));
            Assert.Equal(WorkOrderRules.FormatTimestamp(now), WorkOrderRules.FormatTimestamp(efRecords[0].CreatedAtUtc));
            Assert.Equal(WorkOrderRules.FormatTimestamp(now), WorkOrderRules.FormatTimestamp(dapperRecords[0].CreatedAtUtc));
            Assert.Contains("结果一致：两种实现均返回 3 条工单",
                WorkOrderRules.DescribeComparison(efRecords, dapperRecords));
        }
        finally
        {
            DeleteDatabase(efPath);
            DeleteDatabase(dapperPath);
        }
    }

    [Fact]
    public void Dapper参数绑定把注入形状文本当作普通字段()
    {
        string databasePath = NewDatabasePath();
        try
        {
            var store = new DapperWorkOrderStore(databasePath);
            store.Initialize();
            const string sqlLikeInput = "x';DROP TABLE WorkOrders;--";
            store.AddBatch([new OrmComparison.WorkOrderDraft(sqlLikeInput, "作为参数保存", DateTime.UtcNow)]);

            WorkOrderEntity record = Assert.Single(store.GetAll());
            Assert.Equal(sqlLikeInput, record.DeviceId);
            Assert.Equal("作为参数保存", record.Description);
        }
        finally
        {
            DeleteDatabase(databasePath);
        }
    }

    [Fact]
    public void 两种实现都拒绝无效批次且不留下部分数据()
    {
        string efPath = NewDatabasePath();
        string dapperPath = NewDatabasePath();
        try
        {
            var efStore = new EfCoreWorkOrderStore(efPath);
            var dapperStore = new DapperWorkOrderStore(dapperPath);
            efStore.Initialize();
            dapperStore.Initialize();
            efStore.AddBatch([WorkOrderRules.Normalize("P-101", "先写入的合法工单", DateTime.UtcNow)]);
            dapperStore.AddBatch([WorkOrderRules.Normalize("P-101", "先写入的合法工单", DateTime.UtcNow)]);

            OrmComparison.WorkOrderDraft[] invalidBatch =
            [
                new OrmComparison.WorkOrderDraft("C-204", "   ", DateTime.UtcNow),
                new OrmComparison.WorkOrderDraft("  ", "无效设备编号", DateTime.UtcNow)
            ];

            Assert.Throws<ArgumentException>(() => efStore.AddBatch(invalidBatch));
            Assert.Throws<ArgumentException>(() => dapperStore.AddBatch(invalidBatch));

            Assert.Single(efStore.GetAll());
            Assert.Single(dapperStore.GetAll());
            Assert.DoesNotContain(efStore.GetAll(), record => record.DeviceId == "C-204");
            Assert.DoesNotContain(dapperStore.GetAll(), record => record.DeviceId == "C-204");
        }
        finally
        {
            DeleteDatabase(efPath);
            DeleteDatabase(dapperPath);
        }
    }

    [Fact]
    public void 对照规则能识别数量和字段差异()
    {
        DateTime now = DateTime.UtcNow;
        IReadOnlyList<WorkOrderEntity> left = SampleDrafts(now)
            .Select(draft => new WorkOrderEntity
            {
                DeviceId = draft.DeviceId,
                Description = draft.Description,
                CreatedAtUtc = draft.CreatedAtUtc
            }).ToList();
        IReadOnlyList<WorkOrderEntity> right = left.Select(record => new WorkOrderEntity
        {
            Id = record.Id,
            DeviceId = record.DeviceId,
            Description = record.Description,
            CreatedAtUtc = record.CreatedAtUtc
        }).ToList();

        Assert.Contains("结果一致：两种实现均返回 3 条工单", WorkOrderRules.DescribeComparison(left, right));

        right.Single(record => record.DeviceId == "A-010").Description = "字段被改动";
        Assert.Contains("结果不同：第 1 条记录的字段不一致", WorkOrderRules.DescribeComparison(left, right));

        Assert.Contains("结果不同：EF Core 3 条，Dapper 2 条",
            WorkOrderRules.DescribeComparison(left, right.Take(2).ToList()));
    }

    [Fact]
    public void ORM案例清单源码和教学菜单一致()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");
        string caseDirectory = Path.Combine(sampleDirectory, "OrmComparison");
        EplProject project = ProjectManifestStore.Read(Path.Combine(caseDirectory, "project.json"));

        Assert.Equal("C# ORM 对照：EF Core 与 Dapper（EplStudio 控制台）", project.Name);
        Assert.Equal("csharp", project.Language);
        Assert.Equal("console", project.OutputType);
        Assert.Equal("net8.0", project.TargetFramework);
        Assert.Equal("Program.cs", project.EntryFile);
        Assert.Contains(project.NuGetPackages, package => package.Id == "Microsoft.EntityFrameworkCore.Sqlite" && package.Version == "8.0.34");
        Assert.Contains(project.NuGetPackages, package => package.Id == "Dapper" && package.Version == "2.1.66");
        Assert.True(File.Exists(Path.Combine(caseDirectory, project.EntryFile)));
        Assert.False(File.Exists(Path.Combine(caseDirectory, "OrmComparison.csproj")));

        string program = File.ReadAllText(Path.Combine(caseDirectory, "Program.cs"));
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", program);
        Assert.Contains("Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", program);
        Assert.Contains("--all", program);
        Assert.Contains("Directory.Delete(workspace, recursive: true)", program);

        string efCode = File.ReadAllText(Path.Combine(caseDirectory, "EfCoreWorkOrderStore.cs"));
        Assert.Contains("context.Database.EnsureCreated()", efCode);
        Assert.Contains("context.Database.BeginTransaction()", efCode);
        Assert.Contains("AsNoTracking()", efCode);
        string dapperCode = File.ReadAllText(Path.Combine(caseDirectory, "DapperWorkOrderStore.cs"));
        Assert.Contains("connection.BeginTransaction()", dapperCode);
        Assert.Contains("VALUES (@DeviceId, @Description, @CreatedAtUtc)", dapperCode);
        Assert.Contains("Query<WorkOrderRow>", dapperCode);

        string readme = File.ReadAllText(Path.Combine(caseDirectory, "README.md"));
        Assert.Contains("NuGet", readme);
        Assert.Contains("EnsureCreated", readme);
        Assert.Contains("不连接真实数据库", readme);
        Assert.Contains("OrmComparison/README.md", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));

        string menu = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("OrmComparison\\project.json", menu);
    }

    private static void DeleteDatabase(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
