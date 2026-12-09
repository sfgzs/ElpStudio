using EplStudio.Runtime.Imaging;
using Xunit;

namespace EplStudio.Tests;

public sealed class OpenCvComponentTests
{
    [Fact]
    public void DemoImage_ProcessesSavesReloadsAndRestoresWithoutCameraInput()
    {
        string workingDirectory = Path.Combine(Path.GetTempPath(), $"EplStudio-OpenCV-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workingDirectory);
        string sourcePath = Path.Combine(workingDirectory, "source.png");
        string savedPath = Path.Combine(workingDirectory, "processed.png");

        try
        {
            using var component = new OpenCvComponent();
            component.CreateDemoImage();
            Assert.True(component.IsLoaded);
            Assert.Equal(720, component.Width);
            Assert.Equal(480, component.Height);
            Assert.Equal(3, component.Channels);

            component.Save(sourcePath);
            component.ToGray();
            Assert.Equal(1, component.Channels);
            component.Canny(80, 160);
            Assert.Equal(1, component.Channels);
            component.Reset();
            Assert.Equal(3, component.Channels);
            component.DrawContours();
            Assert.True(component.ContourCount > 0);
            component.Resize(320, 240);
            Assert.Equal(320, component.Width);
            Assert.Equal(240, component.Height);
            component.Crop(10, 10, 100, 80);
            Assert.Equal(100, component.Width);
            Assert.Equal(80, component.Height);
            component.AddTextWatermark("offline-demo", 5, 20);

            string previewPath = component.SavePreview();
            Assert.True(File.Exists(previewPath));
            Assert.Equal(previewPath, component.OutputPath);
            Assert.Equal(savedPath, component.Save(savedPath));
            Assert.True(File.Exists(savedPath));

            component.Load(sourcePath);
            Assert.Equal(sourcePath, component.SourcePath);
            Assert.Equal(720, component.Width);
            Assert.Equal(480, component.Height);
        }
        finally
        {
            if (Directory.Exists(workingDirectory)) Directory.Delete(workingDirectory, recursive: true);
        }
    }

    [Fact]
    public void SurfaceInspectionClassifiesDemoAndCleanPartsAndTracksCycleStatistics()
    {
        string workingDirectory = Path.Combine(Path.GetTempPath(), $"EplStudio-OpenCV-inspection-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workingDirectory);
        string cleanPath = Path.Combine(workingDirectory, "clean.png");
        using (var cleanImage = new OpenCvSharp.Mat(240, 360, OpenCvSharp.MatType.CV_8UC3, new OpenCvSharp.Scalar(185, 185, 185)))
            Assert.True(OpenCvSharp.Cv2.ImWrite(cleanPath, cleanImage));

        try
        {
            using var component = new OpenCvComponent();
            component.ConfigureInspection("80", "100000");
            component.CreateDemoImage();
            Assert.True(component.InspectSurface());
            Assert.Equal(0, component.DefectCount);
            Assert.Equal(1, component.PassedInspections);

            component.ConfigureInspection("80", "25");
            component.CreateDemoImage();
            Assert.False(component.InspectSurface());
            Assert.Equal(2, component.DefectCount);
            Assert.True(component.TotalDefectArea > 0);
            Assert.False(component.InspectionPassed);
            Assert.Equal(1, component.FailedInspections);

            component.Load(cleanPath);
            Assert.True(component.InspectSurface());
            Assert.Equal(0, component.DefectCount);
            Assert.True(component.InspectionPassed);
            Assert.Equal(3, component.TotalInspections);
            Assert.Equal(2, component.PassedInspections);
            Assert.Equal(1, component.FailedInspections);
            Assert.True(component.HasInspectionResult);

            component.Reset();
            Assert.False(component.HasInspectionResult);
            Assert.False(component.InspectionPassed);

            component.ResetInspectionCounters();
            Assert.Equal(0, component.TotalInspections);
            Assert.Equal(0, component.PassedInspections);
            Assert.Equal(0, component.FailedInspections);
        }
        finally
        {
            if (Directory.Exists(workingDirectory)) Directory.Delete(workingDirectory, recursive: true);
        }
    }

    [Fact]
    public void RoiSelectionMeasuresSourceColorAndWritesOkNgAndYoloSamples()
    {
        string workingDirectory = Path.Combine(Path.GetTempPath(), $"EplStudio-OpenCV-dataset-{Guid.NewGuid():N}");
        string datasetDirectory = Path.Combine(workingDirectory, "dataset");
        Directory.CreateDirectory(workingDirectory);
        using var image = new OpenCvSharp.Mat(80, 100, OpenCvSharp.MatType.CV_8UC3, new OpenCvSharp.Scalar(10, 20, 30));

        try
        {
            using var component = new OpenCvComponent();
            string sourcePath = Path.Combine(workingDirectory, "source.png");
            Assert.True(OpenCvSharp.Cv2.ImWrite(sourcePath, image));
            component.Load(sourcePath);
            component.SetRoi("10", "20", "30", "20");

            Assert.True(component.HasSelectedRoi);
            Assert.Equal(10, component.RoiX);
            Assert.Equal(30, component.RoiWidth);
            Assert.Equal("RGB(30,20,10) / #1E140A", component.MeasureRoiColor());
            string previewPath = component.SaveRoiPreview();
            Assert.True(File.Exists(previewPath));

            string ngId = component.SaveTrainingSample(datasetDirectory, "NG");
            string okId = component.SaveTrainingSample(datasetDirectory, "OK");
            string ngLabelPath = Path.Combine(datasetDirectory, "detection", "labels", ngId + ".txt");
            string okLabelPath = Path.Combine(datasetDirectory, "detection", "labels", okId + ".txt");
            Assert.Equal("0 0.25 0.375 0.3 0.25", File.ReadAllText(ngLabelPath));
            Assert.Equal(string.Empty, File.ReadAllText(okLabelPath));
            using var crop = OpenCvSharp.Cv2.ImRead(Path.Combine(datasetDirectory, "classification", "NG", ngId + ".png"));
            using var fullImage = OpenCvSharp.Cv2.ImRead(Path.Combine(datasetDirectory, "detection", "images", ngId + ".png"));
            Assert.Equal(new OpenCvSharp.Size(30, 20), crop.Size());
            Assert.Equal(new OpenCvSharp.Size(100, 80), fullImage.Size());

            Assert.Throws<ArgumentException>(() => component.SaveTrainingSample(datasetDirectory, "MAYBE"));
            Assert.Throws<ArgumentOutOfRangeException>(() => component.SetRoi("90", "70", "30", "20"));
        }
        finally
        {
            if (Directory.Exists(workingDirectory)) Directory.Delete(workingDirectory, recursive: true);
        }
    }

    [Fact]
    public void ProcessingAndInvalidParametersFailExplicitly()
    {
        using var component = new OpenCvComponent();
        Assert.Throws<InvalidOperationException>(() => component.ToGray());
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Blur(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Canny(160, 80));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Threshold(256));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Resize(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.Crop(-1, 0, 10, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.AddTextWatermark(new string('x', 257)));
        Assert.Throws<FormatException>(() => component.ConfigureInspection("bad", "25"));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.ConfigureInspection("256", "25"));

        component.CreateDemoImage();
        Assert.Throws<ArgumentException>(() => component.Save("not-an-image.txt"));
    }
}
