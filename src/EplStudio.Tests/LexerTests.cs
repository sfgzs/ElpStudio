using EplStudio.Language.Diagnostics;
using EplStudio.Language.Lexer;
using Xunit;

namespace EplStudio.Tests;

public class LexerTests
{
    private static List<Token> Tok(string src) => new Lexer(src).Tokenize();

    [Fact]
    public void 行号_跨行正确()
    {
        var t = Tok("输出(\"a\");\n输出(\"b\");");
        var tokens = t.Where(x => x.Kind == TokenKind.BuiltinPrint).ToList();
        Assert.Equal(2, tokens.Count);
        Assert.Equal(1, tokens[0].Line);
        Assert.Equal(1, tokens[0].Col);
        Assert.Equal(2, tokens[1].Line);
    }

    [Fact]
    public void 行注释和CSharp块注释都被跳过()
    {
        var t1 = Tok("' 这是注释\n输出(1);");
        var t2 = Tok("// 这是注释\n输出(1);");
        var t3 = Tok("/* 跨行\n注释 */ 输出(1);");

        Assert.All(new[] { t1, t2, t3 }, tokens => Assert.Contains(tokens, token => token.Kind == TokenKind.BuiltinPrint));
        Assert.Equal(2, t3.Single(token => token.Kind == TokenKind.BuiltinPrint).Line);
        Assert.Throws<ParseException>(() => Tok("/* 未结束"));
    }

    [Fact]
    public void 中文标识符()
    {
        var t = Tok("变量 中文名 = 1;");
        Assert.Contains(t, x => x.Kind == TokenKind.Identifier && x.Text == "中文名");
        Assert.Contains(t, x => x.Kind == TokenKind.Var);
    }

    [Fact]
    public void 小数与整数()
    {
        var t = Tok("3.14 42");
        var nums = t.Where(x => x.Kind == TokenKind.Number).Select(x => x.Text).ToList();
        Assert.Equal(new[] { "3.14", "42" }, nums);
    }

    [Fact]
    public void 未闭合字符串_报错带行号()
    {
        var ex = Assert.Throws<ParseException>(() => Tok("输出(1);\n输出(\"abc)"));
        Assert.Equal(2, ex.Line);
        Assert.Contains("未闭合", ex.Message);
    }

    [Fact]
    public void 未知字符_报错()
    {
        var ex = Assert.Throws<ParseException>(() => Tok("变量 x = @;"));
        Assert.Contains("无法识别", ex.Message);
    }

    [Fact]
    public void 多处无法识别字符_一次收集全部词法错误()
    {
        var lexer = new Lexer("变量 x = @;\n输出(#);\n输出(1);");

        List<Token> tokens = lexer.TokenizeRecovering();

        Assert.Equal(2, lexer.Diagnostics.Count);
        Assert.Equal(new[] { 1, 2 }, lexer.Diagnostics.Select(diagnostic => diagnostic.Line));
        Assert.Contains(tokens, token => token.Kind == TokenKind.BuiltinPrint && token.Line == 3);
    }

    [Fact]
    public void 比较与逻辑运算符()
    {
        var t = Tok("a == b && c <= d || e != f !g");
        var kinds = t.Where(x => x.Kind is not (TokenKind.Identifier or TokenKind.Eof)).Select(x => x.Kind).ToList();
        Assert.Equal(
            new[] { TokenKind.Eq, TokenKind.AndAnd, TokenKind.Le, TokenKind.OrOr, TokenKind.Ne, TokenKind.Not },
            kinds);
    }

    [Fact]
    public void 运算符_识别位运算移位与复合赋值()
    {
        List<TokenKind> kinds = Tok("+= -= *= /= %= <<= >>= &= ^= |= << >> & && | || ^ ~ ? ?. ")
            .Where(token => token.Kind != TokenKind.Eof)
            .Select(token => token.Kind)
            .ToList();

        Assert.Equal(new[]
        {
            TokenKind.PlusAssign, TokenKind.MinusAssign, TokenKind.StarAssign, TokenKind.SlashAssign, TokenKind.PercentAssign,
            TokenKind.LeftShiftAssign, TokenKind.RightShiftAssign, TokenKind.AndAssign, TokenKind.XorAssign, TokenKind.OrAssign,
            TokenKind.LeftShift, TokenKind.RightShift, TokenKind.Ampersand, TokenKind.AndAnd, TokenKind.Pipe, TokenKind.OrOr,
            TokenKind.Caret, TokenKind.Tilde, TokenKind.Question, TokenKind.QuestionDot,
        }, kinds);
    }

    [Fact]
    public void 取地址符与逻辑与区分()
    {
        List<Token> tokens = Tok("&值 && 真");

        Assert.Equal(TokenKind.Ampersand, tokens[0].Kind);
        Assert.Equal(TokenKind.Identifier, tokens[1].Kind);
        Assert.Equal(TokenKind.AndAnd, tokens[2].Kind);
    }

    [Fact]
    public void 中文和CSharp布尔字面量及控制关键字()
    {
        List<TokenKind> kinds = Tok("真 假 true false if else while for foreach do new")
            .Where(token => token.Kind != TokenKind.Eof)
            .Select(token => token.Kind)
            .ToList();

        Assert.Equal(new[]
        {
            TokenKind.True, TokenKind.False, TokenKind.True, TokenKind.False,
            TokenKind.If, TokenKind.Else, TokenKind.While, TokenKind.For,
            TokenKind.ForEach, TokenKind.Do, TokenKind.Create,
        }, kinds);
    }

    [Fact]
    public void 字符字面量与单引号注释可区分()
    {
        List<Token> tokens = Tok("字符 字母 = 'x';\n' 这是注释\n字符 换行 = '\\n';");

        Assert.Equal(new[] { "x", "\n" }, tokens.Where(token => token.Kind == TokenKind.Character).Select(token => token.Text));
        Assert.Equal(2, tokens.Count(token => token.Kind == TokenKind.Identifier && token.Text == "字符"));
    }

    [Fact]
    public void 数值字面量_支持进制分隔符指数和类型后缀()
    {
        List<Token> tokens = Tok("42 0xFF 0b1010 215U 100UL 1_000_000 3.14f 1.5e3 99.99m");

        Assert.Equal(new[] { "42", "0xFF", "0b1010", "215U", "100UL", "1_000_000", "3.14f", "1.5e3", "99.99m" },
            tokens.Where(token => token.Kind == TokenKind.Number).Select(token => token.Text));
    }

    [Theory]
    [InlineData("0b102")]
    [InlineData("0xFG")]
    [InlineData("032UU")]
    [InlineData("123_")]
    [InlineData("510E")]
    public void 无效数值字面量_报词法错误(string source)
    {
        Assert.Throws<ParseException>(() => Tok(source));
    }

    [Fact]
    public void 字符和字符串_解码常用Unicode转义()
    {
        List<Token> tokens = Tok("字符 中 = '\\u4E2D'; 输出(\"第一行\\n\\u4E2D\\U0001F600\");");

        Assert.Equal('中', tokens.Single(token => token.Kind == TokenKind.Character).Text[0]);
        Assert.Equal("第一行\n中😀", tokens.Single(token => token.Kind == TokenKind.String).Text);
    }

    [Fact]
    public void 字符串_内容保留原文()
    {
        var t = Tok("输出(\"你好，世界\");");
        var s = t.Single(x => x.Kind == TokenKind.String);
        Assert.Equal("你好，世界", s.Text);
    }
}
