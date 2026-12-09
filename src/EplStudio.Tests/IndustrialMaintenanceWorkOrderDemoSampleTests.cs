using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class IndustrialMaintenanceWorkOrderDemoSampleTests
{
    [Fact]
    public void SampleTranspilesWorkOrderCreationAndGuardedLifecycleTransitions()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "IndustrialMaintenanceWorkOrderDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("工业设备点检与维修工单 · 离线仿真", form.Title);
        Assert.Equal("IndustrialMaintenanceWorkspace", Assert.Single(
            form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "工单表格");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "事件表格");
        Assert.Contains(form.Controls, control => control.ClickHandler == "刷新事件");
        Assert.Contains(form.Controls, control => control.ClickHandler == "创建工单");
        Assert.Contains(form.Controls, control => control.ClickHandler == "派工");
        Assert.Contains(form.Controls, control => control.ClickHandler == "开始处理");
        Assert.Contains(form.Controls, control => control.ClickHandler == "标记完工");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"工单表格\"", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"事件表格\"", generated);
        Assert.Contains("WorkOrderEvents", generated);
        Assert.Contains("WHERE Id = $p1 AND Status = '待派工'", generated);
        Assert.Contains("WHERE Id = $p1 AND Status = '已派工'", generated);
        Assert.Contains("WHERE Id = $p1 AND Status = '处理中'", generated);
        Assert.Contains("SELECT $p0, '派工', $p1, $p2 WHERE changes() > 0", generated);
        Assert.Contains("SELECT $p0, '开始处理', $p1, $p2 WHERE changes() > 0", generated);
        Assert.Contains("SELECT $p0, '完工', $p1, $p2 WHERE changes() > 0", generated);
        Assert.Contains("不连接 PLC", generated);
    }
}
