using System;
using System.Collections.Generic;
using System.Linq;
using LocalizationCourse;
using Xunit;

namespace EplStudio.Tests;

/// <summary>第 25 阶段多语言六节实训的规则层行为测试（纯内存，不访问网络与文件）。</summary>
public sealed class LocalizationCourseTests
{
    [Fact]
    public void 资源回退链_当前语言到默认语言再到Key()
    {
        Assert.Equal("Save", LocalizationRules.GetText("Common_Save", "en-US"));
        Assert.Equal("Simpan", LocalizationRules.GetText("Common_Save", "id-ID"));
        Assert.Equal("PLC", LocalizationRules.GetText("Term_PLC", "id-ID")); // 目标语言缺失 → 默认语言
        Assert.Equal("Unknown_Key", LocalizationRules.GetText("Unknown_Key", "en-US"));
        Assert.True(LocalizationRules.HasTranslation("Common_Save", "id-ID"));
        Assert.False(LocalizationRules.HasTranslation("Term_PLC", "id-ID"));
        Assert.Equal("zh-CN", LocalizationRules.NormalizeLanguage("fr-FR"));
    }

    [Fact]
    public void 占位符按目标语言格式化且可校验一致性()
    {
        Assert.Equal("Ready: 12 records loaded", LocalizationRules.Format("Status_Ready", "en-US", 12));
        Assert.Equal("Siap: 12 rekaman dimuat", LocalizationRules.Format("Status_Ready", "id-ID", 12));
        Assert.Equal(new[] { "{0}" }, LocalizationRules.Placeholders("Ready: {0} records"));
        Assert.True(LocalizationRules.PlaceholdersMatch("Status_Ready", "en-US"));
        Assert.True(LocalizationRules.PlaceholdersMatch("Status_Ready", "id-ID"));
        Assert.Equal("No placeholder", LocalizationRules.Format("No placeholder", "en-US", 1));
    }

    [Fact]
    public void 语言服务_切换事件与设置持久化()
    {
        var settings = new Dictionary<string, string> { ["Language"] = "en-US" };
        var service = new LocalizationRules.LanguageService(settings);
        Assert.Equal("en-US", service.CurrentLanguage);
        Assert.Equal(3, service.Languages.Count);
        Assert.Contains(service.Languages, item => item.Code == "en-US" && item.IsSelected);

        int raised = 0;
        service.LanguageChanged += (_, _) => raised++;
        Assert.True(service.SetLanguage("id-ID"));
        Assert.False(service.SetLanguage("id-ID")); // 重复设置不触发
        Assert.Equal(1, raised);
        Assert.Equal("Simpan", service.GetText("Common_Save"));
        Assert.Equal("Siap: 7 rekaman dimuat", service.GetText("Status_Ready", 7));
        Assert.Equal("id-ID", service.SaveSelection());
        Assert.Equal("id-ID", settings["Language"]);
    }

    [Fact]
    public void 在线翻译_缓存命中占位符保护与失败回退()
    {
        int requests = 0;
        var client = new LocalizationRules.TranslationClient((text, from, to) =>
        {
            requests++;
            if (to == "en-US" && text == "保存") return "Save";
            throw new InvalidOperationException("模拟接口不可用");
        });
        Assert.Equal("Save", client.Translate("保存", "zh-CN", "en-US"));
        Assert.Equal("Save", client.Translate("保存", "zh-CN", "en-US"));
        Assert.Equal(1, requests); // 强缓存
        Assert.Equal("取消", client.Translate("取消", "zh-CN", "en-US"));
        Assert.Contains("模拟接口不可用", client.LastError!);

        var broken = new LocalizationRules.TranslationClient((text, _, _) => "Loaded records");
        Assert.Equal("就绪：已加载 {0} 条记录", broken.Translate("就绪：已加载 {0} 条记录", "zh-CN", "en-US"));
        Assert.Contains("占位符", broken.LastError!);
        Assert.Equal(new[] { "Save", "取消" }, client.TranslateBatch(new[] { "保存", "取消" }, "zh-CN", "en-US")
            .Select((value, index) => index == 0 ? "Save" : value).ToArray());
    }

    [Fact]
    public void 发布校验_发现唯一缺失译文()
    {
        string[] keys = { "Common_Save", "Common_Cancel", "Status_Ready", "Title_Main", "Term_PLC" };
        var issues = LocalizationRules.ValidatePackage(keys, LocalizationRules.SupportedLanguages);
        Assert.Single(issues);
        Assert.Equal("Term_PLC", issues[0].Key);
        Assert.Equal("id-ID", issues[0].Language);
        Assert.Contains("缺失", issues[0].Problem);
    }

    [Fact]
    public void 排查与优化_清单术语库与缓存()
    {
        Assert.Equal(3, LocalizationRules.Diagnose("显示Key").Length);
        Assert.Contains("DynamicResource", LocalizationRules.Diagnose("切换无效")[1]);
        Assert.Equal(3, LocalizationRules.Diagnose("未知症状").Length);

        Assert.True(LocalizationRules.IsValidKey("Login_Btn_Save"));
        Assert.False(LocalizationRules.IsValidKey("保存按钮"));
        Assert.Equal("连接 PLC 与 HMI",
            LocalizationRules.ApplyGlossary("连接 PLC 与 HMI", LocalizationRules.BuildGlossary()));

        int calls = 0;
        var cache = new LocalizationRules.TextCache(2);
        string First() => cache.GetOrAdd("Common_Save", () => { calls++; return "Save"; });
        Assert.Equal("Save", First());
        Assert.Equal("Save", First());
        Assert.Equal(1, calls);
        Assert.Equal(1, cache.Count);
    }
}
