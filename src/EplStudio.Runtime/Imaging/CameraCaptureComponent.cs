using OpenCvSharp;

namespace EplStudio.Runtime.Imaging;

public interface ICameraFrameSource : IDisposable
{
    string ProviderName { get; }
    bool IsOpen { get; }
    void Open(int cameraIndex);
    bool Read(Mat frame);
    void Stop();
}

public sealed class CameraCaptureComponent : IDisposable
{
    private readonly object _sync = new();
    private ICameraFrameSource _physicalSource;
    private bool _simulationRunning;
    private bool _disposed;
    private string? _latestTemporaryFrame;
    private int _simulationFrame;
    private int _simulationWidth = 720;
    private int _simulationHeight = 480;

    public CameraCaptureComponent(ICameraFrameSource? physicalSource = null)
    {
        _physicalSource = physicalSource ?? CameraFrameSourceRegistry.CreateDefault();
    }

    public bool IsRunning { get { lock (_sync) return _simulationRunning || _physicalSource.IsOpen; } }
    public bool IsSimulated { get { lock (_sync) return _simulationRunning; } }
    public string ProviderName { get { lock (_sync) return _simulationRunning ? "EPL 虚拟相机" : _physicalSource.ProviderName; } }
    public int CameraIndex { get; private set; } = -1;

    public void Start(int cameraIndex = 0)
    {
        if (cameraIndex is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(cameraIndex), "摄像头索引必须在 0 到 64之间。");

        lock (_sync)
        {
            ThrowIfDisposed();
            StopCore();
            _physicalSource.Open(cameraIndex);
            CameraIndex = cameraIndex;
        }
    }

    public void StartProvider(string providerName, int cameraIndex = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        if (cameraIndex is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(cameraIndex), "摄像头索引必须在 0 到 64之间。");
        lock (_sync)
        {
            ThrowIfDisposed();
            ICameraFrameSource source = CameraFrameSourceRegistry.Create(providerName);
            try
            {
                source.Open(cameraIndex);
            }
            catch
            {
                source.Dispose();
                throw;
            }
            StopCore();
            _physicalSource.Dispose();
            _physicalSource = source;
            CameraIndex = cameraIndex;
        }
    }

    public void StartSimulation(int width = 720, int height = 480)
    {
        if (width is < 64 or > 4096 || height is < 64 or > 4096)
            throw new ArgumentOutOfRangeException(nameof(width), "虚拟相机图像尺寸必须分别在 64 到 4096 像素之间。");
        lock (_sync)
        {
            ThrowIfDisposed();
            StopCore();
            _simulationWidth = width;
            _simulationHeight = height;
            _simulationFrame = 0;
            _simulationRunning = true;
            CameraIndex = -1;
        }
    }

