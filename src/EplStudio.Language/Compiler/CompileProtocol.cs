namespace EplStudio.Language.Compiler;

/// <summary>
/// 编译请求（JSON 协议，IDE/CLI → CompilerHost，经临时文件传递）。
/// Source：当前语言的源码文本；Language：epl、csharp 或 cpp；OutputExePath：输出文件完整路径（EXE 或 DLL）；
/// TargetFramework：EPL/C# 输出所针对的 .NET 主版本；RuntimeDir：可选运行时目录覆盖；RuntimeDllPath：EplStudio.Runtime.dll 路径；
/// RuntimeDependencyManifestPath：可选宿主 .deps.json，用于解析 Runtime 的传递运行时依赖。
/// </summary>
public sealed class BuildRequest
{
    public string Source { get; set; } = "";
    public List<SourceFile> Sources { get; set; } = new();
    public string OutputExePath { get; set; } = "";
    public string Language { get; set; } = "epl";
    public string OutputType { get; set; } = "console";
    public string Platform { get; set; } = "x64";
    public string TargetFramework { get; set; } = "net8.0";
    public string MainFormName { get; set; } = "MainForm";
    public List<string> AssemblyReferences { get; set; } = new();
    public List<NuGetPackageReference> NuGetPackages { get; set; } = new();
    public List<string> ProjectMetadataReferences { get; set; } = new();
    public List<string>? ProjectCompileFiles { get; set; }
    public string? CSharpLanguageVersion { get; set; }
    public string? CSharpNullable { get; set; }
    public string? CSharpDefineConstants { get; set; }
    public bool? CSharpAllowUnsafe { get; set; }
    public bool? CSharpCheckOverflow { get; set; }
    public string? NuGetAssetsFilePath { get; set; }
    public string? NuGetBuildOutputDirectory { get; set; }
    public string? RuntimeDir { get; set; }
    public string? RuntimeDllPath { get; set; }
    public string? RuntimeDependencyManifestPath { get; set; }
    public string? ProjectDirectory { get; set; }
    public string? SourceFilePath { get; set; }
    public string? DefaultIconPath { get; set; }
    public bool Debugging { get; set; }
    public List<FormDefinition> Forms { get; set; } = new();
    public FormDefinition? Form { get; set; }
}

public sealed record NuGetPackageReference(string Id, string Version);

public sealed class SourceFile
{
    public string FilePath { get; set; } = "";
    public string Source { get; set; } = "";
}

public sealed class CSharpCompletionRequest
{
    public BuildRequest Build { get; set; } = new();
    public int Position { get; set; }
    public bool IncludeDiagnostics { get; set; }
    public bool EplCompletionContext { get; set; }
    public string Operation { get; set; } = "completion";
    public string? NewName { get; set; }
}

public sealed class CSharpCompletionResponse
{
    public List<CSharpCompletionItem> Items { get; set; } = new();
    public List<CompileMessage> Diagnostics { get; set; } = new();
    public List<CSharpNavigationLocation> References { get; set; } = new();
    public List<CSharpSourceUpdate> UpdatedSources { get; set; } = new();
    public string? SignatureHelp { get; set; }
    public string? HoverDocumentation { get; set; }
    public string? SymbolName { get; set; }
    public string? Error { get; set; }
}

public sealed class CSharpNavigationLocation
{
    public string FilePath { get; set; } = "";
    public int Line { get; set; }
    public int Column { get; set; }
    public int Length { get; set; }
    public bool IsDefinition { get; set; }
    public string LineText { get; set; } = "";
}

public sealed class CSharpSourceUpdate
{
    public string FilePath { get; set; } = "";
    public string Source { get; set; } = "";
    public int RenamedOccurrences { get; set; }
}

public sealed class CSharpCompletionItem
{
    public string DisplayText { get; set; } = "";
    public string InsertionText { get; set; } = "";
    public string Description { get; set; } = "";
    public string MatchText { get; set; } = "";
    public int SelectionLength { get; set; }
    public double Priority { get; set; }
}

public static class DesignerDefaults
{
    public const string FormForeground = "#FF202938";
}

