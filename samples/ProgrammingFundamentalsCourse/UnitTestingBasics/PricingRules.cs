#nullable enable annotations
using System.Globalization;

namespace UnitTestingBasics;

public enum CustomerType
{
    Regular,
    Member,
    Vip
}

/// <summary>把业务规则写成纯函数，是编写可重复单元测试的前提。</summary>
public static class PricingRules
{
    public const decimal MaximumAmount = 1_000_000m;
    public const decimal MaximumDiscountRate = 0.15m;

    public static bool TryParseAmount(string? text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal parsed))
            return false;
        if (parsed is <= 0 or > MaximumAmount)
            return false;
        amount = parsed;
        return true;
    }

    public static CustomerType ParseCustomerType(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("客户类型不能为空。", nameof(text));

        return text.Trim().ToLowerInvariant() switch
        {
            "regular" or "普通" => CustomerType.Regular,
            "member" or "会员" => CustomerType.Member,
            "vip" or "贵宾" => CustomerType.Vip,
            _ => throw new ArgumentException($"未知客户类型：{text}", nameof(text))
        };
    }

    public static decimal DiscountRate(CustomerType type, string? coupon)
    {
        decimal rate = type switch
        {
            CustomerType.Regular => 0m,
            CustomerType.Member => 0.05m,
            CustomerType.Vip => 0.10m,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        if (string.Equals(coupon?.Trim(), "SAVE2", StringComparison.OrdinalIgnoreCase))
            rate += 0.02m;
        return Math.Min(rate, MaximumDiscountRate);
    }

    public static decimal FinalPrice(decimal amount, CustomerType type, string? coupon)
    {
        if (amount <= 0 || amount > MaximumAmount)
            throw new ArgumentOutOfRangeException(nameof(amount));
        decimal price = amount * (1m - DiscountRate(type, coupon));
        return Math.Round(price, 2, MidpointRounding.AwayFromZero);
    }
}
