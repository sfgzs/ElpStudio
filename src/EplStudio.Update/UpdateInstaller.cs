using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace EplStudio.Update;

/// <summary>
/// 校验 SHA256 并生成/执行安装脚本。安装脚本在 IDE 退出后运行，
/// 解压 zip 到安装目录并重新启动 IDE，避免 DLL 被占用无法覆盖。
/// </summary>
public static class UpdateInstaller
{
    /// <summary>本地更新包存放目录（所有用户共享的可写位置）。</summary>
    public static string UpdatesDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EplStudio", "Updates");

    /// <summary>计算文件 SHA256，返回小写十六进制。</summary>
    public static string ComputeSha256(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>校验下载包；期望摘要为空时返回 true（公开仓库的 digest 可能被禁用）。</summary>
    public static bool Verify(string path, string? expectedSha256)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256)) return true;
        string actual = ComputeSha256(path);
        return string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 生成安装脚本。脚本等待指定进程退出 → 用 PowerShell 解压 zip 覆盖安装目录 → 重启 exe。
    /// 使用 UTF-8 without BOM，cmd 代码页 65001 输出中文。
    /// </summary>
    public static string BuildInstallScript(string zipPath, string installDirectory,
        string exeFileName, int parentProcessId)
    {
        if (string.IsNullOrWhiteSpace(zipPath)) throw new ArgumentException("zipPath 不能为空。", nameof(zipPath));
        if (string.IsNullOrWhiteSpace(installDirectory)) throw new ArgumentException("installDirectory 不能为空。", nameof(installDirectory));
        if (string.IsNullOrWhiteSpace(exeFileName)) throw new ArgumentException("exeFileName 不能为空。", nameof(exeFileName));

        string bat = Path.Combine(Path.GetTempPath(), $"eplstudio-update-{Guid.NewGuid():N}.cmd");
        string waitSeconds = "60";
        // cmd / PowerShell 都使用绝对路径加引号，避免空格路径问题。
        string script = new StringBuilder()
            .AppendLine("@echo off")
            .AppendLine("chcp 65001 >nul")
            .AppendLine("setlocal enabledelayedexpansion")
            .AppendLine("set /a WAITED=0")
            .AppendLine($"set ZIP={Quote(zipPath)}")
            .AppendLine($"set DEST={Quote(installDirectory)}")
            .AppendLine($"set EXE={Quote(Path.Combine(installDirectory, exeFileName))}")
            .AppendLine($"echo 正在等待 EplStudio 退出（进程 {parentProcessId}）...")
            .AppendLine($":wait")
            .AppendLine($"tasklist /FI \"PID eq {parentProcessId}\" 2>nul | findstr /C:\"{parentProcessId}\" >nul")
            .AppendLine("if %errorlevel% equ 0 (")
            .AppendLine("  set /a WAITED+=1")
            .AppendLine($"  if !WAITED! GTR {waitSeconds} goto continue")
            .AppendLine("  timeout /t 1 /nobreak >nul")
            .AppendLine("  goto wait")
            .AppendLine(")")
            .AppendLine(":continue")
            .AppendLine("echo 正在解压更新包...")
            .AppendLine("powershell -NoProfile -ExecutionPolicy Bypass -Command \"^")
            .AppendLine($"  $ErrorActionPreference='Stop'; ^")
            .AppendLine($"  $zip=$env:ZIP.Trim('\\\"'); ^")
            .AppendLine($"  $dest=$env:DEST.Trim('\\\"'); ^")
            .AppendLine($"  $stage=Join-Path $env:TEMP ('eplstudio-update-stage-' + [guid]::NewGuid().ToString('N')); ^")
            .AppendLine("  Expand-Archive -LiteralPath $zip -DestinationPath $stage -Force; ^")
            .AppendLine("  Copy-Item -Path (Join-Path $stage '*') -Destination $dest -Recurse -Force; ^")
            .AppendLine("  Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue\"")
            .AppendLine("if %errorlevel% neq 0 (")
            .AppendLine("  echo 更新解压失败，请手动下载安装包。")
            .AppendLine("  pause")
            .AppendLine("  exit /b 1")
            .AppendLine(")")
            .AppendLine("echo 更新完成，正在重新启动 EplStudio...")
            .AppendLine("start \"\" %EXE%")
            .AppendLine("del \"%~f0\"")
            .ToString();
        File.WriteAllText(bat, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return bat;
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "") + "\"";

    /// <summary>启动安装脚本；脚本会自行等待本进程退出。</summary>
    public static Process Launch(string scriptPath)
    {
        var info = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = false,
            WindowStyle = ProcessWindowStyle.Normal,
            Arguments = "/c " + Quote(scriptPath),
        };
        return Process.Start(info) ?? throw new UpdateSourceException("无法启动更新安装脚本。");
    }
}
