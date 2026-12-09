using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace EplStudio.App;

internal sealed class BlockGuideRenderer : IBackgroundRenderer
{
    private const int MaxBlankLineLookaround = 200;
    private readonly TextDocument _document;
    private readonly TextView _textView;
    private bool _isEnabled = true;
    private int _indentationSize;

    public BlockGuideRenderer(TextDocument document, TextView textView, int indentationSize)
    {
        _document = document;
        _textView = textView;
        _indentationSize = Math.Max(1, indentationSize);
        _document.TextChanged += Document_TextChanged;
    }

    public int IndentationSize
    {
        get => _indentationSize;
        set
        {
            int normalized = Math.Max(1, value);
            if (_indentationSize == normalized) return;
            _indentationSize = normalized;
            _textView.InvalidateLayer(Layer);
        }
    }

    public KnownLayer Layer => KnownLayer.Background;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
                return;
            _isEnabled = value;
            _textView.InvalidateLayer(Layer);
        }
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!IsEnabled || !ReferenceEquals(textView, _textView) || !textView.VisualLinesValid || textView.VisualLines.Count == 0)
            return;

        DrawIndentationGuides(textView, drawingContext);
    }

    // Adapted from BetterNotepad's MIT-licensed AvalonEdit IndentGuideRenderer; see ThirdPartyLicenses.
    private void DrawIndentationGuides(TextView textView, DrawingContext drawingContext)
    {
        int size = Math.Max(1, _indentationSize);
        double unit = textView.WideSpaceWidth * size;
        if (unit < 3) return;

        double pixelSize = 1 / VisualTreeHelper.GetDpi(textView).DpiScaleX;
        var geometry = new StreamGeometry();
        bool hasGuides = false;
        using (StreamGeometryContext context = geometry.Open())
        {
            foreach (VisualLine visualLine in textView.VisualLines)
            {
                DocumentLine line = visualLine.FirstDocumentLine;
                int columns = GetIndentationColumns(line, size);
                if (columns < 0)
                    columns = Math.Min(FindNearbyIndentation(line, size, -1), FindNearbyIndentation(line, size, 1));
                if (columns <= 0) continue;

                double top = visualLine.VisualTop - textView.VerticalOffset;
                double bottom = top + visualLine.Height;
                for (int level = 0; level * size < columns; level++)
                {
                    double x = level * unit - textView.HorizontalOffset;
                    if (x < -1) continue;
                    x = Math.Floor(x / pixelSize) * pixelSize + pixelSize / 2;
                    context.BeginFigure(new Point(x, top), isFilled: false, isClosed: false);
                    context.LineTo(new Point(x, bottom), isStroked: true, isSmoothJoin: false);
                    hasGuides = true;
                }
            }
        }

        if (!hasGuides) return;
        geometry.Freeze();
        var brush = new SolidColorBrush(Color.FromArgb(110, 90, 110, 135));
        brush.Freeze();
        var pen = new Pen(brush, pixelSize);
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private int GetIndentationColumns(DocumentLine line, int tabSize)
    {
        int columns = 0;
        for (int offset = line.Offset; offset < line.EndOffset; offset++)
        {
            char character = _document.GetCharAt(offset);
            if (character == ' ')
                columns++;
            else if (character == '\t')
                columns += tabSize - columns % tabSize;
            else
                return columns;
        }
        return -1;
    }

    private int FindNearbyIndentation(DocumentLine line, int tabSize, int direction)
    {
        DocumentLine? nearby = direction < 0 ? line.PreviousLine : line.NextLine;
        for (int count = 0; nearby is not null && count < MaxBlankLineLookaround; count++, nearby = direction < 0 ? nearby.PreviousLine : nearby.NextLine)
        {
            int columns = GetIndentationColumns(nearby, tabSize);
            if (columns >= 0) return columns;
        }
        return 0;
    }

    private void Document_TextChanged(object? sender, EventArgs e) => _textView.InvalidateLayer(Layer);
}
