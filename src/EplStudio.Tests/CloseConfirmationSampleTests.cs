using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class CloseConfirmationSampleTests
{
    [Fact]
    public void CloseConfirmationSampleCancelsClosingWhenUserDeclines()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "CloseConfirmationDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("1.0.1", project.Version);
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Name == "使用说明" && control.Text.Contains("选择“否”", StringComparison.Ordinal));
        Assert.Contains(form.Controls, control => control.Name == "尝试关闭按钮" && control.ClickHandler == "尝试关闭");
        Assert.Contains(form.Controls, control => control.Name == "关闭状态" && control.Text.Contains("选择“否”", StringComparison.Ordinal));

        ProgramNode entry = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(entry, form).CSharp;

        Assert.Contains("Epl_CloseForm(\"MainForm\")", generated);
        Assert.Contains("Epl_SetControlText(\"关闭状态\", \"关闭已取消：窗口仍在运行，可以继续操作。\")", generated);
        Assert.Contains("Epl_CloseConfirmation(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty", generated);
        Assert.Contains("MessageBox.Show(message, window.Title, MessageBoxButton.YesNo, MessageBoxImage.Question)", generated);
        Assert.Contains("!= MessageBoxResult.Yes) { e.Cancel = true; return; }", generated);
        Assert.Contains("if (EplExitRequested || e.Cancel) return;", generated);
        int cancelDeclinedClose = generated.IndexOf("!= MessageBoxResult.Yes) { e.Cancel = true; return; }", StringComparison.Ordinal);
        int hideToTrayAfterConfirmation = generated.IndexOf("if (EplCloseToTrayForms.Contains(name)) { e.Cancel = true; window.Hide(); }", StringComparison.Ordinal);
        Assert.True(cancelDeclinedClose >= 0 && hideToTrayAfterConfirmation > cancelDeclinedClose);
    }
}
