using OpenCvSharp;

namespace EplStudio.Runtime.Imaging;

public sealed class OpenCvComponent : IDisposable
{
    private readonly object _sync = new();
    private Mat? _original;
    private Mat? _current;
    private string? _previewPath;
    private Rect? _selectedRoi;
    private bool _disposed;

    public string SourcePath { get; private set; } = string.Empty;
    public string OutputPath { get; private set; } = string.Empty;
    public string LastOperation { get; private set; } = "尚未载入图像";
    public int Width { get { lock (_sync) return _current?.Cols ?? 0; } }
    public int Height { get { lock (_sync) return _current?.Rows ?? 0; } }
    public int Channels { get { lock (_sync) return _current?.Channels() ?? 0; } }
    public bool HasSelectedRoi { get { lock (_sync) return _selectedRoi.HasValue; } }
    public int RoiX { get { lock (_sync) return _selectedRoi?.X ?? 0; } }
    public int RoiY { get { lock (_sync) return _selectedRoi?.Y ?? 0; } }
    public int RoiWidth { get { lock (_sync) return _selectedRoi?.Width ?? 0; } }
    public int RoiHeight { get { lock (_sync) return _selectedRoi?.Height ?? 0; } }
    public int ContourCount { get; private set; }
    public int DefectCount { get; private set; }
    public double TotalDefectArea { get; private set; }
    public double LargestDefectArea { get; private set; }
    public double InspectionThreshold { get; private set; } = 80;
    public double MinimumDefectArea { get; private set; } = 25;
    public bool InspectionPassed { get; private set; }
    public bool HasInspectionResult { get; private set; }
    public long InspectionCycleTimeMs { get; private set; }
    public int TotalInspections { get; private set; }
    public int PassedInspections { get; private set; }
    public int FailedInspections => TotalInspections - PassedInspections;
    public bool IsLoaded { get { lock (_sync) return _current is not null; } }

    public void Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        Mat loaded = Cv2.ImRead(fullPath, ImreadModes.Color);
        if (loaded.Empty())
        {
            loaded.Dispose();
            throw new InvalidDataException($"OpenCV 无法读取图像文件：{fullPath}");
        }

