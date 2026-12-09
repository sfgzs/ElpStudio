using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EplStudio.Language.Compiler;

/// <summary>属性值的校验类型。运行时控制器与 IDE 属性面板共用同一套规则。</summary>
public enum DesignerPropertyKind
{
    Text,
    Enum,
    Number,
    Boolean,
    Color,
    ReadOnly,
}

/// <summary>
/// 一项「可以用代码控制的属性」。Key 是学员在 code-behind 里使用的中文属性名，
/// Aliases 允许使用 FormDefinition 的英文字段名或简称；Allowed 只对 Enum 有效。
/// 这份目录是单一数据源：C# 设计器生成器的运行时 API、IDE 属性面板的代码提示、
/// 以及回归测试都从它派生，避免「面板里能改、代码却控制不到」的漂移。
/// </summary>
public sealed class DesignerPropertySpec
{
    public string Key { get; init; } = "";
    public string[] Aliases { get; init; } = Array.Empty<string>();
    public DesignerPropertyKind Kind { get; init; } = DesignerPropertyKind.Text;
    public string[] Allowed { get; init; } = Array.Empty<string>();
    public string Description { get; init; } = "";
    public string SampleValue { get; init; } = "";

    /// <summary>该属性对应的 code-behind 写法，属性面板直接展示给学员。</summary>
    public string CodeExample => $"设计器.Set(\"{Key}\", \"{SampleValue}\");";
}

