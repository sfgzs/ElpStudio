using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplSubprogramRenamerTests
{
    [Fact]
    public void Rename_UpdatesDeclarationAndCallsButSkipsCommentsAndStrings()
    {
        var sources = new Dictionary<string, string>
        {
            ["main.e"] = "子程序 计算(n) { 返回 n; }\n变量 结果 = 计算(2);\n输出(计算);\n输出(\"计算(2)\");\n' 计算(3)\n",
        };

        EplRenameResult result = EplSubprogramRenamer.Rename(sources, "计算", "求和");

        Assert.Equal(2, result.RenamedOccurrences);
        Assert.Equal("子程序 求和(n) { 返回 n; }\n变量 结果 = 求和(2);\n输出(计算);\n输出(\"计算(2)\");\n' 计算(3)\n", result.UpdatedSources["main.e"]);
    }

    [Fact]
    public void Rename_UpdatesCallsAcrossCodePagesButLeavesNonEplSourcesAlone()
    {
        var sources = new Dictionary<string, string>
        {
            ["main.e"] = "变量 结果 = 计算(2);",
            ["forms\\Settings.e"] = "子程序 计算(n) { 返回 计算(n - 1); }",
            ["notes.txt"] = "计算(2)",
        };

        EplRenameResult result = EplSubprogramRenamer.Rename(sources, "计算", "递归计算");

        Assert.Equal(3, result.RenamedOccurrences);
        Assert.Equal("变量 结果 = 递归计算(2);", result.UpdatedSources["main.e"]);
        Assert.Equal("子程序 递归计算(n) { 返回 递归计算(n - 1); }", result.UpdatedSources["forms\\Settings.e"]);
        Assert.Equal("计算(2)", result.UpdatedSources["notes.txt"]);
    }

    [Fact]
    public void Rename_RejectsMissingOrAmbiguousDeclarations()
    {
        Assert.Throws<InvalidOperationException>(() => EplSubprogramRenamer.Rename(
            new Dictionary<string, string> { ["main.e"] = "变量 结果 = 计算(2);" }, "计算", "求和"));
        Assert.Throws<InvalidOperationException>(() => EplSubprogramRenamer.Rename(
            new Dictionary<string, string>
            {
                ["main.e"] = "子程序 计算() { 返回; }",
                ["other.e"] = "子程序 计算() { 返回; }",
            }, "计算", "求和"));
        Assert.Throws<ArgumentException>(() => EplSubprogramRenamer.Rename(
            new Dictionary<string, string> { ["main.e"] = "子程序 计算() { 返回; }" }, "计算", "输出"));
    }
}
