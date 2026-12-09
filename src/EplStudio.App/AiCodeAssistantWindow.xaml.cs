using System.Threading;
using System.Windows;

namespace EplStudio.App;

public partial class AiCodeAssistantWindow : Window
{
    private readonly string _language;
    private readonly string _currentSource;
    private readonly string _diagnostics;
    private readonly CancellationTokenSource _generationCancellation = new();
    private bool _isGenerating;
    private bool _isSwitchingProvider;
    private string _loadedProviderId = "";

    public string? GeneratedCode { get; private set; }

    public AiCodeAssistantWindow(string language, string currentSource, string diagnostics)
    {
        InitializeComponent();
        _language = language;
        _currentSource = currentSource;
        _diagnostics = diagnostics;
        LanguageText.Text = $"目标语言：{language switch { "epl" => "EPL", "csharp" => "C#", "cpp" => "C++", _ => language }}。生成结果会替换当前编辑器文档。";
        AiProviderSettings settings = AiFormDesignService.LoadSettings();
        _loadedProviderId = settings.ProviderId;
        ProviderBox.ItemsSource = AiProviderCatalog.Presets;
        ProviderBox.SelectedItem = AiProviderCatalog.Get(settings.ProviderId);
        BaseUrlBox.Text = settings.BaseUrl;
        ModelBox.Text = settings.Model;
        ApiKeyBox.Password = settings.ApiKey;
        ApiKeyBox.IsEnabled = AiProviderCatalog.Get(settings.ProviderId).RequiresApiKey;
        BaseUrlBox.TextChanged += Input_Changed;
        ModelBox.TextChanged += Input_Changed;
        ApiKeyBox.PasswordChanged += Input_Changed;
        PromptBox.TextChanged += Input_Changed;
        IncludeContextCheckBox.Checked += Input_Changed;
        IncludeContextCheckBox.Unchecked += Input_Changed;
        Closing += AiCodeAssistantWindow_Closing;
        Closed += (_, _) => _generationCancellation.Dispose();
    }

    private async void GenerateButton_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        ApplyButton.IsEnabled = false;
        GeneratedCode = null;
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
            string source = IncludeContextCheckBox.IsChecked == true ? _currentSource : "";
            string diagnostics = IncludeContextCheckBox.IsChecked == true ? _diagnostics : "";
            string code = await AiFormDesignService.GenerateCodeAsync(
                settings, _language, PromptBox.Text, source, diagnostics, _generationCancellation.Token);
            GeneratedCode = code;
            PreviewBox.Text = code;
            ApplyButton.IsEnabled = true;
            StatusText.Text = "代码已生成。确认预览后点击“应用并生成”，随后使用现有编译器构建项目。";
        }
        catch (OperationCanceledException) when (_generationCancellation.IsCancellationRequested)
        {
            if (IsLoaded) StatusText.Text = "生成请求已取消。";
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or System.IO.IOException or
            UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or
            FormatException or System.Security.Cryptography.CryptographicException or System.ComponentModel.Win32Exception or ArgumentException)
        {
            StatusText.Text = "生成失败：" + ex.Message;
            MessageBox.Show(this, ex.Message, "AI 代码生成失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
        }
    }

    private void ProviderBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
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
            Input_Changed(this, new RoutedEventArgs());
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
        if (GeneratedCode is null) return;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Input_Changed(object sender, RoutedEventArgs e)
    {
        if (ApplyButton is null) return;
        GeneratedCode = null;
        ApplyButton.IsEnabled = false;
        PreviewBox.Clear();
        if (!_isGenerating) StatusText.Text = "连接信息或要求已更改，请重新生成代码。";
    }

    private void AiCodeAssistantWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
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
        IncludeContextCheckBox.IsEnabled = !busy;
        if (busy) ApplyButton.IsEnabled = false;
    }
}
