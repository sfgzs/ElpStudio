using System.Text.RegularExpressions;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 「属性面板里的所有功能都允许使用代码控制」的契约测试：
/// 目录 → 设计值 → 运行时 API → 生成器输出 → IDE 属性面板 必须逐层一致。
/// </summary>
public sealed class DesignerPropertyCatalogTests
{
    /// <summary>属性面板 XAML 里每个 Form*Box 编辑器对应的目录 Key。</summary>
    private static readonly (string XamlName, string Key)[] FormEditors =
    {
        ("FormTitleBox", "标题"),
        ("FormIconPathBox", "窗体图标"),
        ("FormWidthBox", "画布宽度"),
        ("FormHeightBox", "画布高度"),
        ("FormBackgroundBox", "背景色"),
        ("FormWindowStyleBox", "窗口边框样式"),
        ("FormResizeModeBox", "窗口调整方式"),
        ("FormSizeToContentModeBox", "窗口尺寸策略"),
        ("FormCanvasHorizontalScrollBarBox", "画布水平滚动条"),
        ("FormCanvasVerticalScrollBarBox", "画布垂直滚动条"),
        ("FormMinWidthBox", "最小宽度"),
        ("FormMinHeightBox", "最小高度"),
        ("FormMaxWidthBox", "最大宽度"),
        ("FormMaxHeightBox", "最大高度"),
        ("FormStartupLocationBox", "启动位置"),
        ("FormLeftBox", "左侧位置"),
        ("FormTopBox", "顶部位置"),
        ("FormWindowStateBox", "启动状态"),
        ("FormTopmostBox", "窗口置顶"),
        ("FormShowInTaskbarBox", "在任务栏显示"),
    };

    // 窗体「事件」区不是属性，不参与目录覆盖断言。
    private static readonly HashSet<string> NonPropertyFormBoxes =
        new(StringComparer.Ordinal) { "FormEventTypeBox", "FormEventHandlerBox" };

