using EplStudio.App.Preview;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 图片预览内存预算规则的回归测试。
/// 覆盖本次 OutOfMemoryException（DUCE SyncFlush）修复的核心约束：
/// 解码尺寸、渲染尺寸、缩放倍率与多帧数量都必须落在预算内。
/// </summary>
public class ImagePreviewBudgetTests
{
    [Fact]
    public void 普通尺寸图片不缩减()
    {
        var planned = ImagePreviewBudget.PlanDecode(1920, 1080);

        Assert.Equal(1920, planned.Width);
        Assert.Equal(1080, planned.Height);
        Assert.False(ImagePreviewBudget.NeedsDownscale(1920, 1080));
    }

    [Fact]
    public void 预算边界不缩减_超出即缩减()
    {
        Assert.False(ImagePreviewBudget.NeedsDownscale(6000, 4000));
        Assert.True(ImagePreviewBudget.NeedsDownscale(6001, 4000));
        Assert.True(ImagePreviewBudget.NeedsDownscale(4000, 7000));
    }

    [Fact]
    public void 超大图片解码尺寸落在预算内且保持比例()
    {
        var planned = ImagePreviewBudget.PlanDecode(8000, 6000);

        Assert.True(planned.Width <= ImagePreviewBudget.MaxDecodeEdge);
        Assert.True(planned.Height <= ImagePreviewBudget.MaxDecodeEdge);
        Assert.True((long)planned.Width * planned.Height <= ImagePreviewBudget.MaxDecodePixels);
        double ratio = (double)planned.Width / planned.Height;
        Assert.InRange(ratio, 4.0 / 3.0 - 0.01, 4.0 / 3.0 + 0.01);
    }

    [Fact]
    public void 极端宽高比不会坍缩成零()
    {
        var panorama = ImagePreviewBudget.PlanDecode(20000, 100);
        var tower = ImagePreviewBudget.PlanDecode(100, 20000);

        Assert.True(panorama.Width >= 1);
        Assert.True(panorama.Height >= 1);
        Assert.True(tower.Width >= 1);
        Assert.True(tower.Height >= 1);
        Assert.True(panorama.Width <= ImagePreviewBudget.MaxDecodeEdge);
        Assert.True(tower.Height <= ImagePreviewBudget.MaxDecodeEdge);
    }

    [Fact]
    public void 高倍率缩放被收敛到安全范围()
    {
        // 4000×3000 若按 8 倍放大，渲染尺寸会到 32000×24000，正是崩溃场景。
        double safe = ImagePreviewBudget.ClampZoom(4000, 3000, 8.0);

        Assert.True(safe < 8.0);
        Assert.True(safe > ImagePreviewBudget.MinZoom);
        double width = 4000 * safe;
        double height = 3000 * safe;
        Assert.True(width * height <= ImagePreviewBudget.MaxRenderPixels + 1);
        Assert.True(Math.Max(width, height) <= ImagePreviewBudget.MaxRenderEdge + 0.5);
    }

    [Fact]
    public void 小图允许放大到既有上限()
    {
        Assert.Equal(8.0, ImagePreviewBudget.ClampZoom(100, 100, 8.0), 3);
        Assert.Equal(1.0, ImagePreviewBudget.ClampZoom(1920, 1080, 1.0), 3);
    }

    [Fact]
    public void 缩放倍率始终在上下限之间()
    {
        Assert.Equal(ImagePreviewBudget.MinZoom, ImagePreviewBudget.ClampZoom(100, 100, 0.0001), 3);
        Assert.Equal(ImagePreviewBudget.MaxZoom, ImagePreviewBudget.ClampZoom(100, 100, 99), 3);
        Assert.Equal(1.0, ImagePreviewBudget.ClampZoom(0, 0, double.NaN), 3);
    }

    [Fact]
    public void 渲染尺寸被限制且保持宽高比()
    {
        var clamped = ImagePreviewBudget.ClampRenderSize(32000, 24000);

        Assert.True(clamped.Width * clamped.Height <= ImagePreviewBudget.MaxRenderPixels + 1);
        Assert.True(Math.Max(clamped.Width, clamped.Height) <= ImagePreviewBudget.MaxRenderEdge + 0.5);
        Assert.InRange(clamped.Width / clamped.Height, 4.0 / 3.0 - 0.01, 4.0 / 3.0 + 0.01);
    }

    [Fact]
    public void 渲染尺寸在预算内保持不变()
    {
        var clamped = ImagePreviewBudget.ClampRenderSize(800, 600);

        Assert.Equal(800, clamped.Width, 3);
        Assert.Equal(600, clamped.Height, 3);
    }

    [Fact]
    public void 多帧图片只保留预算内的帧数()
    {
        Assert.Equal(0, ImagePreviewBudget.FrameLimit(0));
        Assert.Equal(10, ImagePreviewBudget.FrameLimit(10));
        Assert.Equal(ImagePreviewBudget.MaxAnimatedFrames, ImagePreviewBudget.FrameLimit(200));
        Assert.True(ImagePreviewBudget.ExceedsFrameLimit(65));
        Assert.False(ImagePreviewBudget.ExceedsFrameLimit(64));
    }

    [Fact]
    public void 缩减提示只在必要时出现()
    {
        Assert.Null(ImagePreviewBudget.DescribeReduction(1920, 1080, (1920, 1080), 1));

        var message = ImagePreviewBudget.DescribeReduction(8000, 6000, (4000, 3000), 200);

        Assert.NotNull(message);
        Assert.Contains("8000", message);
        Assert.Contains("4000", message);
        Assert.Contains("64", message);
    }
}
