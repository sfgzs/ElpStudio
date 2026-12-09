using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class SourceLocationHelperTests
{
    [Fact]
    public void FindMatchingCodePagePath_ResolvesRelativePathAgainstProjectRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "epl-source-navigation", Guid.NewGuid().ToString("N"));
        string unsavedPath = Path.Combine(root, "forms", "Settings.e");

        string? match = SourceLocationHelper.FindMatchingCodePagePath(
            new[] { unsavedPath }, Path.Combine("forms", "Settings.e"), root);

        Assert.Equal(unsavedPath, match);
    }

    [Fact]
    public void FindMatchingCodePagePath_MatchesSavedAndUnsavedPagesCaseInsensitively()
    {
        string root = Path.Combine(Path.GetTempPath(), "epl-source-navigation", Guid.NewGuid().ToString("N"));
        string cachedPath = Path.Combine(root, "forms", "Settings.e");

        string? match = SourceLocationHelper.FindMatchingCodePagePath(
            new[] { cachedPath }, Path.Combine(root, "FORMS", "settings.E"), root);

        Assert.Equal(cachedPath, match);
    }

    [Theory]
    [InlineData(-5, -9, 3, 0, 1, 1)]
    [InlineData(9, 30, 3, 4, 3, 5)]
    [InlineData(2, 1, 3, 0, 2, 1)]
    public void ClampPosition_ClampsLineAndColumnToDocumentBounds(
        int requestedLine, int requestedColumn, int lineCount, int lineLength,
        int expectedLine, int expectedColumn)
    {
        (int line, int column) = SourceLocationHelper.ClampPosition(
            requestedLine, requestedColumn, lineCount, _ => lineLength);

        Assert.Equal(expectedLine, line);
        Assert.Equal(expectedColumn, column);
    }
}