/// <summary>
/// 属性面板全部窗体属性 + 控件通用属性的目录。
/// 与 MainWindow.xaml 的 Form*Box / Control*Box 一一对应；新增面板属性时必须同步这里，
/// 否则 DesignerPropertyCatalogTests 的覆盖断言会失败。
/// </summary>
public static class DesignerPropertyCatalog
{
    private static readonly DesignerPropertySpec[] FormSpecs =
    {
        new() { Key = "名称", Aliases = new[] { "Name", "FormName" }, Kind = DesignerPropertyKind.ReadOnly,
                Description = "窗体类名，编译期确定，运行时只读。", SampleValue = "MainForm" },
        new() { Key = "标题", Aliases = new[] { "Title", "窗口标题" }, Kind = DesignerPropertyKind.Text,
                Description = "窗口标题栏文字。", SampleValue = "生产看板" },
        new() { Key = "窗体图标", Aliases = new[] { "IconPath", "图标" }, Kind = DesignerPropertyKind.Text,
                Description = "窗口图标文件路径（相对程序目录）。", SampleValue = "resources/Icons/app.ico" },
        new() { Key = "画布宽度", Aliases = new[] { "Width", "宽度", "客户区宽度" }, Kind = DesignerPropertyKind.Number,
                Description = "设计画布宽度，即运行时客户区宽度。", SampleValue = "800" },
        new() { Key = "画布高度", Aliases = new[] { "Height", "高度", "客户区高度" }, Kind = DesignerPropertyKind.Number,
                Description = "设计画布高度，即运行时客户区高度。", SampleValue = "500" },
        new() { Key = "背景色", Aliases = new[] { "Background", "画布背景色", "CanvasBackground" }, Kind = DesignerPropertyKind.Color,
                Description = "设计画布的背景色（#AARRGGBB 或颜色名）。", SampleValue = "#FFF8F9FB" },
        new() { Key = "窗口背景色", Aliases = new[] { "WindowBackground", "窗体背景色" }, Kind = DesignerPropertyKind.Color,
                Description = "窗口本身的背景色，与画布背景色分开控制。", SampleValue = "#FFF0F2F5" },
        new() { Key = "窗口边框样式", Aliases = new[] { "WindowStyle", "边框样式" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "SingleBorderWindow", "None", "ToolWindow", "ThreeDBorderWindow" },
                Description = "标题栏与非客户区边框；None 为无边框。", SampleValue = "ToolWindow" },
        new() { Key = "窗口调整方式", Aliases = new[] { "ResizeMode", "调整方式" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "NoResize", "CanMinimize", "CanResize", "CanResizeWithGrip" },
                Description = "是否允许用户拖动调整窗口大小。", SampleValue = "CanResizeWithGrip" },
        new() { Key = "可调整大小", Aliases = new[] { "Resizable", "允许调整" }, Kind = DesignerPropertyKind.Boolean,
                Description = "窗口调整方式的快捷开关：true 为 CanResize，false 为 NoResize。", SampleValue = "true" },
        new() { Key = "窗口尺寸策略", Aliases = new[] { "SizeToContentMode", "尺寸策略", "SizeToContent" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "Auto", "Manual", "Width", "Height" },
                Description = "Auto 按画布自适应、Manual 固定外框、Width/Height 单向自适应。", SampleValue = "Manual" },
        new() { Key = "画布水平滚动条", Aliases = new[] { "CanvasHorizontalScrollBarVisibility", "水平滚动条", "HorizontalScrollBarVisibility" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "Auto", "Visible", "Hidden", "Disabled" },
                Description = "画布水平滚动条：按需 / 常显 / 隐藏可滚 / 禁用。", SampleValue = "Visible" },
        new() { Key = "画布垂直滚动条", Aliases = new[] { "CanvasVerticalScrollBarVisibility", "垂直滚动条", "VerticalScrollBarVisibility" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "Auto", "Visible", "Hidden", "Disabled" },
                Description = "画布垂直滚动条：按需 / 常显 / 隐藏可滚 / 禁用。", SampleValue = "Visible" },
        new() { Key = "最小宽度", Aliases = new[] { "MinWidth" }, Kind = DesignerPropertyKind.Number,
                Description = "窗口最小外框宽度。", SampleValue = "320" },
        new() { Key = "最小高度", Aliases = new[] { "MinHeight" }, Kind = DesignerPropertyKind.Number,
                Description = "窗口最小外框高度。", SampleValue = "240" },
        new() { Key = "最大宽度", Aliases = new[] { "MaxWidth" }, Kind = DesignerPropertyKind.Number,
                Description = "窗口最大外框宽度；0 表示不限。", SampleValue = "0" },
        new() { Key = "最大高度", Aliases = new[] { "MaxHeight" }, Kind = DesignerPropertyKind.Number,
                Description = "窗口最大外框高度；0 表示不限。", SampleValue = "0" },
        new() { Key = "启动位置", Aliases = new[] { "WindowStartupLocation" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "CenterScreen", "Manual", "CenterOwner" },
                Description = "窗口首次显示的位置。", SampleValue = "CenterOwner" },
        new() { Key = "左侧位置", Aliases = new[] { "Left", "X" }, Kind = DesignerPropertyKind.Number,
                Description = "手动定位时的窗口左边缘坐标。", SampleValue = "120" },
        new() { Key = "顶部位置", Aliases = new[] { "Top", "Y" }, Kind = DesignerPropertyKind.Number,
                Description = "手动定位时的窗口上边缘坐标。", SampleValue = "80" },
        new() { Key = "启动状态", Aliases = new[] { "WindowState", "窗口状态" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "Normal", "Maximized", "Minimized" },
                Description = "窗口启动与运行时的显示状态。", SampleValue = "Maximized" },
        new() { Key = "窗口置顶", Aliases = new[] { "Topmost" }, Kind = DesignerPropertyKind.Boolean,
                Description = "窗口是否始终位于其他窗口之上。", SampleValue = "true" },
        new() { Key = "在任务栏显示", Aliases = new[] { "ShowInTaskbar", "任务栏显示" }, Kind = DesignerPropertyKind.Boolean,
                Description = "窗口是否出现在任务栏。", SampleValue = "false" },
        new() { Key = "窗体透明度", Aliases = new[] { "Opacity", "透明度" }, Kind = DesignerPropertyKind.Number,
                Description = "整个窗口的不透明度，范围 0 到 1。", SampleValue = "0.9" },
        new() { Key = "主题", Aliases = new[] { "Theme" }, Kind = DesignerPropertyKind.Enum,
                Allowed = new[] { "浅色", "深色", "Light", "Dark" },
                Description = "整窗明暗主题，同时作用于画布与全部控件。", SampleValue = "深色" },
    };

