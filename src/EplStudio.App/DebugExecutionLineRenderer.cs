using System.IO;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Rendering;

namespace EplStudio.App;

internal sealed class DebugExecutionLineRenderer(
    TextView textView,
    Func<DebugLocation?> getLocation,
    Func<string?> getActiveFilePath) : IBackgroundRenderer
{
    public KnownLayer Layer => KnownLayer.Background;

    public void Refresh() => textView.InvalidateLayer(Layer);

    public void Draw(TextView view, DrawingContext drawingContext)
    {
        DebugLocation? location = getLocation();
        string? activeFilePath = getActiveFilePath();
        if (!ReferenceEquals(view, textView) || location is null || string.IsNullOrWhiteSpace(activeFilePath) ||
            !AreSamePath(location.FilePath, activeFilePath) || !view.VisualLinesValid)
            return;

        VisualLine? visualLine = view.GetVisualLine(location.Line);
        if (visualLine is null) return;

        double top = visualLine.VisualTop - view.VerticalOffset;
        var fill = new SolidColorBrush(Color.FromArgb(72, 255, 190, 0));
        fill.Freeze();
        var outline = new SolidColorBrush(Color.FromArgb(220, 230, 145, 0));
        outline.Freeze();
        var pen = new Pen(outline, 1.5);
        pen.Freeze();
        drawingContext.DrawRectangle(fill, pen, new Rect(0, top, view.ActualWidth, visualLine.Height));
    }

    private static bool AreSamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
}
