using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using EplStudio.Language.Compiler;

namespace EplStudio.App;

public partial class AiFormDesignerWindow : Window
{
    private readonly CancellationTokenSource _generationCancellation = new();
    private bool _isGenerating;
    private bool _isSwitchingProvider;
    private string _loadedProviderId = "";
    private readonly ObservableCollection<AiFormAttachmentItem> _imageAttachments = new();

    public FormDefinition? GeneratedForm { get; private set; }

    public AiFormDesignerWindow(string? initialPrompt = null)
    {
        InitializeComponent();
        ImageAttachmentsList.ItemsSource = _imageAttachments;
        if (!string.IsNullOrWhiteSpace(initialPrompt)) PromptBox.Text = initialPrompt;
        AiProviderSettings settings = AiFormDesignService.LoadSettings();
        _loadedProviderId = settings.ProviderId;
        ProviderBox.ItemsSource = AiProviderCatalog.Presets;
        ProviderBox.SelectedItem = AiProviderCatalog.Get(settings.ProviderId);
        BaseUrlBox.Text = settings.BaseUrl;
        ModelBox.Text = settings.Model;
        ApiKeyBox.Password = settings.ApiKey;
        ApiKeyBox.IsEnabled = AiProviderCatalog.Get(settings.ProviderId).RequiresApiKey;
        BaseUrlBox.TextChanged += ConnectionInput_Changed;
        ModelBox.TextChanged += ConnectionInput_Changed;
        ApiKeyBox.PasswordChanged += ConnectionInput_Changed;
        PromptBox.TextChanged += ConnectionInput_Changed;
        Closing += AiFormDesignerWindow_Closing;
        Closed += (_, _) => _generationCancellation.Dispose();
    }

    private async void GenerateButton_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        ApplyButton.IsEnabled = false;
        GeneratedForm = null;
        PreviewBox.Clear();
        StatusText.Text = "正在请求 AI 服务…";
        try
        {
            var settings = new AiProviderSettings
            {
                ProviderId = _loadedProviderId,
                BaseUrl = BaseUrlBox.Text.Trim(),
                Model = ModelBox.Text.Trim(),
                ApiKey = ApiKeyBox.Password,
            };
            AiFormDesignService.SaveSettings(settings);
            if (string.IsNullOrWhiteSpace(PromptBox.Text) && _imageAttachments.Count == 0)
                throw new InvalidOperationException("请先描述窗体需求或添加参考图片。");
            IReadOnlyList<AiChatAttachment> attachments = await ReadImageAttachmentsAsync();
            FormDefinition form = await AiFormDesignService.GenerateAsync(settings, PromptBox.Text, _generationCancellation.Token, attachments: attachments);
            GeneratedForm = form;
            PreviewBox.Text = JsonSerializer.Serialize(new
            {
                form.Title,
                form.Width,
                form.Height,
                Controls = form.Controls.Select(control => new
                {
                    control.Type,
                    control.Name,
                    control.Text,
                    control.Items,
                    control.X,
                    control.Y,
                    control.Width,
                    control.Height,
                }),
            }, new JsonSerializerOptions { WriteIndented = true });
            ApplyButton.IsEnabled = true;
            StatusText.Text = $"已生成 {form.Controls.Count} 个控件。确认预览后点击“应用到设计器”。";
        }
        catch (OperationCanceledException) when (_generationCancellation.IsCancellationRequested)
        {
            if (IsLoaded) StatusText.Text = "生成请求已取消。";
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or System.IO.IOException or
            System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or
            System.Text.Json.JsonException or FormatException or System.Security.Cryptography.CryptographicException or
            System.ComponentModel.Win32Exception or ArgumentException)
        {
            StatusText.Text = "生成失败：" + ex.Message;
            MessageBox.Show(this, ex.Message, "AI 窗体设计失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void ProviderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSwitchingProvider || ProviderBox.SelectedItem is not AiProviderPreset preset || preset.Id == _loadedProviderId) return;
        try
        {
            SaveCurrentProviderSettings();
            AiProviderSettings settings = AiFormDesignService.LoadSettings(preset.Id);
            _isSwitchingProvider = true;
            _loadedProviderId = settings.ProviderId;
            BaseUrlBox.Text = settings.BaseUrl;
            ModelBox.Text = settings.Model;
            ApiKeyBox.Password = settings.ApiKey;
            ApiKeyBox.IsEnabled = preset.RequiresApiKey;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException or
            System.Text.Json.JsonException or FormatException or System.Security.Cryptography.CryptographicException or
            System.ComponentModel.Win32Exception or ArgumentException)
        {
            MessageBox.Show(this, ex.Message, "AI 服务商配置错误", MessageBoxButton.OK, MessageBoxImage.Error);
            ProviderBox.SelectedItem = AiProviderCatalog.Get(_loadedProviderId);
        }
        finally
        {
            _isSwitchingProvider = false;
            ConnectionInput_Changed(this, new RoutedEventArgs());
        }
    }

    private void SaveCurrentProviderSettings()
    {
        if (string.IsNullOrWhiteSpace(BaseUrlBox.Text) || string.IsNullOrWhiteSpace(ModelBox.Text)) return;
        AiFormDesignService.SaveSettings(new AiProviderSettings
        {
            ProviderId = _loadedProviderId,
            BaseUrl = BaseUrlBox.Text.Trim(),
            Model = ModelBox.Text.Trim(),
            ApiKey = ApiKeyBox.Password,
        });
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (GeneratedForm is null) return;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ConnectionInput_Changed(object sender, RoutedEventArgs e)
    {
        if (ApplyButton is null) return;
        GeneratedForm = null;
        ApplyButton.IsEnabled = false;
        PreviewBox.Clear();
        if (!_isGenerating) StatusText.Text = "连接信息或需求已更改，请重新生成预览。";
    }

    private void AiFormDesignerWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_isGenerating) _generationCancellation.Cancel();
    }