    /// <summary>控件通用属性，供 设计器.SetControl / GetControl 使用。</summary>
    private static readonly DesignerPropertySpec[] ControlSpecs =
    {
        new() { Key = "名称", Aliases = new[] { "Name" }, Kind = DesignerPropertyKind.ReadOnly,
                Description = "控件字段名，编译期确定，运行时只读。", SampleValue = "按钮1" },
        new() { Key = "文本", Aliases = new[] { "Text", "内容", "Content" }, Kind = DesignerPropertyKind.Text,
                Description = "按钮/Label/TextBlock/TextBox 等显示的文字。", SampleValue = "开始采集" },
        new() { Key = "X", Aliases = new[] { "Left", "X位置" }, Kind = DesignerPropertyKind.Number,
                Description = "控件在画布上的左坐标。", SampleValue = "48" },
        new() { Key = "Y", Aliases = new[] { "Top", "Y位置" }, Kind = DesignerPropertyKind.Number,
                Description = "控件在画布上的上坐标。", SampleValue = "64" },
        new() { Key = "宽度", Aliases = new[] { "Width" }, Kind = DesignerPropertyKind.Number,
                Description = "控件宽度。", SampleValue = "160" },
        new() { Key = "高度", Aliases = new[] { "Height" }, Kind = DesignerPropertyKind.Number,
                Description = "控件高度。", SampleValue = "36" },
        new() { Key = "字体大小", Aliases = new[] { "FontSize" }, Kind = DesignerPropertyKind.Number,
                Description = "控件字体大小（8–48）。", SampleValue = "18" },
        new() { Key = "前景色", Aliases = new[] { "Foreground" }, Kind = DesignerPropertyKind.Color,
                Description = "控件前景色。", SampleValue = "#FF1F6FEB" },
        new() { Key = "背景色", Aliases = new[] { "Background" }, Kind = DesignerPropertyKind.Color,
                Description = "控件背景色。", SampleValue = "#FFFFF4E5" },
        new() { Key = "透明度", Aliases = new[] { "Opacity" }, Kind = DesignerPropertyKind.Number,
                Description = "控件不透明度，范围 0 到 1。", SampleValue = "0.8" },
        new() { Key = "可见", Aliases = new[] { "IsVisible", "Visible", "显示" }, Kind = DesignerPropertyKind.Boolean,
                Description = "控件是否可见。", SampleValue = "false" },
        new() { Key = "启用", Aliases = new[] { "IsEnabled", "Enabled" }, Kind = DesignerPropertyKind.Boolean,
                Description = "控件是否可交互。", SampleValue = "false" },
        new() { Key = "鼠标提示", Aliases = new[] { "ToolTip" }, Kind = DesignerPropertyKind.Text,
                Description = "鼠标悬停提示文字。", SampleValue = "点击后开始采集" },
        new() { Key = "Tab顺序", Aliases = new[] { "TabIndex" }, Kind = DesignerPropertyKind.Number,
                Description = "键盘 Tab 焦点顺序。", SampleValue = "3" },
        new() { Key = "Tab停靠", Aliases = new[] { "IsTabStop" }, Kind = DesignerPropertyKind.Boolean,
                Description = "控件是否参与 Tab 焦点。", SampleValue = "false" },
        new() { Key = "选中", Aliases = new[] { "IsChecked" }, Kind = DesignerPropertyKind.Boolean,
                Description = "CheckBox / RadioButton 的勾选状态。", SampleValue = "true" },
        new() { Key = "只读", Aliases = new[] { "IsReadOnly" }, Kind = DesignerPropertyKind.Boolean,
                Description = "TextBox / ComboBox 是否只读。", SampleValue = "true" },
        new() { Key = "值", Aliases = new[] { "Value" }, Kind = DesignerPropertyKind.Number,
                Description = "ProgressBar / Slider 的当前值。", SampleValue = "65" },
        new() { Key = "选中索引", Aliases = new[] { "SelectedIndex" }, Kind = DesignerPropertyKind.Number,
                Description = "ListBox / ComboBox / DataGrid 的选中行索引。", SampleValue = "1" },
        new() { Key = "下拉选项", Aliases = new[] { "Items", "选项" }, Kind = DesignerPropertyKind.Text,
                Description = "ListBox / ComboBox 的选项，竖线或逗号分隔。", SampleValue = "待处理|进行中|已完成" },
    };

    public static IReadOnlyList<DesignerPropertySpec> FormProperties => FormSpecs;
    public static IReadOnlyList<DesignerPropertySpec> ControlProperties => ControlSpecs;

