using System;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

/// <summary>
/// 设计画布上「运行时窗口外观」的静态模拟规则。
///
/// 设计画布的尺寸（FormDefinition.Width/Height）是运行时 Canvas 的尺寸，也就是
/// ScrollViewer 的 Extent；而客户区视口取决于窗口尺寸策略：
///   Auto   —— SizeToContent=WidthAndHeight，窗口外框撑到 Canvas+非客户区，客户区恰好等于画布；
///   Width  —— 仅宽度自适应，高度仍是固定外框，客户区高度要扣掉标题栏/边框；
///   Height —— 仅高度自适应，宽度仍是固定外框，客户区宽度要扣掉左右边框；
///   Manual —— 外框固定为画布尺寸，客户区 = 画布 - 非客户区，于是两个方向都会超出。
///
/// 这正好解释了「窗口外框与画布设成同一个值就必然出现横拉/下拉」的现象：
/// 只要把策略改成 Auto，预览里的滚动条就应当立刻消失。
///
/// 本类只做纯计算、不引用任何 WPF 类型，便于非 Windows 目标的测试工程直接链接。
/// </summary>
public static class DesignerScrollBarPreviewRules
{
    /// <summary>窗口左右非客户区边框合计宽度（DIP，约值，随 DPI/主题变化）。</summary>
    public const double NonClientWidth = 16;

    /// <summary>窗口标题栏 + 上下非客户区边框合计高度（DIP，约值）。</summary>
    public const double NonClientHeight = 39;

    /// <summary>WPF 滚动条轨道厚度（DIP）。</summary>
    public const double ScrollBarThickness = 17;

    public readonly record struct PreviewState(
        bool ShowHorizontal,
        bool ShowVertical,
        double ViewportWidth,
        double ViewportHeight,
        double HorizontalThumbFraction,
        double VerticalThumbFraction,
        string StrategyLabel,
        string Hint);

    /// <summary>
    /// 计算设计预览里应显示的滚动条与策略说明。
    /// contentWidth/contentHeight 是控件内容边界，仅用于提示；ScrollViewer 的滚动范围
    /// 由固定尺寸的 Canvas 决定，超出 Canvas 的控件不会被滚动条带到。
    /// </summary>
    public static PreviewState Resolve(FormDefinition form, double contentWidth, double contentHeight)
    {
        ArgumentNullException.ThrowIfNull(form);

        string mode = NormalizeMode(form.SizeToContentMode);
        bool forcedManual = form.WindowState is "Maximized" or "Minimized";
        bool autoWidth = !forcedManual && mode is "Auto" or "Width";
        bool autoHeight = !forcedManual && mode is "Auto" or "Height";

        double canvasWidth = Math.Max(0, form.Width);
        double canvasHeight = Math.Max(0, form.Height);
        double viewportWidth = Math.Max(0, canvasWidth - (autoWidth ? 0 : NonClientWidth));
        double viewportHeight = Math.Max(0, canvasHeight - (autoHeight ? 0 : NonClientHeight));
        // ScrollViewer 的 Content 是固定尺寸的 Canvas，Extent 恒等于画布尺寸。
        double extentWidth = canvasWidth;
        double extentHeight = canvasHeight;

        string horizontalMode = NormalizeVisibility(form.CanvasHorizontalScrollBarVisibility);
        string verticalMode = NormalizeVisibility(form.CanvasVerticalScrollBarVisibility);

        // WPF ScrollViewer 会连锁布局：先按无滚动条测量，出现一条后视口被占去 17px，
        // 可能反过来触发另一条。迭代到稳定即可（最多 3 轮，实际 2 轮就收敛）。
        bool showHorizontal = false, showVertical = false;
        for (int iteration = 0; iteration < 3; iteration++)
        {
            double availableWidth = Math.Max(0, viewportWidth - (showVertical ? ScrollBarThickness : 0));
            double availableHeight = Math.Max(0, viewportHeight - (showHorizontal ? ScrollBarThickness : 0));
            bool nextHorizontal = ShouldShow(horizontalMode, extentWidth, availableWidth);
            bool nextVertical = ShouldShow(verticalMode, extentHeight, availableHeight);
            if (nextHorizontal == showHorizontal && nextVertical == showVertical) break;
            showHorizontal = nextHorizontal;
            showVertical = nextVertical;
        }

        string label = forcedManual ? "固定外框（最大化/最小化）" : mode switch
        {
            "Manual" => "固定外框尺寸",
            "Width" => "仅宽度自适应",
            "Height" => "仅高度自适应",
            _ => "按画布自动调整",
        };

        string hint = BuildHint(mode, forcedManual, horizontalMode, verticalMode,
            showHorizontal, showVertical, contentWidth, contentHeight, canvasWidth, canvasHeight);

        return new PreviewState(
            showHorizontal,
            showVertical,
            viewportWidth,
            viewportHeight,
            ThumbFraction(viewportWidth, extentWidth),
            ThumbFraction(viewportHeight, extentHeight),
            label,
            hint);
    }

    private static bool ShouldShow(string mode, double extent, double viewport) => mode switch
    {
        // Visible 始终显示（即使内容没有超出，滑块会占满轨道）；
        // Hidden / Disabled 都不画滚动条，区别只在运行期是否允许程序化滚动。
        "Visible" => true,
        "Auto" => extent > viewport + 0.5,
        _ => false,
    };

    private static double ThumbFraction(double viewport, double extent)
    {
        if (extent <= 0) return 1;
        return Math.Clamp(viewport / extent, 0.08, 1);
    }

    private static string BuildHint(
        string mode, bool forcedManual, string horizontalMode, string verticalMode,
        bool showHorizontal, bool showVertical,
        double contentWidth, double contentHeight, double canvasWidth, double canvasHeight)
    {
        string sizePart = forcedManual
            ? "最大化/最小化窗口按固定外框处理，客户区比画布小 16×39。"
            : mode switch
            {
                "Manual" => "外框固定为画布尺寸，客户区比画布小 16×39，运行时会出现滚动条。",
                "Width" => "宽度自适应、高度固定，垂直方向客户区比画布小 39。",
                "Height" => "高度自适应、宽度固定，水平方向客户区比画布小 16。",
                _ => "窗口自动撑到画布 + 非客户区，客户区恰好等于画布，初始不需要滚动条。",
            };

        string barPart = (showHorizontal || showVertical)
            ? "预览中显示滚动条：" + (showHorizontal ? "水平 " : "") + (showVertical ? "垂直" : "") + "。"
            : "预览中无滚动条。";
        if (horizontalMode == "Hidden" || verticalMode == "Hidden")
            barPart += " Hidden 不画轨道，但运行期仍可程序化滚动。";
        if (horizontalMode == "Disabled" || verticalMode == "Disabled")
            barPart += " Disabled 不画轨道，超出的画布内容会被裁剪。";

        double overflowX = Math.Max(0, contentWidth - canvasWidth);
        double overflowY = Math.Max(0, contentHeight - canvasHeight);
        if (overflowX > 0.5 || overflowY > 0.5)
        {
            barPart += " 注意：有控件超出画布 "
                + overflowX.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "×"
                + overflowY.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                + "，滚动范围由画布尺寸决定，超出部分不会被滚动条带到，请增大画布或移动控件。";
        }

        return sizePart + barPart;
    }

    private static string NormalizeMode(string? value) => value switch
    {
        "Auto" or "Manual" or "Width" or "Height" => value,
        _ => "Auto",
    };

    private static string NormalizeVisibility(string? value) => value switch
    {
        "Auto" or "Visible" or "Hidden" or "Disabled" => value,
        _ => "Auto",
    };
}
