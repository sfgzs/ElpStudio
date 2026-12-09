using System.Globalization;
using System.Runtime.InteropServices;
#if NET5_0_OR_GREATER
using System.Runtime.Versioning;
#endif
using Microsoft.Win32;

namespace EplStudio.Runtime;

#if NET5_0_OR_GREATER
[SupportedOSPlatform("windows")]
#endif
public static class WindowsSystemSupport
{
    public static string GetExecutablePath()
    {
        EnsureWindows();
        return Environment.ProcessPath is { Length: > 0 } path && Path.IsPathFullyQualified(path)
            ? Path.GetFullPath(path)
            : throw new InvalidOperationException("无法确定当前程序的完整可执行文件路径。");
    }

    public static string GetSpecialFolderPath(string name)
    {
        EnsureWindows();
        string normalizedName = name.Trim();
        if (normalizedName.Equals("临时目录", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Equals("临时", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Equals("temp", StringComparison.OrdinalIgnoreCase))
            return Path.GetTempPath();

        Environment.SpecialFolder folder = normalizedName.ToLowerInvariant() switch
        {
            "启动" or "当前用户启动" or "startup" => Environment.SpecialFolder.Startup,
            "所有用户启动" or "commonstartup" => Environment.SpecialFolder.CommonStartup,
            "桌面" or "desktop" => Environment.SpecialFolder.DesktopDirectory,
            "文档" or "我的文档" or "mydocuments" => Environment.SpecialFolder.MyDocuments,
            "应用数据" or "roamingapplicationdata" => Environment.SpecialFolder.ApplicationData,
            "本地应用数据" or "localapplicationdata" => Environment.SpecialFolder.LocalApplicationData,
            "公共应用数据" or "commonapplicationdata" => Environment.SpecialFolder.CommonApplicationData,
            "程序目录" or "程序" or "programfiles" => Environment.SpecialFolder.ProgramFiles,
            _ => throw new ArgumentException($"不支持的 Windows 特殊目录名称：{name}", nameof(name)),
        };
        string path = Environment.GetFolderPath(folder);
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException($"Windows 未返回特殊目录路径：{name}");
        return path;
    }

    public static string ReadRegistryString(string root, string subKeyPath, string valueName, string defaultValue = "")
    {
        using RegistryKey? key = OpenRegistryRoot(root).OpenSubKey(ValidateSubKeyPath(subKeyPath), writable: false);
        object? value = key?.GetValue(ValidateValueName(valueName), defaultValue, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? defaultValue;
    }

    public static bool WriteRegistryString(string root, string subKeyPath, string valueName, string value)
    {
        using RegistryKey key = OpenRegistryRoot(root).CreateSubKey(ValidateSubKeyPath(subKeyPath), writable: true)
            ?? throw new InvalidOperationException($"无法创建注册表项：{root}\\{subKeyPath}");
        string name = ValidateValueName(valueName);
        key.SetValue(name, value, RegistryValueKind.String);
        return string.Equals(key.GetValue(name) as string, value, StringComparison.Ordinal);
    }

    public static long ReadRegistryInteger(string root, string subKeyPath, string valueName, long defaultValue = 0)
    {
        using RegistryKey? key = OpenRegistryRoot(root).OpenSubKey(ValidateSubKeyPath(subKeyPath), writable: false);
        object? value = key?.GetValue(ValidateValueName(valueName), null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null) return defaultValue;
        try
        {
            return Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException)
        {
            throw new InvalidOperationException($"注册表值 {root}\\{subKeyPath}\\{valueName} 不是整数。", exception);
        }
    }

    public static bool WriteRegistryInteger(string root, string subKeyPath, string valueName, long value)
    {
        using RegistryKey key = OpenRegistryRoot(root).CreateSubKey(ValidateSubKeyPath(subKeyPath), writable: true)
            ?? throw new InvalidOperationException($"无法创建注册表项：{root}\\{subKeyPath}");
        string name = ValidateValueName(valueName);
        key.SetValue(name, value, RegistryValueKind.QWord);
        return key.GetValue(name) is long actualValue && actualValue == value;
    }

    public static bool RegistryValueExists(string root, string subKeyPath, string valueName)
    {
        using RegistryKey? key = OpenRegistryRoot(root).OpenSubKey(ValidateSubKeyPath(subKeyPath), writable: false);
        return key?.GetValueNames().Contains(ValidateValueName(valueName), StringComparer.OrdinalIgnoreCase) == true;
    }

    public static bool DeleteRegistryValue(string root, string subKeyPath, string valueName)
    {
        string name = ValidateValueName(valueName);
        using RegistryKey? key = OpenRegistryRoot(root).OpenSubKey(ValidateSubKeyPath(subKeyPath), writable: true);
        if (key is null) return true;
        key.DeleteValue(name, throwOnMissingValue: false);
        return !key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    public static bool CreateShortcut(string shortcutPath, string targetPath, string arguments = "", string workingDirectory = "", string description = "")
    {
        EnsureWindows();
        string fullTargetPath = Path.GetFullPath(RequirePath(targetPath, nameof(targetPath)));
        if (!File.Exists(fullTargetPath)) throw new FileNotFoundException("快捷方式目标文件不存在。", fullTargetPath);
        string fullShortcutPath = Path.GetFullPath(RequirePath(shortcutPath, nameof(shortcutPath)));
        if (!Path.GetExtension(fullShortcutPath).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("快捷方式文件必须使用 .lnk 扩展名。", nameof(shortcutPath));
        string? parentDirectory = Path.GetDirectoryName(fullShortcutPath);
        if (string.IsNullOrWhiteSpace(parentDirectory)) throw new ArgumentException("快捷方式必须包含父目录。", nameof(shortcutPath));
        Directory.CreateDirectory(parentDirectory);

        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new PlatformNotSupportedException("未找到 Windows Script Host，无法创建快捷方式。");
        object shellObject = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("无法创建 Windows Script Host 对象。");
        object? shortcutObject = null;
        try
        {
            dynamic shell = shellObject;
            shortcutObject = shell.CreateShortcut(fullShortcutPath);
            dynamic shortcut = shortcutObject;
            shortcut.TargetPath = fullTargetPath;
            shortcut.Arguments = arguments;
            shortcut.WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
                ? Path.GetDirectoryName(fullTargetPath)!
                : Path.GetFullPath(workingDirectory);
            shortcut.Description = description;
            shortcut.WindowStyle = 1;
            shortcut.Save();
            return File.Exists(fullShortcutPath);
        }
        finally
        {
            if (shortcutObject is not null && Marshal.IsComObject(shortcutObject))
                Marshal.FinalReleaseComObject(shortcutObject);
            if (Marshal.IsComObject(shellObject))
                Marshal.FinalReleaseComObject(shellObject);
        }
    }

    public static bool DeleteShortcut(string shortcutPath)
    {
        EnsureWindows();
        string fullPath = Path.GetFullPath(RequirePath(shortcutPath, nameof(shortcutPath)));
        if (!Path.GetExtension(fullPath).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("快捷方式文件必须使用 .lnk 扩展名。", nameof(shortcutPath));
        if (File.Exists(fullPath)) File.Delete(fullPath);
        return !File.Exists(fullPath);
    }

    private static RegistryKey OpenRegistryRoot(string root)
    {
        EnsureWindows();
        return root.Trim().ToUpperInvariant() switch
        {
            "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
            "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKCR" or "HKEY_CLASSES_ROOT" => Registry.ClassesRoot,
            "HKU" or "HKEY_USERS" => Registry.Users,
            "HKCC" or "HKEY_CURRENT_CONFIG" => Registry.CurrentConfig,
            _ => throw new ArgumentException($"不支持的注册表根键：{root}，可用 HKCU、HKLM、HKCR、HKU、HKCC。", nameof(root)),
        };
    }

    private static string ValidateSubKeyPath(string subKeyPath)
    {
        if (string.IsNullOrWhiteSpace(subKeyPath) || subKeyPath.StartsWith('\\') || subKeyPath.Contains('/'))
            throw new ArgumentException("注册表子项必须是非空的相对路径，使用反斜杠分隔。", nameof(subKeyPath));
        return subKeyPath;
    }

    private static string ValidateValueName(string valueName) =>
        valueName ?? throw new ArgumentNullException(nameof(valueName));

    private static string RequirePath(string path, string parameterName) =>
        !string.IsNullOrWhiteSpace(path) ? path : throw new ArgumentException("路径不能为空。", parameterName);

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("此 API 仅支持 Windows。");
    }
}
