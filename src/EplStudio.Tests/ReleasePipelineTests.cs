using EplStudio.App.Publishing;
using Xunit;

namespace EplStudio.Tests;

/// <summary>阶段 31：一键发布流程与诊断包规则测试。</summary>
public sealed class ReleasePipelineTests
{
    [Fact]
    public void 发布流程_六步骤顺序与命令()
    {
        var steps = ReleasePipeline.Plan("EplStudio", "1.6.0", "D:/out");
        Assert.Equal(6, steps.Count);
        Assert.Equal("dotnet restore", steps[0].Command);
        Assert.Contains("dotnet clean", steps[1].Command);
        Assert.Contains("dotnet build -c Release", steps[2].Command);
        Assert.Contains("dotnet publish -c Release -o D:/out", steps[3].Command);
        Assert.Contains("EplStudio_1.6.0", steps[4].Command);
        Assert.Equal("发布后自检测", steps[5].Name);
    }

    [Fact]
    public void 发布产物校验_必需文件与版本格式()
    {
        Assert.True(ReleasePipeline.VerifyOutput(new[] { "project.json", "README.md", "app.dll" }, "1.6.0"));
        Assert.False(ReleasePipeline.VerifyOutput(new[] { "project.json", "app.dll" }, "1.6.0"));
        Assert.False(ReleasePipeline.VerifyOutput(new[] { "project.json", "README.md", "app.dll" }, "beta"));
        Assert.Equal("EplStudio_1.6.0", ReleasePipeline.BuildPackageName("EplStudio", "1.6.0"));
    }

    [Fact]
    public void 诊断包_脱敏与敏感标记()
    {
        Assert.True(DiagnosticsBundleRules.IsSensitive("ApiKey"));
        Assert.False(DiagnosticsBundleRules.IsSensitive("设备名称"));
        string redacted = DiagnosticsBundleRules.Redact("password: abc123\n信息: 正常");
        Assert.Contains("***REDACTED***", redacted);
        Assert.DoesNotContain("abc123", redacted);

        var bundle = DiagnosticsBundleRules.Build("diag", "1.6.0",
            "设备: PLC-1\nToken: secret-value", "[INFO] 正常", "[WARN] 超时");
        Assert.True(bundle.ContainsSensitiveData);
        Assert.Contains("PLC-1", bundle.Summary);
        Assert.DoesNotContain("secret-value", bundle.Summary);
    }

    // ---------- 阶段 31 修复：工程路径解析（MSB1003 回归） ----------

    private static PublishTargetEnvironment FakeEnv(
        IDictionary<string, string[]> directoryFiles, IEnumerable<string>? extraFiles = null)
    {
        var normalized = directoryFiles.ToDictionary(
            pair => Path.GetFullPath(pair.Key),
            pair => pair.Value.Select(Path.GetFullPath).ToArray(),
            StringComparer.OrdinalIgnoreCase);
        var files = new HashSet<string>(
            normalized.Values.SelectMany(items => items)
                .Concat((extraFiles ?? Array.Empty<string>()).Select(Path.GetFullPath)),
            StringComparer.OrdinalIgnoreCase);
        return new PublishTargetEnvironment(
            path => files.Contains(Path.GetFullPath(path)),
            directory => normalized.ContainsKey(Path.GetFullPath(directory)),
            directory => normalized.TryGetValue(Path.GetFullPath(directory), out string[]? items)
                ? items : Array.Empty<string>());
    }

    [Fact]
    public void EPL目录工程_不可发布并给出可操作提示()
    {
        // 复现：_lastProjectPath 是 EPL 工程目录，直接 dotnet restore 会报 MSB1003。
        const string dir = "D:/Samples/EplLocalizationSuiteWorkbench-v1.0.1";
        var env = FakeEnv(new Dictionary<string, string[]> { [dir] = Array.Empty<string>() },
            extraFiles: new[] { dir + "/project.json" });

        var result = ReleasePipeline.ResolvePublishTarget(dir, null, env);

        Assert.False(result.CanPublish);
        Assert.Equal("epl-project", result.ReasonCode);
        Assert.Null(result.BuildTarget);
        Assert.Contains("project.json", result.Message);
        Assert.Contains("生成 EXE", result.Message);
        Assert.Equal("", result.OutputDirectory);
    }

