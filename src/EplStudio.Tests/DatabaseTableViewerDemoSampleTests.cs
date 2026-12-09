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

public sealed class DatabaseTableViewerDemoSampleTests
{
    [Fact]
    public void SampleLoadsPackagedSqliteTableAndViewAndTranspilesRefreshActions()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "DatabaseTableViewerDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("SQLite DatabaseTable · 只读台账浏览", form.Title);
        DesignerControlDefinition[] tables = form.Controls.Where(control => control.Type == "DatabaseTable").ToArray();
        Assert.Equal(2, tables.Length);
        Assert.Equal(new[] { "Assets", "PriorityAssets" }, tables.Select(control => control.DatabaseTable));
        Assert.All(tables, control =>
        {
            Assert.Equal("resources/DatabaseTableViewerDemo.sqlite", control.DatabasePath);
            Assert.Equal(100, control.DatabaseMaxRows);
        });

        string databasePath = Path.Combine(sampleDirectory, "resources", "DatabaseTableViewerDemo.sqlite");
        Assert.True(File.Exists(databasePath));
        using (var assets = SqliteDataSource.ReadTable(databasePath, "Assets", 100))
        using (var priorityAssets = SqliteDataSource.ReadTable(databasePath, "PriorityAssets", 100))
        {
            Assert.Equal(16, assets.Rows.Count);
            Assert.True(priorityAssets.Rows.Count > 0);
            Assert.True(priorityAssets.Rows.Count < assets.Rows.Count);
            Assert.Contains("AssetCode", assets.Columns.Cast<System.Data.DataColumn>().Select(column => column.ColumnName));
        }

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ReadTable", generated);
        Assert.Contains("\"Assets\"", generated);
        Assert.Contains("\"PriorityAssets\"", generated);
        Assert.Contains("Epl_RefreshSqliteTable(\"资产总览\"", generated);
        Assert.Contains("Epl_RefreshSqliteTable(\"重点巡检\"", generated);
        Assert.Contains("AutoGenerateColumns = true, IsReadOnly = true", generated);
    }
}
