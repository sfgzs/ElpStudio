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

public sealed class DatabaseSelectionWorkbenchSampleTests
{
    [Fact]
    public void DatabaseSelectionWorkbenchLoadsToolboxControlsAndTranspilesRealDatabaseOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "DatabaseSelectionWorkbench");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("1.3.0", project.Version);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("CanResize", form.ResizeMode);
        Assert.True(form.Resizable);
        Assert.True(form.Width <= 900 && form.Height <= 700);
        Assert.Equal(3, Assert.Single(form.Controls, control => control.Name == "实训分页").Items.Split(';').Length);
        Assert.All(form.Controls.Where(control => control.Name is "技术分类组" or "SQLite实训组" or "只读浏览组"),
            control => Assert.Equal("实训分页", control.ParentName));
        Assert.Equal(new[] { 0, 1, 2 }, form.Controls.Where(control => control.ParentName == "实训分页")
            .Select(control => control.ParentTabIndex).Distinct().OrderBy(index => index).ToArray());
        DesignerControlDefinition statusBar = Assert.Single(form.Controls,
            control => control.Type == "StatusBar" && control.Name == "状态栏");
        Assert.Equal(form.Height, statusBar.Y + statusBar.Height);
        Assert.Contains(form.Controls, control => control.Type == "GroupBox" && control.Name == "技术分类组");
        Assert.Contains(form.Controls, control => control.Type == "GroupBox" && control.Name == "场景选择组");
        Assert.Contains(form.Controls, control => control.Type == "GroupBox" && control.Name == "检查清单组");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "数据库记录表格");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseTable" && control.Name == "只读样例表");
        Assert.Contains(form.Controls, control => control.Type == "FileManager" && control.Name == "数据库工作区");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "名称输入");
        Assert.Contains(form.Controls, control => control.Type == "CheckBox" && control.Name == "删除确认");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "MySQL");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "SQLServer");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "Access");

        string mainSource = File.ReadAllText(Path.Combine(sampleDirectory, "main.e"));
        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.StartsWith("引用 main;", formSource.TrimStart());
        string source = mainSource + Environment.NewLine + formSource;
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;
        Assert.Contains("SystemParameters.WorkArea.Height < eplCanvas.Height + 80", generated);
        Assert.Contains("VerticalScrollBarVisibility = ScrollBarVisibility.Auto", generated);

        string[] handlers =
        {
            "显示关系数据库", "显示NoSQL", "显示时序数据库", "显示数据访问", "显示测试替身",
            "推荐单机", "推荐MES", "推荐Linux", "推荐Web", "推荐缓存", "推荐文档",
            "新增记录", "修改记录", "删除记录", "刷新记录", "刷新只读样例",
        };
        foreach (string handler in handlers)
        {
            Assert.Contains(form.Controls, control => control.ClickHandler == handler);
            Assert.Contains($"Epl_{handler}", generated);
        }

        Assert.Contains("SQLite执行迁移", source);
        Assert.Contains("SQLite执行SQL", source);
        Assert.Contains("SQLite刷新表格", source);
        Assert.Contains("VALUES ($p0, $p1)", source);
        Assert.Contains("WHERE Id = $p2", source);
        Assert.Contains("DELETE FROM Assets WHERE Id = $p0", source);
        Assert.Contains("删除确认.IsChecked", source);
        Assert.Contains("DatabaseTableViewerDemo.sqlite", source);
        Assert.Contains("MongoDB.Driver", source);
        Assert.Contains("StackExchange.Redis", source);
        Assert.Contains("Microsoft.Azure.Cosmos", source);
        Assert.Contains("Cassandra", source);
        Assert.Contains("RavenDB", source);
        Assert.Contains("InfluxDB", source);
        Assert.Contains("TimescaleDB", source);
        Assert.Contains("EF Core", source);
        Assert.Contains("Dapper", source);
        Assert.Contains("NHibernate", source);
        Assert.Contains("ADO.NET", source);
        Assert.Contains("Microsoft.EntityFrameworkCore.InMemory", source);
        Assert.Contains("未连接远程数据库服务", source);
        Assert.Contains("Microsoft.EntityFrameworkCore.InMemory", File.ReadAllText(
            Path.Combine(sampleDirectory, "README.md")));

        string databasePath = Path.Combine(sampleDirectory, "resources", "DatabaseTableViewerDemo.sqlite");
        Assert.True(File.Exists(databasePath));
        using var sampleTable = SqliteDataSource.ReadTable(databasePath, "Assets", 100);
        Assert.Equal(16, sampleTable.Rows.Count);
        Assert.Contains("AssetCode", sampleTable.Columns.Cast<System.Data.DataColumn>().Select(column => column.ColumnName));
        Assert.Contains("AutoGenerateColumns = true, IsReadOnly = true", generated);
        Assert.DoesNotContain("RemoteDatabaseConnector.TestConnection(", generated);
    }

    [Fact]
    public void OpeningOldDatabaseSelectionWorkbenchCopyInstallsFixedVersionWithoutOverwritingIt()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-DatabaseSelectionUpgradeTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Samples");
        string oldSample = Path.Combine(userSamples, "DatabaseSelectionWorkbench");
        Directory.CreateDirectory(Path.Combine(oldSample, "forms"));
        File.WriteAllText(Path.Combine(oldSample, "project.json"), "{ \"Name\": \"old copy\", \"Version\": \"1.1.0\", \"EntryFile\": \"main.e\", \"MainFormName\": \"MainForm\" }");
        File.WriteAllText(Path.Combine(oldSample, "main.e"), "' legacy entry");
        File.WriteAllText(Path.Combine(oldSample, "forms", "MainForm.e"), "legacy form source");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "keep this file");

        try
        {
            string resolvedPath = LearningSampleStore.ResolveUserSamplePath(packagedSamples, userSamples, oldSample);
            string updatedFormSource = File.ReadAllText(Path.Combine(resolvedPath, "forms", "MainForm.e"));

            Assert.Equal(Path.Combine(userSamples, "DatabaseSelectionWorkbench-v1.3.0"), resolvedPath);
            Assert.StartsWith("引用 main;", updatedFormSource.TrimStart());

            using JsonDocument updatedForm = JsonDocument.Parse(File.ReadAllText(Path.Combine(resolvedPath, "forms", "MainForm.json")));
            Assert.Equal(3, updatedForm.RootElement.GetProperty("Controls").EnumerateArray()
                .Single(control => control.GetProperty("Name").GetString() == "实训分页")
                .GetProperty("Items").GetString()!.Split(';').Length);
            Assert.Equal("legacy form source", File.ReadAllText(Path.Combine(oldSample, "forms", "MainForm.e")));
            Assert.Equal("keep this file", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SQLitePracticeMigrationsAndParameterizedCrudWorkOnAnIsolatedDatabase()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"database-selection-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.CreateDatabase(databasePath);
            string[] migrations =
            {
                "CREATE TABLE IF NOT EXISTS Assets (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL CHECK(length(trim(Name)) > 0), Category TEXT NOT NULL CHECK(length(trim(Category)) > 0))",
                "INSERT INTO Assets (Name, Category) SELECT '温度传感器 A', '传感器' WHERE NOT EXISTS (SELECT 1 FROM Assets)",
                "INSERT INTO Assets (Name, Category) SELECT '冷却水泵 P-204', '泵' WHERE NOT EXISTS (SELECT 1 FROM Assets WHERE Name = '冷却水泵 P-204')",
            };

            Assert.Equal(3, SqliteDataSource.ApplyMigrations(databasePath, migrations));
            Assert.Equal(2L, Convert.ToInt64(
                SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Assets;"),
                System.Globalization.CultureInfo.InvariantCulture));

            const string specialName = "' OR 1=1 --";
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath,
                "INSERT INTO Assets (Name, Category) VALUES ($p0, $p1);",
                new object?[] { specialName, "测试" }));
            Assert.Equal(1L, Convert.ToInt64(
                SqliteDataSource.ExecuteScalar(
                    databasePath,
                    "SELECT COUNT(*) FROM Assets WHERE Name = $p0;",
                    new object?[] { specialName }),
                System.Globalization.CultureInfo.InvariantCulture));

            object? insertedId = SqliteDataSource.ExecuteScalar(
                databasePath,
                "SELECT Id FROM Assets WHERE Name = $p0;",
                new object?[] { specialName });
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath,
                "UPDATE Assets SET Name = $p0, Category = $p1 WHERE Id = $p2;",
                new object?[] { "修订记录", "教学", insertedId }));
            Assert.Equal("修订记录", SqliteDataSource.ExecuteScalar(
                databasePath,
                "SELECT Name FROM Assets WHERE Id = $p0;",
                new[] { insertedId }));

            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath,
                "DELETE FROM Assets WHERE Id = $p0;",
                new[] { insertedId }));
            Assert.Equal(2L, Convert.ToInt64(
                SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Assets;"),
                System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }
}
