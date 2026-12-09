using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public class DesignerUndoHistoryTests
{
    [Fact]
    public void 属性编辑_支持撤销重做并可保存重开()
    {
        var history = new DesignerUndoHistory();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Title = "原始标题",
            Background = "#FFFFFFFF",
            IconPath = "resources/Icons/original.ico",
            Controls = { new DesignerControlDefinition { Name = "提交按钮", Text = "提交", Width = 100 } }
        };
        string before = Capture(form);

        form.Title = "新标题";
        form.Background = "#FF112233";
        form.IconPath = "resources/Icons/updated.ico";
        form.Controls[0].Width = 160;
        string after = Capture(form);
        history.Commit(form, before, after);

        Assert.True(history.CanUndo(form));
        string undo = Assert.IsType<string>(history.Undo(form, Capture(form)));
        DesignerFormSnapshot.Restore(form, RestoreSnapshot(undo));
        Assert.Equal(before, Capture(form));
        Assert.True(history.CanRedo(form));

        string redo = Assert.IsType<string>(history.Redo(form, Capture(form)));
        DesignerFormSnapshot.Restore(form, RestoreSnapshot(redo));
        Assert.Equal(after, Capture(form));
        Assert.False(history.CanRedo(form));

        FormDefinition reopened = JsonSerializer.Deserialize<FormDefinition>(JsonSerializer.Serialize(form))!;
        Assert.Equal(after, Capture(reopened));
    }

    [Fact]
    public void 切换窗体_保留各自撤销重做历史()
    {
        var history = new DesignerUndoHistory();
        var firstForm = new FormDefinition { Name = "MainForm", Title = "主窗体原值" };
        var secondForm = new FormDefinition { Name = "SettingsForm", Title = "设置窗体原值" };
        string firstBefore = Capture(firstForm);
        firstForm.Title = "主窗体新值";
        history.Commit(firstForm, firstBefore, Capture(firstForm));
        string secondBefore = Capture(secondForm);
        secondForm.Title = "设置窗体新值";
        history.Commit(secondForm, secondBefore, Capture(secondForm));

        string secondUndo = Assert.IsType<string>(history.Undo(secondForm, Capture(secondForm)));
        DesignerFormSnapshot.Restore(secondForm, RestoreSnapshot(secondUndo));
        Assert.Equal("设置窗体原值", secondForm.Title);
        Assert.True(history.CanUndo(firstForm));

        string firstUndo = Assert.IsType<string>(history.Undo(firstForm, Capture(firstForm)));
        DesignerFormSnapshot.Restore(firstForm, RestoreSnapshot(firstUndo));
        Assert.Equal("主窗体原值", firstForm.Title);

        Assert.True(history.CanRedo(firstForm));
        Assert.True(history.CanRedo(secondForm));
    }

    private static string Capture(FormDefinition form) => JsonSerializer.Serialize(form);

    private static FormDefinition RestoreSnapshot(string snapshot) =>
        JsonSerializer.Deserialize<FormDefinition>(snapshot)
        ?? throw new InvalidOperationException("测试快照无效。");
}