public sealed class FormDefinition
{
    public string Name { get; set; } = "MainForm";
    public string Title { get; set; } = "窗口1";
    public string IconPath { get; set; } = "";
    public double Width { get; set; } = 800;
    public double Height { get; set; } = 500;
    public double MinWidth { get; set; } = 320;
    public double MinHeight { get; set; } = 240;
    public double MaxWidth { get; set; }
    public double MaxHeight { get; set; }
    public double Left { get; set; }
    public double Top { get; set; }
    public string Background { get; set; } = "#FFF8F9FB";
    public string WindowStyle { get; set; } = "SingleBorderWindow";
    public string ResizeMode { get; set; } = "";
    public string WindowState { get; set; } = "Normal";
    public bool Resizable { get; set; } = true;
    public bool Topmost { get; set; }
    public bool ShowInTaskbar { get; set; } = true;
    public string WindowStartupLocation { get; set; } = "CenterScreen";
    public string LoadedHandler { get; set; } = "";
    public string ActivatedHandler { get; set; } = "";
    public string DeactivatedHandler { get; set; } = "";
    public string ContentRenderedHandler { get; set; } = "";
    public string ClickHandler { get; set; } = "";
    public string ClosingHandler { get; set; } = "";
    public string ClosedHandler { get; set; } = "";
    public string SizeChangedHandler { get; set; } = "";
    public string LocationChangedHandler { get; set; } = "";
    public string StateChangedHandler { get; set; } = "";

    /// <summary>
    /// 窗口尺寸策略。Window.Width/Height 是含标题栏与边框的“外框”尺寸，而设计画布是
    /// 客户区尺寸；Auto 会把窗口撑到“画布 + 非客户区”，避免画布永远比客户区大而无条件
    /// 出现滚动条。Manual 保留固定外框尺寸，Width/Height 只自适应一个方向。
    /// </summary>
    public string SizeToContentMode { get; set; } = "Auto";
    /// <summary>设计画布的水平滚动条：Auto / Visible / Hidden / Disabled。</summary>
    public string CanvasHorizontalScrollBarVisibility { get; set; } = "Auto";
    /// <summary>设计画布的垂直滚动条：Auto / Visible / Hidden / Disabled。</summary>
    public string CanvasVerticalScrollBarVisibility { get; set; } = "Auto";

    public List<DesignerControlDefinition> Controls { get; set; } = new();
}

public sealed class DesignerDataGridColumnDefinition
{
    public string Header { get; set; } = "";
}

public sealed class DesignerTreeNodeDefinition
{
    public string Text { get; set; } = "";
    public List<DesignerTreeNodeDefinition> Children { get; set; } = new();
}

public sealed class DesignerTrendSeriesDefinition
{
    public string Name { get; set; } = "曲线";
    public string Color { get; set; } = "#FF0072B2";
    public string Unit { get; set; } = "";
    public string DashStyle { get; set; } = "solid";
    public bool IsVisible { get; set; } = true;

    public override string ToString() => $"{Name}  ·  {Unit}  ·  {Color}  ·  {DashStyle}  ·  {(IsVisible ? "启动显示" : "启动隐藏")}";
}