    public string CaptureStillToTemp()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            using Mat frame = ReadFrame();
            string path = Path.Combine(Path.GetTempPath(), $"EplStudio-Camera-{Guid.NewGuid():N}.png");
            if (!Cv2.ImWrite(path, frame)) throw new IOException($"无法写入相机帧：{path}");
            string? oldPath = _latestTemporaryFrame;
            _latestTemporaryFrame = path;
            if (oldPath is not null && File.Exists(oldPath)) File.Delete(oldPath);
            return path;
        }
    }

    public string CaptureStillAndSave(string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        lock (_sync)
        {
            ThrowIfDisposed();
            string fullPath = Path.GetFullPath(outputPath);
            string extension = Path.GetExtension(fullPath).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff"))
                throw new ArgumentException("摄像头保存格式只支持 PNG、JPEG、BMP 和 TIFF。");
            using Mat frame = ReadFrame();

            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            if (File.Exists(fullPath))
                throw new IOException("摄像头图像目标已存在，拒绝覆盖。");
            if (!Cv2.ImWrite(fullPath, frame))
                throw new IOException($"无法保存摄像头图像：{fullPath}");
            return fullPath;
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            StopCore();
            _physicalSource.Dispose();
            if (_latestTemporaryFrame is not null && File.Exists(_latestTemporaryFrame)) File.Delete(_latestTemporaryFrame);
            _latestTemporaryFrame = null;
            _disposed = true;
        }
    }

    private Mat ReadFrame()
    {
        if (!_simulationRunning && !_physicalSource.IsOpen)
            throw new InvalidOperationException("相机尚未启动，无法采集图像帧。");

        var frame = new Mat();
        bool succeeded;
        if (_simulationRunning)
        {
            DrawSimulationFrame(frame);
            succeeded = !frame.Empty();
        }
        else
        {
            succeeded = _physicalSource.Read(frame);
        }
        if (succeeded && !frame.Empty()) return frame;
        frame.Dispose();
        throw new InvalidDataException("相机未返回有效图像帧。");
    }

    private void DrawSimulationFrame(Mat frame)
    {
        _simulationFrame++;
        frame.Create(_simulationHeight, _simulationWidth, MatType.CV_8UC3);
        frame.SetTo(new Scalar(178, 178, 178));
        int insetX = _simulationWidth / 8;
        int insetY = _simulationHeight / 8;
        int partWidth = _simulationWidth - insetX * 2;
        int partHeight = _simulationHeight - insetY * 2;
        Cv2.Rectangle(frame, new Rect(insetX, insetY, partWidth, partHeight), new Scalar(205, 205, 205), -1);
        Cv2.Rectangle(frame, new Rect(insetX, insetY, partWidth, partHeight), new Scalar(110, 110, 110), 2);
        Cv2.Circle(frame, new Point(_simulationWidth / 3, _simulationHeight / 3), Math.Max(5, _simulationWidth / 45), new Scalar(80, 80, 80), -1);
        if (_simulationFrame % 3 != 0)
        {
            Cv2.Line(frame, new Point(_simulationWidth / 2, _simulationHeight / 2),
                new Point(_simulationWidth / 2 + Math.Max(12, _simulationWidth / 9), _simulationHeight / 2 + Math.Max(4, _simulationHeight / 35)),
                new Scalar(20, 20, 20), Math.Max(2, _simulationWidth / 100));
        }
        Cv2.PutText(frame, $"SIM CAMERA  FRAME {_simulationFrame:0000}", new Point(12, 28), HersheyFonts.HersheySimplex,
            0.6, new Scalar(255, 0, 0), 1, LineTypes.AntiAlias);
    }

    private void StopCore()
    {
        _simulationRunning = false;
        if (_physicalSource.IsOpen) _physicalSource.Stop();
        CameraIndex = -1;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

public sealed class OpenCvVideoCaptureSource : ICameraFrameSource
{
    private VideoCapture? _capture;

    public string ProviderName => "OpenCV VideoCapture / DirectShow";
    public bool IsOpen => _capture is not null && _capture.IsOpened();

    public void Open(int cameraIndex)
    {
        Stop();
        var capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException($"无法打开摄像头索引 {cameraIndex}；设备可能不存在、被占用或无权限。");
        }
        _capture = capture;
    }

    public bool Read(Mat frame) => _capture is not null && _capture.Read(frame);

    public void Stop()
    {
        if (_capture is null) return;
        _capture.Release();
        _capture.Dispose();
        _capture = null;
    }

    public void Dispose() => Stop();
}

public static class CameraFrameSourceRegistry
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, Func<ICameraFrameSource>> Factories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OpenCV VideoCapture / DirectShow"] = static () => new OpenCvVideoCaptureSource()
    };

    public static void Register(string providerName, Func<ICameraFrameSource> factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        ArgumentNullException.ThrowIfNull(factory);
        if (string.Equals(providerName, "EPL 虚拟相机", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("相机后端名称不能覆盖保留的虚拟相机名称。", nameof(providerName));
        lock (Sync)
        {
            if (!Factories.TryAdd(providerName, factory))
                throw new InvalidOperationException($"相机后端“{providerName}”已注册。");
        }
    }

    public static IReadOnlyList<string> RegisteredProviders
    {
        get { lock (Sync) return Factories.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray(); }
    }

    public static ICameraFrameSource Create(string providerName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        Func<ICameraFrameSource> factory;
        lock (Sync)
        {
            if (!Factories.TryGetValue(providerName, out factory!))
                throw new NotSupportedException($"未注册相机后端“{providerName}”。请安装对应厂商 SDK 适配器并注册帧源；不会回退到其他设备。");
        }
        return factory() ?? throw new InvalidOperationException($"相机后端“{providerName}”没有创建帧源。");
    }

    internal static ICameraFrameSource CreateDefault() => Create("OpenCV VideoCapture / DirectShow");
}
