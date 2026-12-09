using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplIndentationTests
{
    [Fact]
    public void CreateNewLineInsertion_IncreasesIndentAfterOpeningBrace()
    {
        EplIndentationResult result = EplIndentation.CreateNewLineInsertion("    如果 (真) {", "", "\n", 4);

        Assert.Equal("\n        ", result.InsertionText);
        Assert.Equal(result.InsertionText.Length, result.CaretOffset);
    }

    [Fact]
    public void CreateNewLineInsertion_SplitsEmptyBracePairAndKeepsCaretInside()
    {
        EplIndentationResult result = EplIndentation.CreateNewLineInsertion("    子程序 测试() {", "}", "\r\n", 4);

        Assert.Equal("\r\n        \r\n    ", result.InsertionText);
        Assert.Equal(10, result.CaretOffset);
    }

    [Fact]
    public void CreateNewLineInsertion_PreservesExistingIndentation()
    {
        EplIndentationResult result = EplIndentation.CreateNewLineInsertion("        输出(1);", "", "\n", 4);

        Assert.Equal("\n        ", result.InsertionText);
        Assert.Equal(9, result.CaretOffset);
    }

    [Fact]
    public void GetMatchingBraceIndentation_UsesNearestUnmatchedOpeningBrace()
    {
        const string source = "子程序 测试() {\n    如果 (真) {\n        ";

        Assert.Equal("    ", EplIndentation.GetMatchingBraceIndentation(source));
    }

    [Fact]
    public void GetMatchingBraceIndentation_IgnoresStringsAndComments()
    {
        const string source = "子程序 测试() {\n    输出(\"{\");\n    // }\n    ";

        Assert.Equal(string.Empty, EplIndentation.GetMatchingBraceIndentation(source));
    }

    [Fact]
    public void GetMatchingBraceIndentation_ReturnsNullWithoutUnmatchedOpeningBrace()
    {
        Assert.Null(EplIndentation.GetMatchingBraceIndentation("输出(1);\n    "));
    }
}
