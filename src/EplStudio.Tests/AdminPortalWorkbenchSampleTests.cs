using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class AdminPortalWorkbenchSampleTests
{
    [Fact]
    public void SampleLoadsAndTranspilesItsSqliteWorkflow()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "AdminPortalWorkbench");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("1.7.0", project.Version);
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("AdminPortalWorkbenchData", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Equal(1000, form.Width);
        Assert.Equal(700, form.Height);
        DesignerControlDefinition statusBar = Assert.Single(form.Controls, control => control.Name == "状态栏");
        Assert.Equal("#FF26394B", statusBar.Background);
        Assert.Equal("#FFFFFFFF", statusBar.Foreground);
        int statusBarIndex = form.Controls.Where(control => string.IsNullOrEmpty(control.ParentName))
            .TakeWhile(control => control.Name != statusBar.Name)
            .Count();
        Assert.All(form.Controls.Where(control => string.IsNullOrEmpty(control.ParentName) && control.Type != "FileManager"), control =>
        {
            Assert.True(control.X >= 0 && control.Y >= 0, $"Control {control.Name} must stay inside the form origin.");
            Assert.True(control.X + control.Width <= form.Width, $"Control {control.Name} exceeds the form width.");
            Assert.True(control.Y + control.Height <= form.Height, $"Control {control.Name} exceeds the form height.");
        });
        Assert.Equal(4, Assert.Single(form.Controls, control => control.Type == "TabControl").Items.Split(';').Length);
        Assert.Equal(form.Controls.Count, form.Controls.Select(control => control.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "员工台账");
        Assert.Contains(form.Controls, control => control.Type == "DataGrid" && control.Name == "审计台账");
        Assert.Contains(form.Controls, control => control.Type == "TreeView" && control.Name == "组织树");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "显示人员");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "新增员工");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "切换员工状态");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "筛选员工");

        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.StartsWith("引用 main;", formSource.TrimStart());
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine + formSource;
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new Border", generated);
        Assert.Contains("eplControl0.Fill = (Brush)new BrushConverter().ConvertFromString(\"#FF287FA8\")!;", generated);
        Assert.Contains("eplControl0.StrokeThickness = 0;", generated);
        Assert.Contains("eplControl3.Fill = (Brush)new BrushConverter().ConvertFromString(\"#FF26394B\")!;", generated);
        Assert.Contains("eplControl3.StrokeThickness = 0;", generated);
        Assert.Contains("Epl_SetWizardMode(\"管理页面\", Convert.ToBoolean(true", generated);
        Assert.Contains("SqliteDataSource.CreateDatabase(", generated);
        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("Epl_SetControlProperty(\"概览导航\", \"Background\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"人员导航\", \"Background\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"组织导航\", \"Background\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"审计导航\", \"Background\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"组织导航\", \"Foreground\",", generated);
        Assert.Contains("case \"Background\" when control is Control controlElement:", generated);
        Assert.Contains($"eplControl{statusBarIndex}.Background = (Brush)new BrushConverter().ConvertFromString(\"#FF26394B\")!;", generated);
        Assert.Contains($"eplControl{statusBarIndex}.Foreground = (Brush)new BrushConverter().ConvertFromString(\"#FFFFFFFF\")!;", generated);
        Assert.Contains("EmployeeNo TEXT NOT NULL UNIQUE", generated);
        Assert.Contains("IX_Employees_Department_Status", generated);
        Assert.Contains("WHERE EmployeeNo = $p0", generated);
        Assert.Contains("demo-operator", generated);
        Assert.DoesNotContain("String.Format", generated);
    }
}
