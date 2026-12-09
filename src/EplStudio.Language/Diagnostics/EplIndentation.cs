using EplStudio.Language.Lexer;

namespace EplStudio.Language.Diagnostics;

public sealed record EplIndentationResult(string InsertionText, int CaretOffset);

public static class EplIndentation
{
    public static EplIndentationResult CreateNewLineInsertion(string linePrefix, string lineSuffix, string newline, int indentSize)
    {
        ArgumentNullException.ThrowIfNull(linePrefix);
        ArgumentNullException.ThrowIfNull(lineSuffix);
        ArgumentException.ThrowIfNullOrEmpty(newline);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(indentSize);

        string indentation = linePrefix[..linePrefix.TakeWhile(char.IsWhiteSpace).Count()];
        string trimmedPrefix = linePrefix.TrimEnd();
        bool opensBlock = trimmedPrefix.EndsWith('{');
        string innerIndentation = opensBlock ? indentation + new string(' ', indentSize) : indentation;
        bool closingBraceFollows = lineSuffix.TrimStart().StartsWith('}');

        if (opensBlock && closingBraceFollows)
        {
            string insertion = newline + innerIndentation + newline + indentation;
            return new EplIndentationResult(insertion, newline.Length + innerIndentation.Length);
        }

        string newLineIndentation = opensBlock ? innerIndentation : indentation;
        string newLineInsertion = newline + newLineIndentation;
        return new EplIndentationResult(newLineInsertion, newLineInsertion.Length);
    }

    public static string? GetMatchingBraceIndentation(string sourceBeforeClosingBrace)
    {
        ArgumentNullException.ThrowIfNull(sourceBeforeClosingBrace);

        var openBraces = new Stack<Token>();
        var lexer = new EplStudio.Language.Lexer.Lexer(sourceBeforeClosingBrace);
        foreach (Token token in lexer.TokenizeRecovering())
        {
            if (token.Kind == TokenKind.LBrace)
                openBraces.Push(token);
            else if (token.Kind == TokenKind.RBrace && openBraces.Count > 0)
                openBraces.Pop();
        }

        if (openBraces.Count == 0)
            return null;

        Token openingBrace = openBraces.Peek();
        int lineStart = 0;
        for (int line = 1; line < openingBrace.Line; line++)
        {
            int newline = sourceBeforeClosingBrace.IndexOf('\n', lineStart);
            if (newline < 0) return null;
            lineStart = newline + 1;
        }

        int indentationEnd = lineStart;
        while (indentationEnd < sourceBeforeClosingBrace.Length &&
               sourceBeforeClosingBrace[indentationEnd] is ' ' or '\t')
            indentationEnd++;
        return sourceBeforeClosingBrace[lineStart..indentationEnd];
    }
}
