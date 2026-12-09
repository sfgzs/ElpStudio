using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class DatabaseTableTranspilerTests
{
    [Fact]
    public void DatabaseTable_GeneratesReadOnlySqliteBinding()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "DatabaseTable",
                    Name = "Orders",
                    DatabasePath = "resources/orders.sqlite",
                    DatabaseTable = "Order Details",
                    DatabaseMaxRows = 75,
                },
            },
        };

        TranspileResult result = new CSharpTranspiler()
            .Transpile(new Parser(new Lexer("").Tokenize()).ParseProgram(), form);

        Assert.Contains("SqliteDataSource.ReadTable", result.CSharp);
        Assert.Contains("resources/orders.sqlite", result.CSharp);
        Assert.Contains("Order Details", result.CSharp);
        Assert.Contains("AutoGenerateColumns = true, IsReadOnly = true", result.CSharp);
    }

    [Fact]
    public void SqliteRefreshTable_RefreshesDataGridAndRequiresAValidGridTarget()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { new DesignerControlDefinition { Type = "DataGrid", Name = "OrdersGrid" } },
        };
        ProgramNode program = new Parser(new Lexer("SQLite刷新表格(\"OrdersGrid\", \"orders.db\", \"Orders\", 75);").Tokenize()).ParseProgram();

        TranspileResult result = new CSharpTranspiler().Transpile(program, form);

        Assert.Contains("Epl_RefreshSqliteTable(\"OrdersGrid\",", result.CSharp);
        Assert.Contains("SqliteDataSource.ReadTable(fullPath, tableName, maxRows)", result.CSharp);
        Assert.Contains("grid.Columns.Clear();", result.CSharp);
        Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            new Parser(new Lexer("SQLite刷新表格(\"OrdersGrid\", \"orders.db\", \"Orders\");").Tokenize()).ParseProgram(),
            new FormDefinition { Name = "MainForm", Controls = { new DesignerControlDefinition { Type = "TextBox", Name = "OrdersGrid" } } }));
    }

    [Fact]
    public void SqlitePagedRefresh_TranspilesForGridAndReturnsTotalRows()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { new DesignerControlDefinition { Type = "DataGrid", Name = "OrdersGrid" } },
        };
        ProgramNode program = new Parser(new Lexer("变量 总数 = SQLite刷新表格分页(\"OrdersGrid\", \"orders.db\", \"Orders\", 2, 25, \"Name\", 真, \"Name\", \"sensor\");").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_RefreshSqliteTablePage(\"OrdersGrid\"", generated);
        Assert.Contains("SqliteDataSource.ReadTablePage(fullPath, tableName, pageNumber, pageSize, sortColumn, descending, filterColumn, filterText)", generated);
        Assert.Contains("Convert.ToBoolean(true, CultureInfo.CurrentCulture)", generated);
        Assert.Contains("Convert.ToString(\"sensor\", CultureInfo.CurrentCulture)", generated);
        Assert.Contains("grid.CanUserSortColumns = false;", generated);
        Assert.Contains("return page.TotalRows;", generated);
    }

    [Fact]
    public void SqliteEditableTableCommandsGenerateValidatedCommitAndDiscardHelpers()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { new DesignerControlDefinition { Type = "DataGrid", Name = "OrdersGrid" } },
        };
        ProgramNode program = new Parser(new Lexer("SQLite设置表格可编辑(\"OrdersGrid\", \"orders.db\", \"Orders\", true); SQLite提交表格(\"OrdersGrid\", \"orders.db\", \"Orders\"); SQLite撤销表格(\"OrdersGrid\", \"orders.db\", \"Orders\", 75);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SqliteDataSource.ValidateTableEditable(target.FullPath, tableName)", generated);
        Assert.Contains("SqliteDataSource.ApplyTableChanges(target.FullPath, tableName, target.Table)", generated);
        Assert.Contains("target.Grid.ItemsSource = null;", generated);
        Assert.Contains("表格存在未提交的修改", generated);
    }

    [Fact]
    public void CsvDataGrid_UsesSandboxFileManagerAndExplicitSaveDiscardWorkflow()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition { Type = "DataGrid", Name = "RowsGrid" },
                new DesignerControlDefinition { Type = "FileManager", Name = "Workspace", FileManagerRootDirectory = "workspace" },
            },
        };
        ProgramNode program = new Parser(new Lexer(
            "变量 已加载 = CSV刷新表格(\"RowsGrid\", \"Workspace\", \"records.csv\", 50); " +
            "CSV设置表格可编辑(\"RowsGrid\", 真); " +
            "变量 已保存 = CSV保存表格(\"RowsGrid\", \"Workspace\", \"records.csv\"); " +
            "CSV撤销表格(\"RowsGrid\", \"Workspace\", \"records.csv\", 25);"
        ).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_RefreshCsvTable(\"RowsGrid\", \"Workspace\", Convert.ToString(\"records.csv\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt32(50, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ReadCsvBounded(path, maxRows)", generated);
        Assert.Contains("Epl_SetCsvTableEditable(\"RowsGrid\", Convert.ToBoolean(true, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("WriteCsv(path, rows.Select(row => row.ItemArray))", generated);
        Assert.Contains("view.Table.AcceptChanges();", generated);
        Assert.Contains("Epl_DiscardCsvTableChanges(\"RowsGrid\", \"Workspace\", Convert.ToString(\"records.csv\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt32(25, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("表格存在未保存的修改", generated);
        Assert.Contains("标题列不能为空或重复", generated);
    }

    [Fact]
    public void CsvDataGrid_RejectsWrongGridAndNonFileManagerTargets()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition { Type = "TextBox", Name = "NotGrid" },
                new DesignerControlDefinition { Type = "DataGrid", Name = "RowsGrid" },
                new DesignerControlDefinition { Type = "Button", Name = "NotManager" },
            },
        };

        TranspileException wrongGrid = Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            new Parser(new Lexer("CSV刷新表格(\"NotGrid\", \"NotManager\", \"records.csv\");").Tokenize()).ParseProgram(), form));
        Assert.Contains("找不到 DataGrid 控件", wrongGrid.Message);
        TranspileException wrongManager = Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            new Parser(new Lexer("CSV刷新表格(\"RowsGrid\", \"NotManager\", \"records.csv\");").Tokenize()).ParseProgram(), form));
        Assert.Contains("找不到文件管理器组件", wrongManager.Message);
    }

    [Fact]
    public void DatabaseTable_RequiresSourceAndTable()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { new DesignerControlDefinition { Type = "DatabaseTable", Name = "Orders" } },
        };

        Assert.Throws<InvalidOperationException>(() =>
            new CSharpTranspiler().Transpile(new Parser(new Lexer("").Tokenize()).ParseProgram(), form));
    }
}
