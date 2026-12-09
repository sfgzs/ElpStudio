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

public sealed class IndustrialHistorianSampleTests
{
    [Fact]
    public void SampleLoadsAndTranspilesHistoryRecordingQueryAndReplay()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialHistorianDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "TrendChart" && control.Name == "温度趋势");
        Assert.Contains(form.Controls, control => control.Type == "TrendChart" && control.Name == "压力趋势");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "历史数据表");
        Assert.Contains(form.Controls, control => control.Type == "Timer" && control.TickHandler == "采集一个批次");

        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine + formSource).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ConfigureHistorianDatabase(", generated);
        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("SqliteDataSource.ExecuteParameterizedReadOnlyQuery(", generated);
        Assert.Contains("SqliteDataSource.BackupDatabase(", generated);
        Assert.Contains("TimestampUtc", generated);
        Assert.Contains("AddHistory", generated);
        Assert.Contains("VALUES ($p0, $p1, $p2, $p3)", generated);
        Assert.DoesNotContain("String.Format", generated);
    }

    [Fact]
    public void SampleBatchSql_RollsBackPartialSamplesAndKeepsTagFiltersParameterized()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialHistorianDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t温度趋势.ClearPoints", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string[] insertCommands = ReadSqlLiterals(source)
            .Where(sql => sql.StartsWith("INSERT INTO Samples", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string query = ReadSqlLiterals(source).First(sql =>
            sql.StartsWith("SELECT TimestampUtc, Value FROM Samples", StringComparison.OrdinalIgnoreCase));
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-historian-batch-{Guid.NewGuid():N}.sqlite");

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            SqliteDataSource.ConfigureHistorianDatabase(databasePath);
            Assert.Equal(3, migrations.Length);
            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(databasePath, migrations));
            Assert.Equal(4, insertCommands.Length);

            var invalidBatch = new object?[][]
            {
                new object?[] { "温度", 21.5, "°C", 1 },
                new object?[] { "压力", 4.2, "bar", 1 },
                new object?[] { "流量", 32.0, "L/min", 1 },
                new object?[] { null, 2.1, "kW", 1 },
            };
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteTransaction(databasePath, insertCommands, invalidBatch));
            Assert.Equal(0L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Samples"));

            var validBatch = new object?[][]
            {
                new object?[] { "温度", 21.5, "°C", 2 },
                new object?[] { "压力", 4.2, "bar", 2 },
                new object?[] { "流量", 32.0, "L/min", 2 },
                new object?[] { "功率", 2.1, "kW", 2 },
            };
            Assert.Equal(new[] { 1, 1, 1, 1 }, SqliteDataSource.ExecuteTransaction(databasePath, insertCommands, validBatch));
            Assert.Equal(4L, Convert.ToInt64(SqliteDataSource.ExecuteScalar(databasePath,
                "SELECT COUNT(*) FROM Samples WHERE BatchId = $p0 AND TimestampUtc <> ''", [2]), System.Globalization.CultureInfo.InvariantCulture));

            var temperatureHistory = SqliteDataSource.ExecuteParameterizedReadOnlyQuery(databasePath, query, ["温度"], 1000);
            Assert.Single(temperatureHistory.Rows.Cast<System.Data.DataRow>());
            Assert.Equal(21.5, Convert.ToDouble(temperatureHistory.Rows[0]["Value"], System.Globalization.CultureInfo.InvariantCulture));
            var injectionLikeFilter = SqliteDataSource.ExecuteParameterizedReadOnlyQuery(databasePath, query, ["温度' OR 1=1 --"], 1000);
            Assert.Empty(injectionLikeFilter.Rows.Cast<System.Data.DataRow>());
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

    [Fact]
    public void ConfigureHistorianDatabase_EnablesWalAndPermitsIndexedWritesAndReads()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-historian-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            SqliteDataSource.ConfigureHistorianDatabase(databasePath);
            SqliteDataSource.ApplyMigrations(databasePath,
            new[]
            {
                "CREATE TABLE IF NOT EXISTS Samples (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), Tag TEXT NOT NULL, Value REAL NOT NULL, Unit TEXT NOT NULL, Quality INTEGER NOT NULL DEFAULT 192, BatchId INTEGER NOT NULL)",
                "CREATE INDEX IF NOT EXISTS IX_Samples_TagTimestamp ON Samples (Tag, TimestampUtc)",
                "CREATE INDEX IF NOT EXISTS IX_Samples_Timestamp ON Samples (TimestampUtc)",
            });
            SqliteDataSource.ExecuteTransaction(databasePath,
                new[] { "INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)", "INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)" },
                new object?[][] { new object?[] { "温度", 20.5, "°C", 1 }, new object?[] { "温度", 21.0, "°C", 2 } });

            var builder = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
            using var connection = new SqliteConnection(builder.ToString());
            connection.Open();
            using SqliteCommand journalMode = connection.CreateCommand();
            journalMode.CommandText = "PRAGMA journal_mode;";
            Assert.Equal("wal", journalMode.ExecuteScalar()?.ToString());
            Assert.Equal(2L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Samples WHERE Tag = $p0 AND TimestampUtc <> '';", ["温度"]));
            Assert.Equal(2L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM sqlite_schema WHERE type = 'index' AND name LIKE 'IX_Samples_%';"));
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
            if (File.Exists(databasePath + "-wal")) File.Delete(databasePath + "-wal");
            if (File.Exists(databasePath + "-shm")) File.Delete(databasePath + "-shm");
        }
    }

    private static IEnumerable<string> ReadSqlLiterals(string source) =>
        source.Split('"').Where((_, index) => index % 2 == 1);
}
