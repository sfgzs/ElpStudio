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

public sealed class IndustrialSpcQualityDemoSampleTests
{
    [Fact]
    public void SampleTranspilesFixedSubgroupPChartAndParameterizedQualityHistory()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialSpcQualityDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工业 SPC 不良率控制图 · 离线仿真", form.Title);
        Assert.Equal("IndustrialSpcWorkspace", Assert.Single(
            form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "TrendChart" && control.Name == "不良率趋势");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "子组明细");
        Assert.Contains(form.Controls, control => control.ClickHandler == "记录子组");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteNonQuery(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("平方根(", generated);
        Assert.Contains("16", generated);
        Assert.Contains("SELECT COUNT(*) FROM Subgroups", generated);
        Assert.Contains("Epl_SetControlProperty(\"不良率趋势\", \"AddSeriesPoint\"", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"子组明细\"", generated);
        Assert.Contains("CHECK (DefectCount >= 0 AND DefectCount <= SampleSize)", generated);
        Assert.Contains("IsBaseline", generated);
        Assert.Contains("基线收集中", generated);
        Assert.Contains("不连接 PLC 或现场设备", generated);
        Assert.Contains("平方根(平均不良率 * (1.0 - 平均不良率) / Convert.ToDouble(当前子组容量))", source);
        Assert.Contains("本组不良率 > 上控制限 || 本组不良率 < 下控制限", source);
    }

    [Fact]
    public void OfflinePChart_BaselineLimitsFreezeAndMonitorBoundarySignalsArePersisted()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialSpcQualityDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t整数 结构版本", StringComparison.Ordinal);
        Assert.True(migrationEnd > 0);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string insertSql = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO Subgroups", StringComparison.OrdinalIgnoreCase));
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-spc-sample-{Guid.NewGuid():N}.sqlite");

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            Assert.Equal(3, migrations.Length);
            Assert.Equal(migrations.Length, SqliteDataSource.ApplyMigrations(databasePath, migrations));

            const int subgroupSize = 20;
            const int baselineDefectsPerGroup = 1;
            double baselineRate = baselineDefectsPerGroup / (double)subgroupSize;
            double standardError = Math.Sqrt(baselineRate * (1.0 - baselineRate) / subgroupSize);
            double centerLine = baselineRate * 100.0;
            double upperLimit = Math.Min(100.0, (baselineRate + 3.0 * standardError) * 100.0);
            double lowerLimit = Math.Max(0.0, (baselineRate - 3.0 * standardError) * 100.0);

            for (int index = 1; index <= 5; index++)
                Assert.Equal(1, InsertSubgroup(databasePath, insertSql, $"BASE-{index}", subgroupSize,
                    baselineDefectsPerGroup, centerLine, upperLimit, lowerLimit, 0, "基线建立", 1));

            Assert.Equal(5L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Subgroups WHERE IsBaseline = 1"));
            Assert.Equal(5.0, QueryDouble(databasePath, "SELECT MIN(CenterLine) FROM Subgroups"), 8);
            Assert.Equal(upperLimit, QueryDouble(databasePath, "SELECT MAX(Ucl) FROM Subgroups"), 8);
            Assert.Equal(lowerLimit, QueryDouble(databasePath, "SELECT MIN(Lcl) FROM Subgroups"), 8);

            int zeroDefectSignal = 0 > lowerLimit ? 1 : 0;
            Assert.Equal(1, InsertSubgroup(databasePath, insertSql, "MONITOR-LOW-BOUNDARY", subgroupSize,
                0, centerLine, upperLimit, lowerLimit, zeroDefectSignal, "界内", 0));
            Assert.Equal(1, InsertSubgroup(databasePath, insertSql, "MONITOR-HIGH", subgroupSize,
                4, centerLine, upperLimit, lowerLimit, 1, "越界", 0));

            Assert.Equal(5L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Subgroups WHERE IsBaseline = 1"));
            Assert.Equal(7L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Subgroups"));
            Assert.Equal(1L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Subgroups WHERE IsOutOfControl = 1 AND LotCode = 'MONITOR-HIGH'"));
            Assert.Equal(0L, QueryInt64(databasePath, "SELECT IsOutOfControl FROM Subgroups WHERE LotCode = 'MONITOR-LOW-BOUNDARY'"));
            Assert.Equal(upperLimit, QueryDouble(databasePath, "SELECT Ucl FROM Subgroups WHERE LotCode = 'MONITOR-HIGH'"), 8);
            Assert.Equal(centerLine, QueryDouble(databasePath, "SELECT CenterLine FROM Subgroups WHERE LotCode = 'MONITOR-HIGH'"), 8);
            Assert.Equal(5L, QueryInt64(databasePath, "SELECT SUM(DefectCount) FROM Subgroups WHERE IsBaseline = 1"));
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
    public void OfflinePChart_DatabaseRejectsInvalidDefectCountAndZeroSizedSubgroup()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialSpcQualityDemo");
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        int migrationEnd = source.IndexOf("\n\t\t整数 结构版本", StringComparison.Ordinal);
        string[] migrations = ReadSqlLiterals(source[..migrationEnd])
            .Where(sql => sql.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase) ||
                          sql.StartsWith("CREATE INDEX", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string insertSql = ReadSqlLiterals(source).Single(sql =>
            sql.StartsWith("INSERT INTO Subgroups", StringComparison.OrdinalIgnoreCase));
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-spc-invalid-{Guid.NewGuid():N}.sqlite");
        object?[] invalidValues = { "LOT-INVALID", 20, 21, 105.0, 5.0, 20.0, 0.0, 1, "越界", 0, "检验员" };

        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            SqliteDataSource.ApplyMigrations(databasePath, migrations);
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, insertSql, invalidValues));
            invalidValues[1] = 0;
            invalidValues[2] = 0;
            invalidValues[3] = 0.0;
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, insertSql, invalidValues));
            Assert.Equal(0L, QueryInt64(databasePath, "SELECT COUNT(*) FROM Subgroups"));
            Assert.Contains("检验数 != 20", source);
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

    private static int InsertSubgroup(
        string databasePath,
        string sql,
        string lotCode,
        int sampleSize,
        int defectCount,
        double centerLine,
        double upperLimit,
        double lowerLimit,
        int outOfControl,
        string signalStatus,
        int isBaseline) =>
        SqliteDataSource.ExecuteNonQuery(databasePath, sql,
        [
            lotCode, sampleSize, defectCount, defectCount / (double)sampleSize * 100.0,
            centerLine, upperLimit, lowerLimit, outOfControl, signalStatus, isBaseline, "检验员",
        ]);

    private static IEnumerable<string> ReadSqlLiterals(string source) =>
        source.Split('"').Where((_, index) => index % 2 == 1);

    private static long QueryInt64(string databasePath, string sql) =>
        Convert.ToInt64(SqliteDataSource.ExecuteScalar(databasePath, sql), System.Globalization.CultureInfo.InvariantCulture);

    private static double QueryDouble(string databasePath, string sql) =>
        Convert.ToDouble(SqliteDataSource.ExecuteScalar(databasePath, sql), System.Globalization.CultureInfo.InvariantCulture);
}
