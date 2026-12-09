#nullable enable annotations
using System.Text;
using UnitTestingBasics;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

Console.WriteLine("C# 单元测试入门：规则、边界与自测");
Console.WriteLine("内置自测：" +
    (PricingRules.FinalPrice(100m, CustomerType.Vip, "SAVE2") == 92m ? "[通过]" : "[失败]") +
    " VIP + SAVE2 上限折扣后为 92.00");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入 金额 客户类型 [优惠券]，或输入 q 退出。");
    Console.WriteLine("客户类型：regular / member / vip；优惠券：SAVE2（可留空）");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase))
        break;
    if (string.IsNullOrWhiteSpace(line))
        continue;

    string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length is < 2 or > 3 || !PricingRules.TryParseAmount(parts[0], out decimal amount))
    {
        Console.WriteLine("[输入错误] 需要：金额 客户类型 [优惠券]，金额必须是 0 到 1000000 的正数。");
        continue;
    }

    try
    {
        CustomerType type = PricingRules.ParseCustomerType(parts[1]);
        string? coupon = parts.Length == 3 ? parts[2] : null;
        decimal rate = PricingRules.DiscountRate(type, coupon);
        decimal price = PricingRules.FinalPrice(amount, type, coupon);
        Console.WriteLine($"折扣率 {rate:P0}，应付 {price:F2}");
    }
    catch (ArgumentException exception)
    {
        Console.WriteLine($"[输入错误] {exception.Message}");
    }
}