public sealed class DesignerControlDefinition
{
    public string Type { get; set; } = "Button";
    public string Name { get; set; } = "按钮1";
    public string ToolboxPluginId { get; set; } = "";
    public string ToolboxPluginToolId { get; set; } = "";
    public string ParentName { get; set; } = "";
    public int ParentTabIndex { get; set; }
    public int GridRow { get; set; } = -1;
    public int GridColumn { get; set; } = -1;
    public int GridRowSpan { get; set; } = 1;
    public int GridColumnSpan { get; set; } = 1;
    public string DockPanelDock { get; set; } = "Left";
    public bool DockPanelLastChildFill { get; set; } = true;
    public string RangeOrientation { get; set; } = "Horizontal";
    public string GroupName { get; set; } = "";
    public string BindingSource { get; set; } = "";
    public string BindingProperty { get; set; } = "Text";
    public string BindingMode { get; set; } = "OneWay";
    public string Text { get; set; } = "按钮";
    public string Items { get; set; } = "";
    public List<string> ItemClickHandlers { get; set; } = new();
    public List<DesignerDataGridColumnDefinition> DataGridColumns { get; set; } = new();
    public List<List<string>> DataGridRows { get; set; } = new();
    public List<DesignerTreeNodeDefinition> TreeViewNodes { get; set; } = new();
    public string GridRowDefinitions { get; set; } = "";
    public string GridColumnDefinitions { get; set; } = "";
    public string ClickHandler { get; set; } = "";
    public string CustomEventName { get; set; } = "";
    public string CustomEventHandler { get; set; } = "";
    public string TextChangedHandler { get; set; } = "";
    public string SelectionChangedHandler { get; set; } = "";
    public string TickHandler { get; set; } = "";
    public string ChangedHandler { get; set; } = "";
    public string SerialReceivedHandler { get; set; } = "";
    public string SerialPortName { get; set; } = "COM1";
    public int SerialBaudRate { get; set; } = 9600;
    public int SerialDataBits { get; set; } = 8;
    public string SerialParity { get; set; } = "None";
    public string SerialStopBits { get; set; } = "One";
    public string SerialHandshake { get; set; } = "None";
    public int SerialReadTimeoutMs { get; set; } = 1000;
    public int SerialWriteTimeoutMs { get; set; } = 1000;
    public string SerialNewLine { get; set; } = "\r\n";
    public string SerialEncodingName { get; set; } = "UTF-8";
    public bool SerialDtrEnable { get; set; }
    public bool SerialRtsEnable { get; set; }
    public string CanBusChannel { get; set; } = "PCAN_USBBUS1";
    public int CanBusBitrateKbps { get; set; } = 500;
    public int CanBusReadTimeoutMs { get; set; } = 1000;
    public bool CanBusAllowTransmit { get; set; }
    public string ModbusConnectionMode { get; set; } = "Client";
    public string ModbusTransportType { get; set; } = "TCP";
    public string ModbusRemoteAddress { get; set; } = "127.0.0.1";
    public int ModbusPort { get; set; } = 502;
    public int ModbusTimeoutMs { get; set; } = 3000;
    public int ModbusUnitId { get; set; } = 1;
    public string ModbusSerialPortName { get; set; } = "COM1";
    public int ModbusBaudRate { get; set; } = 9600;
    public int ModbusDataBits { get; set; } = 8;
    public string ModbusParity { get; set; } = "None";
    public string ModbusStopBits { get; set; } = "One";
    public bool ModbusAllowWrites { get; set; }
    public string OmronFinsTransport { get; set; } = "UDP";
    public string OmronFinsRemoteAddress { get; set; } = "127.0.0.1";
    public int OmronFinsPort { get; set; } = 9600;
    public int OmronFinsTimeoutMs { get; set; } = 3000;
    public int OmronFinsDestinationNode { get; set; } = 1;
    public int OmronFinsSourceNode { get; set; } = 1;
    public int OmronFinsServiceId { get; set; } = 1;
    public bool OmronFinsAllowWrites { get; set; }
    public string MqttRole { get; set; } = "Client";
    public string MqttHost { get; set; } = "127.0.0.1";
    public int MqttPort { get; set; } = 1883;
    public int MqttTimeoutMs { get; set; } = 5000;
    public string MqttClientId { get; set; } = "";
    public string MqttRpcTopicPrefix { get; set; } = "epl/rpc";
    public string MqttMessageReceivedHandler { get; set; } = "";
    public string WebSocketUrl { get; set; } = "ws://127.0.0.1:19093/";
    public int WebSocketTimeoutMs { get; set; } = 5000;
    public string WebSocketServerBindAddress { get; set; } = "127.0.0.1";
    public int WebSocketServerPort { get; set; } = 19094;
    public int WebSocketServerTimeoutMs { get; set; } = 5000;
    public string DirectoryPath { get; set; } = ".";
    public string WatcherFilter { get; set; } = "*.*";
    public bool IncludeSubdirectories { get; set; }
    public string FileManagerRootDirectory { get; set; } = ".";
    public string DatabasePath { get; set; } = "";
    public string DatabaseTable { get; set; } = "";
    public int DatabaseMaxRows { get; set; } = 200;
    public string DatabaseProvider { get; set; } = "MySQL";
    public string DatabaseHost { get; set; } = "127.0.0.1";
    public int DatabasePort { get; set; } = 3306;
    public string DatabaseName { get; set; } = "";
    public string DatabaseUserName { get; set; } = "";
    public string DatabaseSecretFilePath { get; set; } = "";
    public bool DatabaseUseTls { get; set; } = true;
    public int DatabaseTimeoutMs { get; set; } = 10000;
    public int IntervalMs { get; set; } = 1000;
    public string ToolTip { get; set; } = "";
    public double X { get; set; } = 24;
    public double Y { get; set; } = 24;
    public double Width { get; set; } = 100;
    public double Height { get; set; } = 32;
    public double FontSize { get; set; } = 14;
    public string FontFamily { get; set; } = "";
    public string FontWeight { get; set; } = "Normal";
    public string FontStyle { get; set; } = "Normal";
    public string TextAlignment { get; set; } = "Default";
    public string TextTrimming { get; set; } = "None";
    public string TextWrapping { get; set; } = "Default";
    public string InputCharacterCasing { get; set; } = "Normal";
    public string InputVerticalScrollBarVisibility { get; set; } = "Auto";
    public string InputHorizontalScrollBarVisibility { get; set; } = "Disabled";
    public string PasswordCharacter { get; set; } = "●";
    public int InputMaxLength { get; set; }
    public bool InputAcceptsTab { get; set; }
    public bool InputSpellCheckEnabled { get; set; }
    public string HorizontalContentAlignment { get; set; } = "Default";
    public string VerticalContentAlignment { get; set; } = "Default";
    public double Padding { get; set; } = -1;
    public double BorderThickness { get; set; } = 1;
    public double StrokeThickness { get; set; } = 2;
    public double Opacity { get; set; } = 1;
    public int TabIndex { get; set; }
    public bool IsTabStop { get; set; } = true;
    public string Foreground { get; set; } = "";
    public string Background { get; set; } = "";
    public bool IsEditable { get; set; }
    public string ComboBoxInitialText { get; set; } = "";
    public bool IsTextSearchEnabled { get; set; } = true;
    public int ComboBoxMaxDropDownHeight { get; set; } = 200;
    public int SelectedIndex { get; set; }
    public string SelectionMode { get; set; } = "Single";
    public string CalendarDisplayMode { get; set; } = "Month";
    public string CalendarSelectionMode { get; set; } = "SingleDate";
    public string CalendarFirstDayOfWeek { get; set; } = "Sunday";
    public bool IsIndeterminate { get; set; }
    public string ImageStretch { get; set; } = "Uniform";
    public string ImageStretchDirection { get; set; } = "Both";
    public string ImageBitmapScalingMode { get; set; } = "Unspecified";
    public string LayoutOrientation { get; set; } = "Vertical";
    public int UniformGridRows { get; set; }
    public int UniformGridColumns { get; set; } = 2;
    public bool IsExpanded { get; set; } = true;
    public double Minimum { get; set; } = 0;
    public double Maximum { get; set; } = 100;
    public double Value { get; set; } = 0;
    public string TrendSeriesName { get; set; } = "Trend";
    public string TrendUnit { get; set; } = "";
    public int TrendTimeWindowSeconds { get; set; } = 24;
    public double TrendValueTickInterval { get; set; }
    public int TrendTimeTickIntervalSeconds { get; set; }
    public string TrendGridColor { get; set; } = "#FFE7ECF2";
    public string TrendAxisColor { get; set; } = "#FF667085";
    public string TrendPlotBackground { get; set; } = "#FFFBFCFE";
    public string TrendBorderColor { get; set; } = "#FFE0E7EF";
    public string TrendStrokeDashArray { get; set; } = "solid";
    public string TrendXAxisMode { get; set; } = "Time";
    public string TrendInteractionMode { get; set; } = "Cursor";
    public string TrendTimeFormat { get; set; } = "HH:mm:ss.fff";
    public string TrendValueFormat { get; set; } = "0.000";
    public bool TrendAutoScale { get; set; }
    public bool TrendShowLegend { get; set; } = true;
    public bool TrendLegendToggleEnabled { get; set; } = true;
    public bool TrendShowEmptyHint { get; set; } = true;
    public bool TrendShowMarkers { get; set; }
    public bool TrendShowCurrentValue { get; set; } = true;
    public bool TrendZoomEnabled { get; set; } = true;
    public int TrendMaximumSamples { get; set; } = 10000;
    public bool TrendPrimarySeriesVisible { get; set; } = true;
    public List<DesignerTrendSeriesDefinition> TrendAdditionalSeries { get; set; } = new();
    public bool IsEnabled { get; set; } = true;
    public bool IsVisible { get; set; } = true;
    public bool IsChecked { get; set; }
    public bool IsReadOnly { get; set; }
    public bool ButtonIsDefault { get; set; }
    public bool ButtonIsCancel { get; set; }
    public string ButtonClickMode { get; set; } = "Release";
    public string ButtonVariant { get; set; } = "Default";
    public string ButtonIconGlyph { get; set; } = "";
    public string ButtonIconPlacement { get; set; } = "Left";
    public string ButtonNormalImagePath { get; set; } = "";
    public string ButtonPressedImagePath { get; set; } = "";
    public string ButtonBorderColor { get; set; } = "";
    public double ButtonCornerRadius { get; set; } = 4;
    public int RepeatButtonDelayMs { get; set; } = 500;
    public int RepeatButtonIntervalMs { get; set; } = 100;
    public string RemoteAddress { get; set; } = "127.0.0.1";
    public string OpcUaEndpointUrl { get; set; } = "opc.tcp://127.0.0.1:4840";
    public bool OpcUaUseSecurity { get; set; }
    public bool OpcUaTrustServerCertificate { get; set; }
    public int Port { get; set; } = 44818;
    public int TimeoutMs { get; set; } = 3000;
    public bool BoolAsInt { get; set; }
    public bool AllowWrites { get; set; }
}

/// <summary>诊断消息：severity 为 Error/Warning；Line/Column 为 .e 源码行列（1 起，0 表示未知）。</summary>
public sealed class CompileMessage
{
    public string Severity { get; set; } = "Error";
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string? FilePath { get; set; }
    public int Line { get; set; }
    public int Column { get; set; }
}

public sealed class BuildResponse
{
    public bool Ok { get; set; }
    public List<CompileMessage> Messages { get; set; } = new();
    public string? GeneratedCSharp { get; set; }
    public string? ExePath { get; set; }
    public string? RuntimeConfigPath { get; set; }
    public string? RuntimeHostPath { get; set; }
    public bool RequiresDotnetHost { get; set; } = true;
}
