using EplStudio.Language.Editor;
using Xunit;

namespace EplStudio.Tests;

public class CodeGuideAnalyzerTests
{
    [Fact]
    public void Analyze_BuildsNestedGuidesAcrossElseOnSameLine()
    {
        const string source = "如果 (真) {\n    输出(1);\n} 否则 {\n    循环 (真) {\n        输出(2);\n    }\n}\n";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: true, indentationSize: 4);

        Assert.Collection(
            analysis.Blocks.OrderBy(span => span.OpenLine),
            outer =>
            {
                Assert.Equal(1, outer.OpenLine);
                Assert.Equal(3, outer.EndLine);
                Assert.True(outer.HasClosingBrace);
                Assert.Equal(0, outer.Level);
            },
            otherwise =>
            {
                Assert.Equal(3, otherwise.OpenLine);
                Assert.Equal(7, otherwise.EndLine);
                Assert.Equal(0, otherwise.Level);
            },
            loop =>
            {
                Assert.Equal(4, loop.OpenLine);
                Assert.Equal(6, loop.EndLine);
                Assert.Equal(1, loop.Level);
            });

        CodeBlockGuideSpan? activeElse = CodeGuideAnalyzer.FindInnermostBlockAt(analysis, lineNumber: 3, visualColumn: 6);
        Assert.NotNull(activeElse);
        Assert.Equal(3, activeElse.OpenLine);
        Assert.Null(CodeGuideAnalyzer.FindInnermostBlockAt(analysis, lineNumber: 3, visualColumn: 2));
    }

    [Fact]
    public void Analyze_为新增循环结构绘制控制块引导线()
    {
        const string source = "遍历(整数 项目 in 数组) {\n    执行 {\n        输出(项目);\n    } 循环(假);\n    C循环(;;) {\n        跳出;\n    }\n}";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: true, indentationSize: 4);

        Assert.Equal(new[] { 1, 2, 5 }, analysis.Blocks.OrderBy(span => span.OpenLine).Select(span => span.OpenLine));
    }

    [Fact]
    public void Analyze_识别易语言模式中的CSharp控制结构别名()
    {
        const string source = "while (ready) {\n    for (;;) {\n        do {\n            Work();\n        } while (false);\n    }\n}";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: true, indentationSize: 4);

        Assert.Equal(new[] { 1, 2, 3 }, analysis.Blocks.OrderBy(span => span.OpenLine).Select(span => span.OpenLine));
    }

    [Fact]
    public void Analyze_IgnoresBracesInsideStringsAndComments()
    {
        const string source = "如果 (真) {\n    输出(\"{ }\"); // }\n    ' {\n}\n";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: true, indentationSize: 4);

        CodeBlockGuideSpan span = Assert.Single(analysis.Blocks);
        Assert.Equal(1, span.OpenLine);
        Assert.Equal(4, span.EndLine);
    }

    [Fact]
    public void Analyze_ContinuesIndentGuidesAcrossBlankLinesAndExpandsTabs()
    {
        const string source = "if {\n\tvalue();\n\n\tother();\n}\n";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: false, indentationSize: 4);

        Assert.Equal(1, analysis.IndentationLevels[1]);
        Assert.Equal(1, analysis.IndentationLevels[2]);
        Assert.Equal(1, analysis.IndentationLevels[3]);

        CodeBlockGuideSpan block = Assert.Single(analysis.Blocks);
        Assert.Equal(3, block.OpenBraceVisualColumn);
        Assert.Equal(4, block.GuideVisualColumn);
        Assert.Equal(0, block.ClosingBraceVisualColumn);

        CodeGuideAnalysis tabColumns = CodeGuideAnalyzer.Analyze("\tif {\n\t\twork();\n\t}\n", isEpl: false, indentationSize: 4);
        CodeBlockGuideSpan tabbedBlock = Assert.Single(tabColumns.Blocks);
        Assert.Equal(7, tabbedBlock.OpenBraceVisualColumn);
        Assert.Equal(8, tabbedBlock.GuideVisualColumn);
        Assert.Equal(4, tabbedBlock.ClosingBraceVisualColumn);
    }

    [Fact]
    public void Analyze_ExcludesNonControlBracesButMatchesNestedControlScopes()
    {
        const string source = "class C {\n    void M() {\n        if (ready) {\n            var item = new Item {\n                Value = 1\n            };\n            Work();\n        }\n    }\n}";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze(source, isEpl: false, indentationSize: 4);

        CodeBlockGuideSpan block = Assert.Single(analysis.Blocks);
        Assert.Equal(3, block.OpenLine);
        Assert.Equal(8, block.EndLine);
        Assert.Equal(0, block.Level);

        CodeGuideAnalysis crlfAnalysis = CodeGuideAnalyzer.Analyze("if (ready)\r\n{\r\n    Work();\r\n}\r\n", isEpl: false, indentationSize: 4);
        CodeBlockGuideSpan crlfBlock = Assert.Single(crlfAnalysis.Blocks);
        Assert.Equal(2, crlfBlock.OpenLine);
        Assert.Equal(4, crlfBlock.EndLine);
    }

    [Fact]
    public void Analyze_ExtendsUnclosedBlockToEndOfDocument()
    {
        CodeGuideAnalysis analysis = CodeGuideAnalyzer.Analyze("if {\n    value();", isEpl: false, indentationSize: 4);

        CodeBlockGuideSpan span = Assert.Single(analysis.Blocks);
        Assert.Equal(1, span.OpenLine);
        Assert.Equal(2, span.EndLine);
        Assert.False(span.HasClosingBrace);
    }

    [Fact]
    public void AnalyzeXml_BuildsNestedElementGuidesAndIgnoresMarkupInsideComments()
    {
        const string source = "<Root>\n  <!-- <Ignored> -->\n  <Panel>\n    <Button Content=\"a > b\" />\n  </Panel>\n</Root>";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.AnalyzeXml(source, indentationSize: 2);

        Assert.Collection(
            analysis.Blocks.OrderBy(span => span.OpenLine),
            root =>
            {
                Assert.Equal(1, root.OpenLine);
                Assert.Equal(6, root.EndLine);
                Assert.Equal(0, root.Level);
                Assert.Equal(2, root.GuideVisualColumn);
                Assert.True(root.HasClosingBrace);
            },
            panel =>
            {
                Assert.Equal(3, panel.OpenLine);
                Assert.Equal(5, panel.EndLine);
                Assert.Equal(1, panel.Level);
                Assert.Equal(4, panel.GuideVisualColumn);
            });

        CodeBlockGuideSpan? active = CodeGuideAnalyzer.FindInnermostBlockAt(analysis, lineNumber: 4, visualColumn: 4);
        Assert.NotNull(active);
        Assert.Equal(3, active.OpenLine);
    }

    [Fact]
    public void AnalyzeXml_SupportsTabsAndKeepsIncompleteElementsGuided()
    {
        const string source = "<Root>\r\n\t<Child>\r\n\t\t<Leaf />";

        CodeGuideAnalysis analysis = CodeGuideAnalyzer.AnalyzeXml(source, indentationSize: 4);

        Assert.Collection(
            analysis.Blocks.OrderBy(span => span.OpenLine),
            root =>
            {
                Assert.Equal(1, root.OpenLine);
                Assert.Equal(3, root.EndLine);
                Assert.False(root.HasClosingBrace);
            },
            child =>
            {
                Assert.Equal(2, child.OpenLine);
                Assert.Equal(3, child.EndLine);
                Assert.False(child.HasClosingBrace);
                Assert.Equal(4, child.OpenBraceVisualColumn);
                Assert.Equal(8, child.GuideVisualColumn);
            });
    }
}
