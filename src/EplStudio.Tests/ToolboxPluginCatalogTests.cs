using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using System.Text.Json;
using Xunit;

namespace EplStudio.Tests;

public sealed class ToolboxPluginCatalogTests
{
    private static readonly IReadOnlySet<string> SupportedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Button", "TextBlock", "Timer", "TcpClient", "FileWatcher",
    };

    [Fact]
    public void ReadManifest_AcceptsVisualAndNonVisualPresetsFromSampleProject()
    {
        string manifestPath = Path.Combine(AppContext.BaseDirectory, "Samples", "ToolboxPluginDemo", "EplStudio.Toolbox.Sample.epltoolbox.json");

        ToolboxPluginManifest manifest = ToolboxPluginCatalog.ReadManifest(manifestPath, SupportedTypes);

        Assert.Equal("eplstudio.toolbox.samples", manifest.Id);
        Assert.Equal("1.1.0", manifest.Version);
        Assert.Collection(manifest.Tools,
            start =>
            {
                Assert.Equal("Button", start.Type);
                Assert.Equal("开始专注", start.Text);
                Assert.Contains("专注计时器.Start()", start.Usage);
            },
            pause => Assert.Equal("暂停", pause.Text),
            mission => Assert.Equal("换个任务", mission.Text),
            reset => Assert.Equal("重置挑战", reset.Text),
            card => Assert.Equal("TextBlock", card.Type),
            status => Assert.Equal("TextBlock", status.Type),
            countdown => Assert.Equal("30 秒", countdown.Text),
            score => Assert.Contains("已完成轮数", score.Usage),
            timer =>
            {
                Assert.Equal("Timer", timer.Type);
                Assert.Equal(1000, timer.IntervalMs);
                Assert.Contains("{{name}}", timer.CodeTemplate);
            });
    }

    [Fact]
    public void SampleProject_ParsesAndTranspilesVisualAndNonVisualPluginControls()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ToolboxPluginDemo");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("1.1.1", project.Version);
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(formsDirectory, "MainForm.json")))!;
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();

        TranspileResult result = new CSharpTranspiler().Transpile(program, form);

        Assert.Contains("开始按钮", result.CSharp);
        Assert.Contains("任务卡", result.CSharp);
        Assert.Contains("专注计时器", result.CSharp);
        Assert.All(form.Controls.Where(control => control.Type == "TextBlock"), control =>
            Assert.Equal("#FF3478F6", control.Foreground));
        Assert.Equal(4, result.CSharp.Split(".Foreground = (Brush)new BrushConverter().ConvertFromString(\"#FF3478F6\")!;", StringSplitOptions.None).Length - 1);
        Assert.Contains("Epl_GetTimer(\"专注计时器\").Start()", result.CSharp);
        Assert.Contains("IsEnabled", result.CSharp);
        Assert.Contains("休息结束", result.CSharp);
    }

    [Fact]
    public void ReadManifest_RejectsUnknownControlType()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = WriteManifest(directory, """
                {
                  "schemaVersion": 1,
                  "id": "bad-plugin",
                  "name": "Bad plugin",
                  "version": "1.0.0",
                  "tools": [{ "id": "custom", "name": "Custom", "type": "UnknownWidget", "category": "Test", "description": "", "glyph": "?" }]
                }
                """);

            InvalidDataException error = Assert.Throws<InvalidDataException>(() => ToolboxPluginCatalog.ReadManifest(path, SupportedTypes));

            Assert.Contains("不支持的控件类型", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReadManifest_AcceptsPluginMetadata()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = WriteManifest(directory, """
                {
                  "schemaVersion": 1,
                  "id": "metadata-plugin",
                  "name": "元数据插件",
                  "version": "2.1.0",
                  "author": "EplStudio",
                  "description": "带元数据的插件。",
                  "homepage": "https://example.com/eplstudio",
                  "tools": [{ "id": "button", "name": "按钮", "type": "Button", "category": "插件" }]
                }
                """);

            ToolboxPluginManifest manifest = ToolboxPluginCatalog.ReadManifest(path, SupportedTypes);

            Assert.Equal("EplStudio", manifest.Author);
            Assert.Equal("带元数据的插件。", manifest.Description);
            Assert.Equal("https://example.com/eplstudio", manifest.Homepage);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CompareVersions_ComparesNumericVersions()
    {
        Assert.True(ToolboxPluginCatalog.CompareVersions("2.0.0", "1.9.9") > 0);
        Assert.True(ToolboxPluginCatalog.CompareVersions("1.0.0", "1.0.0") == 0);
        Assert.True(ToolboxPluginCatalog.CompareVersions("1.2.0", "1.10.0") < 0);
    }

    [Fact]
    public void ReadManifest_RejectsInvalidVersion()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = WriteManifest(directory, """
                {
                  "schemaVersion": 1,
                  "id": "bad-version",
                  "name": "非法版本插件",
                  "version": "latest",
                  "tools": [{ "id": "button", "name": "按钮", "type": "Button", "category": "插件" }]
                }
                """);

            InvalidDataException error = Assert.Throws<InvalidDataException>(() => ToolboxPluginCatalog.ReadManifest(path, SupportedTypes));

            Assert.Contains("version", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReadManifest_RejectsInvalidHomepage()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = WriteManifest(directory, """
                {
                  "schemaVersion": 1,
                  "id": "bad-homepage",
                  "name": "非法主页插件",
                  "homepage": "javascript:alert(1)",
                  "tools": [{ "id": "button", "name": "按钮", "type": "Button", "category": "插件" }]
                }
                """);

            InvalidDataException error = Assert.Throws<InvalidDataException>(() => ToolboxPluginCatalog.ReadManifest(path, SupportedTypes));

            Assert.Contains("homepage", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadDirectory_ReportsBadManifestWithoutDiscardingValidPlugin()
    {
        string directory = CreateTempDirectory();
        try
        {
            File.Copy(
                Path.Combine(AppContext.BaseDirectory, "Samples", "ToolboxPluginDemo", "EplStudio.Toolbox.Sample.epltoolbox.json"),
                Path.Combine(directory, "valid.epltoolbox.json"));
            WriteManifest(directory, "{ broken", "invalid.epltoolbox.json");

            (IReadOnlyList<ToolboxPluginContribution> plugins, IReadOnlyList<string> errors) =
                ToolboxPluginCatalog.LoadDirectory(directory, SupportedTypes);

            Assert.Single(plugins);
            Assert.Equal("eplstudio.toolbox.samples", plugins[0].Manifest.Id);
            Assert.Single(errors);
            Assert.Contains("invalid.epltoolbox.json", errors[0]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void UninstallPlugin_RemovesManifestAndBackupWithoutTouchingOtherPlugins()
    {
        string directory = CreateTempDirectory();
        try
        {
            string manifestPath = WriteManifest(directory, "{}", "sample.epltoolbox.json");
            string backupPath = Path.Combine(directory, "sample.epltoolbox.backup.json");
            File.WriteAllText(backupPath, "{}");
            string otherPath = WriteManifest(directory, "{}", "other.epltoolbox.json");

            ToolboxPluginCatalog.Uninstall(manifestPath, backupPath);

            Assert.False(File.Exists(manifestPath));
            Assert.False(File.Exists(backupPath));
            Assert.True(File.Exists(otherPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReadManifest_RejectsOutOfRangeNonVisualConfiguration()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = WriteManifest(directory, """
                {
                  "schemaVersion": 1,
                  "id": "bad-timer",
                  "name": "Bad timer",
                  "version": "1.0.0",
                  "tools": [{ "id": "timer", "name": "Timer", "type": "Timer", "category": "Test", "description": "", "glyph": "T", "intervalMs": 0 }]
                }
                """);

            Assert.Throws<InvalidDataException>(() => ToolboxPluginCatalog.ReadManifest(path, SupportedTypes));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "EplStudio.ToolboxPlugin.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string WriteManifest(string directory, string json, string fileName = "plugin.epltoolbox.json")
    {
        string path = Path.Combine(directory, fileName);
        File.WriteAllText(path, json);
        return path;
    }
}
