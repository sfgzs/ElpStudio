using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class OmronFinsDataTypesTests
{
    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData(" 是 ", true)]
    [InlineData("0", false)]
    [InlineData("FALSE", false)]
    [InlineData("否", false)]
    public void ParseBoolean_AcceptsCommonTrueFalseForms(string value, bool expected)
    {
        Assert.Equal(expected, OmronFinsDataTypes.ParseBoolean(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2")]
    [InlineData("yes")]
    public void ParseBoolean_RejectsAmbiguousValues(string value)
    {
        FormatException error = Assert.Throws<FormatException>(() => OmronFinsDataTypes.ParseBoolean(value));
        Assert.Contains("请输入 1/0、true/false 或 是/否", error.Message);
    }

    [Fact]
    public void ReadAndWriteMethods_MapBooleanAndSignedUnsignedIntegers()
    {
        Assert.False(OmronFinsDataTypes.ReadBoolean([0]));
        Assert.True(OmronFinsDataTypes.ReadBoolean([0x8000]));
        Assert.Equal(-1, OmronFinsDataTypes.ReadInt16([0xFFFF]));
        Assert.Equal((ushort)65535, OmronFinsDataTypes.ReadUInt16([0xFFFF]));
        Assert.Equal(-2, OmronFinsDataTypes.ReadInt32([0xFFFF, 0xFFFE]));
        Assert.Equal(0x89ABCDEFu, OmronFinsDataTypes.ReadUInt32([0x89AB, 0xCDEF]));

        Assert.Equal(new ushort[] { 1 }, OmronFinsDataTypes.ToWords(true));
        Assert.Equal(new ushort[] { 0 }, OmronFinsDataTypes.ToWords(false));
        Assert.Equal(new ushort[] { 0xFFFF }, OmronFinsDataTypes.ToWords((short)-1));
        Assert.Equal(new ushort[] { 0x1234, 0x5678 }, OmronFinsDataTypes.ToWords(0x12345678));
    }

    [Fact]
    public void ReadAndWriteSingle_UsesIeee754AndHighWordFirst()
    {
        Assert.Equal(1.0f, OmronFinsDataTypes.ReadSingle([0x3F80, 0x0000]));
        Assert.Equal(new ushort[] { 0x3F80, 0x0000 }, OmronFinsDataTypes.ToWords(1.0f));
    }

    [Fact]
    public void ReadTypedValue_RejectsWrongWordCount()
    {
        Assert.Throws<ArgumentException>(() => OmronFinsDataTypes.ReadBoolean([]));
        Assert.Throws<ArgumentException>(() => OmronFinsDataTypes.ReadInt32([1]));
        Assert.Throws<ArgumentException>(() => OmronFinsDataTypes.ReadSingle([1, 2, 3]));
    }
}
