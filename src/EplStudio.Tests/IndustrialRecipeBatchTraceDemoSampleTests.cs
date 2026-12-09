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

public sealed class IndustrialRecipeBatchTraceDemoSampleTests
{
    [Fact]
    public void SampleTranspilesRecipeSnapshotsBatchTraceAndCompletionGuard()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialRecipeBatchTraceDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("1.0.2", project.Version);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工业配方与批次追溯 · 离线仿真", form.Title);
        Assert.Equal("IndustrialRecipeBatchWorkspace", Assert.Single(
            form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "批次表格");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "追溯表格");
        Assert.Contains(form.Controls, control => control.ClickHandler == "创建批次");
        Assert.Contains(form.Controls, control => control.ClickHandler == "添加追溯记录");
        Assert.Contains(form.Controls, control => control.ClickHandler == "完成批次");
        DesignerControlDefinition statusBar = Assert.Single(form.Controls,
            control => control.Type == "StatusBar" && control.Name == "运行状态");
        Assert.True(statusBar.Y + statusBar.Height <= form.Height);
        Assert.Equal("NoResize", form.ResizeMode);
        Assert.False(form.Resizable);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"批次表格\"", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"追溯表格\"", generated);
        Assert.Contains("ProductionBatches", generated);
        Assert.Contains("RecipeVersion", generated);
        Assert.Contains("BatchTrace", generated);
        Assert.Contains("FROM ProductionBatches WHERE BatchCode = $p0 AND changes() > 0", generated);
        Assert.Contains("WHERE BatchCode = $p0 AND Status = '生产中'", generated);
        Assert.Contains("WHERE BatchCode = $p0 AND Status = '已完成'", generated);
        Assert.Contains("AND $p2 >= 0", generated);
        Assert.Contains("ActualQuantity >= 0", generated);
        Assert.Contains("NOT EXISTS (SELECT 1 FROM BatchTrace WHERE BatchId = ProductionBatches.Id AND EventType = '批次完成')", generated);
        Assert.Contains("不连接 PLC 或现场设备", generated);
    }

    [Fact]
    public void OfflineRecipeWorkflow_SnapshotsVersionAndPreventsInvalidOrPostCompletionTrace()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialRecipeBatchTraceDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t整数 结构版本", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("INSERT INTO", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string createBatch = ReadEmbeddedSql(source, "INSERT INTO ProductionBatches");
        string createBatchEvent = ReadEmbeddedSql(source, "INSERT INTO BatchTrace", "'批次创建'");
        string addTrace = ReadEmbeddedSql(source, "INSERT INTO BatchTrace", "'生产追溯'");
        string completeBatch = ReadEmbeddedSql(source, "UPDATE ProductionBatches SET Status = '已完成'");
        string completionEvent = ReadEmbeddedSql(source, "INSERT INTO BatchTrace", "'批次完成'");
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-recipe-sample-{Guid.NewGuid():N}.sqlite");

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            Assert.Equal(13, migrations.Length);
            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(databasePath, migrations));
            Assert.Equal(2L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Recipes WHERE IsActive = 1"));
            Assert.Equal(5L, QueryInt64(databasePath, "SELECT COUNT(*) FROM RecipeMaterials"));

            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createBatch, createBatchEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TRACE-001", 100, "T-01" },
                    new object?[] { "LOT-TRACE-001" },
                }));
            Assert.Equal("2", SqliteDataSource.ExecuteScalar(databasePath,
                "SELECT RecipeVersion FROM ProductionBatches WHERE BatchCode = $p0", ["LOT-TRACE-001"])?.ToString());

            SqliteDataSource.ExecuteNonQuery(databasePath,
                "UPDATE Recipes SET Version = $p0 WHERE RecipeCode = $p1", ["3", "T-01"]);
            Assert.Equal("2", SqliteDataSource.ExecuteScalar(databasePath,
                "SELECT RecipeVersion FROM ProductionBatches WHERE BatchCode = $p0", ["LOT-TRACE-001"])?.ToString());

            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createBatch, createBatchEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TRACE-001", 100, "T-01" },
                    new object?[] { "LOT-TRACE-001" },
                }));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM BatchTrace WHERE BatchCode = 'LOT-TRACE-001' AND EventType = '批次创建'"));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { createBatch, createBatchEvent },
                new object?[][]
                {
                    new object?[] { "LOT-INACTIVE-001", 50, "MISSING" },
                    new object?[] { "LOT-INACTIVE-001" },
                }));

            long batchId = QueryInt64(databasePath, "SELECT Id FROM ProductionBatches WHERE BatchCode = 'LOT-TRACE-001'");
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(databasePath, addTrace,
                ["备料", "RM-LOT-2026-01", 25.0, "操作员", "原料核对", "LOT-TRACE-001"]));
            Assert.Equal(0, SqliteDataSource.ExecuteNonQuery(databasePath, addTrace,
                ["备料", "RM-LOT-NEGATIVE", -1.0, "操作员", "非法负数量", "LOT-TRACE-001"]));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM BatchTrace WHERE BatchId = " + batchId + " AND EventType = '生产追溯'"));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath,
                "INSERT INTO BatchTrace (BatchId, BatchCode, EventType, ProcessStep, MaterialLot, ActualQuantity, Operator, Notes) VALUES ($p0, $p1, '测试', '备料', '', -1, '操作员', '')",
                [batchId, "LOT-TRACE-001"]));
            Assert.Equal(0L, QueryInt64(databasePath, "SELECT COUNT(*) FROM BatchTrace WHERE BatchCode = 'LOT-TRACE-001' AND EventType = '批次完成'"));

            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { completeBatch, completionEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TRACE-001" },
                    new object?[] { "LOT-TRACE-001", "操作员" },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { completeBatch, completionEvent },
                new object?[][]
                {
                    new object?[] { "LOT-TRACE-001" },
                    new object?[] { "LOT-TRACE-001", "操作员" },
                }));
            Assert.Equal(0, SqliteDataSource.ExecuteNonQuery(databasePath, addTrace,
                ["灌装", "", 10.0, "操作员", "完工后不允许", "LOT-TRACE-001"]));
            Assert.Equal("已完成", SqliteDataSource.ExecuteScalar(databasePath,
                "SELECT Status FROM ProductionBatches WHERE BatchCode = $p0", ["LOT-TRACE-001"])?.ToString());
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM BatchTrace WHERE BatchCode = 'LOT-TRACE-001' AND EventType = '批次完成' AND Operator = '操作员'"));
            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM BatchTrace WHERE BatchCode = 'LOT-TRACE-001'"));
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
