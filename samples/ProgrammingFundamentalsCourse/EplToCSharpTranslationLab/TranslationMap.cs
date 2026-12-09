#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;

namespace EplToCSharpTranslationLab;

public sealed record TranslationEntry(string Topic, string Epl, string CSharp, string Note);

public static class TranslationMap
{
    public static IReadOnlyList<TranslationEntry> Entries { get; } = new List<TranslationEntry>
    {
        new("输出", "输出(\"姓名：\");", "Console.WriteLine(\"姓名：\");", "EPL 用中文关键字，编译后仍是 Console.WriteLine。"),
        new("输入", "文本 姓名 = 输入();", "string? name = Console.ReadLine();", "C# 返回值可为 null，要判空。"),
        new("变量", "整数 数量 = 3; 小数 单价 = 12.5;", "int count = 3; double price = 12.5;", "EPL 类型名是中文，C# 用 CLR 类型关键字。"),
        new("运算", "整数 商 = A / B; 小数 小商 = (A * 1.0) / B;", "int q = a / b; double d = (a * 1.0) / b;", "整数除法会截断；先乘 1.0 再除才有小数。"),
        new("分支", "如果 (分数 >= 60) { 输出(\"通过\"); } 否则 { 输出(\"补习\"); }", "if (score >= 60) { Console.WriteLine(\"通过\"); } else { Console.WriteLine(\"补习\"); }", "EPL 写「否则 如果」而不是 else if。"),
        new("循环", "循环 (计数 < 3) { 输出(计数); 计数++; }", "while (i < 3) { Console.WriteLine(i); i++; }", "EPL 另有 C循环 / 遍历 / 跳出 / 继续。"),
        new("数组", "整数[] 分数 = {68, 82, 95};", "int[] scores = { 68, 82, 95 };", "EPL 目前支持一维数组。"),
        new("集合", "List<string> 标签 = new List<string>(); 标签.Add(\"待检\");", "var tags = new List<string>(); tags.Add(\"待检\");", "EPL 只开放集合 API 的已支持子集。"),
        new("字符串", "文本 清理名 = 输入名.Trim();", "string clean = input.Trim();", "Trim/Replace/ToUpper/ToLower/Contains/IndexOf 可用。"),
        new("方法", "子程序 取得评价(分数) { 返回 \"合格\"; }", "static string Evaluate(int score) { return \"合格\"; }", "EPL 子程序对应 C# 方法，返回用「返回」。"),
        new("类与对象", "类 学习者 { ... } 学习者 甲 = new 学习者();", "public sealed class Learner { ... } var a = new Learner();", "EPL 支持类/接口子集，完整继承与多态用 C#。"),
        new("异常", "尝试 { 分数 = Convert.ToInt32(文本); } 捕获(异常 错误) { ... }", "try { score = Convert.ToInt32(text); } catch (Exception ex) { ... }", "EPL 用「尝试/捕获」，C# 用 try/catch。"),
        new("LINQ", "（EPL 不支持）", "var passed = scores.Where(s => s >= 60).Select(s => s.ToString());", "Lambda 查询表达式是 C# 专属；EPL 课程明确标注。"),
        new("异步", "（EPL 不支持）", "await File.WriteAllTextAsync(path, text, token);", "async/await 与取消令牌只在 C# 路径教学。"),
        new("泛型", "（EPL 不支持定义）", "static T First<T>(IEnumerable<T> items) => items.First();", "EPL 可声明部分 List<T>，但不能定义泛型方法/类。"),
        new("窗口", "窗体由设计器 JSON + forms/<Name>.e 生成", "窗口设计器 JSON + 构建期 partial + C# code-behind", "两条路径共用同一设计文档格式，代码页语言不同。")
    };

    public static TranslationEntry? Find(string topic)
        => Entries.FirstOrDefault(e => string.Equals(e.Topic, topic, StringComparison.OrdinalIgnoreCase));

    public static int Count => Entries.Count;

    public static string DescribeBoundary()
        => "EPL 是编译为 C# 的中文风格子集：变量、运算、分支、循环、一维数组、基础 List、方法、类/接口子集和异常处理可用；LINQ 表达式、泛型定义、async/await、反射与完整 .NET API 应走 C# 独立路径。";

    public static bool IsComplete()
        => Entries.All(e => !string.IsNullOrWhiteSpace(e.Epl)
                        && !string.IsNullOrWhiteSpace(e.CSharp)
                        && !string.IsNullOrWhiteSpace(e.Note));
}
