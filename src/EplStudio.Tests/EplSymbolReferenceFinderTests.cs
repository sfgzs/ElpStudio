using EplStudio.Language.Diagnostics;
using Xunit;

namespace EplStudio.Tests;

public class EplSymbolReferenceFinderTests
{
    [Fact]
    public void FindReferences_FindsExactIdentifiersButSkipsCommentsAndStrings()
    {
        var sources = new Dictionary<string, string>
        {
            ["main.e"] = "子程序 加倍(n) { 返回 n * 2; }\n变量 结果 = 加倍(21);\n输出(\"加倍\");\n' 加倍(1)\n",
        };

        IReadOnlyList<EplSymbolReference> references = EplSymbolReferenceFinder.FindReferences(sources, "加倍");

        Assert.Equal(2, references.Count);
        Assert.Contains(references, reference => reference.IsDeclaration && reference.Line == 1);
        Assert.Contains(references, reference => !reference.IsDeclaration && reference.Line == 2);
    }

    [Fact]
    public void FindReferences_SearchesAcrossCodePages()
    {
        var sources = new Dictionary<string, string>
        {
            ["main.e"] = "变量 结果 = 计算(2);",
            ["forms\\Settings.e"] = "子程序 计算(n) { 返回 n; }",
        };

        IReadOnlyList<EplSymbolReference> references = EplSymbolReferenceFinder.FindReferences(sources, "计算");

        Assert.Equal(2, references.Count);
        Assert.Contains(references, reference => reference.FilePath == "main.e");
        Assert.Contains(references, reference => reference.FilePath == "forms\\Settings.e" && reference.IsDeclaration);
    }
}
