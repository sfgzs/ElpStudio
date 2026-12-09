using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace EplStudio.App;

public sealed class BreakpointMargin(
    Func<int, bool> hasBreakpoint,
    Action<int> toggleBreakpoint,
    Func<int, bool>? isExecutionLine = null) : AbstractMargin
{
    private const double MarginWidth = 16;

    public BreakpointMargin() : this(_ => false, _ => { }) { }

    private readonly Func<int, bool> _hasBreakpoint = hasBreakpoint;
    private readonly Action<int> _toggleBreakpoint = toggleBreakpoint;
    private readonly Func<int, bool> _isExecutionLine = isExecutionLine ?? (_ => false);

    protected override Size MeasureOverride(Size availableSize) => new(MarginWidth, 0);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (TextView is not { VisualLinesValid: true } textView) return;

        foreach (VisualLine line in textView.VisualLines)
        {
            int lineNumber = line.FirstDocumentLine.LineNumber;
            bool isExecutionLine = _isExecutionLine(lineNumber);
            bool hasBreakpoint = _hasBreakpoint(lineNumber);
            if (!isExecutionLine && !hasBreakpoint) continue;

            double y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.TextTop)
                - textView.VerticalOffset + 7;
            if (isExecutionLine)
            {
                var arrow = new StreamGeometry();
                using (StreamGeometryContext context = arrow.Open())
                {
                    context.BeginFigure(new Point(2, y - 5), isFilled: true, isClosed: true);
                    context.LineTo(new Point(9, y), isStroked: true, isSmoothJoin: false);
                    context.LineTo(new Point(2, y + 5), isStroked: true, isSmoothJoin: false);
                }
                arrow.Freeze();
                drawingContext.DrawGeometry(Brushes.DarkOrange, null, arrow);
            }
            if (hasBreakpoint)
                drawingContext.DrawEllipse(Brushes.Crimson, null, new Point(isExecutionLine ? 12 : MarginWidth / 2, y), 4, 4);
        }
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView is not null) oldTextView.VisualLinesChanged -= TextView_VisualLinesChanged;
        base.OnTextViewChanged(oldTextView, newTextView);
        if (newTextView is not null) newTextView.VisualLinesChanged += TextView_VisualLinesChanged;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (TextView is not { VisualLinesValid: true } textView) return;

        Point position = e.GetPosition(textView);
        position.Y = Math.Clamp(position.Y, 0, textView.ActualHeight) + textView.VerticalOffset;
        VisualLine? line = textView.GetVisualLineFromVisualTop(position.Y);
        if (line is null) return;

        _toggleBreakpoint(line.FirstDocumentLine.LineNumber);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters) =>
        new PointHitTestResult(this, hitTestParameters.HitPoint);

    private void TextView_VisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();
}
