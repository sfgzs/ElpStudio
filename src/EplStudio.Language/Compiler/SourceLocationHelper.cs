namespace EplStudio.Language.Compiler;

public static class SourceLocationHelper
{
    public static string NormalizePath(string path, string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));
    }

    public static string? FindMatchingCodePagePath(IEnumerable<string> codePagePaths, string requestedPath, string baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(codePagePaths);
        string normalizedRequestedPath = NormalizePath(requestedPath, baseDirectory);
        return codePagePaths.FirstOrDefault(path =>
            string.Equals(NormalizePath(path, baseDirectory), normalizedRequestedPath, StringComparison.OrdinalIgnoreCase));
    }

    public static (int Line, int Column) ClampPosition(int requestedLine, int requestedColumn, int lineCount, Func<int, int> getLineLength)
    {
        ArgumentNullException.ThrowIfNull(getLineLength);
        if (lineCount <= 0) return (0, 0);

        int line = Math.Clamp(requestedLine, 1, lineCount);
        int column = Math.Clamp(requestedColumn, 1, Math.Max(0, getLineLength(line)) + 1);
        return (line, column);
    }
}
