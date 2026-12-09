using UnitTestingBasics;
using Xunit;

namespace EplStudio.Tests;

public sealed class UnitTestingBasicsTests
{
    [Theory]
    [InlineData(" 88.5 ", 88.5)]
    [InlineData("100", 100)]
    [InlineData("1000000", 1_000_000)]
    public void TryParseAmount_AcceptsPositiveInRange(string input, double expected)
    {
        bool parsed = PricingRules.TryParseAmount(input, out decimal amount);

        Assert.True(parsed);
        Assert.Equal(expected, (double)amount, 2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1000000.01")]
    public void TryParseAmount_RejectsInvalidInput(string? input)
    {
        Assert.False(PricingRules.TryParseAmount(input, out decimal amount));
        Assert.Equal(0m, amount);
    }

    [Theory]
    [InlineData("regular", CustomerType.Regular)]
    [InlineData(" 会员 ", CustomerType.Member)]
    [InlineData("VIP", CustomerType.Vip)]
    public void ParseCustomerType_AcceptsKnownAliases(string input, CustomerType expected)
    {
        Assert.Equal(expected, PricingRules.ParseCustomerType(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public void ParseCustomerType_RejectsUnknown(string? input)
    {
        Assert.Throws<ArgumentException>(() => PricingRules.ParseCustomerType(input));
    }

    [Theory]
    [InlineData(CustomerType.Regular, null, 0.0)]
    [InlineData(CustomerType.Member, "SAVE2", 0.07)]
    [InlineData(CustomerType.Vip, "SAVE2", 0.12)]
    [InlineData(CustomerType.Vip, "WRONG", 0.10)]
    public void DiscountRate_AppliesCapAndIgnoresUnknownCoupon(
        CustomerType type, string? coupon, double expected)
    {
        decimal rate = PricingRules.DiscountRate(type, coupon);

        Assert.Equal(expected, (double)rate, 2);
        Assert.InRange(rate, 0m, PricingRules.MaximumDiscountRate);
    }

    [Theory]
    [InlineData(100, CustomerType.Regular, null, 100.0)]
    [InlineData(100, CustomerType.Vip, "SAVE2", 88.0)]
    [InlineData(88.5, CustomerType.Member, null, 84.08)]
    public void FinalPrice_RoundsHalfAwayFromZero(
        double amount, CustomerType type, string? coupon, double expected)
    {
        decimal price = PricingRules.FinalPrice((decimal)amount, type, coupon);

        Assert.Equal(expected, (double)price, 2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_001)]
    public void FinalPrice_RejectsOutOfRangeAmount(double amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PricingRules.FinalPrice((decimal)amount, CustomerType.Vip, null));
    }
}
