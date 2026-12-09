# EPL 指针与原生 API 实训

> **已并入综合工作台**：本案例已并入 [`EplCapabilitySuiteWorkbench`](../EplCapabilitySuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。
>
> **界面版（推荐）见** [`EplUnsafeInteropWorkbench`](../EplUnsafeInteropWorkbench/README.md)（阶段 33–43 交互工作台）；本目录保留为控制台速查 / --all 回归。

**学习目标**：使用语言规范里没有专门案例的 `sizeof / typeof / API调用 / 整数* / 固定`，并牢记 ABI 与 unsafe 的安全边界。

**先修条件**：`EplSyntaxLessons` 第 5、6 课（位运算、复合赋值）；了解 C# `unsafe` 基本概念。**仅 Windows 平台**（`kernel32.dll`）。

## 运行

按 F5 运行，输入 `1`–`4` 或 `0` / `--all`。只调用操作系统自带的 `GetCurrentProcessId`（只读），不加载第三方 DLL、不写文件、不联网。

| 课 | 内容 | 断言 |
|---|---|---|
| 1 | `sizeof(整数)`、`typeof(string)` | `sizeof(整数)==4`；`typeof` 返回 `Type` |
| 2 | `API调用("kernel32.dll", "GetCurrentProcessId", "uint")` | 返回正整数进程号 |
| 3 | `整数* 指针 = &值;`、`*指针 = 20;`、`固定 (整数* p = 数组)` | 通过指针改写局部变量、按元素大小偏移 |
| 4 | ABI 与安全边界 | 只调用可信库、只编译可信源码 |

## 关键语法

```epl
整数 值 = 10;
整数* 指针 = &值;
*指针 = 20;
整数[] 数组 = {10, 100, 200};
固定 (整数* 首指针 = 数组) {
    输出(*(首指针 + 1));
}
变量 进程号 = API调用("kernel32.dll", "GetCurrentProcessId", "uint");
```

`API调用` 的参数必须成对提供：`(库名, 函数名, 返回类型, 参数类型, 参数值, …)`，最多 32 个参数；返回类型支持 `void / bool / byte / sbyte / short / ushort / int / uint / int64 / uint64 / float / double / pointer / string / wstring`。

## 安全边界（必读）

- **ABI 必须完全匹配**：DLL、函数名、参数顺序、宽度、返回类型与字符串编码错一个都可能让程序崩溃。
- 加载原生 DLL 会执行其代码，**只调用可信库**；不要对来源不明的 DLL 做「试试看」。
- 当前不支持结构体、`ref`/`out`、回调和自定义调用约定。
- 不安全代码只在明确产生指针代码的 EPL 程序中启用；**只编译和运行可信源码**。
- 指针是教学工具，不是业务数据结构的常规做法；日常用数组、集合与 C# 的 `Span<T>`。

## 自动验证

`EplNewCurriculumSampleTests` 转译 `main.e`，断言生成 C# 含 `sizeof(`、`typeof(`、`API调用` 对应的原生调用助手、指针声明与 `fixed`，以及 4 个课程序号。
