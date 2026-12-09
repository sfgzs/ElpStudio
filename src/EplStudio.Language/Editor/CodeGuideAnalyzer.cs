namespace EplStudio.Language.Editor;

public sealed record CodeBlockGuideSpan(
    int OpenLine,
    int EndLine,
    int GuideVisualColumn,
    int Level,
    int OpenBraceVisualColumn,
    bool HasClosingBrace,
    int ClosingBraceVisualColumn);

public sealed record CodeGuideAnalysis(
    IReadOnlyList<int> IndentationLevels,
    IReadOnlyList<CodeBlockGuideSpan> Blocks);

public static class CodeGuideAnalyzer
{
    public static CodeBlockGuideSpan? FindInnermostBlockAt(CodeGuideAnalysis analysis, int lineNumber, int visualColumn)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        CodeBlockGuideSpan? activeSpan = null;
        foreach (CodeBlockGuideSpan span in analysis.Blocks)
        {
            if (lineNumber < span.OpenLine || lineNumber > span.EndLine) continue;
            if (lineNumber == span.OpenLine && visualColumn < span.OpenBraceVisualColumn) continue;
            if (span.HasClosingBrace && lineNumber == span.EndLine && visualColumn > span.ClosingBraceVisualColumn) continue;
            if (activeSpan is null || span.EndLine - span.OpenLine < activeSpan.EndLine - activeSpan.OpenLine)
                activeSpan = span;
        }
        return activeSpan;
    }

    public static CodeGuideAnalysis Analyze(string source, bool isEpl, int indentationSize)
    {
        ArgumentNullException.ThrowIfNull(source);
        int tabSize = Math.Max(1, indentationSize);
        List<int> lineStarts = GetLineStarts(source);
        var lineIndents = new int[lineStarts.Count];
        var lineHasContent = new bool[lineStarts.Count];

        for (int lineIndex = 0; lineIndex < lineStarts.Count; lineIndex++)
        {
            int lineEnd = lineIndex + 1 < lineStarts.Count ? lineStarts[lineIndex + 1] : source.Length;
            while (lineEnd > lineStarts[lineIndex] && source[lineEnd - 1] is '\r' or '\n') lineEnd--;
            int column = 0;
            for (int offset = lineStarts[lineIndex]; offset < lineEnd; offset++)
            {
                char character = source[offset];
                if (character == ' ')
                    column++;
                else if (character == '\t')
                    column += tabSize - column % tabSize;
                else
                {
                    lineHasContent[lineIndex] = true;
                    break;
                }
            }
            lineIndents[lineIndex] = column;
        }

        int[] indentationLevels = GetIndentationLevels(lineIndents, lineHasContent, tabSize);
        var openingBraces = new Stack<BraceOpening>();
        var spans = new List<CodeBlockGuideSpan>();
        int guideBlockDepth = 0;
        int lastCodeBraceLine = -1;
        int lastCodeBraceOffset = -1;
        bool inLineComment = false;
        bool inBlockComment = false;
        bool inString = false;
        bool inCharacter = false;
        bool verbatimString = false;
        int rawStringQuoteCount = 0;

        for (int i = 0; i < source.Length; i++)
        {
            char current = source[i];
            char next = i + 1 < source.Length ? source[i + 1] : '\0';

            if (inLineComment)
            {
                if (current is '\r' or '\n') inLineComment = false;
                else continue;
            }
            if (inBlockComment)
            {
                if (current == '*' && next == '/')
                {
                    inBlockComment = false;
                    i++;
                }
                continue;
            }
            if (inString)
            {
                if (rawStringQuoteCount > 0)
                {
                    if (current == '"' && CountQuotes(source, i) >= rawStringQuoteCount)
                    {
                        i += rawStringQuoteCount - 1;
                        inString = false;
                        rawStringQuoteCount = 0;
                    }
                    continue;
                }
                if (!verbatimString && current == '\\')
                {
                    i++;
                    continue;
                }
                if (current == '"' && (!verbatimString || next != '"'))
                    inString = false;
                else if (verbatimString && current == '"' && next == '"')
                    i++;
                continue;
            }
            if (inCharacter)
            {
                if (current == '\\') i++;
                else if (current == '\'') inCharacter = false;
                continue;
            }

            if (current == '/' && next == '/')
            {
                inLineComment = true;
                i++;
                continue;
            }
            if (current == '/' && next == '*')
            {
                inBlockComment = true;
                i++;
                continue;
            }
            if (current == '\'' && isEpl)
            {
                inLineComment = true;
                continue;
            }
            if (current == '"')
            {
                int quotes = CountQuotes(source, i);
                inString = true;
                if (quotes >= 3)
                {
                    rawStringQuoteCount = quotes;
                    i += quotes - 1;
                }
                else
                {
                    verbatimString = i > 0 && source[i - 1] == '@';
                }
                continue;
            }
            if (current == '\'')
            {
                inCharacter = true;
                continue;
            }

            if (current == '{')
            {
                int currentLine = GetLineNumber(lineStarts, i);
                int? previousBraceOnLine = lastCodeBraceLine == currentLine ? lastCodeBraceOffset : null;
                bool canStartControlBlock = previousBraceOnLine is null
                    || source[previousBraceOnLine.Value] == '}';
                bool isGuideBlock = canStartControlBlock
                    && IsGuideBlockOpening(source, i, isEpl, lineStarts, previousBraceOnLine);
                openingBraces.Push(new BraceOpening(i, guideBlockDepth, isGuideBlock));
                if (isGuideBlock) guideBlockDepth++;
                lastCodeBraceLine = currentLine;
                lastCodeBraceOffset = i;
            }
            else if (current == '}' && openingBraces.Count > 0)
            {
                BraceOpening opening = openingBraces.Pop();
                if (opening.IsGuideBlock)
                {
                    guideBlockDepth--;
                    AddBlockSpan(opening, i, source, lineStarts, lineIndents, lineHasContent, tabSize, spans);
                }
                lastCodeBraceLine = GetLineNumber(lineStarts, i);
                lastCodeBraceOffset = i;
            }
        }

        while (openingBraces.Count > 0)
        {
            BraceOpening opening = openingBraces.Pop();
            if (opening.IsGuideBlock)
                AddBlockSpan(opening, null, source, lineStarts, lineIndents, lineHasContent, tabSize, spans);
        }

        return new CodeGuideAnalysis(Array.AsReadOnly(indentationLevels), spans.AsReadOnly());
    }

    public static CodeGuideAnalysis AnalyzeXml(string source, int indentationSize)
    {
        ArgumentNullException.ThrowIfNull(source);
        int tabSize = Math.Max(1, indentationSize);
        List<int> lineStarts = GetLineStarts(source);
        var lineIndents = new int[lineStarts.Count];
        var lineHasContent = new bool[lineStarts.Count];

        for (int lineIndex = 0; lineIndex < lineStarts.Count; lineIndex++)
        {
            int lineEnd = lineIndex + 1 < lineStarts.Count ? lineStarts[lineIndex + 1] : source.Length;
            while (lineEnd > lineStarts[lineIndex] && source[lineEnd - 1] is '\r' or '\n') lineEnd--;
            int column = 0;
            for (int offset = lineStarts[lineIndex]; offset < lineEnd; offset++)
            {
                char character = source[offset];
                if (character == ' ')
                    column++;
                else if (character == '\t')
                    column += tabSize - column % tabSize;
                else
                {
                    lineHasContent[lineIndex] = true;
                    break;
                }
            }
            lineIndents[lineIndex] = column;
        }

        int[] indentationLevels = GetIndentationLevels(lineIndents, lineHasContent, tabSize);
        var openElements = new Stack<XmlOpening>();
        var spans = new List<CodeBlockGuideSpan>();
        for (int offset = 0; offset < source.Length; offset++)
        {
            if (source[offset] != '<' || offset + 1 >= source.Length) continue;

            if (source.AsSpan(offset).StartsWith("<!--", StringComparison.Ordinal))
            {
                int commentEnd = source.IndexOf("-->", offset + 4, StringComparison.Ordinal);
                if (commentEnd < 0) break;
                offset = commentEnd + 2;
                continue;
            }
            if (source.AsSpan(offset).StartsWith("<![CDATA[", StringComparison.Ordinal))
            {
                int cdataEnd = source.IndexOf("]]>", offset + 9, StringComparison.Ordinal);
                if (cdataEnd < 0) break;
                offset = cdataEnd + 2;
                continue;
            }
            if (source[offset + 1] is '!' or '?')
            {
                int markupEnd = FindXmlMarkupEnd(source, offset + 2, source[offset + 1] == '!');
                if (markupEnd < 0) break;
                offset = markupEnd;
                continue;
            }

            bool isClosing = source[offset + 1] == '/';
            int nameStart = offset + (isClosing ? 2 : 1);
            int nameEnd = nameStart;
            while (nameEnd < source.Length && IsXmlNameCharacter(source[nameEnd])) nameEnd++;
            if (nameEnd == nameStart || nameEnd < source.Length && !char.IsWhiteSpace(source[nameEnd]) && source[nameEnd] is not ('/' or '>'))
                continue;

            int tagEnd = FindXmlMarkupEnd(source, nameEnd, trackSubset: false);
            if (tagEnd < 0) break;
            string name = source[nameStart..nameEnd];
            if (isClosing)
            {
                XmlOpening[] pending = openElements.ToArray();
                int matchingIndex = Array.FindIndex(pending, opening => string.Equals(opening.Name, name, StringComparison.Ordinal));
                if (matchingIndex >= 0)
                {
                    for (int i = 0; i < matchingIndex; i++)
                        AddXmlSpan(openElements.Pop(), null, source, lineStarts, lineIndents, lineHasContent, tabSize, spans);
                    AddXmlSpan(openElements.Pop(), offset, source, lineStarts, lineIndents, lineHasContent, tabSize, spans);
                }
            }
            else
            {
                int previous = tagEnd - 1;
                while (previous > nameEnd && char.IsWhiteSpace(source[previous])) previous--;
                if (source[previous] != '/')
                    openElements.Push(new XmlOpening(name, offset, openElements.Count));
            }
            offset = tagEnd;
        }

        while (openElements.Count > 0)
            AddXmlSpan(openElements.Pop(), null, source, lineStarts, lineIndents, lineHasContent, tabSize, spans);

        return new CodeGuideAnalysis(Array.AsReadOnly(indentationLevels), spans.AsReadOnly());
    }

    private static void AddXmlSpan(
        XmlOpening opening,
        int? closingOffset,
        string source,
        IReadOnlyList<int> lineStarts,
        IReadOnlyList<int> lineIndents,
        IReadOnlyList<bool> lineHasContent,
        int indentationSize,
        ICollection<CodeBlockGuideSpan> spans)
    {
        int openLine = GetLineNumber(lineStarts, opening.Offset);
        int endLine = closingOffset.HasValue ? GetLineNumber(lineStarts, closingOffset.Value) : lineStarts.Count;
        if (endLine <= openLine) return;

        int openColumn = GetVisualColumn(source, lineStarts[openLine - 1], opening.Offset, indentationSize);
        int closingColumn = closingOffset.HasValue
            ? GetVisualColumn(source, lineStarts[endLine - 1], closingOffset.Value, indentationSize)
            : 0;
        int minimumInteriorIndent = int.MaxValue;
        int interiorEndExclusive = closingOffset.HasValue ? endLine - 1 : endLine;
        for (int lineIndex = openLine; lineIndex < interiorEndExclusive; lineIndex++)
        {
            if (lineHasContent[lineIndex])
                minimumInteriorIndent = Math.Min(minimumInteriorIndent, lineIndents[lineIndex]);
        }

        int openingIndent = lineIndents[openLine - 1];
        int guideColumn = minimumInteriorIndent > openingIndent
            ? minimumInteriorIndent
            : openingIndent + indentationSize;

        spans.Add(new CodeBlockGuideSpan(openLine, endLine, guideColumn, opening.Level, openColumn, closingOffset.HasValue, closingColumn));
    }

    private static int FindXmlMarkupEnd(string source, int start, bool trackSubset)
    {
        char quote = '\0';
        int subsetDepth = 0;
        for (int i = start; i < source.Length; i++)
        {
            char character = source[i];
            if (quote != '\0')
            {
                if (character == quote) quote = '\0';
                continue;
            }
            if (character is '\'' or '"')
            {
                quote = character;
                continue;
            }
            if (trackSubset && character == '[') subsetDepth++;
            else if (trackSubset && character == ']' && subsetDepth > 0) subsetDepth--;
            else if (character == '>' && subsetDepth == 0) return i;
        }
        return -1;
    }

    private static bool IsXmlNameCharacter(char character) =>
        char.IsLetterOrDigit(character) || character is ':' or '_' or '-' or '.';

    private static int[] GetIndentationLevels(int[] indents, bool[] hasContent, int tabSize)
    {
        var levels = new int[indents.Length];
        var previousContentIndents = new int[indents.Length];
        var nextContentIndents = new int[indents.Length];
        int contentIndent = -1;
        for (int i = 0; i < indents.Length; i++)
        {
            previousContentIndents[i] = contentIndent;
            if (hasContent[i]) contentIndent = indents[i];
        }

        contentIndent = -1;
        for (int i = indents.Length - 1; i >= 0; i--)
        {
            nextContentIndents[i] = contentIndent;
            if (hasContent[i]) contentIndent = indents[i];
        }

        for (int i = 0; i < indents.Length; i++)
        {
            if (hasContent[i])
            {
                levels[i] = (indents[i] + tabSize - 1) / tabSize;
                continue;
            }

            int above = previousContentIndents[i];
            int below = nextContentIndents[i];
            if (above < 0 || below < 0)
                levels[i] = 0;
            else if (above < below)
                levels[i] = 1 + above / tabSize;
            else if (above == below)
                levels[i] = (below + tabSize - 1) / tabSize;
            else
                levels[i] = 1 + below / tabSize;
        }
        return levels;
    }

    private static void AddBlockSpan(
        BraceOpening opening,
        int? closingOffset,
        string source,
        IReadOnlyList<int> lineStarts,
        IReadOnlyList<int> lineIndents,
        IReadOnlyList<bool> lineHasContent,
        int indentationSize,
        ICollection<CodeBlockGuideSpan> spans)
    {
        int openLine = GetLineNumber(lineStarts, opening.Offset);
        int endLine = closingOffset.HasValue
            ? GetLineNumber(lineStarts, closingOffset.Value)
            : lineStarts.Count;
        if (endLine <= openLine) return;

        int openLineStart = lineStarts[openLine - 1];
        int openColumn = GetVisualColumn(source, openLineStart, opening.Offset, indentationSize);
        int closingColumn = 0;
        if (closingOffset.HasValue)
        {
            int closeLineStart = lineStarts[endLine - 1];
            closingColumn = GetVisualColumn(source, closeLineStart, closingOffset.Value, indentationSize);
        }

        int minimumInteriorIndent = int.MaxValue;
        int interiorEndExclusive = closingOffset.HasValue ? endLine - 1 : endLine;
        for (int lineIndex = openLine; lineIndex < interiorEndExclusive; lineIndex++)
        {
            if (lineHasContent[lineIndex])
                minimumInteriorIndent = Math.Min(minimumInteriorIndent, lineIndents[lineIndex]);
        }

        int openingIndent = lineIndents[openLine - 1];
        int guideColumn = minimumInteriorIndent > openingIndent
            ? minimumInteriorIndent
            : openingIndent + indentationSize;

        spans.Add(new CodeBlockGuideSpan(
            openLine,
            endLine,
            guideColumn,
            opening.Level,
            openColumn,
            closingOffset.HasValue,
            closingColumn));
    }

    private static List<int> GetLineStarts(string source)
    {
        var lineStarts = new List<int> { 0 };
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] == '\r')
            {
                if (i + 1 < source.Length && source[i + 1] == '\n') i++;
                lineStarts.Add(i + 1);
            }
            else if (source[i] == '\n')
            {
                lineStarts.Add(i + 1);
            }
        }
        return lineStarts;
    }

    private static int GetLineNumber(IReadOnlyList<int> lineStarts, int offset)
    {
        int low = 0;
        int high = lineStarts.Count - 1;
        while (low <= high)
        {
            int middle = low + (high - low) / 2;
            if (lineStarts[middle] <= offset) low = middle + 1;
            else high = middle - 1;
        }
        return high + 1;
    }

    private static bool IsGuideBlockOpening(
        string source,
        int openingOffset,
        bool isEpl,
        IReadOnlyList<int> lineStarts,
        int? previousBraceOnLine)
    {
        int openingLine = GetLineNumber(lineStarts, openingOffset) - 1;
        int lineStart = lineStarts[openingLine];
        int headerStart = previousBraceOnLine.HasValue ? previousBraceOnLine.Value + 1 : lineStart;
        string header = source[headerStart..openingOffset].Trim();
        if (header.Length == 0)
        {
            for (int lineIndex = openingLine - 1; lineIndex >= 0; lineIndex--)
            {
                int previousStart = lineStarts[lineIndex];
                int previousEnd = lineIndex + 1 < lineStarts.Count
                    ? lineStarts[lineIndex + 1]
                    : source.Length;
                while (previousEnd > previousStart && source[previousEnd - 1] is '\r' or '\n') previousEnd--;
                string previousLine = source[previousStart..previousEnd].Trim();
                if (previousLine.Length > 0
                    && !previousLine.StartsWith("//", StringComparison.Ordinal)
                    && !previousLine.StartsWith("/*", StringComparison.Ordinal)
                    && !(isEpl && previousLine.StartsWith("'", StringComparison.Ordinal)))
                {
                    header = previousLine;
                    break;
                }
            }
        }

        string[] keywords = isEpl
            ? new[] { "如果", "if", "否则", "else", "循环", "while", "C循环", "for", "遍历", "foreach", "执行", "do", "假如", "子程序" }
            : new[] { "if", "else", "for", "foreach", "while", "switch", "try", "catch", "finally", "using", "lock", "do" };
        int lastClosingBrace = header.LastIndexOf('}');
        string blockHeader = lastClosingBrace >= 0 ? header[(lastClosingBrace + 1)..].TrimStart() : header;
        return keywords.Any(keyword => blockHeader.StartsWith(keyword, StringComparison.Ordinal)
            && (blockHeader.Length == keyword.Length
                || !char.IsLetterOrDigit(blockHeader[keyword.Length]) && blockHeader[keyword.Length] != '_'));
    }

    private static int GetVisualColumn(string source, int lineStart, int offset, int tabSize)
    {
        int column = 0;
        for (int i = lineStart; i < offset; i++)
            column = source[i] == '\t' ? column + tabSize - column % tabSize : column + 1;
        return column;
    }

    private static int CountQuotes(string text, int start)
    {
        int count = 0;
        while (start + count < text.Length && text[start + count] == '"') count++;
        return count;
    }

    private sealed record BraceOpening(int Offset, int Level, bool IsGuideBlock);
    private sealed record XmlOpening(string Name, int Offset, int Level);
}
