namespace EplStudio.Language.Diagnostics;

public static class EplCodeFormatter
{
    public static string Format(string source, int indentationSize = 4)
    {
        ArgumentNullException.ThrowIfNull(source);
        indentationSize = Math.Clamp(indentationSize, 1, 16);

        var result = new System.Text.StringBuilder(source.Length);
        var state = new ScanState();
        int depth = 0;
        int lineStart = 0;

        while (lineStart < source.Length)
        {
            int lineEnd = lineStart;
            while (lineEnd < source.Length && source[lineEnd] is not ('\r' or '\n')) lineEnd++;

            int delimiterLength = lineEnd < source.Length
                ? source[lineEnd] == '\r' && lineEnd + 1 < source.Length && source[lineEnd + 1] == '\n' ? 2 : 1
                : 0;
            ReadOnlySpan<char> line = source.AsSpan(lineStart, lineEnd - lineStart);
            int firstContent = 0;
            while (firstContent < line.Length && char.IsWhiteSpace(line[firstContent])) firstContent++;

            var lookaheadState = new ScanState { InBlockComment = state.InBlockComment };
            int leadingClosers = CountLeadingClosingBraces(line, lookaheadState);
            int lineDepth = Math.Max(0, depth - leadingClosers);
            if (firstContent < line.Length) result.Append(' ', lineDepth * indentationSize);
            result.Append(line[firstContent..]);

            UpdateDepth(line, state, ref depth);

            if (delimiterLength > 0)
            {
                result.Append(source, lineEnd, delimiterLength);
                lineStart = lineEnd + delimiterLength;
            }
            else
            {
                lineStart = source.Length;
            }
        }

        return result.ToString();
    }

    private static int CountLeadingClosingBraces(ReadOnlySpan<char> line, ScanState state)
    {
        int count = 0;
        int index = 0;
        while (index < line.Length)
        {
            if (state.InBlockComment)
            {
                int close = line[index..].IndexOf("*/".AsSpan(), StringComparison.Ordinal);
                if (close < 0) return count;
                index += close + 2;
                state.InBlockComment = false;
                continue;
            }

            char current = line[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }
            if (current == '/' && index + 1 < line.Length && line[index + 1] == '*')
            {
                state.InBlockComment = true;
                index += 2;
                continue;
            }
            if (current == '/' && index + 1 < line.Length && line[index + 1] == '/') return count;
            if (current == '\'' && !IsCharacterLiteralStart(line, index)) return count;
            if (current != '}') return count;

            count++;
            index++;
        }

        return count;
    }

    private static void UpdateDepth(ReadOnlySpan<char> line, ScanState state, ref int depth)
    {
        int index = 0;
        while (index < line.Length)
        {
            if (state.InBlockComment)
            {
                int close = line[index..].IndexOf("*/".AsSpan(), StringComparison.Ordinal);
                if (close < 0) return;
                index += close + 2;
                state.InBlockComment = false;
                continue;
            }

            char current = line[index];
            if (current == '/' && index + 1 < line.Length)
            {
                if (line[index + 1] == '/') return;
                if (line[index + 1] == '*')
                {
                    state.InBlockComment = true;
                    index += 2;
                    continue;
                }
            }
            if (current == '\'' && !IsCharacterLiteralStart(line, index)) return;
            if (current == '"')
            {
                index = SkipQuotedLiteral(line, index, '"');
                continue;
            }
            if (current == '\'' && IsCharacterLiteralStart(line, index))
            {
                index = SkipQuotedLiteral(line, index, '\'');
                continue;
            }

            if (current == '{') depth++;
            else if (current == '}') depth = Math.Max(0, depth - 1);
            index++;
        }
    }

    private static int SkipQuotedLiteral(ReadOnlySpan<char> line, int start, char quote)
    {
        int index = start + 1;
        while (index < line.Length)
        {
            if (line[index] == '\\')
            {
                index = Math.Min(index + 2, line.Length);
                continue;
            }
            if (line[index++] == quote) break;
        }
        return index;
    }

    private static bool IsCharacterLiteralStart(ReadOnlySpan<char> line, int index)
    {
        int next = index + 1;
        if (next >= line.Length || line[next] is '\r' or '\n') return false;
        if (line[next] == '\\')
        {
            next++;
            if (next >= line.Length) return false;
            char escape = line[next++];
            if (escape == 'u') next += 4;
            else if (escape == 'U') next += 8;
            else if (escape == 'x')
            {
                int digits = 0;
                while (next < line.Length && digits < 4 && IsHexDigit(line[next]))
                {
                    next++;
                    digits++;
                }
                if (digits == 0) return false;
            }
        }
        else
        {
            if (line[next] is '\'' or '\\') return false;
            next++;
        }

        return next < line.Length && line[next] == '\'';
    }

    private static bool IsHexDigit(char value) =>
        value is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    private sealed class ScanState
    {
        public bool InBlockComment { get; set; }
    }
}
