using System.IO;
using System.Text.Json;

namespace EplStudio.App.Publishing;

public sealed record PublishStep(string Name, string Command, bool Passed, string Detail);
public sealed record DiagnosticBundle(string Name, string Version, string Summary, string LogExcerpt, string AlarmExcerpt, bool ContainsSensitiveData);

/// <summary>
/// 发布目标解析结果：<see cref="BuildTarget"/> 是真正能交给 dotnet CLI 的 .csproj/.sln 文件。
/// EPL/表单工程只有 project.json，无法用 dotnet 发布，此时 CanPublish=false 并给出可操作的提示。
/// </summary>
public sealed record PublishTargetResolution(
    bool CanPublish, string? BuildTarget, string? WorkingDirectory, string ReasonCode, string Message)
{
    public string OutputDirectory => WorkingDirectory is null
        ? ""
        : Path.Combine(WorkingDirectory, "publish", "Release");
}

/// <summary>文件系统探测抽象：规则层不碰真实磁盘，单测可注入。</summary>
public sealed record PublishTargetEnvironment(
    Func<string, bool> FileExists,
    Func<string, bool> DirectoryExists,
    Func<string, string[]> EnumerateBuildFiles)
{
    public static PublishTargetEnvironment Real { get; } = new(
        File.Exists,
        Directory.Exists,
        directory => Directory.EnumerateFiles(directory, "*.*", SearchOption.TopDirectoryOnly)
            .Where(IsBuildFile).ToArray());

    public static bool IsBuildFile(string path)
        => Path.GetExtension(path).Equals(".csproj", StringComparison.OrdinalIgnoreCase) ||
           Path.GetExtension(path).Equals(".sln", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 一键发布流程：restore → clean → build → publish → 命名 → 自检测。
/// 规则是纯函数（不启动进程），菜单入口按这些步骤真实调用 dotnet CLI。
/// </summary>
public static class ReleasePipeline
{
    public static readonly string[] StepNames = { "restore", "clean", "build -c Release", "publish -c Release -o", "命名 软件名_版本", "发布后自检测" };

    /// <summary>按顺序生成发布步骤；任一步骤失败标记后续为跳过。</summary>
    public static List<PublishStep> Plan(string projectName, string version, string outputDir, bool previousFailed = false)
    {
        var steps = new List<PublishStep>();
        string[] commands =
        {
            "dotnet restore",
            "dotnet clean -c Release",
            "dotnet build -c Release",
            "dotnet publish -c Release -o " + outputDir,
            "命名：" + projectName + "_" + version,
            "校验 dll/pdb/json 与运行自测"
        };
        for (int i = 0; i < StepNames.Length; i++)
            steps.Add(new PublishStep(StepNames[i], commands[i], !previousFailed && i < 4,
                previousFailed ? "前序步骤失败，跳过" : i < 4 ? "待执行" : "规划中"));
        return steps;
    }

    /// <summary>发布产物自检测未满足的条件；空集合代表通过。</summary>
    public static IReadOnlyList<string> MissingRequirements(IEnumerable<string> fileNames, string version)
    {
        var names = fileNames.Select(Path.GetFileName).Where(n => n is not null).Select(n => n!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        if (version.Split('.').Length != 3 || !version.All(c => char.IsDigit(c) || c == '.'))
            missing.Add("版本号应为三段数字（如 1.6.0），当前为「" + version + "」");
        foreach (string required in new[] { "project.json", "README.md" })
            if (!names.Contains(required)) missing.Add("缺少 " + required);
        if (!names.Any(n => n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
            missing.Add("缺少 .dll 主程序集");
        return missing;
    }

    /// <summary>发布产物自检测：必需文件齐全 + 版本号合法。</summary>
    public static bool VerifyOutput(IEnumerable<string> fileNames, string version)
        => MissingRequirements(fileNames, version).Count == 0;

    /// <summary>打包名：软件名_版本，去掉非法文件名字符。</summary>
    public static string BuildPackageName(string projectName, string version)
    {
        string safe = string.Concat((projectName ?? "app").Select(c =>
            char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_'));
        string safeVersion = string.Concat((version ?? "0.0.0").Select(c =>
            char.IsDigit(c) || c is '.' or '-' ? c : '_'));
        return safe + "_" + safeVersion;
    }

    /// <summary>
    /// 把「上次打开的工程路径」解析为可交给 dotnet CLI 的项目/解决方案文件。
    /// 历史上工程路径可能是目录（EPL/表单工程存的是目录）、project.json、或 .csproj；
    /// 直接把目录传给 dotnet restore 会报 MSB1003，因此这里统一解析并给出可操作提示。
    /// </summary>
    public static PublishTargetResolution ResolvePublishTarget(
        string? projectPath, string? msbuildProjectPath, PublishTargetEnvironment? environment = null)
    {
        PublishTargetEnvironment env = environment ?? PublishTargetEnvironment.Real;

        // 1) 当前打开的 MSBuild 项目优先（最可信）
        string? explicitTarget = AsBuildFile(msbuildProjectPath, env);
        if (explicitTarget is not null) return Success(explicitTarget, "msbuild-project");

        // 2) 历史路径本身就是项目/解决方案文件
        explicitTarget = AsBuildFile(projectPath, env);
        if (explicitTarget is not null) return Success(explicitTarget, "history-project");

        if (string.IsNullOrWhiteSpace(projectPath))
            return Failure("no-project", "请先打开一个工程，再执行一键发布。");

        string directory;
        if (env.FileExists(projectPath))
        {
            if (Path.GetFileName(projectPath).Equals("project.json", StringComparison.OrdinalIgnoreCase))
                directory = Path.GetDirectoryName(Path.GetFullPath(projectPath)) ?? projectPath;
            else
                return Failure("not-buildable",
                    "当前文件 " + Path.GetFileName(projectPath) + " 不是 .csproj/.sln，无法用 dotnet 发布。" +
                    "请打开 C# 项目或解决方案。");
        }
        else if (env.DirectoryExists(projectPath))
            directory = Path.GetFullPath(projectPath);
        else
            return Failure("path-missing", "工程路径不存在或已被移动：" + projectPath);

        // 3) 目录内自动定位：优先 .sln，其次唯一 .csproj；多项目时拒绝猜测
        string[] buildFiles = env.EnumerateBuildFiles(directory)
            .Where(PublishTargetEnvironment.IsBuildFile)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        string[] solutions = buildFiles.Where(path =>
            Path.GetExtension(path).Equals(".sln", StringComparison.OrdinalIgnoreCase)).ToArray();
        string[] projects = buildFiles.Where(path =>
            Path.GetExtension(path).Equals(".csproj", StringComparison.OrdinalIgnoreCase)).ToArray();

        if (solutions.Length == 1) return Success(solutions[0], "solution");
        if (solutions.Length > 1) return Failure("ambiguous",
            "目录中有 " + solutions.Length + " 个 .sln，无法确定发布目标：" + directory + "。" +
            "请直接打开要发布的解决方案后重试。");
        if (projects.Length == 1) return Success(projects[0], "project");
        if (projects.Length > 1) return Failure("ambiguous",
            "目录中有 " + projects.Length + " 个 .csproj 且没有 .sln，无法确定发布目标：" + directory + "。" +
            "请直接打开要发布的项目文件后重试。");
        if (env.FileExists(Path.Combine(directory, "project.json")))
            return Failure("epl-project",
                "当前工程是 project.json 轻量工程（EPL／表单／规则层教学案例），没有 .csproj/.sln，不能使用 dotnet 一键发布。\n" +
                "请打开一个 C# 项目／解决方案后重试；EPL 工程请改用「生成 EXE／编译」命令。");
        return Failure("no-build-file",
            "工程目录中没有找到 .csproj 或 .sln：" + directory + "。\n" +
            "请打开 C# 项目／解决方案后再执行一键发布。");
    }

    private static string? AsBuildFile(string? path, PublishTargetEnvironment env)
        => !string.IsNullOrWhiteSpace(path) && env.FileExists(path) && PublishTargetEnvironment.IsBuildFile(path)
            ? Path.GetFullPath(path) : null;

    private static PublishTargetResolution Success(string buildTarget, string reasonCode)
    {
        string full = Path.GetFullPath(buildTarget);
        return new PublishTargetResolution(true, full, Path.GetDirectoryName(full) ?? ".", reasonCode,
            "发布目标：" + Path.GetFileName(full));
    }

    private static PublishTargetResolution Failure(string reasonCode, string message)
        => new(false, null, null, reasonCode, message);
}

/// <summary>诊断包：只含配置摘要、近期日志与报警记录，不含密钥/凭据/敏感内容。</summary>
public static class DiagnosticsBundleRules
{
    private static readonly string[] SensitiveKeys = { "password", "token", "apikey", "secret", "credential" };

    public static bool IsSensitive(string key)
        => SensitiveKeys.Any(word => (key ?? "").Contains(word, StringComparison.OrdinalIgnoreCase));

    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        foreach (string key in SensitiveKeys)
        {
            int index = text.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (index < 0) continue;
            int colon = text.IndexOf(':', index);
            if (colon < 0 || colon > index + 40) continue;
            int end = text.IndexOf('\n', colon);
            text = text[..(colon + 1)] + " ***REDACTED*** " + (end < 0 ? "" : text[end..]);
        }
        return text;
    }

    public static DiagnosticBundle Build(string name, string version, string configSummary, string logExcerpt, string alarmExcerpt)
    {
        string summary = Redact(configSummary ?? "");
        string log = Redact(logExcerpt ?? "");
        string alarm = Redact(alarmExcerpt ?? "");
        bool sensitive = IsSensitive(configSummary ?? "") || IsSensitive(logExcerpt ?? "") || IsSensitive(alarmExcerpt ?? "");
        return new DiagnosticBundle(name, version, summary, log, alarm, sensitive);
    }
}
