using System.Text.Json;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

internal static class DesignerFormSnapshot
{
    public static FormDefinition Capture(FormDefinition form) =>
        JsonSerializer.Deserialize<FormDefinition>(JsonSerializer.Serialize(form))
        ?? throw new InvalidOperationException("无法创建窗体设计器属性快照。");

    public static void Restore(FormDefinition target, FormDefinition snapshot)
    {
        target.Title = snapshot.Title;
        target.IconPath = snapshot.IconPath;
        target.Width = snapshot.Width;
        target.Height = snapshot.Height;
        target.MinWidth = snapshot.MinWidth;
        target.MinHeight = snapshot.MinHeight;
        target.MaxWidth = snapshot.MaxWidth;
        target.MaxHeight = snapshot.MaxHeight;
        target.Left = snapshot.Left;
        target.Top = snapshot.Top;
        target.Background = snapshot.Background;
        target.WindowStyle = snapshot.WindowStyle;
        target.ResizeMode = snapshot.ResizeMode;
        target.WindowState = snapshot.WindowState;
        target.Resizable = snapshot.Resizable;
        target.Topmost = snapshot.Topmost;
        target.ShowInTaskbar = snapshot.ShowInTaskbar;
        target.WindowStartupLocation = snapshot.WindowStartupLocation;
        target.LoadedHandler = snapshot.LoadedHandler;
        target.ActivatedHandler = snapshot.ActivatedHandler;
        target.DeactivatedHandler = snapshot.DeactivatedHandler;
        target.ContentRenderedHandler = snapshot.ContentRenderedHandler;
        target.ClickHandler = snapshot.ClickHandler;
        target.ClosingHandler = snapshot.ClosingHandler;
        target.ClosedHandler = snapshot.ClosedHandler;
        target.SizeChangedHandler = snapshot.SizeChangedHandler;
        target.LocationChangedHandler = snapshot.LocationChangedHandler;
        target.StateChangedHandler = snapshot.StateChangedHandler;
        target.SizeToContentMode = snapshot.SizeToContentMode;
        target.CanvasHorizontalScrollBarVisibility = snapshot.CanvasHorizontalScrollBarVisibility;
        target.CanvasVerticalScrollBarVisibility = snapshot.CanvasVerticalScrollBarVisibility;
        target.Controls = JsonSerializer.Deserialize<List<DesignerControlDefinition>>(JsonSerializer.Serialize(snapshot.Controls))
            ?? throw new InvalidOperationException("无法恢复窗体设计器控件快照。");
    }
}
