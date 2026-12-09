using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace EplStudio.App;

public partial class ProjectPropertiesWindow : Window
{
    private readonly string _entryFile;
    private readonly string _projectDirectory;
    private bool _isInitializing = true;

    public ProjectPropertiesWindow(EplProject project, string projectDirectory, IReadOnlyList<string> formNames)
    {
        InitializeComponent();
        _entryFile = project.EntryFile;
        _projectDirectory = Path.GetFullPath(projectDirectory);
        ProjectPathText.Text = _projectDirectory;
        ProjectFileBox.Text = Path.Combine(_projectDirectory, "project.json");
        ProjectDirectoryBox.Text = _projectDirectory;
        ProjectNameBox.Text = project.Name;
        EntryFileBox.Text = NormalizeEntryFile(project.EntryFile);
        VersionBox.Text = project.Version;
        ProjectLanguageBox.SelectedIndex = project.Language.ToLowerInvariant() switch
        {
            "csharp" => 1,
            "cpp" or "c" => 2,
            _ => 0,
        };
        string outputType = NormalizeOutputType(project.OutputType, project.Language);
        OutputTypeBox.SelectedItem = OutputTypeBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), outputType, System.StringComparison.OrdinalIgnoreCase));
        PlatformBox.SelectedIndex = string.Equals(project.Platform, "x86", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        foreach (string formName in formNames.Distinct(System.StringComparer.OrdinalIgnoreCase))
        {
            StartupFormBox.Items.Add(new ComboBoxItem { Content = formName, Tag = formName });
            FormsListBox.Items.Add(formName + (formName.Equals(project.MainFormName, System.StringComparison.OrdinalIgnoreCase) ? "（主程序窗口）" : "（子窗体）"));
        }
        StartupFormBox.SelectedItem = StartupFormBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), project.MainFormName, System.StringComparison.OrdinalIgnoreCase));

        PopulateTargetFrameworks(project.TargetFramework);
        CategoryList.SelectedIndex = 0;
        _isInitializing = false;
        UpdateLanguageFields();
        UpdateOutputName();
    }

    public string ProjectName => ProjectNameBox.Text.Trim();
    public string Version => VersionBox.Text.Trim();
    public string EntryFile => NormalizeEntryFile(EntryFileBox.Text);
    public string ProjectLanguage => (ProjectLanguageBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "epl";
    public string OutputType => (OutputTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "window";
    public string Platform => (PlatformBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "x64";
    public string TargetFramework => (TargetFrameworkBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "net8.0";
    public string MainFormName => (StartupFormBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "MainForm";

    private void CategoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GeneralPage is null) return;
        GeneralPage.Visibility = CategoryList.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        BuildPage.Visibility = CategoryList.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        FilesPage.Visibility = CategoryList.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ProjectNameBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateOutputName();

    private void OutputTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StartupFormBox is null) return;
        UpdateStartupFormAvailability();
        UpdateOutputTypeHint();
        UpdateTargetOperatingSystem();
        UpdateOutputName();
        if (!_isInitializing) PopulateTargetFrameworks(TargetFramework);
    }

    private void PlatformBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing && PlatformBox is not null)
            PopulateTargetFrameworks(TargetFramework);
    }

    private void TargetFrameworkBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TargetFrameworkHint is null) return;
        TargetFrameworkHint.Text = IsTargetFrameworkInstalled(TargetFramework, Platform, RequiresWindowsDesktop, RequiresAspNetCore)
            ? $"使用本机已安装的 {TargetFramework} {(Platform == "x86" ? "32" : "64")}-bit 运行时及 targeting pack。"
            : $"未找到 {TargetFramework} {Platform} 运行时或 targeting pack" +
              (RequiresWindowsDesktop ? "及对应 Windows Desktop Runtime/targeting pack。" : RequiresAspNetCore ? "及对应 ASP.NET Core Runtime/targeting pack。" : "。");
    }

    private void ProjectLanguage_Changed()
    {
        if (!_isInitializing) PopulateTargetFrameworks(TargetFramework);
    }

    private void ProjectLanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || ProjectLanguageBox is null) return;
        UpdateLanguageFields(forceDefaultOutputType: true);
    }

    private void UpdateLanguageFields(bool forceDefaultOutputType = false)
    {
        string language = ProjectLanguage;
        string extension = GetLanguageExtension(language);
        if (!_isInitializing)
            EntryFileBox.Text = Path.ChangeExtension(NormalizeEntryFile(EntryFileBox.Text), extension);
        WindowOutputTypeItem.IsEnabled = language != "cpp";
        WebOutputTypeItem.IsEnabled = language == "csharp";
        if ((language == "cpp" && OutputType is "window" or "web") ||
            (language == "epl" && OutputType == "web") ||
            (forceDefaultOutputType && language is "cpp" or "csharp"))
            OutputTypeBox.SelectedItem = OutputTypeBox.Items
                .OfType<ComboBoxItem>()
                .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), "console", System.StringComparison.OrdinalIgnoreCase));
        UpdateStartupFormAvailability();
        UpdateOutputTypeHint();
        UpdateTargetOperatingSystem();
        UpdateOutputName();
        if (!_isInitializing) ProjectLanguage_Changed();
    }

    private bool RequiresWindowsDesktop => ProjectLanguage != "cpp" && OutputType == "window";
    private bool RequiresAspNetCore => ProjectLanguage == "csharp" && OutputType == "web";

    private static string NormalizeOutputType(string? outputType, string language)
    {
        string normalized = outputType?.Trim().ToLowerInvariant() ?? "";
        if (normalized == "library") return "library";
        if (language == "cpp") return "console";
        if (language == "csharp" && normalized == "web") return "web";
        return normalized == "console" ? "console" : "window";
    }

    private void UpdateOutputTypeHint()
    {
        OutputTypeHint.Text = OutputType switch
        {
            "library" => ProjectLanguage == "cpp"
                ? "生成原生 C++ DLL；类库不能直接运行。"
                : ProjectLanguage == "epl"
                    ? "生成 .NET DLL；仅接受公开类型/子程序定义，不会执行顶层语句或窗体。"
                    : "生成 .NET DLL；类库没有应用入口，不能直接运行或调试。",
            "console" => "生成可执行控制台程序；可直接生成、运行和调试。",
            "web" => "生成 ASP.NET Core 网页应用 EXE；运行后自动打开浏览器。仅 C# 项目支持。",
            _ => "生成 Windows 桌面窗口程序。"
        };
    }

    private void UpdateTargetOperatingSystem()
    {
        if (TargetOperatingSystemBox is null) return;
        (TargetOperatingSystemBox.Text, TargetOperatingSystemHint.Text) = OutputType == "window"
            ? ("Windows（WPF 桌面）", "当前编译器不能指定 Windows 最低版本；兼容范围由所选 .NET 运行时和 Windows Desktop Runtime 决定。")
            : OutputType == "web"
                ? ("跨平台（ASP.NET Core）", "网页应用以 Kestrel 提供 HTTP 服务；本机运行需要对应 .NET Runtime 和 ASP.NET Core Runtime。")
            : ProjectLanguage == "cpp"
                ? ("Windows（MSVC 原生）", "使用 MSVC C++ 工具链和 Windows SDK；当前项目属性不提供最低 Windows 版本或 Windows SDK 版本设置。")
                : (".NET（未指定操作系统版本）", "控制台程序和类库使用所选 .NET TFM；当前编译器不设置 RuntimeIdentifier 或最低 Windows 版本。实际平台兼容性还取决于引用的 API。");
    }

    private void PopulateTargetFrameworks(string preferredFramework)
    {
        if (TargetFrameworkBox is null) return;
        string[] installedFrameworks = GetInstalledTargetFrameworks(Platform, RequiresWindowsDesktop, RequiresAspNetCore);
        string selectedFramework = NormalizeTargetFramework(preferredFramework);
        TargetFrameworkBox.Items.Clear();
        foreach (string framework in installedFrameworks)
            TargetFrameworkBox.Items.Add(new ComboBoxItem { Content = $".NET {framework[3..]}", Tag = framework });
        if (!installedFrameworks.Contains(selectedFramework, System.StringComparer.OrdinalIgnoreCase))
            TargetFrameworkBox.Items.Add(new ComboBoxItem { Content = $".NET {selectedFramework[3..]}（未安装）", Tag = selectedFramework });
        TargetFrameworkBox.SelectedItem = TargetFrameworkBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), selectedFramework, System.StringComparison.OrdinalIgnoreCase));
        TargetFrameworkBox.IsEnabled = ProjectLanguage != "cpp";
        if (installedFrameworks.Length == 0)
            TargetFrameworkHint.Text = RequiresAspNetCore
                ? "未检测到同时具备 ASP.NET Core Runtime 和 targeting pack 的 .NET 8 或更高版本。"
                : "未检测到同时具备运行时和 targeting pack 的 .NET 8 或更高版本。";
        else if (installedFrameworks.Contains(selectedFramework, System.StringComparer.OrdinalIgnoreCase))
            TargetFrameworkHint.Text = RequiresAspNetCore
                ? "可选版本已验证 .NET Runtime、ASP.NET Core Runtime 及对应 targeting pack 均已安装。"
                : "可选版本依据所选架构下已安装的运行时及编译参考程序集列出；窗口程序还要求 Windows Desktop Runtime 和 targeting pack。";
        else
            TargetFrameworkHint.Text = $"当前项目目标 {selectedFramework} 未安装；请选择已安装的目标框架，或先安装对应运行时。";
    }

    private static string[] GetInstalledTargetFrameworks(string platform, bool requireWindowsDesktop, bool requireAspNetCore = false)
    {
        string architectureSuffix = platform == "x86" ? "_X86" : "_X64";
        string programFiles = Environment.GetFolderPath(platform == "x86" ? Environment.SpecialFolder.ProgramFilesX86 : Environment.SpecialFolder.ProgramFiles);
        var roots = new[]
        {
            Environment.GetEnvironmentVariable("DOTNET_ROOT" + architectureSuffix),
            platform == "x86" ? null : Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            Path.Combine(programFiles, "dotnet"),
        };
        var frameworks = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (string root in roots.OfType<string>().Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path)))
        {
            string runtimeDirectory = Path.Combine(root!, "shared", "Microsoft.NETCore.App");
            if (!Directory.Exists(runtimeDirectory)) continue;
            string desktopDirectory = Path.Combine(root!, "shared", "Microsoft.WindowsDesktop.App");
            string aspNetCoreDirectory = Path.Combine(root!, "shared", "Microsoft.AspNetCore.App");
            foreach (string runtimePath in Directory.GetDirectories(runtimeDirectory))
            {
                if (!System.Version.TryParse(Path.GetFileName(runtimePath), out System.Version? version) || version.Major < 8) continue;
                if (!HasTargetingPack(root!, "Microsoft.NETCore.App.Ref", version.Major)) continue;
                if (requireWindowsDesktop &&
                    (!HasRuntimeMajor(desktopDirectory, version.Major) || !HasTargetingPack(root!, "Microsoft.WindowsDesktop.App.Ref", version.Major))) continue;
                if (requireAspNetCore &&
                    (!HasRuntimeMajor(aspNetCoreDirectory, version.Major) || !HasTargetingPack(root!, "Microsoft.AspNetCore.App.Ref", version.Major))) continue;
                frameworks.Add($"net{version.Major}.0");
            }
        }
        return frameworks.OrderByDescending(framework => int.Parse(framework.AsSpan(3, framework.Length - 5), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    }

    private static bool IsTargetFrameworkInstalled(string framework, string platform, bool requireWindowsDesktop, bool requireAspNetCore = false) =>
        GetInstalledTargetFrameworks(platform, requireWindowsDesktop, requireAspNetCore).Contains(NormalizeTargetFramework(framework), System.StringComparer.OrdinalIgnoreCase);

    private static bool HasTargetingPack(string root, string packName, int major)
    {
        string packRoot = Path.Combine(root, "packs", packName);
        return Directory.Exists(packRoot) && Directory.GetDirectories(packRoot).Any(path =>
            System.Version.TryParse(Path.GetFileName(path), out System.Version? version) && version.Major == major &&
            Directory.Exists(Path.Combine(path, "ref", $"net{major}.0")));
    }

    private static bool HasRuntimeMajor(string runtimeDirectory, int major) =>
        Directory.Exists(runtimeDirectory) && Directory.GetDirectories(runtimeDirectory).Any(path =>
            System.Version.TryParse(Path.GetFileName(path), out System.Version? version) && version.Major == major);

    private static string NormalizeTargetFramework(string? framework) =>
        Regex.IsMatch(framework ?? "", "^net[0-9]+\\.0$", RegexOptions.IgnoreCase) ? framework!.ToLowerInvariant() : "net8.0";

    private void UpdateStartupFormAvailability()
    {
        bool canSelectStartupForm = ProjectLanguage == "epl" && OutputType == "window" && StartupFormBox.Items.Count > 0;
        StartupFormBox.IsEnabled = canSelectStartupForm;
        StartupFormHint.Text = canSelectStartupForm
            ? "此窗体是应用的主程序窗口（Application.MainWindow）；其他窗体作为子窗体打开。关闭主程序窗口会退出应用。"
            : "仅 EPL 窗口程序可指定主程序窗口。";
    }

    private static string GetLanguageExtension(string language) => language switch
    {
        "csharp" => ".cs",
        "cpp" => ".cpp",
        _ => ".e",
    };

    private string NormalizeEntryFile(string entryFile)
    {
        if (string.IsNullOrWhiteSpace(entryFile)) return Path.ChangeExtension(_entryFile, GetLanguageExtension(ProjectLanguage));
        string fullPath = Path.GetFullPath(Path.Combine(_projectDirectory, entryFile));
        return Path.GetRelativePath(_projectDirectory, fullPath);
    }

    private void BrowseEntryFile_Click(object sender, RoutedEventArgs e)
    {
        string extension = GetLanguageExtension(ProjectLanguage);
        var dialog = new OpenFileDialog
        {
            Title = "选择项目入口源文件",
            InitialDirectory = _projectDirectory,
            Filter = $"{ProjectLanguage.ToUpperInvariant()} 源文件 (*{extension})|*{extension}|所有文件 (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        string selectedPath = Path.GetFullPath(dialog.FileName);
        string relativePath = Path.GetRelativePath(_projectDirectory, selectedPath);
        if (Path.IsPathRooted(relativePath) || relativePath == ".." ||
            relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            !Path.GetExtension(selectedPath).Equals(extension, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, $"请选择工程目录内扩展名为 {extension} 的源文件。", "项目属性", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        EntryFileBox.Text = relativePath;
    }

    private void UpdateOutputName()
    {
        string name = string.IsNullOrWhiteSpace(ProjectNameBox.Text) ? "程序" : ProjectNameBox.Text.Trim();
        foreach (char invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');
        string extension = OutputType == "library" ? ".dll" : ".exe";
        OutputNameText.Text = name + extension;

        string? validationError = GetProjectNameError(ProjectNameBox.Text);
        ProjectNameHint.Text = validationError ?? $"此名称将用作生成的 {extension} 文件名。";
        ProjectNameHint.Foreground = validationError is null
            ? System.Windows.Media.Brushes.Gray
            : System.Windows.Media.Brushes.Firebrick;
    }

    private static string? GetProjectNameError(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "项目名称不能为空。";
        if (name.EndsWith(' ') || name.EndsWith('.')) return "项目名称不能以空格或句点结尾。";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "项目名称不能包含文件名不允许的字符。";
        string deviceName = name.Split('.')[0];
        if (deviceName.Equals("CON", System.StringComparison.OrdinalIgnoreCase) ||
            deviceName.Equals("PRN", System.StringComparison.OrdinalIgnoreCase) ||
            deviceName.Equals("AUX", System.StringComparison.OrdinalIgnoreCase) ||
            deviceName.Equals("NUL", System.StringComparison.OrdinalIgnoreCase) ||
            System.Text.RegularExpressions.Regex.IsMatch(deviceName, "^(COM|LPT)[1-9]$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return "项目名称不能使用 Windows 保留设备名。";
        return null;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        string? projectNameError = GetProjectNameError(ProjectNameBox.Text.Trim());
        if (projectNameError is not null)
        {
            MessageBox.Show(this, projectNameError, "项目属性", MessageBoxButton.OK, MessageBoxImage.Warning);
            CategoryList.SelectedIndex = 0;
            ProjectNameBox.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(VersionBox.Text))
        {
            MessageBox.Show(this, "项目版本不能为空。", "项目属性", MessageBoxButton.OK, MessageBoxImage.Warning);
            CategoryList.SelectedIndex = 0;
            VersionBox.Focus();
            return;
        }
        if (ProjectLanguage == "epl" && OutputType == "window" && StartupFormBox.SelectedItem is null)
        {
            MessageBox.Show(this, "请选择主程序窗口。", "项目属性", MessageBoxButton.OK, MessageBoxImage.Warning);
            CategoryList.SelectedIndex = 1;
            StartupFormBox.Focus();
            return;
        }
        string entryFile = EntryFile;
        string fullEntryPath = Path.GetFullPath(Path.Combine(_projectDirectory, entryFile));
        string relativeEntryPath = Path.GetRelativePath(_projectDirectory, fullEntryPath);
        if (Path.IsPathRooted(relativeEntryPath) || relativeEntryPath == ".." ||
            relativeEntryPath.StartsWith(".." + Path.DirectorySeparatorChar, System.StringComparison.Ordinal) ||
            !Path.GetExtension(entryFile).Equals(GetLanguageExtension(ProjectLanguage), System.StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, $"入口源文件必须位于工程目录内，并使用 {GetLanguageExtension(ProjectLanguage)} 扩展名。", "项目属性", MessageBoxButton.OK, MessageBoxImage.Warning);
            CategoryList.SelectedIndex = 2;
            return;
        }
        DialogResult = true;
    }
}
