using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class DesignerFormCodeGeneratorTests
{
    [Fact]
    public void Generate_EmitsPartialWindowWithFieldsLayoutAndEventBindings()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Title = "设计器案例",
            Width = 520,
            Height = 360,
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "Button", Name = "登记按钮", Text = "登记", ClickHandler = "登记工单",
                    X = 20, Y = 40, Width = 120, Height = 32
                },
                new DesignerControlDefinition
                {
                    Type = "TextBox", Name = "设备输入", Text = "P-101",
                    TextChangedHandler = "输入变化", X = 20, Y = 10, Width = 180, Height = 28
                },
                new DesignerControlDefinition
                {
                    Type = "StatusBar", Name = "状态栏", Text = "就绪", X = 0, Y = 320, Width = 520, Height = 28
                }
            }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("public partial class MainForm : global::System.Windows.Window", source);
        Assert.Contains("internal global::System.Windows.Controls.Button 登记按钮;", source);
        Assert.Contains("internal global::System.Windows.Controls.TextBox 设备输入;", source);
        Assert.Contains("public void InitializeComponent()", source);
        Assert.Contains("this.Title = \"设计器案例\";", source);
        Assert.Contains("Canvas.LeftProperty, 20", source);
        Assert.Contains("Canvas.TopProperty, 40", source);
        // Canvas 附加属性需要严格 double；int 字面量会在运行时抛 ArgumentException。
        Assert.Contains("Canvas.LeftProperty, 20.0);", source);
        Assert.Contains("Canvas.TopProperty, 40.0);", source);
        Assert.Contains("Content = \"登记\"", source);
        Assert.Contains("this.登记按钮.Click += (_, _) => this.登记工单();", source);
        Assert.Contains("this.设备输入.TextChanged += (_, _) => this.输入变化();", source);
        Assert.Contains("画布滚动视图 = new global::System.Windows.Controls.ScrollViewer", source);
        Assert.Contains("this.Content = 画布滚动视图;", source);
    }

    [Fact]
    public void Generate_EscapesStringsAndSanitizesIdentifiers()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Title = "引号\"与\\反斜杠\n第二行",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "TextBlock", Name = "说明 文本", Text = "A\tB", X = 0, Y = 0
                }
            }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("this.Title = \"引号\\\"与\\\\反斜杠\\n第二行\";", source);
        Assert.Contains("说明_文本;", source);
        Assert.Contains("Text = \"A\\tB\"", source);
    }

    [Fact]
    public void Generate_RejectsUnsupportedControlWithClearMessage()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { new DesignerControlDefinition { Type = "OpcUaClient", Name = "Opc" } }
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => DesignerFormCodeGenerator.Generate([form]));
        Assert.Contains("暂不支持控件类型", exception.Message);
        Assert.Contains("OpcUaClient", exception.Message);
    }

    [Fact]
    public void Generate_IgnoresWindowLifecycleHandlers_ToAvoidDanglingCSharpCalls()
    {
        // 回归：设计器在打开/新建窗体时会无条件把 LoadedHandler 自动填成
        // "MainForm_InitializeWindow"（EPL 代码页子程序名）。C# code-behind 没有该方法，
        // 若照搬成 this.Loaded += ... => this.MainForm_InitializeWindow() 会触发 CS1061。
        // 窗口级事件必须被忽略并给出说明；控件级事件契约保持不变。
        var form = new FormDefinition
        {
            Name = "MainForm",
            LoadedHandler = "MainForm_InitializeWindow",
            ActivatedHandler = "窗口激活",
            DeactivatedHandler = "窗口失活",
            ContentRenderedHandler = "内容就绪",
            ClickHandler = "窗体单击",
            ClosingHandler = "关闭前确认",
            ClosedHandler = "已关闭",
            SizeChangedHandler = "尺寸变化",
            LocationChangedHandler = "位置变化",
            StateChangedHandler = "状态变化",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "Button", Name = "登记按钮", Text = "登记", ClickHandler = "登记工单"
                }
            }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        // 不产生任何指向 EPL 子程序名的 C# 方法调用，也不绑定窗口级事件。
        // 例外：生成器会订阅 ContentRendered 做内部尺寸策略（把 SizeToContent 恢复为
        // Manual），这是实现细节而非设计器处理器绑定；因此断言只禁止绑定到配置的 EPL 子程序。
        Assert.DoesNotContain("MainForm_InitializeWindow();", source);
        Assert.DoesNotContain("this.Loaded +=", source);
        Assert.DoesNotContain("this.Activated +=", source);
        Assert.DoesNotContain("this.Deactivated +=", source);
        Assert.DoesNotContain("this.ContentRendered += (_, _) => this.内容就绪();", source);
        Assert.DoesNotContain("this.内容就绪();", source);
        Assert.DoesNotContain("this.Closing +=", source);
        Assert.DoesNotContain("this.Closed +=", source);
        Assert.DoesNotContain("this.SizeChanged +=", source);
        Assert.DoesNotContain("this.LocationChanged +=", source);
        Assert.DoesNotContain("this.StateChanged +=", source);
        Assert.DoesNotContain("this.窗口激活();", source);
        Assert.DoesNotContain("this.关闭前确认();", source);

        // 生成代码要说明原因与替代做法，并列出被忽略的配置，避免静默丢失。
        Assert.Contains("窗口级生命周期事件不在 C# 生成代码中绑定", source);
        Assert.Contains("code-behind", source);
        Assert.Contains("Loaded += (_, _) => 初始化();", source);
        Assert.Contains("本次忽略的设计器窗口事件", source);
        Assert.Contains("Loaded(MainForm_InitializeWindow)", source);
        Assert.Contains("Closing(关闭前确认)", source);

        // 控件级事件仍是 C# 设计器案例的显式契约，不能一起被去掉。
        Assert.Contains("this.登记按钮.Click += (_, _) => this.登记工单();", source);
    }

    [Fact]
    public void Generate_WithDesignerAutoLoadedHook_EmitsNoMethodCall()
    {
        // 最小复现：只带设计器自动注入的一个钩子，也不得生成任何悬空调用。
        var form = new FormDefinition { Name = "MainForm", LoadedHandler = "MainForm_InitializeWindow" };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.DoesNotContain("this.MainForm_InitializeWindow", source);
        Assert.DoesNotContain("this.Loaded +=", source);
        Assert.Contains("public partial class MainForm", source);
        Assert.Contains("InitializeComponent()", source);
    }

    [Fact]
    public void Generate_WithUnimplementedControlHandler_EmitsNoDanglingCall()
    {
        // 回归：设计器双击「登记按钮」会把 ClickHandler 写成 EplStudio______Click
        //（中文控件名被正则全替换成下划线），并插入一个静态类空方法。生成器若盲目绑定
        // this.X() 就会引用不存在的方法，触发 CS1061；这里用用户报出的真实坏名字验证防御。
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "Button", Name = "登记按钮", Text = "登记",
                    ClickHandler = "EplStudio______Click"
                },
                new DesignerControlDefinition
                {
                    Type = "TextBox", Name = "设备输入", Text = "P-101",
                    TextChangedHandler = "EplStudio______TextChanged"
                }
            }
        };
        var implemented = new HashSet<string>(StringComparer.Ordinal);

        string source = DesignerFormCodeGenerator.Generate([form], implemented,
            out IReadOnlyList<string> missing);

        Assert.DoesNotContain("this.EplStudio______Click();", source);
        Assert.DoesNotContain("this.EplStudio______TextChanged();", source);
        Assert.DoesNotContain("this.登记按钮.Click +=", source);
        Assert.DoesNotContain("this.设备输入.TextChanged +=", source);
        Assert.Contains("尚未在窗体 partial 类中实现", source);
        Assert.Contains("private void EplStudio______Click()", source);
        Assert.Contains("CS1061", source);
        Assert.Equal(2, missing.Count);
        Assert.Contains(missing, item => item.Contains("EplStudio______Click"));
        Assert.Contains(missing, item => item.Contains("EplStudio______TextChanged"));
    }

    [Fact]
    public void Generate_WithImplementedControlHandler_StillBinds()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "Button", Name = "登记按钮", Text = "登记", ClickHandler = "登记工单"
                }
            }
        };
        var implemented = new HashSet<string>(StringComparer.Ordinal) { "登记工单" };

        string source = DesignerFormCodeGenerator.Generate([form], implemented,
            out IReadOnlyList<string> missing);

        Assert.Contains("this.登记按钮.Click += (_, _) => this.登记工单();", source);
        Assert.Empty(missing);
    }

    [Fact]
    public void Identifier_KeepsChineseCharacters()
    {
        // 设计器生成 handler 名时复用同一规则，避免中文控件名变成一串下划线。
        Assert.Equal("登记按钮", DesignerFormCodeGenerator.Identifier("登记按钮"));
        Assert.Equal("说明_文本", DesignerFormCodeGenerator.Identifier("说明 文本"));
        Assert.Equal("MainForm", DesignerFormCodeGenerator.Identifier("MainForm"));
    }

    [Fact]
    public void Generate_ButtonUsesClickEvent_NotMouseLeftButtonUp()
    {
        // 回归：ButtonBase 的类处理器把 MouseLeftButtonUp 标记为 Handled，之后添加的实例
        // 处理器收不到，导致程序能编译、窗口能启动，但按钮点了没有反应。按钮必须绑定
        // Click；Label 没有 Click 事件，仍保留 MouseLeftButtonUp。
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition { Type = "Button", Name = "提交按钮", ClickHandler = "提交表单" },
                new DesignerControlDefinition { Type = "Label", Name = "可点标签", ClickHandler = "标签点击" }
            }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("this.提交按钮.Click += (_, _) => this.提交表单();", source);
        Assert.Contains("this.可点标签.MouseLeftButtonUp += (_, _) => this.标签点击();", source);
        Assert.DoesNotContain("this.提交按钮.MouseLeftButtonUp +=", source);
    }

    [Fact]
    public void Generate_SizesWindowToContentToAvoidUnconditionalScrollbars()
    {
        // 回归：Window.Width/Height 是含标题栏与系统边框的“外框”尺寸，而 ScrollViewer
        // 的视口只有客户区大小。窗口外框恰好等于设计画布时，客户区比画布小约 33x56，
        // 水平/垂直滚动条会无条件出现，即使所有控件都在可见范围内。
        // EPL 窗口早已用 SizeToContent + ContentRendered 恢复 Manual 解决，C# 设计器
        // 生成器必须保持一致；小屏幕放不下时再降级为允许滚动。
        var form = new FormDefinition
        {
            Name = "MainForm", Width = 560, Height = 400, MinWidth = 520, MinHeight = 360,
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "TextBlock", Name = "说明", Text = "内容", X = 24, Y = 18, Width = 500, Height = 40
                }
            }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("this.SizeToContent = SizeToContent.WidthAndHeight;", source);
        Assert.Contains("this.ContentRendered += (_, _) => this.SizeToContent = SizeToContent.Manual;", source);
        Assert.Contains("SystemParameters.WorkArea.Width < 设计画布.Width + 48", source);
        Assert.Contains("HorizontalScrollBarVisibility = ScrollBarVisibility.Auto", source);
        Assert.Contains("VerticalScrollBarVisibility = ScrollBarVisibility.Auto", source);
    }

    [Fact]
    public void Generate_KeepsManualSizingForMaximizedWindow()
    {
        var form = new FormDefinition { Name = "MainForm", WindowState = "Maximized" };

        string source = DesignerFormCodeGenerator.Generate([form]);

        // 运行时控制器模板里也含 WidthAndHeight，断言必须只看窗体自身的生成语句。
        Assert.DoesNotContain("this.SizeToContent = SizeToContent.WidthAndHeight;", source);
        Assert.Contains("this.SizeToContent = SizeToContent.Manual;", source);
        Assert.DoesNotContain("this.ContentRendered += (_, _) => this.SizeToContent = SizeToContent.Manual;", source);
        Assert.DoesNotContain("SystemParameters.WorkArea.Width < 设计画布.Width + 48", source);
    }

    [Theory]
    [InlineData("Auto", "SizeToContent.WidthAndHeight", true)]
    [InlineData("Width", "SizeToContent.Width", true)]
    [InlineData("Height", "SizeToContent.Height", true)]
    [InlineData("Manual", "SizeToContent.Manual", false)]
    public void Generate_HonorsWindowSizingMode(string mode, string expected, bool restoresManual)
    {
        // 属性面板的「窗口尺寸策略」必须真的改变生成代码，而不是只存进 JSON。
        var form = new FormDefinition { Name = "MainForm", SizeToContentMode = mode };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("this.SizeToContent = " + expected + ";", source);
        if (restoresManual)
            Assert.Contains("this.ContentRendered += (_, _) => this.SizeToContent = SizeToContent.Manual;", source);
        else
            Assert.DoesNotContain("this.ContentRendered +=", source);
    }

    [Fact]
    public void Generate_HonorsCanvasScrollBarProperties()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            CanvasHorizontalScrollBarVisibility = "Disabled",
            CanvasVerticalScrollBarVisibility = "Visible"
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled", source);
        Assert.Contains("VerticalScrollBarVisibility = ScrollBarVisibility.Visible", source);
    }

    [Theory]
    [InlineData("Bogus", "Auto")]
    [InlineData("", "Auto")]
    [InlineData("Hidden", "Hidden")]
    public void Generate_FallsBackToAutoForInvalidScrollBarValue(string value, string expected)
    {
        var form = new FormDefinition { Name = "MainForm", CanvasHorizontalScrollBarVisibility = value };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("HorizontalScrollBarVisibility = ScrollBarVisibility." + expected, source);
    }

    [Fact]
    public void Generate_DefaultPropertiesKeepAutoSizingBehavior()
    {
        // 旧工程 JSON 没有新字段，反序列化得到默认 Auto：行为必须与本次改动前一致。
        var form = new FormDefinition { Name = "MainForm", Width = 560, Height = 400 };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("this.SizeToContent = SizeToContent.WidthAndHeight;", source);
        Assert.Contains("this.ContentRendered += (_, _) => this.SizeToContent = SizeToContent.Manual;", source);
        Assert.Contains("HorizontalScrollBarVisibility = ScrollBarVisibility.Auto", source);
        Assert.Contains("VerticalScrollBarVisibility = ScrollBarVisibility.Auto", source);
        Assert.Contains("SystemParameters.WorkArea.Width < 设计画布.Width + 48", source);
    }
}
