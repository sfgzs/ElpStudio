using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ReportFunctionsTests
{
    [Fact]
    public void ExportPagedText_CreatesDeterministicPagesWithChineseText()
    {
        var rows = new object[]
        {
            new object[] { "编号", "设备名" },
            new object[] { "1", "温度传感器" },
            new object[] { "2", "压力传感器" },
        };

        string text = ReportFunctions.ExportPagedText(rows, "设备台账", 2);

        Assert.Contains("设备台账  ·  第 1 / 2 页", text);
        Assert.Contains("编号  |  设备名", text);
        Assert.Contains("温度传感器", text);
        Assert.Contains("设备台账  ·  第 2 / 2 页", text);
    }

    [Fact]
    public void ExportCsv_EscapesCommaQuotesAndNewlinesAndNeverOverwrites()
    {
        string path = Path.Combine(Path.GetTempPath(), $"eplstudio-report-{Guid.NewGuid():N}.csv");
        var rows = new object[]
        {
            new object[] { "Name", "Value" },
            new object[] { "设备,甲", "含\"引号\"" },
        };
        try
        {
            string exported = ReportFunctions.ExportCsv(rows, path);

            Assert.Equal(path, exported);
            Assert.Contains("设备,甲", File.ReadAllText(path, new System.Text.UTF8Encoding(false)));
            Assert.Contains("\"含\"\"引号\"\"\"", File.ReadAllText(path, new System.Text.UTF8Encoding(false)));
            Assert.Throws<IOException>(() => ReportFunctions.ExportCsv(rows, path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportHtmlPreview_CreatesA4ChinesePagesAndEscapesHtml()
    {
        string path = Path.Combine(Path.GetTempPath(), $"eplstudio-report-{Guid.NewGuid():N}.html");
        var rows = new object[]
        {
            new object[] { "设备", "说明" },
            new object[] { "传感器", "<温度> & \"A\"" },
        };
        try
        {
            string exported = ReportFunctions.ExportHtmlPreview(rows, "设备台账", path, 1);

            Assert.Equal(path, exported);
            string html = File.ReadAllText(path, new System.Text.UTF8Encoding(false));
            Assert.Contains("size:A4 portrait", html);
            Assert.Contains("设备台账", html);
            Assert.Contains("&lt;温度&gt; &amp; &quot;A&quot;", html);
            Assert.Contains("第 2 / 2 页", html);
            Assert.Throws<IOException>(() => ReportFunctions.ExportHtmlPreview(rows, "设备台账", path, 1));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportFunctionsRejectInvalidShapesPageSizesAndLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportFunctions.ExportPagedText(new object[] { new object[] { "A" } }, "Report", 1001));
        Assert.Throws<ArgumentException>(() => ReportFunctions.ExportPagedText(new object[] { new object[] { "A" }, new object[] { "B", "C" } }, "Report", 25));
        Assert.Throws<ArgumentException>(() => ReportFunctions.ExportCsv(new object[] { new object[] { "A", "B" }, new object[] { "C" } }, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".csv")));
    }

    [Fact]
    public void EplReportCommandsTranspileToRuntimeApis()
    {
        var program = new Parser(new Lexer("变量 行 = [[\"编号\", \"设备\"], [\"1\", \"传感器\"]]; 文本 页面 = 分页报表文本(行, \"设备台账\", 25); 文本 预览 = 导出报表打印预览(行, \"设备台账\", \"report.html\", 25); 文本 路径 = 导出报表CSV(行, \"report.csv\");").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("ReportFunctions.ExportPagedText(", generated);
        Assert.Contains("ReportFunctions.ExportHtmlPreview(", generated);
        Assert.Contains("ReportFunctions.ExportCsv(", generated);

    }
}