        lock (_sync)
        {
            if (_disposed)
            {
                loaded.Dispose();
                ThrowIfDisposed();
            }
            ReplaceImages(loaded, fullPath, "载入图像");
        }
    }

    public void CreateDemoImage()
    {
        var demo = new Mat(480, 720, MatType.CV_8UC3, new Scalar(185, 185, 185));
        Cv2.Rectangle(demo, new Rect(52, 48, 616, 384), new Scalar(174, 174, 174), 3);
        Cv2.Rectangle(demo, new Rect(82, 78, 556, 324), new Scalar(192, 192, 192), -1);
        Cv2.Rectangle(demo, new Rect(82, 78, 556, 324), new Scalar(150, 150, 150), 2);
        Cv2.Circle(demo, new Point(150, 145), 17, new Scalar(132, 132, 132), 3);
        Cv2.Circle(demo, new Point(570, 145), 17, new Scalar(132, 132, 132), 3);
        Cv2.Circle(demo, new Point(150, 335), 17, new Scalar(132, 132, 132), 3);
        Cv2.Circle(demo, new Point(570, 335), 17, new Scalar(132, 132, 132), 3);
        Cv2.Line(demo, new Point(300, 210), new Point(375, 222), new Scalar(24, 24, 24), 7);
        Cv2.Circle(demo, new Point(485, 295), 11, new Scalar(18, 18, 18), -1);

        lock (_sync)
        {
            ThrowIfDisposed();
            ReplaceImages(demo, string.Empty, "生成铝件表面质检仿真图（2 处预置缺陷）");
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            ReplaceCurrent(_original!.Clone(), "还原原图");
        }
    }

    public void SetRoi(string xText, string yText, string widthText, string heightText)
    {
        int x = ParseRoiCoordinate(xText, nameof(xText));
        int y = ParseRoiCoordinate(yText, nameof(yText));
        int width = ParseRoiCoordinate(widthText, nameof(widthText));
        int height = ParseRoiCoordinate(heightText, nameof(heightText));
        if (width < 1 || height < 1)
            throw new ArgumentOutOfRangeException(nameof(widthText), "ROI 宽高必须大于 0。");

        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            if (x > _original!.Cols - width || y > _original.Rows - height)
                throw new ArgumentOutOfRangeException(nameof(widthText), "ROI 超出原图边界，请检查 X、Y、宽和高。");
            _selectedRoi = new Rect(x, y, width, height);
        }
    }

    public void ClearRoi()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            _selectedRoi = null;
        }
    }

    public string MeasureRoiColor()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            Rect roi = EnsureRoi();
            using var patch = new Mat(_original!, roi);
            Scalar mean = Cv2.Mean(patch);
            byte blue = ToColorByte(mean.Val0);
            byte green = ToColorByte(patch.Channels() == 1 ? mean.Val0 : mean.Val1);
            byte red = ToColorByte(patch.Channels() == 1 ? mean.Val0 : mean.Val2);
            return $"RGB({red},{green},{blue}) / #{red:X2}{green:X2}{blue:X2}";
        }
    }

    public string SaveTrainingSample(string datasetDirectory, string label)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            return OpenCvTrainingDataset.SaveSample(datasetDirectory, _original!, EnsureRoi(), label);
        }
    }

    public string SaveRoiPreview()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            using var overlay = _original!.Clone();
            if (_selectedRoi is Rect roi)
                Cv2.Rectangle(overlay, roi, new Scalar(0, 255, 0), 2);
            return SavePreviewImage(overlay);
        }
    }

    public void ToGray()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            ReplaceCurrent(ToGrayMat(_current!), "灰度转换");
        }
    }

    public void Blur(int kernelSize = 5)
    {
        if (kernelSize is < 1 or > 101 || kernelSize % 2 == 0)
            throw new ArgumentOutOfRangeException(nameof(kernelSize), "模糊核大小必须是 1 到 101 之间的奇数。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            var blurred = new Mat();
            Cv2.GaussianBlur(_current!, blurred, new Size(kernelSize, kernelSize), 0);
            ReplaceCurrent(blurred, $"高斯模糊 ({kernelSize}×{kernelSize})");
        }
    }

    public void Canny(double threshold1 = 80, double threshold2 = 160)
    {
        if (!double.IsFinite(threshold1) || !double.IsFinite(threshold2) || threshold1 < 0 || threshold2 <= threshold1)
            throw new ArgumentOutOfRangeException(nameof(threshold1), "Canny 阈值必须是有限非负数，且高阈值大于低阈值。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            using Mat gray = ToGrayMat(_current!);
            var edges = new Mat();
            Cv2.Canny(gray, edges, threshold1, threshold2);
            ReplaceCurrent(edges, $"Canny 边缘检测 ({threshold1:g}, {threshold2:g})");
        }
    }

    public void Threshold(double threshold = 128)
    {
        if (!double.IsFinite(threshold) || threshold is < 0 or > 255)
            throw new ArgumentOutOfRangeException(nameof(threshold), "二值化阈值必须在 0 到 255 之间。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            using Mat gray = ToGrayMat(_current!);
            var binary = new Mat();
            Cv2.Threshold(gray, binary, threshold, 255, ThresholdTypes.Binary);
            ReplaceCurrent(binary, $"二值化 (阈值 {threshold:g})");
        }
    }

    public void Crop(int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || width is < 1 or > 16384 || height is < 1 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(width), "裁剪区域必须位于图像内且宽高在 1 到 16384 像素之间。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            if (x + width > _current!.Cols || y + height > _current.Rows)
                throw new ArgumentOutOfRangeException(nameof(width), "裁剪区域超出当前图像边界。");
            var cropped = new Mat(_current, new Rect(x, y, width, height)).Clone();
            ReplaceCurrent(cropped, $"裁剪区域 ({x}, {y}) {width}×{height}");
        }
    }

    public void AddTextWatermark(string text, int x = 20, int y = 40)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Length > 256)
            throw new ArgumentOutOfRangeException(nameof(text), "水印文本长度不能超过 256 个字符。");
        if (x < 0 || y < 0)
            throw new ArgumentOutOfRangeException(nameof(x), "水印位置不能为负数。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            Mat watermarked;
            if (_current!.Channels() == 1)
            {
                watermarked = new Mat();
                Cv2.CvtColor(_current, watermarked, ColorConversionCodes.GRAY2BGR);
            }
            else
            {
                watermarked = _current.Clone();
            }
            if (x >= watermarked.Width || y >= watermarked.Height)
            {
                watermarked.Dispose();
                throw new ArgumentOutOfRangeException(nameof(x), "水印位置超出当前图像边界。");
            }
            Cv2.PutText(watermarked, text, new Point(x, y), HersheyFonts.HersheySimplex, 1.0, new Scalar(0, 0, 255), 2, LineTypes.Link8);
            ReplaceCurrent(watermarked, "添加文本水印");
        }
    }

    public void Resize(int width, int height)
    {
        if (width is < 1 or > 16384 || height is < 1 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(width), "图像宽高必须在 1 到 16384 像素之间。");
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            var resized = new Mat();
            Cv2.Resize(_current!, resized, new Size(width, height), 0, 0, InterpolationFlags.Area);
            ReplaceCurrent(resized, $"缩放至 {width}×{height}");
        }
    }

    public void ConfigureInspection(string thresholdText, string minimumDefectAreaText)
    {
        if (!double.TryParse(thresholdText, System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.CurrentCulture, out double threshold) &&
            !double.TryParse(thresholdText, System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out threshold))
            throw new FormatException("灰度阈值必须是数字。");
        if (!double.TryParse(minimumDefectAreaText, System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.CurrentCulture, out double minimumArea) &&
            !double.TryParse(minimumDefectAreaText, System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out minimumArea))
            throw new FormatException("最小缺陷面积必须是数字。");
        if (!double.IsFinite(threshold) || threshold is < 0 or > 255)
            throw new ArgumentOutOfRangeException(nameof(thresholdText), "灰度阈值必须在 0 到 255 之间。");
        if (!double.IsFinite(minimumArea) || minimumArea is < 1 or > 1_000_000)
            throw new ArgumentOutOfRangeException(nameof(minimumDefectAreaText), "最小缺陷面积必须在 1 到 1000000 像素之间。");

        lock (_sync)
        {
            ThrowIfDisposed();
            InspectionThreshold = threshold;
            MinimumDefectArea = minimumArea;
        }
    }

    public void ResetInspectionCounters()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            TotalInspections = 0;
            PassedInspections = 0;
        }
    }

    public bool InspectSurface()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            using Mat gray = ToGrayMat(_current!);
            using var mask = new Mat();
            Cv2.Threshold(gray, mask, InspectionThreshold, 255, ThresholdTypes.BinaryInv);
            Cv2.FindContours(mask, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);

            var defects = contours
                .Select(contour => (Contour: contour, Area: Cv2.ContourArea(contour)))
                .Where(defect => defect.Area >= MinimumDefectArea)
                .ToArray();
            var overlay = new Mat();
            if (_current!.Channels() == 1) Cv2.CvtColor(_current, overlay, ColorConversionCodes.GRAY2BGR);
            else if (_current.Channels() == 4) Cv2.CvtColor(_current, overlay, ColorConversionCodes.BGRA2BGR);
            else _current.CopyTo(overlay);

            foreach ((Point[] contour, _) in defects)
            {
                Cv2.DrawContours(overlay, new[] { contour }, -1, new Scalar(0, 0, 255), 2);
                Cv2.Rectangle(overlay, Cv2.BoundingRect(contour), new Scalar(0, 0, 255), 2);
            }

            DefectCount = defects.Length;
            TotalDefectArea = defects.Sum(defect => defect.Area);
            LargestDefectArea = defects.Length == 0 ? 0 : defects.Max(defect => defect.Area);
            InspectionPassed = DefectCount == 0;
            HasInspectionResult = true;
            TotalInspections++;
            if (InspectionPassed) PassedInspections++;
            ReplaceCurrent(overlay, InspectionPassed ? "表面质检 PASS" : $"表面质检 FAIL（发现 {DefectCount} 处缺陷）");
            stopwatch.Stop();
            InspectionCycleTimeMs = stopwatch.ElapsedMilliseconds;
            return InspectionPassed;
        }
    }

    public void DrawContours()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            using Mat gray = ToGrayMat(_current!);
            using var binary = new Mat();
            Cv2.Threshold(gray, binary, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
            Cv2.FindContours(binary, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
            Mat outlined = _current!.Channels() == 1 ? new Mat() : _current.Clone();
            if (_current.Channels() == 1) Cv2.CvtColor(_current, outlined, ColorConversionCodes.GRAY2BGR);
            Cv2.DrawContours(outlined, contours, -1, new Scalar(0, 0, 255), 2);
            ContourCount = contours.Length;
            ReplaceCurrent(outlined, $"外轮廓标记 ({ContourCount} 个)");
        }
    }

    public string Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            string fullPath = ResolveOutputPath(path);
            string extension = Path.GetExtension(fullPath).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff"))
                throw new ArgumentException("图像保存格式只支持 PNG、JPEG、BMP 和 TIFF。", nameof(path));
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            if (!Cv2.ImWrite(fullPath, _current!))
                throw new IOException($"OpenCV 无法将图像写入文件：{fullPath}");
            OutputPath = fullPath;
            return fullPath;
        }
    }

    public string SavePreview()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            EnsureLoaded();
            return SavePreviewImage(_current!);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _current?.Dispose();
            _original?.Dispose();
            _current = null;
            _original = null;
            if (_previewPath is not null && File.Exists(_previewPath)) File.Delete(_previewPath);
            _previewPath = null;
            _disposed = true;
        }
    }

    private string SavePreviewImage(Mat image)
    {
        string previewPath = Path.Combine(Path.GetTempPath(), $"EplStudio-OpenCV-{Guid.NewGuid():N}.png");
        if (!Cv2.ImWrite(previewPath, image))
            throw new IOException($"无法创建 OpenCV 预览图：{previewPath}");
        string? previousPreview = _previewPath;
        _previewPath = previewPath;
        OutputPath = previewPath;
        if (previousPreview is not null && File.Exists(previousPreview)) File.Delete(previousPreview);
        return previewPath;
    }

    private Rect EnsureRoi() => _selectedRoi ?? throw new InvalidOperationException("尚未选择 ROI，请先设置图像区域。");

    private static int ParseRoiCoordinate(string value, string parameterName)
    {
        if (!int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int coordinate) || coordinate < 0)
            throw new FormatException($"ROI 坐标和尺寸必须是非负整数：{parameterName}。");
        return coordinate;
    }

    private static byte ToColorByte(double value) => (byte)Math.Clamp(Math.Round(value), byte.MinValue, byte.MaxValue);

    private void ReplaceImages(Mat image, string sourcePath, string operation)
    {
        _selectedRoi = null;
        _original?.Dispose();
        _current?.Dispose();
        _original = image.Clone();
        _current = image;
        SourcePath = sourcePath;
        ContourCount = 0;
        DefectCount = 0;
        TotalDefectArea = 0;
        LargestDefectArea = 0;
        InspectionCycleTimeMs = 0;
        HasInspectionResult = false;
        InspectionPassed = false;
        LastOperation = operation;
    }

    private void ReplaceCurrent(Mat image, string operation)
    {
        _current!.Dispose();
        _current = image;
        ContourCount = operation.StartsWith("外轮廓标记", StringComparison.Ordinal) ? ContourCount : 0;
        if (!operation.StartsWith("表面质检", StringComparison.Ordinal))
        {
            DefectCount = 0;
            TotalDefectArea = 0;
            LargestDefectArea = 0;
            InspectionPassed = false;
            HasInspectionResult = false;
            InspectionCycleTimeMs = 0;
        }
        LastOperation = operation;
    }

    private static Mat ToGrayMat(Mat source)
    {
        if (source.Channels() == 1) return source.Clone();
        var gray = new Mat();
        Cv2.CvtColor(source, gray, source.Channels() == 4 ? ColorConversionCodes.BGRA2GRAY : ColorConversionCodes.BGR2GRAY);
        return gray;
    }

    private static string ResolveOutputPath(string path)
    {
        if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        string picturesDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        string baseDirectory = string.IsNullOrWhiteSpace(picturesDirectory) ? AppContext.BaseDirectory : picturesDirectory;
        return Path.GetFullPath(Path.Combine(baseDirectory, path));
    }

    private void EnsureLoaded()
    {
        if (_current is null) throw new InvalidOperationException("尚未载入图像；请先调用 Load() 或 CreateDemoImage()。");
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
