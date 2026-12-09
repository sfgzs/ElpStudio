using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace EplStudio.App;

/// <summary>
/// 进程临时目录重定向。
/// WPF 在物化自定义光标(如 ListView/GridView 列头分隔条的 Split 光标)时,
/// 会通过 Cursor.LoadFromStream 在 %TEMP%\WPF\ 下创建临时文件
/// (FileHelper.CreateAndOpenTemporaryFile)。若当前环境对该进程树的
/// %TEMP% 路径写访问被拒(表现为 UnauthorizedAccessException,hr=0x80070005),
/// 启动或运行期(点击控件触发光标物化)都会崩溃。
/// 本模块初始化器在程序集任何入口代码之前执行,把进程 TEMP/TMP 重定向到
/// 第一个可写的候选目录,使 WPF 的临时物化落盘避开被拒路径。
/// </summary>
internal static class Startup
{
    [ModuleInitializer]
    internal static void RedirectTemp()
    {
        try
        {
            string[] candidates =
            {
                // 应用目录(开发期 bin\Debug 可写;发布到 Program Files 时不可写则跳过)
                Path.Combine(AppContext.BaseDirectory, ".wpf-temp"),
                // 用户本地应用数据
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EplStudio", "temp"),
            };

            string? chosen = null;
            foreach (var dir in candidates)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string probeFile = Path.Combine(dir, ".write-probe");
                    File.WriteAllBytes(probeFile, new byte[1]);
                    File.Delete(probeFile);
                    chosen = dir;
                    break;
                }
                catch
                {
                    // 不可写,尝试下一个候选
                }
            }

            // 所有候选均不可写时保持默认行为(让原有异常自然发生,便于定位)。
            if (chosen == null)
            {
                return;
            }

            Environment.SetEnvironmentVariable("TEMP", chosen);
            Environment.SetEnvironmentVariable("TMP", chosen);
        }
        catch
        {
            // 重定向失败不影响启动,保持默认 TEMP。
        }
    }
}
