using EplStudio.Language.Lexer;

namespace EplStudio.Language.Diagnostics;

public sealed record EplCallContext(string Name, int ActiveParameterIndex);

public static class EplCallContextFinder
{
    public static EplCallContext? Find(string source, int caretOffset)
    {
        ArgumentNullException.ThrowIfNull(source);
        caretOffset = Math.Clamp(caretOffset, 0, source.Length);

        var calls = new List<EplCallContext?>();
        bool inString = false;
        bool inComment = false;
        for (int i = 0; i < caretOffset; i++)
        {
            char current = source[i];
            if (inComment)
            {
                if (current is '\r' or '\n') inComment = false;
                continue;
            }

            if (inString)
            {
                if (current == '"') inString = false;
                continue;
            }

            if (current == '"')
            {
                inString = true;
                continue;
            }
            if (current == '\'' || (current == '/' && i + 1 < caretOffset && source[i + 1] == '/'))
            {
                inComment = true;
                if (current == '/') i++;
                continue;
            }

            if (current == '(')
            {
                int nameEnd = i;
                while (nameEnd > 0 && char.IsWhiteSpace(source[nameEnd - 1])) nameEnd--;
                int nameStart = nameEnd;
                while (nameStart > 0 && Keywords.IsIdentifierPart(source[nameStart - 1])) nameStart--;
                string? name = nameStart < nameEnd && Keywords.IsIdentifierStart(source[nameStart])
                    ? source[nameStart..nameEnd]
                    : null;
                calls.Add(name is null ? null : new EplCallContext(name, 0));
                continue;
            }

            if (current == ',')
            {
                if (calls.Count > 0 && calls[^1] is EplCallContext context)
                    calls[^1] = context with { ActiveParameterIndex = context.ActiveParameterIndex + 1 };
                continue;
            }

            if (current == ')' && calls.Count > 0)
                calls.RemoveAt(calls.Count - 1);
        }

        if (inString || inComment)
            return null;
        return calls.LastOrDefault(context => context is not null);
    }
}