    /// <summary>把中文名、别名、FormDefinition 字段名解析为规范 Key；找不到返回 null。</summary>
    public static string? Resolve(string name, bool control = false)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        IReadOnlyList<DesignerPropertySpec> specs = control ? ControlSpecs : FormSpecs;
        string trimmed = name.Trim();
        foreach (DesignerPropertySpec spec in specs)
        {
            if (string.Equals(spec.Key, trimmed, StringComparison.OrdinalIgnoreCase)) return spec.Key;
            foreach (string alias in spec.Aliases)
                if (string.Equals(alias, trimmed, StringComparison.OrdinalIgnoreCase)) return spec.Key;
        }
        return null;
    }

    public static DesignerPropertySpec? Find(string key, bool control = false)
    {
        string? resolved = Resolve(key, control);
        if (resolved is null) return null;
        IReadOnlyList<DesignerPropertySpec> specs = control ? ControlSpecs : FormSpecs;
        foreach (DesignerPropertySpec spec in specs)
            if (spec.Key == resolved) return spec;
        return null;
    }

    /// <summary>
    /// 校验并归一化属性值。Number 用 InvariantCulture；Enum 按允许值匹配（大小写不敏感）；
    /// Boolean 接受 true/false 与 真/假/是/否/1/0；Color 只做非空检查（BrushConverter 在运行时解析）。
    /// </summary>
    public static bool TryNormalize(DesignerPropertySpec spec, string? raw, out string normalized, out string error)
    {
        normalized = "";
        error = "";
        if (spec.Kind == DesignerPropertyKind.ReadOnly)
        {
            error = $"属性“{spec.Key}”是只读的，不能在运行期修改。";
            return false;
        }
        string value = (raw ?? "").Trim();
        switch (spec.Kind)
        {
            case DesignerPropertyKind.Enum:
                foreach (string allowed in spec.Allowed)
                    if (string.Equals(allowed, value, StringComparison.OrdinalIgnoreCase))
                    {
                        normalized = allowed;
                        return true;
                    }
                error = $"属性“{spec.Key}”的值“{value}”无效；可用值：{string.Join(" / ", spec.Allowed)}。";
                return false;
            case DesignerPropertyKind.Number:
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || !double.IsFinite(number))
                {
                    error = $"属性“{spec.Key}”需要有限数值，收到“{value}”。";
                    return false;
                }
                normalized = number.ToString("R", CultureInfo.InvariantCulture);
                return true;
            case DesignerPropertyKind.Boolean:
                if (value is "true" or "1" or "真" or "是" or "开") { normalized = "True"; return true; }
                if (value is "false" or "0" or "假" or "否" or "关") { normalized = "False"; return true; }
                error = $"属性“{spec.Key}”需要 true/false（也接受 真/假、是/否、1/0），收到“{value}”。";
                return false;
            case DesignerPropertyKind.Color:
                if (value.Length == 0)
                {
                    error = $"属性“{spec.Key}”需要颜色值，例如 #FFF8F9FB 或 LightBlue。";
                    return false;
                }
                normalized = value;
                return true;
            default:
                normalized = value;
                return true;
        }
    }

    /// <summary>
    /// 把 FormDefinition 的设计期取值按目录 Key 归一化成字符串。
    /// 生成器的初始值快照、IDE 属性面板的代码提示、回归测试共用这一份映射，
    /// 避免「面板显示的值」与「代码 API 读到的初始值」出现偏差。
    /// </summary>
    public static Dictionary<string, string> ReadDesignValues(FormDefinition form)
    {
        string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        string background = string.IsNullOrWhiteSpace(form.Background) ? "#FFF8F9FB" : form.Background;
        string style = form.WindowStyle switch
        {
            "None" or "SingleBorderWindow" or "ThreeDBorderWindow" or "ToolWindow" => form.WindowStyle,
            _ => "SingleBorderWindow"
        };
        string resize = string.IsNullOrWhiteSpace(form.ResizeMode)
            ? (form.Resizable ? "CanResize" : "NoResize")
            : form.ResizeMode;
        resize = resize switch
        {
            "NoResize" or "CanMinimize" or "CanResize" or "CanResizeWithGrip" => resize,
            _ => "CanResize"
        };
        string state = form.WindowState switch { "Minimized" or "Maximized" => form.WindowState, _ => "Normal" };
        string startup = form.WindowStartupLocation switch
        {
            "Manual" or "CenterScreen" or "CenterOwner" => form.WindowStartupLocation,
            _ => "CenterScreen"
        };
        string sizeMode = form.SizeToContentMode switch
        {
            "Auto" or "Manual" or "Width" or "Height" => form.SizeToContentMode,
            _ => "Auto"
        };
        string horizontal = form.CanvasHorizontalScrollBarVisibility switch
        {
            "Auto" or "Visible" or "Hidden" or "Disabled" => form.CanvasHorizontalScrollBarVisibility,
            _ => "Auto"
        };
        string vertical = form.CanvasVerticalScrollBarVisibility switch
        {
            "Auto" or "Visible" or "Hidden" or "Disabled" => form.CanvasVerticalScrollBarVisibility,
            _ => "Auto"
        };

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["名称"] = form.Name,
            ["标题"] = form.Title,
            ["窗体图标"] = form.IconPath,
            ["画布宽度"] = Number(form.Width),
            ["画布高度"] = Number(form.Height),
            ["背景色"] = background,
            ["窗口背景色"] = background,
            ["窗口边框样式"] = style,
            ["窗口调整方式"] = resize,
            ["可调整大小"] = resize == "NoResize" ? "False" : "True",
            ["窗口尺寸策略"] = sizeMode,
            ["画布水平滚动条"] = horizontal,
            ["画布垂直滚动条"] = vertical,
            ["最小宽度"] = Number(form.MinWidth),
            ["最小高度"] = Number(form.MinHeight),
            ["最大宽度"] = Number(form.MaxWidth),
            ["最大高度"] = Number(form.MaxHeight),
            ["启动位置"] = startup,
            ["左侧位置"] = Number(form.Left),
            ["顶部位置"] = Number(form.Top),
            ["启动状态"] = state,
            ["窗口置顶"] = form.Topmost ? "True" : "False",
            ["在任务栏显示"] = form.ShowInTaskbar ? "True" : "False",
            ["窗体透明度"] = "1",
            ["主题"] = "浅色",
        };
    }

    /// <summary>
    /// 生成注入到运行时控制器模板里的校验表源码。所有 Key 与别名都写入，
    /// 这样学员用中文名或 FormDefinition 英文字段名都能控制同一属性。
    /// </summary>
    public static string ToRuntimeSource()
    {
        var builder = new StringBuilder();
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string> EplFormKinds = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in FormSpecs)
        {
            EmitKind(builder, spec.Key, spec.Kind);
            foreach (string alias in spec.Aliases) EmitKind(builder, alias, spec.Kind);
        }
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string[]> EplFormAllowed = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in FormSpecs)
            if (spec.Kind == DesignerPropertyKind.Enum)
            {
                EmitAllowed(builder, spec.Key, spec.Allowed);
                foreach (string alias in spec.Aliases) EmitAllowed(builder, alias, spec.Allowed);
            }
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string> EplFormAliases = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in FormSpecs)
            foreach (string alias in spec.Aliases)
                builder.Append("            [").Append(Literal(alias)).Append("] = ").Append(Literal(spec.Key)).AppendLine(",");
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly string[] EplFormNames =");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in FormSpecs)
            builder.Append("            ").Append(Literal(spec.Key)).AppendLine(",");
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string> EplFormDescriptions = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in FormSpecs)
            builder.Append("            [").Append(Literal(spec.Key)).Append("] = ")
                .Append(Literal(spec.Description + (spec.Kind == DesignerPropertyKind.Enum ? " 可用值：" + string.Join(" / ", spec.Allowed) + "。" : "")))
                .AppendLine(",");
        builder.AppendLine("        };");

        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string> EplControlKinds = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in ControlSpecs)
        {
            EmitKind(builder, spec.Key, spec.Kind);
            foreach (string alias in spec.Aliases) EmitKind(builder, alias, spec.Kind);
        }
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string[]> EplControlAllowed = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in ControlSpecs)
            if (spec.Kind == DesignerPropertyKind.Enum)
            {
                EmitAllowed(builder, spec.Key, spec.Allowed);
                foreach (string alias in spec.Aliases) EmitAllowed(builder, alias, spec.Allowed);
            }
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly global::System.Collections.Generic.Dictionary<string, string> EplControlAliases = new()");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in ControlSpecs)
            foreach (string alias in spec.Aliases)
                builder.Append("            [").Append(Literal(alias)).Append("] = ").Append(Literal(spec.Key)).AppendLine(",");
        builder.AppendLine("        };");
        builder.AppendLine("        private static readonly string[] EplControlPropertyNames =");
        builder.AppendLine("        {");
        foreach (DesignerPropertySpec spec in ControlSpecs)
            builder.Append("            ").Append(Literal(spec.Key)).AppendLine(",");
        builder.AppendLine("        };");
        return builder.ToString();
    }

    private static void EmitKind(StringBuilder builder, string key, DesignerPropertyKind kind)
        => builder.Append("            [").Append(Literal(key)).Append("] = ").Append(Literal(kind.ToString())).AppendLine(",");

    private static void EmitAllowed(StringBuilder builder, string key, string[] allowed)
    {
        builder.Append("            [").Append(Literal(key)).Append("] = new[] { ");
        for (int i = 0; i < allowed.Length; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(Literal(allowed[i]));
        }
        builder.AppendLine(" },");
    }

    private static string Literal(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (char character in value)
        {
            switch (character)
            {
                case '\\': builder.Append("\\\\"); break;
                case '"': builder.Append("\\\""); break;
                case '\r': builder.Append("\\r"); break;
                case '\n': builder.Append("\\n"); break;
                case '\t': builder.Append("\\t"); break;
                default: builder.Append(character); break;
            }
        }
        builder.Append('"');
        return builder.ToString();
    }
}
