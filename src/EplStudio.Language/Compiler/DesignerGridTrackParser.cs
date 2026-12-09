using System.Globalization;

namespace EplStudio.Language.Compiler;

public enum DesignerGridTrackUnit
{
    Auto,
    Pixel,
    Star,
}

public readonly record struct DesignerGridTrack(double Value, DesignerGridTrackUnit Unit);

public static class DesignerGridTrackParser
{
    public static IReadOnlyList<DesignerGridTrack> Parse(string? definitions)
    {
        if (string.IsNullOrWhiteSpace(definitions)) return Array.Empty<DesignerGridTrack>();
        string[] values = definitions.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (values.Length > 100) throw new FormatException("Grid 行或列定义最多支持 100 项。");

        var tracks = new List<DesignerGridTrack>(values.Length);
        foreach (string value in values)
        {
            if (value.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            {
                tracks.Add(new DesignerGridTrack(0, DesignerGridTrackUnit.Auto));
                continue;
            }
            if (value == "*")
            {
                tracks.Add(new DesignerGridTrack(1, DesignerGridTrackUnit.Star));
                continue;
            }
            if (value.EndsWith('*'))
            {
                if (!double.TryParse(value[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double weight) ||
                    !double.IsFinite(weight) || weight <= 0 || weight > 100000)
                    throw new FormatException($"无效的 Grid 星号权重“{value}”。");
                tracks.Add(new DesignerGridTrack(weight, DesignerGridTrackUnit.Star));
                continue;
            }
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pixels) ||
                !double.IsFinite(pixels) || pixels < 0 || pixels > 100000)
                throw new FormatException($"无效的 Grid 像素长度“{value}”。");
            tracks.Add(new DesignerGridTrack(pixels, DesignerGridTrackUnit.Pixel));
        }
        return tracks;
    }
}
