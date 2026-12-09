using EplStudio.App;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 设计预览「属性 → 滚动条」实时映射的纯逻辑回归。
/// 关键契约：Auto 策略客户区等于画布 → 无滚动条；Manual 策略客户区比画布小 16×39
/// → 两个滚动条必然出现。这正是「窗口外框与画布设成同一尺寸就横拉/下拉」的根因。
/// </summary>
public sealed class DesignerScrollBarPreviewRulesTests
{
    private static FormDefinition Form(
        string sizeMode = "Auto",
        string horizontal = "Auto",
        string vertical = "Auto",
        string state = "Normal",
        double width = 560,
        double height = 400) => new()
    {
        Width = width,
        Height = height,
        SizeToContentMode = sizeMode,
        CanvasHorizontalScrollBarVisibility = horizontal,
        CanvasVerticalScrollBarVisibility = vertical,
        WindowState = state,
    };

    [Fact]
    public void AutoSizingHasNoScrollBarsWhenControlsFit()
    {
        DesignerScrollBarPreviewRules.PreviewState state =
            DesignerScrollBarPreviewRules.Resolve(Form(), 500, 360);
        Assert.False(state.ShowHorizontal);
        Assert.False(state.ShowVertical);
        Assert.Equal(560, state.ViewportWidth);
        Assert.Equal(400, state.ViewportHeight);
        Assert.Equal(1, state.HorizontalThumbFraction);
        Assert.Equal(1, state.VerticalThumbFraction);
        Assert.Contains("按画布自动调整", state.StrategyLabel);
        Assert.Contains("无滚动条", state.Hint);
    }

    [Fact]
    public void ManualSizingShowsBothScrollBarsBecauseClientAreaIsSmaller()
    {
        DesignerScrollBarPreviewRules.PreviewState state =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Manual"), 500, 360);
        Assert.True(state.ShowHorizontal);
        Assert.True(state.ShowVertical);
        Assert.Equal(560 - DesignerScrollBarPreviewRules.NonClientWidth, state.ViewportWidth);
        Assert.Equal(400 - DesignerScrollBarPreviewRules.NonClientHeight, state.ViewportHeight);
        Assert.Contains("固定外框尺寸", state.StrategyLabel);
        Assert.Contains("水平", state.Hint);
        Assert.Contains("垂直", state.Hint);
    }

    [Fact]
    public void SwitchingSizeStrategyImmediatelyChangesPreviewScrollBars()
    {
        DesignerScrollBarPreviewRules.PreviewState auto =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Auto"), 500, 360);
        DesignerScrollBarPreviewRules.PreviewState manual =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Manual"), 500, 360);
        Assert.False(auto.ShowHorizontal || auto.ShowVertical);
        Assert.True(manual.ShowHorizontal && manual.ShowVertical);
    }

    [Fact]
    public void WidthAndHeightOnlyModesPropagateChainedScrollBars()
    {
        // Width：宽度自适应、高度固定 → 先出现垂直条，垂直条占 17px 又触发水平条。
        DesignerScrollBarPreviewRules.PreviewState widthOnly =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Width"), 500, 360);
        Assert.True(widthOnly.ShowVertical);
        Assert.True(widthOnly.ShowHorizontal);
        Assert.Equal(560, widthOnly.ViewportWidth);
        Assert.Equal(400 - DesignerScrollBarPreviewRules.NonClientHeight, widthOnly.ViewportHeight);

        DesignerScrollBarPreviewRules.PreviewState heightOnly =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Height"), 500, 360);
        Assert.True(heightOnly.ShowHorizontal);
        Assert.True(heightOnly.ShowVertical);
        Assert.Equal(560 - DesignerScrollBarPreviewRules.NonClientWidth, heightOnly.ViewportWidth);
        Assert.Equal(400, heightOnly.ViewportHeight);
    }

    [Fact]
    public void VisibleAlwaysShowsEvenWhenAutoWouldNot()
    {
        DesignerScrollBarPreviewRules.PreviewState state =
            DesignerScrollBarPreviewRules.Resolve(Form(horizontal: "Visible", vertical: "Visible"), 500, 360);
        Assert.True(state.ShowHorizontal);
        Assert.True(state.ShowVertical);
    }

    [Theory]
    [InlineData("Hidden")]
    [InlineData("Disabled")]
    public void HiddenAndDisabledNeverDrawScrollBars(string visibility)
    {
        DesignerScrollBarPreviewRules.PreviewState state = DesignerScrollBarPreviewRules.Resolve(
            Form(sizeMode: "Manual", horizontal: visibility, vertical: visibility), 500, 360);
        Assert.False(state.ShowHorizontal);
        Assert.False(state.ShowVertical);
        Assert.Contains(visibility == "Hidden" ? "程序化滚动" : "裁剪", state.Hint);
    }

    [Theory]
    [InlineData("Maximized")]
    [InlineData("Minimized")]
    public void MaximizedAndMinimizedForceManualSizing(string windowState)
    {
        DesignerScrollBarPreviewRules.PreviewState state =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Auto", state: windowState), 500, 360);
        Assert.True(state.ShowHorizontal);
        Assert.True(state.ShowVertical);
        Assert.Contains("最大化/最小化", state.StrategyLabel);
    }

    [Fact]
    public void InvalidValuesFallBackToDefaults()
    {
        DesignerScrollBarPreviewRules.PreviewState state = DesignerScrollBarPreviewRules.Resolve(
            Form(sizeMode: "Bogus", horizontal: "Bogus", vertical: "Bogus"), 500, 360);
        Assert.False(state.ShowHorizontal);
        Assert.False(state.ShowVertical);
        Assert.Contains("按画布自动调整", state.StrategyLabel);
    }

    [Fact]
    public void ControlsOutsideCanvasAreReportedAsNotScrollable()
    {
        DesignerScrollBarPreviewRules.PreviewState state =
            DesignerScrollBarPreviewRules.Resolve(Form(), 700, 500);
        Assert.Contains("不会被滚动条带到", state.Hint);
        Assert.False(state.ShowHorizontal);
        Assert.False(state.ShowVertical);
    }

    [Fact]
    public void ThumbFractionIsClampedToAUsableRange()
    {
        DesignerScrollBarPreviewRules.PreviewState manual =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Manual"), 500, 360);
        Assert.InRange(manual.HorizontalThumbFraction, 0.08, 1);
        Assert.InRange(manual.VerticalThumbFraction, 0.08, 1);

        DesignerScrollBarPreviewRules.PreviewState tiny =
            DesignerScrollBarPreviewRules.Resolve(Form(sizeMode: "Manual", width: 20, height: 20), 0, 0);
        Assert.True(tiny.HorizontalThumbFraction >= 0.08);
        Assert.True(tiny.VerticalThumbFraction >= 0.08);
    }

    [Fact]
    public void ConstantsMatchGeneratedWindowGeometry()
    {
        Assert.Equal(16, DesignerScrollBarPreviewRules.NonClientWidth);
        Assert.Equal(39, DesignerScrollBarPreviewRules.NonClientHeight);
        Assert.Equal(17, DesignerScrollBarPreviewRules.ScrollBarThickness);
    }
}
