using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class SqliteAssetLedgerSampleTests
{
    [Fact]
    public void SampleLoadsAndTranspilesParameterizedCrudWithoutInterpolatingUserValues()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "SqliteAssetLedger");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("SqliteLedgerData", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "新增设备");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "修改设备");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "删除设备");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "启用台账编辑");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "提交台账修改");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "撤销台账修改");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "批量事务演示");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "备份台账数据库");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "校验恢复台账副本");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "确认恢复台账副本");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "导出台账CSV");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "导入台账CSV");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "台账表格");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "上一页");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "下一页");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "应用名称筛选");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "按名称升序");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "按编号降序");

        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.StartsWith("引用 main;", formSource.TrimStart());
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine + formSource;
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.CreateDatabase(", generated);
        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteNonQuery(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("SqliteDataSource.BackupDatabase(", generated);
        Assert.Contains("SqliteDataSource.ValidateDatabaseIntegrity(", generated);
        Assert.Contains("SqliteDataSource.RestoreDatabaseCopy(", generated);
        Assert.Contains("SqliteDataSource.ExportTableCsv(", generated);
        Assert.Contains("SqliteDataSource.ImportTableCsv(", generated);
        Assert.Contains("SqliteDataSource.ApplyTableChanges(", generated);
        Assert.Contains("SqliteDataSource.ValidateTableEditable(", generated);
        Assert.Contains("Epl_DiscardSqliteTableChanges(\"台账表格\"", generated);
        Assert.Contains("Epl_RefreshSqliteTablePage(\"台账表格\"", generated);
        Assert.Contains("ReadTablePage(fullPath, tableName, pageNumber, pageSize, sortColumn, descending, filterColumn, filterText)", generated);
        Assert.Contains("VALUES ($p0, $p1)", generated);
        Assert.Contains("WHERE Id = $p2", generated);
        Assert.Contains("WHERE Category = $p0", generated);
        Assert.DoesNotContain("String.Format", generated);
    }
}
