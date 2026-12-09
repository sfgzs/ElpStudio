using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace PackagingAndCiLab;

public sealed record ChecklistItem(string Name, bool Passed, string Detail);

public static class ReleaseChecklistRules
{
    private static readonly string[] RequiredFiles = { "project.json", "README.md", "Program.cs" };

    /// <summary>纯函数：只根据文件名集合与 project.json 文本判断，不访问真实文件系统。</summary>
    public static List<ChecklistItem> Evaluate(IEnumerable<string> fileNames, string projectJson)
    {
        if (fileNames is null) throw new ArgumentNullException(nameof(fileNames));
        var names = fileNames.Select(Path.GetFileName).Where(n => n is not null).Select(n => n!).ToList();
        var items = new List<ChecklistItem>();
        foreach (string required in RequiredFiles)
            items.Add(new ChecklistItem("必需文件 " + required, names.Contains(required, StringComparer.OrdinalIgnoreCase),
                names.Contains(required, StringComparer.OrdinalIgnoreCase) ? "存在" : "缺失"));
        items.Add(new ChecklistItem("可测规则源码", names.Any(n => n.EndsWith("Rules.cs", StringComparison.OrdinalIgnoreCase)),
            "至少需要一份 *Rules.cs 供回归测试引用"));
        items.Add(new ChecklistItem("声明 C# 语言", projectJson.Contains("\"Language\": \"csharp\"", StringComparison.Ordinal),
            "project.json 必须声明 Language = csharp"));
        items.Add(new ChecklistItem("声明版本号", projectJson.Contains("\"Version\"", StringComparison.Ordinal),
            "升级样例副本依赖版本号递增"));
        items.Add(new ChecklistItem("声明入口文件", projectJson.Contains("\"EntryFile\"", StringComparison.Ordinal),
            "project.json 必须声明 EntryFile"));
        items.Add(new ChecklistItem("无硬编码凭据", !projectJson.Contains("password=", StringComparison.OrdinalIgnoreCase)
                                                   && !projectJson.Contains("apikey", StringComparison.OrdinalIgnoreCase),
            "工程清单不得包含凭据"));
        return items;
    }

    public static string DescribePublish()
        => "dotnet publish -c Release -r win-x64 --self-contained false 生成框架依赖发布；单文件用 PublishSingleFile，裁剪用 PublishTrimmed（需评估反射兼容性），分析器用 EnableNETAnalyzers + AnalysisLevel。";

    public static string DescribeGate()
        => "发布门禁至少包含：清单解析、源码生成编译、专项与完整测试、干净输出目录实跑、依赖许可证记录；与 docs/教学案例生产化路线图.md 阶段 5 对应。";
}
