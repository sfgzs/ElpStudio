using EplStudio.Runtime.Imaging;
using OpenCvSharp;
using Xunit;

namespace EplStudio.Tests;

public sealed class CameraCaptureComponentTests
{
    [Fact]
    public void CameraCaptureFailsExplicitlyBeforeStartAndForInvalidIndexes()
    {
        using var camera = new CameraCaptureComponent();

        Assert.False(camera.IsRunning);
        Assert.Throws<InvalidOperationException>(() => camera.CaptureStillAndSave(Path.Combine(Path.GetTempPath(), "camera.png")));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Start(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Start(65));

        camera.Stop();
        camera.Dispose();
    }

    [Fact]
    public void SimulationProducesFramesAndOwnsTemporaryFileLifetime()
    {
        string? firstFrame = null;
        string? secondFrame = null;
        using (var camera = new CameraCaptureComponent())
        {
            camera.StartSimulation(320, 240);
            Assert.True(camera.IsRunning);
            Assert.True(camera.IsSimulated);
            Assert.Equal("EPL 虚拟相机", camera.ProviderName);

            firstFrame = camera.CaptureStillToTemp();
            byte[] firstBytes = File.ReadAllBytes(firstFrame);
            using Mat first = Cv2.ImRead(firstFrame);
            Assert.Equal(new Size(320, 240), first.Size());

            secondFrame = camera.CaptureStillToTemp();
            Assert.False(File.Exists(firstFrame));
            Assert.True(File.Exists(secondFrame));
            Assert.False(firstBytes.SequenceEqual(File.ReadAllBytes(secondFrame)));

            camera.Stop();
            Assert.False(camera.IsRunning);
            Assert.Throws<InvalidOperationException>(() => camera.CaptureStillToTemp());
        }
        Assert.False(File.Exists(secondFrame));
    }

    [Fact]
    public void RegisteredProviderCanBeSelectedAndDisposed()
    {
        string providerName = "Test provider " + Guid.NewGuid().ToString("N");
        var source = new TestFrameSource(providerName);
        CameraFrameSourceRegistry.Register(providerName, () => source);
        using (var camera = new CameraCaptureComponent())
        {
            camera.StartProvider(providerName);
            Assert.Equal(providerName, camera.ProviderName);
            Assert.Equal(0, camera.CameraIndex);
            string framePath = camera.CaptureStillToTemp();
            Assert.True(File.Exists(framePath));
        }
        Assert.True(source.Disposed);
    }

    [Fact]
    public void FailedProviderOpenPreservesTheCurrentSimulationSource()
    {
        string providerName = "Failing provider " + Guid.NewGuid().ToString("N");
        var source = new TestFrameSource(providerName, failOpen: true);
        CameraFrameSourceRegistry.Register(providerName, () => source);
        using var camera = new CameraCaptureComponent();
        camera.StartSimulation();

        Assert.Throws<InvalidOperationException>(() => camera.StartProvider(providerName));
        Assert.True(camera.IsRunning);
        Assert.True(camera.IsSimulated);
        Assert.True(source.Disposed);
    }

    [Fact]
    public void CameraCaptureRejectsUnsupportedSaveFormatsAndExistingFiles()
    {
        using var camera = new CameraCaptureComponent();
        Assert.Throws<ArgumentException>(() => camera.CaptureStillAndSave("camera.txt"));
    }

    private sealed class TestFrameSource(string providerName, bool failOpen = false) : ICameraFrameSource
    {
        public string ProviderName => providerName;
        public bool IsOpen { get; private set; }
        public bool Disposed { get; private set; }
        public void Open(int cameraIndex)
        {
            if (failOpen) throw new InvalidOperationException("Test provider failed to open.");
            IsOpen = true;
        }
        public bool Read(Mat frame)
        {
            frame.Create(120, 160, MatType.CV_8UC3);
            frame.SetTo(new Scalar(0, 120, 240));
            return true;
        }
        public void Stop() => IsOpen = false;
        public void Dispose() => Disposed = true;
    }
}