    private static string RepositoryRoot()
    {
        string directory = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            directory = Path.GetFullPath(Path.Combine(directory, ".."));
            if (File.Exists(Path.Combine(directory, "src", "EplStudio.App", "MainWindow.xaml")))
                return directory;
        }
        throw new InvalidOperationException("未找到仓库根目录。");
    }

    [Fact]
    public void EveryFormPropertyEditorMapsToACodeControllableProperty()
    {
        string xaml = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "EplStudio.App", "MainWindow.xaml"));
        foreach ((string xamlName, string key) in FormEditors)
        {
            Assert.Contains("x:Name=\"" + xamlName + "\"", xaml);
            Assert.NotNull(DesignerPropertyCatalog.Find(key));
        }

        // 反向覆盖：XAML 里新增了 Form*Box 却没登记到目录时，测试必须失败。
        HashSet<string> xamlBoxes = Regex.Matches(xaml, @"x:Name=""(Form\w+Box)""")
            .Select(match => match.Groups[1].Value)
            .Where(name => !NonPropertyFormBoxes.Contains(name))
            .ToHashSet(StringComparer.Ordinal);
        HashSet<string> mapped = FormEditors.Select(item => item.XamlName).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(xamlBoxes.Except(mapped));
        Assert.Empty(mapped.Except(xamlBoxes));
    }

    [Fact]
    public void ReadDesignValuesCoversEveryCatalogKey()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Title = "代码控制演示",
            Width = 640,
            Height = 480,
            Topmost = true,
            SizeToContentMode = "Bogus",
            CanvasHorizontalScrollBarVisibility = "Visible",
        };

        Dictionary<string, string> values = DesignerPropertyCatalog.ReadDesignValues(form);

        HashSet<string> keys = DesignerPropertyCatalog.FormProperties.Select(spec => spec.Key).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(keys, values.Keys.ToHashSet(StringComparer.Ordinal));
        Assert.Equal("代码控制演示", values["标题"]);
        Assert.Equal("640", values["画布宽度"]);
        Assert.Equal("True", values["窗口置顶"]);
        Assert.Equal("Auto", values["窗口尺寸策略"]);
        Assert.Equal("Visible", values["画布水平滚动条"]);
        Assert.True(keys.Count >= 25);
    }

    [Theory]
    [InlineData("标题", "标题")]
    [InlineData("Title", "标题")]
    [InlineData("Width", "画布宽度")]
    [InlineData("SizeToContentMode", "窗口尺寸策略")]
    [InlineData("水平滚动条", "画布水平滚动条")]
    [InlineData("sizetocontentmode", "窗口尺寸策略")]
    [InlineData("未知属性", null)]
    public void ResolveHandlesChineseNamesAliasesAndCase(string input, string? expected)
        => Assert.Equal(expected, DesignerPropertyCatalog.Resolve(input));

    [Fact]
    public void TryNormalizeValidatesEveryKind()
    {
        DesignerPropertySpec enumSpec = DesignerPropertyCatalog.Find("窗口尺寸策略")!;
        Assert.True(DesignerPropertyCatalog.TryNormalize(enumSpec, "manual", out string manual, out _));
        Assert.Equal("Manual", manual);
        Assert.False(DesignerPropertyCatalog.TryNormalize(enumSpec, "Bogus", out _, out string enumError));
        Assert.Contains("Auto / Manual / Width / Height", enumError);

        DesignerPropertySpec numberSpec = DesignerPropertyCatalog.Find("画布宽度")!;
        Assert.True(DesignerPropertyCatalog.TryNormalize(numberSpec, "880.5", out string number, out _));
        Assert.Equal("880.5", number);
        Assert.False(DesignerPropertyCatalog.TryNormalize(numberSpec, "不是数字", out _, out _));

        DesignerPropertySpec boolSpec = DesignerPropertyCatalog.Find("窗口置顶")!;
        Assert.True(DesignerPropertyCatalog.TryNormalize(boolSpec, "真", out string boolean, out _));
        Assert.Equal("True", boolean);
        Assert.False(DesignerPropertyCatalog.TryNormalize(boolSpec, "maybe", out _, out _));

        DesignerPropertySpec colorSpec = DesignerPropertyCatalog.Find("背景色")!;
        Assert.False(DesignerPropertyCatalog.TryNormalize(colorSpec, "", out _, out string colorError));
        Assert.Contains("颜色", colorError);

        DesignerPropertySpec readOnlySpec = DesignerPropertyCatalog.Find("名称")!;
        Assert.False(DesignerPropertyCatalog.TryNormalize(readOnlySpec, "x", out _, out string readOnlyError));
        Assert.Contains("只读", readOnlyError);
    }

    [Fact]
    public void GeneratedDesignerExposesRuntimeControllerForEveryFormProperty()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "登记按钮", Text = "登记" },
                new() { Type = "TextBox", Name = "编号输入" },
            },
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("public EplDesignerPropertyController 设计器 { get; private set; }", source);
        Assert.Contains("public EplDesignerPropertyController Properties => 设计器;", source);
        Assert.Contains("internal global::System.Windows.Controls.Canvas 设计画布", source);
        Assert.Contains("internal global::System.Windows.Controls.ScrollViewer 画布滚动视图", source);
        Assert.Contains("internal global::System.Collections.Generic.Dictionary<string, global::System.Windows.FrameworkElement> 设计控件表", source);
        Assert.Contains("设计控件表[\"登记按钮\"] = this.登记按钮;", source);
        Assert.Contains("设计器 = new EplDesignerPropertyController(this, 设计画布, 画布滚动视图, 设计控件表,", source);

        // 运行时控制器模板全局只输出一次，多窗体工程不能重复定义类。
        Assert.Single(Regex.Matches(source, "public sealed class EplDesignerPropertyController").Cast<Match>());
    }

    [Fact]
    public void GeneratedRuntimeSourceCoversAllFormAndControlKeys()
    {
        var forms = new List<FormDefinition>
        {
            new() { Name = "MainForm" },
            new() { Name = "LoginForm" },
        };
        string source = DesignerFormCodeGenerator.Generate(forms);

        foreach (DesignerPropertySpec spec in DesignerPropertyCatalog.FormProperties)
        {
            Assert.Contains("[\"" + spec.Key + "\"] = ", source);       // 初始值快照
            Assert.Contains("[\"" + spec.Key + "\"] = \"" + spec.Kind + "\"", source); // 校验表 Kind
            Assert.Contains("case \"" + spec.Key + "\":", source);      // Get/Set 分支
        }
        foreach (DesignerPropertySpec spec in DesignerPropertyCatalog.ControlProperties)
            Assert.Contains("case \"" + spec.Key + "\":", source);      // GetControl/SetControl 分支

        Assert.Contains("private static readonly global::System.Collections.Generic.Dictionary<string, string> EplFormDescriptions", source);
        Assert.Contains("private static readonly global::System.Collections.Generic.Dictionary<string, string[]> EplFormAllowed", source);
        Assert.Single(Regex.Matches(source, "public sealed class EplDesignerPropertyController").Cast<Match>());
    }

    [Fact]
    public void GeneratedRuntimeSourceIsValidCSharpWithoutUnresolvedPlaceholders()
    {
        string source = DesignerFormCodeGenerator.Generate([new FormDefinition { Name = "MainForm" }]);
        Assert.DoesNotContain("{{CATALOG_TABLE}}", source);
        Assert.Contains("public void Set(string name, string value)", source);
        Assert.Contains("public string Get(string name)", source);
        Assert.Contains("public void SetControl(string control, string property, string value)", source);
        Assert.Contains("public string GetControl(string control, string property)", source);
        Assert.Contains("public void Reset()", source);
        Assert.Contains("public global::System.Windows.FrameworkElement Control(string name)", source);
    }
}
