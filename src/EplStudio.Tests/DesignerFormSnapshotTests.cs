using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public class DesignerFormSnapshotTests
{
    [Fact]
    public void Restore_恢复所有窗体属性和控件但保留窗体身份()
    {
        var expected = new FormDefinition
        {
            Name = "MainForm",
            Title = "快照标题",
            IconPath = "resources/Icons/app.ico",
            Width = 900,
            Height = 700,
            MinWidth = 400,
            MinHeight = 300,
            MaxWidth = 1200,
            MaxHeight = 1000,
            Left = 25,
            Top = 35,
            Background = "#FF112233",
            WindowStyle = "ToolWindow",
            ResizeMode = "CanResizeWithGrip",
            WindowState = "Maximized",
            Resizable = true,
            Topmost = true,
            ShowInTaskbar = false,
            WindowStartupLocation = "Manual",
            LoadedHandler = "加载",
            ActivatedHandler = "激活",
            DeactivatedHandler = "失活",
            ContentRenderedHandler = "显示完成",
            ClickHandler = "点击",
            ClosingHandler = "关闭前",
            ClosedHandler = "关闭后",
            SizeChangedHandler = "尺寸改变",
            LocationChangedHandler = "位置改变",
            StateChangedHandler = "状态改变",
            SizeToContentMode = "Manual",
            CanvasHorizontalScrollBarVisibility = "Hidden",
            CanvasVerticalScrollBarVisibility = "Visible",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Name = "按钮A", Type = "Button", Text = "确定", X = 42, Y = 58, Width = 130, Height = 44 }
            }
        };
        FormDefinition snapshot = DesignerFormSnapshot.Capture(expected);
        string expectedJson = JsonSerializer.Serialize(expected);
        expected.Title = "源对象后续修改";
        expected.Controls[0].Text = "源控件后续修改";
        var target = new FormDefinition { Name = "PersistentFormIdentity" };
        target.Controls.Add(new DesignerControlDefinition { Name = "旧控件" });
        FormDefinition expectedRestored = JsonSerializer.Deserialize<FormDefinition>(expectedJson)!;
        expectedRestored.Name = target.Name;

        DesignerFormSnapshot.Restore(target, snapshot);

        Assert.Equal(JsonSerializer.Serialize(expectedRestored), JsonSerializer.Serialize(target));
        Assert.NotSame(snapshot.Controls[0], target.Controls[0]);
    }
}
