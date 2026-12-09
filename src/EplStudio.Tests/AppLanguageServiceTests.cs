using System.Globalization;
using System.Xml.Linq;
using EplStudio.App.Localization;
using Xunit;

namespace EplStudio.Tests;

/// <summary>第 26 阶段主程序多语言服务：回退、切换、持久化、资源一致性。</summary>
public sealed class AppLanguageServiceTests
{
    private static DictionaryLanguageTextProvider Provider() => new(new()
    {
        ["zh-CN"] = new()
        {
            ["App_Title"] = "工作台",
            ["Status_Language"] = "界面语言：{0}",
            ["Menu_File"] = "文件"
        },
        ["en-US"] = new()
        {
            ["App_Title"] = "Workbench",
            ["Status_Language"] = "Interface language: {0}"
            // Menu_File 故意缺失：应回退 zh-CN
        },
        ["id-ID"] = new()
        {
            ["App_Title"] = "Meja Kerja",
            ["Status_Language"] = "Bahasa antarmuka: {0}"
        }
    });

    private static string TempSettings() => Path.Combine(
        Path.GetTempPath(), "EplStudio-LanguageTests", Guid.NewGuid().ToString("N"), "language.json");

    [Fact]
    public void 默认语言与回退链_缺失键记录但不返回空串()
    {
        string path = TempSettings();
        var service = new LanguageService(Provider(), path);
        Assert.Equal("zh-CN", service.CurrentLanguage);
        Assert.Equal("工作台", service.GetText("App_Title"));
        Assert.Equal("文件", service.GetText("Menu_File"));
        Assert.Equal("Unknown_Key", service.GetText("Unknown_Key"));
        Assert.Contains("Unknown_Key", service.MissingKeys);
        Assert.Equal(3, service.SupportedLanguages.Count);
    }

    [Fact]
    public void 切换语言_同时更新区域与事件_重复切换不触发()
    {
        string path = TempSettings();
        var service = new LanguageService(Provider(), path);
        int raised = 0;
        service.LanguageChanged += (_, _) => raised++;
        Assert.True(service.SetLanguage("en-US"));
        Assert.False(service.SetLanguage("en-US"));
        Assert.Equal(1, raised);
        Assert.Equal("Workbench", service.GetText("App_Title"));
        Assert.Equal("文件", service.GetText("Menu_File")); // 回退默认语言
        Assert.Equal("Interface language: English", service.GetText("Status_Language", "English"));
        Assert.Equal("en-US", service.CurrentCulture.Name);
        Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
        Assert.Equal("zh-CN", LanguageService.NormalizeLanguage("fr-FR"));
    }

    [Fact]
    public void 语言选择持久化_重新启动后读取()
    {
        string path = TempSettings();
        var first = new LanguageService(Provider(), path);
        Assert.True(first.SetLanguage("id-ID"));
        Assert.True(File.Exists(path));
        var second = new LanguageService(Provider(), path);
        Assert.Equal("id-ID", second.CurrentLanguage);
        Assert.Equal("Meja Kerja", second.GetText("App_Title"));
        Assert.Equal("Bahasa antarmuka: Bahasa", second.GetText("Status_Language", "Bahasa"));
        try { Directory.Delete(Path.GetDirectoryName(path)!, recursive: true); }
        catch (IOException) { /* 临时目录清理失败不影响断言 */ }
    }

    [Fact]
    public void 主窗口_注册语言切换菜单与动态刷新()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "EplStudio.sln")))
            root = root.Parent;
        if (root is null) return; // 独立测试环境没有源码树时跳过

        string xaml = File.ReadAllText(Path.Combine(root.FullName, "src", "EplStudio.App", "MainWindow.xaml"));
        foreach (string marker in new[] { "x:Name=\"LanguageMenu\"", "x:Name=\"LanguageZhMenuItem\"",
                     "Tag=\"zh-CN\"", "Tag=\"en-US\"", "Tag=\"id-ID\"", "x:Name=\"LanguageStatusText\"",
                     "Click=\"SwitchLanguage_Click\"" })
            Assert.Contains(marker, xaml);

        string code = File.ReadAllText(Path.Combine(root.FullName, "src", "EplStudio.App", "MainWindow.xaml.cs"));
        Assert.Contains("ApplyLanguage()", code);
        Assert.Contains("SwitchLanguage_Click", code);
        Assert.Contains("GetText(\"App_Title\")", code);
    }

    [Fact]
    public void 资源文件_四种语言键集合与占位符一致()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "LocalizationResources");
        string[] files = { "Strings.resx", "Strings.zh-CN.resx", "Strings.en-US.resx", "Strings.id-ID.resx" };
        string[] expectedKeys = { "App_Title", "Menu_File", "Menu_Edit", "Menu_View", "Menu_Run",
            "Menu_Help", "Menu_Ai", "Menu_Language", "Menu_LanguageReference", "Menu_About",
            "Menu_NewProject", "Menu_OpenProject", "Menu_Tools", "Status_NoProject",
            "Status_Language", "Tip_LanguageChanged" };

        foreach (string file in files)
        {
            Assert.True(File.Exists(Path.Combine(dir, file)), "缺资源文件：" + file);
            var data = XDocument.Load(Path.Combine(dir, file)).Descendants("data")
                .Select(element => (Key: element.Attribute("name")?.Value ?? "",
                                    Value: element.Element("value")?.Value ?? "")).ToArray();
            Assert.Equal(expectedKeys.Length, data.Length);
            foreach (string key in expectedKeys)
                Assert.Contains(data, item => item.Key == key && item.Value.Length > 0);
            Assert.Equal("{0}", data.Single(item => item.Key == "Status_Language").Value.Contains("{0}")
                ? "{0}" : "");
            Assert.Equal("{0}", data.Single(item => item.Key == "Tip_LanguageChanged").Value.Contains("{0}")
                ? "{0}" : "");
        }
    }
}
