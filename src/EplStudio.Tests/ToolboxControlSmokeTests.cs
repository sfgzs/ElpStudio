using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ToolboxControlSmokeTests
{
    private static readonly string[] BuiltInToolboxTypes =
    {
        "Button", "Label", "TextBox", "MultilineTextBox", "PasswordBox", "CheckBox", "RadioButton", "ToggleButton",
        "ComboBox", "ListBox", "DatabaseTable", "ListView", "DataGrid", "TreeView", "Slider", "ProgressBar",
        "DatePicker", "Calendar", "Image", "GroupBox", "Expander", "Separator", "TextBlock", "RichTextBox",
        "RepeatButton", "TabControl", "ScrollBar", "Grid", "StackPanel", "DockPanel", "WrapPanel", "UniformGrid",
        "Canvas", "Viewbox", "ScrollViewer", "Border", "Frame", "Menu", "ToolBar", "StatusBar", "Rectangle",
        "Ellipse", "Line", "Polyline", "TrendChart", "Polygon", "Path", "MediaElement", "InkCanvas", "CipCommunication",
        "OpcUaClient", "TcpServer", "TcpClient", "SerialPort", "CanBus", "Modbus", "Mqtt", "WebSocketClient",
        "WebSocketServer", "OpenCV", "Timer", "FileWatcher", "FileManager", "DatabaseConnection",
    };

    [Fact]
    public void EveryBuiltInToolboxTypeCanBeAddedToAFormAndTranspiled()
    {
        var controls = BuiltInToolboxTypes.Select((type, index) => new DesignerControlDefinition
        {
            Type = type,
            Name = $"ToolboxSmoke{index}",
            Text = type switch
            {
                "Line" => "0,0;100,50",
                "Polyline" or "Polygon" => "0,0;50,50;100,0",
                "Path" => "M 0,0 L 50,50",
                "DatePicker" => "2026-01-02",
                _ => "示例内容",
            },
            Items = type == "GroupBox" ? "" : "项目一;项目二",
            DatabasePath = type == "DatabaseTable" ? "resources/sample.sqlite" : "",
            DatabaseTable = type == "DatabaseTable" ? "Sample" : "",
            Width = 160 + index,
            Height = 48 + index,
        }).ToList();
        var form = new FormDefinition { Controls = controls };
        ProgramNode program = new Parser(new Lexer("输出(\"工具箱控件冒烟测试\");").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Equal(BuiltInToolboxTypes.Length, form.Controls.Count);
        Assert.All(controls, control => Assert.Contains($"\"{control.Name}\"", generated));
        Assert.DoesNotContain("不支持的窗体控件类型", generated, StringComparison.Ordinal);
        Assert.Contains("using System.Windows.Controls.Primitives;", generated);

        DesignerControlDefinition[] visualControls = controls
            .Where(control => control.Type is not ("CipCommunication" or "OpcUaClient" or "TcpServer" or "TcpClient" or
                "SerialPort" or "CanBus" or "Modbus" or "Mqtt" or "WebSocketClient" or "WebSocketServer" or
                "OpenCV" or "Timer" or "FileWatcher" or "FileManager" or "DatabaseConnection"))
            .ToArray();
        foreach (DesignerControlDefinition control in visualControls)
        {
            Assert.Contains($".Width = {control.Width};", generated);
            Assert.Contains($".Height = {control.Height};", generated);
        }
    }

    [Fact]
    public void MediaElementUsesPortableResourcePathsAndConfiguredStretch()
    {
        var form = new FormDefinition
        {
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "MediaElement",
                    Name = "媒体播放器",
                    Text = "resources/media/demo.mp4",
                    ImageStretch = "UniformToFill",
                },
            },
        };
        ProgramNode program = new Parser(new Lexer(string.Empty).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Path.Combine(AppContext.BaseDirectory, \"resources/media/demo.mp4\")", generated);
        Assert.Contains("Epl_GetMediaElement", generated);
        Assert.Contains("Epl_SetMediaSource", generated);
        Assert.Contains("Stretch = Stretch.UniformToFill", generated);
    }

    [Fact]
    public void TrendChartTranspilesMultiSeriesHistoryCsvAndInteractionProperties()
    {
        var form = new FormDefinition
        {
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "TrendChart",
                    Name = "Trend",
                    TrendMaximumSamples = 250,
                    TrendShowLegend = true,
                    TrendLegendToggleEnabled = false,
                    TrendShowEmptyHint = false,
                    TrendPrimarySeriesVisible = false,
                    TrendAdditionalSeries =
                    {
                        new DesignerTrendSeriesDefinition
                        {
                            Name = "报警阈值",
                            Color = "#FFB54708",
                            Unit = "°C",
                            DashStyle = "dot",
                            IsVisible = false,
                        },
                    },
                },
            },
        };
        const string source = "Trend.AddSeries = [\"目标\", \"#FF0072B2\", \"°C\"]; " +
            "Trend.AddSeriesPoint = [\"目标\", -10]; Trend.AddSeriesPoints = [[\"Trend\", -10], [\"目标\", -8]]; Trend.SetSeriesVisible = [\"目标\", 假]; " +
            "Trend.SetSeriesStyle = [\"目标\", \"#FF0072B2\", \"dash\"]; Trend.XAxisMode = \"Index\"; Trend.InteractionMode = \"Measure\"; Trend.AutoScale = 真; " +
            "Trend.ImportCsv = Trend.ExportCsv; Trend.FitToData = 真; Trend.MaximumSamples = 250; " +
            "Trend.LegendToggleEnabled = 假;";
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"AddSeries\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"AddSeriesPoint\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"AddSeriesPoints\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"SetSeriesVisible\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"SetSeriesStyle\",", generated);
        Assert.Contains("SetProperty(\"AddSeries\", new object?[] { \"报警阈值\", \"#FFB54708\", \"°C\" })", generated);
        Assert.Contains("SetProperty(\"SetSeriesVisible\", new object?[] { \"报警阈值\", false })", generated);
        Assert.Contains("SetProperty(\"ShowLegend\", true)", generated);
        Assert.Contains("SetProperty(\"LegendToggleEnabled\", false)", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"LegendToggleEnabled\", false)", generated);
        Assert.Contains("&& _showLegend && _legendToggleEnabled", generated);
        Assert.Contains("SetProperty(\"ShowEmptyHint\", false)", generated);
        Assert.Contains("SetProperty(\"SetSeriesVisible\", new object?[] { \"Trend\", false })", generated);
        Assert.Contains("Epl_GetControlProperty(\"Trend\", \"ExportCsv\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"ImportCsv\",", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"XAxisMode\", \"Index\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"Trend\", \"InteractionMode\", \"Measure\")", generated);
    }

    [Theory]
    [InlineData("TemperaturePressureTrend", "温度与压力实时曲线仿真实验")]
    [InlineData("IndustrialHistorianDemo", "工业历史数据 · SQLite Historian 仿真教学")]
    [InlineData("IndustrialEnergyMonitoringDemo", "工业能源监测与能耗分析 · 离线仿真")]
    [InlineData("IndustrialSpcQualityDemo", "工业 SPC 不良率控制图 · 离线仿真")]
    [InlineData("IndustrialRecipeBatchTraceDemo", "工业配方与批次追溯 · 离线仿真")]
    [InlineData("IndustrialMaintenanceWorkOrderDemo", "工业设备点检与维修工单 · 离线仿真")]
    [InlineData("IndustrialOeeAndonDemo", "产线 OEE 与 Andon 看板 · 离线仿真")]
    [InlineData("IndustrialAlarmEventDemo", "工业报警管理与事件追溯 · 离线仿真")]
    [InlineData("ToolboxInputControlsLab", "工具箱输入控件与表单校验实训")]
    [InlineData("FrameViewboxLab", "Frame、Viewbox、Canvas 与 Separator 容器实训")]
    [InlineData("ImageViewerLab", "本地图片浏览与缩放实训 · Image Stretch 对比")]
    [InlineData("MarsGreenhouseLab", "火星温室生态实验室 · 离线模拟")]
    [InlineData("StarWordQuest", "星际词汇记忆闯关 · 互动英语练习")]
    [InlineData("MarsMazeQuest", "火星迷宫寻水挑战 · 路径规划小游戏")]
    [InlineData("ArithmeticBlitz", "心算闪电战 · 60 秒算术小游戏")]
    public void InteractiveTeachingSampleLoadsAndTranspiles(string sampleName, string expectedTitle)
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", sampleName);
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        if (sampleName == "TemperaturePressureTrend") Assert.Equal("1.3.1", project.Version);
        if (sampleName == "MarsMazeQuest") Assert.Equal("1.0.1", project.Version);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal(expectedTitle, form.Title);
        if (sampleName == "TemperaturePressureTrend")
        {
            DesignerControlDefinition temperatureTrend = Assert.Single(form.Controls, control => control.Name == "TemperatureTrend");
            Assert.Equal(new[] { "设定温度", "室温参考" }, temperatureTrend.TrendAdditionalSeries.Select(series => series.Name));
            Assert.Equal(new[] { "dash", "dot" }, temperatureTrend.TrendAdditionalSeries.Select(series => series.DashStyle));
        }
        if (sampleName == "IndustrialHistorianDemo")
        {
            DesignerControlDefinition[] historianTrends = form.Controls
                .Where(control => control.Type == "TrendChart")
                .ToArray();
            Assert.Equal(2, historianTrends.Length);
            Assert.All(historianTrends, trend =>
            {
                Assert.True(trend.TrendShowLegend);
                Assert.False(trend.TrendLegendToggleEnabled);
                Assert.False(trend.TrendShowEmptyHint);
            });
        }
        if (sampleName == "MarsMazeQuest")
        {
            DesignerControlDefinition[] directionButtons = form.Controls
                .Where(control => control.Name is "左移按钮" or "下移按钮" or "右移按钮")
                .OrderBy(control => control.X)
                .ToArray();
            Assert.Equal(3, directionButtons.Length);
            Assert.All(directionButtons, control => Assert.Equal(78, control.Width));
            Assert.True(directionButtons[0].X + directionButtons[0].Width <= directionButtons[1].X);
            Assert.True(directionButtons[1].X + directionButtons[1].Width <= directionButtons[2].X);
            DesignerControlDefinition upButton = Assert.Single(form.Controls, control => control.Name == "上移按钮");
            Assert.Equal(directionButtons[1].X, upButton.X);
            Assert.True(upButton.Y < directionButtons[1].Y);
        }
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Click +=", generated);
        Assert.All(form.Controls.Where(control => control.Type == "GroupBox"), control => Assert.Empty(control.Items));
        if (sampleName == "TemperaturePressureTrend")
        {
            Assert.Contains("new EplTrendChart()", generated);
            Assert.Contains("private sealed class EplTrendChart : System.Windows.FrameworkElement", generated);
            Assert.Contains("new System.Windows.Media.FontFamily(\"Segoe UI\")", generated);
            Assert.DoesNotContain("new System.Windows.Media.Typeface(\"Segoe UI\"", generated);
            Assert.Contains("GetVisibleXRange()", generated);
            Assert.Contains("GetVisibleYRange(", generated);
            Assert.Contains("CreateValueAxisTicks(double minimum, double maximum)", generated);
            Assert.Contains("CreateXAxisTicks(", generated);
            Assert.Contains("GetPlotRect(double width, double height", generated);
            Assert.Contains("DrawHoverReadout(drawingContext, width, height)", generated);
            Assert.Contains("_hoveredSample.Value.ToString(_valueFormat", generated);
            Assert.Contains("private void HandleMouseWheel(", generated);
            Assert.Contains("private void HandleMouseDown(", generated);
            Assert.Contains("private void DrawLegend(System.Windows.Media.DrawingContext drawingContext, System.Windows.Rect plot)", generated);
            Assert.Contains("_legendHitRegions.Add((hitBounds, series))", generated);
            Assert.Contains("private void AddSeriesPoints(object? value)", generated);
            Assert.Contains("private string ExportCsv()", generated);
            Assert.Contains("private void ImportCsv(object? value)", generated);
            Assert.Contains("DrawLine(axisPen", generated);
            Assert.Contains("SetProperty(\"SeriesName\",", generated);
            Assert.Contains("SetRange(-20, 120)", generated);
            Assert.Contains("SetProperty(\"ValueTickInterval\", 20)", generated);
            Assert.Contains("SetProperty(\"TimeTickIntervalSeconds\", 6)", generated);
            Assert.Contains("SetProperty(\"TimeWindowSeconds\",", generated);
            Assert.Contains("SetProperty(\"GridColor\",", generated);
            Assert.Contains("ValueTickInterval\" => _valueTickInterval", generated);
            Assert.Contains("TimeTickIntervalSeconds\" => _timeTickIntervalSeconds", generated);
            Assert.Contains("MapX(", generated);
            Assert.Contains("yyyy-MM-dd HH:mm:ss.fffffff zzz", generated);
            Assert.Contains("SetProperty(\"XAxisMode\",", generated);
            Assert.Contains("SetProperty(\"InteractionMode\",", generated);
            Assert.Contains("SetProperty(\"AutoScale\",", generated);
            Assert.Contains("SetProperty(\"MaximumSamples\",", generated);
            Assert.Contains("ElapsedSeconds", generated);
            Assert.Contains("Epl_SetControlProperty(\"TemperatureTrend\", \"AddSeriesPoints\",", generated);
            Assert.Contains("Epl_SetControlProperty(\"PressureTrend\", \"AddPoint\",", generated);
            Assert.Contains("Epl_SetControlProperty(\"TemperatureTrend\", \"ClearPoints\", true)", generated);
            Assert.Contains("Epl_SetControlProperty(\"阀门控制\", \"Value\", 45)", generated);
            Assert.Contains("SetProperty(\"TimeWindowSeconds\", 24)", generated);
            Assert.Contains("Epl_SetControlProperty(\"TemperatureTrend\", \"StrokeDashArray\", \"dash\")", generated);
            Assert.Contains("Epl_SetControlProperty(\"PressureTrend\", \"StrokeDashArray\", \"dot\")", generated);
            Assert.DoesNotContain("Epl_SetControlProperty(\"TemperatureCurve\"", generated);
            Assert.DoesNotContain("Epl_SetControlProperty(\"PressureCurve\"", generated);
            Assert.Contains("Epl_色盲友好主题", generated);
            Assert.Contains("Epl_高对比主题", generated);
            Assert.Contains("Epl_推进一个采样点", generated);
            Assert.Contains("AddSeriesPoints", generated);
            Assert.Contains("设定温度", generated);
            Assert.Contains("室温参考", generated);
            Assert.Contains("Epl_GetTimer(\"过程采样器\").Start()", generated);
            Assert.Equal(2, form.Controls.Count(control => control.Type == "TrendChart"));
            Assert.Equal(-10, Assert.Single(form.Controls, control => control.Name == "设定温度").Value);
            Assert.DoesNotContain(form.Controls, control => control.Name is "温度刻度100" or "温度刻度75" or "温度刻度50" or "温度刻度25" or "温度刻度0" or "压力刻度10" or "压力刻度75" or "压力刻度5" or "压力刻度25" or "压力刻度0" or "温度时间轴" or "压力时间轴");
        }
        else if (sampleName == "IndustrialSpcQualityDemo")
        {
            Assert.Contains("new EplTrendChart()", generated);
            Assert.Contains("Epl_SetControlProperty(\"不良率趋势\", \"AddSeriesPoint\"", generated);
        }
        else if (sampleName == "IndustrialEnergyMonitoringDemo")
        {
            Assert.Contains("new EplTrendChart()", generated);
            Assert.Contains("Epl_SetControlProperty(\"电能趋势\", \"AddPoint\"", generated);
        }
        else if (sampleName != "IndustrialHistorianDemo")
        {
            Assert.DoesNotContain("EplTrendChart", generated);
        }
        if (sampleName == "MarsGreenhouseLab")
        {
            Assert.Contains("new TimerComponent", generated);
            Assert.Contains("Epl_GetTimer(\"温室时钟\").Start()", generated);
            Assert.Contains("Epl_推进一个小时", generated);
            Assert.Contains("IsChecked", generated);
        }
        else if (sampleName == "StarWordQuest")
        {
            Assert.Contains("Epl_检查答案", generated);
            Assert.Contains("Epl_下一张", generated);
            Assert.Contains("Epl_显示提示", generated);
            Assert.Contains("Epl_GetControlText(\"答案输入\")", generated);
            Assert.Contains("Epl_SetControlProperty(\"答题进度\", \"Value\",", generated);
        }
        else if (sampleName == "MarsMazeQuest")
        {
            Assert.Contains("Epl_尝试移动", generated);
            Assert.Contains("Epl_格子符号", generated);
            Assert.Contains("Epl_显示地图", generated);
            Assert.Contains("Epl_开始游戏", generated);
        }
        else if (sampleName == "ArithmeticBlitz")
        {
            Assert.Contains("new TimerComponent", generated);
            Assert.Contains("Epl_每秒倒计时", generated);
            Assert.Contains("Epl_更新题目", generated);
            Assert.Contains("36 ÷ 4 = ?", generated);
            Assert.Contains("Epl_GetTimer(\"比赛计时器\").Start()", generated);
        }
    }
}
