using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplCodeFormatterTests
{
    [Fact]
    public void Format_IndentsNestedBlocksAndElseBranches()
    {
        const string source = "子程序 测试() {\n输出(1);\n如果 (真) {\n输出(2);\n} 否则 {\n输出(3);\n}\n}";
        const string expected = "子程序 测试() {\n    输出(1);\n    如果 (真) {\n        输出(2);\n    } 否则 {\n        输出(3);\n    }\n}";

        Assert.Equal(expected, EplCodeFormatter.Format(source, 4));
    }

    [Fact]
    public void Format_IgnoresBracesInsideStringsCharactersAndComments()
    {
        const string source = "子程序 测试() {\n输出(\"{ }\");\n输出('}');\n' }\n/* {\n} */\n输出(1);\n}";
        const string expected = "子程序 测试() {\n    输出(\"{ }\");\n    输出('}');\n    ' }\n    /* {\n    } */\n    输出(1);\n}";

        Assert.Equal(expected, EplCodeFormatter.Format(source, 4));
    }

    [Fact]
    public void Format_PreservesLineEndingsAndLeavesBlankLinesEmpty()
    {
        const string source = "子程序 测试() {\r\n\r\n输出(1);\r\n}";
        const string expected = "子程序 测试() {\r\n\r\n    输出(1);\r\n}";

        Assert.Equal(expected, EplCodeFormatter.Format(source, 4));
    }

    [Fact]
    public void Format_ClampsUnmatchedClosingBracesAndIsIdempotent()
    {
        const string source = "}\n输出(1);\n子程序 测试() {\n输出(2);";
        const string expected = "}\n输出(1);\n子程序 测试() {\n    输出(2);";

        string formatted = EplCodeFormatter.Format(source, 4);
        Assert.Equal(expected, formatted);
        Assert.Equal(formatted, EplCodeFormatter.Format(formatted, 4));
    }
}
