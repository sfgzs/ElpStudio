using System.Collections;
using System.Diagnostics;
using System.Text;

namespace EplStudio.Runtime;

public static class ProcessDiagnostics
{
    public const int MaximumOutputBytes = 1024 * 1024;

    public static IReadOnlyList<string> RunToCompletion(string executablePath, IEnumerable? arguments = null, int timeoutMs = 10000, int maxOutputBytes = MaximumOutputBytes)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("可执行文件路径不能为空。", nameof(executablePath));
        if (timeoutMs is < 100 or > 120000)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "进程超时必须在 100 到 120000 毫秒之间。");
        if (maxOutputBytes is < 1 or > MaximumOutputBytes)
            throw new ArgumentOutOfRangeException(nameof(maxOutputBytes), "进程输出上限必须在 1 到 1048576 字节之间。");

        string fullPath = Path.GetFullPath(executablePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("受控进程的可执行文件不存在。", fullPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = fullPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (arguments is not null)
        {
            foreach (object? item in arguments)
            {
                if (item is not string argument)
                    throw new ArgumentException("进程参数必须是文本。", nameof(arguments));
                startInfo.ArgumentList.Add(argument);
            }
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            throw new InvalidOperationException("受控进程启动失败。");

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        int stdoutBytes = 0;
        int stderrBytes = 0;

        Task<string> stdoutTask = ReadTextAsync(process.StandardOutput, stdout, () => stdoutBytes, value => stdoutBytes = value, maxOutputBytes);
        Task<string> stderrTask = ReadTextAsync(process.StandardError, stderr, () => stderrBytes, value => stderrBytes = value, maxOutputBytes);

        bool timedOut = false;
        bool stopped = false;
        try
        {
            if (!process.WaitForExit(timeoutMs))
            {
                timedOut = true;
                stopped = true;
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    stopped = process.HasExited;
                }
                process.WaitForExit();
            }
        }
        finally
        {
            stdoutTask.Wait();
            stderrTask.Wait();
        }

        return new[]
        {
            timedOut ? "true" : "false",
            stopped ? "true" : "false",
            process.HasExited ? process.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-1",
            stdoutTask.Result,
            stderrTask.Result,
        };
    }

    public static IReadOnlyList<string> GetProcessSnapshot(int maximumProcesses = 200)
    {
        if (maximumProcesses is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(maximumProcesses), "进程快照数量必须在 1 到 1000 之间。");

        var snapshot = new List<string>();
        // 空闲伪进程（PID 0）不是可操作的进程，指标全部为 -1；与 KillProcessTree 的 PID>=1 契约一致，排除在快照之外。
        foreach (Process process in Process.GetProcesses().Where(process => process.Id > 0).OrderBy(process => process.ProcessName, StringComparer.OrdinalIgnoreCase).Take(maximumProcesses))
        {
            try
            {
                TimeSpan processorTime = process.TotalProcessorTime;
                snapshot.Add(string.Join("\t",
                    process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    process.ProcessName,
                    process.Threads.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    process.WorkingSet64.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    process.PrivateMemorySize64.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Convert.ToInt64(processorTime.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    process.Responding ? "true" : "false"));
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
            {
                snapshot.Add(string.Join("\t",
                    process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    process.ProcessName,
                    "-1", "-1", "-1", "-1", "unknown"));
            }
            finally
            {
                process.Dispose();
            }
        }
        return snapshot;
    }

    public static bool KillProcessTree(int processId)
    {
        if (processId is < 1 or > 999999)
            throw new ArgumentOutOfRangeException(nameof(processId), "进程 ID 必须在 1 到 999999 之间。");

        try
        {
            using Process process = Process.GetProcessById(processId);
            if (process.HasExited) return true;
            process.Kill(entireProcessTree: true);
            process.WaitForExit(Math.Clamp(5000, 100, 120000));
            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static async Task<string> ReadTextAsync(StreamReader reader, StringBuilder target, Func<int> getBytes, Action<int> setBytes, int maxOutputBytes)
    {
        char[] buffer = new char[1024];
        while (true)
        {
            int read = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false);
            if (read == 0) break;
            int remaining = maxOutputBytes - getBytes();
            if (remaining <= 0) continue;

            int bytesToAppend = Encoding.UTF8.GetByteCount(buffer, 0, read);
            if (bytesToAppend <= remaining)
            {
                target.Append(buffer, 0, read);
                setBytes(getBytes() + bytesToAppend);
            }
            else
            {
                string text = new string(buffer, 0, read);
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                int allowed = Math.Min(remaining, bytes.Length);
                target.Append(Encoding.UTF8.GetString(bytes, 0, allowed));
                setBytes(getBytes() + allowed);
            }
        }
        return target.ToString();
    }
}
