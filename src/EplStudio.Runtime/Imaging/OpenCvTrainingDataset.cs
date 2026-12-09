using System.Globalization;
using OpenCvSharp;

namespace EplStudio.Runtime.Imaging;

public static class OpenCvTrainingDataset
{
    public static string SaveSample(string datasetDirectory, Mat image, Rect roi, string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(datasetDirectory);
        ArgumentNullException.ThrowIfNull(image);
        if (image.Empty()) throw new ArgumentException("训练样本图像不能为空。", nameof(image));
        if (label is not ("OK" or "NG")) throw new ArgumentException("样本类别必须为 OK 或 NG。", nameof(label));
        if (roi.Width < 1 || roi.Height < 1 || roi.X < 0 || roi.Y < 0 ||
            roi.X > image.Width - roi.Width || roi.Y > image.Height - roi.Height)
            throw new ArgumentOutOfRangeException(nameof(roi), "ROI 必须完整位于原图范围内。");

        string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string basePath = string.IsNullOrWhiteSpace(documentsPath)
            ? AppContext.BaseDirectory
            : Path.Combine(documentsPath, "EplStudio");
        string root = Path.GetFullPath(Path.IsPathRooted(datasetDirectory)
            ? datasetDirectory
            : Path.Combine(basePath, datasetDirectory));
        string sampleId = $"{DateTime.UtcNow:yyyyMMddTHHmmssfffZ}_{Guid.NewGuid():N}";
        string staging = Path.Combine(root, $".staging-{sampleId}");
        string[] destinations =
        {
            Path.Combine(root, "classification", label, sampleId + ".png"),
            Path.Combine(root, "detection", "images", sampleId + ".png"),
            Path.Combine(root, "detection", "labels", sampleId + ".txt")
        };
        var committed = new List<string>();

        try
        {
            Directory.CreateDirectory(staging);
            using (var crop = new Mat(image, roi))
            {
                if (!Cv2.ImWrite(Path.Combine(staging, "classification.png"), crop))
                    throw new IOException("无法写入 ROI 分类样本图像。");
            }
            if (!Cv2.ImWrite(Path.Combine(staging, "detection.png"), image))
                throw new IOException("无法写入目标检测样本图像。");

            double centerX = (roi.X + roi.Width / 2.0) / image.Width;
            double centerY = (roi.Y + roi.Height / 2.0) / image.Height;
            double normalizedWidth = (double)roi.Width / image.Width;
            double normalizedHeight = (double)roi.Height / image.Height;
            string detectionLabel = label == "NG"
                ? string.Join(' ', new[] { 0, centerX, centerY, normalizedWidth, normalizedHeight }
                    .Select(value => value.ToString("0.######", CultureInfo.InvariantCulture)))
                : string.Empty;
            File.WriteAllText(Path.Combine(staging, "detection.txt"), detectionLabel);

            foreach (string destination in destinations) Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            string[] stagedFiles =
            {
                Path.Combine(staging, "classification.png"),
                Path.Combine(staging, "detection.png"),
                Path.Combine(staging, "detection.txt")
            };
            for (int index = 0; index < destinations.Length; index++)
            {
                File.Move(stagedFiles[index], destinations[index]);
                committed.Add(destinations[index]);
            }
            return sampleId;
        }
        catch
        {
            foreach (string path in committed)
                if (File.Exists(path)) File.Delete(path);
            throw;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }
}
