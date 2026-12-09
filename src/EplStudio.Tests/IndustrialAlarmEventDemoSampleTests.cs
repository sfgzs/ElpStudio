using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Database;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialAlarmEventDemoSampleTests
{
    [Fact]
    public void SampleTranspilesAlarmLifecycleWithParameterizedSqlAndAppendOnlyEvents()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialAlarmEventDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("IndustrialAlarmWorkspace", Assert.Single(
            JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!
                .Controls, control => control.Type == "FileManager").FileManagerRootDirectory);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工业报警管理与事件追溯 · 离线仿真", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "报警表格");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "事件表格");
        Assert.Contains(form.Controls, control => control.Type == "ComboBox" && control.Name == "等级筛选");
        Assert.Contains(form.Controls, control => control.ClickHandler == "确认报警");
        Assert.Contains(form.Controls, control => control.ClickHandler == "模拟恢复");
        Assert.Contains(form.Controls, control => control.ClickHandler == "模拟新报警");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"报警表格\"", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"事件表格\"", generated);
        Assert.Contains("WHERE Id = $p1 AND Status = '未确认'", generated);
        Assert.Contains("SELECT $p0, '确认', $p1, $p2 WHERE changes() > 0", generated);
        Assert.Contains("SELECT $p0, '模拟恢复', $p1, $p2 WHERE changes() > 0", generated);
        Assert.Contains("AlarmEvents", generated);
        Assert.DoesNotContain("String.Format", generated);
        Assert.Contains("不读取 PLC", generated);
        Assert.Equal("1.0.2", project.Version);
    }

    [Fact]
    public void OfflineAlarmLifecycle_MigratesLegacyAcknowledgementAndKeepsEventsIdempotent()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialAlarmEventDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t刷新报警();", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0, "初始化中的迁移列表应位于首次刷新报警之前。");
        string migrationSource = source[..migrationEnd];
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-alarm-sample-{Guid.NewGuid():N}.sqlite");
        string[] migrations = ReadSqlLiterals(migrationSource)
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("INSERT INTO", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("UPDATE ", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            string[] legacyMigrations = migrations[..^3];
            Assert.Equal(legacyMigrations.Length, SqliteDataSource.ApplyMigrations(databasePath, legacyMigrations));
            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Alarms"));
            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM AlarmEvents"));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM Alarms WHERE Tag = 'P-204.VIB.HI' AND Status = '已确认' AND AcknowledgedBy = ''"));

            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(databasePath, migrations));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM Alarms WHERE Tag = 'P-204.VIB.HI' AND Status = '已确认' AND AcknowledgedBy = '演示操作员' AND AcknowledgedAtUtc = RaisedAtUtc"));
            Assert.Equal(3L, QueryInt64(databasePath, "SELECT COUNT(*) FROM AlarmEvents WHERE EventType = '报警发生'"));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM AlarmEvents WHERE EventType = '确认' AND Operator = '演示操作员'"));
            SqliteDataSource.ApplyMigrations(databasePath, migrations);
            Assert.Equal(4L, QueryInt64(databasePath, "SELECT COUNT(*) FROM AlarmEvents"));

            string confirmAlarm = ReadEmbeddedSql(source, "UPDATE Alarms SET Status = '已确认'");
            string confirmEvent = ReadEmbeddedSql(source, "INSERT INTO AlarmEvents", "'确认'");
            long unconfirmedAlarmId = QueryInt64(databasePath,
                "SELECT Id FROM Alarms WHERE Tag = 'P-101.TEMP.HI'");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { confirmAlarm, confirmEvent },
                new object?[][]
                {
                    new object?[] { "值班员甲", unconfirmedAlarmId },
                    new object?[] { unconfirmedAlarmId, "值班员甲", "操作员确认报警" },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { confirmAlarm, confirmEvent },
                new object?[][]
                {
                    new object?[] { "值班员乙", unconfirmedAlarmId },
                    new object?[] { unconfirmedAlarmId, "值班员乙", "重复确认" },
                }));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM AlarmEvents WHERE AlarmId = " + unconfirmedAlarmId + " AND EventType = '确认'"));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM Alarms WHERE Id = " + unconfirmedAlarmId + " AND Status = '已确认' AND AcknowledgedBy = '值班员甲' AND AcknowledgedAtUtc <> ''"));

            string restoreAlarm = ReadEmbeddedSql(source, "UPDATE Alarms SET Status = '已恢复'");
            string restoreEvent = ReadEmbeddedSql(source, "INSERT INTO AlarmEvents", "'模拟恢复'");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { restoreAlarm, restoreEvent },
                new object?[][]
                {
                    new object?[] { unconfirmedAlarmId },
                    new object?[] { unconfirmedAlarmId, "值班员甲", "模拟过程值恢复至正常范围" },
                }));
            Assert.Equal(new[] { 0, 0 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { restoreAlarm, restoreEvent },
                new object?[][]
                {
                    new object?[] { unconfirmedAlarmId },
                    new object?[] { unconfirmedAlarmId, "值班员甲", "重复恢复" },
                }));
            Assert.Equal(0, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { confirmAlarm, confirmEvent },
                new object?[][]
                {
                    new object?[] { "值班员乙", unconfirmedAlarmId },
                    new object?[] { unconfirmedAlarmId, "值班员乙", "恢复后确认" },
                })[0]);
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM Alarms WHERE Id = " + unconfirmedAlarmId + " AND Status = '已恢复' AND AcknowledgedBy = '值班员甲' AND AcknowledgedAtUtc <> '' AND RestoredAtUtc <> ''"));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM AlarmEvents WHERE AlarmId = " + unconfirmedAlarmId + " AND EventType = '模拟恢复'"));

            string newAlarm = ReadEmbeddedSql(source, "INSERT INTO Alarms", "VALUES ($p0");
            string newAlarmEvent = ReadEmbeddedSql(source, "INSERT INTO AlarmEvents", "last_insert_rowid()");
            Assert.Equal(new[] { 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { newAlarm, newAlarmEvent },
                new object?[][]
                {
                    new object?[] { "P-204.BRG.TEMP", "泵组轴承温度高", "高", 91.2, 85.0, "°C" },
                    new object?[] { "系统", "离线仿真生成新报警" },
                }));
            Assert.Equal(1L, QueryInt64(databasePath,
                "SELECT COUNT(*) FROM AlarmEvents WHERE AlarmId = (SELECT MAX(Id) FROM Alarms) AND EventType = '报警发生'"));
            Assert.Equal(7L, QueryInt64(databasePath, "SELECT COUNT(*) FROM AlarmEvents"));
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
