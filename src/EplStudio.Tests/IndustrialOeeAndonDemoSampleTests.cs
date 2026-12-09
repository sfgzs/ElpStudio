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

public sealed class IndustrialOeeAndonDemoSampleTests
{
    [Fact]
    public void SampleTranspilesOeeMetricsAndOfflineAndonLifecycle()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialOeeAndonDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("1.0.2", project.Version);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("产线 OEE 与 Andon 看板 · 离线仿真", form.Title);
        Assert.Equal("IndustrialOeeWorkspace", Assert.Single(
            form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "ProgressBar" && control.Name == "可用率进度");
        Assert.Contains(form.Controls, control => control.Type == "ProgressBar" && control.Name == "性能率进度");
        Assert.Contains(form.Controls, control => control.Type == "ProgressBar" && control.Name == "质量率进度");
        Assert.Contains(form.Controls, control => control.ClickHandler == "记录停机");
        Assert.Contains(form.Controls, control => control.ClickHandler == "恢复生产");
        Assert.Contains(form.Controls, control => control.ClickHandler == "记录不良品");
        Assert.Equal("NoResize", form.ResizeMode);
        Assert.False(form.Resizable);
        DesignerControlDefinition statusBar = Assert.Single(form.Controls,
            control => control.Type == "StatusBar" && control.Name == "运行状态");
        Assert.True(statusBar.Y + statusBar.Height <= form.Height);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteNonQuery(", generated);
        Assert.Contains("Epl_GetTimer(\"产线时钟\").Start()", generated);
        Assert.Contains("Epl_GetTimer(\"产线时钟\").Stop()", generated);
        Assert.Contains("OeeSamples", generated);
        Assert.Contains("理想节拍：5 秒/件", generated);
        Assert.Contains("不连接 PLC 或真实设备", generated);
        Assert.Contains("可用率 =", source);
        Assert.Contains("性能率 =", source);
        Assert.Contains("质量率 =", source);
        Assert.Contains("OEE值 = 可用率 * 性能率 * 质量率 / 10000.0", source);
        Assert.Contains("如果 (停机中 == 真)", source);
        Assert.Contains("如果 (不良品 >= 总产量)", source);
        Assert.Contains("运行分钟 % 4 == 0", source);

        int pauseStart = source.IndexOf("子程序 暂停模拟()", StringComparison.Ordinal);
        int pauseEnd = source.IndexOf("子程序 记录停机()", pauseStart, StringComparison.Ordinal);
        string pauseProcedure = source[pauseStart..pauseEnd];
        Assert.True(pauseStart >= 0 && pauseEnd > pauseStart);
        Assert.True(pauseProcedure.IndexOf("如果 (模拟运行中 == 假)", StringComparison.Ordinal) <
            pauseProcedure.IndexOf("记录事件(\"暂停\"", StringComparison.Ordinal));

        int scrapStart = source.IndexOf("子程序 记录不良品()", StringComparison.Ordinal);
        int scrapEnd = source.IndexOf("子程序 推进模拟分钟()", scrapStart, StringComparison.Ordinal);
        string scrapProcedure = source[scrapStart..scrapEnd];
        Assert.True(scrapProcedure.IndexOf("刷新Oee();", StringComparison.Ordinal) <
            scrapProcedure.IndexOf("记录事件(\"质量\"", StringComparison.Ordinal));
        Assert.DoesNotContain("保存快照();", scrapProcedure);
    }

    [Fact]
    public void OfflineOeeDatabase_PersistsConsistentSnapshotsAndRejectsInvalidMetrics()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialOeeAndonDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t整数 结构版本", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("INSERT INTO", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string snapshotSql = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO OeeSamples (PlannedMinutes", StringComparison.OrdinalIgnoreCase) &&
            sql.Contains("VALUES", StringComparison.OrdinalIgnoreCase));
        string eventSql = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO OeeSamples (LineState", StringComparison.OrdinalIgnoreCase));
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-oee-sample-{Guid.NewGuid():N}.sqlite");

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            Assert.Equal(3, SqliteDataSource.ApplyMigrations(databasePath, migrations));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM OeeSamples"));

            object?[] validSnapshot = { 4, 3, 1, 33, 32, 1, 75.0, 91.6667, 96.9697, 66.6667, "运行", "" };
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(databasePath, snapshotSql, validSnapshot));
            object?[] validEvent = { "停机", "设备故障", 4, 3, 1, 33, 32, 1, 75.0, 91.6667, 96.9697, 66.6667 };
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(databasePath, eventSql, validEvent));

            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM OeeSamples"));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM OeeSamples WHERE LineState = '停机' AND DowntimeReason = '设备故障' AND TotalCount = GoodCount + ScrapCount"));
            Assert.Equal(66.6667, QueryDouble(databasePath,
                "SELECT Oee FROM OeeSamples WHERE LineState = '停机' AND DowntimeReason = '设备故障'"), 4);

            object?[] inconsistentTime = { 2, 2, 1, 33, 32, 1, 75.0, 91.6667, 96.9697, 66.6667, "运行", "" };
            object?[] inconsistentCounts = { 4, 3, 1, 33, 33, 1, 75.0, 91.6667, 96.9697, 66.6667, "运行", "" };
            object?[] outOfRangeRate = { 4, 3, 1, 33, 32, 1, 101.0, 91.6667, 96.9697, 66.6667, "运行", "" };
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, snapshotSql, inconsistentTime));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, snapshotSql, inconsistentCounts));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, snapshotSql, outOfRangeRate));
            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM OeeSamples"));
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

    private static long QueryInt64(string databasePath, string sql) =>
        Convert.ToInt64(SqliteDataSource.ExecuteScalar(databasePath, sql), System.Globalization.CultureInfo.InvariantCulture);

    private static double QueryDouble(string databasePath, string sql) =>
        Convert.ToDouble(SqliteDataSource.ExecuteScalar(databasePath, sql), System.Globalization.CultureInfo.InvariantCulture);
}
