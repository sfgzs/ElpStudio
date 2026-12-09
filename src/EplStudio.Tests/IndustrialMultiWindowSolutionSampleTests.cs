using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Database;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialMultiWindowSolutionSampleTests
{
    [Fact]
    public void 综合工业案例包含五个关联业务窗体并可完整转译()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialMultiWindowSolution");
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("1.1.0", project.Version);
        Assert.Equal(new[] { "MainForm", "Production", "Quality", "Maintenance", "Traceability" }, project.FormNames);

        List<FormDefinition> forms = project.FormNames
            .Select(name => JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(formsDirectory, name + ".json")))!)
            .ToList();
        Assert.All(forms, form => Assert.Contains(form.Controls, control => control.Type == "FileManager"));
        Assert.Contains(forms.Single(form => form.Name == "MainForm").Controls, control => control.ClickHandler == "打开生产窗口");
        Assert.Contains(forms.Single(form => form.Name == "Quality").Controls, control => control.ClickHandler == "登记抽检");
        Assert.Contains(forms.Single(form => form.Name == "Maintenance").Controls, control => control.ClickHandler == "创建工单");
        Assert.Contains(forms.Single(form => form.Name == "Traceability").Controls, control => control.Name == "事件记录");

        string entryPath = Path.Combine(sampleDirectory, "main.e");
        string[] sourcePaths = new[] { entryPath }.Concat(Directory.GetFiles(formsDirectory, "*.e")).ToArray();
        var parsedPrograms = sourcePaths.Select(path =>
        {
            try
            {
                return (Path: path, Program: new Parser(new Lexer(File.ReadAllText(path)).Tokenize()).ParseProgram());
            }
            catch (EplStudio.Language.Diagnostics.ParseException exception)
            {
                throw new InvalidOperationException($"EPL parse failed in {path}:{exception.Line}:{exception.Column}: {exception.Message}", exception);
            }
        }).ToArray();
        ProgramNode program = new(
            parsedPrograms.SelectMany(item => item.Program.TopLevel).ToList(),
            parsedPrograms.SelectMany(item => item.Program.Funcs).ToList(),
            1,
            1);
        var functionSourcePaths = parsedPrograms
            .SelectMany(item => item.Program.Funcs.Select(function => (function.Name, item.Path)))
            .ToDictionary(item => item.Name, item => item.Path, StringComparer.Ordinal);
        var sourceImportsByPath = parsedPrograms.ToDictionary(
            item => item.Path,
            item => item.Program.UsingDirectives?.ToArray() ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
        var formSourcePaths = forms.ToDictionary(
            form => form.Name,
            form => sourcePaths.Single(path => Path.GetFileNameWithoutExtension(path)
                .Equals(form.Name, StringComparison.OrdinalIgnoreCase)),
            StringComparer.OrdinalIgnoreCase);

        TranspileResult result = new CSharpTranspiler().Transpile(
            program,
            forms,
            project.MainFormName,
            entryPath,
            functionSourcePaths,
            sourceImportsByPath: sourceImportsByPath,
            formSourcePaths: formSourcePaths);

        Assert.Contains("Epl_ShowForm(\"Production\");", result.CSharp);
        Assert.Contains("Epl_ShowForm(\"Quality\");", result.CSharp);
        Assert.Contains("Epl_ShowForm(\"Maintenance\");", result.CSharp);
        Assert.Contains("Epl_ShowForm(\"Traceability\");", result.CSharp);
        Assert.Contains("CREATE TABLE IF NOT EXISTS TraceEvents", result.CSharp);
        Assert.Contains("Epl_刷新总览()", result.CSharp);

        string productionSource = File.ReadAllText(Path.Combine(formsDirectory, "Production.e"));
        string qualitySource = File.ReadAllText(Path.Combine(formsDirectory, "Quality.e"));
        string maintenanceSource = File.ReadAllText(Path.Combine(formsDirectory, "Maintenance.e"));
        Assert.Contains("UPDATE LineStatus SET CurrentBatch = ''", productionSource);
        Assert.Contains("AND Status = '已完成'", productionSource);
        Assert.Contains("Status IN ('计划','生产中')", productionSource);
        Assert.Contains("InspectedCount + $p0 <= ProducedCount", qualitySource);
        Assert.Contains("应用启动恢复停机", File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e")));
        Assert.Contains("ROUND(100.0 * SUM(DefectCount) / SUM(InspectedCount)", qualitySource);
        Assert.Contains("INSERT INTO MaintenanceOrders", maintenanceSource);
        Assert.Contains("OR EXISTS (SELECT 1 FROM Batches WHERE BatchCode = $p1)", maintenanceSource);
        Assert.Contains("TraceEvents", File.ReadAllText(Path.Combine(formsDirectory, "Traceability.e")));
        Assert.Contains("没有 PLC", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }

    [Fact]
    public void OfflineWorkflow_EnforcesBatchProductionAndInspectionLimitsWithAtomicTraceEvents()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialMultiWindowSolution");
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-mes-sample-{Guid.NewGuid():N}.sqlite");

        try
        {
            string mainSource = File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e"));
            string[] migrations = ReadSqlLiterals(mainSource)
                .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                              sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase))
                .Append(ReadEmbeddedSql(mainSource, "INSERT INTO LineStatus"))
                .ToArray();
            SqliteDataSource.CreateDatabase(databasePath);
            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(databasePath, migrations));

            SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { "UPDATE LineStatus SET IsRunning = 1, CurrentBatch = 'RECOVERY-TEST' WHERE Id = 1" });
            string recoveryStop = ReadEmbeddedSql(mainSource, "UPDATE LineStatus SET IsRunning = 0");
            string recoveryEvent = ReadEmbeddedSql(mainSource, "INSERT INTO TraceEvents", "应用启动恢复停机");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { recoveryStop, recoveryEvent },
                new object?[][] { Array.Empty<object?>(), Array.Empty<object?>() }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { recoveryStop, recoveryEvent },
                new object?[][] { Array.Empty<object?>(), Array.Empty<object?>() }));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE EventType = '应用启动恢复停机'"));
            Assert.Equal(0L, QueryInt64(databasePath, "SELECT IsRunning FROM LineStatus WHERE Id = 1"));

            string production = File.ReadAllText(Path.Combine(formsDirectory, "Production.e"));
            string createBatch = ReadEmbeddedSql(production, "INSERT INTO Batches");
            string createBatchEvent = ReadEmbeddedSql(production, "INSERT INTO TraceEvents", "创建批次");
            IReadOnlyList<int> created = SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createBatch, createBatchEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TEST-001", "教学产品", 12 },
                    new object?[] { "LOT-TEST-001", "操作员", 12 },
                });
            Assert.Equal(new[] { 1, 1 }, created);
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createBatch, createBatchEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TEST-001", "重复批次", 12 },
                    new object?[] { "LOT-TEST-001", "操作员", 12 },
                }));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE EventType = '创建批次'"));

            string startBatch = ReadEmbeddedSql(production, "UPDATE Batches SET Status = '生产中'");
            string startLine = ReadEmbeddedSql(production, "UPDATE LineStatus SET IsRunning = 1");
            string startEvent = ReadEmbeddedSql(production, "INSERT INTO TraceEvents", "启动产线");
            Assert.Equal(new[] { 1, 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { startBatch, startLine, startEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TEST-001" },
                    new object?[] { "LOT-TEST-001" },
                    new object?[] { "LOT-TEST-001", "操作员" },
                }));

            string recordOutput = ReadEmbeddedSql(production, "UPDATE Batches SET ProducedCount");
            string outputEvent = ReadEmbeddedSql(production, "INSERT INTO TraceEvents", "记录产出");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { recordOutput, outputEvent },
                new object?[][]
                {
                    new object?[] { 10 },
                    new object?[] { "操作员", 10 },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { recordOutput, outputEvent },
                new object?[][]
                {
                    new object?[] { 3 },
                    new object?[] { "操作员", 3 },
                }));
            Assert.Equal(10L, QueryInt64(databasePath, "SELECT ProducedCount FROM Batches WHERE BatchCode = 'LOT-TEST-001'"));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE EventType = '记录产出'"));

            string quality = File.ReadAllText(Path.Combine(formsDirectory, "Quality.e"));
            string inspectBatch = ReadEmbeddedSql(quality, "UPDATE Batches SET InspectedCount");
            string inspectionEvent = ReadEmbeddedSql(quality, "INSERT INTO TraceEvents", "抽检登记");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { inspectBatch, inspectionEvent },
                new object?[][]
                {
                    new object?[] { 4, 1, "LOT-TEST-001" },
                    new object?[] { "LOT-TEST-001", "检验员", 4, 1, "抽样" },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { inspectBatch, inspectionEvent },
                new object?[][]
                {
                    new object?[] { 7, 0, "LOT-TEST-001" },
                    new object?[] { "LOT-TEST-001", "检验员", 7, 0, "超出产量" },
                }));
            Assert.Equal(4L, QueryInt64(databasePath, "SELECT InspectedCount FROM Batches WHERE BatchCode = 'LOT-TEST-001'"));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE EventType = '抽检登记'"));

            string stopLine = ReadEmbeddedSql(production, "UPDATE LineStatus SET IsRunning = 0");
            string stopEvent = ReadEmbeddedSql(production, "INSERT INTO TraceEvents", "停止产线");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { stopLine, stopEvent }, new object?[][] { Array.Empty<object?>(), new object?[] { "操作员" } }));

            string finishBatch = ReadEmbeddedSql(production, "UPDATE Batches SET Status = '已完成'");
            string finishEvent = ReadEmbeddedSql(production, "INSERT INTO TraceEvents", "批次完工");
            string clearCurrentBatch = ReadEmbeddedSql(production, "UPDATE LineStatus SET CurrentBatch = ''");
            Assert.Equal(new[] { 1, 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { finishBatch, finishEvent, clearCurrentBatch },
                new object?[][]
                {
                    new object?[] { "LOT-TEST-001" },
                    new object?[] { "LOT-TEST-001", "操作员" },
                    new object?[] { "LOT-TEST-001" },
                }));
            Assert.Equal("已完成", SqliteDataSource.ExecuteScalar(databasePath,
                "SELECT Status FROM Batches WHERE BatchCode = 'LOT-TEST-001'")?.ToString());
            Assert.Equal(0L, QueryInt64(databasePath, "SELECT IsRunning FROM LineStatus WHERE Id = 1"));
            Assert.Equal(6L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE BatchCode = 'LOT-TEST-001'"));

            string maintenance = File.ReadAllText(Path.Combine(formsDirectory, "Maintenance.e"));
            string createOrder = ReadEmbeddedSql(maintenance, "INSERT INTO MaintenanceOrders");
            string createOrderEvent = ReadEmbeddedSql(maintenance, "INSERT INTO TraceEvents", "创建工单");
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createOrder, createOrderEvent },
                new object?[][]
                {
                    new object?[] { "设备-01", "MISSING-BATCH", "高", "故障说明", "维修员" },
                    new object?[] { "MISSING-BATCH", "维修员", "设备-01 · 故障说明" },
                }));
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createOrder, createOrderEvent },
                new object?[][]
                {
                    new object?[] { "设备-01", "LOT-TEST-001", "高", "检查轴承", "维修员" },
                    new object?[] { "LOT-TEST-001", "维修员", "设备-01 · 检查轴承" },
                }));
            long orderId = QueryInt64(databasePath, "SELECT MAX(Id) FROM MaintenanceOrders");
            string updateOrderEvent = ReadEmbeddedSql(maintenance, "INSERT INTO TraceEvents", "FROM MaintenanceOrders WHERE Id = $p2");
            string startOrder = ReadEmbeddedSql(maintenance, "UPDATE MaintenanceOrders SET Status = '处理中'");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { startOrder, updateOrderEvent },
                new object?[][]
                {
                    new object?[] { "维修员", orderId },
                    new object?[] { "开始维修", "维修员", orderId, "处理中" },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { startOrder, updateOrderEvent },
                new object?[][]
                {
                    new object?[] { "维修员", orderId },
                    new object?[] { "重复开始", "维修员", orderId, "处理中" },
                }));
            string finishOrder = ReadEmbeddedSql(maintenance, "UPDATE MaintenanceOrders SET Status = '已完成'");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { finishOrder, updateOrderEvent },
                new object?[][]
                {
                    new object?[] { orderId },
                    new object?[] { "完成维修", "维修员", orderId, "已完成" },
                }));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM MaintenanceOrders WHERE Status = '已完成'"));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE EventType = '创建工单'"));
            Assert.Equal(9L, QueryInt64(databasePath, "SELECT COUNT(*) FROM TraceEvents WHERE BatchCode = 'LOT-TEST-001'"));
        }
        finally
        {
            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string path = databasePath + suffix;
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }

    private static IEnumerable<string> ReadSqlLiterals(string source) =>
        source.Split('"').Where((_, index) => index % 2 == 1);

    private static string ReadEmbeddedSql(string source, string prefix, string? containingText = null) =>
        ReadSqlLiterals(source).FirstOrDefault(sql =>
            sql.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            (containingText is null || sql.Contains(containingText, StringComparison.Ordinal)))
        ?? throw new InvalidOperationException($"未在案例源代码中找到 SQL：{prefix}");

    private static long QueryInt64(string databasePath, string sql) =>
        Convert.ToInt64(SqliteDataSource.ExecuteScalar(databasePath, sql), System.Globalization.CultureInfo.InvariantCulture);
}
