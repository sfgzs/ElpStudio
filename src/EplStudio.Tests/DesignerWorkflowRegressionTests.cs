using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class DesignerWorkflowRegressionTests
{
    [Fact]
    public void NestedBindingAndGroupFields_SurviveSnapshotAndReopen()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "容器", Type = "StackPanel", Width = 300, Height = 200 },
                new()
                {
                    Name = "编辑框",
                    Type = "TextBox",
                    ParentName = "容器",
                    GroupName = "组1",
                    X = 12,
                    Y = 12,
                },
                new()
                {
                    Name = "按钮",
                    Type = "Button",
                    ParentName = "容器",
                    GroupName = "组1",
                    BindingSource = "编辑框",
                    BindingProperty = "Text",
                    BindingMode = "OneWay",
                    CustomEventName = "GotFocus",
                    CustomEventHandler = "处理",
                },
            },
        };

        string saved = JsonSerializer.Serialize(form);
        FormDefinition reopened = JsonSerializer.Deserialize<FormDefinition>(saved)!;

        Assert.Equal("容器", reopened.Controls[1].ParentName);
        Assert.Equal("组1", reopened.Controls[2].GroupName);
        Assert.Equal("编辑框", reopened.Controls[2].BindingSource);
        Assert.Equal("Text", reopened.Controls[2].BindingProperty);
        Assert.Equal("GotFocus", reopened.Controls[2].CustomEventName);
    }

    [Fact]
    public void BindingCycle_IsRejectedByTranspiler()
    {
        var program = new Parser(new Lexer("子程序 处理() { }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "控件A", Type = "TextBox", BindingSource = "控件B", BindingProperty = "Text" },
                new() { Name = "控件B", Type = "TextBox", BindingSource = "控件A", BindingProperty = "Text" },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("循环来源", error.Message);
    }

    [Fact]
    public void GroupName_SurvivesUndoSnapshotAndReopen()
    {
        var history = new DesignerUndoHistory();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "按钮A", Type = "Button", GroupName = "主操作" },
                new() { Name = "按钮B", Type = "Button", GroupName = "主操作" },
            },
        };
        string before = Capture(form);
        form.Controls[0].GroupName = "";
        history.Commit(form, before, Capture(form));

        string undo = Assert.IsType<string>(history.Undo(form, Capture(form)));
        DesignerFormSnapshot.Restore(form, JsonSerializer.Deserialize<DesignerUndoState>(undo)!.Form);

        Assert.Equal("主操作", form.Controls[0].GroupName);
        Assert.Equal("主操作", form.Controls[1].GroupName);
    }

    [Fact]
    public void NestedControl_CanBeUndoneAndRedone()
    {
        var history = new DesignerUndoHistory();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "容器", Type = "Grid" },
                new() { Name = "按钮", Type = "Button", ParentName = "容器" },
            },
        };
        string before = Capture(form);

        form.Controls[1].ParentName = "";
        form.Controls[1].X = 80;
        history.Commit(form, before, Capture(form));

        string undo = Assert.IsType<string>(history.Undo(form, Capture(form)));
        DesignerFormSnapshot.Restore(form, JsonSerializer.Deserialize<DesignerUndoState>(undo)!.Form);
        Assert.Equal("容器", form.Controls[1].ParentName);

        string redo = Assert.IsType<string>(history.Redo(form, Capture(form)));
        DesignerFormSnapshot.Restore(form, JsonSerializer.Deserialize<DesignerUndoState>(redo)!.Form);
        Assert.Empty(form.Controls[1].ParentName);
        Assert.Equal(80, form.Controls[1].X);
    }

    [Fact]
    public void NestedBindingAndCustomEvent_TranspileToGeneratedCSharp()
    {
        var program = new Parser(new Lexer("子程序 处理() { }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "容器", Type = "StackPanel", Width = 300, Height = 200 },
                new()
                {
                    Name = "文本框",
                    Type = "TextBox",
                    Text = "初始值",
                },
                new()
                {
                    Name = "状态文本",
                    Type = "TextBlock",
                    ParentName = "容器",
                    BindingSource = "文本框",
                    BindingProperty = "Text",
                    BindingMode = "OneWay",
                    CustomEventName = "GotFocus",
                    CustomEventHandler = "处理",
                },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_MountNestedControl", generated);
        Assert.Contains("Epl_BindControl", generated);
        Assert.Contains(".GotFocus += (_, _) => Epl_处理();", generated);
    }

    private static string Capture(FormDefinition form) =>
        JsonSerializer.Serialize(new DesignerUndoState(form, Array.Empty<string>(), null));

    private sealed class DesignerUndoState
    {
        public DesignerUndoState() { }

        public DesignerUndoState(FormDefinition form, string[] selectedNames, string? primaryName)
        {
            Form = form;
        }

        public FormDefinition Form { get; set; } = new();
    }
}
