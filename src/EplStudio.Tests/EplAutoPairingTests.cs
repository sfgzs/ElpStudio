using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplAutoPairingTests
{
    [Theory]
    [InlineData('(', ')')]
    [InlineData('{', '}')]
    [InlineData('"', '"')]
    public void GetClosingCharacter_ReturnsMatchingPairInCode(char opening, char closing)
    {
        Assert.Equal(closing, EplAutoPairing.GetClosingCharacter(opening, null, isCodePosition: true));
    }

    [Theory]
    [InlineData('(', ')')]
    [InlineData('{', '}')]
    [InlineData('"', '"')]
    public void GetClosingCharacter_DoesNotDuplicateExistingCloser(char opening, char closing)
    {
        Assert.Null(EplAutoPairing.GetClosingCharacter(opening, closing, isCodePosition: true));
    }

    [Theory]
    [InlineData('(')]
    [InlineData('{')]
    [InlineData('"')]
    public void GetClosingCharacter_DoesNotPairOutsideCode(char opening)
    {
        Assert.Null(EplAutoPairing.GetClosingCharacter(opening, null, isCodePosition: false));
    }

    [Fact]
    public void GetClosingCharacter_IgnoresOtherCharacters()
    {
        Assert.Null(EplAutoPairing.GetClosingCharacter('[', null, isCodePosition: true));
    }
}
