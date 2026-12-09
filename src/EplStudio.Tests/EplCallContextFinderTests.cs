using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplCallContextFinderTests
{
    [Fact]
    public void Find_ReturnsCallAndCurrentParameter()
    {
        const string source = "计算(1, \"a,b\", ";
        EplCallContext? context = EplCallContextFinder.Find(source, source.Length);

        Assert.NotNull(context);
        Assert.Equal("计算", context.Name);
        Assert.Equal(2, context.ActiveParameterIndex);
    }

    [Fact]
    public void Find_UsesInnermostCallAndIgnoresNestedCommas()
    {
        const string source = "外层(1, 内层(2, ";

        EplCallContext? context = EplCallContextFinder.Find(source, source.Length);

        Assert.NotNull(context);
        Assert.Equal("内层", context.Name);
        Assert.Equal(1, context.ActiveParameterIndex);
    }

    [Theory]
    [InlineData("输出(1) // foo(")]
    [InlineData("输出(\"foo(")]
    [InlineData("// foo(")]
    public void Find_IgnoresCallsInStringsAndComments(string source)
    {
        Assert.Null(EplCallContextFinder.Find(source, source.Length));
    }
}