    private void SetBusy(bool busy)
    {
        _isGenerating = busy;
        GenerateButton.IsEnabled = !busy;
        BaseUrlBox.IsEnabled = !busy;
        ModelBox.IsEnabled = !busy;
        ApiKeyBox.IsEnabled = !busy && AiProviderCatalog.Get(_loadedProviderId).RequiresApiKey;
        PromptBox.IsEnabled = !busy;
        AddImageButton.IsEnabled = !busy;
        if (busy) ApplyButton.IsEnabled = false;
    }

    private sealed class AiFormAttachmentItem
    {
        public AiFormAttachmentItem(string filePath, BitmapSource? previewImage, long size)
        {
            FilePath = filePath;
            PreviewImage = previewImage;
            SizeText = size >= 1024 * 1024
                ? $"{size / 1024d / 1024d:0.0} MB"
                : $"{Math.Max(1, size / 1024)} KB";
        }

        public string FilePath { get; }
        public string FileName => Path.GetFileName(FilePath);
        public BitmapSource? PreviewImage { get; }
        public string SizeText { get; }
    }

    private void AddImageButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "添加参考图片",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.webp|PNG 图片|*.png|JPEG 图片|*.jpg;*.jpeg|WebP 图片|*.webp|所有文件|*.*",
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == true) AddImageAttachments(dialog.FileNames);
    }

    private void RemoveImageAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AiFormAttachmentItem attachment })
            _imageAttachments.Remove(attachment);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            AddImageAttachments(paths);
        e.Handled = true;
    }

    private void AddImageAttachments(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            try
            {
                if (_imageAttachments.Count >= 8)
                    throw new InvalidDataException("一次最多附加 8 张图片。");
                string fullPath = Path.GetFullPath(path);
                if (_imageAttachments.Any(item => item.FilePath.Equals(fullPath, StringComparison.OrdinalIgnoreCase))) continue;

                string extension = Path.GetExtension(fullPath).ToLowerInvariant();
                string mediaType = extension switch
                {
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".webp" => "image/webp",
                    _ => throw new InvalidDataException("只支持 PNG、JPEG 和 WebP 图片。"),
                };
                FileInfo info = new(fullPath);
                if (!info.Exists) throw new FileNotFoundException("找不到图片文件。", fullPath);
                if (info.Length is 0 or > 5 * 1024 * 1024)
                    throw new InvalidDataException("图片不能为空且每张不能超过 5 MB。");

                byte[] data = File.ReadAllBytes(fullPath);
                if (!ImageSignatureMatches(data, mediaType))
                    throw new InvalidDataException("图片扩展名与实际内容不匹配，已拒绝添加。");

                BitmapSource? preview = mediaType == "image/webp" ? null : CreateImagePreview(data);
                _imageAttachments.Add(new AiFormAttachmentItem(fullPath, preview, info.Length));
                StatusText.Text = $"已添加参考图片：{Path.GetFileName(fullPath)}";
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or InvalidOperationException)
            {
                StatusText.Text = "无法添加图片：" + ex.Message;
                MessageBox.Show(this, ex.Message, "参考图片", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private async Task<IReadOnlyList<AiChatAttachment>> ReadImageAttachmentsAsync()
    {
        var attachments = new List<AiChatAttachment>(_imageAttachments.Count);
        long totalBytes = 0;
        foreach (AiFormAttachmentItem item in _imageAttachments)
        {
            await using var stream = new FileStream(item.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length is 0 or > 5 * 1024 * 1024)
                throw new InvalidDataException($"图片“{item.FileName}”为空或超过 5 MB。");
            totalBytes += stream.Length;
            if (totalBytes > 15 * 1024 * 1024)
                throw new InvalidDataException("所有参考图片总大小不能超过 15 MB。");

            using var output = new MemoryStream((int)stream.Length);
            await stream.CopyToAsync(output, _generationCancellation.Token);
            byte[] data = output.ToArray();
            string extension = Path.GetExtension(item.FilePath).ToLowerInvariant();
            string mediaType = extension switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                _ => "image/webp",
            };
            if (!ImageSignatureMatches(data, mediaType))
                throw new InvalidDataException($"图片“{item.FileName}”内容已变化或不是有效图片。");
            attachments.Add(new AiChatAttachment(item.FileName, mediaType, data));
        }
        return attachments;
    }

    private static BitmapSource CreateImagePreview(byte[] data)
    {
        using var stream = new MemoryStream(data, writable: false);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 128;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static bool ImageSignatureMatches(byte[] data, string mediaType) => mediaType switch
    {
        "image/png" => data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF,
        "image/webp" => data.Length >= 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) && data.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        _ => false,
    };
}
