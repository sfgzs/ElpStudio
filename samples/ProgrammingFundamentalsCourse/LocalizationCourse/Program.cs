#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LocalizationCourse;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 多语言与本地化：资源、服务、在线补全、发布、排查、优化（六节）");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 资源文件与本地化基础");
    Console.WriteLine("2 语言切换服务（ILanguageService）");
    Console.WriteLine("3 在线翻译接入（离线优先）");
    Console.WriteLine("4 多语言发布与资源打包校验");
    Console.WriteLine("5 常见故障排查");
    Console.WriteLine("6 多语言优化方案");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "5": Lesson5(); break;
        case "6": Lesson6(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static void RunAll()
{
    Lesson1(); Lesson2(); Lesson3(); Lesson4(); Lesson5(); Lesson6();
    Console.WriteLine("[完成] 六节全部运行完毕。");
}

static void Lesson1()
{
    Console.WriteLine("【1】资源文件：同样的 Key 在不同 .resx 中得到不同译文");
    foreach (string code in LocalizationRules.SupportedLanguages)
        Console.WriteLine(code + "  Common_Save = " + LocalizationRules.GetText("Common_Save", code));
    Console.WriteLine("id-ID  Term_PLC 缺失 → 回退默认语言：" + LocalizationRules.GetText("Term_PLC", "id-ID"));
    Console.WriteLine("id-ID  占位符格式化：" + LocalizationRules.Format("Status_Ready", "id-ID", 12));
    Console.WriteLine(LocalizationRules.GetText("Common_Save", "en-US") == "Save" ? "[通过] 资源取值" : "[失败] 资源取值");
    Console.WriteLine(LocalizationRules.GetText("Term_PLC", "id-ID") == "PLC" ? "[通过] 缺失回退" : "[失败] 缺失回退");
    Console.WriteLine(LocalizationRules.DescribeResourceRules());
}

static void Lesson2()
{
    Console.WriteLine("【2】语言服务：切换、事件通知、保存选择");
    var settings = new Dictionary<string, string> { ["Language"] = "en-US" };
    var service = new LocalizationRules.LanguageService(settings);
    int notified = 0;
    service.LanguageChanged += (_, _) => notified++;
    Console.WriteLine("启动语言（从 Settings 读取）：" + service.CurrentLanguage);
    foreach (var item in service.Languages)
        Console.WriteLine("  " + item.Code + " " + item.DisplayName + (item.IsSelected ? " ← 当前" : ""));
    bool changed = service.SetLanguage("id-ID");
    bool repeated = service.SetLanguage("id-ID");
    Console.WriteLine("切换到：" + service.CurrentLanguage + "，译文：" + service.GetText("Common_Cancel"));
    Console.WriteLine("从设置保存：" + service.SaveSelection());
    Console.WriteLine(changed && !repeated && notified == 1 ? "[通过] 切换与防重复" : "[失败] 切换与防重复");
    Console.WriteLine(service.GetText("Status_Ready", 7).Contains("7") ? "[通过] 服务占位符" : "[失败] 服务占位符");
}

static void Lesson3()
{
    Console.WriteLine("【3】在线翻译：离线优先，失败回退，缓存与占位符保护");
    var client = new LocalizationRules.TranslationClient((text, from, to) => text == "保存" && to == "en-US"
        ? "Save" : throw new InvalidOperationException("模拟接口不可用"));
    string hit = client.Translate("保存", "zh-CN", "en-US");
    client.Translate("保存", "zh-CN", "en-US"); // 第二次应命中缓存
    string miss = client.Translate("取消", "zh-CN", "en-US");
    Console.WriteLine("命中：" + hit + "，请求次数：" + client.RequestCount);
    Console.WriteLine("失败：" + miss + "，原因：" + client.LastError);
    var broken = new LocalizationRules.TranslationClient((text, _, _) => "Loaded records");
    string guarded = broken.Translate("就绪：已加载 {0} 条记录", "zh-CN", "en-US");
    // 两次请求：首次翻译 + 失败重试；中间的缓存命中不产生请求
    Console.WriteLine(hit == "Save" && client.RequestCount == 2 && miss == "取消"
        && guarded.Contains("{0}") ? "[通过] 翻译回退" : "[失败] 翻译回退");
    Console.WriteLine(LocalizationRules.DescribeOnlineRules());
}

static void Lesson4()
{
    Console.WriteLine("【4】发布校验：遍历全部 Key × 语言");
    string[] keys = { "Common_Save", "Common_Cancel", "Status_Ready", "Title_Main", "Term_PLC" };
    var issues = LocalizationRules.ValidatePackage(keys, LocalizationRules.SupportedLanguages);
    foreach (var issue in issues)
        Console.WriteLine("  " + issue.Key + " / " + issue.Language + " → " + issue.Problem);
    Console.WriteLine(issues.Count == 1 && issues[0].Key == "Term_PLC" && issues[0].Language == "id-ID"
        ? "[通过] 打包校验" : "[失败] 打包校验");
    Console.WriteLine(LocalizationRules.DescribePublishRules());
}

static void Lesson5()
{
    Console.WriteLine("【5】故障排查：症状 → 检查清单");
    foreach (string symptom in new[] { "显示Key", "切换无效", "文字溢出", "占位符错乱", "回退错误" })
    {
        Console.WriteLine("症状：" + symptom);
        foreach (string step in LocalizationRules.Diagnose(symptom)) Console.WriteLine("  - " + step);
    }
    Console.WriteLine(LocalizationRules.Diagnose("显示Key").Length >= 3 ? "[通过] 排查清单" : "[失败] 排查清单");
}

static void Lesson6()
{
    Console.WriteLine("【6】优化：稳定 Key、术语库、缓存");
    Console.WriteLine("Login_Btn_Save 合法：" + LocalizationRules.IsValidKey("Login_Btn_Save"));
    Console.WriteLine("保存按钮 合法：" + LocalizationRules.IsValidKey("保存按钮"));
    var glossary = LocalizationRules.BuildGlossary();
    string text = LocalizationRules.ApplyGlossary("连接 PLC 与 HMI", glossary);
    var cache = new LocalizationRules.TextCache(4);
    int factoryCalls = 0;
    string a = cache.GetOrAdd("Common_Save", () => { factoryCalls++; return "Save"; });
    string b = cache.GetOrAdd("Common_Save", () => { factoryCalls++; return "Save"; });
    Console.WriteLine("术语：" + text + "，缓存命中：" + a + "/" + b + "，工厂调用：" + factoryCalls);
    Console.WriteLine(LocalizationRules.IsValidKey("Login_Btn_Save") && !LocalizationRules.IsValidKey("保存按钮")
        && factoryCalls == 1 ? "[通过] 优化方案" : "[失败] 优化方案");
    Console.WriteLine(LocalizationRules.DescribeOptimization());
}
