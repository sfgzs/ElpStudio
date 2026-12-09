namespace EplStudio.Language.Diagnostics;

public static class EplSyntaxAnalyzer
{
    public static IReadOnlyList<ParseException> Analyze(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var lexer = new EplStudio.Language.Lexer.Lexer(source);
        List<EplStudio.Language.Lexer.Token> tokens = lexer.TokenizeRecovering();
        var parser = new EplStudio.Language.Parser.Parser(tokens);
        parser.ParseProgramRecovering();

        return lexer.Diagnostics
            .Concat(parser.Diagnostics)
            .DistinctBy(diagnostic => (diagnostic.Line, diagnostic.Column, diagnostic.Message))
            .OrderBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Column)
            .ToArray();
    }
}
