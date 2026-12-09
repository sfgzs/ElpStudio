using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class CSharpDesignerWorkbenchTests
{
    [Fact]
    public void DesignerDrivenCase_UsesFormJsonAndCSharpCodeBehind()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ProgrammingFundamentalsCourse");
        string caseDirectory = Path.Combine(sampleDirectory, "CSharpDesignerWorkbench");
        EplProject project = ProjectManifestStore.Read(Path.Combine(caseDirectory, "project.json"));

        Assert.Equal("csharp", project.Language);
        Assert.Equal("window", project.OutputType);
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Contains("MainForm", project.FormNames);

        string formPath = Path.Combine(caseDirectory, "forms", "MainForm.json");
        Assert.True(File.Exists(formPath));
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(File.ReadAllText(formPath))!;
        Assert.Equal("MainForm", form.Name);
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.Name == "登记按钮" && control.ClickHandler == "登记工单");
        Assert.Contains(form.Controls, control => control.Type == "TextBox" && control.Name == "设备输入");
        Assert.Contains(form.Controls, control => control.Type == "StatusBar" && control.Name == "状态栏");

        string generated = DesignerFormCodeGenerator.Generate([form]);
        Assert.Contains("internal global::System.Windows.Controls.Button 登记按钮;", generated);
        Assert.Contains("internal global::System.Windows.Controls.TextBox 设备输入;", generated);
        Assert.Contains("this.登记按钮.Click += (_, _) => this.登记工单();", generated);

        string codeBehind = File.ReadAllText(Path.Combine(caseDirectory, "MainForm.cs"));
        Assert.Contains("public partial class MainForm", codeBehind);
        Assert.Contains("InitializeComponent();", codeBehind);
        Assert.Contains("private void 登记工单()", codeBehind);
        Assert.Contains("设备输入.Text.Trim()", codeBehind);
        // 窗口级事件用标准 WPF 方式在 code-behind 订阅，不得回退到 EPL 钩子方法。
        Assert.Contains("Loaded += (_, _) =>", codeBehind);
        Assert.DoesNotContain("MainForm_InitializeWindow()", codeBehind);

        string program = File.ReadAllText(Path.Combine(caseDirectory, "Program.cs"));
        Assert.Contains("new MainForm()", program);
        // WPF 窗口必须显式声明 [STAThread] 入口；顶层语句合成的 Main 会在运行时抛 STA 异常。
        Assert.Contains("[STAThread]", program);
        Assert.Contains("static void Main()", program);
        Assert.Contains("STA", program); // 入口注释说明原因，便于学员理解为何不能写顶层语句

        string readme = File.ReadAllText(Path.Combine(caseDirectory, "README.md"));
        Assert.Contains("partial", readme);
        Assert.Contains("MainForm.cs", readme);
        Assert.Contains("forms/MainForm.json", readme);
        Assert.Contains("CS1061", readme);
        Assert.Contains("窗口级事件", readme);

        string menu = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml"));
        Assert.Contains("CSharpDesignerWorkbench\\project.json", menu);
    }

    [Fact]
    public void AppSource_ProvidesStaWindowTemplateAndHostGuard()
    {
        string appSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml.cs"));
        // 新建 C# 窗口工程的默认模板必须自带 [STAThread]，否则用户一开始就会踩 STA 异常。
        Assert.Contains("CSharpWindowSampleSource", appSource);
        Assert.Contains("outputType.Equals(\"window\"", appSource);
        int templateStart = appSource.IndexOf("private const string CSharpWindowSampleSource", StringComparison.Ordinal);
        Assert.True(templateStart > 0);
        string template = appSource.Substring(templateStart,
            appSource.IndexOf("private const string WebProjectSampleSource", StringComparison.Ordinal) - templateStart);
        Assert.Contains("[STAThread]", template);
        Assert.Contains("static void Main()", template);

        string hostSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.CompilerHost", "Program.cs"));
        Assert.Contains("CSharpWindowEntryPointGuard.TryWrapWithStaThread", hostSource);
    }

    [Fact]
    public void AppAndHost_ConnectOnlyImplementedDesignerHandlers()
    {
        string appSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.App", "MainWindow.xaml.cs"));
        // 双击控件生成的必须是窗体 partial 类里的实例方法，而不是静态类空方法。
        Assert.Contains("BuildCSharpDesignerHandler", appSource);
        Assert.Contains("partial class {className}", appSource);
        Assert.Contains("private void {handlerName}()", appSource);
        Assert.Contains("已创建并自动连接 C# 事件方法", appSource);
        Assert.DoesNotContain("internal static class EplStudioDesignerHandlers_", appSource);
        // handler 名与生成器共用标识符规则，中文控件名不再变成一串下划线。
        Assert.Contains("DesignerFormCodeGenerator.Identifier(control.Name)", appSource);

        string hostSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EplStudio.CompilerHost", "Program.cs"));
        Assert.Contains("CollectDesignerFormMethods", hostSource);
        Assert.Contains("codeBehindMethods", hostSource);
        Assert.Contains("EPLDESIGN1", hostSource);
        Assert.Contains("missingHandlers", hostSource);
    }
}
