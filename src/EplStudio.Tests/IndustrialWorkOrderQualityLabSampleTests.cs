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

public sealed class IndustrialWorkOrderQualityLabSampleTests
{
    [Fact]
    public void SampleLoadsAndTranspilesIndustrialOrderQualityAndAuditWorkflow()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialWorkOrderQualityLab");
        EplProject project = ProjectManifestStore.Read(Path.Combine(directory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(directory, "forms", "MainForm.json")))!;
        Assert.Equal("IndustrialWorkOrderQualityWorkspace", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "工单列表");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "检验列表");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "事件列表");
        Assert.Contains(form.Controls, control => control.Type == "StatusBar");
        Assert.Contains(form.Controls, control => control.ClickHandler == "创建工单");
        Assert.Contains(form.Controls, control => control.ClickHandler == "提交报工");
        Assert.Contains(form.Controls, control => control.ClickHandler == "记录抽检");
        Assert.Contains(form.Controls, control => control.ClickHandler == "质量放行");

        string source = File.ReadAllText(Path.Combine(directory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(directory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"工单列表\"", generated);
        Assert.Contains("ProductionEvents", generated);
        Assert.Contains("QualityInspections", generated);
        Assert.Contains("EventKey TEXT NOT NULL UNIQUE", generated);
        Assert.Contains("GoodQty + ScrapQty <= PlannedQty", generated);
        Assert.Contains("最近一次抽检合格", generated);
        Assert.Contains("不连接 PLC", generated);
        Assert.DoesNotContain("String.Format", generated);
    }

    [Fact]
    public void OfflineManufacturingWorkflow_EnforcesAtomicReportingInspectionAndRelease()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialWorkOrderQualityLab");
        string source = File.ReadAllText(Path.Combine(directory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t整数 结构版本", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                         sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string createWorkOrder = FindSql(source, "INSERT INTO WorkOrders");
        string createEvent = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO ProductionEvents", StringComparison.OrdinalIgnoreCase) && sql.Contains("工单创建", StringComparison.Ordinal));
        string reportUpdate = FindSql(source, "UPDATE WorkOrders SET GoodQty");
        string reportEvent = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO ProductionEvents", StringComparison.OrdinalIgnoreCase) && sql.Contains("生产报工", StringComparison.Ordinal));
        string inspectionInsert = FindSql(source, "INSERT INTO QualityInspections");
        string inspectionEvent = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO ProductionEvents", StringComparison.OrdinalIgnoreCase) && sql.Contains("质量抽检", StringComparison.Ordinal));
        string releaseUpdate = FindSql(source, "UPDATE WorkOrders SET Status = '已放行'");
        string releaseEvent = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO ProductionEvents", StringComparison.OrdinalIgnoreCase) && sql.Contains("质量放行", StringComparison.Ordinal));
        string database = Path.Combine(Path.GetTempPath(), $"epl-industrial-order-{Guid.NewGuid():N}.sqlite");

        try
        {
            SqliteDataSource.CreateDatabase(database);
            Assert.Equal(6, migrations.Length);
            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(database, migrations));

            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database,
                new[] { createWorkOrder, createEvent },
                new object?[][] { new object?[] { "WO-001", "P-204", 100 }, new object?[] { "WO-001-CREATE", "调度员" } }));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteTransaction(database,
                new[] { createWorkOrder, createEvent },
                new object?[][] { new object?[] { "WO-001", "P-204", 100 }, new object?[] { "WO-001-CREATE", "调度员" } }));
            Assert.Equal(1L, Query(database, "SELECT COUNT(*) FROM ProductionEvents WHERE EventType = '工单创建'"));

            object?[][] overReportParams = { new object?[] { 101, 0, "WO-001", "WO-001-OVER" }, new object?[] { "WO-001-OVER", "班组 A", "超计划", 101, 0, "WO-001" } };
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(database, new[] { reportUpdate, reportEvent }, overReportParams));
            object?[][] firstReport = { new object?[] { 98, 1, "WO-001", "WO-001-R1" }, new object?[] { "WO-001-R1", "班组 A", "首批", 98, 1, "WO-001" } };
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database, new[] { reportUpdate, reportEvent }, firstReport));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(database, new[] { reportUpdate, reportEvent }, firstReport));
            Assert.Equal(99L, Query(database, "SELECT GoodQty + ScrapQty FROM WorkOrders WHERE WorkOrderNo = 'WO-001'"));
            Assert.Equal(1L, Query(database, "SELECT COUNT(*) FROM ProductionEvents WHERE EventKey = 'WO-001-R1'"));
            object?[][] finalReport = { new object?[] { 1, 0, "WO-001", "WO-001-R2" }, new object?[] { "WO-001-R2", "班组 A", "完工", 1, 0, "WO-001" } };
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database, new[] { reportUpdate, reportEvent }, finalReport));
            Assert.Equal("待检", SqliteDataSource.ExecuteScalar(database, "SELECT Status FROM WorkOrders WHERE WorkOrderNo = 'WO-001'")?.ToString());

            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database, new[] { inspectionInsert, inspectionEvent },
                new object?[][] { new object?[] { "WO-001", "QC-001", 5, 1, "检验员 A" }, new object?[] { "QC-001-QC", "" } }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(database, new[] { releaseUpdate, releaseEvent },
                new object?[][] { new object?[] { "WO-001" }, new object?[] { "WO-001-RELEASE", "班长 A", "WO-001" } }));
            Assert.Equal("待检", SqliteDataSource.ExecuteScalar(database, "SELECT Status FROM WorkOrders WHERE WorkOrderNo = 'WO-001'")?.ToString());

            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database, new[] { inspectionInsert, inspectionEvent },
                new object?[][] { new object?[] { "WO-001", "QC-002", 5, 0, "检验员 A" }, new object?[] { "QC-002-QC", "" } }));
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(database, new[] { releaseUpdate, releaseEvent },
                new object?[][] { new object?[] { "WO-001" }, new object?[] { "WO-001-RELEASE", "班长 A", "WO-001" } }));
            Assert.Equal("已放行", SqliteDataSource.ExecuteScalar(database, "SELECT Status FROM WorkOrders WHERE WorkOrderNo = 'WO-001'")?.ToString());
            Assert.Equal(1L, Query(database, "SELECT COUNT(*) FROM ProductionEvents WHERE EventType = '质量放行'"));
        }
        finally
        {
            foreach (string suffix in new[] { "", "-wal", "-shm" })
            {
                string path = database + suffix;
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }

    private static IEnumerable<string> ReadSqlLiterals(string source) =>
        source.Split('"').Where((_, index) => index % 2 == 1);

    private static string FindSql(string source, string prefix) => ReadSqlLiterals(source)
        .First(sql => sql.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static long Query(string database, string sql) =>
        Convert.ToInt64(SqliteDataSource.ExecuteScalar(database, sql), System.Globalization.CultureInfo.InvariantCulture);
}
