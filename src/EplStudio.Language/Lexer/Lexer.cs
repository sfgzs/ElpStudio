using EplStudio.Language.Diagnostics;

namespace EplStudio.Language.Lexer;

/// <summary>
/// 手写词法分析器。
/// 修复路线图 §5.3 原稿 bug：原稿先判 <c>char.IsWhiteSpace</c> 再判 <c>'\n'</c>，
/// 导致换行被当作普通空白吞掉、行号不递增；现把换行单独前置处理。
/// 扩展：支持易语言风格 <c>'</c> 注释、C# 行/块注释、小数、双字符运算符（== != &lt;= &gt;= &amp;&amp; ||）。
/// </summary>
public sealed class Lexer
{
    private readonly string _source;
    private int _pos;
    private int _line = 1;
    private int _col = 1;
    private readonly List<ParseException> _diagnostics = new();

    /// <summary>插值字符串 token 内部用来分隔「文本段 / 表达式段」的控制字符（不会出现在 EPL 源码中）。</summary>
    internal const char SegmentSeparator = '\u0001';

    public IReadOnlyList<ParseException> Diagnostics => _diagnostics;

    public Lexer(string source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public List<Token> Tokenize()
    {
        List<Token> tokens = TokenizeRecovering();
        if (_diagnostics.Count > 0) throw _diagnostics[0];
        return tokens;
    }

    public List<Token> TokenizeRecovering()
    {
        _diagnostics.Clear();
        var tokens = new List<Token>();
        while (_pos < _source.Length)
        {
            char c = _source[_pos];

            // 1) 换行前置处理（修复行号 bug）
            if (c == '\n') { AdvanceLine(); continue; }
            // 2) 其它空白
            if (c == ' ' || c == '\t' || c == '\r') { Advance(); continue; }
            // 3) 注释：' 单引号、// 行注释、/* */ 块注释；单字符引号形式作为字符字面量
            if (c == '\'' && !IsCharacterLiteralStart()) { SkipLineComment(); continue; }
            if (c == '/' && Peek(1) == '/') { SkipLineComment(); continue; }
            if (c == '/' && Peek(1) == '*') { SkipBlockComment(); continue; }
            // 4) 标识符 / 关键字（含中文）
            if (Keywords.IsIdentifierStart(c)) { tokens.Add(ReadIdentifier()); continue; }
            // 5) 数字（整数/小数）
            if (char.IsDigit(c)) { tokens.Add(ReadNumber()); continue; }
            try
            {
                if (c == '\'') { tokens.Add(ReadCharacter()); continue; }
                // 6) 字符串：普通 "" / 插值 $"" / 逐字 @"" / 原始 """ """ / 组合 $@""、@$""、$""" """
                if (IsStringLiteralStart()) { tokens.Add(ReadStringLiteral()); continue; }
                // 7) 运算符与界符
                tokens.Add(ReadOperator());
            }
            catch (ParseException ex)
            {
                _diagnostics.Add(ex);
                if (_pos < _source.Length && _source[_pos] != '\n') Advance();
            }
        }
        tokens.Add(new Token(TokenKind.Eof, "", _line, _col));
        return tokens;
    }

    private Token ReadIdentifier()
    {
        int start = _pos, line = _line, col = _col;
        while (_pos < _source.Length && Keywords.IsIdentifierPart(_source[_pos])) Advance();
        string word = _source[start.._pos];
        TokenKind kind = Keywords.Map.TryGetValue(word, out var k) ? k : TokenKind.Identifier;
        return new Token(kind, word, line, col);
    }

    private Token ReadNumber()
    {
        int start = _pos, line = _line, col = _col;
        bool basedInteger = _source[_pos] == '0' && Peek(1) is 'x' or 'X' or 'b' or 'B';
        if (basedInteger)
        {
            Advance();
            char prefix = _source[_pos];
            Advance();
            while (_pos < _source.Length && (char.IsLetterOrDigit(_source[_pos]) || _source[_pos] == '_')) Advance();
            string basedText = _source[start.._pos];
            string digits = basedText[2..];
            string suffix = GetIntegerSuffix(digits);
            string numberDigits = suffix.Length == 0 ? digits : digits[..^suffix.Length];
            int radix = prefix is 'x' or 'X' ? 16 : 2;
            bool validDigits = numberDigits.Length > 0 && IsValidSeparatedDigits(numberDigits, radix == 16 ? IsHexDigit : IsBinaryDigit);
            if (!validDigits || !IsValidIntegerSuffix(suffix) || !BasedDigitsValid(numberDigits, radix))
                throw new ParseException($"无效的整数常量“{basedText}”", line, col);
            return new Token(TokenKind.Number, basedText, line, col);
        }

        while (_pos < _source.Length && (IsDecimalDigit(_source[_pos]) || _source[_pos] == '_')) Advance();
        bool hasFraction = false;
        if (_pos + 1 < _source.Length && _source[_pos] == '.' && char.IsDigit(_source[_pos + 1]))
        {
            hasFraction = true;
            Advance();
            while (_pos < _source.Length && (IsDecimalDigit(_source[_pos]) || _source[_pos] == '_')) Advance();
        }
        bool hasExponent = false;
        if (_pos < _source.Length && _source[_pos] is 'e' or 'E')
        {
            hasExponent = true;
            Advance();
            if (_pos < _source.Length && _source[_pos] is '+' or '-') Advance();
            int exponentStart = _pos;
            while (_pos < _source.Length && (IsDecimalDigit(_source[_pos]) || _source[_pos] == '_')) Advance();
            if (exponentStart == _pos)
                throw new ParseException("浮点常量的指数部分缺少数字", line, col);
        }
        int suffixStart = _pos;
        while (_pos < _source.Length && char.IsLetter(_source[_pos])) Advance();
        string text = _source[start.._pos];
        string suffixText = _source[suffixStart.._pos];
        string body = _source[start..suffixStart];
        bool isFloating = hasFraction || hasExponent || suffixText.Equals("f", StringComparison.OrdinalIgnoreCase) ||
            suffixText.Equals("d", StringComparison.OrdinalIgnoreCase) || suffixText.Equals("m", StringComparison.OrdinalIgnoreCase);
        bool validBody = IsValidDecimalBody(body, hasFraction, hasExponent);
        bool validSuffix = isFloating
            ? suffixText.Length == 0 || suffixText.Equals("f", StringComparison.OrdinalIgnoreCase) || suffixText.Equals("d", StringComparison.OrdinalIgnoreCase) || suffixText.Equals("m", StringComparison.OrdinalIgnoreCase)
            : IsValidIntegerSuffix(suffixText);
        if (!validBody || !validSuffix || (_pos < _source.Length && _source[_pos] == '.' && IsDecimalDigit(Peek(1))))
            throw new ParseException($"无效的数值常量“{text}”", line, col);
        return new Token(TokenKind.Number, text, line, col);
    }

    private static string GetIntegerSuffix(string value)
    {
        int index = value.Length;
        while (index > 0 && value[index - 1] is 'u' or 'U' or 'l' or 'L') index--;
        return value[index..];
    }

    private static bool IsValidIntegerSuffix(string suffix) => suffix.Length == 0 ||
        suffix.Equals("u", StringComparison.OrdinalIgnoreCase) || suffix.Equals("l", StringComparison.OrdinalIgnoreCase) ||
        suffix.Equals("ul", StringComparison.OrdinalIgnoreCase) || suffix.Equals("lu", StringComparison.OrdinalIgnoreCase);

    private static bool IsDecimalDigit(char value) => value is >= '0' and <= '9';

    private static bool IsValidDecimalBody(string body, bool hasFraction, bool hasExponent)
    {
        int exponentIndex = body.IndexOfAny(new[] { 'e', 'E' });
        string mantissa = exponentIndex < 0 ? body : body[..exponentIndex];
        string exponent = exponentIndex < 0 ? string.Empty : body[(exponentIndex + 1)..];
        if (exponent.StartsWith('+') || exponent.StartsWith('-')) exponent = exponent[1..];
        int dot = mantissa.IndexOf('.');
        string whole = dot < 0 ? mantissa : mantissa[..dot];
        string fraction = dot < 0 ? string.Empty : mantissa[(dot + 1)..];
        bool validWhole = IsValidSeparatedDigits(whole, IsDecimalDigit);
        bool validFraction = !hasFraction || fraction.Length == 0 || IsValidSeparatedDigits(fraction, IsDecimalDigit);
        bool validExponent = !hasExponent || IsValidSeparatedDigits(exponent, IsDecimalDigit);
        return validWhole && validFraction && validExponent;
    }

    private static bool IsValidSeparatedDigits(string digits, Func<char, bool> isDigit)
    {
        if (digits.Length == 0 || !isDigit(digits[0]) || !isDigit(digits[^1])) return false;
        for (int i = 0; i < digits.Length; i++)
        {
            if (digits[i] == '_' && (i == 0 || i == digits.Length - 1 || !isDigit(digits[i - 1]) || !isDigit(digits[i + 1])))
                return false;
            if (digits[i] != '_' && !isDigit(digits[i])) return false;
        }
        return true;
    }

    private static bool IsHexDigit(char value) => IsDecimalDigit(value) || value is >= 'a' and <= 'f' or >= 'A' and <= 'F';
    private static bool IsBinaryDigit(char value) => value is '0' or '1';
    private static bool BasedDigitsValid(string digits, int radix) => IsValidSeparatedDigits(digits, radix == 16 ? IsHexDigit : IsBinaryDigit);

    private bool IsCharacterLiteralStart()
    {
        int index = _pos + 1;
        if (index >= _source.Length || _source[index] is '\n' or '\r') return false;
        if (_source[index] == '\\')
        {
            index++;
            if (index >= _source.Length) return false;
            char escape = _source[index++];
            if (escape == 'u') index += 4;
            else if (escape == 'U') index += 8;
            else if (escape == 'x')
            {
                int count = 0;
                while (index < _source.Length && count < 4 && IsHexDigit(_source[index])) { index++; count++; }
                if (count == 0) return false;
            }
        }
        else index++;
        return index < _source.Length && _source[index] == '\'';
    }

    private Token ReadCharacter()
    {
        int line = _line, col = _col;
        Advance();
        string value = _source[_pos] == '\\' ? ReadEscape(line, col) : ReadSingleCharacter(line, col);
        if (value.Length != 1 || _pos >= _source.Length || _source[_pos] != '\'')
            throw new ParseException("字符字面量必须且只能包含一个 UTF-16 字符", line, col);
        Advance();
        return new Token(TokenKind.Character, value, line, col);
    }

    private string ReadSingleCharacter(int line, int col)
    {
        char value = _source[_pos];
        if (value is '\n' or '\r') throw new ParseException("字符字面量不能跨行", line, col);
        Advance();
        return value.ToString();
    }

    private string ReadEscape(int line, int col)
    {
        Advance();
        if (_pos >= _source.Length) throw new ParseException("字面量转义序列未完成", line, col);
        char escape = _source[_pos];
        Advance();
        char simple = escape switch
        {
            '\\' => '\\', '\'' => '\'', '"' => '"', '0' => '\0', 'a' => '\a', 'b' => '\b',
            'f' => '\f', 'n' => '\n', 'r' => '\r', 't' => '\t', 'v' => '\v',
            _ => '\0',
        };
        if (escape is '\\' or '\'' or '"' or '0' or 'a' or 'b' or 'f' or 'n' or 'r' or 't' or 'v') return simple.ToString();
        if (escape is 'x' or 'u' or 'U')
        {
            int count = escape == 'x' ? 0 : escape == 'u' ? 4 : 8;
            int maxCount = escape == 'x' ? 4 : count;
            long value = 0;
            int consumed = 0;
            while (_pos < _source.Length && consumed < maxCount && IsHexDigit(_source[_pos]))
            {
                value = value * 16 + Convert.ToInt32(_source[_pos].ToString(), 16);
                Advance();
                consumed++;
                if (escape == 'x') count = consumed;
            }
            if (consumed == 0 || (escape != 'x' && consumed != count))
                throw new ParseException("Unicode/十六进制转义序列位数不正确", line, col);
            if (escape == 'U')
            {
                if (value > int.MaxValue || !System.Text.Rune.IsValid((int)value))
                    throw new ParseException("Unicode 码点超出有效范围", line, col);
                return char.ConvertFromUtf32((int)value);
            }
            return ((char)value).ToString();
        }
        throw new ParseException($"字面量包含不支持的转义符 '\\{escape}'", line, col);
    }

    private bool IsStringLiteralStart()
    {
        char c = _source[_pos];
        if (c == '"') return true;
        if (c == '$') return Peek(1) == '"' || (Peek(1) == '@' && Peek(2) == '"');
        if (c == '@') return Peek(1) == '"' || (Peek(1) == '$' && Peek(2) == '"');
        return false;
    }

    private Token ReadStringLiteral()
    {
        int line = _line, col = _col;
        char c = _source[_pos];
        if (c == '"')
        {
            if (Peek(1) == '"' && Peek(2) == '"')
            {
                Advance(); Advance(); Advance();
                return ReadRawBody(line, col);
            }
            return ReadString();
        }

        bool interpolated = false, verbatim = false;
        char n1 = Peek(1), n2 = Peek(2);
        if (c == '$' && n1 == '@' && n2 == '"') { interpolated = true; verbatim = true; Advance(); Advance(); }
        else if (c == '@' && n1 == '$' && n2 == '"') { interpolated = true; verbatim = true; Advance(); Advance(); }
        else if (c == '$' && n1 == '"') { interpolated = true; Advance(); }
        else if (c == '@' && n1 == '"') { verbatim = true; Advance(); }
        else throw new ParseException("无效的字符串前缀；可用 $\" / @\" / $@\" / @$\" / \"\"\"", line, col);

        if (Peek(1) == '"' && Peek(2) == '"')
        {
            Advance(); Advance(); Advance();
            return interpolated
                ? ReadInterpolatedBody(verbatim: true, raw: true, line, col)
                : ReadRawBody(line, col);
        }
        Advance(); // 消耗起始引号
        return interpolated
            ? ReadInterpolatedBody(verbatim, raw: false, line, col)
            : ReadPlainOrVerbatimBody(verbatim, line, col);
    }

    private Token ReadString()
    {
        int line = _line, col = _col;
        Advance();
        return ReadPlainOrVerbatimBody(false, line, col);
    }

    private Token ReadPlainOrVerbatimBody(bool verbatim, int line, int col)
    {
        var sb = new System.Text.StringBuilder();
        while (_pos < _source.Length)
        {
            char c = _source[_pos];
            if (c == '"')
            {
                if (verbatim && Peek(1) == '"') { sb.Append('"'); Advance(); Advance(); continue; }
                Advance();
                return new Token(verbatim ? TokenKind.VerbatimString : TokenKind.String, sb.ToString(), line, col);
            }
            if (c is '\n' or '\r')
            {
                if (!verbatim) throw new ParseException("字符串未闭合", line, col);
                AppendContentChar(sb, c);
                continue;
            }
            if (!verbatim && c == '\\') sb.Append(ReadEscape(line, col));
            else AppendContentChar(sb, c);
        }
        throw new ParseException("字符串未闭合", line, col);
    }

    private Token ReadRawBody(int line, int col)
    {
        var sb = new System.Text.StringBuilder();
        while (_pos < _source.Length)
        {
            if (_source[_pos] == '"')
            {
                int run = 0;
                while (_pos + run < _source.Length && _source[_pos + run] == '"') run++;
                if (run >= 3)
                {
                    for (int k = 0; k < run - 3; k++) sb.Append('"');
                    for (int k = 0; k < run; k++) Advance();
                    return new Token(TokenKind.RawString, sb.ToString(), line, col);
                }
                for (int k = 0; k < run; k++) { sb.Append('"'); Advance(); }
                continue;
            }
            AppendContentChar(sb, _source[_pos]);
        }
        throw new ParseException("原始字符串未闭合（缺少结尾 \"\"\"）", line, col);
    }

    /// <summary>
    /// 读取插值字符串正文，token 文本用 SegmentSeparator 交错的
    /// 「文本段 / 洞表达式原文 / 文本段 / …」表示，由 Parser 逐段解析。
    /// </summary>
    private Token ReadInterpolatedBody(bool verbatim, bool raw, int line, int col)
    {
        var segments = new List<string>();
        var current = new System.Text.StringBuilder();
        while (_pos < _source.Length)
        {
            char c = _source[_pos];
            if (c == '"')
            {
                if (raw)
                {
                    int run = 0;
                    while (_pos + run < _source.Length && _source[_pos + run] == '"') run++;
                    if (run >= 3)
                    {
                        for (int k = 0; k < run - 3; k++) current.Append('"');
                        for (int k = 0; k < run; k++) Advance();
                        segments.Add(current.ToString());
                        return new Token(TokenKind.InterpolatedRawString, string.Join(SegmentSeparator, segments), line, col);
                    }
                    for (int k = 0; k < run; k++) { current.Append('"'); Advance(); }
                    continue;
                }
                if (verbatim && Peek(1) == '"') { current.Append('"'); Advance(); Advance(); continue; }
                Advance();
                segments.Add(current.ToString());
                return new Token(verbatim ? TokenKind.InterpolatedVerbatimString : TokenKind.InterpolatedString,
                    string.Join(SegmentSeparator, segments), line, col);
            }
            if (c == '{')
            {
                if (Peek(1) == '{') { current.Append('{'); Advance(); Advance(); continue; }
                segments.Add(current.ToString());
                current.Clear();
                Advance();
                segments.Add(ReadInterpolationHole(line, col));
                continue;
            }
            if (c == '}' && Peek(1) == '}') { current.Append('}'); Advance(); Advance(); continue; }
            if (c == '}') throw new ParseException("插值字符串中出现单独的 '}'；若要输出花括号请写 '}}'", line, col);
            if (c is '\n' or '\r')
            {
                if (!verbatim && !raw)
                    throw new ParseException("插值字符串不能跨行；如需多行请写 $@\"...\" 或 $\"\"\"...\"\"\"", line, col);
                AppendContentChar(current, c);
                continue;
            }
            if (!verbatim && !raw && c == '\\') current.Append(ReadEscape(line, col));
            else AppendContentChar(current, c);
        }
        throw new ParseException("插值字符串未闭合", line, col);
    }

    /// <summary>读取 {…} 内的表达式原文，跳过其中的字符串/字符字面量与括号嵌套。</summary>
    private string ReadInterpolationHole(int line, int col)
    {
        var sb = new System.Text.StringBuilder();
        int depth = 0;
        while (_pos < _source.Length)
        {
            char c = _source[_pos];
            if (c is '"' or '\'')
            {
                char quote = c;
                sb.Append(c); Advance();
                while (_pos < _source.Length)
                {
                    char q = _source[_pos];
                    sb.Append(q);
                    if (q == '\\' && _pos + 1 < _source.Length)
                    {
                        Advance(); sb.Append(_source[_pos]); Advance();
                        continue;
                    }
                    Advance();
                    if (q == quote) break;
                }
                continue;
            }
            if (c is '(' or '[' or '{') { depth++; sb.Append(c); Advance(); continue; }
            if (c is ')' or ']')
            {
                if (depth > 0) depth--;
                sb.Append(c); Advance(); continue;
            }
            if (c == '}')
            {
                if (depth > 0) { depth--; sb.Append(c); Advance(); continue; }
                Advance(); return sb.ToString();
            }
            if (c is '\n' or '\r') throw new ParseException("插值表达式不能换行", line, col);
            sb.Append(c);
            Advance();
        }
        throw new ParseException("插值表达式缺少右花括号 '}'", line, col);
    }

    private void AppendContentChar(System.Text.StringBuilder sb, char c)
    {
        sb.Append(c);
        if (c == '\n') AdvanceLine(); else Advance();
    }

    private Token ReadOperator()
    {
        char c = _source[_pos];
        int line = _line, col = _col;
        char next = Peek(1);
        switch (c)
        {
            case '=':
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.Eq, "==", line, col); }
                Advance(); return new Token(TokenKind.Assign, "=", line, col);
            case '+':
                if (next == '+') { Advance(); Advance(); return new Token(TokenKind.Increment, "++", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.PlusAssign, "+=", line, col); }
                Advance(); return new Token(TokenKind.Plus, "+", line, col);
            case '-':
                if (next == '-') { Advance(); Advance(); return new Token(TokenKind.Decrement, "--", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.MinusAssign, "-=", line, col); }
                Advance(); return new Token(TokenKind.Minus, "-", line, col);
            case '*':
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.StarAssign, "*=", line, col); }
                Advance(); return new Token(TokenKind.Star, "*", line, col);
            case '/':
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.SlashAssign, "/=", line, col); }
                Advance(); return new Token(TokenKind.Slash, "/", line, col);
            case '%':
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.PercentAssign, "%=", line, col); }
                Advance(); return new Token(TokenKind.Percent, "%", line, col);
            case '(': Advance(); return new Token(TokenKind.LParen, "(", line, col);
            case ')': Advance(); return new Token(TokenKind.RParen, ")", line, col);
            case '[': Advance(); return new Token(TokenKind.LBracket, "[", line, col);
            case ']': Advance(); return new Token(TokenKind.RBracket, "]", line, col);
            case '.': Advance(); return new Token(TokenKind.Dot, ".", line, col);
            case ':': Advance(); return new Token(TokenKind.Colon, ":", line, col);
            case '{': Advance(); return new Token(TokenKind.LBrace, "{", line, col);
            case '}': Advance(); return new Token(TokenKind.RBrace, "}", line, col);
            case ';': Advance(); return new Token(TokenKind.Semicolon, ";", line, col);
            case ',': Advance(); return new Token(TokenKind.Comma, ",", line, col);
            case '!' when next == '=': Advance(); Advance(); return new Token(TokenKind.Ne, "!=", line, col);
            case '<':
                if (next == '<' && Peek(2) == '=') { Advance(); Advance(); Advance(); return new Token(TokenKind.LeftShiftAssign, "<<=", line, col); }
                if (next == '<') { Advance(); Advance(); return new Token(TokenKind.LeftShift, "<<", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.Le, "<=", line, col); }
                Advance(); return new Token(TokenKind.Lt, "<", line, col);
            case '>':
                if (next == '>' && Peek(2) == '=') { Advance(); Advance(); Advance(); return new Token(TokenKind.RightShiftAssign, ">>=", line, col); }
                if (next == '>') { Advance(); Advance(); return new Token(TokenKind.RightShift, ">>", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.Ge, ">=", line, col); }
                Advance(); return new Token(TokenKind.Gt, ">", line, col);
            case '&':
                if (next == '&') { Advance(); Advance(); return new Token(TokenKind.AndAnd, "&&", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.AndAssign, "&=", line, col); }
                Advance(); return new Token(TokenKind.Ampersand, "&", line, col);
            case '|':
                if (next == '|') { Advance(); Advance(); return new Token(TokenKind.OrOr, "||", line, col); }
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.OrAssign, "|=", line, col); }
                Advance(); return new Token(TokenKind.Pipe, "|", line, col);
            case '^':
                if (next == '=') { Advance(); Advance(); return new Token(TokenKind.XorAssign, "^=", line, col); }
                Advance(); return new Token(TokenKind.Caret, "^", line, col);
            case '~': Advance(); return new Token(TokenKind.Tilde, "~", line, col);
            case '?':
                if (next == '?') { Advance(); Advance(); return new Token(TokenKind.QuestionQuestion, "??", line, col); }
                if (next == '.') { Advance(); Advance(); return new Token(TokenKind.QuestionDot, "?.", line, col); }
                Advance(); return new Token(TokenKind.Question, "?", line, col);
            case '!': Advance(); return new Token(TokenKind.Not, "!", line, col);
            default:
                throw new ParseException($"无法识别的字符 '{c}'", _line, _col);
        }
    }

    private void SkipLineComment()
    {
        while (_pos < _source.Length && _source[_pos] != '\n') Advance();
    }

    private void SkipBlockComment()
    {
        int line = _line, col = _col;
        Advance();
        Advance();
        while (_pos < _source.Length)
        {
            if (_source[_pos] == '*' && Peek(1) == '/')
            {
                Advance();
                Advance();
                return;
            }
            if (_source[_pos] == '\n') AdvanceLine();
            else Advance();
        }
        _diagnostics.Add(new ParseException("块注释缺少结束符 '*/'", line, col));
    }

    private void AdvanceLine()
    {
        _pos++;
        _line++;
        _col = 1;
    }

    private void Advance()
    {
        _pos++;
        _col++;
    }

    private char Peek(int n) => _pos + n < _source.Length ? _source[_pos + n] : '\0';
}
