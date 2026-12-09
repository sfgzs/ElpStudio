using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class CsvDataGridSampleTests
{
    [Fact]
    public void CsvDataGrid案例覆盖受限加载显式编辑保存和撤销()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "CsvDataGridDemo");
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("CsvDataGridDemo", project.RootElement.GetProperty("Name").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(formsDirectory, "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "记录表格");
        Assert.Contains(form.Controls, control => control.Type == "FileManager" && control.FileManagerRootDirectory == "CsvGridData");

        string entryPath = Path.Combine(sampleDirectory, "main.e");
        string formPath = Path.Combine(formsDirectory, "MainForm.e");
        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(entryPath)).Tokenize()).ParseProgram();
        ProgramNode formCode = new Parser(new Lexer(File.ReadAllText(formPath)).Tokenize()).ParseProgram();
        var program = new ProgramNode(entry.TopLevel.Concat(formCode.TopLevel).ToList(), formCode.Funcs, 1, 1);
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("ReadCsvBounded(path, maxRows)", generated);
        Assert.Contains("Epl_SetCsvTableEditable(\"记录表格\", Convert.ToBoolean(true, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("WriteCsv(path, rows.Select(row => row.ItemArray))", generated);
        Assert.Contains("view.Table.AcceptChanges();", generated);
        Assert.Contains("Epl_DiscardCsvTableChanges(\"记录表格\", \"工作区\"", generated);
        Assert.Contains("表格存在未保存的修改", generated);
    }
}