    [Fact]
    public void 历史路径是csproj_直接作为发布目标()
    {
        string csproj = Path.GetFullPath("D:/app/app.csproj");
        var env = FakeEnv(new Dictionary<string, string[]> { ["D:/app"] = new[] { "D:/app/app.csproj" } });

        var result = ReleasePipeline.ResolvePublishTarget("D:/app/app.csproj", null, env);

        Assert.True(result.CanPublish);
        Assert.Equal("history-project", result.ReasonCode);
        Assert.Equal(csproj, result.BuildTarget);
        Assert.Equal(Path.GetDirectoryName(csproj), result.WorkingDirectory);
        Assert.Equal(Path.Combine(Path.GetDirectoryName(csproj)!, "publish", "Release"), result.OutputDirectory);
    }

    [Fact]
    public void 目录内唯一csproj_自动定位()
    {
        var env = FakeEnv(new Dictionary<string, string[]> { ["D:/app"] = new[] { "D:/app/app.csproj" } });

        var result = ReleasePipeline.ResolvePublishTarget("D:/app", null, env);

        Assert.True(result.CanPublish);
        Assert.Equal("project", result.ReasonCode);
        Assert.Equal(Path.GetFullPath("D:/app/app.csproj"), result.BuildTarget);
    }

    [Fact]
    public void 目录内sln优先于csproj()
    {
        var env = FakeEnv(new Dictionary<string, string[]>
        {
            ["D:/app"] = new[] { "D:/app/a.csproj", "D:/app/x.sln" }
        });

        var result = ReleasePipeline.ResolvePublishTarget("D:/app", null, env);

        Assert.True(result.CanPublish);
        Assert.Equal("solution", result.ReasonCode);
        Assert.Equal(Path.GetFullPath("D:/app/x.sln"), result.BuildTarget);
    }

    [Fact]
    public void 多个csproj且无sln_拒绝猜测并提示歧义()
    {
        var env = FakeEnv(new Dictionary<string, string[]>
        {
            ["D:/app"] = new[] { "D:/app/a.csproj", "D:/app/b.csproj" }
        });

        var result = ReleasePipeline.ResolvePublishTarget("D:/app", null, env);

        Assert.False(result.CanPublish);
        Assert.Equal("ambiguous", result.ReasonCode);
        Assert.Contains("2 个 .csproj", result.Message);
    }

    [Fact]
    public void 当前MSBuild项目优先于历史目录路径()
    {
        const string dir = "D:/Samples/EplLocalizationSuiteWorkbench-v1.0.1";
        var env = FakeEnv(new Dictionary<string, string[]>
        {
            [dir] = Array.Empty<string>(),
            ["D:/app"] = new[] { "D:/app/app.csproj" }
        }, extraFiles: new[] { dir + "/project.json" });

        var result = ReleasePipeline.ResolvePublishTarget(dir, "D:/app/app.csproj", env);

        Assert.True(result.CanPublish);
        Assert.Equal("msbuild-project", result.ReasonCode);
        Assert.Equal(Path.GetFullPath("D:/app/app.csproj"), result.BuildTarget);
    }

    [Fact]
    public void projectjson文件路径_回退到所在目录查找()
    {
        var env = FakeEnv(new Dictionary<string, string[]> { ["D:/app"] = new[] { "D:/app/app.csproj" } },
            extraFiles: new[] { "D:/app/project.json" });

        var result = ReleasePipeline.ResolvePublishTarget("D:/app/project.json", null, env);

        Assert.True(result.CanPublish);
        Assert.Equal(Path.GetFullPath("D:/app/app.csproj"), result.BuildTarget);
    }

    [Fact]
    public void 工程路径不存在_给出清晰提示()
    {
        var env = FakeEnv(new Dictionary<string, string[]>());

        var result = ReleasePipeline.ResolvePublishTarget("D:/gone/", null, env);

        Assert.False(result.CanPublish);
        Assert.Equal("path-missing", result.ReasonCode);
        Assert.Contains("不存在", result.Message);
    }

    [Fact]
    public void 产物自检测_列出具体缺失项()
    {
        var missing = ReleasePipeline.MissingRequirements(new[] { "app.dll" }, "1.6.0");
        Assert.Contains(missing, item => item.Contains("project.json"));
        Assert.Contains(missing, item => item.Contains("README.md"));

        Assert.Empty(ReleasePipeline.MissingRequirements(
            new[] { "project.json", "README.md", "app.dll" }, "1.6.0"));
        Assert.True(ReleasePipeline.VerifyOutput(
            new[] { "project.json", "README.md", "app.dll" }, "1.6.0"));

        var badVersion = ReleasePipeline.MissingRequirements(
            new[] { "project.json", "README.md", "app.dll" }, "beta");
        Assert.Single(badVersion);
        Assert.Contains("版本号", badVersion[0]);
        Assert.False(ReleasePipeline.VerifyOutput(
            new[] { "project.json", "README.md", "app.dll" }, "beta"));
    }
}
