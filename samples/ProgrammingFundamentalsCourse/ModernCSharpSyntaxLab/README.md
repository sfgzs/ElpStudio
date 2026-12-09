# C# 现代语法：record、模式匹配、迭代器与 Span

`CSharpBasics` 覆盖变量、分支、循环、集合、方法、类与 LINQ 入门；本案例补齐 .NET 8 日常最常用、但课程里完全没有专题的现代语法。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。全部为纯内存、可重复的确定性演示。

| 课 | 语法点 |
|---|---|
| 1 | `record` 位置参数、`init` 属性、值相等 vs 引用相等 |
| 2 | `switch` 表达式、关系/逻辑模式、类型模式、`when` 守卫、可空 `object?` |
| 3 | `yield return` 延迟执行 |
| 4 | `int?` 可空值类型、`ReadOnlySpan<int>` 无分配求和 |

## 设计取舍

`ModernSyntaxRules` 全部是纯函数，不引用 WPF 或文件，便于写 `[Theory]` 边界表：`Classify` 覆盖负值/边界 20、30 与 `NaN`，`Describe` 覆盖 null/空串/文本/整数/记录，`Iterate` 覆盖 0 与负数异常，`ParseNullable` 覆盖非法输入，`SumSpan` 覆盖空序列。

## 边界

不涵盖 `required` 成员、`ref struct` 完整规则、`Span<T>` 的栈生命周期限制、`source generator` 或 C# 12/13 的其它新特性；`record` 只演示引用类型 `record class`，不展开 `record struct`。
