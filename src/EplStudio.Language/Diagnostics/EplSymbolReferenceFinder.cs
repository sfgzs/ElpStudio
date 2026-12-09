using EplStudio.Language.Lexer;

namespace EplStudio.Language.Diagnostics;

public sealed record EplSymbolReference(string FilePath, int Line, int Column, string LineText, bool IsDeclaration);

public static class EplSymbolReferenceFinder
{
    public static IReadOnlyList<EplSymbolReference> FindReferences(IEnumerable<KeyValuePair<string, string>> sources, string symbol)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

        var references = new List<EplSymbolReference>();
        foreach ((string filePath, string source) in sources)
        {
            var lexer = new EplStudio.Language.Lexer.Lexer(source);
            foreach (Token token in lexer.TokenizeRecovering())
            {
                if (token.Kind != TokenKind.Identifier || !string.Equals(token.Text, symbol, StringComparison.Ordinal))
                    continue;

                string lineText = GetLineText(source, token.Line);
                bool isDeclaration = System.Text.RegularExpressions.Regex.IsMatch(
                    lineText,
                    $@"^\s*子程序\s+{System.Text.RegularExpressions.Regex.Escape(symbol)}\s*\(",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                references.Add(new EplSymbolReference(filePath, token.Line, token.Col, lineText.Trim(), isDeclaration));
            }
        }

        return references
            .OrderBy(reference => reference.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(reference => reference.Line)
            .ThenBy(reference => reference.Column)
            .ToArray();
    }

    private static string GetLineText(string source, int lineNumber)
    {
        int lineStart = 0;
        for (int line = 1; line < lineNumber; line++)
        {
            int newline = source.IndexOf('\n', lineStart);
            if (newline < 0)
                return string.Empty;
            lineStart = newline + 1;
        }

        int lineEnd = source.IndexOf('\n', lineStart);
        if (lineEnd < 0)
            lineEnd = source.Length;
        if (lineEnd > lineStart && source[lineEnd - 1] == '\r')
            lineEnd--;
        return source[lineStart..lineEnd];
    }
}
