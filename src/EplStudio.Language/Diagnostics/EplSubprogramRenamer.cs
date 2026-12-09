using System.Text.RegularExpressions;
using EplStudio.Language.Lexer;

namespace EplStudio.Language.Diagnostics;

public sealed record EplRenameResult(IReadOnlyDictionary<string, string> UpdatedSources, int RenamedOccurrences);

public static class EplSubprogramRenamer
{
    public static EplRenameResult Rename(IEnumerable<KeyValuePair<string, string>> sources, string oldName, string newName)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (!IsValidIdentifier(oldName))
            throw new ArgumentException("旧名称不是有效的 EPL 标识符。", nameof(oldName));
        if (!IsValidIdentifier(newName))
            throw new ArgumentException("新名称必须以字母、汉字或下划线开头，且只能包含字母、汉字、数字和下划线。", nameof(newName));
        if (string.Equals(oldName, newName, StringComparison.Ordinal))
            throw new ArgumentException("新旧名称相同。", nameof(newName));

        KeyValuePair<string, string>[] sourcePages = sources.ToArray();
        var eplPages = sourcePages
            .Where(page => string.Equals(Path.GetExtension(page.Key), ".e", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var declarations = eplPages
            .SelectMany(page => FindDeclarationOffsets(page.Value, oldName).Select(offset => (page.Key, page.Value, offset)))
            .ToArray();
        if (declarations.Length == 0)
            throw new InvalidOperationException($"未找到子程序“{oldName}”的声明。");
        if (declarations.Length > 1)
            throw new InvalidOperationException($"工程中存在多个“{oldName}”子程序声明，无法安全重命名。");
        if (eplPages.Any(page => FindDeclarationOffsets(page.Value, newName).Any()))
            throw new InvalidOperationException($"工程中已存在名为“{newName}”的子程序。");

        var updatedSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int renamedOccurrences = 0;
        foreach ((string path, string source) in sourcePages)
        {
            if (!string.Equals(Path.GetExtension(path), ".e", StringComparison.OrdinalIgnoreCase))
            {
                updatedSources[path] = source;
                continue;
            }

            var replacements = FindRenameOffsets(source, oldName, declarations[0].Key == path ? declarations[0].offset : -1);
            renamedOccurrences += replacements.Count;
            var updated = new System.Text.StringBuilder(source);
            foreach (int offset in replacements.OrderByDescending(offset => offset))
                updated.Remove(offset, oldName.Length).Insert(offset, newName);
            updatedSources[path] = updated.ToString();
        }

        return new EplRenameResult(updatedSources, renamedOccurrences);
    }

    private static bool IsValidIdentifier(string name) =>
        !string.IsNullOrEmpty(name) && !Keywords.Map.ContainsKey(name) &&
        Keywords.IsIdentifierStart(name[0]) && name.All(Keywords.IsIdentifierPart);

    private static IEnumerable<int> FindDeclarationOffsets(string source, string name)
    {
        var lexer = new EplStudio.Language.Lexer.Lexer(source);
        foreach (Token token in lexer.TokenizeRecovering())
        {
            if (token.Kind != TokenKind.Identifier || !string.Equals(token.Text, name, StringComparison.Ordinal)) continue;
            string line = GetLineText(source, token.Line);
            Match declaration = Regex.Match(line,
                $@"^[ \t]*子程序[ \t]+(?<name>{Regex.Escape(name)})[ \t]*\(",
                RegexOptions.CultureInvariant);
            if (!declaration.Success || declaration.Groups["name"].Index + 1 != token.Col) continue;
            yield return GetOffset(source, token.Line, token.Col);
        }
    }

    private static List<int> FindRenameOffsets(string source, string name, int declarationOffset)
    {
        var offsets = new List<int>();
        var lexer = new EplStudio.Language.Lexer.Lexer(source);
        foreach (Token token in lexer.TokenizeRecovering())
        {
            if (token.Kind != TokenKind.Identifier || !string.Equals(token.Text, name, StringComparison.Ordinal))
                continue;

            int offset = GetOffset(source, token.Line, token.Col);
            int afterName = offset + name.Length;
            while (afterName < source.Length && char.IsWhiteSpace(source[afterName])) afterName++;
            if (offset == declarationOffset || afterName < source.Length && source[afterName] == '(')
                offsets.Add(offset);
        }
        return offsets;
    }

    private static int GetOffset(string source, int lineNumber, int column)
    {
        int offset = 0;
        for (int line = 1; line < lineNumber; line++)
        {
            int newline = source.IndexOf('\n', offset);
            if (newline < 0) return source.Length;
            offset = newline + 1;
        }
        return Math.Min(offset + column - 1, source.Length);
    }

    private static string GetLineText(string source, int lineNumber)
    {
        int start = GetOffset(source, lineNumber, 1);
        int end = source.IndexOf('\n', start);
        if (end < 0) end = source.Length;
        if (end > start && source[end - 1] == '\r') end--;
        return source[start..end];
    }
}
