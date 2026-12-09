using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialEnergyMonitoringDemoSampleTests
{
    [Fact]
    public void SampleTranspilesOfflineEnergyMeteringAndParameterizedHistory()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialEnergyMonitoringDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工业能源监测与能耗分析 · 离线仿真", form.Title);
        Assert.Equal("IndustrialEnergyWorkspace", Assert.Single(
            form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "TrendChart" && control.Name == "电能趋势");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "能源记录");
        Assert.Contains(form.Controls, control => control.ClickHandler == "开始模拟");
        Assert.Contains(form.Controls, control => control.ClickHandler == "暂停模拟");
        Assert.Contains(form.Controls, control => control.ClickHandler == "单步计量");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteNonQuery(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("Epl_GetTimer(\"能源时钟\").Start()", generated);
        Assert.Contains("Epl_GetTimer(\"能源时钟\").Stop()", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"能源记录\"", generated);
        Assert.Contains("ElectricityKwh", generated);
        Assert.Contains("WaterM3", generated);
        Assert.Contains("GasM3", generated);
        Assert.Contains("当前电耗 * 0.80 + 当前水耗 * 3.0 + 当前气耗 * 2.5", source);
        Assert.Contains("不用于能源结算", generated);
    }
}
