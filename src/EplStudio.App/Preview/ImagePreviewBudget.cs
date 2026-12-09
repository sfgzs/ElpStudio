using System;
using System.Collections.Generic;

namespace EplStudio.App.Preview;

/// <summary>
/// 图片预览的内存预算规则（纯函数，便于单元测试）。
/// 目的：避免把超大图片按原始像素或大倍率铺到界面上，导致 WPF 渲染层
/// 申请超大渲染表面而抛出 OutOfMemoryException（DUCE Channel.SyncFlush）。
/// </summary>
public static class ImagePreviewBudget
{
    /// <summary>解码阶段允许的最大像素总量（2400 万像素，约 6000 × 4000）。</summary>
    public const int MaxDecodePixels = 24_000_000;

    /// <summary>解码阶段允许的最大单边像素。</summary>
    public const int MaxDecodeEdge = 6000;

    /// <summary>单次渲染允许的最大像素总量；超过则收敛缩放倍率。</summary>
    public const int MaxRenderPixels = 4_000_000;

    /// <summary>单次渲染允许的最大单边像素。</summary>
    public const double MaxRenderEdge = 4096;

    /// <summary>多帧图片最多保留的帧数，其余帧不进入内存。</summary>
    public const int MaxAnimatedFrames = 64;

    public const double MinZoom = 0.02;
    public const double MaxZoom = 8.0;

    /// <summary>判断是否需要缩小解码尺寸。</summary>
    public static bool NeedsDownscale(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0) return false;
        return (long)pixelWidth * pixelHeight > MaxDecodePixels
               || pixelWidth > MaxDecodeEdge
               || pixelHeight > MaxDecodeEdge;
    }

    /// <summary>计算安全的解码尺寸；小图保持原尺寸，大图按预算等比缩小。</summary>
    public static (int Width, int Height) PlanDecode(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0)
            return (Math.Max(pixelWidth, 1), Math.Max(pixelHeight, 1));

        if (!NeedsDownscale(pixelWidth, pixelHeight))
            return (pixelWidth, pixelHeight);

        double scale = Math.Min(
            1.0,
            Math.Min(
                Math.Sqrt((double)MaxDecodePixels / ((double)pixelWidth * pixelHeight)),
                Math.Min((double)MaxDecodeEdge / pixelWidth, (double)MaxDecodeEdge / pixelHeight)));

        if (scale <= 0 || double.IsNaN(scale)) scale = 1.0;

        // 向下取整，保证缩放后的像素总量严格不超过预算（四舍五入会略微越界）。
        return (
            Math.Max(1, (int)Math.Floor(pixelWidth * scale)),
            Math.Max(1, (int)Math.Floor(pixelHeight * scale)));
    }

    /// <summary>在给定源像素尺寸下，不会产生超大渲染表面的最大缩放倍率。</summary>
    public static double SafeZoom(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0) return MaxZoom;

        double byPixels = Math.Sqrt((double)MaxRenderPixels / ((double)pixelWidth * pixelHeight));
        double byEdge = MaxRenderEdge / Math.Max(pixelWidth, pixelHeight);
        double safe = Math.Min(byPixels, byEdge);
        if (double.IsNaN(safe) || double.IsInfinity(safe) || safe <= 0) return MinZoom;
        return Math.Clamp(safe, MinZoom, MaxZoom);
    }

    /// <summary>把用户缩放倍率收敛到安全范围，并保持既有缩放上下限。</summary>
    public static double ClampZoom(int pixelWidth, int pixelHeight, double zoom)
    {
        if (double.IsNaN(zoom) || double.IsInfinity(zoom)) zoom = 1.0;
        zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        if (pixelWidth <= 0 || pixelHeight <= 0) return zoom;
        return Math.Min(zoom, SafeZoom(pixelWidth, pixelHeight));
    }

    /// <summary>把渲染宽高收敛到预算内（保持宽高比）。</summary>
    public static (double Width, double Height) ClampRenderSize(double width, double height)
    {
        if (width <= 0 || height <= 0) return (Math.Max(width, 1), Math.Max(height, 1));

        double scale = Math.Min(
            1.0,
            Math.Min(
                Math.Sqrt(MaxRenderPixels / (width * height)),
                MaxRenderEdge / Math.Max(width, height)));

        if (scale <= 0 || double.IsNaN(scale)) scale = 1.0;

        return (Math.Max(1, width * scale), Math.Max(1, height * scale));
    }

    /// <summary>多帧图片实际保留的帧数。</summary>
    public static int FrameLimit(int frameCount) =>
        frameCount <= 0 ? 0 : Math.Min(frameCount, MaxAnimatedFrames);

    /// <summary>是否因为帧数过多而被截断。</summary>
    public static bool ExceedsFrameLimit(int frameCount) => frameCount > MaxAnimatedFrames;

    /// <summary>生成给用户看的内存提示文案；无需缩减时返回 null。</summary>
    public static string? DescribeReduction(int originalWidth, int originalHeight, (int Width, int Height) planned, int frameCount)
    {
        bool downscaled = planned.Width < originalWidth || planned.Height < originalHeight;
        bool framesTrimmed = ExceedsFrameLimit(frameCount);
        if (!downscaled && !framesTrimmed) return null;

        var parts = new List<string>();
        if (downscaled)
            parts.Add($"原图 {originalWidth} × {originalHeight} 已按 {planned.Width} × {planned.Height} 解码以控制内存");
        if (framesTrimmed)
            parts.Add($"共 {frameCount} 帧，仅载入前 {MaxAnimatedFrames} 帧");
        return string.Join("；", parts) + "。";
    }
}
