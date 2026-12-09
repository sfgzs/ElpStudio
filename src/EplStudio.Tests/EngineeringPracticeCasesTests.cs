using System.Text.Json;
using DesktopInteractionLab;
using MachineVisionLab;
using UpdateAndVersioningLab;
using Xunit;

namespace EplStudio.Tests;

/// <summary>阶段 28–30：程序更新 / 相机视觉 / 桌面交互的规则层与案例清单回归。</summary>
public sealed class EngineeringPracticeCasesTests
{
    private static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "Samples");

    [Fact]
    public void 语义化版本比较_预发布低于正式版()
    {
        Assert.True(UpdateRules.CompareVersion("1.2.0", "1.1.9") > 0);
        Assert.True(UpdateRules.CompareVersion("1.2.0-rc.1", "1.2.0") < 0);
        Assert.Equal(0, UpdateRules.CompareVersion("1.2.0", "1.2.0"));
        Assert.True(UpdateRules.NeedsUpdate("1.1.0", "1.2.0"));
        Assert.False(UpdateRules.NeedsUpdate("1.2.0", "1.1.0"));
    }

    [Fact]
    public void 更新校验回滚与发布清单()
    {
        Assert.True(UpdateRules.HashMatches("ABC123", "abc123"));
        Assert.False(UpdateRules.HashMatches("ABC123", "DEF456"));
        Assert.Equal("1.1.0", UpdateRules.Rollback("1.1.0"));
        Assert.True(UpdateRules.IsReleaseReady("app", "1.2.0", "ABC123", "Program.cs"));
        Assert.False(UpdateRules.IsReleaseReady("app", "1.2", "ABC123", "Program.cs"));
    }

    [Fact]
    public void 视觉规则_触发帧结果与清单()
    {
        Assert.True(VisionRules.IsValidTrigger("soft"));
        Assert.False(VisionRules.IsValidTrigger("manual"));
    }

    [Fact]
    public void 桌面交互规则_文件校验与通知分级()
    {
        Assert.True(DesktopInteractionRules.IsAllowedFile("part.e", 1024));
        Assert.False(DesktopInteractionRules.IsAllowedFile("virus.exe", 1024));
        Assert.False(DesktopInteractionRules.IsAllowedFile("part.e", 1024 * 1024 * 100));
        Assert.True(DesktopInteractionRules.IsValidNotification("info"));
        Assert.False(DesktopInteractionRules.IsValidNotification("trace"));
    }

    [Fact]
    public void 六个案例清单完整()
    {
        string[] courseCases = { "UpdateAndVersioningLab", "MachineVisionLab", "DesktopInteractionLab" };
        string[] eplCases = { "EplUpdateLessons", "EplVisionLessons", "EplDesktopInteractionLessons" };
        foreach (string caseName in courseCases.Concat(eplCases))
        {
            string dir = courseCases.Contains(caseName)
                ? Path.Combine(SamplesRoot, "ProgrammingFundamentalsCourse", caseName)
                : Path.Combine(SamplesRoot, caseName);
            Assert.True(Directory.Exists(dir), caseName + " 缺失");
            using JsonDocument manifest = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(dir, "project.json")));
            Assert.Contains(manifest.RootElement.GetProperty("Language").GetString(), new[] { "csharp", "epl" });
            Assert.True(File.ReadAllText(Path.Combine(dir, "README.md")).Length > 200);
            string entry = manifest.RootElement.GetProperty("EntryFile").GetString()!;
            Assert.True(File.Exists(Path.Combine(dir, entry)), caseName + " 缺入口文件");
        }
    }
}
