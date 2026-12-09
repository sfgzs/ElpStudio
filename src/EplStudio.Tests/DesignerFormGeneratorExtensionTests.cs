using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 第 12 阶段：设计器生成器扩展到 ListBox/ComboBox/CheckBox/DataGrid 后的回归测试。
/// 重点覆盖新控件字段、Items 拆分、列绑定、事件类型与 Button=Click 契约。
/// </summary>
public sealed class DesignerFormGeneratorExtensionTests
{
    private static DesignerControlDefinition Control(string type, string name) => new()
    {
        Type = type,
        Name = name,
        Text = "示例",
        X = 10,
        Y = 20,
        Width = 100,
        Height = 30
    };

    [Fact]
    public void Generate_EmitsNewControlFieldsItemsAndDataGridColumns()
    {
        var combo = Control("ComboBox", "状态筛选");
        combo.Items = "全部|待处理|已完成";
        var list = Control("ListBox", "工单列表");
        list.Items = "甲,乙\n丙";
        var check = Control("CheckBox", "仅显示未完成");
        var grid = Control("DataGrid", "工单表格");
        grid.DataGridColumns.Add(new DesignerDataGridColumnDefinition { Header = "设备编号" });
        grid.DataGridColumns.Add(new DesignerDataGridColumnDefinition { Header = "状态" });

        var form = new FormDefinition
        {
            Name = "MainForm",
            Width = 600,
            Height = 400,
            Controls = { combo, list, check, grid }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("internal global::System.Windows.Controls.ComboBox 状态筛选;", source);
        Assert.Contains("internal global::System.Windows.Controls.ListBox 工单列表;", source);
        Assert.Contains("internal global::System.Windows.Controls.CheckBox 仅显示未完成;", source);
        Assert.Contains("internal global::System.Windows.Controls.DataGrid 工单表格;", source);
        Assert.Contains("Items = { \"全部\", \"待处理\", \"已完成\" }", source);
        Assert.Contains("\"丙\"", source);
        Assert.Contains("AutoGenerateColumns = false", source);
        Assert.Contains("new global::System.Windows.Controls.DataGridTextColumn { Header = \"设备编号\", Binding = new global::System.Windows.Data.Binding(\"设备编号\") }", source);
        Assert.Contains("Binding(\"状态\")", source);
        Assert.Contains("Content = \"示例\"", source); // CheckBox 用 Content
    }

    [Fact]
    public void Generate_DoesNotEmitFontSizeForBorder()
    {
        // Border 继承 Decorator，没有 Control.FontSize；早期生成器无条件输出 FontSize 会触发 CS0117。
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { Control("Border", "趋势容器") }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("new global::System.Windows.Controls.Border", source);
        // 只检查控件对象初始化器；运行时控制器模板里也有 FontSize 属性名，不能全文禁止。
        Assert.DoesNotContain(", FontSize = ", source);
    }

    [Fact]
    public void Generate_UsesDoubleLiteralsForCanvasCoordinates()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { Control("CheckBox", "选项") }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.Contains("Canvas.LeftProperty, 10.0", source);
        Assert.Contains("Canvas.TopProperty, 20.0", source);
    }

    [Fact]
    public void Generate_BindsNewEventsAndOnlyConnectsDeclaredHandlers()
    {
        var combo = Control("ComboBox", "状态筛选");
        combo.SelectionChangedHandler = "筛选变更";
        var check = Control("CheckBox", "仅显示未完成");
        check.ChangedHandler = "过滤变更";
        var grid = Control("DataGrid", "工单表格");
        grid.SelectionChangedHandler = "选中变更";
        var button = Control("Button", "登记按钮");
        button.ClickHandler = "登记工单";
        var label = Control("Label", "可点标签");
        label.ClickHandler = "标签点击";

        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls = { combo, check, grid, button, label }
        };

        string all = DesignerFormCodeGenerator.Generate([form]);
        // Button 仍绑 Click（不是 MouseLeftButtonUp），Label 仍绑 MouseLeftButtonUp。
        Assert.Contains("this.登记按钮.Click += (_, _) => this.登记工单();", all);
        Assert.Contains("this.可点标签.MouseLeftButtonUp += (_, _) => this.标签点击();", all);
        Assert.Contains("this.状态筛选.SelectionChanged += (_, _) => this.筛选变更();", all);
        Assert.Contains("this.工单表格.SelectionChanged += (_, _) => this.选中变更();", all);
        // CheckBox 用 Click，勾选与取消勾选都能触发，读取 IsChecked 即可。
        Assert.Contains("this.仅显示未完成.Click += (_, _) => this.过滤变更();", all);

        var declared = new HashSet<string> { "筛选变更", "选中变更" };
        string partial = DesignerFormCodeGenerator.Generate([form], declared, out var missing);

        Assert.Contains("this.筛选变更();", partial);
        Assert.Contains("this.选中变更();", partial);
        Assert.DoesNotContain("this.过滤变更();", partial);
        Assert.DoesNotContain("this.登记工单();", partial);
        Assert.DoesNotContain("this.标签点击();", partial);
        Assert.Equal(3, missing.Count);
    }

    [Fact]
    public void Generate_KeepsWindowEventsAsCommentsOnly()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            LoadedHandler = "MainForm_InitializeWindow",
            ClosingHandler = "窗口关闭",
            Controls = { Control("Button", "按钮") }
        };

        string source = DesignerFormCodeGenerator.Generate([form]);

        Assert.DoesNotContain("this.Loaded +=", source);
        Assert.DoesNotContain("this.MainForm_InitializeWindow();", source);
        Assert.Contains("窗口级生命周期事件不在 C# 生成代码中绑定", source);
    }

    [Fact]
    public void Identifier_KeepsChineseAndNormalizesInvalidCharacters()
    {
        Assert.Equal("登记按钮", DesignerFormCodeGenerator.Identifier("登记按钮"));
        Assert.Equal("设备_编号", DesignerFormCodeGenerator.Identifier("设备 编号"));
        Assert.Equal("_1号", DesignerFormCodeGenerator.Identifier("1号"));
        Assert.Equal("_", DesignerFormCodeGenerator.Identifier("  "));
    }
}
