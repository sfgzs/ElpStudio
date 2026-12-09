using System.Runtime.InteropServices;
#if NET5_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using Microsoft.Win32;

namespace EplStudio.Runtime;

#if NET5_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public static class WindowsStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool EnableCurrentUser() => SetRegistryStartup(Registry.CurrentUser, enabled: true);

    public static bool DisableCurrentUser() => SetRegistryStartup(Registry.CurrentUser, enabled: false);

    public static bool EnableAllUsers() => SetRegistryStartup(Registry.LocalMachine, enabled: true);

    public static bool DisableAllUsers() => SetRegistryStartup(Registry.LocalMachine, enabled: false);

    public static bool EnableStartupFolder()
    {
        string executablePath = GetExecutablePath();
        string shortcutPath = GetStartupShortcutPath();
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath)!);

        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new PlatformNotSupportedException("未找到 Windows Script Host，无法创建启动文件夹快捷方式。");
        object shellObject = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("无法创建 Windows Script Host 对象。");
        object? shortcutObject = null;
        try
        {
            dynamic shell = shellObject;
            shortcutObject = shell.CreateShortcut(shortcutPath);
            dynamic shortcut = shortcutObject;
            shortcut.TargetPath = executablePath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(executablePath)!;
            shortcut.Description = "当前用户登录时启动应用";
            shortcut.WindowStyle = 1;
            shortcut.Save();
            return File.Exists(shortcutPath);
        }
        finally
        {
            if (shortcutObject is not null && Marshal.IsComObject(shortcutObject))
                Marshal.FinalReleaseComObject(shortcutObject);
            if (Marshal.IsComObject(shellObject))
                Marshal.FinalReleaseComObject(shellObject);
        }
    }

    public static bool DisableStartupFolder()
    {
        string shortcutPath = GetStartupShortcutPath();
        if (!File.Exists(shortcutPath)) return true;
        File.Delete(shortcutPath);
        return !File.Exists(shortcutPath);
    }

    public static bool CancelCurrentUserStartup()
    {
        bool registryRemoved = DisableCurrentUser();
        bool shortcutRemoved = DisableStartupFolder();
        return registryRemoved && shortcutRemoved;
    }

    private static bool SetRegistryStartup(RegistryKey root, bool enabled)
    {
        string valueName = Path.GetFileNameWithoutExtension(GetExecutablePath());
        if (enabled)
        {
            using RegistryKey key = root.CreateSubKey(RunKeyPath, writable: true)
                ?? throw new InvalidOperationException($"无法打开 Windows 启动注册表项：{root.Name}\\{RunKeyPath}");
            key.SetValue(valueName, $"\"{GetExecutablePath()}\"", RegistryValueKind.String);
            return string.Equals(key.GetValue(valueName) as string, $"\"{GetExecutablePath()}\"", StringComparison.OrdinalIgnoreCase);
        }

        using RegistryKey? existingKey = root.OpenSubKey(RunKeyPath, writable: true);
        if (existingKey is null) return true;
        existingKey.DeleteValue(valueName, throwOnMissingValue: false);
        return existingKey.GetValue(valueName) is null;
    }

    private static string GetExecutablePath()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("开机自启功能仅支持 Windows。");
        string executablePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("无法确定当前程序的可执行文件路径。");
        if (!Path.IsPathFullyQualified(executablePath) || !File.Exists(executablePath))
            throw new FileNotFoundException("当前程序文件不存在或不是完整路径，无法配置开机自启。", executablePath);
        return Path.GetFullPath(executablePath);
    }

    private static string GetStartupShortcutPath()
    {
        string startupDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (string.IsNullOrWhiteSpace(startupDirectory))
            throw new InvalidOperationException("无法确定当前用户的 Windows 启动文件夹。");
        string appName = Path.GetFileNameWithoutExtension(GetExecutablePath());
        return Path.Combine(startupDirectory, appName + ".lnk");
    }
}
