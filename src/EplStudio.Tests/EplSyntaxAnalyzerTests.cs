using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplSyntaxAnalyzerTests
{
    [Fact]
    public void Analyze_ReturnsLexerAndParserDiagnosticsInSourceOrder()
    {
        IReadOnlyList<ParseException> diagnostics = EplSyntaxAnalyzer.Analyze("输出(@);\n输出(1)\n输出(2);");

        Assert.Equal(2, diagnostics.Count);
        Assert.Equal(new[] { 1, 3 }, diagnostics.Select(diagnostic => diagnostic.Line));
        Assert.Contains("无法识别", diagnostics[0].Message);
        Assert.Contains("分号", diagnostics[1].Message);
    }

    [Fact]
    public void Analyze_ValidSourceHasNoDiagnostics()
    {
        IReadOnlyList<ParseException> diagnostics = EplSyntaxAnalyzer.Analyze("如果 (真) { 输出(\"ok\"); } 否则 { 输出(\"no\"); }");

        Assert.Empty(diagnostics);
    }
}
