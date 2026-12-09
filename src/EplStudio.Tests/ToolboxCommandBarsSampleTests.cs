using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ToolboxCommandBarsSampleTests
{
    [Fact]
    public void MenuAndToolBarItemsInvokeTheirConfiguredHandlers()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ToolboxCommandBarsDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition menu = Assert.Single(form.Controls, control => control.Type == "Menu");
        DesignerControlDefinition toolbar = Assert.Single(form.Controls, control => control.Type == "ToolBar");
        Assert.Equal(3, menu.ItemClickHandlers.Count);
        Assert.Equal(3, toolbar.ItemClickHandlers.Count);

        ProgramNode program = new Parser(new Lexer(
            File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_CreateMenuItem(\"文件演示\", () => Epl_显示欢迎())", generated);
        Assert.Contains("Epl_CreateMenuItem(\"清空编辑区\", () => Epl_清空编辑区())", generated);
        Assert.Contains("Epl_CreateToolBarButton(\"欢迎\", () => Epl_显示欢迎())", generated);
        Assert.Contains("Epl_CreateToolBarButton(\"清空\", () => Epl_清空编辑区())", generated);
        Assert.Contains("item.Click += (_, _) => onClick()", generated);
        Assert.Contains("button.Click += (_, _) => onClick()", generated);
    }
}
