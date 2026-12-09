# C# 单元测试入门：规则、边界与自测

这是 EplStudio 原生 C# 控制台工程。它不依赖测试框架也能运行，用来演示“为什么要把规则写成纯函数”，再配合仓库测试工程中的 xUnit 用例学习如何写可重复的断言。案例只做本机金额计算，不读文件、不联网、不访问数据库。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# 单元测试入门”打开工程并按 F5。启动时先打印内置自测结果，然后按提示输入：

```text
100 vip SAVE2      → 折扣率 12%，应付 88.00
 88.5 member       → 折扣率 5%，应付 84.08
0 regular         → 输入错误（金额必须大于 0）
1000001 vip       → 输入错误（超过上限）
100 unknown       → 输入错误（未知客户类型）
q                 → 退出
```

## 为什么要拆出 `PricingRules`

`Program.cs` 只负责读输入和显示结果；`PricingRules.cs` 里的 `TryParseAmount`、`ParseCustomerType`、`DiscountRate` 和 `FinalPrice` 不依赖控制台、时间和外部状态。这样同一个规则既能被菜单调用，也能在测试里直接传入边界值。

- `TryParseAmount`：拒绝空白、非数字、0、负数和超过 1000000 的金额。
- `ParseCustomerType`：接受英文或中文别名，未知值抛 `ArgumentException`。
- `DiscountRate`：普通 0、会员 5%、贵宾 10%；`SAVE2` 再加 2%，总折扣上限 15%。
- `FinalPrice`：用 `MidpointRounding.AwayFromZero` 保留两位，避免银行家舍入造成的教学误解。

## 如何写测试

同仓库的 `src/EplStudio.Tests/UnitTestingBasicsTests.cs` 是配套练习。三个要点：

1. **Arrange-Act-Assert**：先准备输入，再调用一个规则，最后断言结果。
2. **`[Theory] + [InlineData]`**：一张表覆盖多个边界，例如 `"0"`、`"-1"`、`"1000001"` 和 `" 88.5 "`。
3. **断言异常与不变量**：`Assert.Throws<ArgumentException>` 验证无效客户类型；`Assert.InRange` 验证折扣永不超过 15%。

运行方式：

```bash
dotnet test src/EplStudio.Tests/EplStudio.Tests.csproj --filter FullyQualifiedName~UnitTestingBasicsTests
```

## 练习

- 增加“新会员”类型：折扣 8%，并补一组 `[InlineData]`。
- 让 `SAVE2` 只能用于会员和贵宾，普通客户收到提示；先写测试再改规则。
- 为 `FinalPrice` 增加“金额必须来自 `TryParseAmount`”的约束，并断言非法路径不会返回伪成功。

测试只验证纯规则，不验证 UI 打字效果；输入提示、编码设置和错误文案仍需在 EplStudio 中人工走一遍。
