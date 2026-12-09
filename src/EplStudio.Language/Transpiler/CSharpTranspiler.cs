using System.Globalization;
using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;

namespace EplStudio.Language.Transpiler;

/// <summary>转译结果：C# 源码 + 生成行到 EPL 行/列/文件的映射；0 表示位置不可映射。</summary>
public sealed class TranspileException : InvalidOperationException
{
    public string? FilePath { get; }
    public int Line { get; }
    public int Column { get; }

    public TranspileException(string message, string? filePath, int line, int column, Exception innerException)
        : base(message, innerException)
    {
        FilePath = filePath;
        Line = line;
        Column = column;
    }
}

public sealed record TranspileResult(string CSharp, int[] SourceLineByGeneratedLine, string?[] SourceFilePathByGeneratedLine)
{
    public int[] SourceColumnByGeneratedLine { get; init; } = Array.Empty<int>();
    public bool RequiresUnsafe { get; init; }

    public TranspileResult(string csharp, int[] sourceLineByGeneratedLine)
        : this(csharp, sourceLineByGeneratedLine, new string?[sourceLineByGeneratedLine.Length]) { }
}

/// <summary>
/// AST → 标准 C# 源码。变量统一转译为 dynamic（弱类型，贴近易语言语义）；
/// 用户子程序命名为 Epl_名字；输出/输入映射到 EplStudio.Runtime.RuntimeLib。
/// </summary>
public sealed class CSharpTranspiler
{
    private readonly List<string> _lines = new();
    private readonly List<int> _map = new(); // 与 _lines 一一对应
    private readonly List<int> _columnMap = new();
    private string _indent = "";
    private int _currentSourceColumn;
    private int _currentSourceLine;
    private string? _currentSourceFilePath;
    private readonly List<string?> _sourceFilePathMap = new();
    private IReadOnlyDictionary<string, string>? _functionSourcePaths;
    private IReadOnlyDictionary<string, string[]>? _sourceImportsByPath;
    private IReadOnlyDictionary<string, string>? _formSourcePaths;
    private IReadOnlyDictionary<string, string>? _globalVariableSourcePaths;
    private bool _formMode;
    private FormDefinition[] _forms = Array.Empty<FormDefinition>();
    private string _mainFormName = "MainForm";
    private Dictionary<string, int> _cipComponentNames = new(StringComparer.Ordinal);
    private Dictionary<string, int> _designerControlNames = new(StringComparer.Ordinal);
    private Dictionary<string, string[]> _designerControlTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string ValueField, string InitializedField)> _staticVariableFields = new(StringComparer.Ordinal);
    private readonly List<HashSet<string>> _localVariableScopes = new();
    private HashSet<string> _classNames = new(StringComparer.Ordinal);
    private HashSet<string> _classInstanceVariables = new(StringComparer.Ordinal);
    private HashSet<string> _collectionInstanceVariables = new(StringComparer.Ordinal);
    private HashSet<string> _textInstanceVariables = new(StringComparer.Ordinal);
    private HashSet<string> _threadInstanceVariables = new(StringComparer.Ordinal);
    private HashSet<string> _timeInstanceVariables = new(StringComparer.Ordinal);
    private HashSet<string> _declaredVariableNames = new(StringComparer.Ordinal);
    private HashSet<string> _pointerVariableNames = new(StringComparer.Ordinal);
    private ProgramNode? _currentProgram;
    private string _currentFunctionScope = "global";
    private string _currentFunctionReturnType = "void";
    private readonly bool _debugging;

    public CSharpTranspiler(bool debugging = false) => _debugging = debugging;

    public TranspileResult Transpile(ProgramNode program, FormDefinition? form = null) =>
        Transpile(program, form is null ? Array.Empty<FormDefinition>() : new[] { form! }, form?.Name ?? "MainForm");

    public TranspileResult Transpile(ProgramNode program, IReadOnlyList<FormDefinition> forms, string mainFormName) =>
        Transpile(program, forms, mainFormName, null, null);

    public TranspileResult Transpile(ProgramNode program, IReadOnlyList<FormDefinition> forms, string mainFormName,
        string? mainSourcePath, IReadOnlyDictionary<string, string>? functionSourcePaths,
        IReadOnlyDictionary<string, string>? typeSourcePaths = null, bool libraryMode = false,
        IReadOnlyDictionary<string, string[]>? sourceImportsByPath = null,
        IReadOnlyDictionary<string, string>? formSourcePaths = null,
        IReadOnlyDictionary<string, string>? globalVariableSourcePaths = null)
    {
        _lines.Clear();
        _map.Clear();
        _columnMap.Clear();
        _sourceFilePathMap.Clear();
        _currentSourceColumn = 0;
        _currentSourceLine = 0;
        _currentProgram = program;
        _staticVariableFields.Clear();
        _localVariableScopes.Clear();
        _classInstanceVariables.Clear();
        _textInstanceVariables.Clear();
        _threadInstanceVariables.Clear();
        _timeInstanceVariables.Clear();
        _declaredVariableNames.Clear();
        _currentFunctionScope = "global";
        _currentFunctionReturnType = "void";
        _indent = "";
        _currentSourceFilePath = mainSourcePath;
        _functionSourcePaths = functionSourcePaths;
        _sourceImportsByPath = sourceImportsByPath;
        _formSourcePaths = formSourcePaths;
        _globalVariableSourcePaths = globalVariableSourcePaths;
        _formMode = forms.Count > 0;
        if (libraryMode && forms.Count > 0)
            throw new InvalidOperationException("EPL 类库不能包含窗体；请将输出类型改为窗口程序。");
        if (libraryMode && program.TopLevel.Count > 0)
            throw new InvalidOperationException("EPL 类库不能包含顶层执行语句或全局变量；请将代码放入公开类型或子程序中。");
        FormDefinition[] orderedForms = forms
            .OrderBy(form => form.Name.Equals(mainFormName, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToArray();
        var formNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FormDefinition form in orderedForms)
        {
            if (string.IsNullOrWhiteSpace(form.Name) || !formNames.Add(form.Name))
                throw new InvalidOperationException($"窗体名称“{form.Name}”为空或重复。");
            NormalizeDesignerAutoLoadedHook(program, form);
            ValidateFormHandlers(program, form);
            ValidateFormEventHandlers(program, form);
        }
        if (_formMode && !formNames.Contains(mainFormName))
            throw new InvalidOperationException($"启动窗体“{mainFormName}”不存在。");
        _forms = orderedForms;
        _designerControlNames = orderedForms
            .SelectMany(form => form.Controls.SelectMany(control => new[]
            {
                (Name: control.Name, control.Type),
                (Name: $"{form.Name}.{control.Name}", control.Type),
            }))
            .GroupBy(control => control.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        _designerControlTypes = orderedForms
            .SelectMany(form => form.Controls.SelectMany(control => new[]
            {
                (Name: control.Name, control.Type),
                (Name: $"{form.Name}.{control.Name}", control.Type),
            }))
            .GroupBy(control => control.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(control => control.Type).ToArray(), StringComparer.Ordinal);
        _cipComponentNames = orderedForms
            .SelectMany(form => form.Controls)
            .Where(control => control.Type == "CipCommunication")
            .GroupBy(control => control.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        string resolvedMainFormName = _formMode
            ? orderedForms.First(form => form.Name.Equals(mainFormName, StringComparison.OrdinalIgnoreCase)).Name
            : mainFormName;
        _mainFormName = resolvedMainFormName;
        VarDeclNode[] pointerVariables = EnumerateAllVariables(program).Where(variable => variable.TypeName?.EndsWith('*') == true).ToArray();
        string[] pointerParameters = program.Funcs
            .SelectMany(function => function.Params.Select((name, index) => (name, type: function.ParameterTypes?[index])))
            .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration => declaration.Members.OfType<ClassMethodNode>()
                .SelectMany(method => method.Params.Select((name, index) => (name, type: method.ParameterTypes?[index])))))
            .Where(parameter => parameter.type?.EndsWith('*') == true)
            .Select(parameter => parameter.name)
            .ToArray();
        FixedNode[] fixedStatements = EnumerateFixedStatements(program.TopLevel)
            .Concat(program.Funcs.SelectMany(function => EnumerateFixedStatements(function.Body.Statements)))
            .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration => declaration.Members.OfType<ClassMethodNode>()
                .SelectMany(method => EnumerateFixedStatements(method.Body.Statements))))
            .ToArray();
        ValidatePointerTypes(pointerVariables);
        foreach (string parameterType in program.Funcs.SelectMany(function => function.ParameterTypes ?? new List<string>())
                     .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration => declaration.Members.OfType<ClassMethodNode>()
                         .SelectMany(method => method.ParameterTypes ?? new List<string>()))).Where(type => type.EndsWith('*')))
            ValidatePointerType(parameterType[..^1], "参数");
        foreach (FixedNode fixedStatement in fixedStatements)
            ValidatePointerType(fixedStatement.TypeName, "固定语句");
        bool requiresUnsafe = pointerVariables.Length > 0 || pointerParameters.Length > 0 || fixedStatements.Length > 0;
        _pointerVariableNames = pointerVariables.Select(variable => variable.Name)
            .Concat(pointerParameters)
            .Concat(fixedStatements.Select(statement => statement.PointerName))
            .ToHashSet(StringComparer.Ordinal);
        _classNames = (program.Classes ?? new List<ClassDeclNode>()).Select(declaration => declaration.Name)
            .Concat((program.Enums ?? new List<EnumDeclNode>()).Select(declaration => declaration.Name))
            .ToHashSet(StringComparer.Ordinal);
        VarDeclNode[] allVariables = EnumerateAllVariables(program).ToArray();
        _classInstanceVariables = allVariables.Where(variable => variable.TypeName is not null &&
                (_classNames.Contains(variable.TypeName) || IsExceptionType(variable.TypeName) || variable.TypeName.Contains('.', StringComparison.Ordinal)))
            .Select(variable => variable.Name).ToHashSet(StringComparer.Ordinal);
        // 列表/字典/集合/队列/堆栈 等泛型集合变量放行中文实例方法（否则会被当成窗体控件方法）。
        _collectionInstanceVariables = allVariables.Where(variable => IsCollectionType(variable.TypeName))
            .Select(variable => variable.Name).ToHashSet(StringComparer.Ordinal);
        _textInstanceVariables = allVariables.Where(variable => variable.TypeName is "文本" or "字符串" or "string" or "String")
            .Select(variable => variable.Name).ToHashSet(StringComparer.Ordinal);
        // 时间/间隔/带时区时间变量需要放行成员访问，否则窗体工程里会被误判为控件属性（EPL3001）。
        _timeInstanceVariables = allVariables.Where(variable => IsTimeType(variable.TypeName))
            .Select(variable => variable.Name)
            .Concat(program.Funcs.SelectMany(function => function.Params.Select((name, index) =>
                (name, type: function.ParameterTypes is not null && index < function.ParameterTypes.Count ? function.ParameterTypes[index] : null))
                .Where(parameter => IsTimeType(parameter.type)).Select(parameter => parameter.name)))
            .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration => declaration.Members.OfType<ClassMethodNode>()
                .SelectMany(method => method.Params.Select((name, index) =>
                    (name, type: method.ParameterTypes is not null && index < method.ParameterTypes.Count ? method.ParameterTypes[index] : null))
                    .Where(parameter => IsTimeType(parameter.type)).Select(parameter => parameter.name))))
            .ToHashSet(StringComparer.Ordinal);
        _declaredVariableNames = allVariables.Select(variable => variable.Name).ToHashSet(StringComparer.Ordinal);
        _threadInstanceVariables = allVariables
            .Where(variable => IsThreadType(variable.TypeName))
            .Select(variable => variable.Name)
            .Concat(program.Funcs.SelectMany(function => function.Params.Select((name, index) =>
                (name, type: function.ParameterTypes is not null && index < function.ParameterTypes.Count ? function.ParameterTypes[index] : null)))
                .Where(parameter => IsThreadType(parameter.type)).Select(parameter => parameter.name))
            .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration => declaration.Members.OfType<ClassMethodNode>()
                .SelectMany(method => method.Params.Select((name, index) =>
                    (name, type: method.ParameterTypes is not null && index < method.ParameterTypes.Count ? method.ParameterTypes[index] : null)))
                .Where(parameter => IsThreadType(parameter.type)).Select(parameter => parameter.name)))
            .ToHashSet(StringComparer.Ordinal);
        PrepareStaticVariableFields(program);

        Emit(0, "// 由 EplStudio 自动生成，请勿手改");
        Emit(0, "using System;");
        Emit(0, "using System.Collections.Generic;");
        Emit(0, "using System.Globalization;");
        Emit(0, "using EplStudio.Runtime;");
        if (_formMode)
        {
            Emit(0, "using System.Collections.Generic;");
            Emit(0, "using System.Data;");
            Emit(0, "using System.Linq;");
            Emit(0, "using System.IO;");
            Emit(0, "using System.Text;");
            Emit(0, "using System.Net;");
            Emit(0, "using EplStudio.Runtime.Communication;");
            Emit(0, "using EplStudio.Runtime.Imaging;");
            Emit(0, "using System.Windows;");
            Emit(0, "using System.Windows.Controls;");
            Emit(0, "using System.Windows.Controls.Primitives;");
            Emit(0, "using System.Windows.Documents;");
            Emit(0, "using System.Windows.Navigation;");
            Emit(0, "using System.Windows.Media;");
            Emit(0, "using System.Windows.Media.Imaging;");
        }
        Emit(0, "");
        Emit(0, "namespace EplGen");
        Emit(0, "{");
        Push();
        Emit(0, $"{(libraryMode ? "public" : "internal")} static {(requiresUnsafe ? "unsafe " : string.Empty)}class Program");
        Emit(0, "{");
        Push();
        if (_formMode)
        {
            Emit(0, "private static readonly Dictionary<string, FrameworkElement> EplControls = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, Window> EplForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly Dictionary<string, Func<Window>> EplFormFactories = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplClosedForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly Dictionary<string, CipTagComponent> EplCipClients = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly Dictionary<string, OpcUaClientComponent> EplOpcUaClients = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly Dictionary<string, IDisposable> EplTcpComponents = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, SerialPortComponent> EplSerialPorts = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, CanBusComponent> EplCanBuses = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, ModbusComponent> EplModbusComponents = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, MqttComponent> EplMqttComponents = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, OpenCvComponent> EplOpenCvComponents = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, global::EplStudio.Runtime.Imaging.CameraCaptureComponent> EplCameraCaptureComponents = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, TimerComponent> EplTimers = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, FileWatcherComponent> EplFileWatchers = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, FileManagerComponent> EplFileManagers = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly Dictionary<string, global::EplStudio.Runtime.Database.DatabaseConnectionProfile> EplDatabaseConnections = new(StringComparer.Ordinal);");
            Emit(0, "private static readonly global::EplStudio.Runtime.DesktopAutomation EplDesktopAutomation = new();");
            Emit(0, "private static readonly HashSet<string> EplCloseToTrayForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly Dictionary<string, string> EplCloseConfirmationMessages = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplCloseBehaviorHookedForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplRememberedForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplRememberFormHooks = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplDraggableForms = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplDragHooks = new(StringComparer.OrdinalIgnoreCase);");
            Emit(0, "private static readonly HashSet<string> EplReportedRuntimeIssues = new(StringComparer.Ordinal);");

            Emit(0, "private static System.Threading.Mutex? EplSingleInstanceMutex;");
            string mainFormIconPath = orderedForms.First(form => form.Name.Equals(resolvedMainFormName, StringComparison.OrdinalIgnoreCase)).IconPath;
            if (string.IsNullOrWhiteSpace(mainFormIconPath)) mainFormIconPath = Path.Combine("resources", "Icons", "EplStudio.ico");
            Emit(0, $"private static readonly string EplApplicationIconPath = Path.GetFullPath(Path.IsPathRooted({Literal(mainFormIconPath)}) ? {Literal(mainFormIconPath)} : Path.Combine(AppContext.BaseDirectory, {Literal(mainFormIconPath)}));");
            Emit(0, "private static System.Windows.Forms.NotifyIcon? EplTrayIcon;");
            Emit(0, "private static System.Windows.Forms.ContextMenuStrip? EplTrayMenu;");
            Emit(0, "private static Window? EplTrayWindow;");
            Emit(0, "private static System.Drawing.Icon? EplTrayOwnedIcon;");
            Emit(0, "private static bool EplExitRequested;");
            Emit(0, "");
        }
        foreach ((string valueField, string initializedField) in _staticVariableFields.Values)
        {
            Emit(0, $"internal static dynamic? {valueField};");
            Emit(0, $"internal static bool {initializedField};");
        }
        if (_staticVariableFields.Count > 0) Emit(0, "");
        FuncDeclNode[] startupFunctions = program.Funcs.Where(function => function.Name == "启动").ToArray();
        if (startupFunctions.Length > 1)
            throw new InvalidOperationException("程序只能声明一个‘启动’入口子程序。");
        FuncDeclNode? startupFunction = startupFunctions.SingleOrDefault();
        if (startupFunction is not null &&
            (startupFunction.ReturnType != "整数" || startupFunction.Params.Count != 1 ||
             startupFunction.ParameterTypes is null || startupFunction.ParameterTypes.Count != 1 ||
             startupFunction.ParameterTypes[0] != "文本[]"))
            throw new InvalidOperationException("启动入口必须声明为‘公开 静态 整数 启动(文本[] 参数)’。");
        if (!libraryMode)
        {
            // 注意：[STAThread] 必须紧贴 Main，否则 WPF 主线程变成 MTA 而崩溃。
            if (_formMode) Emit(0, "[STAThread]");
            Emit(0, startupFunction is null ? "private static void Main()" : "private static int Main(string[] args)");
            Emit(0, "{");
            Push();
            if (_formMode)
            {
                Emit(0, "AppDomain.CurrentDomain.UnhandledException += (_, e) =>");
                Emit(0, "{");
                Push();
                Emit(0, "if (e.ExceptionObject is Exception exception)");
                Emit(0, "{");
                Push();
                Emit(0, "string logPath = Epl_LogUnhandledException(exception);");
                Emit(0, "MessageBox.Show($\"程序发生致命异常：{exception.Message}\\n\\n详细信息日志（路径或写入状态）：{logPath}\", \"程序运行错误\", MessageBoxButton.OK, MessageBoxImage.Error);");
                Pop();
                Emit(0, "}");
                Pop();
                Emit(0, "};");
                Emit(0, "System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>");
                Emit(0, "{");
                Push();
                Emit(0, "Epl_LogUnhandledException(e.Exception);");
                Emit(0, "e.SetObserved();");
                Pop();
                Emit(0, "};");
            }
            if (_formMode)
            {
                Emit(0, "Epl_EnablePerMonitorDpi();");
                Emit(0, "var eplApplication = new Application();");
                Emit(0, "eplApplication.DispatcherUnhandledException += (_, e) =>");
                Emit(0, "{");
                Push();
                Emit(0, "string logPath = Epl_LogUnhandledException(e.Exception);");
                Emit(0, "if (e.Exception is InvalidOperationException && (e.Exception.Message.StartsWith(\"找不到控件：\", StringComparison.Ordinal) || e.Exception.Message.StartsWith(\"找不到选项卡控件：\", StringComparison.Ordinal) || e.Exception.Message.StartsWith(\"找不到媒体控件：\", StringComparison.Ordinal) || e.Exception.Message.StartsWith(\"找不到墨迹画布：\", StringComparison.Ordinal)))");
                Emit(0, "{");
                Push();
                Emit(0, "// 控件缺失属于可降级的界面问题：写日志后继续运行，避免一次排版/改名就关掉整个程序。");
                Emit(0, "System.Diagnostics.Debug.WriteLine($\"[EPL] {e.Exception.Message}；日志：{logPath}\");");
                Emit(0, "e.Handled = true;");
                Emit(0, "return;");
                Pop();
                Emit(0, "}");
                Emit(0, "MessageBox.Show($\"程序发生未处理异常：{e.Exception.Message}\\n\\n详细信息日志（路径或写入状态）：{logPath}\", \"程序运行错误\", MessageBoxButton.OK, MessageBoxImage.Error);");
                Emit(0, "e.Handled = true;");
                Emit(0, "eplApplication.Shutdown();");
                Pop();
                Emit(0, "};");
                for (int i = 0; i < orderedForms.Length; i++)
                {
                    Emit(0, $"EplFormFactories.Add({Literal(orderedForms[i].Name)}, Epl_CreateForm{i});");
                    Emit(0, $"EplForms.Add({Literal(orderedForms[i].Name)}, Epl_CreateForm{i}());");
                }
                Emit(0, $"eplApplication.MainWindow = EplForms[{Literal(resolvedMainFormName)}];");
                Emit(0, "eplApplication.ShutdownMode = ShutdownMode.OnMainWindowClose;");
                _currentFunctionScope = "global";
                PushLocalVariableScope();
                foreach (AstNode stmt in program.TopLevel)
                    EmitNode(stmt);
                PopLocalVariableScope();
                if (startupFunction is not null) Emit(startupFunction.Line, "int startupExitCode = Epl_启动(args);");
                Emit(0, $"eplApplication.Run(EplForms[{Literal(resolvedMainFormName)}]);");
                Emit(0, "foreach (CipTagComponent client in EplCipClients.Values.Distinct()) client.Dispose();");
                Emit(0, "foreach (OpcUaClientComponent client in EplOpcUaClients.Values.Distinct()) client.Dispose();");
                Emit(0, "foreach (SerialPortComponent serialPort in EplSerialPorts.Values.Distinct()) serialPort.Dispose();");
                Emit(0, "foreach (CanBusComponent canBus in EplCanBuses.Values.Distinct()) canBus.Dispose();");
                Emit(0, "foreach (ModbusComponent modbus in EplModbusComponents.Values.Distinct()) modbus.Dispose();");
                Emit(0, "foreach (MqttComponent mqtt in EplMqttComponents.Values.Distinct()) mqtt.Dispose();");
                Emit(0, "foreach (OpenCvComponent openCv in EplOpenCvComponents.Values.Distinct()) openCv.Dispose();");
                Emit(0, "foreach (global::EplStudio.Runtime.Imaging.CameraCaptureComponent camera in EplCameraCaptureComponents.Values.Distinct()) camera.Dispose();");
                if (startupFunction is not null) Emit(startupFunction.Line, "return startupExitCode;");
            }
            else
            {
                _currentFunctionScope = "global";
                PushLocalVariableScope();
                foreach (AstNode stmt in program.TopLevel)
                    EmitNode(stmt);
                PopLocalVariableScope();
                if (startupFunction is not null) Emit(startupFunction.Line, "return Epl_启动(args);");
            }
            Emit(0, "}");
            Pop();
        }
        if (_formMode)
        {
            for (int i = 0; i < orderedForms.Length; i++)
            {
                EmitCreateForm(orderedForms[i], i);
                Emit(0, "");
            }
            EmitButtonStyleHelper();
            Emit(0, "");
            EmitFormHelpers(resolvedMainFormName);
        }
        Emit(0, "");
        foreach (FuncDeclNode fn in program.Funcs)
        {
            string? previousSourcePath = _currentSourceFilePath;
            if (functionSourcePaths is not null && functionSourcePaths.TryGetValue(fn.Name, out string? sourcePath))
                _currentSourceFilePath = sourcePath;
            EmitNode(fn);
            Emit(0, "");
            _currentSourceFilePath = previousSourcePath;
        }
        Pop();
        Emit(0, "}");
        foreach (ClassDeclNode declaration in program.Classes ?? new List<ClassDeclNode>())
        {
            string declarationKind = declaration.IsStruct ? "struct" : "class";
            EmitTypeDeclaration(declaration.Name, declarationKind, typeSourcePaths, () => EmitClassDeclaration(declaration));
            Emit(0, "");
        }
        foreach (InterfaceDeclNode declaration in program.Interfaces ?? new List<InterfaceDeclNode>())
        {
            EmitTypeDeclaration(declaration.Name, "interface", typeSourcePaths, () => EmitInterfaceDeclaration(declaration));
            Emit(0, "");
        }
        foreach (EnumDeclNode declaration in program.Enums ?? new List<EnumDeclNode>())
        {
            EmitTypeDeclaration(declaration.Name, "enum", typeSourcePaths, () => EmitEnumDeclaration(declaration));
            Emit(0, "");
        }
        Pop();
        Emit(0, "}");

        return new TranspileResult(string.Join("\n", _lines), _map.ToArray(), _sourceFilePathMap.ToArray())
        {
            SourceColumnByGeneratedLine = _columnMap.ToArray(),
            RequiresUnsafe = requiresUnsafe,
        };
    }

    // ---------- 语句 ----------

    private void EmitDebugCheckpoint(AstNode node)
    {
        var visibleVariables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in _localVariableScopes.SelectMany(scope => scope).Where(name => !_pointerVariableNames.Contains(name)))
            visibleVariables[name] = name;

        foreach ((string key, (string valueField, _)) in _staticVariableFields)
        {
            int separator = key.IndexOf('\0');
            string scope = key[..separator];
            string name = key[(separator + 1)..];
            if ((scope == _currentFunctionScope || scope == "global") && !visibleVariables.ContainsKey(name))
                visibleVariables[name] = GetStaticFieldReference(valueField);
        }

        string snapshot = string.Join(", ", visibleVariables.Select(pair => $"[{Literal(pair.Key)}] = {pair.Value}"));
        Emit(node.Line, $"DebugRuntime.Checkpoint({node.Line}, {Literal(_currentSourceFilePath ?? string.Empty)}, {Literal(_currentFunctionScope)}, () => new Dictionary<string, object?> {{ {snapshot} }});");
    }

    private void EmitNode(AstNode node)
    {
        int previousSourceColumn = _currentSourceColumn;
        int previousSourceLine = _currentSourceLine;
        _currentSourceColumn = node.Col;
        _currentSourceLine = node.Line;
        try
        {
            EmitNodeCore(node);
        }
        catch (InvalidOperationException ex) when (ex is not TranspileException)
        {
            throw new TranspileException(ex.Message, _currentSourceFilePath, node.Line, node.Col, ex);
        }
        finally
        {
            _currentSourceColumn = previousSourceColumn;
            _currentSourceLine = previousSourceLine;
        }
    }

    private void EmitNodeCore(AstNode node)
    {
        if (_debugging && node is not (FuncDeclNode or BlockNode or VariableDeclarationGroupNode) && node.Line > 0)
            EmitDebugCheckpoint(node);

        switch (node)
        {
            case VarDeclNode v when v.IsStatic:
            {
                (string valueField, string initializedField) = GetStaticVariableFields(_currentFunctionScope, v.Name);
                Emit(v.Line, $"if (!{initializedField})");
                Emit(v.Line, "{");
                Push();
                Emit(v.Line, $"{valueField} = {Expr(v.Init)};");
                Emit(v.Line, $"{initializedField} = true;");
                Pop();
                Emit(v.Line, "}");
                break;
            }
            case VarDeclNode v:
                if (_localVariableScopes.Count > 0)
                    RegisterLocalVariable(v.Name, v.Line);
                Emit(v.Line, EmitVariableDeclaration(v));
                break;
            case VariableDeclarationGroupNode group:
                foreach (VarDeclNode declaration in group.Declarations)
                    EmitNode(declaration);
                break;
            case AssignNode a:
                Emit(a.Line, $"{GetVariableReference(a.Name)} {a.Operator} {Expr(a.Value)};");
                break;
            case PointerAssignNode pointerAssign:
                Emit(pointerAssign.Line, $"*{GetVariableReference(pointerAssign.PointerName)} {pointerAssign.Operator} {Expr(pointerAssign.Value)};");
                break;
            case FixedNode fixedStatement:
                PushLocalVariableScope();
                RegisterLocalVariable(fixedStatement.PointerName, fixedStatement.Line);
                Emit(fixedStatement.Line, $"fixed ({CSharpType(fixedStatement.TypeName)}* {fixedStatement.PointerName} = {fixedStatement.ArrayName})");
                EmitBlock(fixedStatement.Body);
                PopLocalVariableScope();
                break;
            case IndexAssignNode indexAssign:
                Emit(indexAssign.Line, $"{GetVariableReference(indexAssign.Name)}[{IndexArgument(indexAssign.Index)}] {indexAssign.Operator} {Expr(indexAssign.Value)};");
                break;
            case IncrementNode increment:
                Emit(increment.Line, $"{FormatIncrement(increment.Name, increment.Amount)};");
                break;
            case ForNode forLoop:
                EmitFor(forLoop);
                break;
            case ForeachNode foreachLoop:
                EmitForeach(foreachLoop);
                break;
            case DoWhileNode doWhile:
                EmitDoWhile(doWhile);
                break;
            case BreakNode breakStatement:
                Emit(breakStatement.Line, "break;");
                break;
            case ContinueNode continueStatement:
                Emit(continueStatement.Line, "continue;");
                break;
            case ThrowNode throwStatement:
                Emit(throwStatement.Line, throwStatement.Exception is null ? "throw;" : $"throw {Expr(throwStatement.Exception)};");
                break;
            case TryNode tryStatement:
                EmitTryStatement(tryStatement);
                break;
            case SwitchNode switchNode:
                EmitSwitch(switchNode);
                break;
            case MemberAssignNode memberAssign:
                if (_threadInstanceVariables.Contains(memberAssign.InstanceName))
                    Emit(memberAssign.Line, $"{memberAssign.InstanceName}.{NormalizeThreadMember(memberAssign.MemberName)} {memberAssign.Operator} {Expr(memberAssign.Value)};");
                else if (_classInstanceVariables.Contains(memberAssign.InstanceName) ||
                         _classInstanceVariables.Contains(memberAssign.InstanceName.Split('.')[0]))
                    Emit(memberAssign.Line, $"{memberAssign.InstanceName}.{memberAssign.MemberName} {memberAssign.Operator} {Expr(memberAssign.Value)};");
                else
                    Emit(memberAssign.Line, ControlPropertySet(memberAssign));
                break;
            case ExprStmtNode e:
                Emit(e.Line, $"{Expr(e.Expr)};");
                break;
            case ReturnNode r:
                Emit(r.Line, r.Value is null
                    ? DefaultReturnStatement(_currentFunctionReturnType)
                    : $"return {Expr(r.Value)};");
                break;
            case IfNode n:
                Emit(n.Line, $"if ({Expr(n.Cond)})");
                EmitBlock(n.Then);
                if (n.Else is not null)
                {
                    Emit(n.Else.Line, "else");
                    EmitBlock(n.Else);
                }
                break;
            case WhileNode w:
                Emit(w.Line, $"while ({Expr(w.Cond)})");
                EmitBlock(w.Body);
                break;
            case BlockNode b:
                EmitBlock(b);
                break;
            case FuncDeclNode f:
            {
                string previousScope = _currentFunctionScope;
                string previousReturnType = _currentFunctionReturnType;
                _currentFunctionScope = f.Name;
                _currentFunctionReturnType = f.ReturnType;
                string returnType = f.ReturnType == "动态" ? "dynamic" : CSharpType(f.ReturnType);
                string[] parameterTypes = f.ParameterTypes?.ToArray() ?? f.Params.Select(_ => "动态").ToArray();
                string parameters = string.Join(", ", f.Params.Select((parameter, index) =>
                    $"{(parameterTypes[index] == "动态" ? "dynamic" : CSharpType(parameterTypes[index]))} {parameter}"));
                Emit(f.Line, $"{CSharpStaticMemberVisibility(f.Visibility)} static {returnType} Epl_{f.Name}({parameters})");
                Emit(f.Body.Line, "{");
                Push();
                if (_debugging)
                {
                    Emit(f.Line, $"DebugRuntime.EnterFunction({Literal(f.Name)});");
                    Emit(f.Line, "try");
                    Emit(f.Body.Line, "{");
                    Push();
                }
                PushLocalVariableScope();
                foreach (string parameter in f.Params)
                    RegisterLocalVariable(parameter, f.Line);
                foreach (AstNode statement in f.Body.Statements)
                    EmitNode(statement);
                if (f.ReturnType != "void")
                    Emit(f.Body.Line, DefaultReturnStatement(f.ReturnType));
                PopLocalVariableScope();
                if (_debugging)
                {
                    Pop();
                    Emit(f.Body.Line, "}");
                    Emit(f.Line, "finally");
                    Emit(f.Body.Line, "{");
                    Push();
                    Emit(f.Line, "DebugRuntime.ExitFunction();");
                    Pop();
                    Emit(f.Body.Line, "}");
                }
                Pop();
                Emit(f.Body.Line, "}");
                _currentFunctionScope = previousScope;
                _currentFunctionReturnType = previousReturnType;
                break;
            }
            default:
                throw new InvalidOperationException($"未知语句节点 {node.GetType().Name}");
        }
    }

    private void PrepareStaticVariableFields(ProgramNode program)
    {
        int index = 0;
        AddStaticVariableFields("global", program.TopLevel, ref index);
        foreach (FuncDeclNode function in program.Funcs)
            AddStaticVariableFields(function.Name, function.Body.Statements, ref index);
    }

    private void AddStaticVariableFields(string scope, IEnumerable<AstNode> statements, ref int index)
    {
        foreach (VarDeclNode declaration in EnumerateVariableDeclarations(statements).Where(variable => variable.IsStatic))
        {
            string key = GetStaticVariableKey(scope, declaration.Name);
            if (_staticVariableFields.ContainsKey(key))
                throw new InvalidOperationException($"静态变量“{declaration.Name}”在作用域“{scope}”中重复声明。");
            _staticVariableFields.Add(key, ($"Epl_StaticValue{index}", $"Epl_StaticInitialized{index}"));
            index++;
        }
    }

    private static IEnumerable<VarDeclNode> EnumerateAllVariables(ProgramNode program) =>
        EnumerateVariableDeclarations(program.TopLevel)
            .Concat(program.Funcs.SelectMany(function => EnumerateVariableDeclarations(function.Body.Statements)))
            .Concat((program.Classes ?? new List<ClassDeclNode>()).SelectMany(declaration =>
                declaration.Members.OfType<VarDeclNode>().Concat(declaration.Members.OfType<ClassMethodNode>()
                    .SelectMany(method => EnumerateVariableDeclarations(method.Body.Statements)))));

    private static IEnumerable<FixedNode> EnumerateFixedStatements(IEnumerable<AstNode> statements)
    {
        foreach (AstNode statement in statements)
        {
            if (statement is FixedNode fixedStatement) yield return fixedStatement;
            IEnumerable<AstNode> nested = statement switch
            {
                BlockNode block => block.Statements,
                IfNode conditional => conditional.Else is null
                    ? conditional.Then.Statements
                    : conditional.Then.Statements.Concat(conditional.Else.Statements),
                WhileNode loop => loop.Body.Statements,
                DoWhileNode loop => loop.Body.Statements,
                ForNode loop => (loop.Initializer is null ? Enumerable.Empty<AstNode>() : new[] { loop.Initializer })
                    .Concat(loop.Body.Statements),
                ForeachNode loop => loop.Body.Statements,
                SwitchNode switchNode => switchNode.Cases.SelectMany(@case => @case.Body.Statements),
                FixedNode fixedNode => fixedNode.Body.Statements,
                TryNode tryStatement => tryStatement.Body.Statements
                    .Concat(tryStatement.Catches.SelectMany(clause => clause.Body.Statements))
                    .Concat(tryStatement.Finally?.Statements ?? Enumerable.Empty<AstNode>()),
                _ => Array.Empty<AstNode>(),
            };
            foreach (FixedNode nestedFixed in EnumerateFixedStatements(nested)) yield return nestedFixed;
        }
    }

    private static IEnumerable<VarDeclNode> EnumerateVariableDeclarations(IEnumerable<AstNode> statements)
    {
        foreach (AstNode statement in statements)
        {
            if (statement is VarDeclNode variable) yield return variable;
            if (statement is TryNode tryStatement)
            {
                foreach (CatchClauseNode clause in tryStatement.Catches.Where(clause => clause.VariableName is not null))
                    yield return new VarDeclNode(clause.VariableName!, new UninitializedNode(clause.Line, clause.Col),
                        clause.Line, clause.Col, TypeName: clause.TypeName);
            }
            if (statement is VariableDeclarationGroupNode group)
            {
                foreach (VarDeclNode declaration in group.Declarations) yield return declaration;
            }
            IEnumerable<AstNode> nested = statement switch
            {
                BlockNode block => block.Statements,
                IfNode conditional => conditional.Else is null
                    ? conditional.Then.Statements
                    : conditional.Then.Statements.Concat(conditional.Else.Statements),
                WhileNode loop => loop.Body.Statements,
                DoWhileNode loop => loop.Body.Statements,
                ForNode loop => (loop.Initializer is null ? Enumerable.Empty<AstNode>() : new[] { loop.Initializer })
                    .Concat(loop.Body.Statements),
                ForeachNode loop => loop.Body.Statements,
                SwitchNode switchNode => switchNode.Cases.SelectMany(@case => @case.Body.Statements),
                FixedNode fixedNode => fixedNode.Body.Statements,
                TryNode nestedTry => nestedTry.Body.Statements
                    .Concat(nestedTry.Catches.SelectMany(clause => clause.Body.Statements))
                    .Concat(nestedTry.Finally?.Statements ?? Enumerable.Empty<AstNode>()),
                _ => Array.Empty<AstNode>(),
            };
            foreach (VarDeclNode nestedVariable in EnumerateVariableDeclarations(nested)) yield return nestedVariable;
        }
    }

    private static string GetStaticVariableKey(string scope, string name) => $"{scope}\0{name}";

    private (string ValueField, string InitializedField) GetStaticVariableFields(string scope, string name) =>
        _staticVariableFields.TryGetValue(GetStaticVariableKey(scope, name), out var fields)
            ? fields
            : throw new InvalidOperationException($"找不到静态变量“{name}”的存储字段。");

    private void PushLocalVariableScope() => _localVariableScopes.Add(new HashSet<string>(StringComparer.Ordinal));

    private void PopLocalVariableScope() => _localVariableScopes.RemoveAt(_localVariableScopes.Count - 1);

    private void RegisterLocalVariable(string name, int line)
    {
        if (_localVariableScopes.Any(scope => scope.Contains(name)))
            throw new InvalidOperationException($"第 {line} 行局部变量“{name}”与当前或外层作用域中的局部变量/参数重名；C# 不允许此类局部变量遮蔽。");
        _localVariableScopes[^1].Add(name);
    }

    private string GetVariableReference(string name)
    {
        if (_localVariableScopes.Any(scope => scope.Contains(name)))
            return name;
        if (_staticVariableFields.TryGetValue(GetStaticVariableKey(_currentFunctionScope, name), out var localFields))
            return GetStaticFieldReference(localFields.ValueField);
        if (_staticVariableFields.TryGetValue(GetStaticVariableKey("global", name), out var globalFields))
        {
            if (_globalVariableSourcePaths is not null && _globalVariableSourcePaths.TryGetValue(name, out string? sourcePath))
                EnsureSourceImported(sourcePath, name, _currentSourceLine, _currentSourceColumn);
            return GetStaticFieldReference(globalFields.ValueField);
        }
        return name;
    }

    private string GetStaticFieldReference(string fieldName) =>
        _currentFunctionScope.EndsWith("__class", StringComparison.Ordinal) ? $"Program.{fieldName}" : fieldName;

    private void EmitBlock(BlockNode block)
    {
        Emit(block.Line, "{");
        Push();
        PushLocalVariableScope();
        foreach (AstNode stmt in block.Statements)
            EmitNode(stmt);
        PopLocalVariableScope();
        Pop();
        Emit(block.Line, "}");
    }

    private void EmitFor(ForNode loop)
    {
        PushLocalVariableScope();
        string initializer = loop.Initializer switch
        {
            VarDeclNode declaration => InlineVariableDeclaration(declaration, registerInScope: true),
            VariableDeclarationGroupNode group => InlineVariableDeclarationGroup(group, registerInScope: true),
            AssignNode assignment => $"{GetVariableReference(assignment.Name)} {assignment.Operator} {Expr(assignment.Value)}",
            IncrementNode increment => FormatIncrement(increment.Name, increment.Amount),
            null => string.Empty,
            _ => throw new InvalidOperationException("C循环初始化语句不受支持。"),
        };
        string iterator = loop.Iterator switch
        {
            AssignNode assignment => $"{GetVariableReference(assignment.Name)} {assignment.Operator} {Expr(assignment.Value)}",
            IncrementNode increment => FormatIncrement(increment.Name, increment.Amount),
            null => string.Empty,
            _ => throw new InvalidOperationException("C循环更新语句不受支持。"),
        };
        Emit(loop.Line, $"for ({initializer}; {Expr(loop.Condition)}; {iterator})");
        EmitBlock(loop.Body);
        PopLocalVariableScope();
    }

    private void EmitForeach(ForeachNode loop)
    {
        PushLocalVariableScope();
        RegisterLocalVariable(loop.Name, loop.Line);
        Emit(loop.Line, $"foreach ({CSharpType(loop.TypeName)} {loop.Name} in {Expr(loop.Collection)})");
        EmitBlock(loop.Body);
        PopLocalVariableScope();
    }

    private void EmitDoWhile(DoWhileNode loop)
    {
        Emit(loop.Line, "do");
        EmitBlock(loop.Body);
        Emit(loop.Line, $"while ({Expr(loop.Condition)});");
    }

    private void EmitTryStatement(TryNode node)
    {
        Emit(node.Line, "try");
        EmitBlock(node.Body);
        foreach (CatchClauseNode clause in node.Catches)
        {
            string catchDeclaration = clause.TypeName is null
                ? "catch"
                : $"catch ({CSharpType(clause.TypeName)} {clause.VariableName})";
            Emit(clause.Line, catchDeclaration);
            if (clause.VariableName is not null)
            {
                PushLocalVariableScope();
                RegisterLocalVariable(clause.VariableName, clause.Line);
                EmitBlock(clause.Body);
                PopLocalVariableScope();
            }
            else
            {
                EmitBlock(clause.Body);
            }
        }
        if (node.Finally is not null)
        {
            Emit(node.Finally.Line, "finally");
            EmitBlock(node.Finally);
        }
    }

    private void EmitSwitch(SwitchNode node)
    {
        Emit(node.Line, $"switch ({Expr(node.Value)})");
        Emit(node.Line, "{");
        Push();
        PushLocalVariableScope();
        foreach (SwitchCaseNode @case in node.Cases)
        {
            Emit(@case.Line, @case.Value is null ? "default:" : $"case {Expr(@case.Value)}:");
            Push();
            foreach (AstNode statement in @case.Body.Statements) EmitNode(statement);
            Emit(@case.Line, "break;");
            Pop();
        }
        PopLocalVariableScope();
        Pop();
        Emit(node.Line, "}");
    }

    private void EmitTypeDeclaration(string name, string kind, IReadOnlyDictionary<string, string>? sourcePaths, Action emit)
    {
        string? previousSourcePath = _currentSourceFilePath;
        if (sourcePaths is not null && sourcePaths.TryGetValue($"{kind}:{name}", out string? sourcePath))
            _currentSourceFilePath = sourcePath;
        emit();
        _currentSourceFilePath = previousSourcePath;
    }

    private void EmitClassDeclaration(ClassDeclNode declaration)
    {
        IEnumerable<string> baseTypes = (declaration.BaseType is null ? Enumerable.Empty<string>() : new[] { declaration.BaseType })
            .Concat(declaration.ImplementedInterfaces ?? new List<string>());
        string baseType = baseTypes.Any() ? $" : {string.Join(", ", baseTypes)}" : string.Empty;
        bool requiresUnsafe = declaration.Members.OfType<VarDeclNode>().Any(field => field.TypeName?.EndsWith('*') == true) ||
            declaration.Members.OfType<ClassMethodNode>().Any(method =>
                (method.ParameterTypes?.Any(type => type.EndsWith('*')) ?? false) ||
                EnumerateVariableDeclarations(method.Body.Statements).Any(variable => variable.TypeName?.EndsWith('*') == true) ||
                EnumerateFixedStatements(method.Body.Statements).Any());
        string declarationKind = declaration.IsStruct ? "struct" : "class";
        Emit(declaration.Line, $"{CSharpTopLevelVisibility(declaration.Visibility)} {(requiresUnsafe ? "unsafe " : string.Empty)}{declarationKind} {declaration.Name}{baseType}");
        Emit(declaration.Line, "{");
        Push();
        foreach (AstNode member in declaration.Members)
        {
            if (member is VarDeclNode field)
            {
                if (field.TypeName?.EndsWith('*') == true)
                    throw new InvalidOperationException($"类字段“{field.Name}”目前不能声明指针；指针变量必须是方法或入口中的局部变量。");
                Emit(field.Line, $"{CSharpVisibility(field.Visibility)} {(field.IsConst ? "const " : string.Empty)}{CSharpType(field.TypeName ?? "dynamic", field.IsArray)} {field.Name}{VariableInitializer(field)};");
            }
            else if (member is ClassMethodNode method)
                EmitClassMethod(method);
            else if (member is PropertyDeclNode property)
                EmitPropertyDeclaration(property);
        }
        Pop();
        Emit(declaration.Line, "}");
    }

    private void EmitPropertyDeclaration(PropertyDeclNode property)
    {
        string declarationName;
        if (property.IsIndexer)
        {
            string indexType = property.IndexTypeName ?? throw new InvalidOperationException("索引器缺少索引类型。");
            declarationName = $"this[{CSharpType(indexType)} {property.IndexName}]";
        }
        else
        {
            declarationName = property.Name;
        }
        string getter = property.HasGetter ? "get; " : string.Empty;
        string setter = property.HasSetter ? "set; " : string.Empty;
        Emit(property.Line, $"{CSharpVisibility(property.Visibility)} {CSharpType(property.TypeName)} {declarationName} {{ {getter}{setter}}}");
    }

    private void EmitClassMethod(ClassMethodNode method)
    {
        string previousScope = _currentFunctionScope;
        string previousReturnType = _currentFunctionReturnType;
        _currentFunctionScope = $"{method.Name}__class";
        _currentFunctionReturnType = method.ReturnType;
        string returnType = method.ReturnType == "动态" ? "dynamic" : CSharpType(method.ReturnType);
        string[] parameterTypes = method.ParameterTypes?.ToArray() ?? method.Params.Select(_ => "动态").ToArray();
        string parameters = string.Join(", ", method.Params.Select((parameter, index) =>
            $"{(parameterTypes[index] == "动态" ? "dynamic" : CSharpType(parameterTypes[index]))} {parameter}"));
        Emit(method.Line, $"{CSharpVisibility(method.Visibility)} {(method.IsStatic ? "static " : string.Empty)}{returnType} {method.Name}({parameters})");
        Emit(method.Body.Line, "{");
        Push();
        if (_debugging)
        {
            Emit(method.Line, $"DebugRuntime.EnterFunction({Literal(_currentFunctionScope)});");
            Emit(method.Line, "try");
            Emit(method.Body.Line, "{");
            Push();
        }
        PushLocalVariableScope();
        foreach (string parameter in method.Params) RegisterLocalVariable(parameter, method.Line);
        foreach (AstNode statement in method.Body.Statements) EmitNode(statement);
        if (method.ReturnType != "void")
            Emit(method.Body.Line, DefaultReturnStatement(method.ReturnType));
        PopLocalVariableScope();
        if (_debugging)
        {
            Pop();
            Emit(method.Body.Line, "}");
            Emit(method.Line, "finally");
            Emit(method.Body.Line, "{");
            Push();
            Emit(method.Line, "DebugRuntime.ExitFunction();");
            Pop();
            Emit(method.Body.Line, "}");
        }
        Pop();
        Emit(method.Body.Line, "}");
        _currentFunctionScope = previousScope;
        _currentFunctionReturnType = previousReturnType;
    }

    private static string DefaultReturnStatement(string returnType) => returnType switch
    {
        "动态" => "return null;",
        "void" => "return;",
        _ => "return default!;",
    };

    private void EmitInterfaceDeclaration(InterfaceDeclNode declaration)
    {
        Emit(declaration.Line, $"{CSharpTopLevelVisibility(declaration.Visibility)} interface {declaration.Name}");
        Emit(declaration.Line, "{");
        Push();
        foreach ((string name, string returnType, List<string> parameters) in declaration.Methods)
            Emit(declaration.Line, $"dynamic {name}({string.Join(", ", parameters.Select(parameter => $"dynamic {parameter}"))});");
        Pop();
        Emit(declaration.Line, "}");
    }

    private void EmitEnumDeclaration(EnumDeclNode declaration)
    {
        Emit(declaration.Line, $"{CSharpTopLevelVisibility(declaration.Visibility)} enum {declaration.Name}");
        Emit(declaration.Line, "{");
        Push();
        for (int i = 0; i < declaration.Members.Count; i++)
            Emit(declaration.Line, declaration.Members[i] + (i == declaration.Members.Count - 1 ? string.Empty : ","));
        Pop();
        Emit(declaration.Line, "}");
    }

    private string InlineVariableDeclaration(VarDeclNode declaration, bool registerInScope = false)
    {
        string initializer = VariableInitializer(declaration);
        if (registerInScope) RegisterLocalVariable(declaration.Name, declaration.Line);
        return $"{(declaration.IsConst ? "const " : string.Empty)}{(declaration.TypeName is null ? declaration.IsArray ? "dynamic[]" : "dynamic" : CSharpType(declaration.TypeName, declaration.IsArray))} {declaration.Name}{initializer}";
    }

    private string EmitVariableDeclaration(VarDeclNode declaration) =>
        $"{(declaration.IsConst ? "const " : string.Empty)}{(declaration.TypeName is null ? declaration.IsArray ? "dynamic[]" : "dynamic" : CSharpType(declaration.TypeName, declaration.IsArray))} {declaration.Name}{VariableInitializer(declaration)};";

    private string InlineVariableDeclarationGroup(VariableDeclarationGroupNode group, bool registerInScope = false)
    {
        VarDeclNode first = group.Declarations[0];
        string type = first.TypeName is null
            ? first.IsArray ? "dynamic[]" : "dynamic"
            : CSharpType(first.TypeName, first.IsArray);
        var declarators = new List<string>();
        foreach (VarDeclNode declaration in group.Declarations)
        {
            string initializer = VariableInitializer(declaration);
            if (registerInScope) RegisterLocalVariable(declaration.Name, declaration.Line);
            declarators.Add($"{declaration.Name}{initializer}");
        }
        return $"{(first.IsConst ? "const " : string.Empty)}{type} {string.Join(", ", declarators)}";
    }

    private string VariableInitializer(VarDeclNode declaration) => declaration.Init is UninitializedNode
        ? string.Empty
        : declaration.IsConst
            ? $" = {Expr(declaration.Init)}"
            : $" = {TypedInitializer(declaration)}";

    private string TypedInitializer(VarDeclNode declaration)
    {
        if (declaration.Init is UninitializedNode)
            throw new InvalidOperationException($"变量“{declaration.Name}”尚未初始化，不能读取初始化值。");
        if (declaration.Init is ArrayLiteralNode array && declaration.TypeName is not null)
            return $"new {CSharpType(declaration.TypeName, array: true)} {{ {string.Join(", ", array.Items.Select(item => TypedInitializerExpression(declaration.TypeName, Expr(item))))} }}";
        string expression = Expr(declaration.Init);
        return declaration.TypeName is null || declaration.IsArray || declaration.TypeName.EndsWith("[]", StringComparison.Ordinal)
            ? expression
            : TypedInitializerExpression(declaration.TypeName, expression);
    }

    private static string TypedInitializerExpression(string typeName, string expression) => CSharpType(typeName) switch
    {
        "int" => $"Convert.ToInt32({expression}, CultureInfo.InvariantCulture)",
        "double" => $"Convert.ToDouble({expression}, CultureInfo.InvariantCulture)",
        "bool" => $"Convert.ToBoolean({expression}, CultureInfo.InvariantCulture)",
        "string" => $"Convert.ToString({expression}, CultureInfo.CurrentCulture) ?? string.Empty",
        "byte" => $"Convert.ToByte({expression}, CultureInfo.InvariantCulture)",
        "char" => $"Convert.ToChar({expression}, CultureInfo.InvariantCulture)",
        "decimal" => $"Convert.ToDecimal({expression}, CultureInfo.InvariantCulture)",
        "float" => $"Convert.ToSingle({expression}, CultureInfo.InvariantCulture)",
        "long" => $"Convert.ToInt64({expression}, CultureInfo.InvariantCulture)",
        "sbyte" => $"Convert.ToSByte({expression}, CultureInfo.InvariantCulture)",
        "short" => $"Convert.ToInt16({expression}, CultureInfo.InvariantCulture)",
        "uint" => $"Convert.ToUInt32({expression}, CultureInfo.InvariantCulture)",
        "ulong" => $"Convert.ToUInt64({expression}, CultureInfo.InvariantCulture)",
        "ushort" => $"Convert.ToUInt16({expression}, CultureInfo.InvariantCulture)",
        _ => expression,
    };

    private static string CSharpType(string typeName, bool array = false)
    {
        bool hasArraySuffix = typeName.EndsWith("[]", StringComparison.Ordinal);
        string baseTypeName = hasArraySuffix ? typeName[..^2] : typeName;
        bool nullable = baseTypeName.EndsWith("?", StringComparison.Ordinal);
        if (nullable) baseTypeName = baseTypeName[..^1];
        int pointerDepth = 0;
        while (baseTypeName.EndsWith('*'))
        {
            pointerDepth++;
            baseTypeName = baseTypeName[..^1];
        }
        string type = baseTypeName switch
        {
            "整数" or "int" => "int",
            "动态" or "dynamic" => "dynamic",
            "小数" or "double" => "double",
            "逻辑" or "bool" => "bool",
            "文本" or "字符串" or "string" => "string",
            "字节" or "byte" => "byte",
            "字节集" => "byte[]",
            "字符" or "char" => "char",
            "十进制" or "decimal" => "decimal",
            "单精度小数" or "float" => "float",
            "有符号字节" or "sbyte" => "sbyte",
            "短整数" or "short" => "short",
            "长整数" or "long" => "long",
            "无符号整数" or "uint" => "uint",
            "无符号长整数" or "ulong" => "ulong",
            "无符号短整数" or "ushort" => "ushort",
            "对象" or "object" => "object",
            "线程" or "Thread" => "global::System.Threading.Thread",
            "日期时间" or "时间" or "DateTime" => "DateTime",
            "时间间隔" or "TimeSpan" => "TimeSpan",
            "带时区时间" or "时区时间" or "DateTimeOffset" => "DateTimeOffset",
            "异常" or "Exception" => "global::System.Exception",
            "IO异常" or "IOException" => "global::System.IO.IOException",
            "参数异常" or "ArgumentException" => "global::System.ArgumentException",
            _ => TranslateGenericType(baseTypeName),
        };
        if (pointerDepth > 0 && nullable)
            throw new InvalidOperationException("指针类型不能使用可空标记。");
        string pointerSuffix = new('*', pointerDepth);
        return type + (nullable ? "?" : string.Empty) + pointerSuffix + (array || hasArraySuffix ? "[]" : string.Empty);
    }

    private static string TranslateGenericType(string typeName)
    {
        int genericStart = typeName.IndexOf('<');
        if (genericStart < 0 || !typeName.EndsWith('>'))
            return typeName.Contains('.', StringComparison.Ordinal) ? "global::" + typeName : typeName;
        string name = typeName[..genericStart];
        string argumentsText = typeName[(genericStart + 1)..^1];
        var arguments = new List<string>();
        int depth = 0;
        int argumentStart = 0;
        for (int index = 0; index < argumentsText.Length; index++)
        {
            if (argumentsText[index] == '<') depth++;
            else if (argumentsText[index] == '>') depth--;
            else if (argumentsText[index] == ',' && depth == 0)
            {
                arguments.Add(argumentsText[argumentStart..index].Trim());
                argumentStart = index + 1;
            }
        }
        arguments.Add(argumentsText[argumentStart..].Trim());
        if (name is "可空" or "Nullable")
        {
            if (arguments.Count != 1) throw new InvalidOperationException("可空类型需要且只接受一个类型参数。");
            return CSharpType(arguments[0]) + "?";
        }
        string genericName = name.Contains('.', StringComparison.Ordinal)
            ? "global::" + name
            : name switch
            {
                "列表" => "List",
                "字典" => "Dictionary",
                "集合" => "HashSet",
                "队列" => "Queue",
                "堆栈" => "Stack",
                "排序集合" => "SortedSet",
                "排序列表" => "SortedList",
                _ => name,
            };
        string translatedArguments = string.Join(", ", arguments.Select(argument => CSharpType(argument)));
        return $"{genericName}<{translatedArguments}>";
    }

    private static void ValidatePointerTypes(IEnumerable<VarDeclNode> pointerVariables)
    {
        foreach (VarDeclNode variable in pointerVariables)
        {
            string baseType = variable.TypeName![..^1];
            ValidatePointerType(baseType, $"变量“{variable.Name}”");
            if (variable.IsArray)
                throw new InvalidOperationException($"指针变量“{variable.Name}”目前不能同时声明为数组。");
        }
    }

    private static void ValidatePointerType(string baseType, string context)
    {
        var supportedTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "bool", "byte", "char", "decimal", "double", "float", "int", "long", "sbyte", "short", "uint", "ulong", "ushort",
            "逻辑", "字节", "字符", "十进制", "小数", "单精度小数", "整数", "长整数", "有符号字节", "短整数", "无符号整数", "无符号长整数", "无符号短整数",
        };
        if (!supportedTypes.Contains(baseType))
            throw new InvalidOperationException($"{context}的指针元素类型“{baseType}”不受支持；指针仅支持 C# unmanaged 基元类型。");
    }

    private static string CSharpVisibility(string visibility) => visibility switch
    {
        "公开" => "public",
        "扩展" => "protected",
        _ => "private",
    };

    private static string CSharpStaticMemberVisibility(string visibility) => visibility == "公开" ? "public" : "private";

    private static string CSharpTopLevelVisibility(string visibility) => visibility == "公开" ? "public" : "internal";

    // ---------- 窗体生成 ----------

    private void EmitCreateForm(FormDefinition form, int formIndex)
    {
        string startupLocation = form.WindowStartupLocation switch
        {
            "CenterScreen" or "Manual" or "CenterOwner" => form.WindowStartupLocation,
            _ => throw new InvalidOperationException($"窗体“{form.Name}”的启动位置无效：{form.WindowStartupLocation}"),
        };
        string windowStyle = form.WindowStyle switch
        {
            "None" or "SingleBorderWindow" or "ThreeDBorderWindow" or "ToolWindow" => form.WindowStyle,
            _ => throw new InvalidOperationException($"窗体“{form.Name}”的边框样式无效：{form.WindowStyle}"),
        };
        string resizeMode = form.ResizeMode switch
        {
            "NoResize" or "CanMinimize" or "CanResize" or "CanResizeWithGrip" => form.ResizeMode,
            "" => form.Resizable ? "CanResize" : "NoResize",
            _ => throw new InvalidOperationException($"窗体“{form.Name}”的调整方式无效：{form.ResizeMode}"),
        };
        string windowState = form.WindowState switch
        {
            "Normal" or "Minimized" or "Maximized" => form.WindowState,
            _ => throw new InvalidOperationException($"窗体“{form.Name}”的启动状态无效：{form.WindowState}"),
        };
        Emit(0, $"private static Window Epl_CreateForm{formIndex}()");
        Emit(0, "{");
        Push();
        string maxWidth = form.MaxWidth > 0 ? Number(form.MaxWidth) : "double.PositiveInfinity";
        string maxHeight = form.MaxHeight > 0 ? Number(form.MaxHeight) : "double.PositiveInfinity";
        string manualPosition = startupLocation == "Manual" ? $", Left = {Number(form.Left)}, Top = {Number(form.Top)}" : "";
        Emit(0, $"var eplWindow = new Window {{ Title = {Literal(form.Title)}, Width = {Number(form.Width)}, Height = {Number(form.Height)}, MinWidth = {Number(form.MinWidth)}, MinHeight = {Number(form.MinHeight)}, MaxWidth = {maxWidth}, MaxHeight = {maxHeight}, Topmost = {form.Topmost.ToString().ToLowerInvariant()}, ShowInTaskbar = {form.ShowInTaskbar.ToString().ToLowerInvariant()}, WindowStartupLocation = WindowStartupLocation.{startupLocation}, WindowStyle = WindowStyle.{windowStyle}, ResizeMode = ResizeMode.{resizeMode}{manualPosition}, WindowState = WindowState.{windowState}, UseLayoutRounding = true, SnapsToDevicePixels = true, FontFamily = new FontFamily(\"Segoe UI\"), FontSize = 12, Foreground = (Brush)new BrushConverter().ConvertFromString({Literal(DesignerDefaults.FormForeground)})! }};");

        // 与 C# 设计器生成器共用同一套窗口尺寸策略属性：默认 Auto 按画布自适应，
        // 避免窗口外框等于画布尺寸导致画布永远比客户区大、无条件出现滚动条。
        string sizeToContent = form.SizeToContentMode switch
        {
            "Width" => "SizeToContent.Width",
            "Height" => "SizeToContent.Height",
            "Manual" => "SizeToContent.Manual",
            _ => "SizeToContent.WidthAndHeight",
        };
        if (windowState == "Normal" && form.SizeToContentMode != "Manual")
        {
            Emit(0, $"eplWindow.SizeToContent = {sizeToContent};");
            Emit(0, "eplWindow.ContentRendered += (_, _) => eplWindow.SizeToContent = SizeToContent.Manual;");
        }
        else
        {
            Emit(0, "eplWindow.SizeToContent = SizeToContent.Manual;");
        }
        if (!string.IsNullOrWhiteSpace(form.IconPath))
            Emit(0, $"eplWindow.Icon = BitmapFrame.Create(new Uri(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, {Literal(form.IconPath)})), UriKind.Absolute));");
        EmitWindowEventBinding("Loaded", form.LoadedHandler);
        EmitWindowEventBinding("ContentRendered", form.ContentRenderedHandler);
        EmitWindowEventBinding("Activated", form.ActivatedHandler);
        EmitWindowEventBinding("Deactivated", form.DeactivatedHandler);
        EmitWindowEventBinding("PreviewMouseLeftButtonDown", form.ClickHandler);
        EmitWindowEventBinding("SizeChanged", form.SizeChangedHandler);
        EmitWindowEventBinding("LocationChanged", form.LocationChangedHandler);
        EmitWindowEventBinding("StateChanged", form.StateChangedHandler);
        EmitWindowEventBinding("Closing", form.ClosingHandler);
        EmitWindowEventBinding("Closed", form.ClosedHandler);
        Emit(0, $"eplWindow.Closed += (_, _) => Epl_FormClosed({Literal(form.Name)});");
        string hScrollBar = form.CanvasHorizontalScrollBarVisibility is "Visible" or "Hidden" or "Disabled"
            ? form.CanvasHorizontalScrollBarVisibility : "Auto";
        string vScrollBar = form.CanvasVerticalScrollBarVisibility is "Visible" or "Hidden" or "Disabled"
            ? form.CanvasVerticalScrollBarVisibility : "Auto";
        string scrollBars = $"HorizontalScrollBarVisibility = ScrollBarVisibility.{hScrollBar}, VerticalScrollBarVisibility = ScrollBarVisibility.{vScrollBar}";
        Emit(0, $"var eplCanvas = new Canvas {{ Width = {Number(form.Width)}, Height = {Number(form.Height)}, Background = (Brush)new BrushConverter().ConvertFromString({Literal(form.Background)})! }};");
        Emit(0, "if (SystemParameters.WorkArea.Width < eplCanvas.Width + 48 || SystemParameters.WorkArea.Height < eplCanvas.Height + 80)");
        Emit(0, "{");
        Push();
        Emit(0, "eplWindow.SizeToContent = SizeToContent.Manual;");
        Emit(0, "eplWindow.MinWidth = Math.Min(eplWindow.MinWidth, Math.Max(320, SystemParameters.WorkArea.Width - 48));");
        Emit(0, "eplWindow.MinHeight = Math.Min(eplWindow.MinHeight, Math.Max(240, SystemParameters.WorkArea.Height - 80));");
        Emit(0, "eplWindow.Width = Math.Min(eplCanvas.Width, Math.Max(320, SystemParameters.WorkArea.Width - 48));");
        Emit(0, "eplWindow.Height = Math.Min(eplCanvas.Height, Math.Max(240, SystemParameters.WorkArea.Height - 80));");
        Emit(0, $"eplWindow.Content = new ScrollViewer {{ Content = eplCanvas, {scrollBars}, CanContentScroll = false }};");
        Pop();
        Emit(0, "}");
        Emit(0, "else");
        Emit(0, "{");
        Push();
        Emit(0, $"eplWindow.Content = new ScrollViewer {{ Content = eplCanvas, {scrollBars}, CanContentScroll = false }};");
        Pop();
        Emit(0, "}");

        var orderedControls = form.Controls
            .OrderBy(control => GetControlNestingDepth(control, form.Controls))
            .ToList();
        for (int i = 0; i < orderedControls.Count; i++)
        {
            DesignerControlDefinition control = orderedControls[i];
            ValidateDesignerControlOptions(control);
            if (control.Type == "OpcUaClient")
            {
                string client = $"eplOpcUaClient{i}";
                Emit(0, $"var {client} = new OpcUaClientComponent {{ EndpointUrl = {Literal(control.OpcUaEndpointUrl)}, TimeoutMs = {control.TimeoutMs}, UseSecurity = {control.OpcUaUseSecurity.ToString().ToLowerInvariant()}, TrustServerCertificate = {control.OpcUaTrustServerCertificate.ToString().ToLowerInvariant()}, AllowWrites = {control.AllowWrites.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplOpcUaClients[{Literal(form.Name + "." + control.Name)}] = {client};");
                Emit(0, $"if (!EplOpcUaClients.ContainsKey({Literal(control.Name)})) EplOpcUaClients.Add({Literal(control.Name)}, {client});");
                continue;
            }
            if (control.Type == "CipCommunication")
            {
                string client = $"eplCipClient{i}";
                Emit(0, $"var {client} = new CipTagComponent {{ RemoteAddress = {Literal(control.RemoteAddress)}, Port = {control.Port}, TimeoutMs = {control.TimeoutMs}, BoolAsInt = {control.BoolAsInt.ToString().ToLowerInvariant()}, AllowWrites = {control.AllowWrites.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplCipClients[{Literal(form.Name + "." + control.Name)}] = {client};");
                Emit(0, $"if (!EplCipClients.ContainsKey({Literal(control.Name)})) EplCipClients.Add({Literal(control.Name)}, {client});");
                continue;
            }
            if (control.Type == "WebSocketClient")
            {
                string webSocket = $"eplWebSocketClient{i}";
                Emit(0, $"var {webSocket} = new WebSocketClientComponent {{ Url = {Literal(control.WebSocketUrl)}, TimeoutMs = {control.WebSocketTimeoutMs} }};");
                Emit(0, $"EplTcpComponents[{Literal(form.Name + "." + control.Name)}] = {webSocket};");
                Emit(0, $"if (!EplTcpComponents.ContainsKey({Literal(control.Name)})) EplTcpComponents.Add({Literal(control.Name)}, {webSocket});");
                continue;
            }
            if (control.Type == "WebSocketServer")
            {
                string webSocket = $"eplWebSocketServer{i}";
                Emit(0, $"var {webSocket} = new WebSocketServerComponent {{ BindAddress = {Literal(control.WebSocketServerBindAddress)}, Port = {control.WebSocketServerPort}, TimeoutMs = {control.WebSocketServerTimeoutMs} }};");
                Emit(0, $"EplTcpComponents[{Literal(form.Name + "." + control.Name)}] = {webSocket};");
                Emit(0, $"if (!EplTcpComponents.ContainsKey({Literal(control.Name)})) EplTcpComponents.Add({Literal(control.Name)}, {webSocket});");
                continue;
            }
            if (control.Type == "OmronFinsUdp")
            {
                string component = $"eplOmronFinsUdp{i}";
                Emit(0, $"var {component} = new OmronFinsUdpComponent {{ RemoteAddress = {Literal(control.OmronFinsRemoteAddress)}, RemotePort = {control.OmronFinsPort}, TimeoutMs = {control.OmronFinsTimeoutMs}, DestinationNode = {control.OmronFinsDestinationNode}, SourceNode = {control.OmronFinsSourceNode}, ServiceId = {control.OmronFinsServiceId}, AllowWrites = {control.OmronFinsAllowWrites.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplTcpComponents[{Literal(form.Name + "." + control.Name)}] = {component};");
                Emit(0, $"if (!EplTcpComponents.ContainsKey({Literal(control.Name)})) EplTcpComponents.Add({Literal(control.Name)}, {component});");
                continue;
            }
            if (control.Type == "OmronFinsTcp")
            {
                string component = $"eplOmronFinsTcp{i}";
                Emit(0, $"var {component} = new OmronFinsTcpComponent {{ RemoteAddress = {Literal(control.OmronFinsRemoteAddress)}, RemotePort = {control.OmronFinsPort}, TimeoutMs = {control.OmronFinsTimeoutMs}, DestinationNode = {control.OmronFinsDestinationNode}, SourceNode = {control.OmronFinsSourceNode}, ServiceId = {control.OmronFinsServiceId}, AllowWrites = {control.OmronFinsAllowWrites.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplTcpComponents[{Literal(form.Name + "." + control.Name)}] = {component};");
                Emit(0, $"if (!EplTcpComponents.ContainsKey({Literal(control.Name)})) EplTcpComponents.Add({Literal(control.Name)}, {component});");
                continue;
            }
            if (control.Type is "TcpServer" or "TcpClient")
            {
                string tcpVariable = $"eplTcpComponent{i}";
                string expression = control.Type == "TcpServer"
                    ? $"new TcpServerComponent {{ BindAddress = {Literal(control.RemoteAddress)}, Port = {control.Port}, TimeoutMs = {control.TimeoutMs} }}"
                    : $"new TcpClientComponent {{ RemoteAddress = {Literal(control.RemoteAddress)}, Port = {control.Port}, TimeoutMs = {control.TimeoutMs} }}";
                Emit(0, $"var {tcpVariable} = {expression};");
                Emit(0, $"EplTcpComponents[{Literal(form.Name + "." + control.Name)}] = {tcpVariable};");
                Emit(0, $"if (!EplTcpComponents.ContainsKey({Literal(control.Name)})) EplTcpComponents.Add({Literal(control.Name)}, {tcpVariable});");
                continue;
            }
            if (control.Type == "SerialPort")
            {
                string serialPort = $"eplSerialPort{i}";
                Emit(0, $"var {serialPort} = new SerialPortComponent {{ PortName = {Literal(control.SerialPortName)}, BaudRate = {control.SerialBaudRate}, DataBits = {control.SerialDataBits}, Parity = {Literal(control.SerialParity)}, StopBits = {Literal(control.SerialStopBits)}, Handshake = {Literal(control.SerialHandshake)}, ReadTimeoutMs = {control.SerialReadTimeoutMs}, WriteTimeoutMs = {control.SerialWriteTimeoutMs}, NewLine = {Literal(control.SerialNewLine)}, EncodingName = {Literal(control.SerialEncodingName)}, DtrEnable = {control.SerialDtrEnable.ToString().ToLowerInvariant()}, RtsEnable = {control.SerialRtsEnable.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplSerialPorts[{Literal(form.Name + "." + control.Name)}] = {serialPort};");
                Emit(0, $"if (!EplSerialPorts.ContainsKey({Literal(control.Name)})) EplSerialPorts.Add({Literal(control.Name)}, {serialPort});");
                if (!string.IsNullOrWhiteSpace(control.SerialReceivedHandler))
                {
                    Emit(0, $"{serialPort}.DataReceived += (_, _) =>");
                    Emit(0, "{");
                    Push();
                    Emit(0, "if (eplWindow.Dispatcher.HasShutdownStarted || eplWindow.Dispatcher.HasShutdownFinished) return;");
                    Emit(0, $"eplWindow.Dispatcher.BeginInvoke(new Action(() => Epl_{control.SerialReceivedHandler}()));");
                    Pop();
                    Emit(0, "};");
                }
                continue;
            }
            if (control.Type == "CanBus")
            {
                string canBus = $"eplCanBus{i}";
                Emit(0, $"var {canBus} = new CanBusComponent {{ Channel = {Literal(control.CanBusChannel)}, BitrateKbps = {control.CanBusBitrateKbps}, ReadTimeoutMs = {control.CanBusReadTimeoutMs}, AllowTransmit = {control.CanBusAllowTransmit.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplCanBuses[{Literal(form.Name + "." + control.Name)}] = {canBus};");
                Emit(0, $"if (!EplCanBuses.ContainsKey({Literal(control.Name)})) EplCanBuses.Add({Literal(control.Name)}, {canBus});");
                continue;
            }
            if (control.Type == "Modbus")
            {
                string modbus = $"eplModbus{i}";
                Emit(0, $"var {modbus} = new ModbusComponent {{ ConnectionMode = {Literal(control.ModbusConnectionMode)}, TransportType = {Literal(control.ModbusTransportType)}, RemoteAddress = {Literal(control.ModbusRemoteAddress)}, Port = {control.ModbusPort}, TimeoutMs = {control.ModbusTimeoutMs}, UnitId = {control.ModbusUnitId}, SerialPortName = {Literal(control.ModbusSerialPortName)}, BaudRate = {control.ModbusBaudRate}, DataBits = {control.ModbusDataBits}, Parity = {Literal(control.ModbusParity)}, StopBits = {Literal(control.ModbusStopBits)}, AllowWrites = {control.ModbusAllowWrites.ToString().ToLowerInvariant()} }};");
                Emit(0, $"EplModbusComponents[{Literal(form.Name + "." + control.Name)}] = {modbus};");
                Emit(0, $"if (!EplModbusComponents.ContainsKey({Literal(control.Name)})) EplModbusComponents.Add({Literal(control.Name)}, {modbus});");
                continue;
            }
            if (control.Type == "Mqtt")
            {
                string mqtt = $"eplMqtt{i}";
                Emit(0, $"var {mqtt} = new MqttComponent {{ Role = {Literal(control.MqttRole)}, Host = {Literal(control.MqttHost)}, Port = {control.MqttPort}, TimeoutMs = {control.MqttTimeoutMs}, ClientId = {Literal(control.MqttClientId)}, RpcTopicPrefix = {Literal(control.MqttRpcTopicPrefix)} }};");
                Emit(0, $"EplMqttComponents[{Literal(form.Name + "." + control.Name)}] = {mqtt};");
                Emit(0, $"if (!EplMqttComponents.ContainsKey({Literal(control.Name)})) EplMqttComponents.Add({Literal(control.Name)}, {mqtt});");
                if (!string.IsNullOrWhiteSpace(control.MqttMessageReceivedHandler))
                {
                    Emit(0, $"{mqtt}.MessageReceived += (_, _) => Epl_{control.MqttMessageReceivedHandler}();");
                }
                continue;
            }
            if (control.Type == "OpenCV")
            {
                string openCv = $"eplOpenCv{i}";
                Emit(0, $"var {openCv} = new OpenCvComponent();");
                Emit(0, $"EplOpenCvComponents[{Literal(form.Name + "." + control.Name)}] = {openCv};");
                Emit(0, $"if (!EplOpenCvComponents.ContainsKey({Literal(control.Name)})) EplOpenCvComponents.Add({Literal(control.Name)}, {openCv});");
                continue;
            }
            if (control.Type == "CameraCapture")
            {
                string camera = $"eplCameraCapture{i}";
                Emit(0, $"var {camera} = new global::EplStudio.Runtime.Imaging.CameraCaptureComponent();");
                Emit(0, $"EplCameraCaptureComponents[{Literal(form.Name + "." + control.Name)}] = {camera};");
                Emit(0, $"if (!EplCameraCaptureComponents.ContainsKey({Literal(control.Name)})) EplCameraCaptureComponents.Add({Literal(control.Name)}, {camera});");
                continue;
            }
            if (control.Type == "FileWatcher")
            {
                string watcherVariable = $"eplFileWatcher{i}";
                string directoryPath = Literal(control.DirectoryPath);
                Emit(0, $"var {watcherVariable} = new FileWatcherComponent(Path.GetFullPath(Path.IsPathRooted({directoryPath}) ? {directoryPath} : Path.Combine(AppContext.BaseDirectory, {directoryPath})), {Literal(control.WatcherFilter)}, {control.IncludeSubdirectories.ToString().ToLowerInvariant()});");
                Emit(0, $"EplFileWatchers[{Literal(form.Name + "." + control.Name)}] = {watcherVariable};");
                Emit(0, $"if (!EplFileWatchers.ContainsKey({Literal(control.Name)})) EplFileWatchers.Add({Literal(control.Name)}, {watcherVariable});");
                if (!string.IsNullOrWhiteSpace(control.ChangedHandler))
                {
                    Emit(0, $"{watcherVariable}.Changed += (_, _) =>");
                    Emit(0, "{");
                    Push();
                    Emit(0, "if (eplWindow.Dispatcher.HasShutdownStarted || eplWindow.Dispatcher.HasShutdownFinished) return;");
                    Emit(0, $"eplWindow.Dispatcher.BeginInvoke(new Action(() => Epl_{control.ChangedHandler}()));");
                    Pop();
                    Emit(0, "};");
                }
                continue;
            }
            if (control.Type == "FileManager")
            {
                string managerVariable = $"eplFileManager{i}";
                string rootDirectory = Literal(control.FileManagerRootDirectory);
                Emit(0, $"var {managerVariable} = new FileManagerComponent(Path.IsPathRooted({rootDirectory}) ? {rootDirectory} : Path.Combine(AppContext.BaseDirectory, {rootDirectory}));");
                Emit(0, $"EplFileManagers[{Literal(form.Name + "." + control.Name)}] = {managerVariable};");
                Emit(0, $"if (!EplFileManagers.ContainsKey({Literal(control.Name)})) EplFileManagers.Add({Literal(control.Name)}, {managerVariable});");
                continue;
            }
            if (control.Type == "DatabaseConnection")
            {
                string profile = $"eplDatabaseConnection{i}";
                string secretPath = Literal(control.DatabaseSecretFilePath);
                string databaseName = Literal(control.DatabaseName);
                string databaseNameExpression = control.DatabaseProvider == "Access"
                    ? $"Path.GetFullPath(Path.IsPathRooted({databaseName}) ? {databaseName} : Path.Combine(AppContext.BaseDirectory, {databaseName}))"
                    : databaseName;
                Emit(0, $"var {profile} = new global::EplStudio.Runtime.Database.DatabaseConnectionProfile {{ Provider = {Literal(control.DatabaseProvider)}, Host = {Literal(control.DatabaseHost)}, Port = {control.DatabasePort}, DatabaseName = {databaseNameExpression}, UserName = {Literal(control.DatabaseUserName)}, SecretFilePath = Path.GetFullPath(Path.IsPathRooted({secretPath}) ? {secretPath} : Path.Combine(AppContext.BaseDirectory, {secretPath})), UseTls = {control.DatabaseUseTls.ToString().ToLowerInvariant()}, TimeoutMs = {control.DatabaseTimeoutMs} }};");
                Emit(0, $"EplDatabaseConnections[{Literal(form.Name + "." + control.Name)}] = {profile};");
                Emit(0, $"if (!EplDatabaseConnections.ContainsKey({Literal(control.Name)})) EplDatabaseConnections.Add({Literal(control.Name)}, {profile});");
                continue;
            }
            if (control.Type == "Timer")
            {
                string timerVariable = $"eplTimer{i}";
                Emit(0, $"var {timerVariable} = new TimerComponent({control.IntervalMs});");
                Emit(0, $"EplTimers[{Literal(form.Name + "." + control.Name)}] = {timerVariable};");
                Emit(0, $"if (!EplTimers.ContainsKey({Literal(control.Name)})) EplTimers.Add({Literal(control.Name)}, {timerVariable});");
                if (!string.IsNullOrWhiteSpace(control.TickHandler))
                {
                    string pendingTick = $"eplTimerTickPending{i}";
                    Emit(0, $"int {pendingTick} = 0;");
                    Emit(0, $"{timerVariable}.Tick += (_, _) =>");
                    Emit(0, "{");
                    Push();
                    Emit(0, $"if (System.Threading.Interlocked.Exchange(ref {pendingTick}, 1) != 0) return;");
                    Emit(0, $"if (eplWindow.Dispatcher.HasShutdownStarted || eplWindow.Dispatcher.HasShutdownFinished) {{ System.Threading.Volatile.Write(ref {pendingTick}, 0); return; }}");
                    Emit(0, "eplWindow.Dispatcher.BeginInvoke(new Action(() =>");
                    Emit(0, "{");
                    Push();
                    Emit(0, "try");
                    Emit(0, "{");
                    Push();
                    string formName = Literal(form.Name);
                    Emit(0, $"if (EplClosedForms.Contains({formName}) || !EplForms.TryGetValue({formName}, out Window? currentWindow) || !ReferenceEquals(currentWindow, eplWindow)) return;");
                    Emit(0, $"Epl_{control.TickHandler}();");
                    Pop();
                    Emit(0, "}");
                    Emit(0, "finally");
                    Emit(0, "{");
                    Push();
                    Emit(0, $"System.Threading.Volatile.Write(ref {pendingTick}, 0);");
                    Pop();
                    Emit(0, "}");
                    Pop();
                    Emit(0, "}));");
                    Pop();
                    Emit(0, "};");
                }
                continue;
            }
            string variable = $"eplControl{i}";
            Emit(0, $"var {variable} = {CreateControlExpression(control)};");
            Emit(0, $"{variable}.Width = {Number(control.Width)};");
            Emit(0, $"{variable}.Height = {Number(control.Height)};");
            bool textElement = control.Type is "Label" or "TextBlock";
            bool controlElement = control.Type is "Button" or "RepeatButton" or "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "CheckBox" or "RadioButton" or "ToggleButton" or "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView" or "TabControl" or "Slider" or "ScrollBar" or "ProgressBar" or "DatePicker" or "Calendar" or "GroupBox" or "Expander" or "Separator" or "Frame" or "Menu" or "ToolBar" or "StatusBar";
            bool panelElement = control.Type is "Grid" or "StackPanel" or "DockPanel" or "WrapPanel" or "UniformGrid" or "Canvas";
            if (textElement || controlElement)
            {
                Emit(0, $"{variable}.FontSize = {Number(control.FontSize)};");
                if (!string.IsNullOrWhiteSpace(control.FontFamily))
                    Emit(0, $"{variable}.FontFamily = new FontFamily({Literal(control.FontFamily)});");
                if (control.FontWeight is "SemiBold" or "Bold")
                    Emit(0, $"{variable}.FontWeight = FontWeights.{control.FontWeight};");
                if (control.FontStyle is "Italic" or "Oblique")
                    Emit(0, $"{variable}.FontStyle = FontStyles.{control.FontStyle};");
            }
            if (textElement || controlElement || panelElement || control.Type is "InkCanvas" or "Border")
            {
                if (!string.IsNullOrWhiteSpace(control.Foreground) && (textElement || controlElement))
                    Emit(0, $"{variable}.Foreground = (Brush)new BrushConverter().ConvertFromString({Literal(control.Foreground)})!;");
                if (!string.IsNullOrWhiteSpace(control.Background))
                    Emit(0, $"{variable}.Background = (Brush)new BrushConverter().ConvertFromString({Literal(control.Background)})!;");
            }
            if (control.Type is "Button" or "RepeatButton")
            {
                (string buttonBackground, string buttonForeground, string buttonBorder) = GetButtonPalette(control);
                Emit(0, $"{variable}.Foreground = (Brush)new BrushConverter().ConvertFromString({Literal(buttonForeground)})!;");
                Emit(0, $"{variable}.Background = (Brush)new BrushConverter().ConvertFromString({Literal(buttonBackground)})!;");
                Emit(0, $"{variable}.BorderBrush = (Brush)new BrushConverter().ConvertFromString({Literal(buttonBorder)})!;");
                Emit(0, $"{variable}.BorderThickness = new Thickness({Number(control.BorderThickness)});");
                Emit(0, $"{variable}.ClickMode = ClickMode.{control.ButtonClickMode};");
                Emit(0, $"{variable}.Margin = new Thickness(0);");
                if (control.Padding < 0)
                    Emit(0, $"{variable}.Padding = new Thickness(6, 2, 6, 2);");
                if (control.Type == "Button")
                {
                    Emit(0, $"{variable}.IsDefault = {control.ButtonIsDefault.ToString().ToLowerInvariant()};");
                    Emit(0, $"{variable}.IsCancel = {control.ButtonIsCancel.ToString().ToLowerInvariant()};");
                    if (!string.IsNullOrWhiteSpace(control.ButtonNormalImagePath) || !string.IsNullOrWhiteSpace(control.ButtonPressedImagePath))
                        Emit(0, $"Epl_ApplyButtonImages({variable}, {Literal(control.ButtonNormalImagePath)}, {Literal(control.ButtonPressedImagePath)});");
                }
                else
                {
                    Emit(0, $"{variable}.Delay = {control.RepeatButtonDelayMs};");
                    Emit(0, $"{variable}.Interval = {control.RepeatButtonIntervalMs};");
                }
            }
            if (control.Type == "Border")
            {
                Emit(0, $"{variable}.BorderThickness = new Thickness({Number(control.BorderThickness)});");
                if (!string.IsNullOrWhiteSpace(control.Foreground))
                    Emit(0, $"{variable}.BorderBrush = (Brush)new BrushConverter().ConvertFromString({Literal(control.Foreground)})!;");
            }
            if (IsShapeType(control.Type))
            {
                if (!string.IsNullOrWhiteSpace(control.Background))
                    Emit(0, $"{variable}.Fill = (Brush)new BrushConverter().ConvertFromString({Literal(control.Background)})!;");
                if (!string.IsNullOrWhiteSpace(control.Foreground))
                    Emit(0, $"{variable}.Stroke = (Brush)new BrushConverter().ConvertFromString({Literal(control.Foreground)})!;");
                Emit(0, $"{variable}.StrokeThickness = {Number(control.StrokeThickness)};");
            }
            if (control.Type == "TrendChart")
            {
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"SeriesName\", {Literal(control.TrendSeriesName)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"Unit\", {Literal(control.TrendUnit)});");
                foreach (DesignerTrendSeriesDefinition series in control.TrendAdditionalSeries ?? Enumerable.Empty<DesignerTrendSeriesDefinition>())
                {
                    Emit(0, $"((EplTrendChart){variable}).SetProperty(\"AddSeries\", new object?[] {{ {Literal(series.Name)}, {Literal(series.Color)}, {Literal(series.Unit)} }});");
                    Emit(0, $"((EplTrendChart){variable}).SetProperty(\"SetSeriesStyle\", new object?[] {{ {Literal(series.Name)}, {Literal(series.Color)}, {Literal(series.DashStyle)} }});");
                    if (!series.IsVisible)
                        Emit(0, $"((EplTrendChart){variable}).SetProperty(\"SetSeriesVisible\", new object?[] {{ {Literal(series.Name)}, false }});");
                }
                Emit(0, $"((EplTrendChart){variable}).SetRange({Number(control.Minimum)}, {Number(control.Maximum)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"TimeWindowSeconds\", {control.TrendTimeWindowSeconds});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ValueTickInterval\", {Number(control.TrendValueTickInterval)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"TimeTickIntervalSeconds\", {control.TrendTimeTickIntervalSeconds});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"LineColor\", {Literal(string.IsNullOrWhiteSpace(control.Foreground) ? "#FFDA5A36" : control.Foreground)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"SurfaceColor\", {Literal(string.IsNullOrWhiteSpace(control.Background) ? "#FFFFFFFF" : control.Background)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"StrokeThickness\", {Number(control.StrokeThickness)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"StrokeDashArray\", {Literal(control.TrendStrokeDashArray)});");
                if (!control.TrendPrimarySeriesVisible)
                    Emit(0, $"((EplTrendChart){variable}).SetProperty(\"SetSeriesVisible\", new object?[] {{ {Literal(control.TrendSeriesName)}, false }});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"GridColor\", {Literal(control.TrendGridColor)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"AxisColor\", {Literal(control.TrendAxisColor)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"PlotBackground\", {Literal(control.TrendPlotBackground)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"BorderColor\", {Literal(control.TrendBorderColor)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"XAxisMode\", {Literal(control.TrendXAxisMode)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"InteractionMode\", {Literal(control.TrendInteractionMode)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"TimeFormat\", {Literal(control.TrendTimeFormat)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ValueFormat\", {Literal(control.TrendValueFormat)});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"AutoScale\", {control.TrendAutoScale.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ShowLegend\", {control.TrendShowLegend.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"LegendToggleEnabled\", {control.TrendLegendToggleEnabled.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ShowEmptyHint\", {control.TrendShowEmptyHint.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ShowMarkers\", {control.TrendShowMarkers.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ShowCurrentValue\", {control.TrendShowCurrentValue.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"ZoomEnabled\", {control.TrendZoomEnabled.ToString().ToLowerInvariant()});");
                Emit(0, $"((EplTrendChart){variable}).SetProperty(\"MaximumSamples\", {control.TrendMaximumSamples});");
            }
            if (control.Type == "Image")
            {
                Emit(0, $"{variable}.StretchDirection = StretchDirection.{control.ImageStretchDirection};");
                Emit(0, $"RenderOptions.SetBitmapScalingMode({variable}, BitmapScalingMode.{control.ImageBitmapScalingMode});");
            }
            if (control.Type is "TextBox" or "MultilineTextBox")
            {
                Emit(0, $"{variable}.MaxLength = {control.InputMaxLength};");
                Emit(0, $"{variable}.CharacterCasing = CharacterCasing.{control.InputCharacterCasing};");
                if (control.Type == "MultilineTextBox")
                {
                    Emit(0, $"{variable}.AcceptsTab = {control.InputAcceptsTab.ToString().ToLowerInvariant()};");
                    Emit(0, $"{variable}.VerticalScrollBarVisibility = ScrollBarVisibility.{control.InputVerticalScrollBarVisibility};");
                    Emit(0, $"{variable}.HorizontalScrollBarVisibility = ScrollBarVisibility.{control.InputHorizontalScrollBarVisibility};");
                }
            }
            if (control.Type is "TextBox" or "MultilineTextBox" or "RichTextBox")
                Emit(0, $"SpellCheck.SetIsEnabled({variable}, {control.InputSpellCheckEnabled.ToString().ToLowerInvariant()});");
            else if (control.Type == "PasswordBox")
            {
                Emit(0, $"{variable}.MaxLength = {control.InputMaxLength};");
                Emit(0, $"{variable}.PasswordChar = {Literal(control.PasswordCharacter)}[0];");
            }
            if (control.Type is "Label" or "TextBlock" or "TextBox" or "MultilineTextBox" or "RichTextBox")
            {
                if (control.TextAlignment != "Default" && control.Type is not "RichTextBox")
                    Emit(0, $"{variable}.TextAlignment = TextAlignment.{control.TextAlignment};");
                if (control.TextWrapping != "Default" && control.Type is not "RichTextBox")
                    Emit(0, $"{variable}.TextWrapping = TextWrapping.{control.TextWrapping};");
                if (control.Type is "Label" or "TextBlock" && control.TextTrimming != "None")
                    Emit(0, $"{variable}.TextTrimming = TextTrimming.{control.TextTrimming};");
            }
            if (controlElement && control.Type is not ("Label" or "TextBlock"))
            {
                if (control.Padding >= 0)
                    Emit(0, $"{variable}.Padding = new Thickness({Number(control.Padding)});");
                if (control.HorizontalContentAlignment != "Default")
                    Emit(0, $"{variable}.HorizontalContentAlignment = HorizontalAlignment.{control.HorizontalContentAlignment};");
                if (control.VerticalContentAlignment != "Default")
                    Emit(0, $"{variable}.VerticalContentAlignment = VerticalAlignment.{control.VerticalContentAlignment};");
            }
            Emit(0, $"{variable}.Opacity = {Number(control.Opacity)};");
            Emit(0, $"System.Windows.Input.KeyboardNavigation.SetTabIndex({variable}, {control.TabIndex});");
            Emit(0, $"System.Windows.Input.KeyboardNavigation.SetIsTabStop({variable}, {control.IsTabStop.ToString().ToLowerInvariant()});");
            Emit(0, $"{variable}.IsEnabled = {control.IsEnabled.ToString().ToLowerInvariant()};");
            Emit(0, $"{variable}.Visibility = Visibility.{(control.IsVisible ? "Visible" : "Collapsed")};");
            if (!string.IsNullOrEmpty(control.ToolTip))
                Emit(0, $"{variable}.ToolTip = {Literal(control.ToolTip)};");
            if (string.IsNullOrWhiteSpace(control.ParentName))
            {
                Emit(0, $"Canvas.SetLeft({variable}, {Number(control.X)});");
                Emit(0, $"Canvas.SetTop({variable}, {Number(control.Y)});");
                Emit(0, $"eplCanvas.Children.Add({variable});");
            }
            else
            {
                int parentIndex = orderedControls.FindIndex(parent => string.Equals(parent.Name, control.ParentName, StringComparison.OrdinalIgnoreCase));
                if (parentIndex < 0)
                    throw new InvalidOperationException($"控件“{control.Name}”引用了不存在的父容器“{control.ParentName}”。");
                string parentVariable = $"eplControl{parentIndex}";
                Emit(0, $"Epl_MountNestedControl({parentVariable}, {variable}, {Literal(control.ParentName)}, {Number(control.X)}, {Number(control.Y)}, {control.ParentTabIndex}, {control.GridRow}, {control.GridColumn}, {control.GridRowSpan}, {control.GridColumnSpan}, Dock.{control.DockPanelDock});");
            }
            Emit(0, $"EplControls[{Literal(form.Name + "." + control.Name)}] = {variable};");
            Emit(0, $"if (!EplControls.ContainsKey({Literal(control.Name)})) EplControls.Add({Literal(control.Name)}, {variable});");
            if (!string.IsNullOrWhiteSpace(control.BindingSource))
                Emit(0, $"Epl_BindControl({Literal(control.Name)}, {Literal(control.BindingSource)}, {Literal(control.BindingProperty)}, {Literal(control.BindingMode)});");

            if (!string.IsNullOrWhiteSpace(control.ClickHandler))
            {
                string clickEvent = control.Type is "Button" or "RepeatButton" or "CheckBox" or "RadioButton" or "ToggleButton" ? "Click" : "MouseLeftButtonUp";
                Emit(0, $"{variable}.{clickEvent} += (_, _) => Epl_{control.ClickHandler}();");
            }
            if (!string.IsNullOrWhiteSpace(control.CustomEventName) && !string.IsNullOrWhiteSpace(control.CustomEventHandler))
            {
                string customEventName = control.CustomEventName switch
                {
                    "GotFocus" or "LostFocus" or "MouseEnter" or "MouseLeave" or
                    "MouseLeftButtonDown" or "MouseLeftButtonUp" or "KeyDown" or
                    "SizeChanged" or "IsVisibleChanged" or "ValueChanged" => control.CustomEventName,
                    _ => throw new InvalidOperationException($"控件“{control.Name}”使用了不支持的通用事件“{control.CustomEventName}”。"),
                };
                Emit(0, $"{variable}.{customEventName} += (_, _) => Epl_{control.CustomEventHandler}();");
            }
            if (!string.IsNullOrWhiteSpace(control.TextChangedHandler))
            {
                if (control.Type == "ComboBox")
                {
                    if (control.IsEditable)
                        Emit(0, $"{variable}.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => Epl_{control.TextChangedHandler}()));");
                }
                else
                {
                    string textChangedEvent = control.Type == "PasswordBox" ? "PasswordChanged" : "TextChanged";
                    Emit(0, $"{variable}.{textChangedEvent} += (_, _) => Epl_{control.TextChangedHandler}();");
                }
            }
            if (!string.IsNullOrWhiteSpace(control.SelectionChangedHandler))
            {
                string eventName = control.Type switch
                {
                    "TreeView" => "SelectedItemChanged",
                    "DatePicker" => "SelectedDateChanged",
                    "Calendar" => "SelectedDatesChanged",
                    _ => "SelectionChanged",
                };
                Emit(0, $"{variable}.{eventName} += (_, _) => Epl_{control.SelectionChangedHandler}();");
            }
        }

        Emit(0, "return eplWindow;");
        Pop();
        Emit(0, "}");
    }

    private static int GetControlNestingDepth(DesignerControlDefinition control, IReadOnlyList<DesignerControlDefinition> controls)
    {
        int depth = 0;
        string? parentName = control.ParentName;
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (!string.IsNullOrWhiteSpace(parentName))
        {
            if (!visited.Add(parentName))
                throw new InvalidOperationException($"控件“{control.Name}”存在循环父子关系。");
            DesignerControlDefinition? parent = controls.FirstOrDefault(item =>
                item.Name.Equals(parentName, StringComparison.OrdinalIgnoreCase));
            if (parent is null)
                throw new InvalidOperationException($"控件“{control.Name}”引用了不存在的父容器“{parentName}”。");
            if (!IsContainerControl(parent.Type))
                throw new InvalidOperationException($"控件“{parent.Name}”不是容器，不能嵌套控件。");
            depth++;
            parentName = parent.ParentName;
        }
        return depth;
    }

    private static bool IsContainerControl(string type) => type is
        "GroupBox" or "Expander" or "Border" or "Grid" or "StackPanel" or "DockPanel" or
        "WrapPanel" or "UniformGrid" or "Canvas" or "Viewbox" or "ScrollViewer" or "Frame" or "TabControl";

    private static void ValidateDesignerControlOptions(DesignerControlDefinition control)
    {
        static bool IsOneOf(string value, params string[] allowed) => allowed.Contains(value, StringComparer.Ordinal);

        if (control.Type == "TrendChart" && control.TrendAdditionalSeries is { } additionalSeries &&
            (additionalSeries.Count > 15 || additionalSeries.Any(series => series is null || string.IsNullOrWhiteSpace(series.Name) || series.Name.Length > 128 ||
                series.Unit is null || series.Unit.Length > 32 || string.IsNullOrWhiteSpace(series.Color) || series.DashStyle is not ("solid" or "dash" or "dot")) ||
             additionalSeries.Select(series => series.Name).Append(control.TrendSeriesName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != additionalSeries.Count + 1))
            throw new InvalidOperationException($"趋势图“{control.Name}”的额外曲线配置无效：最多 15 条，名称必须唯一，且线型只能是实线、虚线或点线。" );

        if (control.Type == "DatabaseTable" &&
            (string.IsNullOrWhiteSpace(control.DatabasePath) || string.IsNullOrWhiteSpace(control.DatabaseTable) || control.DatabaseMaxRows is < 1 or > 10000))
            throw new InvalidOperationException($"数据库表格控件“{control.Name}”需要有效的数据库路径、表名和行数限制。" );

        if (control.Type == "SerialPort" &&
            (string.IsNullOrWhiteSpace(control.SerialPortName) || control.SerialBaudRate is < 1 or > 4_000_000 ||
             control.SerialDataBits is < 5 or > 8 || control.SerialReadTimeoutMs is < 1 or > 120_000 ||
             control.SerialWriteTimeoutMs is < 1 or > 120_000 || string.IsNullOrEmpty(control.SerialNewLine) ||
             string.IsNullOrWhiteSpace(control.SerialEncodingName) ||
             !IsOneOf(control.SerialParity, "None", "Odd", "Even", "Mark", "Space") ||
             !IsOneOf(control.SerialStopBits, "One", "Two", "OnePointFive") ||
             !IsOneOf(control.SerialHandshake, "None", "XOnXOff", "RequestToSend", "RequestToSendXOnXOff") ||
             (control.SerialRtsEnable && control.SerialHandshake is ("RequestToSend" or "RequestToSendXOnXOff"))))
            throw new InvalidOperationException($"串口组件“{control.Name}”的端口、波特率、数据位、超时或串口格式配置无效。");

        if (control.Type == "CanBus" &&
            (string.IsNullOrWhiteSpace(control.CanBusChannel) ||
             !System.Text.RegularExpressions.Regex.IsMatch(control.CanBusChannel, @"^PCAN_(USBBUS[1-8]|PCIBUS[1-8]|ISABUS[1-4]|PCCBUS1|DNGBUS1|LANBUS([1-9]|[12][0-9]|3[0-2]))$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant) ||
             !new[] { 5, 10, 20, 50, 100, 125, 250, 500, 800, 1000 }.Contains(control.CanBusBitrateKbps) ||
             control.CanBusReadTimeoutMs is < 1 or > 120_000))
            throw new InvalidOperationException($"CAN 组件“{control.Name}”的 PCAN 通道、经典 CAN 波特率或接收超时配置无效。");

        if (control.Type == "Modbus" &&
            (control.ModbusConnectionMode is not ("Client" or "Server") ||
             control.ModbusTransportType is not ("TCP" or "UDP" or "RTU") ||
             string.IsNullOrWhiteSpace(control.ModbusRemoteAddress) ||
             control.ModbusPort is < 1 or > 65535 || control.ModbusTimeoutMs is < 1 or > 120_000 ||
             control.ModbusUnitId is < 1 or > 247 || string.IsNullOrWhiteSpace(control.ModbusSerialPortName) ||
             control.ModbusBaudRate is < 1 or > 4_000_000 || control.ModbusDataBits is < 5 or > 8 ||
             control.ModbusParity is not ("None" or "Odd" or "Even" or "Mark" or "Space") ||
             control.ModbusStopBits is not ("One" or "Two" or "OnePointFive")))
            throw new InvalidOperationException($"Modbus 组件“{control.Name}”的角色、传输方式、网络/串口参数或单元 ID 配置无效。");

        try
        {
            _ = DesignerGridTrackParser.Parse(control.GridRowDefinitions);
            _ = DesignerGridTrackParser.Parse(control.GridColumnDefinitions);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException($"控件“{control.Name}”的 Grid 行列定义无效。", exception);
        }
        if (control.Type == "TreeView" && control.TreeViewNodes is { Count: > 0 } treeNodes)
        {
            int nodeCount = 0;
            if (!ValidateTreeNodes(treeNodes, 1, ref nodeCount))
                throw new InvalidOperationException($"树视图“{control.Name}”的节点层级、数量或文本无效。");
        }
        if (control.Type == "DataGrid" && control.DataGridColumns is { Count: > 0 } columns)
        {
            if (columns.Count > 64 || control.DataGridRows is null || control.DataGridRows.Count > 5000 ||
                columns.Any(column => column is null || string.IsNullOrWhiteSpace(column.Header) || column.Header.Length > 64) ||
                columns.Select(column => column.Header.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != columns.Count ||
                control.DataGridRows.Any(row => row is null || row.Count != columns.Count || row.Any(cell => cell is null || cell.Length > 4096)))
                throw new InvalidOperationException($"DataGrid“{control.Name}”的列或数据行无效；每行单元格数必须与列数一致。");
        }
        else if (control.Type == "DataGrid" && control.DataGridRows is { Count: > 0 })
        {
            throw new InvalidOperationException($"DataGrid“{control.Name}”包含数据行但没有列定义。");
        }

        if (!IsOneOf(control.FontWeight, "Normal", "SemiBold", "Bold") ||
            !IsOneOf(control.FontStyle, "Normal", "Italic", "Oblique") ||
            !IsOneOf(control.TextAlignment, "Default", "Left", "Center", "Right", "Justify") ||
            !IsOneOf(control.TextTrimming, "None", "CharacterEllipsis", "WordEllipsis") ||
            !IsOneOf(control.TextWrapping, "Default", "NoWrap", "Wrap") ||
            !IsOneOf(control.InputCharacterCasing, "Normal", "Lower", "Upper") ||
            !IsOneOf(control.InputVerticalScrollBarVisibility, "Disabled", "Auto", "Hidden", "Visible") ||
            !IsOneOf(control.InputHorizontalScrollBarVisibility, "Disabled", "Auto", "Hidden", "Visible") ||
            control.InputMaxLength is < 0 or > 1_000_000 ||
            control.PasswordCharacter is null || control.PasswordCharacter.Length != 1 || char.IsControl(control.PasswordCharacter[0]) ||
            !IsOneOf(control.HorizontalContentAlignment, "Default", "Left", "Center", "Right", "Stretch") ||
            !IsOneOf(control.VerticalContentAlignment, "Default", "Top", "Center", "Bottom", "Stretch") ||
            !IsOneOf(control.SelectionMode, "Single", "Multiple", "Extended") ||
            !IsOneOf(control.ButtonClickMode, "Press", "Release", "Hover") ||
            !IsOneOf(control.ButtonVariant, "Default", "Primary", "Secondary", "Destructive", "Text") ||
            !IsOneOf(control.ButtonIconPlacement, "Left", "Right", "Top", "Bottom") ||
            !double.IsFinite(control.ButtonCornerRadius) || control.ButtonCornerRadius is < 0 or > 24 ||
            control.RepeatButtonDelayMs is < 0 or > 10000 || control.RepeatButtonIntervalMs is < 1 or > 10000 ||
            control.ButtonIconGlyph is null || control.ButtonIconGlyph.Length > 16 || control.ButtonIconGlyph.Any(char.IsControl) ||
            !IsOneOf(control.CalendarDisplayMode, "Month", "Year", "Decade") ||
            !IsOneOf(control.CalendarSelectionMode, "None", "SingleDate", "SingleRange", "MultipleRange") ||
            !IsOneOf(control.CalendarFirstDayOfWeek, "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday") ||
            !IsOneOf(control.ImageStretch, "None", "Fill", "Uniform", "UniformToFill") ||
            !IsOneOf(control.ImageStretchDirection, "Both", "UpOnly", "DownOnly") ||
            !IsOneOf(control.ImageBitmapScalingMode, "Unspecified", "LowQuality", "HighQuality", "NearestNeighbor", "Fant") ||
            !IsOneOf(control.LayoutOrientation, "Horizontal", "Vertical") ||
            !IsOneOf(control.RangeOrientation, "Horizontal", "Vertical") ||
            !IsOneOf(control.DockPanelDock, "Left", "Top", "Right", "Bottom") ||
            control.GridRow is < -1 or > 100 || control.GridColumn is < -1 or > 100 ||
            control.GridRowSpan is < 1 or > 100 || control.GridColumnSpan is < 1 or > 100 ||
            control.UniformGridRows is < 0 or > 100 || control.UniformGridColumns is < 0 or > 100 ||
            !double.IsFinite(control.Opacity) || control.Opacity is < 0 or > 1 ||
            !double.IsFinite(control.Padding) || control.Padding is < -1 or > 100 ||
            !double.IsFinite(control.BorderThickness) || control.BorderThickness is < 0 or > 20 ||
            !double.IsFinite(control.StrokeThickness) || control.StrokeThickness is < 0 or > 20 ||
            control.TabIndex is < 0 or > 10000 || control.SelectedIndex is < -1 or > 10000)
            throw new InvalidOperationException($"控件“{control.Name}”包含无效的属性值。");
    }

    private bool HasTrendChart => _designerControlTypes.Values.Any(types => types.Contains("TrendChart", StringComparer.Ordinal));

    private static bool IsShapeType(string type) => type is "Rectangle" or "Ellipse" or "Line" or "Polyline" or "Polygon" or "Path";

    private static string[] ParseShapePointValues(string value)
    {
        string[] points = value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (points.Length < 2)
            throw new InvalidOperationException("形状至少需要两个坐标点。");

        return points.Select(point =>
        {
            string[] coordinates = point.Split(',', StringSplitOptions.TrimEntries);
            if (coordinates.Length != 2 ||
                !double.TryParse(coordinates[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                !double.TryParse(coordinates[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                !double.IsFinite(x) || !double.IsFinite(y))
                throw new InvalidOperationException("形状坐标格式无效；请使用 x,y;x,y 的格式。");
            return $"{Number(x)},{Number(y)}";
        }).ToArray();
    }

    private static string CreatePointCollectionExpression(IEnumerable<string> points) =>
        $"new PointCollection {{ {string.Join(", ", points.Select(point =>
        {
            string[] coordinates = point.Split(',');
            return $"new Point({coordinates[0]}, {coordinates[1]})";
        }))} }}";

    private static string CreateTreeViewExpression(DesignerControlDefinition control, string fallbackItems)
    {
        if (control.TreeViewNodes is not { Count: > 0 } nodes)
            return $"new TreeView {{ ItemsSource = {fallbackItems} }}";
        string items = string.Join(", ", nodes.Select(CreateTreeViewItemExpression));
        return $"new TreeView {{ Items = {{ {items} }} }}";
    }

    private static string CreateTreeViewItemExpression(DesignerTreeNodeDefinition node)
    {
        string children = string.Join(", ", (node.Children ?? new List<DesignerTreeNodeDefinition>()).Select(CreateTreeViewItemExpression));
        return $"new TreeViewItem {{ Header = {Literal(node.Text)}, Items = {{ {children} }} }}";
    }

    private static bool ValidateTreeNodes(IEnumerable<DesignerTreeNodeDefinition> nodes, int depth, ref int count)
    {
        if (depth > 32) return false;
        foreach (DesignerTreeNodeDefinition node in nodes)
        {
            if (node is null || string.IsNullOrWhiteSpace(node.Text) || node.Text.Length > 64 || node.Text.Contains('\r') || node.Text.Contains('\n') || ++count > 1000)
                return false;
            if (node.Children is null || !ValidateTreeNodes(node.Children, depth + 1, ref count)) return false;
        }
        return true;
    }

    private static string CreateDataGridExpression(DesignerControlDefinition control, string fallbackItems)
    {
        if (control.DataGridColumns is not { Count: > 0 } columns)
        {
            string[] itemValues = ParseItems(control.Items);
            return $"new DataGrid {{ ItemsSource = {fallbackItems}, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, itemValues.Length - 1)}, AutoGenerateColumns = false, IsReadOnly = true, Columns = {{ new DataGridTextColumn {{ Header = \"项目\", Binding = new System.Windows.Data.Binding(\".\") }} }} }}";
        }
        string rows = string.Join(", ", (control.DataGridRows ?? new List<List<string>>()).Select(row =>
            $"new object?[] {{ {string.Join(", ", row.Select(Literal))} }}"));
        string columnsExpression = string.Join(", ", columns.Select((column, index) =>
            $"new DataGridTextColumn {{ Header = {Literal(column.Header)}, Binding = new System.Windows.Data.Binding(\"[{index}]\") }}"));
        int selectedIndex = Math.Clamp(control.SelectedIndex, -1, (control.DataGridRows?.Count ?? 0) - 1);
        return $"new DataGrid {{ ItemsSource = new object?[][] {{ {rows} }}, SelectedIndex = {selectedIndex}, AutoGenerateColumns = false, IsReadOnly = true, Columns = {{ {columnsExpression} }} }}";
    }

    private static string GridTrackLengthExpression(DesignerGridTrack track) => track.Unit switch
    {
        DesignerGridTrackUnit.Auto => "GridLength.Auto",
        DesignerGridTrackUnit.Star => $"new GridLength({Number(track.Value)}, GridUnitType.Star)",
        _ => $"new GridLength({Number(track.Value)})",
    };

    private static (string Background, string Foreground, string Border) GetButtonPalette(DesignerControlDefinition control)
    {
        (string Background, string Foreground, string Border) palette = control.ButtonVariant switch
        {
            "Primary" => ("#FF2563EB", "#FFFFFFFF", "#FF2563EB"),
            "Secondary" => ("#FFF2F4F7", "#FF344054", "#FFD0D5DD"),
            "Destructive" => ("#FFD92D20", "#FFFFFFFF", "#FFD92D20"),
            "Text" => ("Transparent", "#FF2563EB", "Transparent"),
            _ => ("#FFFFFFFF", "#FF202938", "#FFD8DEE8"),
        };
        return (
            string.IsNullOrWhiteSpace(control.Background) ? palette.Background : control.Background,
            string.IsNullOrWhiteSpace(control.Foreground) ? palette.Foreground : control.Foreground,
            string.IsNullOrWhiteSpace(control.ButtonBorderColor) ? palette.Border : control.ButtonBorderColor);
    }

    private static string CreateControlExpression(DesignerControlDefinition control)
    {
        string text = Literal(control.Text);
        string buttonContent = $"Epl_CreateButtonContent({text}, {Literal(control.ButtonIconGlyph)}, {Literal(control.ButtonIconPlacement)})";
        string[] itemValues = ParseItems(control.Items);
        string items = $"new string[] {{ {string.Join(", ", itemValues.Select(Literal))} }}";
        string comboBoxInitialText = control.IsEditable && !string.IsNullOrEmpty(control.ComboBoxInitialText)
            ? $", Text = {Literal(control.ComboBoxInitialText)}"
            : string.Empty;
        string contentChildren = string.Join(", ", itemValues.Select(item => $"new TextBlock {{ Text = {Literal(item)}, Margin = new Thickness(3) }}"));
        string groupBoxPlaceholder = string.IsNullOrWhiteSpace(control.ParentName) && itemValues.Length > 0
            ? $", Children = {{ new TextBlock {{ Text = {Literal(string.Join(Environment.NewLine, itemValues))}, Margin = new Thickness(6), Tag = \"EplStudioContainerPlaceholder\" }} }}"
            : string.Empty;
        string groupBoxContent = $"new Canvas {{ ClipToBounds = true{groupBoxPlaceholder} }}";
        string menuChildren = string.Join(", ", itemValues.Select((item, index) =>
        {
            string handler = index < control.ItemClickHandlers.Count ? control.ItemClickHandlers[index] : "";
            return $"Epl_CreateMenuItem({Literal(item)}, {(string.IsNullOrWhiteSpace(handler) ? "null" : $"() => Epl_{handler}()")})";
        }));
        string toolbarChildren = string.Join(", ", itemValues.Select((item, index) =>
        {
            string handler = index < control.ItemClickHandlers.Count ? control.ItemClickHandlers[index] : "";
            return $"Epl_CreateToolBarButton({Literal(item)}, {(string.IsNullOrWhiteSpace(handler) ? "null" : $"() => Epl_{handler}()")})";
        }));
        string statusChildren = string.Join(", ", itemValues.Select(item => $"new StatusBarItem {{ Content = {Literal(item)} }}"));
        string tabForeground = string.IsNullOrWhiteSpace(control.Foreground) ? DesignerDefaults.FormForeground : control.Foreground;
        string tabChildren = string.Join(", ", itemValues.Select(item => $"new TabItem {{ Header = {Literal(item)}, Content = new Canvas(), Foreground = (Brush)new BrushConverter().ConvertFromString({Literal(tabForeground)})! }}"));
        string[] shapePoints = control.Type is "Line" or "Polyline" or "Polygon"
            ? ParseShapePointValues(control.Text)
            : new[] { "0,0", "100,50" };
        string pointCollection = control.Type is "Polyline" or "Polygon"
            ? CreatePointCollectionExpression(shapePoints)
            : "new PointCollection()";
        string[] firstCoordinates = shapePoints[0].Split(',');
        string[] secondCoordinates = shapePoints[1].Split(',');
        string isChecked = control.IsChecked.ToString().ToLowerInvariant();
        string selectedDate = $"Epl_ParseDate({text})";
        string calendarSelectedDate = control.CalendarSelectionMode == "None" ? "" : $", SelectedDate = {selectedDate}";
        string gridRows = string.Join(", ", DesignerGridTrackParser.Parse(control.GridRowDefinitions)
            .Select(track => $"new RowDefinition {{ Height = {GridTrackLengthExpression(track)} }}"));
        string gridColumns = string.Join(", ", DesignerGridTrackParser.Parse(control.GridColumnDefinitions)
            .Select(track => $"new ColumnDefinition {{ Width = {GridTrackLengthExpression(track)} }}"));
        if (control.Type == "Grid" && gridColumns.Length == 0)
            gridColumns = "new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto }";
        return control.Type switch
        {
            "Button" => $"new Button {{ Content = {buttonContent}, Style = Epl_GetButtonStyle({Number(control.ButtonCornerRadius)}) }}",
            "RepeatButton" => $"new RepeatButton {{ Content = {buttonContent}, Style = Epl_GetButtonStyle({Number(control.ButtonCornerRadius)}, true) }}",
            "Label" or "TextBlock" => $"new TextBlock {{ Text = {text}, VerticalAlignment = VerticalAlignment.Center }}",
            "TextBox" => $"new TextBox {{ Text = {text}, IsReadOnly = {control.IsReadOnly.ToString().ToLowerInvariant()}, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(4, 1, 4, 1) }}",
            "MultilineTextBox" => $"new TextBox {{ Text = {text}, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsReadOnly = {control.IsReadOnly.ToString().ToLowerInvariant()}, Padding = new Thickness(4) }}",
            "RichTextBox" => $"new RichTextBox {{ Document = new FlowDocument(new Paragraph(new Run({text}))), IsReadOnly = {control.IsReadOnly.ToString().ToLowerInvariant()}, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }}",
            "PasswordBox" => "new PasswordBox {}",
            "CheckBox" => $"new CheckBox {{ Content = {text}, IsChecked = {isChecked}, VerticalAlignment = VerticalAlignment.Center }}",
            "RadioButton" => $"new RadioButton {{ Content = {text}, IsChecked = {isChecked}, GroupName = \"EplRadioGroup\", VerticalAlignment = VerticalAlignment.Center }}",
            "ToggleButton" => $"new System.Windows.Controls.Primitives.ToggleButton {{ Content = {text}, IsChecked = {isChecked} }}",
            "ComboBox" => $"new ComboBox {{ ItemsSource = {items}, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, itemValues.Length - 1)}, IsEditable = {control.IsEditable.ToString().ToLowerInvariant()}, IsReadOnly = {(control.IsEditable && control.IsReadOnly).ToString().ToLowerInvariant()}, IsTextSearchEnabled = {control.IsTextSearchEnabled.ToString().ToLowerInvariant()}, MaxDropDownHeight = {control.ComboBoxMaxDropDownHeight}{comboBoxInitialText}, Padding = new Thickness(6, 4, 6, 4) }}",
            "ListBox" => $"new ListBox {{ ItemsSource = {items}, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, ParseItems(control.Items).Length - 1)}, SelectionMode = System.Windows.Controls.SelectionMode.{control.SelectionMode} }}",
            "ListView" => $"new ListView {{ ItemsSource = {items}, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, ParseItems(control.Items).Length - 1)}, SelectionMode = System.Windows.Controls.SelectionMode.{control.SelectionMode} }}",
            "DataGrid" => CreateDataGridExpression(control, items),
            "DatabaseTable" => $"new DataGrid {{ ItemsSource = global::EplStudio.Runtime.Database.SqliteDataSource.ReadTable(Path.GetFullPath(Path.IsPathRooted({Literal(control.DatabasePath)}) ? {Literal(control.DatabasePath)} : Path.Combine(AppContext.BaseDirectory, {Literal(control.DatabasePath)})), {Literal(control.DatabaseTable)}, {control.DatabaseMaxRows}).DefaultView, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, control.DatabaseMaxRows - 1)}, AutoGenerateColumns = true, IsReadOnly = true }}",
            "TreeView" => CreateTreeViewExpression(control, items),
            "TabControl" => $"new TabControl {{ Items = {{ {tabChildren} }}, SelectedIndex = {Math.Clamp(control.SelectedIndex, -1, itemValues.Length - 1)} }}",
            "Slider" => $"new System.Windows.Controls.Slider {{ Minimum = {Number(control.Minimum)}, Maximum = {Number(control.Maximum)}, Value = {Number(Math.Clamp(control.Value, control.Minimum, control.Maximum))}, Orientation = Orientation.{control.RangeOrientation} }}",
            "ScrollBar" => $"new ScrollBar {{ Minimum = {Number(control.Minimum)}, Maximum = {Number(control.Maximum)}, Value = {Number(Math.Clamp(control.Value, control.Minimum, control.Maximum))}, Orientation = Orientation.{control.RangeOrientation} }}",
            "ProgressBar" => $"new System.Windows.Controls.ProgressBar {{ Minimum = {Number(control.Minimum)}, Maximum = {Number(control.Maximum)}, Value = {Number(Math.Clamp(control.Value, control.Minimum, control.Maximum))}, Orientation = Orientation.{control.RangeOrientation}, IsIndeterminate = {control.IsIndeterminate.ToString().ToLowerInvariant()} }}",
            "DatePicker" => $"new DatePicker {{ SelectedDate = {selectedDate} }}",
            "Calendar" => $"new System.Windows.Controls.Calendar {{ DisplayMode = CalendarMode.{control.CalendarDisplayMode}, SelectionMode = CalendarSelectionMode.{control.CalendarSelectionMode}, FirstDayOfWeek = DayOfWeek.{control.CalendarFirstDayOfWeek}{calendarSelectedDate} }}",
            "Image" => $"new Image {{ Source = Epl_LoadImage({text}), Stretch = Stretch.{control.ImageStretch} }}",
            "MediaElement" => string.IsNullOrWhiteSpace(control.Text) ? "new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop }" : $"new MediaElement {{ Source = new Uri(Path.GetFullPath(Path.IsPathRooted({text}) ? {text} : Path.Combine(AppContext.BaseDirectory, {text})), UriKind.Absolute), LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop, Stretch = Stretch.{control.ImageStretch} }}",
            "InkCanvas" => "new InkCanvas { Background = Brushes.WhiteSmoke }",
            "Border" => $"new Border {{ Child = new StackPanel {{ Children = {{ {contentChildren} }} }}, BorderBrush = Brushes.SlateGray, Background = Brushes.Transparent, BorderThickness = new Thickness({Number(control.BorderThickness)}) }}",
            "Grid" => $"Epl_CreateGrid(new Grid {{ RowDefinitions = {{ {gridRows} }}, ColumnDefinitions = {{ {gridColumns} }} }}{(contentChildren.Length == 0 ? "" : $", {contentChildren}")})",
            "StackPanel" => $"new StackPanel {{ Orientation = Orientation.{control.LayoutOrientation}, Children = {{ {contentChildren} }} }}",
            "DockPanel" => $"Epl_CreateDockPanel({control.DockPanelLastChildFill.ToString().ToLowerInvariant()}{(contentChildren.Length == 0 ? "" : $", {contentChildren}")})",
            "WrapPanel" => $"new WrapPanel {{ Orientation = Orientation.{control.LayoutOrientation}, Children = {{ {contentChildren} }} }}",
            "UniformGrid" => $"new System.Windows.Controls.Primitives.UniformGrid {{ Rows = {control.UniformGridRows}, Columns = {control.UniformGridColumns}, Children = {{ {contentChildren} }} }}",
            "Canvas" => $"Epl_CreateCanvas({contentChildren})",
            "Viewbox" => $"new Viewbox {{ Child = new StackPanel {{ Children = {{ {contentChildren} }} }} }}",
            "ScrollViewer" => $"new ScrollViewer {{ Content = new StackPanel {{ Children = {{ {contentChildren} }} }}, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }}",
            "Frame" => $"new Frame {{ Content = new StackPanel {{ Children = {{ {contentChildren} }} }}, NavigationUIVisibility = NavigationUIVisibility.Hidden }}",
            "Menu" => $"new Menu {{ Items = {{ {menuChildren} }} }}",
            "ToolBar" => $"new ToolBar {{ Items = {{ {toolbarChildren} }} }}",
            "StatusBar" => $"new StatusBar {{ Items = {{ {statusChildren} }} }}",
            "TrendChart" => "new EplTrendChart()",
            "Rectangle" => "new System.Windows.Shapes.Rectangle { Fill = Brushes.LightSkyBlue }",
            "Ellipse" => "new System.Windows.Shapes.Ellipse { Fill = Brushes.LightSkyBlue }",
            "Line" => $"new System.Windows.Shapes.Line {{ X1 = {firstCoordinates[0]}, Y1 = {firstCoordinates[1]}, X2 = {secondCoordinates[0]}, Y2 = {secondCoordinates[1]} }}",
            "Polyline" => $"new System.Windows.Shapes.Polyline {{ Points = {pointCollection} }}",
            "Polygon" => $"new System.Windows.Shapes.Polygon {{ Points = {pointCollection}, Fill = Brushes.LightSkyBlue }}",
            "Path" => $"new System.Windows.Shapes.Path {{ Data = Geometry.Parse({text}), Fill = Brushes.LightSkyBlue }}",
            "GroupBox" => $"new GroupBox {{ Header = {text}, Content = {groupBoxContent} }}",
            "Expander" => $"new Expander {{ Header = {text}, Content = new TextBlock {{ Text = {Literal(string.Join(Environment.NewLine, ParseItems(control.Items)))}, Margin = new Thickness(6) }}, IsExpanded = {control.IsExpanded.ToString().ToLowerInvariant()} }}",
            "Separator" => "new Separator { VerticalAlignment = VerticalAlignment.Center }",
            _ => throw new InvalidOperationException($"不支持的窗体控件类型：{control.Type}"),
        };
    }

    /// <summary>
    /// 设计器在打开或新建 EPL 窗体时会把空的 LoadedHandler 无条件填成
    /// “&lt;窗体名&gt;_InitializeWindow”，并应同步在 forms/&lt;Name&gt;.e 生成同名子程序。
    /// 中文窗体名曾因代码页生成端只认 ASCII 标识符而被跳过，于是只留下钩子名、没有子程序：
    /// 校验阶段报 EPL3001，生成阶段还会 emit 对不存在方法的调用（Roslyn CS0103）。
    /// 这里把“仍是设计器占位名、且工程中确实没有该子程序”的情况按未配置处理，
    /// 让旧工程和手工改过名的设计器副本可以直接编译；若子程序已实现则照常绑定，
    /// 用户自定义的其它名称仍走严格校验。
    /// </summary>
    private static void NormalizeDesignerAutoLoadedHook(ProgramNode program, FormDefinition form)
    {
        string handler = form.LoadedHandler;
        if (string.IsNullOrWhiteSpace(handler)) return;
        string autoName = form.Name + "_InitializeWindow";
        if (!handler.StartsWith(autoName, StringComparison.Ordinal)) return;
        string suffix = handler.Substring(autoName.Length);
        // 设计器重名时会追加 2、3… 后缀；只放行纯数字后缀，避免放过用户自定义名称。
        if (suffix.Length != 0 && !suffix.All(char.IsDigit)) return;
        if (program.Funcs.Any(function => function.Name == handler)) return;
        form.LoadedHandler = "";
    }

    private static void ValidateFormEventHandlers(ProgramNode program, FormDefinition form)
    {
        ValidateHandler(form.LoadedHandler, true, "创建并加载", form.Name, program);
        ValidateHandler(form.ContentRenderedHandler, true, "显示完成", form.Name, program);
        ValidateHandler(form.ActivatedHandler, true, "激活", form.Name, program);
        ValidateHandler(form.DeactivatedHandler, true, "失去焦点", form.Name, program);
        ValidateHandler(form.ClickHandler, true, "鼠标点击", form.Name, program);
        ValidateHandler(form.SizeChangedHandler, true, "大小改变", form.Name, program);
        ValidateHandler(form.LocationChangedHandler, true, "位置改变", form.Name, program);
        ValidateHandler(form.StateChangedHandler, true, "状态改变", form.Name, program);
        ValidateHandler(form.ClosingHandler, true, "关闭前", form.Name, program);
        ValidateHandler(form.ClosedHandler, true, "关闭后", form.Name, program);
    }

    private void EmitWindowEventBinding(string eventName, string handlerName)
    {
        if (!string.IsNullOrWhiteSpace(handlerName))
            Emit(0, $"eplWindow.{eventName} += (_, _) => Epl_{handlerName}();");
    }

    private static void ValidateFormHandlers(ProgramNode program, FormDefinition form)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DesignerControlDefinition control in form.Controls)
        {
            control.ParentName ??= "";
            control.GroupName ??= "";
            control.BindingSource ??= "";
            control.BindingProperty ??= "Text";
            control.BindingMode ??= "OneWay";
            control.CustomEventName ??= "";
            control.CustomEventHandler ??= "";
        }
        foreach (DesignerControlDefinition tabControl in form.Controls.Where(control => control.Type == "TabControl"))
        {
            if (!form.Controls.Any(child => child.ParentName.Equals(tabControl.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            string[] tabs = ParseItems(tabControl.Items);
            if (tabs.Length == 0 || tabControl.SelectedIndex < 0 || tabControl.SelectedIndex >= tabs.Length)
                throw new InvalidOperationException($"选项卡控件“{tabControl.Name}”含有嵌套控件，但没有选中的页面或选中页索引无效。");
            foreach (DesignerControlDefinition child in form.Controls.Where(control =>
                         control.ParentName.Equals(tabControl.Name, StringComparison.OrdinalIgnoreCase)))
            {
                if (child.ParentTabIndex < 0 || child.ParentTabIndex >= tabs.Length)
                    throw new InvalidOperationException($"控件“{child.Name}”的所属选项卡页索引 {child.ParentTabIndex} 超出范围；“{tabControl.Name}”共有 {tabs.Length} 页。");
            }
        }
        foreach (DesignerControlDefinition control in form.Controls)
        {
            if (string.IsNullOrWhiteSpace(control.Name) || !names.Add(control.Name))
                throw new InvalidOperationException($"控件名称“{control.Name}”为空或重复。");
            if (!string.IsNullOrWhiteSpace(control.BindingSource))
            {
                if (control.BindingProperty is not ("Text" or "Value" or "IsChecked" or "SelectedIndex" or "IsEnabled" or "IsVisible"))
                    throw new InvalidOperationException($"控件“{control.Name}”使用了不支持的数据绑定属性“{control.BindingProperty}”。");
                if (control.BindingMode is not ("OneWay" or "TwoWay"))
                    throw new InvalidOperationException($"控件“{control.Name}”使用了不支持的数据绑定模式“{control.BindingMode}”。");
                if (!form.Controls.Any(source => source.Name.Equals(control.BindingSource, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"控件“{control.Name}”的数据绑定来源控件“{control.BindingSource}”不存在。");
                var visitedBindings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string? bindingSource = control.BindingSource;
                while (!string.IsNullOrWhiteSpace(bindingSource))
                {
                    if (!visitedBindings.Add(bindingSource))
                        throw new InvalidOperationException($"控件“{control.Name}”的数据绑定存在循环来源。");
                    DesignerControlDefinition? source = form.Controls.FirstOrDefault(item =>
                        item.Name.Equals(bindingSource, StringComparison.OrdinalIgnoreCase));
                    if (source is null)
                        throw new InvalidOperationException($"控件“{control.Name}”的数据绑定来源控件“{bindingSource}”不存在。");
                    bindingSource = source.BindingSource;
                }
            }
            ValidateHandler(control.ClickHandler, supported: true, "单击", control.Name, program);
            if (control.ItemClickHandlers.Count > 0)
            {
                if (control.Type is not ("Menu" or "ToolBar"))
                    throw new InvalidOperationException($"控件“{control.Name}”只允许 Menu 或 ToolBar 配置逐项单击处理程序。");
                if (control.ItemClickHandlers.Count > ParseItems(control.Items).Length)
                    throw new InvalidOperationException($"控件“{control.Name}”的逐项单击处理程序数量不能超过项目数量。");
                foreach (string itemHandler in control.ItemClickHandlers)
                    ValidateHandler(itemHandler, control.Type is "Menu" or "ToolBar", "项目单击", control.Name, program);
            }
            if (!string.IsNullOrWhiteSpace(control.CustomEventName) && control.CustomEventName is not ("GotFocus" or "LostFocus" or "MouseEnter" or "MouseLeave" or "MouseLeftButtonDown" or "MouseLeftButtonUp" or "KeyDown" or "SizeChanged" or "IsVisibleChanged" or "ValueChanged"))
                throw new InvalidOperationException($"控件“{control.Name}”使用了不支持的通用事件“{control.CustomEventName}”。");
            if (!string.IsNullOrWhiteSpace(control.CustomEventName) || !string.IsNullOrWhiteSpace(control.CustomEventHandler))
            {
                if (string.IsNullOrWhiteSpace(control.CustomEventName) || string.IsNullOrWhiteSpace(control.CustomEventHandler))
                    throw new InvalidOperationException($"控件“{control.Name}”的通用事件和处理子程序必须同时设置。");
                ValidateHandler(control.CustomEventHandler, supported: true, $"通用{control.CustomEventName}", control.Name, program);
            }
            ValidateHandler(control.TextChangedHandler, control.Type is "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "ComboBox", "内容改变", control.Name, program);
            ValidateHandler(control.SelectionChangedHandler, control.Type is "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView" or "TabControl" or "DatePicker" or "Calendar", "选择改变", control.Name, program);
            ValidateHandler(control.TickHandler, control.Type == "Timer", "计时触发", control.Name, program);
            ValidateHandler(control.ChangedHandler, control.Type == "FileWatcher", "文件变化", control.Name, program);
            ValidateHandler(control.SerialReceivedHandler, control.Type == "SerialPort", "串口接收", control.Name, program);
            if (control.Type == "FileWatcher" && (string.IsNullOrWhiteSpace(control.DirectoryPath) || string.IsNullOrWhiteSpace(control.WatcherFilter)))
                throw new InvalidOperationException($"文件监视器“{control.Name}”的目录和筛选模式不能为空。");
            if (control.Type == "Timer" && control.IntervalMs is < 1 or > 86_400_000)
                throw new InvalidOperationException($"定时器“{control.Name}”的间隔必须在 1 到 86400000 毫秒之间。");
        }
    }

    private static void ValidateHandler(string handlerName, bool supported, string eventName, string controlName, ProgramNode program)
    {
        if (string.IsNullOrWhiteSpace(handlerName)) return;
        if (!supported)
            throw new InvalidOperationException($"控件 {controlName} 不支持{eventName}事件。");
        FuncDeclNode? function = program.Funcs.FirstOrDefault(item => item.Name == handlerName);
        if (function is null)
            throw new InvalidOperationException($"控件 {controlName} 的{eventName}事件处理子程序“{handlerName}”不存在。");
        if (function.Params.Count != 0)
            throw new InvalidOperationException($"事件处理子程序“{handlerName}”不能声明参数。");
    }

    private void EmitButtonStyleHelper()
    {
        const string buttonStyleXaml = """
            <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                   xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                   TargetType="{x:Type Button}">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="{x:Type Button}">
                    <Border x:Name="ButtonBorder" Background="{TemplateBinding Background}"
                            BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}"
                            CornerRadius="4" SnapsToDevicePixels="True">
                      <ContentPresenter Margin="{TemplateBinding Padding}"
                                        HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"
                                        VerticalAlignment="{TemplateBinding VerticalContentAlignment}"
                                        RecognizesAccessKey="True"/>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="ButtonBorder" Property="Opacity" Value="0.92"/>
                      </Trigger>
                      <Trigger Property="IsPressed" Value="True">
                        <Setter TargetName="ButtonBorder" Property="Opacity" Value="0.78"/>
                      </Trigger>
                      <Trigger Property="IsKeyboardFocused" Value="True">
                        <Setter TargetName="ButtonBorder" Property="BorderBrush" Value="#FF2563EB"/>
                      </Trigger>
                      <Trigger Property="IsDefaulted" Value="True">
                        <Setter TargetName="ButtonBorder" Property="BorderBrush" Value="#FF2563EB"/>
                      </Trigger>
                      <Trigger Property="IsEnabled" Value="False">
                        <Setter TargetName="ButtonBorder" Property="Opacity" Value="0.55"/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """;
        Emit(0, "private static readonly Dictionary<string, Style> EplButtonStyles = new(StringComparer.Ordinal);");
        Emit(0, "private static Style Epl_GetButtonStyle(double cornerRadius, bool repeatButton = false)");
        Emit(0, "{");
        Push();
        Emit(0, "string key = (repeatButton ? \"RepeatButton:\" : \"Button:\") + cornerRadius.ToString(\"0.###\", CultureInfo.InvariantCulture);");
        Emit(0, "if (EplButtonStyles.TryGetValue(key, out Style? existing)) return existing;");
        Emit(0, "string xaml = " + Literal(buttonStyleXaml) + ";");
        Emit(0, "if (repeatButton) { xaml = xaml.Replace(\"{x:Type Button}\", \"{x:Type RepeatButton}\", StringComparison.Ordinal); const string defaultTrigger = \"<Trigger Property=\\\"IsDefaulted\\\" Value=\\\"True\\\">\"; int triggerStart = xaml.IndexOf(defaultTrigger, StringComparison.Ordinal); if (triggerStart >= 0) { int triggerEnd = xaml.IndexOf(\"</Trigger>\", triggerStart, StringComparison.Ordinal); if (triggerEnd < 0) throw new InvalidOperationException(\"重复按钮样式缺少完整的默认状态触发器。\"); xaml = xaml.Remove(triggerStart, triggerEnd + \"</Trigger>\".Length - triggerStart); } }");
        Emit(0, "xaml = xaml.Replace(\"CornerRadius=\\\"4\\\"\", $\"CornerRadius=\\\"{cornerRadius.ToString(CultureInfo.InvariantCulture)}\\\"\", StringComparison.Ordinal);");
        Emit(0, "Style style = (Style)System.Windows.Markup.XamlReader.Parse(xaml); EplButtonStyles.Add(key, style); return style;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_ApplyButtonImages(ButtonBase button, string normalPath, string pressedPath)");
        Emit(0, "{");
        Push();
        Emit(0, "Brush originalBackground = button.Background;");
        Emit(0, "ImageSource? normalImage = Epl_LoadImage(normalPath);");
        Emit(0, "ImageSource? pressedImage = Epl_LoadImage(pressedPath);");
        Emit(0, "ImageBrush? normalBrush = normalImage is null ? null : new ImageBrush(normalImage) { Stretch = Stretch.UniformToFill };");
        Emit(0, "ImageBrush? pressedBrush = pressedImage is null ? null : new ImageBrush(pressedImage) { Stretch = Stretch.UniformToFill };");
        Emit(0, "button.Background = normalBrush ?? originalBackground;");
        Emit(0, "System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase))?.AddValueChanged(button, (_, _) => button.Background = button.IsPressed ? pressedBrush ?? normalBrush ?? originalBackground : normalBrush ?? originalBackground);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static object Epl_CreateButtonContent(string text, string icon, string placement)");
        Emit(0, "{");
        Push();
        Emit(0, "if (string.IsNullOrEmpty(icon)) return text;");
        Emit(0, "var panel = new StackPanel { Orientation = placement is \"Top\" or \"Bottom\" ? Orientation.Vertical : Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };");
        Emit(0, "Thickness iconMargin = placement switch { \"Right\" => new Thickness(6, 0, 0, 0), \"Top\" => new Thickness(0, 0, 0, 3), \"Bottom\" => new Thickness(0, 3, 0, 0), _ => new Thickness(0, 0, 6, 0) };");
        Emit(0, "var glyph = new TextBlock { Text = icon, VerticalAlignment = VerticalAlignment.Center, Margin = iconMargin };");
        Emit(0, "var label = new AccessText { Text = text, VerticalAlignment = VerticalAlignment.Center };");
        Emit(0, "if (placement is \"Right\" or \"Bottom\") { panel.Children.Add(label); panel.Children.Add(glyph); } else { panel.Children.Add(glyph); panel.Children.Add(label); }");
        Emit(0, "return panel;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static MenuItem Epl_CreateMenuItem(string text, Action? onClick)");
        Emit(0, "{");
        Push();
        Emit(0, "var item = new MenuItem { Header = text }; if (onClick is not null) item.Click += (_, _) => onClick(); return item;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Button Epl_CreateToolBarButton(string text, Action? onClick)");
        Emit(0, "{");
        Push();
        Emit(0, "var button = new Button { Content = text }; if (onClick is not null) button.Click += (_, _) => onClick(); return button;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_GetButtonText(ButtonBase button)");
        Emit(0, "{");
        Push();
        Emit(0, "if (button.Content is AccessText accessText) return accessText.Text;");
        Emit(0, "if (button.Content is Panel panel && panel.Children.OfType<AccessText>().FirstOrDefault() is AccessText label) return label.Text;");
        Emit(0, "return Convert.ToString(button.Content, CultureInfo.CurrentCulture) ?? string.Empty;");
        Pop();
        Emit(0, "}");
    }

    private void EmitFormHelpers(string mainFormName)
    {
        if (HasTrendChart)
            foreach (string line in TrendChartControlSource.Source.Split('\n')) Emit(0, line.TrimEnd('\r'));
        Emit(0, "private static void Epl_DesktopAutomationAuthorize(object targets)");
        Emit(0, "{");
        Push();
        Emit(0, "System.Collections.IEnumerable source = targets as System.Collections.IEnumerable ?? throw new ArgumentException(\"桌面自动化目标必须是文本数组。\", nameof(targets));");
        Emit(0, "var names = source.Cast<object?>().Select(value => Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty).ToArray();");
        Emit(0, "EplDesktopAutomation.Authorize(names);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_DesktopAutomationCancel() => EplDesktopAutomation.Cancel();");
        Emit(0, "private static void Epl_EnablePerMonitorDpi()");
        Emit(0, "{");
        Push();
        Emit(0, "if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063)) Epl_SetProcessDpiAwarenessContext(new IntPtr(-4));");
        Pop();
        Emit(0, "}");
        Emit(0, "[System.Runtime.InteropServices.DllImport(\"user32.dll\", EntryPoint = \"SetProcessDpiAwarenessContext\", SetLastError = true)]");
        Emit(0, "private static extern bool Epl_SetProcessDpiAwarenessContext(IntPtr dpiContext);");
        Emit(0, "private static Window Epl_GetForm(string name) => EplForms.TryGetValue(name, out Window? window) ? window : throw new InvalidOperationException($\"找不到窗体：{name}\");");
        Emit(0, "private static TabControl Epl_GetWizardControl(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) throw new InvalidOperationException($\"找不到选项卡控件：{name}\");");
        Emit(0, "return control as TabControl ?? throw new InvalidOperationException($\"控件 {name} 不是 TabControl。\");");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetWizardMode(string name, bool enabled)");
        Emit(0, "{");
        Push();
        Emit(0, "TabControl tabs = Epl_GetWizardControl(name);");
        Emit(0, "foreach (TabItem item in tabs.Items.OfType<TabItem>()) item.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static bool Epl_MoveWizardPage(string name, int direction)");
        Emit(0, "{");
        Push();
        Emit(0, "TabControl tabs = Epl_GetWizardControl(name);");
        Emit(0, "int nextIndex = tabs.SelectedIndex + direction;");
        Emit(0, "if (tabs.SelectedIndex < 0 || nextIndex < 0 || nextIndex >= tabs.Items.Count) return false;");
        Emit(0, "tabs.SelectedIndex = nextIndex;");
        Emit(0, "return true;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static bool Epl_GoToWizardPage(string name, int pageIndex)");
        Emit(0, "{");
        Push();
        Emit(0, "TabControl tabs = Epl_GetWizardControl(name);");
        Emit(0, "if (pageIndex < 0 || pageIndex >= tabs.Items.Count) return false;");
        Emit(0, "tabs.SelectedIndex = pageIndex;");
        Emit(0, "return true;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static int Epl_GetWizardPageIndex(string name) => Epl_GetWizardControl(name).SelectedIndex;");
        Emit(0, "private static int Epl_GetWizardPageCount(string name) => Epl_GetWizardControl(name).Items.Count;");
        Emit(0, "private static Window Epl_GetDialogOwner()");
        Emit(0, "{");
        Push();
        Emit(0, "foreach (Window window in Application.Current.Windows) if (window.IsActive) return window;");
        Emit(0, $"return Epl_GetForm({Literal(mainFormName)});");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_OpenFileDialog(string filter, string title, string fileName)");
        Emit(0, "{");
        Push();
        Emit(0, "var dialog = new Microsoft.Win32.OpenFileDialog { Filter = string.IsNullOrWhiteSpace(filter) ? \"所有文件 (*.*)|*.*\" : filter, Title = string.IsNullOrWhiteSpace(title) ? \"打开文件\" : title, FileName = fileName, CheckFileExists = true, CheckPathExists = true };");
        Emit(0, "return dialog.ShowDialog(Epl_GetDialogOwner()) == true ? dialog.FileName : string.Empty;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_SaveFileDialog(string filter, string title, string fileName)");
        Emit(0, "{");
        Push();
        Emit(0, "var dialog = new Microsoft.Win32.SaveFileDialog { Filter = string.IsNullOrWhiteSpace(filter) ? \"所有文件 (*.*)|*.*\" : filter, Title = string.IsNullOrWhiteSpace(title) ? \"保存文件\" : title, FileName = fileName, CheckPathExists = true, AddExtension = true, OverwritePrompt = true };");
        Emit(0, "return dialog.ShowDialog(Epl_GetDialogOwner()) == true ? dialog.FileName : string.Empty;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormTitle(string name, object? value) => Epl_GetForm(name).Title = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "private static void Epl_SetFormSize(string name, object? width, object? height)");
        Emit(0, "{");
        Push();
        Emit(0, "double w = Convert.ToDouble(width, CultureInfo.CurrentCulture), h = Convert.ToDouble(height, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(w) || !double.IsFinite(h) || w <= 0 || h <= 0) throw new ArgumentOutOfRangeException(nameof(width), \"窗体宽高必须是有限正数。\");");
        Emit(0, "Window window = Epl_GetForm(name);");
        Emit(0, "Canvas? canvas = window.Content switch { Canvas directCanvas => directCanvas, ScrollViewer { Content: Canvas scrollCanvas } => scrollCanvas, _ => null };");
        Emit(0, "if (canvas is not null) { canvas.Width = w; canvas.Height = h; }");
        Emit(0, "if (window.Content is ScrollViewer)");
        Emit(0, "{");
        Push();
        Emit(0, "window.SizeToContent = SizeToContent.Manual;");
        Emit(0, "window.MinWidth = Math.Min(window.MinWidth, Math.Max(320, SystemParameters.WorkArea.Width - 48));");
        Emit(0, "window.MinHeight = Math.Min(window.MinHeight, Math.Max(240, SystemParameters.WorkArea.Height - 80));");
        Emit(0, "window.Width = Math.Min(w, Math.Max(320, SystemParameters.WorkArea.Width - 48));");
        Emit(0, "window.Height = Math.Min(h, Math.Max(240, SystemParameters.WorkArea.Height - 80));");
        Pop();
        Emit(0, "}");
        Emit(0, "else if (window.Content is Canvas && window.WindowState == WindowState.Normal)");
        Emit(0, "{");
        Push();
        Emit(0, "window.SizeToContent = SizeToContent.WidthAndHeight;");
        Emit(0, "if (window.IsLoaded) window.Dispatcher.BeginInvoke(new Action(() => window.SizeToContent = SizeToContent.Manual), System.Windows.Threading.DispatcherPriority.Loaded);");
        Pop();
        Emit(0, "}");
        Emit(0, "else { window.SizeToContent = SizeToContent.Manual; window.Width = w; window.Height = h; }");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormPosition(string name, object? left, object? top)");
        Emit(0, "{");
        Push();
        Emit(0, "double x = Convert.ToDouble(left, CultureInfo.CurrentCulture), y = Convert.ToDouble(top, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(x) || !double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(left), \"窗体位置必须是有限数值。\");");
        Emit(0, "Window window = Epl_GetForm(name); window.WindowStartupLocation = WindowStartupLocation.Manual; window.Left = x; window.Top = y;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetControlPosition(string name, object? left, object? top)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) { Epl_WarnMissingControl(name, \"设置位置\"); return; }");
        Emit(0, "double x = Convert.ToDouble(left, CultureInfo.CurrentCulture), y = Convert.ToDouble(top, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(x) || !double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(left), \"控件位置必须是有限数值。\");");
        Emit(0, "if (control.Parent is not Canvas) throw new InvalidOperationException($\"控件 {name} 的直接父容器不是 Canvas，不能设置画布位置。\");");
        Emit(0, "Canvas.SetLeft(control, x); Canvas.SetTop(control, y);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static System.Windows.Input.Key Epl_ParseKey(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string text = Convert.ToString(value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;");
        Emit(0, "if (!Enum.TryParse(text, true, out System.Windows.Input.Key key) || !Enum.IsDefined(key)) throw new ArgumentException($\"未知键盘按键：{text}\", nameof(value));");
        Emit(0, "return key;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormState(string name, object? state)");
        Emit(0, "{");
        Push();
        Emit(0, "string value = Convert.ToString(state, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "WindowState parsed = value switch { \"普通\" or \"Normal\" => WindowState.Normal, \"最小化\" or \"Minimized\" => WindowState.Minimized, \"最大化\" or \"Maximized\" => WindowState.Maximized, _ => throw new ArgumentException($\"未知窗体状态：{value}\", nameof(state)) };");
        Emit(0, "Epl_GetForm(name).WindowState = parsed;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormBackground(string name, object? color)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); string value = Convert.ToString(color, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "var brush = (Brush)new BrushConverter().ConvertFromString(value)!; window.Background = brush;");
        Emit(0, "if (window.Content is ScrollViewer { Content: Canvas scrollCanvas }) scrollCanvas.Background = brush;");
        Emit(0, "else if (window.Content is Canvas directCanvas) directCanvas.Background = brush;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormTheme(string name, object? theme)");
        Emit(0, "{");
        Push();
        Emit(0, "string value = Convert.ToString(theme, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "bool dark = value switch { \"深色\" or \"Dark\" => true, \"浅色\" or \"Light\" => false, _ => throw new ArgumentException($\"未知窗体主题：{value}；可用值为浅色/Light 或深色/Dark。\", nameof(theme)) };");
        Emit(0, "Brush windowBrush = dark ? new SolidColorBrush(Color.FromRgb(32, 38, 48)) : new SolidColorBrush(Color.FromRgb(244, 246, 250));");
        Emit(0, "Brush surfaceBrush = dark ? new SolidColorBrush(Color.FromRgb(43, 50, 62)) : Brushes.White;");
        Emit(0, "Brush foregroundBrush = dark ? new SolidColorBrush(Color.FromRgb(235, 239, 245)) : new SolidColorBrush(Color.FromRgb(32, 41, 56));");
        Emit(0, "Brush borderBrush = dark ? new SolidColorBrush(Color.FromRgb(78, 88, 104)) : new SolidColorBrush(Color.FromRgb(216, 222, 232));");
        Emit(0, "Window window = Epl_GetForm(name); window.Background = windowBrush; window.Foreground = foregroundBrush;");
        Emit(0, "void ApplyTheme(DependencyObject node)");
        Emit(0, "{");
        Push();
        Emit(0, "if (node is Control control)");
        Emit(0, "{");
        Push();
        Emit(0, "control.Foreground = foregroundBrush;");
        Emit(0, "if (control is ButtonBase or TextBoxBase or ComboBox or ListBox or ListBoxItem or ListView or DataGrid or DataGridRow or DataGridCell or DataGridColumnHeader or TreeView or TreeViewItem or TabControl or TabItem or GroupBox or Expander) control.Background = surfaceBrush;");
        Emit(0, "if (control is ButtonBase or TextBoxBase or ComboBox or ListBox or ListView or DataGrid or TreeView or TabControl or TabItem or GroupBox or Expander) control.BorderBrush = borderBrush;");
        Emit(0, "if (control is DataGrid grid) { grid.RowBackground = surfaceBrush; grid.AlternatingRowBackground = windowBrush; grid.HorizontalGridLinesBrush = borderBrush; grid.VerticalGridLinesBrush = borderBrush; }");
        Pop();
        Emit(0, "}");
        Emit(0, "else if (node is TextBlock textBlock) textBlock.Foreground = foregroundBrush;");
        Emit(0, "foreach (object child in LogicalTreeHelper.GetChildren(node)) if (child is DependencyObject dependency) ApplyTheme(dependency);");
        Pop();
        Emit(0, "}");
        Emit(0, "if (window.Content is DependencyObject root) ApplyTheme(root);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormBorderless(string name, bool enabled) => Epl_GetForm(name).WindowStyle = enabled ? WindowStyle.None : WindowStyle.SingleBorderWindow;");
        Emit(0, "private static void Epl_SetFormOpacity(string name, object? opacity)");
        Emit(0, "{");
        Push();
        Emit(0, "double value = Convert.ToDouble(opacity, CultureInfo.CurrentCulture); if (!double.IsFinite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(opacity), \"窗体透明度范围为 0 到 1。\"); Epl_GetForm(name).Opacity = value;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormDrag(string name, bool enabled)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); if (enabled) EplDraggableForms.Add(name); else EplDraggableForms.Remove(name);");
        Emit(0, "if (EplDragHooks.Add(name)) window.MouseLeftButtonDown += (_, e) => { if (EplDraggableForms.Contains(name) && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && !Epl_IsInteractiveElement(e.OriginalSource as DependencyObject)) window.DragMove(); };");
        Pop();
        Emit(0, "}");
        // 统一的「用代码控制窗体属性」入口：属性面板里的每一项（含窗口尺寸策略、画布滚动条）
        // 都能通过 设置窗体属性(窗体名, 属性名, 值) / 取窗体属性(窗体名, 属性名) 控制。
        // 已有专用函数的属性直接委托，避免同一属性出现两套行为。
        Emit(0, "private static TEnum Epl_ParseFormEnum<TEnum>(string text, string property) where TEnum : struct, Enum");
        Emit(0, "{");
        Push();
        Emit(0, "if (!Enum.TryParse(text, true, out TEnum parsed) || !Enum.IsDefined(parsed)) throw new ArgumentException($\"属性 {property} 的值“{text}”无效。\", nameof(text));");
        Emit(0, "return parsed;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static double Epl_FormNumber(object? value, string property)");
        Emit(0, "{");
        Push();
        Emit(0, "double n = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(n)) throw new ArgumentOutOfRangeException(nameof(value), $\"属性 {property} 需要有限数值。\");");
        Emit(0, "return n;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SyncFormSize(Window window)");
        Emit(0, "{");
        Push();
        Emit(0, "if (window.WindowState != WindowState.Normal) return;");
        Emit(0, "window.SizeToContent = SizeToContent.WidthAndHeight;");
        Emit(0, "if (window.IsLoaded) window.Dispatcher.BeginInvoke(new Action(() => window.SizeToContent = SizeToContent.Manual), System.Windows.Threading.DispatcherPriority.Loaded);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_ApplyFormSizeMode(Window window, string mode)");
        Emit(0, "{");
        Push();
        Emit(0, "if (window.WindowState != WindowState.Normal) { window.SizeToContent = SizeToContent.Manual; return; }");
        Emit(0, "SizeToContent target = mode switch { \"Auto\" or \"WidthAndHeight\" => SizeToContent.WidthAndHeight, \"Width\" => SizeToContent.Width, \"Height\" => SizeToContent.Height, _ => SizeToContent.Manual };");
        Emit(0, "window.SizeToContent = target;");
        Emit(0, "if (target != SizeToContent.Manual && window.IsLoaded) window.Dispatcher.BeginInvoke(new Action(() => window.SizeToContent = SizeToContent.Manual), System.Windows.Threading.DispatcherPriority.Loaded);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_FormSizeModeText(Window window) => window.SizeToContent switch { SizeToContent.WidthAndHeight => \"Auto\", SizeToContent.Width => \"Width\", SizeToContent.Height => \"Height\", _ => \"Manual\" };");
        Emit(0, "private static (Window Window, ScrollViewer? Viewer, Canvas? Canvas) Epl_FormParts(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); ScrollViewer? viewer = window.Content as ScrollViewer;");
        Emit(0, "Canvas? canvas = viewer?.Content as Canvas ?? window.Content as Canvas;");
        Emit(0, "return (window, viewer, canvas);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormProperty(string name, string property, object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "(Window window, ScrollViewer? viewer, Canvas? canvas) = Epl_FormParts(name);");
        Emit(0, "switch (property)");
        Emit(0, "{");
        Push();
        Emit(0, "case \"名称\" or \"Name\": throw new InvalidOperationException(\"窗体名称是只读属性，不能在运行时修改。\");");
        Emit(0, "case \"标题\" or \"Title\": Epl_SetFormTitle(name, value); return;");
        Emit(0, "case \"窗体图标\" or \"IconPath\": Epl_SetFormIcon(name, value); return;");
        Emit(0, "case \"背景色\" or \"窗口背景色\" or \"Background\" or \"CanvasBackground\": Epl_SetFormBackground(name, value); return;");
        Emit(0, "case \"主题\" or \"Theme\": Epl_SetFormTheme(name, value); return;");
        Emit(0, "case \"窗体透明度\" or \"Opacity\": Epl_SetFormOpacity(name, value); return;");
        Emit(0, "case \"启动状态\" or \"WindowState\": Epl_SetFormState(name, value); return;");
        Emit(0, "case \"窗口边框样式\" or \"WindowStyle\": window.WindowStyle = Epl_ParseFormEnum<WindowStyle>(text, property); return;");
        Emit(0, "case \"窗口调整方式\" or \"ResizeMode\": window.ResizeMode = Epl_ParseFormEnum<ResizeMode>(text, property); return;");
        Emit(0, "case \"可调整大小\" or \"Resizable\": window.ResizeMode = Convert.ToBoolean(value, CultureInfo.CurrentCulture) ? ResizeMode.CanResize : ResizeMode.NoResize; return;");
        Emit(0, "case \"窗口置顶\" or \"Topmost\": window.Topmost = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"在任务栏显示\" or \"ShowInTaskbar\": window.ShowInTaskbar = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"启动位置\" or \"WindowStartupLocation\": window.WindowStartupLocation = Epl_ParseFormEnum<WindowStartupLocation>(text, property); return;");
        Emit(0, "case \"左侧位置\" or \"Left\": window.WindowStartupLocation = WindowStartupLocation.Manual; window.Left = Epl_FormNumber(value, property); return;");
        Emit(0, "case \"顶部位置\" or \"Top\": window.WindowStartupLocation = WindowStartupLocation.Manual; window.Top = Epl_FormNumber(value, property); return;");
        Emit(0, "case \"最小宽度\" or \"MinWidth\": window.MinWidth = Epl_FormNumber(value, property); return;");
        Emit(0, "case \"最小高度\" or \"MinHeight\": window.MinHeight = Epl_FormNumber(value, property); return;");
        Emit(0, "case \"最大宽度\" or \"MaxWidth\": { double n = Epl_FormNumber(value, property); window.MaxWidth = n <= 0 ? double.PositiveInfinity : n; return; }");
        Emit(0, "case \"最大高度\" or \"MaxHeight\": { double n = Epl_FormNumber(value, property); window.MaxHeight = n <= 0 ? double.PositiveInfinity : n; return; }");
        Emit(0, "case \"画布宽度\" or \"Width\": if (canvas is null) throw new InvalidOperationException(\"窗体没有设计画布。\"); canvas.Width = Epl_FormNumber(value, property); Epl_SyncFormSize(window); return;");
        Emit(0, "case \"画布高度\" or \"Height\": if (canvas is null) throw new InvalidOperationException(\"窗体没有设计画布。\"); canvas.Height = Epl_FormNumber(value, property); Epl_SyncFormSize(window); return;");
        Emit(0, "case \"窗口尺寸策略\" or \"SizeToContentMode\": Epl_ApplyFormSizeMode(window, text); return;");
        Emit(0, "case \"画布水平滚动条\" or \"CanvasHorizontalScrollBarVisibility\" or \"水平滚动条\": if (viewer is null) throw new InvalidOperationException(\"窗体没有画布滚动视图。\"); viewer.HorizontalScrollBarVisibility = Epl_ParseFormEnum<ScrollBarVisibility>(text, property); return;");
        Emit(0, "case \"画布垂直滚动条\" or \"CanvasVerticalScrollBarVisibility\" or \"垂直滚动条\": if (viewer is null) throw new InvalidOperationException(\"窗体没有画布滚动视图。\"); viewer.VerticalScrollBarVisibility = Epl_ParseFormEnum<ScrollBarVisibility>(text, property); return;");
        Emit(0, "default: throw new InvalidOperationException($\"未知窗体属性：{property}。可用属性：标题、画布宽度、画布高度、背景色、窗口尺寸策略、画布水平滚动条、画布垂直滚动条、窗口边框样式、窗口调整方式、启动状态……\");");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_GetFormProperty(string name, string property)");
        Emit(0, "{");
        Push();
        Emit(0, "(Window window, ScrollViewer? viewer, Canvas? canvas) = Epl_FormParts(name);");
        Emit(0, "var culture = CultureInfo.InvariantCulture;");
        Emit(0, "return property switch");
        Emit(0, "{");
        Push();
        Emit(0, "\"名称\" or \"Name\" => window.GetType().Name,");
        Emit(0, "\"标题\" or \"Title\" => window.Title ?? string.Empty,");
        Emit(0, "\"窗体图标\" or \"IconPath\" => string.Empty,");
        Emit(0, "\"画布宽度\" or \"Width\" => (canvas?.Width ?? 0).ToString(\"R\", culture),");
        Emit(0, "\"画布高度\" or \"Height\" => (canvas?.Height ?? 0).ToString(\"R\", culture),");
        Emit(0, "\"背景色\" or \"Background\" => new BrushConverter().ConvertToString(canvas?.Background) ?? string.Empty,");
        Emit(0, "\"窗口背景色\" or \"WindowBackground\" => new BrushConverter().ConvertToString(window.Background) ?? string.Empty,");
        Emit(0, "\"窗口边框样式\" or \"WindowStyle\" => window.WindowStyle.ToString(),");
        Emit(0, "\"窗口调整方式\" or \"ResizeMode\" => window.ResizeMode.ToString(),");
        Emit(0, "\"可调整大小\" or \"Resizable\" => (window.ResizeMode != ResizeMode.NoResize).ToString(),");
        Emit(0, "\"窗口尺寸策略\" or \"SizeToContentMode\" => Epl_FormSizeModeText(window),");
        Emit(0, "\"画布水平滚动条\" or \"CanvasHorizontalScrollBarVisibility\" or \"水平滚动条\" => viewer?.HorizontalScrollBarVisibility.ToString() ?? \"Auto\",");
        Emit(0, "\"画布垂直滚动条\" or \"CanvasVerticalScrollBarVisibility\" or \"垂直滚动条\" => viewer?.VerticalScrollBarVisibility.ToString() ?? \"Auto\",");
        Emit(0, "\"最小宽度\" or \"MinWidth\" => window.MinWidth.ToString(\"R\", culture),");
        Emit(0, "\"最小高度\" or \"MinHeight\" => window.MinHeight.ToString(\"R\", culture),");
        Emit(0, "\"最大宽度\" or \"MaxWidth\" => double.IsPositiveInfinity(window.MaxWidth) ? \"0\" : window.MaxWidth.ToString(\"R\", culture),");
        Emit(0, "\"最大高度\" or \"MaxHeight\" => double.IsPositiveInfinity(window.MaxHeight) ? \"0\" : window.MaxHeight.ToString(\"R\", culture),");
        Emit(0, "\"启动位置\" or \"WindowStartupLocation\" => window.WindowStartupLocation.ToString(),");
        Emit(0, "\"左侧位置\" or \"Left\" => double.IsNaN(window.Left) ? \"0\" : window.Left.ToString(\"R\", culture),");
        Emit(0, "\"顶部位置\" or \"Top\" => double.IsNaN(window.Top) ? \"0\" : window.Top.ToString(\"R\", culture),");
        Emit(0, "\"启动状态\" or \"WindowState\" => window.WindowState.ToString(),");
        Emit(0, "\"窗口置顶\" or \"Topmost\" => window.Topmost.ToString(),");
        Emit(0, "\"在任务栏显示\" or \"ShowInTaskbar\" => window.ShowInTaskbar.ToString(),");
        Emit(0, "\"窗体透明度\" or \"Opacity\" => window.Opacity.ToString(\"R\", culture),");
        Emit(0, "\"主题\" or \"Theme\" => \"浅色\",");
        Emit(0, "_ => throw new InvalidOperationException($\"未知窗体属性：{property}。\"),");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_BindControl(string targetName, string sourceName, string property, string mode)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplControls.TryGetValue(sourceName, out FrameworkElement? source)) { Epl_WarnMissingControl(sourceName, \"绑定来源\"); return; }");
        Emit(0, "Action synchronize = () => Epl_SetControlProperty(targetName, property, Epl_GetControlProperty(sourceName, property));");
        Emit(0, "synchronize();");
        Emit(0, "switch (source)");
        Emit(0, "{");
        Push();
        Emit(0, "case TextBox textBox: textBox.TextChanged += (_, _) => synchronize(); break;");
        Emit(0, "case System.Windows.Controls.Primitives.RangeBase range: range.ValueChanged += (_, _) => synchronize(); break;");
        Emit(0, "case System.Windows.Controls.Primitives.ToggleButton toggle:");
        Emit(0, "{ toggle.Checked += (_, _) => synchronize(); toggle.Unchecked += (_, _) => synchronize(); break; }");
        Emit(0, "case System.Windows.Controls.Primitives.Selector selector: selector.SelectionChanged += (_, _) => synchronize(); break;");
        Emit(0, "case DatePicker datePicker: datePicker.SelectedDateChanged += (_, _) => synchronize(); break;");
        Emit(0, "case System.Windows.Controls.Calendar calendar: calendar.SelectedDatesChanged += (_, _) => synchronize(); break;");
        Emit(0, "default: if (mode == \"TwoWay\") throw new InvalidOperationException($\"控件 {sourceName} 不支持双向绑定。\"); break;");
        Pop();
        Emit(0, "}");
        Emit(0, "if (mode == \"TwoWay\")");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplControls.TryGetValue(targetName, out FrameworkElement? target)) { Epl_WarnMissingControl(targetName, \"绑定目标\"); return; }");
        Emit(0, "Action reverse = () => Epl_SetControlProperty(sourceName, property, Epl_GetControlProperty(targetName, property));");
        Emit(0, "switch (target)");
        Emit(0, "{");
        Push();
        Emit(0, "case TextBox textBox: textBox.TextChanged += (_, _) => reverse(); break;");
        Emit(0, "case System.Windows.Controls.Primitives.RangeBase range: range.ValueChanged += (_, _) => reverse(); break;");
        Emit(0, "case System.Windows.Controls.Primitives.ToggleButton toggle:");
        Emit(0, "{ toggle.Checked += (_, _) => reverse(); toggle.Unchecked += (_, _) => reverse(); break; }");
        Emit(0, "case System.Windows.Controls.Primitives.Selector selector: selector.SelectionChanged += (_, _) => reverse(); break;");
        Emit(0, "default: throw new InvalidOperationException($\"控件 {targetName} 不支持双向绑定。\");");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Grid Epl_CreateGrid(Grid grid, params FrameworkElement[] children)");
        Emit(0, "{");
        Push();
        Emit(0, "foreach (FrameworkElement child in children) Epl_AddGridChild(grid, child, -1, -1, 1, 1);");
        Emit(0, "return grid;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_AddGridChild(Grid grid, FrameworkElement child, int row, int column, int rowSpan, int columnSpan)");
        Emit(0, "{");
        Push();
        Emit(0, "int columns = Math.Max(1, grid.ColumnDefinitions.Count); int index = grid.Children.Count;");
        Emit(0, "int targetRow = row >= 0 ? row : index / columns; int targetColumn = column >= 0 ? column : index % columns;");
        Emit(0, "while (grid.RowDefinitions.Count < targetRow + rowSpan) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });");
        Emit(0, "while (grid.ColumnDefinitions.Count < targetColumn + columnSpan) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });");
        Emit(0, "Grid.SetRow(child, targetRow); Grid.SetColumn(child, targetColumn); Grid.SetRowSpan(child, rowSpan); Grid.SetColumnSpan(child, columnSpan); grid.Children.Add(child);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static DockPanel Epl_CreateDockPanel(bool lastChildFill, params FrameworkElement[] children)");
        Emit(0, "{");
        Push();
        Emit(0, "var panel = new DockPanel { LastChildFill = lastChildFill }; foreach (FrameworkElement child in children) { DockPanel.SetDock(child, Dock.Left); panel.Children.Add(child); } return panel;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Canvas Epl_CreateCanvas(params FrameworkElement[] children)");
        Emit(0, "{");
        Push();
        Emit(0, "var canvas = new Canvas(); for (int i = 0; i < children.Length; i++) { Canvas.SetLeft(children[i], i * 36); Canvas.SetTop(children[i], i * 24); canvas.Children.Add(children[i]); } return canvas;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_MountNestedControl(FrameworkElement parent, FrameworkElement child, string parentName, double x, double y, int parentTabIndex, int gridRow, int gridColumn, int gridRowSpan, int gridColumnSpan, Dock dock)");
        Emit(0, "{");
        Push();
        Emit(0, "switch (parent)");
        Emit(0, "{");
        Push();
        Emit(0, "case GroupBox groupWithPanel when groupWithPanel.Content is Panel panel:");
        Emit(0, "{ if (panel is Canvas canvas) { foreach (FrameworkElement placeholder in canvas.Children.OfType<FrameworkElement>().Where(element => Equals(element.Tag, \"EplStudioContainerPlaceholder\")).ToArray()) canvas.Children.Remove(placeholder); Canvas.SetLeft(child, x); Canvas.SetTop(child, y); } panel.Children.Add(child); break; }");
        Emit(0, "case GroupBox groupWithoutPanel: groupWithoutPanel.Content = child; break;");
        Emit(0, "case Expander expander: expander.Content = child; break;");
        Emit(0, "case Border border: border.Child = child; break;");
        Emit(0, "case Viewbox viewbox: viewbox.Child = child; break;");
        Emit(0, "case ScrollViewer viewer: viewer.Content = child; break;");
        Emit(0, "case Frame frame: frame.Content = child; break;");
        Emit(0, "case Grid grid: Epl_AddGridChild(grid, child, gridRow, gridColumn, gridRowSpan, gridColumnSpan); break;");
        Emit(0, "case DockPanel dockPanel: DockPanel.SetDock(child, dock); dockPanel.Children.Add(child); break;");
        Emit(0, "case TabControl tabs when parentTabIndex >= 0 && parentTabIndex < tabs.Items.Count && tabs.Items[parentTabIndex] is TabItem { Content: Canvas tabCanvas }:");
        Emit(0, "{ foreach (FrameworkElement placeholder in tabCanvas.Children.OfType<FrameworkElement>().Where(element => Equals(element.Tag, \"EplStudioContainerPlaceholder\")).ToArray()) tabCanvas.Children.Remove(placeholder); Canvas.SetLeft(child, x); Canvas.SetTop(child, y); tabCanvas.Children.Add(child); break; }");
        Emit(0, "case Panel panel:");
        Emit(0, "{");
        Push();
        Emit(0, "panel.Children.Add(child);");
        Emit(0, "if (panel is Canvas) { Canvas.SetLeft(child, x); Canvas.SetTop(child, y); }");
        Emit(0, "break;");
        Pop();
        Emit(0, "}");
        Emit(0, "default: throw new InvalidOperationException($\"控件 {parentName} 不支持嵌套子控件。\");");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static bool Epl_IsInteractiveElement(DependencyObject? element)");
        Emit(0, "{");
        Push();
        Emit(0, "while (element is not null)");
        Emit(0, "{");
        Push();
        Emit(0, "if (element is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.Primitives.Selector or System.Windows.Controls.Primitives.RangeBase) return true;");
        Emit(0, "element = element is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);");
        Pop();
        Emit(0, "}");
        Emit(0, "return false;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_FadeIn(string name, object? seconds)");
        Emit(0, "{");
        Push();
        Emit(0, "double duration = Convert.ToDouble(seconds, CultureInfo.CurrentCulture); if (!double.IsFinite(duration) || duration < 0 || duration > 30) throw new ArgumentOutOfRangeException(nameof(seconds), \"淡入时长必须在 0 到 30 秒之间。\");");
        Emit(0, "Window window = Epl_GetForm(name); window.Opacity = 0; window.Loaded += (_, _) => window.BeginAnimation(Window.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromSeconds(duration)));");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Action Epl_CreateWindowAction(string name, object? actionValue)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); string action = Convert.ToString(actionValue, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "return action switch { \"最小化\" => () => window.WindowState = WindowState.Minimized, \"最大化\" => () => window.WindowState = WindowState.Maximized, \"切换最大化\" => () => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, \"还原\" => () => window.WindowState = WindowState.Normal, \"隐藏\" => window.Hide, \"显示\" => () => { if (!window.IsVisible) window.Show(); window.WindowState = WindowState.Normal; window.Activate(); }, \"关闭\" => window.Close, \"退出\" => () => { EplExitRequested = true; Application.Current.Shutdown(); }, _ => throw new ArgumentException($\"不支持的窗体操作：{action}\", nameof(actionValue)) };");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_PerformWindowAction(string name, object? actionValue) => Epl_CreateWindowAction(name, actionValue)();");
        Emit(0, "private static void Epl_BindFormShortcut(string name, object? gestureValue, object? actionValue)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); string gestureText = Convert.ToString(gestureValue, CultureInfo.CurrentCulture) ?? string.Empty; string action = Convert.ToString(actionValue, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "if (System.ComponentModel.TypeDescriptor.GetConverter(typeof(System.Windows.Input.KeyGesture)).ConvertFromString(gestureText) is not System.Windows.Input.KeyGesture gesture) throw new ArgumentException($\"无效的窗体快捷键：{gestureText}\", nameof(gestureValue));");
        Emit(0, "Action perform = Epl_CreateWindowAction(name, action); var command = new System.Windows.Input.RoutedUICommand(action, action, typeof(Program)); window.CommandBindings.Add(new System.Windows.Input.CommandBinding(command, (_, _) => perform())); window.InputBindings.Add(new System.Windows.Input.KeyBinding(command, gesture));");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetFormIcon(string name, object? path)");
        Emit(0, "{");
        Push();
        Emit(0, "string iconPath = Convert.ToString(path, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "if (string.IsNullOrWhiteSpace(iconPath)) iconPath = Path.Combine(\"resources\", \"Icons\", \"EplStudio.ico\");");
        Emit(0, "string fullPath = Path.IsPathRooted(iconPath) ? iconPath : Path.Combine(AppContext.BaseDirectory, iconPath);");
        Emit(0, "if (!File.Exists(fullPath)) throw new FileNotFoundException($\"找不到窗体图标：{iconPath}\", fullPath);");
        Emit(0, "Epl_GetForm(name).Icon = BitmapFrame.Create(new Uri(Path.GetFullPath(fullPath), UriKind.Absolute));");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetStartup(bool enabled)");
        Emit(0, "{");
        Push();
        Emit(0, "if (enabled) WindowsStartupManager.EnableCurrentUser(); else WindowsStartupManager.DisableCurrentUser();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static bool Epl_EnsureSingleInstance()");
        Emit(0, "{");
        Push();
        Emit(0, "if (EplSingleInstanceMutex is not null) return true;");
        Emit(0, "string mutexIdentity = (Environment.ProcessPath ?? AppContext.BaseDirectory) + \"|\" + Environment.UserDomainName + \"|\" + Environment.UserName;");
        Emit(0, "string mutexName = \"Local\\\\EplStudio_\" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(mutexIdentity)))[..24];");
        Emit(0, "EplSingleInstanceMutex = new System.Threading.Mutex(initiallyOwned: true, mutexName, out bool createdNew);");
        Emit(0, "if (createdNew) return true;");
        Emit(0, "EplSingleInstanceMutex.Dispose(); EplSingleInstanceMutex = null; Environment.Exit(0); return false;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetStartupMinimized(string name, bool enabled) { if (enabled) Epl_GetForm(name).WindowState = WindowState.Minimized; }");
        Emit(0, "private static string Epl_GetWindowStatePath(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? \"EplStudio\"), \"WindowState\", Uri.EscapeDataString(name) + \".json\");");
        Emit(0, "private sealed record EplWindowPlacement(double Left, double Top, double Width, double Height);");
        Emit(0, "private static void Epl_RememberFormState(string name, bool enabled)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); string path = Epl_GetWindowStatePath(name);");
        Emit(0, "if (!enabled) { EplRememberedForms.Remove(name); return; }");
        Emit(0, "EplRememberedForms.Add(name);");
        Emit(0, "if (File.Exists(path) && System.Text.Json.JsonSerializer.Deserialize<EplWindowPlacement>(File.ReadAllText(path)) is { } saved && double.IsFinite(saved.Left) && double.IsFinite(saved.Top) && double.IsFinite(saved.Width) && double.IsFinite(saved.Height) && Math.Abs(saved.Left) < int.MaxValue && Math.Abs(saved.Top) < int.MaxValue && saved.Width >= window.MinWidth && saved.Height >= window.MinHeight && saved.Width < int.MaxValue && saved.Height < int.MaxValue)");
        Emit(0, "{");
        Push();
        Emit(0, "var savedRect = new System.Drawing.Rectangle((int)saved.Left, (int)saved.Top, (int)saved.Width, (int)saved.Height);");
        Emit(0, "if (System.Windows.Forms.Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(savedRect))) { window.WindowStartupLocation = WindowStartupLocation.Manual; window.Left = saved.Left; window.Top = saved.Top; window.Width = saved.Width; window.Height = saved.Height; }");
        Pop();
        Emit(0, "}");
        Emit(0, "if (EplRememberFormHooks.Add(name)) { window.LocationChanged += (_, _) => Epl_SaveWindowPlacement(name, window); window.SizeChanged += (_, _) => Epl_SaveWindowPlacement(name, window); window.Closing += (_, _) => Epl_SaveWindowPlacement(name, window); }");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SaveWindowPlacement(string name, Window window)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplRememberedForms.Contains(name) || window.WindowState != WindowState.Normal) return;");
        Emit(0, "string path = Epl_GetWindowStatePath(name); Directory.CreateDirectory(Path.GetDirectoryName(path)!);");
        Emit(0, "File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new EplWindowPlacement(window.Left, window.Top, window.Width, window.Height)));");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_CloseToTray(string name, bool enabled)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name);");
        Emit(0, "if (enabled && (EplTrayIcon is null || EplTrayMenu?.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Any() != true)) throw new InvalidOperationException(\"关闭时隐藏到托盘前，必须先启用系统托盘并添加至少一个自定义菜单项；建议添加显示窗口和退出应用入口。\");");
        Emit(0, "if (enabled) EplCloseToTrayForms.Add(name); else EplCloseToTrayForms.Remove(name);");
        Emit(0, "if (EplCloseBehaviorHookedForms.Add(name)) window.Closing += (_, e) => Epl_HandleWindowClosing(name, window, e);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_CloseConfirmation(string name, object? message)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); EplCloseConfirmationMessages[name] = Convert.ToString(message, CultureInfo.CurrentCulture) ?? \"确定要退出吗？\";");
        Emit(0, "if (EplCloseBehaviorHookedForms.Add(name)) window.Closing += (_, e) => Epl_HandleWindowClosing(name, window, e);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_HandleWindowClosing(string name, Window window, System.ComponentModel.CancelEventArgs e)");
        Emit(0, "{");
        Push();
        Emit(0, "if (EplExitRequested || e.Cancel) return;");
        Emit(0, "if (EplCloseConfirmationMessages.TryGetValue(name, out string? message) && MessageBox.Show(message, window.Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { e.Cancel = true; return; }");
        Emit(0, "if (EplCloseToTrayForms.Contains(name)) { e.Cancel = true; window.Hide(); }");
        Pop();
        Emit(0, "}");
        Emit(0, "private static System.Drawing.Icon Epl_CreateTrayIcon(object? iconPath)");
        Emit(0, "{");
        Push();
        Emit(0, "string iconName = Convert.ToString(iconPath, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;");
        Emit(0, "switch (iconName.ToLowerInvariant())");
        Emit(0, "{");
        Push();
        Emit(0, "case \"\": case \"default\": case \"application\": case \"默认\":");
        Emit(0, "if (File.Exists(EplApplicationIconPath)) return new System.Drawing.Icon(EplApplicationIconPath);");
        Emit(0, "string? entryAssemblyPath = System.Reflection.Assembly.GetEntryAssembly()?.Location;");
        Emit(0, "string? applicationExecutablePath = string.IsNullOrWhiteSpace(entryAssemblyPath) ? null : Path.ChangeExtension(entryAssemblyPath, \".exe\");");
        Emit(0, "if (!string.IsNullOrWhiteSpace(applicationExecutablePath) && File.Exists(applicationExecutablePath) && System.Drawing.Icon.ExtractAssociatedIcon(applicationExecutablePath) is System.Drawing.Icon entryAssemblyIcon) return entryAssemblyIcon;");
        Emit(0, "string? executablePath = Environment.ProcessPath;");
        Emit(0, "if (!string.IsNullOrWhiteSpace(executablePath) && !Path.GetFileNameWithoutExtension(executablePath).Equals(\"dotnet\", StringComparison.OrdinalIgnoreCase) && System.Drawing.Icon.ExtractAssociatedIcon(executablePath) is System.Drawing.Icon processIcon) return processIcon;");
        Emit(0, "return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();");
        Emit(0, "case \"information\": case \"info\": case \"信息\": return (System.Drawing.Icon)System.Drawing.SystemIcons.Information.Clone();");
        Emit(0, "case \"warning\": case \"警告\": return (System.Drawing.Icon)System.Drawing.SystemIcons.Warning.Clone();");
        Emit(0, "case \"error\": case \"错误\": return (System.Drawing.Icon)System.Drawing.SystemIcons.Error.Clone();");
        Emit(0, "case \"question\": case \"问题\": return (System.Drawing.Icon)System.Drawing.SystemIcons.Question.Clone();");
        Pop();
        Emit(0, "}");
        Emit(0, "string fullIconPath = Path.IsPathRooted(iconName) ? iconName : Path.Combine(AppContext.BaseDirectory, iconName);");
        Emit(0, "if (!File.Exists(fullIconPath)) throw new FileNotFoundException($\"找不到托盘图标：{iconName}\", fullIconPath);");
        Emit(0, "return new System.Drawing.Icon(fullIconPath);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetTrayIcon(object? iconPath)");
        Emit(0, "{");
        Push();
        Emit(0, "if (EplTrayIcon is null) throw new InvalidOperationException(\"请先启用系统托盘，再更换托盘图标。\");");
        Emit(0, "System.Drawing.Icon nextIcon = Epl_CreateTrayIcon(iconPath); System.Drawing.Icon? previousIcon = EplTrayOwnedIcon;");
        Emit(0, "try { EplTrayIcon.Icon = nextIcon; EplTrayOwnedIcon = nextIcon; }");
        Emit(0, "catch { nextIcon.Dispose(); throw; }");
        Emit(0, "previousIcon?.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static System.Windows.Forms.ContextMenuStrip Epl_GetTrayMenu() => EplTrayMenu ?? throw new InvalidOperationException(\"请先启用系统托盘，再配置右键菜单。\");");
        Emit(0, "private static void Epl_AddTrayMenuItem(object? text, Action action)");
        Emit(0, "{");
        Push();
        Emit(0, "string caption = Convert.ToString(text, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty; if (caption.Length == 0) throw new ArgumentException(\"托盘菜单项标题不能为空。\", nameof(text));");
        Emit(0, "ArgumentNullException.ThrowIfNull(action); Window window = EplTrayWindow ?? throw new InvalidOperationException(\"请先启用系统托盘，再配置右键菜单。\");");
        Emit(0, "var item = new System.Windows.Forms.ToolStripMenuItem(caption);");
        Emit(0, "item.Click += (_, _) => { if (!window.Dispatcher.HasShutdownStarted && !window.Dispatcher.HasShutdownFinished) window.Dispatcher.BeginInvoke(action); };");
        Emit(0, "Epl_GetTrayMenu().Items.Add(item);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_AddTrayMenuSeparator() => Epl_GetTrayMenu().Items.Add(new System.Windows.Forms.ToolStripSeparator());");
        Emit(0, "private static void Epl_ClearTrayMenu()");
        Emit(0, "{");
        Push();
        Emit(0, "System.Windows.Forms.ContextMenuStrip menu = Epl_GetTrayMenu();");
        Emit(0, "foreach (System.Windows.Forms.ToolStripItem item in menu.Items.Cast<System.Windows.Forms.ToolStripItem>().ToArray()) item.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_EnableTray(string name, object? tooltip, object? iconPath)");
        Emit(0, "{");
        Push();
        Emit(0, "Window window = Epl_GetForm(name); System.Drawing.Icon customIcon = Epl_CreateTrayIcon(iconPath);");
        Emit(0, "if (EplTrayIcon is not null) { EplTrayIcon.Visible = false; EplTrayIcon.Dispose(); EplTrayIcon.ContextMenuStrip?.Dispose(); EplTrayOwnedIcon?.Dispose(); EplTrayIcon = null; EplTrayMenu = null; EplTrayWindow = null; EplTrayOwnedIcon = null; }");
        Emit(0, "var menu = new System.Windows.Forms.ContextMenuStrip();");
        Emit(0, "string tip = Convert.ToString(tooltip, CultureInfo.CurrentCulture) ?? window.Title; if (tip.Length == 0) tip = window.Title; if (tip.Length > 63) tip = tip[..63];");
        Emit(0, "var trayIcon = new System.Windows.Forms.NotifyIcon { Icon = customIcon, Text = tip, ContextMenuStrip = menu, Visible = true };");
        Emit(0, "EplTrayIcon = trayIcon; EplTrayMenu = menu; EplTrayWindow = window; EplTrayOwnedIcon = customIcon;");
        Emit(0, "trayIcon.DoubleClick += (_, _) => { if (!window.IsVisible) window.Show(); window.WindowState = WindowState.Normal; window.Activate(); };");
        Emit(0, "window.Closed += (_, _) => { trayIcon.Visible = false; trayIcon.Dispose(); menu.Dispose(); if (ReferenceEquals(EplTrayIcon, trayIcon)) { EplTrayOwnedIcon?.Dispose(); EplTrayOwnedIcon = null; EplTrayMenu = null; EplTrayWindow = null; EplTrayIcon = null; } };");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_LogUnhandledException(Exception exception)");
        Emit(0, "{");
        Push();
        Emit(0, "string fileName = $\"EplStudio-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log\";");
        Emit(0, "string logText = $\"[{DateTime.Now:O}] {exception}{Environment.NewLine}{Environment.NewLine}\";");
        Emit(0, "string logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), \"EplStudio\", \"Logs\");");
        Emit(0, "string logPath = Path.Combine(logDirectory, fileName);");
        Emit(0, "try");
        Emit(0, "{");
        Push();
        Emit(0, "Directory.CreateDirectory(logDirectory);");
        Emit(0, "File.AppendAllText(logPath, logText, new UTF8Encoding(false));");
        Emit(0, "return logPath;");
        Pop();
        Emit(0, "}");
        Emit(0, "catch (Exception logException)");
        Emit(0, "{");
        Push();
        Emit(0, "string fallbackPath = Path.Combine(Path.GetTempPath(), fileName);");
        Emit(0, "try");
        Emit(0, "{");
        Push();
        Emit(0, "File.AppendAllText(fallbackPath, logText, new UTF8Encoding(false));");
        Emit(0, "return fallbackPath;");
        Pop();
        Emit(0, "}");
        Emit(0, "catch (Exception fallbackException)");
        Emit(0, "{");
        Push();
        Emit(0, "return $\"无法写入运行日志：{logException.Message}；备用日志也写入失败：{fallbackException.Message}\";");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static OpcUaClientComponent Epl_GetOpcUaClient(string name) => EplOpcUaClients.TryGetValue(name, out OpcUaClientComponent? client) ? client : throw new InvalidOperationException($\"找不到 OPC UA 客户端：{name}\");");
        Emit(0, "private static CipTagComponent Epl_GetCipClient(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplCipClients.TryGetValue(name, out CipTagComponent? client)) throw new InvalidOperationException($\"找不到通讯组件：{name}\");");
        Emit(0, "return client;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_CipRequireString(object? value) => value is string text ? text : throw new InvalidCastException(\"STRING 写入值必须是文本。\");");
        Emit(0, "private static void Epl_CipWriteInt16(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteInt16Tag(tag, Convert.ToInt16(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteBool(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteBoolTag(tag, Convert.ToBoolean(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteByte(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteByteTag(tag, Convert.ToByte(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteSInt8(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteSInt8Tag(tag, Convert.ToSByte(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteUInt16(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteUInt16Tag(tag, Convert.ToUInt16(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteInt32(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteInt32Tag(tag, Convert.ToInt32(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteInt64(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteInt64Tag(tag, Convert.ToInt64(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteSingle(string clientName, string tag, object? value) => Epl_GetCipClient(clientName).WriteSingleTag(tag, Convert.ToSingle(value, CultureInfo.CurrentCulture));");
        Emit(0, "private static void Epl_CipWriteString(string clientName, string tag, object? value, string? encodingName, object? capacity)");
        Emit(0, "{");
        Push();
        Emit(0, "if (capacity == null) Epl_GetCipClient(clientName).WriteStringTag(tag, Epl_CipRequireString(value), encodingName ?? \"UTF-8\");");
        Emit(0, "else Epl_GetCipClient(clientName).WriteStringTag(tag, Epl_CipRequireString(value), encodingName ?? \"UTF-8\", Convert.ToInt32(capacity, CultureInfo.CurrentCulture));");
        Pop();
        Emit(0, "}");
        Emit(0, "private static TcpServerComponent Epl_GetTcpServer(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is TcpServerComponent server ? server : throw new InvalidOperationException($\"找不到 TCP 服务器：{name}\");");
        Emit(0, "private static TcpClientComponent Epl_GetTcpClient(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is TcpClientComponent client ? client : throw new InvalidOperationException($\"找不到 TCP 客户端：{name}\");");
        Emit(0, "private static OmronFinsUdpComponent Epl_GetOmronFinsUdp(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is OmronFinsUdpComponent udp ? udp : throw new InvalidOperationException($\"找不到欧姆龙 FINS/UDP 组件：{name}\");");
        Emit(0, "private static OmronFinsTcpComponent Epl_GetOmronFinsTcp(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is OmronFinsTcpComponent tcp ? tcp : throw new InvalidOperationException($\"找不到欧姆龙 FINS/TCP 组件：{name}\");");
        Emit(0, "private static WebSocketClientComponent Epl_GetWebSocketClient(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is WebSocketClientComponent client ? client : throw new InvalidOperationException($\"找不到 WebSocket 客户端：{name}\");");
        Emit(0, "private static WebSocketServerComponent Epl_GetWebSocketServer(string name) => EplTcpComponents.TryGetValue(name, out IDisposable? component) && component is WebSocketServerComponent server ? server : throw new InvalidOperationException($\"找不到 WebSocket 服务端：{name}\");");
        Emit(0, "private static SerialPortComponent Epl_GetSerialPort(string name) => EplSerialPorts.TryGetValue(name, out SerialPortComponent? serialPort) ? serialPort : throw new InvalidOperationException($\"找不到串口组件：{name}\");");
        Emit(0, "private static CanBusComponent Epl_GetCanBus(string name) => EplCanBuses.TryGetValue(name, out CanBusComponent? canBus) ? canBus : throw new InvalidOperationException($\"找不到 CAN 组件：{name}\");");
        Emit(0, "private static ModbusComponent Epl_GetModbus(string name) => EplModbusComponents.TryGetValue(name, out ModbusComponent? modbus) ? modbus : throw new InvalidOperationException($\"找不到 Modbus 组件：{name}\");");
        Emit(0, "private static MqttComponent Epl_GetMqtt(string name) => EplMqttComponents.TryGetValue(name, out MqttComponent? mqtt) ? mqtt : throw new InvalidOperationException($\"找不到 MQTT 组件：{name}\");");
        Emit(0, "private static OpenCvComponent Epl_GetOpenCv(string name) => EplOpenCvComponents.TryGetValue(name, out OpenCvComponent? openCv) ? openCv : throw new InvalidOperationException($\"找不到 OpenCV 组件：{name}\");");
        Emit(0, "private static global::EplStudio.Runtime.Imaging.CameraCaptureComponent Epl_GetCameraCapture(string name) => EplCameraCaptureComponents.TryGetValue(name, out global::EplStudio.Runtime.Imaging.CameraCaptureComponent? camera) ? camera : throw new InvalidOperationException($\"找不到摄像头组件：{name}\");");
        Emit(0, "private static TimerComponent Epl_GetTimer(string name) => EplTimers.TryGetValue(name, out TimerComponent? timer) ? timer : throw new InvalidOperationException($\"找不到定时器：{name}\");");
        Emit(0, "private static FileWatcherComponent Epl_GetFileWatcher(string name) => EplFileWatchers.TryGetValue(name, out FileWatcherComponent? watcher) ? watcher : throw new InvalidOperationException($\"找不到文件监视器：{name}\");");
        Emit(0, "private static FileManagerComponent Epl_GetFileManager(string name) => EplFileManagers.TryGetValue(name, out FileManagerComponent? manager) ? manager : throw new InvalidOperationException($\"找不到文件管理器：{name}\");");
        Emit(0, "private static global::EplStudio.Runtime.Database.DatabaseConnectionProfile Epl_GetDatabaseConnection(string name) => EplDatabaseConnections.TryGetValue(name, out global::EplStudio.Runtime.Database.DatabaseConnectionProfile? profile) ? profile : throw new InvalidOperationException($\"找不到数据库连接资料：{name}\");");
        Emit(0, "private static void Epl_FormClosed(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "EplClosedForms.Add(name);");
        Emit(0, "foreach (string key in EplControls.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "FrameworkElement control = EplControls[key];");
        Emit(0, "EplControls.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplControls.TryGetValue(alias, out FrameworkElement? aliasControl) && ReferenceEquals(aliasControl, control)) EplControls.Remove(alias);");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplOpcUaClients.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "OpcUaClientComponent client = EplOpcUaClients[key];");
        Emit(0, "EplOpcUaClients.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplOpcUaClients.TryGetValue(alias, out OpcUaClientComponent? aliasClient) && ReferenceEquals(aliasClient, client)) EplOpcUaClients.Remove(alias);");
        Emit(0, "client.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplCipClients.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "CipTagComponent client = EplCipClients[key];");
        Emit(0, "EplCipClients.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplCipClients.TryGetValue(alias, out CipTagComponent? aliasClient) && ReferenceEquals(aliasClient, client)) EplCipClients.Remove(alias);");
        Emit(0, "client.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplTcpComponents.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "IDisposable component = EplTcpComponents[key];");
        Emit(0, "EplTcpComponents.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplTcpComponents.TryGetValue(alias, out IDisposable? aliasComponent) && ReferenceEquals(aliasComponent, component)) EplTcpComponents.Remove(alias);");
        Emit(0, "component.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplSerialPorts.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "SerialPortComponent serialPort = EplSerialPorts[key];");
        Emit(0, "EplSerialPorts.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplSerialPorts.TryGetValue(alias, out SerialPortComponent? aliasSerialPort) && ReferenceEquals(aliasSerialPort, serialPort)) EplSerialPorts.Remove(alias);");
        Emit(0, "serialPort.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplCanBuses.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "CanBusComponent canBus = EplCanBuses[key];");
        Emit(0, "EplCanBuses.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplCanBuses.TryGetValue(alias, out CanBusComponent? aliasCanBus) && ReferenceEquals(aliasCanBus, canBus)) EplCanBuses.Remove(alias);");
        Emit(0, "canBus.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplModbusComponents.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "ModbusComponent modbus = EplModbusComponents[key];");
        Emit(0, "EplModbusComponents.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplModbusComponents.TryGetValue(alias, out ModbusComponent? aliasModbus) && ReferenceEquals(aliasModbus, modbus)) EplModbusComponents.Remove(alias);");
        Emit(0, "modbus.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplMqttComponents.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "MqttComponent mqtt = EplMqttComponents[key];");
        Emit(0, "EplMqttComponents.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplMqttComponents.TryGetValue(alias, out MqttComponent? aliasMqtt) && ReferenceEquals(aliasMqtt, mqtt)) EplMqttComponents.Remove(alias);");
        Emit(0, "mqtt.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplOpenCvComponents.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "OpenCvComponent openCv = EplOpenCvComponents[key];");
        Emit(0, "EplOpenCvComponents.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplOpenCvComponents.TryGetValue(alias, out OpenCvComponent? aliasOpenCv) && ReferenceEquals(aliasOpenCv, openCv)) EplOpenCvComponents.Remove(alias);");
        Emit(0, "openCv.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplCameraCaptureComponents.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "global::EplStudio.Runtime.Imaging.CameraCaptureComponent camera = EplCameraCaptureComponents[key];");
        Emit(0, "EplCameraCaptureComponents.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplCameraCaptureComponents.TryGetValue(alias, out global::EplStudio.Runtime.Imaging.CameraCaptureComponent? aliasCamera) && ReferenceEquals(aliasCamera, camera)) EplCameraCaptureComponents.Remove(alias);");
        Emit(0, "camera.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplFileWatchers.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "FileWatcherComponent watcher = EplFileWatchers[key];");
        Emit(0, "EplFileWatchers.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplFileWatchers.TryGetValue(alias, out FileWatcherComponent? aliasWatcher) && ReferenceEquals(aliasWatcher, watcher)) EplFileWatchers.Remove(alias);");
        Emit(0, "watcher.Dispose();");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplFileManagers.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "FileManagerComponent manager = EplFileManagers[key];");
        Emit(0, "EplFileManagers.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplFileManagers.TryGetValue(alias, out FileManagerComponent? aliasManager) && ReferenceEquals(aliasManager, manager)) EplFileManagers.Remove(alias);");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplDatabaseConnections.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "global::EplStudio.Runtime.Database.DatabaseConnectionProfile profile = EplDatabaseConnections[key]; EplDatabaseConnections.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..]; if (EplDatabaseConnections.TryGetValue(alias, out global::EplStudio.Runtime.Database.DatabaseConnectionProfile? aliasProfile) && ReferenceEquals(aliasProfile, profile)) EplDatabaseConnections.Remove(alias);");
        Pop();
        Emit(0, "}");
        Emit(0, "foreach (string key in EplTimers.Keys.Where(key => key.StartsWith(name + \".\", StringComparison.Ordinal)).ToArray())");
        Emit(0, "{");
        Push();
        Emit(0, "TimerComponent timer = EplTimers[key];");
        Emit(0, "EplTimers.Remove(key);");
        Emit(0, "string alias = key[(name.Length + 1)..];");
        Emit(0, "if (EplTimers.TryGetValue(alias, out TimerComponent? aliasTimer) && ReferenceEquals(aliasTimer, timer)) EplTimers.Remove(alias);");
        Emit(0, "timer.Dispose();");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_ShowForm(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplForms.TryGetValue(name, out Window? window)) throw new InvalidOperationException($\"找不到窗体：{name}\");");
        Emit(0, "if (EplClosedForms.Remove(name))");
        Emit(0, "{");
        Push();
        Emit(0, "window = EplFormFactories[name]();");
        Emit(0, "EplForms[name] = window;");
        Pop();
        Emit(0, "}");
        Emit(0, "if (!window.IsVisible)");
        Emit(0, "{");
        Push();
        Emit(0, $"Window mainWindow = EplForms[{Literal(mainFormName)}];");
        Emit(0, "if (!ReferenceEquals(window, mainWindow))");
        Emit(0, "{");
        Push();
        Emit(0, "Window? owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive && !ReferenceEquals(candidate, window));");
        Emit(0, "owner ??= mainWindow;");
        Emit(0, "for (Window? ancestor = owner; ancestor is not null; ancestor = ancestor.Owner)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!ReferenceEquals(ancestor, window)) continue;");
        Emit(0, "owner = mainWindow;");
        Emit(0, "break;");
        Pop();
        Emit(0, "}");
        Emit(0, "window.Owner = owner;");
        Pop();
        Emit(0, "}");
        Emit(0, "window.Show();");
        Pop();
        Emit(0, "}");
        Emit(0, "window.Activate();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_HideForm(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplForms.TryGetValue(name, out Window? window)) throw new InvalidOperationException($\"找不到窗体：{name}\");");
        Emit(0, "window.Hide();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_CloseForm(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplForms.TryGetValue(name, out Window? window)) throw new InvalidOperationException($\"找不到窗体：{name}\");");
        Emit(0, "if (EplClosedForms.Contains(name)) return;");
        Emit(0, "window.Close();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_WarnRuntimeIssue(string message)");
        Emit(0, "{");
        Push();
        Emit(0, "if (!EplReportedRuntimeIssues.Add(message)) return;");
        Emit(0, "System.Diagnostics.Debug.WriteLine(\"[EPL] \" + message);");
        Emit(0, "System.Diagnostics.Trace.WriteLine(\"[EPL] \" + message);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_WarnMissingControl(string name, string action) => Epl_WarnRuntimeIssue($\"找不到控件：{name}（{action}）。已跳过本次调用；请检查窗体设计器中的控件名，或重新保存窗体以刷新控件列表。\");");
        Emit(0, "private static void Epl_EnsureControlFormCreated(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "int separator = name.IndexOf('.');");
        Emit(0, "if (separator <= 0) return;");
        Emit(0, "string formName = name[..separator];");
        Emit(0, "if (!EplClosedForms.Contains(formName)) return;");
        Emit(0, "if (!EplFormFactories.TryGetValue(formName, out Func<Window>? factory)) { Epl_WarnRuntimeIssue($\"找不到窗体：{formName}。已跳过本次调用；请检查 project.json 的 FormNames 与 forms 目录。\"); return; }");
        Emit(0, "Window window = factory();");
        Emit(0, "EplForms[formName] = window;");
        Emit(0, "EplClosedForms.Remove(formName);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static MediaElement Epl_GetMediaElement(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) throw new InvalidOperationException($\"找不到媒体控件：{name}\");");
        Emit(0, "return control as MediaElement ?? throw new InvalidOperationException($\"控件 {name} 不是 MediaElement。\");");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetMediaSource(string name, object? pathValue)");
        Emit(0, "{");
        Push();
        Emit(0, "string path = Convert.ToString(pathValue, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException(\"媒体文件路径不能为空。\", nameof(pathValue));");
        Emit(0, "string fullPath = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));");
        Emit(0, "if (!File.Exists(fullPath)) throw new FileNotFoundException($\"找不到媒体文件：{fullPath}\", fullPath);");
        Emit(0, "Epl_GetMediaElement(name).Source = new Uri(fullPath, UriKind.Absolute);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static InkCanvas Epl_GetInkCanvas(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) throw new InvalidOperationException($\"找不到墨迹画布：{name}\");");
        Emit(0, "return control as InkCanvas ?? throw new InvalidOperationException($\"控件 {name} 不是 InkCanvas。\");");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_GetControlText(string name)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) { Epl_WarnMissingControl(name, \"读取文本\"); return string.Empty; }");
        Emit(0, "return control switch");
        Emit(0, "{");
        Push();
        Emit(0, "TextBox textBox => textBox.Text,");
        Emit(0, "RichTextBox richTextBox => new System.Windows.Documents.TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Text,");
        Emit(0, "PasswordBox passwordBox => passwordBox.Password,");
        Emit(0, "ComboBox comboBox when comboBox.IsEditable => comboBox.Text,");
        Emit(0, "DatePicker datePicker => datePicker.SelectedDate?.ToString(\"d\", CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "System.Windows.Controls.Calendar calendar => calendar.SelectedDate?.ToString(\"d\", CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "Image image => image.Source?.ToString() ?? string.Empty,");
        Emit(0, "TextBlock textBlock => textBlock.Text,");
        Emit(0, "ButtonBase button => Epl_GetButtonText(button),");
        Emit(0, "GroupBox group => Convert.ToString(group.Header, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "Expander expander => Convert.ToString(expander.Header, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "StatusBar statusBar => string.Join(\" | \", statusBar.Items.OfType<StatusBarItem>().Select(item => Convert.ToString(item.Content, CultureInfo.CurrentCulture) ?? string.Empty)),");
        Emit(0, "ContentControl content => Convert.ToString(content.Content, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "System.Windows.Controls.Primitives.Selector selector => Convert.ToString(selector.SelectedItem, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "TreeView treeView => Convert.ToString((treeView.SelectedItem as TreeViewItem)?.Header ?? treeView.SelectedItem, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "System.Windows.Controls.Primitives.RangeBase range => Convert.ToString(range.Value, CultureInfo.CurrentCulture) ?? string.Empty,");
        Emit(0, "_ => string.Empty,");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static object? Epl_GetControlProperty(string name, string property)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) { Epl_WarnMissingControl(name, \"读取属性\"); return null; }");
        Emit(0, "return property switch");
        Emit(0, "{");
        Push();
        Emit(0, "\"Text\" => Epl_GetControlText(name),");
        Emit(0, "\"Background\" when control is Control controlElement => controlElement.Background,");
        Emit(0, "\"Foreground\" when control is Control controlElement => controlElement.Foreground,");
        Emit(0, "\"IsEnabled\" => control.IsEnabled,");
        Emit(0, "\"IsVisible\" => control.Visibility == Visibility.Visible,");
        Emit(0, "\"ToolTip\" => control.ToolTip,");
        Emit(0, "\"Background\" when control is System.Windows.Controls.TextBlock textBlock => textBlock.Background,");
        Emit(0, "\"Foreground\" when control is System.Windows.Controls.TextBlock textBlock => textBlock.Foreground,");
        Emit(0, "\"Background\" when control is System.Windows.Controls.Border border => border.Background,");
        Emit(0, "\"BorderBrush\" when control is Control controlElement => controlElement.BorderBrush,");
        Emit(0, "\"BorderBrush\" when control is System.Windows.Controls.Border border => border.BorderBrush,");
        Emit(0, "\"Width\" => control.Width,");
        Emit(0, "\"Height\" => control.Height,");
        Emit(0, "\"Opacity\" => control.Opacity,");
        Emit(0, "\"FontSize\" when control is Control controlElement => controlElement.FontSize,");
        Emit(0, "\"FontSize\" when control is System.Windows.Controls.TextBlock textBlock => textBlock.FontSize,");
        Emit(0, "\"FontWeight\" when control is Control controlElement => Epl_GetFontWeight(controlElement.FontWeight),");
        Emit(0, "\"FontWeight\" when control is System.Windows.Controls.TextBlock textBlock => Epl_GetFontWeight(textBlock.FontWeight),");
        Emit(0, "\"Minimum\" when control is System.Windows.Controls.Primitives.RangeBase range => range.Minimum,");
        Emit(0, "\"Maximum\" when control is System.Windows.Controls.Primitives.RangeBase range => range.Maximum,");
        Emit(0, "\"IsReadOnly\" when control is System.Windows.Controls.Primitives.TextBoxBase textBoxBase => textBoxBase.IsReadOnly,");
        Emit(0, "\"IsReadOnly\" when control is System.Windows.Controls.DataGrid dataGrid => dataGrid.IsReadOnly,");
        Emit(0, "\"Visibility\" => control.Visibility.ToString(),");
        Emit(0, "\"ItemsSource\" when control is System.Windows.Controls.ItemsControl itemsControl => itemsControl.ItemsSource,");
        if (HasTrendChart)
        {
            Emit(0, "\"Value\" when control is EplTrendChart trendChart => trendChart.GetProperty(property),");
            Emit(0, "\"CurrentValue\" or \"ElapsedSeconds\" or \"SampleCount\" or \"SeriesName\" or \"Unit\" or \"MinValue\" or \"MaxValue\" or \"TimeWindowSeconds\" or \"ValueTickInterval\" or \"TimeTickIntervalSeconds\" or \"LineColor\" or \"GridColor\" or \"AxisColor\" or \"PlotBackground\" or \"SurfaceColor\" or \"BorderColor\" or \"StrokeThickness\" or \"StrokeDashArray\" or \"XAxisMode\" or \"InteractionMode\" or \"TimeFormat\" or \"ValueFormat\" or \"AutoScale\" or \"ShowLegend\" or \"LegendToggleEnabled\" or \"ShowEmptyHint\" or \"ShowMarkers\" or \"ShowCurrentValue\" or \"ZoomEnabled\" or \"MaximumSamples\" or \"SeriesNames\" or \"ExportCsv\" or \"IsZoomed\" when control is EplTrendChart trendChart => trendChart.GetProperty(property),");
        }
        Emit(0, "\"Value\" when control is System.Windows.Controls.Primitives.RangeBase range => range.Value,");
        Emit(0, "\"IsChecked\" when control is System.Windows.Controls.Primitives.ToggleButton toggle => toggle.IsChecked,");
        Emit(0, "\"IsExpanded\" when control is Expander expander => expander.IsExpanded,");
        Emit(0, "\"SelectedIndex\" when control is System.Windows.Controls.Primitives.Selector selector => selector.SelectedIndex,");
        Emit(0, "\"SelectedItem\" when control is System.Windows.Controls.Primitives.Selector selector => selector.SelectedItem,");
        Emit(0, "_ => throw new InvalidOperationException($\"控件 {name} 不支持属性 {property}。\"),");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetControlProperty(string name, string property, object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) { Epl_WarnMissingControl(name, \"设置属性\"); return; }");
        if (HasTrendChart) Emit(0, "if (control is EplTrendChart trendChart) { trendChart.SetProperty(property, value); return; }");
        Emit(0, "switch (property)");
        Emit(0, "{");
        Push();
        Emit(0, "case \"Text\": Epl_SetControlText(name, value); return;");
        Emit(0, "case \"Background\" when control is System.Windows.Controls.TextBlock textBlock: textBlock.Background = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"Foreground\" when control is System.Windows.Controls.TextBlock textBlock: textBlock.Foreground = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"Background\" when control is Control controlElement: controlElement.Background = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"Foreground\" when control is Control controlElement: controlElement.Foreground = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"IsEnabled\": control.IsEnabled = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"IsVisible\": control.Visibility = Convert.ToBoolean(value, CultureInfo.CurrentCulture) ? Visibility.Visible : Visibility.Collapsed; return;");
        Emit(0, "case \"ToolTip\": control.ToolTip = Convert.ToString(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"Width\": control.Width = Epl_ValidateLength(value, \"宽度\"); return;");
        Emit(0, "case \"Height\": control.Height = Epl_ValidateLength(value, \"高度\"); return;");
        Emit(0, "case \"Opacity\": control.Opacity = Epl_ValidateOpacity(value); return;");
        Emit(0, "case \"FontSize\" when control is Control controlElement: controlElement.FontSize = Epl_ValidateFontSize(value); return;");
        Emit(0, "case \"FontSize\" when control is System.Windows.Controls.TextBlock textBlock: textBlock.FontSize = Epl_ValidateFontSize(value); return;");
        Emit(0, "case \"FontWeight\" when control is Control controlElement: controlElement.FontWeight = Epl_ParseFontWeight(value); return;");
        Emit(0, "case \"FontWeight\" when control is System.Windows.Controls.TextBlock textBlock: textBlock.FontWeight = Epl_ParseFontWeight(value); return;");
        Emit(0, "case \"Minimum\" when control is System.Windows.Controls.Primitives.RangeBase range: range.Minimum = Convert.ToDouble(value, CultureInfo.CurrentCulture); if (range.Maximum < range.Minimum) range.Maximum = range.Minimum; return;");
        Emit(0, "case \"Maximum\" when control is System.Windows.Controls.Primitives.RangeBase range: range.Maximum = Convert.ToDouble(value, CultureInfo.CurrentCulture); if (range.Minimum > range.Maximum) range.Minimum = range.Maximum; return;");
        Emit(0, "case \"IsReadOnly\" when control is System.Windows.Controls.Primitives.TextBoxBase textBoxBase: textBoxBase.IsReadOnly = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"IsReadOnly\" when control is System.Windows.Controls.DataGrid dataGrid: dataGrid.IsReadOnly = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"Visibility\": control.Visibility = Epl_ParseVisibility(value); return;");
        Emit(0, "case \"Background\" when control is System.Windows.Controls.Border border: border.Background = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"BorderBrush\" when control is Control controlElement: controlElement.BorderBrush = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"BorderBrush\" when control is System.Windows.Controls.Border border: border.BorderBrush = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"BorderThickness\" when control is Control controlElement: controlElement.BorderThickness = Epl_ParseThickness(value); return;");
        Emit(0, "case \"BorderThickness\" when control is System.Windows.Controls.Border border: border.BorderThickness = Epl_ParseThickness(value); return;");
        Emit(0, "case \"Value\" when control is System.Windows.Controls.Primitives.RangeBase range: range.Value = Math.Clamp(Convert.ToDouble(value, CultureInfo.CurrentCulture), range.Minimum, range.Maximum); return;");
        Emit(0, "case \"IsChecked\" when control is System.Windows.Controls.Primitives.ToggleButton toggle: toggle.IsChecked = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"IsExpanded\" when control is Expander expander: expander.IsExpanded = Convert.ToBoolean(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"SelectedIndex\" when control is System.Windows.Controls.Primitives.Selector selector: selector.SelectedIndex = Convert.ToInt32(value, CultureInfo.CurrentCulture); return;");
        Emit(0, "case \"SelectedItem\" when control is System.Windows.Controls.Primitives.Selector selector: selector.SelectedItem = value; return;");
        Emit(0, "case \"ItemsSource\" when control is System.Windows.Controls.ItemsControl itemsControl: itemsControl.ItemsSource = value is null ? null : (value as System.Collections.IEnumerable ?? throw new ArgumentException(\"选项必须是可枚举集合。\", nameof(value))); return;");
        Emit(0, "case \"AddPoint\" when control is System.Windows.Shapes.Polyline curve: Epl_AddPolylinePoint(curve, value); return;");
        Emit(0, "case \"ClearPoints\" when control is System.Windows.Shapes.Polyline curve: curve.Points.Clear(); return;");
        Emit(0, "case \"Fill\" when control is System.Windows.Shapes.Shape shape: shape.Fill = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"Stroke\" when control is System.Windows.Shapes.Shape shape: shape.Stroke = (Brush)new BrushConverter().ConvertFromString(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)!; return;");
        Emit(0, "case \"StrokeThickness\" when control is System.Windows.Shapes.Shape shape: shape.StrokeThickness = Epl_ValidateStrokeThickness(value); return;");
        Emit(0, "case \"StrokeDashArray\" when control is System.Windows.Shapes.Shape shape: shape.StrokeDashArray = Epl_ParseStrokeDashArray(value); return;");
        Emit(0, "default: throw new InvalidOperationException($\"控件 {name} 不支持设置属性 {property}。\");");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static string Epl_GetFontWeight(FontWeight weight)");
        Emit(0, "{");
        Push();
        Emit(0, "if (weight == FontWeights.Bold) return \"Bold\";");
        Emit(0, "if (weight == FontWeights.SemiBold) return \"SemiBold\";");
        Emit(0, "if (weight == FontWeights.Light) return \"Light\";");
        Emit(0, "if (weight == FontWeights.Thin) return \"Thin\";");
        Emit(0, "return \"Normal\";");
        Pop();
        Emit(0, "}");
        Emit(0, "private static FontWeight Epl_ParseFontWeight(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string text = (Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty).Trim();");
        Emit(0, "return text switch");
        Emit(0, "{");
        Push();
        Emit(0, "\"Bold\" or \"bold\" or \"粗\" or \"粗体\" => FontWeights.Bold,");
        Emit(0, "\"SemiBold\" or \"semibold\" or \"半粗\" => FontWeights.SemiBold,");
        Emit(0, "\"Light\" or \"light\" or \"细\" => FontWeights.Light,");
        Emit(0, "\"Thin\" or \"thin\" or \"极细\" => FontWeights.Thin,");
        Emit(0, "\"Normal\" or \"normal\" or \"常规\" or \"\" => FontWeights.Normal,");
        Emit(0, "_ => throw new ArgumentException(\"字重只支持 Normal/Bold/SemiBold/Light/Thin。\", nameof(value)),");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static double Epl_ValidateLength(object? value, string propertyName)");
        Emit(0, "{");
        Push();
        Emit(0, "double length = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(length) || length is < 0 or > 100000) throw new ArgumentOutOfRangeException(nameof(value), $\"{propertyName}必须在 0 到 100000 之间。\");");
        Emit(0, "return length;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static double Epl_ValidateOpacity(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "double opacity = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(opacity) || opacity is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(value), \"透明度必须在 0 到 1 之间。\");");
        Emit(0, "return opacity;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static double Epl_ValidateFontSize(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "double size = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(size) || size is < 6 or > 200) throw new ArgumentOutOfRangeException(nameof(value), \"字号必须在 6 到 200 之间。\");");
        Emit(0, "return size;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Visibility Epl_ParseVisibility(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string text = (Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty).Trim();");
        Emit(0, "return text.ToLowerInvariant() switch");
        Emit(0, "{");
        Push();
        Emit(0, "\"visible\" or \"显示\" => Visibility.Visible,");
        Emit(0, "\"hidden\" or \"隐藏\" => Visibility.Hidden,");
        Emit(0, "\"collapsed\" or \"折叠\" or \"收起\" => Visibility.Collapsed,");
        Emit(0, "\"\" => Visibility.Visible,");
        Emit(0, "_ => throw new ArgumentException(\"可见性只支持 Visible/Hidden/Collapsed。\", nameof(value)),");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static Thickness Epl_ParseThickness(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? \"0\";");
        Emit(0, "string[] parts = text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);");
        Emit(0, "double[] numbers = parts.Select(part => Epl_ValidateLength(part, \"边框粗细\")).ToArray();");
        Emit(0, "return numbers.Length switch");
        Emit(0, "{");
        Push();
        Emit(0, "1 => new Thickness(numbers[0]),");
        Emit(0, "2 => new Thickness(numbers[0], numbers[1], numbers[0], numbers[1]),");
        Emit(0, "4 => new Thickness(numbers[0], numbers[1], numbers[2], numbers[3]),");
        Emit(0, "_ => throw new ArgumentException(\"边框粗细只支持 1、2 或 4 个数值。\", nameof(value)),");
        Pop();
        Emit(0, "};");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_AddPolylinePoint(System.Windows.Shapes.Polyline curve, object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "double y = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(y) || y < 0 || y > curve.Height) throw new ArgumentOutOfRangeException(nameof(value), \"曲线点必须位于绘图区高度范围内。\");");
        Emit(0, "const int maxPoints = 48;");
        Emit(0, "double step = curve.Width / (maxPoints - 1);");
        Emit(0, "PointCollection points = new(curve.Points);");
        Emit(0, "if (points.Count >= maxPoints) { points.RemoveAt(0); for (int i = 0; i < points.Count; i++) points[i] = new Point(Math.Max(0, points[i].X - step), points[i].Y); }");
        Emit(0, "double x = points.Count == 0 ? 0 : Math.Min(curve.Width, points[^1].X + step);");
        Emit(0, "points.Add(new Point(x, y)); curve.Points = points;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static double Epl_ValidateStrokeThickness(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "double thickness = Convert.ToDouble(value, CultureInfo.CurrentCulture);");
        Emit(0, "if (!double.IsFinite(thickness) || thickness is < 0 or > 12) throw new ArgumentOutOfRangeException(nameof(value), \"线条粗细必须在 0 到 12 之间。\");");
        Emit(0, "return thickness;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static DoubleCollection Epl_ParseStrokeDashArray(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "string style = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;");
        Emit(0, "return style switch { \"solid\" => new DoubleCollection(), \"dash\" => new DoubleCollection { 4, 2 }, \"dot\" => new DoubleCollection { 1, 2 }, _ => throw new ArgumentException(\"线型只支持 solid、dash 或 dot。\", nameof(value)) };");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetControlText(string name, object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(name);");
        Emit(0, "if (!EplControls.TryGetValue(name, out FrameworkElement? control)) { Epl_WarnMissingControl(name, \"设置文本\"); return; }");
        Emit(0, "string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;");
        Emit(0, "switch (control)");
        Emit(0, "{");
        Push();
        Emit(0, "case TextBox textBox: textBox.Text = text; break;");
        Emit(0, "case RichTextBox richTextBox: new System.Windows.Documents.TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Text = text; break;");
        Emit(0, "case PasswordBox passwordBox: passwordBox.Password = text; break;");
        Emit(0, "case ComboBox comboBox when comboBox.IsEditable: comboBox.Text = text; break;");
        Emit(0, "case DatePicker datePicker when string.IsNullOrWhiteSpace(text): datePicker.SelectedDate = null; break;");
        Emit(0, "case DatePicker datePicker when DateTime.TryParse(text, CultureInfo.CurrentCulture, out DateTime pickerDate): datePicker.SelectedDate = pickerDate; break;");
        Emit(0, "case System.Windows.Controls.Calendar calendar when string.IsNullOrWhiteSpace(text): calendar.SelectedDate = null; break;");
        Emit(0, "case System.Windows.Controls.Calendar calendar when DateTime.TryParse(text, CultureInfo.CurrentCulture, out DateTime calendarDate): calendar.SelectedDate = calendarDate; break;");
        Emit(0, "case Image image: image.Source = Epl_LoadImage(text); break;");
        Emit(0, "case TextBlock textBlock: textBlock.Text = text; break;");
        Emit(0, "case StatusBar statusBar when statusBar.Items.Count > 0 && statusBar.Items[0] is StatusBarItem firstItem: firstItem.Content = text; break;");
        Emit(0, "case StatusBar statusBar: statusBar.Items.Add(new StatusBarItem { Content = text }); break;");
        Emit(0, "case ButtonBase button when button.Content is Panel panel && panel.Children.OfType<AccessText>().FirstOrDefault() is AccessText label: label.Text = text; break;");
        Emit(0, "case ButtonBase button: button.Content = text; break;");
        Emit(0, "case GroupBox group: group.Header = text; break;");
        Emit(0, "case Expander expander: expander.Header = text; break;");
        Emit(0, "case ContentControl content: content.Content = text; break;");
        Emit(0, "case System.Windows.Controls.Primitives.Selector selector: selector.SelectedItem = text; break;");
        Emit(0, "case System.Windows.Controls.Primitives.RangeBase range when double.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out double number): range.Value = Math.Clamp(number, range.Minimum, range.Maximum); break;");
        Emit(0, "default: throw new InvalidOperationException($\"控件 {name} 不支持设置文本。\");");
        Pop();
        Emit(0, "}");
        Pop();
        Emit(0, "}");
        Emit(0, "private static long Epl_RefreshSqliteTablePage(string controlName, string databasePath, string tableName, int pageNumber, int pageSize, string sortColumn, bool descending, string filterColumn, string filterText)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(controlName);");
        Emit(0, "if (!EplControls.TryGetValue(controlName, out FrameworkElement? control)) { Epl_WarnMissingControl(controlName, \"刷新表格\"); return 0; }");
        Emit(0, "if (control is not System.Windows.Controls.DataGrid grid) throw new InvalidOperationException($\"控件 {controlName} 不是数据表格。\");");
        Emit(0, "if (grid.ItemsSource is System.Data.DataView currentView && currentView.Table.GetChanges() is not null) throw new InvalidOperationException(\"表格存在未提交的修改；请先提交或撤销后再翻页。\");");
        Emit(0, "string fullPath = Path.GetFullPath(Path.IsPathRooted(databasePath) ? databasePath : Path.Combine(AppContext.BaseDirectory, databasePath));");
        Emit(0, "var page = global::EplStudio.Runtime.Database.SqliteDataSource.ReadTablePage(fullPath, tableName, pageNumber, pageSize, sortColumn, descending, filterColumn, filterText);");
        Emit(0, "grid.AutoGenerateColumns = true;");
        Emit(0, "grid.Columns.Clear();");
        Emit(0, "grid.ItemsSource = page.Table.DefaultView;");
        Emit(0, "grid.IsReadOnly = true;");
        Emit(0, "grid.CanUserAddRows = false;");
        Emit(0, "grid.CanUserDeleteRows = false;");
        Emit(0, "grid.CanUserSortColumns = false;");
        Emit(0, "grid.SelectedIndex = grid.Items.Count == 0 ? -1 : 0;");
        Emit(0, "return page.TotalRows;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_RefreshSqliteTable(string controlName, string databasePath, string tableName, int maxRows)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(controlName);");
        Emit(0, "if (!EplControls.TryGetValue(controlName, out FrameworkElement? control)) { Epl_WarnMissingControl(controlName, \"刷新表格\"); return; }");
        Emit(0, "if (control is not System.Windows.Controls.DataGrid grid) throw new InvalidOperationException($\"控件 {controlName} 不是数据表格。\");");
        Emit(0, "if (grid.ItemsSource is System.Data.DataView currentView && currentView.Table.GetChanges() is not null) throw new InvalidOperationException(\"表格存在未提交的修改；请先提交或撤销后再刷新。\");");
        Emit(0, "string fullPath = Path.GetFullPath(Path.IsPathRooted(databasePath) ? databasePath : Path.Combine(AppContext.BaseDirectory, databasePath));");
        Emit(0, "var table = global::EplStudio.Runtime.Database.SqliteDataSource.ReadTable(fullPath, tableName, maxRows);");
        Emit(0, "int selectedIndex = grid.SelectedIndex;");
        Emit(0, "grid.AutoGenerateColumns = true;");
        Emit(0, "grid.Columns.Clear();");
        Emit(0, "grid.ItemsSource = table.DefaultView;");
        Emit(0, "grid.IsReadOnly = true;");
        Emit(0, "grid.CanUserAddRows = false;");
        Emit(0, "grid.CanUserDeleteRows = false;");
        Emit(0, "grid.SelectedIndex = grid.Items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, grid.Items.Count - 1);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static int Epl_RefreshCsvTable(string controlName, string fileManagerName, string path, int maxRows)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(controlName);");
        Emit(0, "if (!EplControls.TryGetValue(controlName, out FrameworkElement? control)) { Epl_WarnMissingControl(controlName, \"刷新 CSV 表格\"); return 0; }");
        Emit(0, "if (control is not DataGrid grid) throw new InvalidOperationException($\"控件 {controlName} 不是数据表格。\");");
        Emit(0, "if (grid.ItemsSource is DataView currentView && currentView.Table.GetChanges() is not null) throw new InvalidOperationException(\"表格存在未保存的修改；请先保存或撤销后再刷新。\");");
        Emit(0, "List<string[]> rows = Epl_GetFileManager(fileManagerName).ReadCsvBounded(path, maxRows);");
        Emit(0, "if (rows.Count == 0) throw new InvalidDataException(\"CSV 文件必须包含标题行。\");");
        Emit(0, "string[] headers = rows[0]; var uniqueHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var table = new DataTable();");
        Emit(0, "foreach (string header in headers) { if (string.IsNullOrWhiteSpace(header) || !uniqueHeaders.Add(header)) throw new InvalidDataException(\"CSV 标题列不能为空或重复。\"); table.Columns.Add(header, typeof(string)); }");
        Emit(0, "for (int rowIndex = 1; rowIndex < rows.Count; rowIndex++) { string[] row = rows[rowIndex]; if (row.Length != headers.Length) throw new InvalidDataException($\"CSV 第 {rowIndex + 1} 行列数与标题不一致。\"); table.Rows.Add(row); }");
        Emit(0, "grid.AutoGenerateColumns = true; grid.Columns.Clear(); grid.ItemsSource = table.DefaultView; grid.IsReadOnly = true; grid.CanUserAddRows = false; grid.CanUserDeleteRows = false; grid.CanUserSortColumns = true; grid.SelectedIndex = grid.Items.Count == 0 ? -1 : 0;");
        Emit(0, "return table.Rows.Count;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static DataView Epl_GetCsvGrid(string controlName)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(controlName);");
        Emit(0, "if (!EplControls.TryGetValue(controlName, out FrameworkElement? control) || control is not DataGrid grid || grid.ItemsSource is not DataView view) throw new InvalidOperationException($\"控件 {controlName} 尚未加载 CSV 表格。\");");
        Emit(0, "return view;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetCsvTableEditable(string controlName, bool editable)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_GetCsvGrid(controlName);");
        Emit(0, "DataGrid grid = (DataGrid)EplControls[controlName]; grid.IsReadOnly = !editable; grid.CanUserAddRows = editable; grid.CanUserDeleteRows = editable;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static int Epl_SaveCsvTable(string controlName, string fileManagerName, string path)");
        Emit(0, "{");
        Push();
        Emit(0, "DataView view = Epl_GetCsvGrid(controlName); DataGrid grid = (DataGrid)EplControls[controlName];");
        Emit(0, "if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true)) throw new InvalidOperationException(\"当前单元格输入无效，未保存表格。\");");
        Emit(0, "DataRow[] rows = view.Table.Rows.Cast<DataRow>().Where(row => row.RowState != DataRowState.Deleted).ToArray(); Epl_GetFileManager(fileManagerName).WriteCsv(path, rows.Select(row => row.ItemArray));");
        Emit(0, "view.Table.AcceptChanges(); grid.IsReadOnly = true; grid.CanUserAddRows = false; grid.CanUserDeleteRows = false; return rows.Length;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static int Epl_DiscardCsvTableChanges(string controlName, string fileManagerName, string path, int maxRows)");
        Emit(0, "{");
        Push();
        Emit(0, "if (EplControls.TryGetValue(controlName, out FrameworkElement? control) && control is DataGrid grid) { grid.CancelEdit(DataGridEditingUnit.Cell); grid.CancelEdit(DataGridEditingUnit.Row); grid.ItemsSource = null; }");
        Emit(0, "return Epl_RefreshCsvTable(controlName, fileManagerName, path, maxRows);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static (System.Windows.Controls.DataGrid Grid, string FullPath, System.Data.DataTable Table) Epl_GetSqliteGrid(string controlName, string databasePath)");
        Emit(0, "{");
        Push();
        Emit(0, "Epl_EnsureControlFormCreated(controlName);");
        Emit(0, "if (!EplControls.TryGetValue(controlName, out FrameworkElement? control) || control is not System.Windows.Controls.DataGrid grid) throw new InvalidOperationException($\"找不到数据表格控件：{controlName}\");");
        Emit(0, "if (grid.ItemsSource is not System.Data.DataView view) throw new InvalidOperationException(\"请先使用 SQLite刷新表格 加载数据。\");");
        Emit(0, "string fullPath = Path.GetFullPath(Path.IsPathRooted(databasePath) ? databasePath : Path.Combine(AppContext.BaseDirectory, databasePath));");
        Emit(0, "return (grid, fullPath, view.Table);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_SetSqliteTableEditable(string controlName, string databasePath, string tableName, bool editable)");
        Emit(0, "{");
        Push();
        Emit(0, "var target = Epl_GetSqliteGrid(controlName, databasePath);");
        Emit(0, "if (editable) global::EplStudio.Runtime.Database.SqliteDataSource.ValidateTableEditable(target.FullPath, tableName);");
        Emit(0, "target.Grid.CanUserAddRows = false;");
        Emit(0, "target.Grid.CanUserDeleteRows = editable;");
        Emit(0, "target.Grid.IsReadOnly = !editable;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static int Epl_CommitSqliteTableChanges(string controlName, string databasePath, string tableName)");
        Emit(0, "{");
        Push();
        Emit(0, "var target = Epl_GetSqliteGrid(controlName, databasePath);");
        Emit(0, "if (!target.Grid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true) || !target.Grid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true)) throw new InvalidOperationException(\"当前单元格输入无效，未提交表格更改。\");");
        Emit(0, "int changed = global::EplStudio.Runtime.Database.SqliteDataSource.ApplyTableChanges(target.FullPath, tableName, target.Table);");
        Emit(0, "target.Grid.IsReadOnly = true;");
        Emit(0, "target.Grid.CanUserDeleteRows = false;");
        Emit(0, "return changed;");
        Pop();
        Emit(0, "}");
        Emit(0, "private static void Epl_DiscardSqliteTableChanges(string controlName, string databasePath, string tableName, int maxRows)");
        Emit(0, "{");
        Push();
        Emit(0, "var target = Epl_GetSqliteGrid(controlName, databasePath);");
        Emit(0, "target.Grid.CancelEdit(System.Windows.Controls.DataGridEditingUnit.Cell);");
        Emit(0, "target.Grid.CancelEdit(System.Windows.Controls.DataGridEditingUnit.Row);");
        Emit(0, "target.Grid.ItemsSource = null;");
        Emit(0, "Epl_RefreshSqliteTable(controlName, target.FullPath, tableName, maxRows);");
        Pop();
        Emit(0, "}");
        Emit(0, "private static ushort[] ConvertStringWords(object? value)");
        Emit(0, "{");
        Push();
        Emit(0, "if (value is not System.Collections.IEnumerable source) throw new ArgumentException(\"FINS 写入字必须是整数数组。\", nameof(value));");
        Emit(0, "var words = new List<ushort>();");
        Emit(0, "foreach (object? item in source)");
        Emit(0, "{");
        Push();
        Emit(0, "words.Add(Convert.ToUInt16(item, CultureInfo.CurrentCulture));");
        Pop();
        Emit(0, "}");
        Emit(0, "if (words.Count > 199) throw new ArgumentOutOfRangeException(nameof(value), \"FINS 一次最多写入 199 个字。\");");
        Emit(0, "return words.ToArray();");
        Pop();
        Emit(0, "}");
        Emit(0, "private static DateTime? Epl_ParseDate(string text) => DateTime.TryParse(text, CultureInfo.CurrentCulture, out DateTime date) ? date : null;");
        Emit(0, "private static ImageSource? Epl_LoadImage(string path)");
        Emit(0, "{");
        Push();
        Emit(0, "if (string.IsNullOrWhiteSpace(path)) return null;");
        Emit(0, "string imagePath = Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path);");
        Emit(0, "if (!File.Exists(imagePath)) throw new FileNotFoundException($\"找不到图像资源：{path}\", imagePath);");
        Emit(0, "var bitmap = new BitmapImage();");
        Emit(0, "bitmap.BeginInit();");
        Emit(0, "bitmap.CacheOption = BitmapCacheOption.OnLoad;");
        Emit(0, "bitmap.UriSource = new Uri(Path.GetFullPath(imagePath), UriKind.Absolute);");
        Emit(0, "bitmap.EndInit();");
        Emit(0, "bitmap.Freeze();");
        Emit(0, "return bitmap;");
        Pop();
        Emit(0, "}");
        Emit(0, "");
    }

    private string TranspileFileDialogCall(CallNode call, bool save)
    {
        return WindowCall(call, 0, 3, args =>
        {
            static string AsText(string value) => $"Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty";
            string filter = args.Length > 0 ? AsText(args[0]) : Literal("所有文件 (*.*)|*.*");
            string title = args.Length > 1 ? AsText(args[1]) : Literal(save ? "保存文件" : "打开文件");
            string fileName = args.Length > 2 ? AsText(args[2]) : "string.Empty";
            return $"Epl_{(save ? "Save" : "Open")}FileDialog({filter}, {title}, {fileName})";
        });
    }

    private string TranspileNativeApiCall(CallNode call)
    {
        if (call.Args.Count < 3 || call.Args.Count % 2 == 0)
            throw new InvalidOperationException("API调用 语法：API调用(库名, 函数名, 返回类型, 参数类型, 参数值, …)；每个参数都要指定类型和值。");
        if (call.Args[0] is not StringNode || call.Args[1] is not StringNode || call.Args[2] is not StringNode)
            throw new InvalidOperationException("API调用 的库名、函数名和返回类型必须是字符串常量。");
        return $"NativeApiInvoker.Invoke({string.Join(", ", call.Args.Select(Expr))})";
    }

    private string WindowCall(CallNode call, int expectedArgumentCount, Func<string[], string> generate)
    {
        if (call.Args.Count != expectedArgumentCount)
            throw new InvalidOperationException($"命令“{call.Name}”需要 {expectedArgumentCount} 个参数，实际为 {call.Args.Count} 个。");
        return generate(call.Args.Select(Expr).ToArray());
    }

    private string WindowCall(CallNode call, int minArgumentCount, int maxArgumentCount, Func<string[], string> generate)
    {
        if (call.Args.Count < minArgumentCount || call.Args.Count > maxArgumentCount)
            throw new InvalidOperationException($"命令“{call.Name}”需要 {minArgumentCount} 到 {maxArgumentCount} 个参数，实际为 {call.Args.Count} 个。");
        return generate(call.Args.Select(Expr).ToArray());
    }

    private string TranspileCsvRefreshTableCall(CallNode call)
    {
        if (call.Args.Count is < 3 or > 4)
            throw new InvalidOperationException($"命令“{call.Name}”需要 3 到 4 个参数，实际为 {call.Args.Count} 个。");
        (string gridName, string fileManagerName) = ResolveCsvGridAndManager(call);
        return WindowCall(call, 3, 4, args =>
            $"Epl_RefreshCsvTable({Literal(gridName)}, {Literal(fileManagerName)}, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "1000")})");
    }

    private string TranspileCsvSetTableEditableCall(CallNode call)
    {
        if (call.Args.Count != 2)
            throw new InvalidOperationException($"命令“{call.Name}”需要 2 个参数，实际为 {call.Args.Count} 个。");
        string gridName = ResolveCsvGridTarget(call);
        return WindowCall(call, 2, args =>
            $"Epl_SetCsvTableEditable({Literal(gridName)}, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))");
    }

    private string TranspileCsvSaveTableCall(CallNode call)
    {
        if (call.Args.Count != 3)
            throw new InvalidOperationException($"命令“{call.Name}”需要 3 个参数，实际为 {call.Args.Count} 个。");
        (string gridName, string fileManagerName) = ResolveCsvGridAndManager(call);
        return WindowCall(call, 3, args =>
            $"Epl_SaveCsvTable({Literal(gridName)}, {Literal(fileManagerName)}, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty)");
    }

    private string TranspileCsvDiscardTableCall(CallNode call)
    {
        if (call.Args.Count is < 3 or > 4)
            throw new InvalidOperationException($"命令“{call.Name}”需要 3 到 4 个参数，实际为 {call.Args.Count} 个。");
        (string gridName, string fileManagerName) = ResolveCsvGridAndManager(call);
        return WindowCall(call, 3, 4, args =>
            $"Epl_DiscardCsvTableChanges({Literal(gridName)}, {Literal(fileManagerName)}, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "1000")})");
    }

    private string TranspileWizardCall(CallNode call, int minArguments, int maxArguments, string helper, bool includePageIndex = false, int? direction = null)
    {
        string controlName = ResolveWizardTarget(call);
        return WindowCall(call, minArguments, maxArguments, args => direction.HasValue
            ? $"{helper}({Literal(controlName)}, {direction.Value})"
            : includePageIndex
                ? $"{helper}({Literal(controlName)}, Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture))"
                : args.Length == 1
                    ? $"{helper}({Literal(controlName)})"
                    : $"{helper}({Literal(controlName)}, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))");
    }

    private string ResolveWizardTarget(CallNode call)
    {
        if (call.Args.Count == 0 || call.Args[0] is not StringNode target)
            throw new InvalidOperationException($"命令“{call.Name}”的第一个参数必须是选项卡控件名称字符串。");
        string controlName = ResolveControlInstanceName(target.Value);
        if (!_formMode || !_designerControlTypes.TryGetValue(controlName, out string[]? controlTypes))
            throw new InvalidOperationException($"找不到选项卡控件“{target.Value}”。");
        if (controlTypes.Length != 1)
            throw new InvalidOperationException($"控件名称“{target.Value}”在多个窗体中重复，请使用“窗体名.控件名”指定。");
        if (controlTypes[0] != "TabControl")
            throw new InvalidOperationException($"控件“{target.Value}”不是 TabControl。");
        return controlName;
    }

    private (string GridName, string FileManagerName) ResolveCsvGridAndManager(CallNode call)
    {
        string gridName = ResolveCsvGridTarget(call);
        if (call.Args.Count < 2 || call.Args[1] is not StringNode managerTarget)
            throw new InvalidOperationException($"命令“{call.Name}”的第二个参数必须是 FileManager 控件名称字符串。");
        string managerName = ResolveControlInstanceName(managerTarget.Value);
        if (!_designerControlTypes.TryGetValue(managerName, out string[]? managerTypes) || managerTypes.Length != 1 || managerTypes[0] != "FileManager")
            throw new InvalidOperationException($"找不到文件管理器组件“{managerTarget.Value}”。");
        return (gridName, managerName);
    }

    private string ResolveCsvGridTarget(CallNode call)
    {
        if (call.Args.Count == 0 || call.Args[0] is not StringNode target)
            throw new InvalidOperationException($"命令“{call.Name}”的第一个参数必须是窗体数据表格名称字符串。");
        string controlName = ResolveControlInstanceName(target.Value);
        if (!_formMode || !_designerControlTypes.TryGetValue(controlName, out string[]? controlTypes) || controlTypes.Length != 1 || controlTypes[0] != "DataGrid")
            throw new InvalidOperationException($"找不到 DataGrid 控件“{target.Value}”。");
        return controlName;
    }

    private string TranspileSqliteRefreshTableCall(CallNode call)
    {
        if (call.Args.Count is < 3 or > 4)
            throw new InvalidOperationException($"命令“{call.Name}”需要 3 到 4 个参数，实际为 {call.Args.Count} 个。");
        if (call.Args[0] is not StringNode target)
            throw new InvalidOperationException("SQLite刷新表格 的第一个参数必须是窗体数据表格名称字符串。");

        string controlName = ResolveControlInstanceName(target.Value);
        if (!_formMode || !_designerControlTypes.TryGetValue(controlName, out string[]? controlTypes))
            throw new InvalidOperationException($"找不到数据表格组件“{target.Value}”。");
        if (controlTypes.Length != 1)
            throw new InvalidOperationException($"组件名称“{target.Value}”在多个窗体中重复，请使用“窗体名.组件名”指定。");
        if (controlTypes[0] is not ("DataGrid" or "DatabaseTable"))
            throw new InvalidOperationException($"组件“{target.Value}”不是 DataGrid 或 DatabaseTable。");

        return WindowCall(call, 3, 4, args =>
            $"Epl_RefreshSqliteTable({Literal(controlName)}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "500")})");
    }

    private string TranspileSqliteRefreshTablePageCall(CallNode call)
    {
        string controlName = ResolveSqliteGridTarget(call);
        return WindowCall(call, 5, 9, args =>
            $"Epl_RefreshSqliteTablePage({Literal(controlName)}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[4]}, CultureInfo.InvariantCulture), {(args.Length > 5 ? $"Convert.ToString({args[5]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")}, {(args.Length > 6 ? $"Convert.ToBoolean({args[6]}, CultureInfo.CurrentCulture)" : "false")}, {(args.Length > 7 ? $"Convert.ToString({args[7]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")}, {(args.Length > 8 ? $"Convert.ToString({args[8]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")})");
    }

    private string ResolveSqliteGridTarget(CallNode call)
    {
        if (call.Args.Count == 0 || call.Args[0] is not StringNode target)
            throw new InvalidOperationException($"命令“{call.Name}”的第一个参数必须是窗体数据表格名称字符串。");
        string controlName = ResolveControlInstanceName(target.Value);
        if (!_formMode || !_designerControlTypes.TryGetValue(controlName, out string[]? controlTypes))
            throw new InvalidOperationException($"找不到数据表格组件“{target.Value}”。");
        if (controlTypes.Length != 1)
            throw new InvalidOperationException($"组件名称“{target.Value}”在多个窗体中重复，请使用“窗体名.组件名”指定。");
        if (controlTypes[0] is not ("DataGrid" or "DatabaseTable"))
            throw new InvalidOperationException($"组件“{target.Value}”不是 DataGrid 或 DatabaseTable。");
        return controlName;
    }

    private string TranspileSqliteSetTableEditableCall(CallNode call)
    {
        string controlName = ResolveSqliteGridTarget(call);
        return WindowCall(call, 4, args =>
            $"Epl_SetSqliteTableEditable({Literal(controlName)}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[3]}, CultureInfo.CurrentCulture))");
    }

    private string TranspileSqliteCommitTableCall(CallNode call)
    {
        string controlName = ResolveSqliteGridTarget(call);
        return WindowCall(call, 3, args =>
            $"Epl_CommitSqliteTableChanges({Literal(controlName)}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty)");
    }

    private string TranspileSqliteDiscardTableCall(CallNode call)
    {
        string controlName = ResolveSqliteGridTarget(call);
        return WindowCall(call, 3, 4, args =>
            $"Epl_DiscardSqliteTableChanges({Literal(controlName)}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "500")})");
    }

    private static string CipCall(CallNode call, int expectedArgumentCount, Func<string> generate)
    {
        if (call.Args.Count != expectedArgumentCount)
            throw new InvalidOperationException($"命令“{call.Name}”需要 {expectedArgumentCount} 个参数，实际为 {call.Args.Count} 个。");
        return generate();
    }

    private string CipMemberCall(MemberCallNode call)
    {
        if (!_formMode)
            throw new InvalidOperationException("组件方法只能在窗体程序中调用。");
        if (!_designerControlNames.TryGetValue(call.InstanceName, out int componentCount))
        {
            bool communicationCall = call.MethodName is "ReadBoolTag" or "读取布尔标签" or "读布尔标签" or
                "ReadSInt8Tag" or "读取SInt标签" or "ReadInt16Tag" or "读取整数标签" or "读整数标签" or
                "ReadInt32Tag" or "读取DInt标签" or "ReadSingleTag" or "读取Real标签" or
                "WriteBoolTag" or "写入布尔标签" or "写布尔标签" or "WriteSInt8Tag" or "写入SInt标签" or
                "WriteInt16Tag" or "写入整数标签" or "写整数标签" or "WriteInt32Tag" or "写入DInt标签" or
                "WriteSingleTag" or "写入Real标签" or "ReadTag" or "读取标签" or "读标签" or "DescribeTag" or "描述标签" or
                "WriteTag" or "写入标签" or "写标签" or "Connect" or "连接" or "Disconnect" or "断开" or "IsConnected" or "已连接" or
                "EnableLoopbackSimulatorWrites" or "启用本机模拟器写入" or "Open" or "打开" or "Close" or "关闭" or
                "WriteText" or "发送文本" or "WriteLine" or "发送一行" or "ReadExistingText" or "读取现有文本" or
                "ReadLine" or "读取一行" or "SendHex" or "发送十六进制" or "ReceiveHex" or "读取十六进制" or
                "ClearInputBuffer" or "清空接收缓冲区" or "ClearOutputBuffer" or "清空发送缓冲区";
            string componentKind = communicationCall ? "通讯组件" : "组件";
            throw new InvalidOperationException($"找不到{componentKind}“{call.InstanceName}”；请先在窗体设计器中添加该组件。");
        }
        if (componentCount != 1)
            throw new InvalidOperationException($"组件名称“{call.InstanceName}”在多个窗体中重复，无法唯一确定。");
        string[] types = _designerControlTypes[call.InstanceName];
        if (types[0] == "OpcUaClient")
            return OpcUaMemberCall(call);
        if (types[0] == "Timer")
            return TimerMemberCall(call);
        if (types[0] == "MediaElement")
            return MediaElementMemberCall(call);
        if (types[0] == "InkCanvas")
            return InkCanvasMemberCall(call);
        if (types[0] == "FileWatcher")
            return FileWatcherMemberCall(call);
        if (types[0] == "FileManager")
            return FileManagerMemberCall(call);
        if (types[0] == "SerialPort")
            return SerialPortMemberCall(call);
        if (types[0] == "CanBus")
            return CanBusMemberCall(call);
        if (types[0] == "Modbus")
            return ModbusMemberCall(call);
        if (types[0] == "Mqtt")
            return MqttMemberCall(call);
        if (types[0] == "WebSocketClient")
            return WebSocketMemberCall(call);
        if (types[0] == "WebSocketServer")
            return WebSocketServerMemberCall(call);
        if (types[0] == "OpenCV")
            return OpenCvMemberCall(call);
        if (types[0] == "CameraCapture")
            return CameraCaptureMemberCall(call);
        if (types[0] == "OmronFinsUdp")
            return OmronFinsUdpMemberCall(call);
        if (types[0] == "OmronFinsTcp")
            return OmronFinsTcpMemberCall(call);
        if (types[0] is "TcpServer" or "TcpClient")
            return TcpMemberCall(call, types[0]);
        if (types[0] != "CipCommunication")
        {
            string name = Literal(call.InstanceName);
            string[] memberArgs = call.Args.Select(Expr).ToArray();
            return call.MethodName switch
            {
                "GetText" or "读取文本" => CipMemberCallArgs(call, 0, () => $"Epl_GetControlText({name})"),
                "SetText" or "设置文本" => CipMemberCallArgs(call, 1, () => $"Epl_SetControlText({name}, {memberArgs[0]})"),
                "Enable" or "启用" => CipMemberCallArgs(call, 0, () => $"Epl_SetControlProperty({name}, \"IsEnabled\", true)"),
                "Disable" or "禁用" => CipMemberCallArgs(call, 0, () => $"Epl_SetControlProperty({name}, \"IsEnabled\", false)"),
                "Show" or "显示" => CipMemberCallArgs(call, 0, () => $"Epl_SetControlProperty({name}, \"IsVisible\", true)"),
                "Hide" or "隐藏" => CipMemberCallArgs(call, 0, () => $"Epl_SetControlProperty({name}, \"IsVisible\", false)"),
                _ => throw new InvalidOperationException($"组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
            };
        }
        if (!_cipComponentNames.TryGetValue(call.InstanceName, out int cipComponentCount) || cipComponentCount != 1)
            throw new InvalidOperationException($"通讯组件“{call.InstanceName}”在多个窗体中重复，无法唯一确定。");

        string client = $"Epl_GetCipClient({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string method = call.MethodName;
        return method switch
        {
            "ReadBoolTag" or "读取布尔标签" or "读布尔标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadBoolTag({args[0]})"),
            "ReadByteTag" or "读取Byte标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadByteTag({args[0]})"),
            "ReadSInt8Tag" or "读取SInt标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadSInt8Tag({args[0]})"),
            "ReadInt16Tag" or "读取整数标签" or "读整数标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt16Tag({args[0]})"),
            "ReadUInt16Tag" or "读取UInt16标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadUInt16Tag({args[0]})"),
            "ReadInt32Tag" or "读取DInt标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt32Tag({args[0]})"),
            "ReadInt64Tag" or "读取Int64标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt64Tag({args[0]})"),
            "ReadSingleTag" or "读取Real标签" => CipMemberCallArgs(call, 1, () => $"{client}.ReadSingleTag({args[0]})"),
            "ReadStringTag" or "读取字符串标签" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1
                ? $"{client}.ReadStringTag({args[0]})"
                : $"{client}.ReadStringTag({args[0]}, {args[1]})"),
            "WriteBoolTag" or "写入布尔标签" or "写布尔标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteBool({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteByteTag" or "写入Byte标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteByte({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteSInt8Tag" or "写入SInt标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteSInt8({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteInt16Tag" or "写入整数标签" or "写整数标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteInt16({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteUInt16Tag" or "写入UInt16标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteUInt16({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteInt32Tag" or "写入DInt标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteInt32({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteInt64Tag" or "写入Int64标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteInt64({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteSingleTag" or "写入Real标签" => CipMemberCallArgs(call, 2, () => $"Epl_CipWriteSingle({Literal(call.InstanceName)}, {args[0]}, {args[1]})"),
            "WriteStringTag" or "写入字符串标签" => CipMemberCallArgs(call, 2, 4, () => $"Epl_CipWriteString({Literal(call.InstanceName)}, {args[0]}, {args[1]}, {(args.Length >= 3 ? args[2] : "null")}, {(args.Length == 4 ? args[3] : "null")})"),
            "ReadTag" or "读取标签" or "读标签" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1
                ? $"{client}.ReadTag({args[0]})"
                : $"{client}.ReadTag({args[0]}, Convert.ToUInt16({args[1]}, CultureInfo.CurrentCulture))"),
            "DescribeTag" or "描述标签" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1
                ? $"{client}.DescribeTag({args[0]})"
                : $"{client}.DescribeTag({args[0]}, Convert.ToUInt16({args[1]}, CultureInfo.CurrentCulture))"),
            "WriteTag" or "写入标签" or "写标签" => CipMemberCallArgs(call, 3, 4, () => args.Length == 3
                ? $"{client}.WriteTag({args[0]}, Convert.ToUInt16({args[1]}, CultureInfo.CurrentCulture), (byte[]){args[2]})"
                : $"{client}.WriteTag({args[0]}, Convert.ToUInt16({args[1]}, CultureInfo.CurrentCulture), (byte[]){args[2]}, Convert.ToUInt16({args[3]}, CultureInfo.CurrentCulture))"),
            "Connect" or "连接" => CipMemberCallArgs(call, 0, () => $"{client}.Connect()"),
            "Disconnect" or "断开" => CipMemberCallArgs(call, 0, () => $"{client}.Disconnect()"),
            "IsConnected" or "已连接" => CipMemberCallArgs(call, 0, () => $"{client}.IsConnected"),
            "EnableLoopbackSimulatorWrites" or "启用本机模拟器写入" => CipMemberCallArgs(call, 0, () => $"{client}.EnableLoopbackSimulatorWrites()"),
            _ => throw new InvalidOperationException($"通讯组件“{call.InstanceName}”没有方法“{method}”。"),
        };
    }

    private string OpcUaMemberCall(MemberCallNode call)
    {
        string client = $"Epl_GetOpcUaClient({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string NodeId(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Connect" or "连接" => CipMemberCallArgs(call, 0, 2, () => args.Length == 0 ? $"{client}.Connect()" : $"{client}.Connect({NodeId(0)}, {NodeId(1)})"),
            "Disconnect" or "断开" => CipMemberCallArgs(call, 0, () => $"{client}.Disconnect()"),
            "StartDemoServer" or "启动本机模拟服务器" => CipMemberCallArgs(call, 0, () => $"{client}.StartDemoServer()"),
            "StopDemoServer" or "停止本机模拟服务器" => CipMemberCallArgs(call, 0, () => $"{client}.StopDemoServer()"),
            "ReadValue" or "读取值" => CipMemberCallArgs(call, 1, () => $"{client}.ReadValue({NodeId(0)})"),
            "ReadBool" or "读取布尔" => CipMemberCallArgs(call, 1, () => $"{client}.ReadBool({NodeId(0)})"),
            "ReadSByte" or "读取SByte" => CipMemberCallArgs(call, 1, () => $"{client}.ReadSByte({NodeId(0)})"),
            "ReadByte" or "读取Byte" => CipMemberCallArgs(call, 1, () => $"{client}.ReadByte({NodeId(0)})"),
            "ReadInt16" or "读取Int16" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt16({NodeId(0)})"),
            "ReadUInt16" or "读取UInt16" => CipMemberCallArgs(call, 1, () => $"{client}.ReadUInt16({NodeId(0)})"),
            "ReadInt32" or "读取Int32" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt32({NodeId(0)})"),
            "ReadUInt32" or "读取UInt32" => CipMemberCallArgs(call, 1, () => $"{client}.ReadUInt32({NodeId(0)})"),
            "ReadInt64" or "读取Int64" => CipMemberCallArgs(call, 1, () => $"{client}.ReadInt64({NodeId(0)})"),
            "ReadUInt64" or "读取UInt64" => CipMemberCallArgs(call, 1, () => $"{client}.ReadUInt64({NodeId(0)})"),
            "ReadFloat" or "读取Float" => CipMemberCallArgs(call, 1, () => $"{client}.ReadFloat({NodeId(0)})"),
            "ReadDouble" or "读取Double" => CipMemberCallArgs(call, 1, () => $"{client}.ReadDouble({NodeId(0)})"),
            "ReadString" or "读取字符串" => CipMemberCallArgs(call, 1, () => $"{client}.ReadString({NodeId(0)})"),
            "WriteValue" or "写入值" => CipMemberCallArgs(call, 2, () => $"{client}.WriteValue({NodeId(0)}, {args[1]})"),
            "BrowseNodes" or "浏览节点" => CipMemberCallArgs(call, 1, () => $"{client}.BrowseNodes({NodeId(0)})"),
            "BrowseNodeDescriptions" or "浏览节点描述" => CipMemberCallArgs(call, 1, () => $"{client}.BrowseNodeDescriptions({NodeId(0)})"),
            "Subscribe" or "订阅" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1
                ? $"{client}.Subscribe({NodeId(0)})"
                : $"{client}.Subscribe({NodeId(0)}, Convert.ToInt32({args[1]}, CultureInfo.CurrentCulture))"),
            "SubscribeToControl" or "订阅到控件" => CipMemberCallArgs(call, 2, () =>
                $"{client}.SubscribeToControl({NodeId(0)}, (global::System.Action<global::EplStudio.Runtime.Communication.OpcUaValueChangedEventArgs>)(change => System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() => Epl_SetControlText({NodeId(1)}, {NodeId(0)} + \" = \" + Convert.ToString(change.Value, CultureInfo.CurrentCulture))))))"),
            "Unsubscribe" or "取消订阅" => CipMemberCallArgs(call, 1, () => $"{client}.Unsubscribe({NodeId(0)})"),
            "IsConnected" or "已连接" => CipMemberCallArgs(call, 0, () => $"{client}.IsConnected"),
            "IsDemoServerRunning" or "本机模拟服务器已运行" => CipMemberCallArgs(call, 0, () => $"{client}.IsDemoServerRunning"),
            _ => throw new InvalidOperationException($"OPC UA 客户端“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string TimerMemberCall(MemberCallNode call)
    {
        string timer = $"Epl_GetTimer({Literal(call.InstanceName)})";
        return call.MethodName switch
        {
            "Start" or "启动" => CipMemberCallArgs(call, 0, () => $"{timer}.Start()"),
            "Stop" or "停止" => CipMemberCallArgs(call, 0, () => $"{timer}.Stop()"),
            _ => throw new InvalidOperationException($"定时器“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string MediaElementMemberCall(MemberCallNode call)
    {
        string name = Literal(call.InstanceName);
        string[] args = call.Args.Select(Expr).ToArray();
        return call.MethodName switch
        {
            "SetSource" or "设置媒体源" => CipMemberCallArgs(call, 1, () => $"Epl_SetMediaSource({name}, {args[0]})"),
            "Play" or "播放" => CipMemberCallArgs(call, 0, () => $"Epl_GetMediaElement({name}).Play()"),
            "Pause" or "暂停" => CipMemberCallArgs(call, 0, () => $"Epl_GetMediaElement({name}).Pause()"),
            "Stop" or "停止" => CipMemberCallArgs(call, 0, () => $"Epl_GetMediaElement({name}).Stop()"),
            _ => throw new InvalidOperationException($"媒体控件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string InkCanvasMemberCall(MemberCallNode call)
    {
        string name = Literal(call.InstanceName);
        return call.MethodName switch
        {
            "Clear" or "清除" => CipMemberCallArgs(call, 0, () => $"Epl_GetInkCanvas({name}).Strokes.Clear()"),
            _ => throw new InvalidOperationException($"墨迹画布“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string FileWatcherMemberCall(MemberCallNode call)
    {
        string watcher = $"Epl_GetFileWatcher({Literal(call.InstanceName)})";
        return call.MethodName switch
        {
            "Start" or "启动" => CipMemberCallArgs(call, 0, () => $"{watcher}.Start()"),
            "Stop" or "停止" => CipMemberCallArgs(call, 0, () => $"{watcher}.Stop()"),
            _ => throw new InvalidOperationException($"文件监视器“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string FileManagerMemberCall(MemberCallNode call)
    {
        string manager = $"Epl_GetFileManager({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string TextArgument(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "FileExists" or "文件存在" => CipMemberCallArgs(call, 1, () => $"{manager}.FileExists({TextArgument(0)})"),
            "DirectoryExists" or "目录存在" => CipMemberCallArgs(call, 0, 1, () => args.Length == 0 ? $"{manager}.DirectoryExists()" : $"{manager}.DirectoryExists({TextArgument(0)})"),
            "ReadText" or "读取文本" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1 ? $"{manager}.ReadText({TextArgument(0)})" : $"{manager}.ReadText({TextArgument(0)}, {TextArgument(1)})"),
            "ReadCsv" or "读取CSV" => CipMemberCallArgs(call, 1, 2, () => args.Length == 1 ? $"{manager}.ReadCsv({TextArgument(0)})" : $"{manager}.ReadCsv({TextArgument(0)}, {TextArgument(1)})"),
            "WriteCsv" or "写入CSV" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.WriteCsv({TextArgument(0)}, {args[1]})" : $"{manager}.WriteCsv({TextArgument(0)}, {args[1]}, {TextArgument(2)})"),
            "ReadJsonValue" or "读取JSON值" => CipMemberCallArgs(call, 2, 4, () => $"{manager}.ReadJsonValue({TextArgument(0)}, {TextArgument(1)}, {(args.Length > 2 ? TextArgument(2) : "string.Empty")}, {(args.Length > 3 ? TextArgument(3) : "\"UTF-8\"")})"),
            "WriteJsonValue" or "写入JSON值" => CipMemberCallArgs(call, 3, 4, () => $"{manager}.WriteJsonValue({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {(args.Length > 3 ? TextArgument(3) : "\"UTF-8\"")})"),
            "ReadXmlElementValue" or "读取XML元素值" => CipMemberCallArgs(call, 2, 4, () => $"{manager}.ReadXmlElementValue({TextArgument(0)}, {TextArgument(1)}, {(args.Length > 2 ? TextArgument(2) : "string.Empty")}, {(args.Length > 3 ? TextArgument(3) : "\"UTF-8\"")})"),
            "WriteXmlElementValue" or "写入XML元素值" => CipMemberCallArgs(call, 3, 4, () => $"{manager}.WriteXmlElementValue({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {(args.Length > 3 ? TextArgument(3) : "\"UTF-8\"")})"),
            "ReadIniValue" or "读取INI值" => CipMemberCallArgs(call, 3, 5, () => $"{manager}.ReadIniValue({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {(args.Length > 3 ? TextArgument(3) : "string.Empty")}, {(args.Length > 4 ? TextArgument(4) : "\"UTF-8\"")})"),
            "WriteIniValue" or "写入INI值" => CipMemberCallArgs(call, 4, 5, () => $"{manager}.WriteIniValue({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {TextArgument(3)}, {(args.Length > 4 ? TextArgument(4) : "\"UTF-8\"")})"),
            "WriteText" or "写入文本" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.WriteText({TextArgument(0)}, {TextArgument(1)})" : $"{manager}.WriteText({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)})"),
            "AppendText" or "追加文本" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.AppendText({TextArgument(0)}, {TextArgument(1)})" : $"{manager}.AppendText({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)})"),
            "ListFiles" or "列出文件" => CipMemberCallArgs(call, 0, 3, () => $"{manager}.ListFiles({(args.Length > 0 ? TextArgument(0) : "\".\"")}, {(args.Length > 1 ? TextArgument(1) : "\"*\"")}, {(args.Length > 2 ? $"Convert.ToBoolean({args[2]}, CultureInfo.CurrentCulture)" : "false")})"),
            "ListDirectories" or "列出目录" => CipMemberCallArgs(call, 0, 2, () => $"{manager}.ListDirectories({(args.Length > 0 ? TextArgument(0) : "\".\"")}, {(args.Length > 1 ? $"Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture)" : "false")})"),
            "SearchTextFiles" or "搜索文本文件" => CipMemberCallArgs(call, 3, 6, () => $"{manager}.SearchTextFiles({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {(args.Length > 3 ? $"Convert.ToBoolean({args[3]}, CultureInfo.CurrentCulture)" : "false")}, {(args.Length > 4 ? TextArgument(4) : "\"UTF-8\"")}, {(args.Length > 5 ? $"Convert.ToInt32({args[5]}, CultureInfo.CurrentCulture)" : "500")})"),
            "FindDuplicateFiles" or "查找重复文件" => CipMemberCallArgs(call, 1, 4, () => $"{manager}.FindDuplicateFiles({TextArgument(0)}, {(args.Length > 1 ? TextArgument(1) : "\"*\"")}, {(args.Length > 2 ? $"Convert.ToBoolean({args[2]}, CultureInfo.CurrentCulture)" : "false")}, {(args.Length > 3 ? $"Convert.ToInt32({args[3]}, CultureInfo.CurrentCulture)" : "1000")})"),
            "GetFileLength" or "读取文件长度" => CipMemberCallArgs(call, 1, () => $"{manager}.GetFileLength({TextArgument(0)})"),
            "GetTotalDiskSpace" or "读取磁盘总容量" => CipMemberCallArgs(call, 0, () => $"{manager}.GetTotalDiskSpace()"),
            "GetAvailableFreeSpace" or "读取磁盘可用空间" => CipMemberCallArgs(call, 0, () => $"{manager}.GetAvailableFreeSpace()"),
            "GetLastWriteTimeUtc" or "读取最后写入时间" => CipMemberCallArgs(call, 1, () => $"{manager}.GetLastWriteTimeUtc({TextArgument(0)})"),
            "CreateDirectory" or "创建目录" => CipMemberCallArgs(call, 0, 1, () => args.Length == 0 ? $"{manager}.CreateDirectory()" : $"{manager}.CreateDirectory({TextArgument(0)})"),
            "CopyFilesBatch" or "批量复制文件" => CipMemberCallArgs(call, 2, () => $"{manager}.CopyFilesBatch({args[0]}, {TextArgument(1)})"),
            "MoveFilesBatch" or "批量移动文件" => CipMemberCallArgs(call, 2, () => $"{manager}.MoveFilesBatch({args[0]}, {TextArgument(1)})"),
            "PreviewFilesByExtension" or "预览扩展名分类" => CipMemberCallArgs(call, 2, () => $"{manager}.PreviewFilesByExtension({args[0]}, {TextArgument(1)})"),
            "CopyFilesByExtension" or "按扩展名分类复制" => CipMemberCallArgs(call, 2, () => $"{manager}.CopyFilesByExtension({args[0]}, {TextArgument(1)})"),
            "CopyFile" or "复制文件" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.CopyFile({TextArgument(0)}, {TextArgument(1)})" : $"{manager}.CopyFile({TextArgument(0)}, {TextArgument(1)}, Convert.ToBoolean({args[2]}, CultureInfo.CurrentCulture))"),
            "MoveFile" or "移动文件" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.MoveFile({TextArgument(0)}, {TextArgument(1)})" : $"{manager}.MoveFile({TextArgument(0)}, {TextArgument(1)}, Convert.ToBoolean({args[2]}, CultureInfo.CurrentCulture))"),
            "CreateZipFromDirectory" or "压缩目录" => CipMemberCallArgs(call, 2, 3, () => args.Length == 2 ? $"{manager}.CreateZipFromDirectory({TextArgument(0)}, {TextArgument(1)})" : $"{manager}.CreateZipFromDirectory({TextArgument(0)}, {TextArgument(1)}, Convert.ToBoolean({args[2]}, CultureInfo.CurrentCulture))"),
            "ExtractZip" or "解压ZIP" => CipMemberCallArgs(call, 2, () => $"{manager}.ExtractZip({TextArgument(0)}, {TextArgument(1)})"),
            "CreateVerifiedBackup" or "创建校验备份" => CipMemberCallArgs(call, 2, () => $"{manager}.CreateVerifiedBackup({TextArgument(0)}, {TextArgument(1)})"),
            "VerifyFileBackup" or "校验文件备份" => CipMemberCallArgs(call, 1, () => $"{manager}.VerifyFileBackup({TextArgument(0)})"),
            "RestoreFileBackup" or "恢复文件备份" => CipMemberCallArgs(call, 2, () => $"{manager}.RestoreFileBackup({TextArgument(0)}, {TextArgument(1)})"),
            "ReadBytes" or "读取字节" => CipMemberCallArgs(call, 1, () => $"{manager}.ReadBytes({TextArgument(0)})"),
            "WriteBytes" or "写入字节" => CipMemberCallArgs(call, 2, () => $"{manager}.WriteBytes({TextArgument(0)}, {args[1]})"),
            "GetSha256" or "读取SHA256" => CipMemberCallArgs(call, 1, () => $"{manager}.GetSha256({TextArgument(0)})"),
            "DeleteFile" or "删除文件" => CipMemberCallArgs(call, 1, () => $"{manager}.DeleteFile({TextArgument(0)})"),
            "DeleteDirectory" or "删除目录" => CipMemberCallArgs(call, 2, () => $"{manager}.DeleteDirectory({TextArgument(0)}, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            _ => throw new InvalidOperationException($"文件管理器“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string TcpMemberCall(MemberCallNode call, string componentType)
    {
        string name = Literal(call.InstanceName);
        string[] args = call.Args.Select(Expr).ToArray();
        string client = $"Epl_GetTcpClient({name})";
        string server = $"Epl_GetTcpServer({name})";
        return (componentType, call.MethodName) switch
        {
            ("TcpServer", "Start" or "启动") => CipMemberCallArgs(call, 0, () => $"{server}.Start()"),
            ("TcpServer", "Stop" or "停止") => CipMemberCallArgs(call, 0, () => $"{server}.Stop()"),
            ("TcpServer", "WaitForClient" or "等待客户端") => CipMemberCallArgs(call, 0, () => $"{server}.WaitForClient()"),
            ("TcpServer", "SendLine" or "发送文本") => CipMemberCallArgs(call, 1, () => $"{server}.SendLine(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            ("TcpServer", "ReceiveLine" or "接收文本") => CipMemberCallArgs(call, 0, () => $"{server}.ReceiveLine()"),
            ("TcpServer", "SendBytes" or "发送字节") => CipMemberCallArgs(call, 1, () => $"{server}.SendBytes({args[0]})"),
            ("TcpServer", "ReceiveBytes" or "接收字节") => CipMemberCallArgs(call, 1, () => $"{server}.ReceiveBytes(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
            ("TcpServer", "SendHex" or "发送十六进制") => CipMemberCallArgs(call, 1, () => $"{server}.SendHex(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            ("TcpServer", "ReceiveHex" or "读取十六进制") => CipMemberCallArgs(call, 1, () => $"{server}.ReceiveHex(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
            ("TcpServer", "DisconnectClient" or "断开客户端") => CipMemberCallArgs(call, 0, () => $"{server}.DisconnectClient()"),
            ("TcpServer", "IsRunning" or "正在运行") => CipMemberCallArgs(call, 0, () => $"{server}.IsRunning"),
            ("TcpServer", "IsClientConnected" or "客户端已连接") => CipMemberCallArgs(call, 0, () => $"{server}.IsClientConnected"),
            ("TcpClient", "Connect" or "连接") => CipMemberCallArgs(call, 0, () => $"{client}.Connect()"),
            ("TcpClient", "Disconnect" or "断开") => CipMemberCallArgs(call, 0, () => $"{client}.Disconnect()"),
            ("TcpClient", "SendLine" or "发送文本") => CipMemberCallArgs(call, 1, () => $"{client}.SendLine(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            ("TcpClient", "ReceiveLine" or "接收文本") => CipMemberCallArgs(call, 0, () => $"{client}.ReceiveLine()"),
            ("TcpClient", "SendBytes" or "发送字节") => CipMemberCallArgs(call, 1, () => $"{client}.SendBytes({args[0]})"),
            ("TcpClient", "ReceiveBytes" or "接收字节") => CipMemberCallArgs(call, 1, () => $"{client}.ReceiveBytes(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
            ("TcpClient", "SendHex" or "发送十六进制") => CipMemberCallArgs(call, 1, () => $"{client}.SendHex(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            ("TcpClient", "ReceiveHex" or "读取十六进制") => CipMemberCallArgs(call, 1, () => $"{client}.ReceiveHex(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
            ("TcpClient", "IsConnected" or "已连接") => CipMemberCallArgs(call, 0, () => $"{client}.IsConnected"),
            _ => throw new InvalidOperationException($"{GetNetworkComponentName(componentType)}“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string OmronFinsUdpMemberCall(MemberCallNode call)
    {
        string component = $"Epl_GetOmronFinsUdp({Literal(call.InstanceName)})";
        string? typedCall = OmronFinsTypedMemberCall(call, component);
        if (typedCall is not null) return typedCall;
        string[] args = call.Args.Select(Expr).ToArray();
        string TextArgument(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string CountArgument(int index) => $"Convert.ToUInt16({args[index]}, CultureInfo.CurrentCulture)";
        return call.MethodName switch
        {
            "Connect" or "连接" => CipMemberCallArgs(call, 0, () => $"{component}.Connect()"),
            "Disconnect" or "断开" => CipMemberCallArgs(call, 0, () => $"{component}.Disconnect()"),
            "ReadWords" or "读取字" => CipMemberCallArgs(call, 2, () => $"{component}.ReadWords({TextArgument(0)}, {CountArgument(1)})"),
            "WriteWords" or "写入字" => CipMemberCallArgs(call, 2, () => $"{component}.WriteWords({TextArgument(0)}, ConvertStringWords({args[1]}))"),
            "IsConnected" or "已连接" => CipMemberCallArgs(call, 0, () => $"{component}.IsConnected"),
            _ => throw new InvalidOperationException($"欧姆龙 FINS/UDP 组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string OmronFinsTcpMemberCall(MemberCallNode call)
    {
        string component = $"Epl_GetOmronFinsTcp({Literal(call.InstanceName)})";
        string? typedCall = OmronFinsTypedMemberCall(call, component);
        if (typedCall is not null) return typedCall;
        string[] args = call.Args.Select(Expr).ToArray();
        string TextArgument(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string CountArgument(int index) => $"Convert.ToUInt16({args[index]}, CultureInfo.CurrentCulture)";
        return call.MethodName switch
        {
            "Connect" or "连接" => CipMemberCallArgs(call, 0, () => $"{component}.Connect()"),
            "Disconnect" or "断开" => CipMemberCallArgs(call, 0, () => $"{component}.Disconnect()"),
            "ReadWords" or "读取字" => CipMemberCallArgs(call, 2, () => $"{component}.ReadWords({TextArgument(0)}, {CountArgument(1)})"),
            "WriteWords" or "写入字" => CipMemberCallArgs(call, 2, () => $"{component}.WriteWords({TextArgument(0)}, ConvertStringWords({args[1]}))"),
            "IsConnected" or "已连接" => CipMemberCallArgs(call, 0, () => $"{component}.IsConnected"),
            _ => throw new InvalidOperationException($"欧姆龙 FINS/TCP 组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string? OmronFinsTypedMemberCall(MemberCallNode call, string component)
    {
        string[] args = call.Args.Select(Expr).ToArray();
        string textAddress = call.Args.Count > 0
            ? $"Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty"
            : string.Empty;
        string writeValue = call.Args.Count > 1 ? args[1] : string.Empty;
        return call.MethodName switch
        {
            "ReadBoolean" => CipMemberCallArgs(call, 1, () => $"{component}.ReadBoolean({textAddress})"),
            "ReadInt16" => CipMemberCallArgs(call, 1, () => $"{component}.ReadInt16({textAddress})"),
            "ReadUInt16" => CipMemberCallArgs(call, 1, () => $"{component}.ReadUInt16({textAddress})"),
            "ReadInt32" => CipMemberCallArgs(call, 1, () => $"{component}.ReadInt32({textAddress})"),
            "ReadUInt32" => CipMemberCallArgs(call, 1, () => $"{component}.ReadUInt32({textAddress})"),
            "ReadSingle" => CipMemberCallArgs(call, 1, () => $"{component}.ReadSingle({textAddress})"),
            "WriteBoolean" => CipMemberCallArgs(call, 2, () => $"{component}.WriteBoolean({textAddress}, global::EplStudio.Runtime.Communication.OmronFinsDataTypes.ParseBoolean({writeValue}))"),
            "WriteInt16" => CipMemberCallArgs(call, 2, () => $"{component}.WriteInt16({textAddress}, Convert.ToInt16({writeValue}, CultureInfo.CurrentCulture))"),
            "WriteUInt16" => CipMemberCallArgs(call, 2, () => $"{component}.WriteUInt16({textAddress}, Convert.ToUInt16({writeValue}, CultureInfo.CurrentCulture))"),
            "WriteInt32" => CipMemberCallArgs(call, 2, () => $"{component}.WriteInt32({textAddress}, Convert.ToInt32({writeValue}, CultureInfo.CurrentCulture))"),
            "WriteUInt32" => CipMemberCallArgs(call, 2, () => $"{component}.WriteUInt32({textAddress}, Convert.ToUInt32({writeValue}, CultureInfo.CurrentCulture))"),
            "WriteSingle" => CipMemberCallArgs(call, 2, () => $"{component}.WriteSingle({textAddress}, Convert.ToSingle({writeValue}, CultureInfo.CurrentCulture))"),
            _ => null,
        };
    }

    private string SerialPortMemberCall(MemberCallNode call)
    {
        string serialPort = $"Epl_GetSerialPort({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string TextArgument(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Open" or "打开" => CipMemberCallArgs(call, 0, () => $"{serialPort}.Open()"),
            "Close" or "关闭" or "关闭串口" => CipMemberCallArgs(call, 0, () => $"{serialPort}.Close()"),
            "WriteText" or "发送文本" => CipMemberCallArgs(call, 1, () => $"{serialPort}.WriteText({TextArgument(0)})"),
            "WriteLine" or "发送一行" => CipMemberCallArgs(call, 1, () => $"{serialPort}.WriteLine({TextArgument(0)})"),
            "ReadExistingText" or "读取现有文本" => CipMemberCallArgs(call, 0, () => $"{serialPort}.ReadExistingText()"),
            "ReadLine" or "读取一行" => CipMemberCallArgs(call, 0, () => $"{serialPort}.ReadLine()"),
            "SendHex" or "发送十六进制" => CipMemberCallArgs(call, 1, () => $"{serialPort}.SendHex({TextArgument(0)})"),
            "ReceiveHex" or "读取十六进制" => CipMemberCallArgs(call, 0, () => $"{serialPort}.ReceiveHex()"),
            "ClearInputBuffer" or "清空接收缓冲区" => CipMemberCallArgs(call, 0, () => $"{serialPort}.ClearInputBuffer()"),
            "ClearOutputBuffer" or "清空发送缓冲区" => CipMemberCallArgs(call, 0, () => $"{serialPort}.ClearOutputBuffer()"),
            _ => throw new InvalidOperationException($"串口组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string CanBusMemberCall(MemberCallNode call)
    {
        string canBus = $"Epl_GetCanBus({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string FrameId() => $"Convert.ToUInt32({args[0]}, CultureInfo.CurrentCulture)";
        string FrameData() => $"Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Open" or "打开" => CipMemberCallArgs(call, 0, () => $"{canBus}.Open()"),
            "Close" or "关闭" => CipMemberCallArgs(call, 0, () => $"{canBus}.Close()"),
            "SendFrame" or "发送标准帧" => CipMemberCallArgs(call, 2, () => $"{canBus}.SendFrame({FrameId()}, {FrameData()})"),
            "SendExtendedFrame" or "发送扩展帧" => CipMemberCallArgs(call, 2, () => $"{canBus}.SendExtendedFrame({FrameId()}, {FrameData()})"),
            "TryReceive" or "尝试接收" => CipMemberCallArgs(call, 0, () => $"{canBus}.TryReceive()"),
            "Receive" or "接收" => CipMemberCallArgs(call, 0, () => $"{canBus}.Receive()"),
            _ => throw new InvalidOperationException($"CAN 通讯组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string ModbusMemberCall(MemberCallNode call)
    {
        string modbus = $"Epl_GetModbus({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string Address(int index) => $"Convert.ToUInt16({args[index]}, CultureInfo.CurrentCulture)";
        string Count(int index) => $"Convert.ToUInt16({args[index]}, CultureInfo.CurrentCulture)";
        string Value(int index) => $"Convert.ToUInt16({args[index]}, CultureInfo.CurrentCulture)";
        string Bool(int index) => $"Convert.ToBoolean({args[index]}, CultureInfo.CurrentCulture)";
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Open" or "打开" => CipMemberCallArgs(call, 0, () => $"{modbus}.Open()"),
            "Close" or "关闭" => CipMemberCallArgs(call, 0, () => $"{modbus}.Close()"),
            "ReadHoldingRegister" => CipMemberCallArgs(call, 1, () => $"{modbus}.ReadHoldingRegister({Address(0)})"),
            "ReadInputRegister" => CipMemberCallArgs(call, 1, () => $"{modbus}.ReadInputRegister({Address(0)})"),
            "ReadCoil" => CipMemberCallArgs(call, 1, () => $"{modbus}.ReadCoil({Address(0)})"),
            "ReadDiscreteInput" => CipMemberCallArgs(call, 1, () => $"{modbus}.ReadDiscreteInput({Address(0)})"),
            "ReadHoldingRegisters" or "读保持寄存器" => CipMemberCallArgs(call, 2, () => $"{modbus}.ReadHoldingRegisters({Address(0)}, {Count(1)})"),
            "ReadInputRegisters" or "读输入寄存器" => CipMemberCallArgs(call, 2, () => $"{modbus}.ReadInputRegisters({Address(0)}, {Count(1)})"),
            "ReadCoils" or "读线圈" => CipMemberCallArgs(call, 2, () => $"{modbus}.ReadCoils({Address(0)}, {Count(1)})"),
            "ReadDiscreteInputs" or "读离散输入" => CipMemberCallArgs(call, 2, () => $"{modbus}.ReadDiscreteInputs({Address(0)}, {Count(1)})"),
            "WriteSingleCoil" or "写单线圈" => CipMemberCallArgs(call, 2, () => $"{modbus}.WriteSingleCoil({Address(0)}, {Bool(1)})"),
            "WriteSingleRegister" or "写单寄存器" => CipMemberCallArgs(call, 2, () => $"{modbus}.WriteSingleRegister({Address(0)}, {Value(1)})"),
            "WriteMultipleCoils" or "写多个线圈" => CipMemberCallArgs(call, 2, () => $"{modbus}.WriteMultipleCoils({Address(0)}, {Text(1)})"),
            "WriteMultipleRegisters" or "写多个寄存器" => CipMemberCallArgs(call, 2, () => $"{modbus}.WriteMultipleRegisters({Address(0)}, {Text(1)})"),
            "GetCoil" or "读取线圈映射" => CipMemberCallArgs(call, 1, () => $"{modbus}.GetCoil({Address(0)})"),
            "GetDiscreteInput" => CipMemberCallArgs(call, 1, () => $"{modbus}.GetDiscreteInput({Address(0)})"),
            "GetHoldingRegister" or "读取保持寄存器映射" => CipMemberCallArgs(call, 1, () => $"{modbus}.GetHoldingRegister({Address(0)})"),
            "GetInputRegister" => CipMemberCallArgs(call, 1, () => $"{modbus}.GetInputRegister({Address(0)})"),
            "SetCoil" or "设置线圈" => CipMemberCallArgs(call, 2, () => $"{modbus}.SetCoil({Address(0)}, {Bool(1)})"),
            "SetDiscreteInput" => CipMemberCallArgs(call, 2, () => $"{modbus}.SetDiscreteInput({Address(0)}, {Bool(1)})"),
            "SetHoldingRegister" or "设置保持寄存器" => CipMemberCallArgs(call, 2, () => $"{modbus}.SetHoldingRegister({Address(0)}, {Value(1)})"),
            "SetInputRegister" => CipMemberCallArgs(call, 2, () => $"{modbus}.SetInputRegister({Address(0)}, {Value(1)})"),
            _ => throw new InvalidOperationException($"Modbus 组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string MqttMemberCall(MemberCallNode call)
    {
        string mqtt = $"Epl_GetMqtt({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Open" or "Connect" or "打开" or "连接" => CipMemberCallArgs(call, 0, () => $"{mqtt}.Open()"),
            "Close" or "Disconnect" or "关闭" or "断开" => CipMemberCallArgs(call, 0, () => $"{mqtt}.Close()"),
            "Subscribe" or "订阅" => CipMemberCallArgs(call, 1, () => $"{mqtt}.Subscribe({Text(0)})"),
            "Unsubscribe" or "取消订阅" => CipMemberCallArgs(call, 1, () => $"{mqtt}.Unsubscribe({Text(0)})"),
            "Publish" or "发布" => CipMemberCallArgs(call, 2, () => $"{mqtt}.Publish({Text(0)}, {Text(1)})"),
            "EnableRpcServer" or "启用RPC服务" => CipMemberCallArgs(call, 0, () => $"{mqtt}.EnableRpcServer()"),
            "RequestRpc" or "请求RPC" => CipMemberCallArgs(call, 2, () => $"{mqtt}.RequestRpc({Text(0)}, {Text(1)})"),
            "ReplyRpc" or "回复RPC" => CipMemberCallArgs(call, 2, () => $"{mqtt}.ReplyRpc({Text(0)}, {Text(1)})"),
            "PublishFile" or "发送文件" => CipMemberCallArgs(call, 2, () => $"{mqtt}.PublishFile({Text(0)}, {Text(1)})"),
            "SaveLastFile" or "保存接收文件" => CipMemberCallArgs(call, 1, () => $"{mqtt}.SaveLastFile({Text(0)})"),
            _ => throw new InvalidOperationException($"MQTT 组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string WebSocketMemberCall(MemberCallNode call)
    {
        string client = $"Epl_GetWebSocketClient({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        return call.MethodName switch
        {
            "Connect" or "连接" => CipMemberCallArgs(call, 0, () => $"{client}.Connect()"),
            "SendText" or "发送文本" => CipMemberCallArgs(call, 1, () => $"{client}.SendText({Text(0)})"),
            "ReceiveText" or "接收文本" => CipMemberCallArgs(call, 0, () => $"{client}.ReceiveText()"),
            "Disconnect" or "断开" => CipMemberCallArgs(call, 0, () => $"{client}.Disconnect()"),
            _ => throw new InvalidOperationException($"WebSocket 客户端“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string WebSocketServerMemberCall(MemberCallNode call)
    {
        string server = $"Epl_GetWebSocketServer({Literal(call.InstanceName)})";
        return call.MethodName switch
        {
            "Start" or "启动" => CipMemberCallArgs(call, 0, () => $"{server}.Start()"),
            "Stop" or "停止" => CipMemberCallArgs(call, 0, () => $"{server}.Stop()"),
            "WaitForClient" or "等待客户端" => CipMemberCallArgs(call, 0, () => $"{server}.WaitForClient()"),
            "SendText" or "发送文本" => CipMemberCallArgs(call, 1, () => $"{server}.SendText(Convert.ToString({Expr(call.Args[0])}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "ReceiveText" or "接收文本" => CipMemberCallArgs(call, 0, () => $"{server}.ReceiveText()"),
            "DisconnectClient" or "断开客户端" => CipMemberCallArgs(call, 0, () => $"{server}.DisconnectClient()"),
            _ => throw new InvalidOperationException($"WebSocket 服务端“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string CameraCaptureMemberCall(MemberCallNode call)
    {
        string camera = $"Epl_GetCameraCapture({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        return call.MethodName switch
        {
            "Start" or "启动摄像头" => call.Args.Count switch
            {
                0 => CipMemberCallArgs(call, 0, () => $"{camera}.Start()"),
                1 => CipMemberCallArgs(call, 1, () => $"{camera}.Start(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
                _ => throw new InvalidOperationException("摄像头 Start() 最多接受一个设备索引参数。"),
            },
            "CaptureStillAndSave" or "拍照保存" => CipMemberCallArgs(call, 1, () => $"{camera}.CaptureStillAndSave(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "StartSimulation" or "启动仿真相机" => call.Args.Count switch
            {
                0 => CipMemberCallArgs(call, 0, () => $"{camera}.StartSimulation()"),
                2 => CipMemberCallArgs(call, 2, () => $"{camera}.StartSimulation(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture))"),
                _ => throw new InvalidOperationException("摄像头 StartSimulation() 仅接受零个或两个参数。"),
            },
            "StartProvider" or "启动相机后端" => call.Args.Count switch
            {
                1 => CipMemberCallArgs(call, 1, () => $"{camera}.StartProvider(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
                2 => CipMemberCallArgs(call, 2, () => $"{camera}.StartProvider(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture))"),
                _ => throw new InvalidOperationException("摄像头 StartProvider() 仅接受后端名称和可选设备索引。"),
            },
            "CaptureStillToTemp" or "采集帧" => CipMemberCallArgs(call, 0, () => $"{camera}.CaptureStillToTemp()"),
            "Stop" or "停止摄像头" => CipMemberCallArgs(call, 0, () => $"{camera}.Stop()"),
            _ => throw new InvalidOperationException($"摄像头组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private string OpenCvMemberCall(MemberCallNode call)
    {
        string openCv = $"Epl_GetOpenCv({Literal(call.InstanceName)})";
        string[] args = call.Args.Select(Expr).ToArray();
        string TextArgument(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string IntegerArgument(int index) => $"Convert.ToInt32({args[index]}, CultureInfo.CurrentCulture)";
        string NumberArgument(int index) => $"Convert.ToDouble({args[index]}, CultureInfo.CurrentCulture)";
        return call.MethodName switch
        {
            "Load" or "载入" => CipMemberCallArgs(call, 1, () => $"{openCv}.Load({TextArgument(0)})"),
            "CreateDemoImage" or "生成演示图" => CipMemberCallArgs(call, 0, () => $"{openCv}.CreateDemoImage()"),
            "ConfigureInspection" or "设置质检参数" => CipMemberCallArgs(call, 2, () => $"{openCv}.ConfigureInspection({TextArgument(0)}, {TextArgument(1)})"),
            "InspectSurface" or "检测表面" => CipMemberCallArgs(call, 0, () => $"{openCv}.InspectSurface()"),
            "ResetInspectionCounters" or "复位统计" => CipMemberCallArgs(call, 0, () => $"{openCv}.ResetInspectionCounters()"),
            "Reset" or "还原原图" => CipMemberCallArgs(call, 0, () => $"{openCv}.Reset()"),
            "ToGray" or "灰度" => CipMemberCallArgs(call, 0, () => $"{openCv}.ToGray()"),
            "Blur" or "模糊" => call.Args.Count switch
            {
                0 => CipMemberCallArgs(call, 0, () => $"{openCv}.Blur()"),
                1 => CipMemberCallArgs(call, 1, () => $"{openCv}.Blur({IntegerArgument(0)})"),
                _ => throw new InvalidOperationException("OpenCV Blur() 仅接受零个或一个参数。"),
            },
            "BlurWithKernel" or "模糊使用核" => CipMemberCallArgs(call, 1, () => $"{openCv}.Blur({IntegerArgument(0)})"),
            "Canny" or "边缘检测" => call.Args.Count switch
            {
                0 => CipMemberCallArgs(call, 0, () => $"{openCv}.Canny()"),
                2 => CipMemberCallArgs(call, 2, () => $"{openCv}.Canny({NumberArgument(0)}, {NumberArgument(1)})"),
                _ => throw new InvalidOperationException("OpenCV Canny() 仅接受零个或两个参数。"),
            },
            "CannyWithThresholds" or "边缘检测使用阈值" => CipMemberCallArgs(call, 2, () => $"{openCv}.Canny({NumberArgument(0)}, {NumberArgument(1)})"),
            "Threshold" or "二值化" => call.Args.Count switch
            {
                0 => CipMemberCallArgs(call, 0, () => $"{openCv}.Threshold()"),
                1 => CipMemberCallArgs(call, 1, () => $"{openCv}.Threshold({NumberArgument(0)})"),
                _ => throw new InvalidOperationException("OpenCV Threshold() 仅接受零个或一个参数。"),
            },
            "ThresholdAt" or "二值化阈值" => CipMemberCallArgs(call, 1, () => $"{openCv}.Threshold({NumberArgument(0)})"),
            "Resize" or "缩放" => CipMemberCallArgs(call, 2, () => $"{openCv}.Resize({IntegerArgument(0)}, {IntegerArgument(1)})"),
            "Crop" or "裁剪" => CipMemberCallArgs(call, 4, () => $"{openCv}.Crop({IntegerArgument(0)}, {IntegerArgument(1)}, {IntegerArgument(2)}, {IntegerArgument(3)})"),
            "AddTextWatermark" or "添加水印" => call.Args.Count switch
            {
                1 => CipMemberCallArgs(call, 1, () => $"{openCv}.AddTextWatermark({TextArgument(0)})"),
                3 => CipMemberCallArgs(call, 3, () => $"{openCv}.AddTextWatermark({TextArgument(0)}, {IntegerArgument(1)}, {IntegerArgument(2)})"),
                _ => throw new InvalidOperationException("OpenCV 添加水印仅接受文本，或文本加 X/Y 三个参数。"),
            },
            "DrawContours" or "标记轮廓" => CipMemberCallArgs(call, 0, () => $"{openCv}.DrawContours()"),
            "Save" or "保存" => CipMemberCallArgs(call, 1, () => $"{openCv}.Save({TextArgument(0)})"),
            "SavePreview" or "保存预览" => CipMemberCallArgs(call, 0, () => $"{openCv}.SavePreview()"),
            "SetRoi" or "设置ROI" => CipMemberCallArgs(call, 4, () => $"{openCv}.SetRoi({TextArgument(0)}, {TextArgument(1)}, {TextArgument(2)}, {TextArgument(3)})"),
            "ClearRoi" or "清除ROI" => CipMemberCallArgs(call, 0, () => $"{openCv}.ClearRoi()"),
            "MeasureRoiColor" or "读取ROI颜色" => CipMemberCallArgs(call, 0, () => $"{openCv}.MeasureRoiColor()"),
            "SaveTrainingSample" or "保存训练样本" => CipMemberCallArgs(call, 2, () => $"{openCv}.SaveTrainingSample({TextArgument(0)}, {TextArgument(1)})"),
            "SaveRoiPreview" or "保存ROI预览" => CipMemberCallArgs(call, 0, () => $"{openCv}.SaveRoiPreview()"),
            _ => throw new InvalidOperationException($"OpenCV 组件“{call.InstanceName}”没有方法“{call.MethodName}”。"),
        };
    }

    private static string GetNetworkComponentName(string type) => type == "TcpServer" ? "TCP 服务器" : "TCP 客户端";

    private string ControlProperty(MemberAccessNode access)
    {
        EnsureFormImportForQualifiedName(access.InstanceName, access.Line, access.Col);
        access = access with { InstanceName = ResolveControlInstanceName(access.InstanceName) };
        string property = NormalizeControlProperty(access.MemberName);
        if (_designerControlTypes.TryGetValue(access.InstanceName, out string[]? types) && types.Length == 1)
            property = NormalizeComponentProperty(types[0], property);
        ValidateVisualControlMember(access.InstanceName, property);
        if (types is { Length: 1 })
        {
            string component = types[0] switch
            {
                "TcpServer" => $"Epl_GetTcpServer({Literal(access.InstanceName)})",
                "TcpClient" => $"Epl_GetTcpClient({Literal(access.InstanceName)})",
                "OmronFinsUdp" => $"Epl_GetOmronFinsUdp({Literal(access.InstanceName)})",
                "OmronFinsTcp" => $"Epl_GetOmronFinsTcp({Literal(access.InstanceName)})",
                "SerialPort" => $"Epl_GetSerialPort({Literal(access.InstanceName)})",
                "CanBus" => $"Epl_GetCanBus({Literal(access.InstanceName)})",
                "Modbus" => $"Epl_GetModbus({Literal(access.InstanceName)})",
                "Mqtt" => $"Epl_GetMqtt({Literal(access.InstanceName)})",
                "WebSocketClient" => $"Epl_GetWebSocketClient({Literal(access.InstanceName)})",
                "WebSocketServer" => $"Epl_GetWebSocketServer({Literal(access.InstanceName)})",
                "OpenCV" => $"Epl_GetOpenCv({Literal(access.InstanceName)})",
                "CameraCapture" => $"Epl_GetCameraCapture({Literal(access.InstanceName)})",
                "OpcUaClient" => $"Epl_GetOpcUaClient({Literal(access.InstanceName)})",
                "Timer" => $"Epl_GetTimer({Literal(access.InstanceName)})",
                "FileWatcher" => $"Epl_GetFileWatcher({Literal(access.InstanceName)})",
                "FileManager" => $"Epl_GetFileManager({Literal(access.InstanceName)})",
                "DatabaseConnection" => $"Epl_GetDatabaseConnection({Literal(access.InstanceName)})",
                _ => "",
            };
            if (types[0] == "Timer" && property == "Interval") property = "IntervalMs";
            if (types[0] == "DatabaseConnection" && property == "Profile")
                return component;
            if (component.Length > 0)
                return $"{component}.{property}";
        }
        return $"((dynamic)Epl_GetControlProperty({Literal(access.InstanceName)}, {Literal(property)}))";
    }

    private string ControlPropertySet(MemberAssignNode assignment)
    {
        EnsureFormImportForQualifiedName(assignment.InstanceName, assignment.Line, assignment.Col);
        assignment = assignment with { InstanceName = ResolveControlInstanceName(assignment.InstanceName) };
        string property = NormalizeControlProperty(assignment.MemberName);
        if (_designerControlTypes.TryGetValue(assignment.InstanceName, out string[]? types) && types.Length == 1)
            property = NormalizeComponentProperty(types[0], property);
        if (types is { Length: 1 })
        {
            if (types[0] == "TrendChart")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=") throw new InvalidOperationException($"趋势图属性“{property}”不支持复合赋值。");
                if (property is "Value" or "CurrentValue" or "ElapsedSeconds" or "SampleCount") throw new InvalidOperationException($"趋势图属性“{property}”是只读属性。");
            }
            if (types[0] == "TcpClient")
            {
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"TCP 客户端属性“{property}”不支持复合赋值。");
                string client = $"Epl_GetTcpClient({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "RemoteAddress" => $"{client}.RemoteAddress = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Port" or "TimeoutMs" => $"{client}.{property} = Convert.ToInt32({value}, CultureInfo.InvariantCulture);",
                    _ => throw new InvalidOperationException($"TCP 客户端属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "TcpServer")
            {
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"TCP 服务器属性“{property}”不支持复合赋值。");
                if (property == "TimeoutMs")
                    return $"Epl_GetTcpServer({Literal(assignment.InstanceName)}).TimeoutMs = Convert.ToInt32({Expr(assignment.Value)}, CultureInfo.InvariantCulture);";
                throw new InvalidOperationException($"TCP 服务器属性“{property}”是只读属性。");
            }
            if (types[0] == "CipCommunication")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"EtherNet/IP 组件属性“{property}”不支持复合赋值。");
                string cip = $"Epl_GetCipClient({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "RemoteAddress" => $"{cip}.RemoteAddress = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Port" or "TimeoutMs" => $"{cip}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "BoolAsInt" or "AllowWrites" => $"{cip}.{property} = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"EtherNet/IP 组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "SerialPort")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"串口组件属性“{property}”不支持复合赋值。");
                string serialPort = $"Epl_GetSerialPort({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "PortName" or "Parity" or "StopBits" or "Handshake" or "NewLine" or "EncodingName" => $"{serialPort}.{property} = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "BaudRate" or "DataBits" or "ReadTimeoutMs" or "WriteTimeoutMs" => $"{serialPort}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "DtrEnable" or "RtsEnable" => $"{serialPort}.{property} = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"串口组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "CanBus")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"CAN 组件属性“{property}”不支持复合赋值。");
                string canBus = $"Epl_GetCanBus({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "Channel" => $"{canBus}.Channel = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "BitrateKbps" or "ReadTimeoutMs" => $"{canBus}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "AllowTransmit" => $"{canBus}.AllowTransmit = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"CAN 组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "Modbus")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=") throw new InvalidOperationException($"Modbus 组件属性“{property}”不支持复合赋值。");
                string modbus = $"Epl_GetModbus({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "ConnectionMode" or "TransportType" or "RemoteAddress" or "SerialPortName" or "Parity" or "StopBits" => $"{modbus}.{property} = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Port" or "TimeoutMs" or "BaudRate" or "DataBits" => $"{modbus}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "UnitId" => $"{modbus}.UnitId = Convert.ToByte({value}, CultureInfo.CurrentCulture);",
                    "AllowWrites" => $"{modbus}.AllowWrites = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"Modbus 组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "Mqtt")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=") throw new InvalidOperationException($"MQTT 组件属性“{property}”不支持复合赋值。");
                string mqtt = $"Epl_GetMqtt({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "Role" or "Host" or "ClientId" or "Username" or "Password" or "RpcTopicPrefix" or "LastWillTopic" or "LastWillPayload" => $"{mqtt}.{property} = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Port" or "TimeoutMs" or "QosLevel" or "KeepAliveSeconds" or "LastWillQos" => $"{mqtt}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "UseTls" or "AllowUntrustedCertificates" or "Retained" or "LastWillRetained" => $"{mqtt}.{property} = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"MQTT 组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "WebSocketClient")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=") throw new InvalidOperationException($"WebSocket 客户端属性“{property}”不支持复合赋值。");
                string client = $"Epl_GetWebSocketClient({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "Url" => $"{client}.Url = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "TimeoutMs" => $"{client}.TimeoutMs = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"WebSocket 客户端属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "WebSocketServer")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=") throw new InvalidOperationException($"WebSocket 服务端属性“{property}”不支持复合赋值。");
                string server = $"Epl_GetWebSocketServer({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "BindAddress" => $"{server}.BindAddress = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Port" or "TimeoutMs" => $"{server}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"WebSocket 服务端属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "OpenCV")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                throw new InvalidOperationException($"OpenCV 组件属性“{property}”是只读属性。");
            }
            if (types[0] is "OmronFinsUdp" or "OmronFinsTcp")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"欧姆龙 FINS 组件属性“{property}”不支持复合赋值。");
                string component = types[0] == "OmronFinsUdp"
                    ? $"Epl_GetOmronFinsUdp({Literal(assignment.InstanceName)})"
                    : $"Epl_GetOmronFinsTcp({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "RemoteAddress" => $"{component}.RemoteAddress = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "RemotePort" or "TimeoutMs" => $"{component}.{property} = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "DestinationNode" or "SourceNode" or "ServiceId" => $"{component}.{property} = Convert.ToByte({value}, CultureInfo.CurrentCulture);",
                    "AllowWrites" => $"{component}.AllowWrites = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"欧姆龙 FINS 组件属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "OpcUaClient")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"OPC UA 客户端属性“{property}”不支持复合赋值。");
                string client = $"Epl_GetOpcUaClient({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "EndpointUrl" => $"{client}.EndpointUrl = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "TimeoutMs" => $"{client}.TimeoutMs = Convert.ToInt32({value}, CultureInfo.CurrentCulture);",
                    "UseSecurity" => $"{client}.UseSecurity = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    "TrustServerCertificate" => $"{client}.TrustServerCertificate = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    "AllowWrites" => $"{client}.AllowWrites = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"OPC UA 客户端属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "FileWatcher")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (assignment.Operator != "=")
                    throw new InvalidOperationException($"文件监视器属性“{property}”不支持复合赋值。");
                string watcher = $"Epl_GetFileWatcher({Literal(assignment.InstanceName)})";
                string value = Expr(assignment.Value);
                return property switch
                {
                    "DirectoryPath" => $"{watcher}.DirectoryPath = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "Filter" => $"{watcher}.Filter = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;",
                    "IncludeSubdirectories" => $"{watcher}.IncludeSubdirectories = Convert.ToBoolean({value}, CultureInfo.CurrentCulture);",
                    _ => throw new InvalidOperationException($"文件监视器属性“{property}”是只读属性。"),
                };
            }
            if (types[0] == "FileManager")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (property != "BaseDirectory" || assignment.Operator != "=")
                    throw new InvalidOperationException($"文件管理器属性“{property}”只支持直接设置 BaseDirectory。");
                string value = Expr(assignment.Value);
                return $"Epl_GetFileManager({Literal(assignment.InstanceName)}).BaseDirectory = Convert.ToString({value}, CultureInfo.CurrentCulture) ?? string.Empty;";
            }
            if (types[0] == "DatabaseConnection")
                throw new InvalidOperationException("数据库连接资料属性只能在设计器属性面板中修改，不支持运行时代码改写。");
            if (types[0] == "Timer")
            {
                ValidateVisualControlMember(assignment.InstanceName, property);
                if (property == "Interval")
                {
                    string value = Expr(assignment.Value);
                    if (assignment.Operator != "=")
                        value = $"Epl_GetTimer({Literal(assignment.InstanceName)}).IntervalMs {assignment.Operator[..^1]} Convert.ToInt32({value}, CultureInfo.CurrentCulture)";
                    return $"Epl_GetTimer({Literal(assignment.InstanceName)}).IntervalMs = Convert.ToInt32({value}, CultureInfo.CurrentCulture);";
                }
                throw new InvalidOperationException($"定时器属性“{property}”是只读属性。");
            }
        }
        ValidateVisualControlMember(assignment.InstanceName, property);
        string rightHandSide = Expr(assignment.Value);
        if (assignment.Operator != "=")
            rightHandSide = $"((dynamic)Epl_GetControlProperty({Literal(assignment.InstanceName)}, {Literal(property)})) {assignment.Operator[..^1]} {rightHandSide}";
        return $"Epl_SetControlProperty({Literal(assignment.InstanceName)}, {Literal(property)}, {rightHandSide});";
    }

    private string ResolveControlInstanceName(string instanceName)
    {
        int separator = instanceName.IndexOf('.');
        if (separator > 0 && TryResolveFormName(instanceName[..separator], out string? explicitFormName))
            return $"{explicitFormName}.{instanceName[(separator + 1)..]}";

        if (separator < 0 && _designerControlNames.TryGetValue(instanceName, out int aliasCount) && aliasCount > 1)
            return $"{GetCurrentFormName()}.{instanceName}";
        return instanceName;
    }

    private string GetCurrentFormName()
    {
        if (!string.IsNullOrWhiteSpace(_currentSourceFilePath))
        {
            string sourceName = System.IO.Path.GetFileNameWithoutExtension(_currentSourceFilePath);
            FormDefinition? sourceForm = _forms.FirstOrDefault(form =>
                form.Name.Equals(sourceName, StringComparison.OrdinalIgnoreCase));
            if (sourceForm is not null)
                return sourceForm.Name;
        }
        return _mainFormName;
    }

    private bool TryResolveFormName(string alias, out string? formName)
    {
        FormDefinition? form = _forms.FirstOrDefault(item => item.Name.Equals(alias, StringComparison.OrdinalIgnoreCase));
        if (form is not null)
        {
            formName = form.Name;
            return true;
        }
        if (alias == "主窗口")
        {
            formName = _mainFormName;
            return _formMode;
        }
        if (alias == "子窗口")
        {
            FormDefinition[] childForms = _forms.Where(item => !item.Name.Equals(_mainFormName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (childForms.Length == 1)
            {
                formName = childForms[0].Name;
                return true;
            }
            if (childForms.Length > 1)
                throw new InvalidOperationException("窗体别名“子窗口”对应多个子窗体，请改用具体窗体名。");
        }
        formName = null;
        return false;
    }

    private void EnsureStringTargetImport(CallNode call)
    {
        if (call.Args.Count == 0 || call.Args[0] is not StringNode target)
            return;

        if (call.Name is "控件文本" or "设置控件文本")
        {
            EnsureFormImportForQualifiedName(target.Value, call.Line, call.Col);
            ValidateControlTextTarget(call);
            return;
        }

        if (call.Name is "显示窗体" or "隐藏窗体" or "关闭窗体" &&
            TryResolveFormName(target.Value, out string? formName))
            EnsureFormSourceImported(formName!, call.Line, call.Col);
    }

    /// <summary>
    /// 控件名写死在代码里时，在编译期就核对 forms/*.json 是否真的存在该控件。
    /// 过去这类错误要等窗体 Loaded/Click 触发后才抛“找不到控件”，表现为未处理异常弹窗；
    /// 现在改为编译错误，直接指出缺失名称与当前窗体可用控件，避免带病运行。
    /// 控件名来自变量时无法静态判断，运行期由 Epl_WarnMissingControl 降级处理。
    /// </summary>
    private void ValidateControlTextTarget(CallNode call)
    {
        if (!_formMode || call.Args.Count == 0 || call.Args[0] is not StringNode target)
            return;

        ValidateControlNameLiteral(target.Value, call.Name);
    }

    /// <summary>核对字符串字面量是否为当前工程已声明的窗体控件；不是则给出可操作的编译错误。</summary>
    private void ValidateControlNameLiteral(string name, string action)
    {
        if (!_formMode || string.IsNullOrWhiteSpace(name))
            return;

        string resolved = ResolveControlInstanceName(name);
        if (_designerControlNames.TryGetValue(resolved, out int count))
        {
            if (count > 1)
                throw new InvalidOperationException(
                    $"控件名称“{name}”在多个窗体中重复，请在名称前加窗体名，例如“MainForm.{name}”。");
            return;
        }

        int separator = resolved.IndexOf('.');
        string formName = separator > 0 ? resolved[..separator] : GetCurrentFormName();
        FormDefinition? form = _forms.FirstOrDefault(item => item.Name.Equals(formName, StringComparison.OrdinalIgnoreCase));
        string available = form is null
            ? "（未找到该窗体）"
            : string.Join("、", form.Controls.Select(control => control.Name).Take(40)) + (form.Controls.Count > 40 ? "…" : string.Empty);

        throw new InvalidOperationException(
            $"找不到窗体控件“{name}”（{action} 的目标必须是 forms 目录中已声明的控件）。"
            + $"窗体“{formName}”当前可用控件：{available}。"
            + "请检查控件名是否拼写正确，或在窗体设计器中添加该控件后重新编译。");
    }

    private void EnsureFormImportForQualifiedName(string instanceName, int line, int column)
    {
        int separator = instanceName.IndexOf('.');
        if (separator > 0 && TryResolveFormName(instanceName[..separator], out string? formName))
            EnsureFormSourceImported(formName!, line, column);
    }

    private void EnsureFormSourceImported(string formName, int line, int column)
    {
        if (_formSourcePaths is not null && _formSourcePaths.TryGetValue(formName, out string? sourcePath))
            EnsureSourceImported(sourcePath, formName, line, column);
    }

    private void EnsureSourceImported(string sourcePath, string referenceName, int line, int column)
    {
        if (_sourceImportsByPath is null || string.IsNullOrWhiteSpace(_currentSourceFilePath) ||
            string.Equals(_currentSourceFilePath, sourcePath, StringComparison.OrdinalIgnoreCase))
            return;

        string requiredImport = System.IO.Path.GetFileNameWithoutExtension(sourcePath);
        if (!_sourceImportsByPath.TryGetValue(_currentSourceFilePath, out string[]? imports) ||
            !imports.Contains(requiredImport, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"使用其他代码页“{referenceName}”前，请在当前代码页顶部添加“引用 {requiredImport};”。");
    }

    /// <summary>窗口流：允许直接书写的 WPF 消息框枚举类型名（按钮 / 图标 / 返回值）。</summary>
    private static bool IsWindowEnumTypeName(string name) => name is
        "MessageBoxButton" or "消息框按钮" or
        "MessageBoxImage" or "消息框图标" or
        "MessageBoxResult" or "消息框结果";

    private static string WindowEnumClrName(string name) => name switch
    {
        "消息框按钮" => "MessageBoxButton",
        "消息框图标" => "MessageBoxImage",
        "消息框结果" => "MessageBoxResult",
        _ => name,
    };

    /// <summary>映射消息框枚举成员（含中文别名）；不支持返回 null。</summary>
    private static string? MapWindowEnumMember(string typeName, string member) => typeName switch
    {
        "MessageBoxButton" or "消息框按钮" => member switch
        {
            "OK" or "确定" => "OK",
            "YesNo" or "是否" => "YesNo",
            "YesNoCancel" or "是否取消" => "YesNoCancel",
            "OKCancel" or "确定取消" => "OKCancel",
            "AbortRetryIgnore" => "AbortRetryIgnore",
            "RetryCancel" or "重试取消" => "RetryCancel",
            "None" => "None",
            _ => null,
        },
        "MessageBoxImage" or "消息框图标" => member switch
        {
            "None" => "None",
            "Error" or "错误" or "Hand" or "Stop" or "停止" => "Error",
            "Question" or "询问" => "Question",
            "Exclamation" or "Warning" or "警告" => "Warning",
            "Information" or "提示" or "Asterisk" => "Information",
            _ => null,
        },
        "MessageBoxResult" or "消息框结果" => member switch
        {
            "None" => "None",
            "OK" or "确定" => "OK",
            "Cancel" or "取消" => "Cancel",
            "Yes" or "是" => "Yes",
            "No" or "否" => "No",
            _ => null,
        },
        _ => null,
    };

    /// <summary>窗口流：MessageBox.Show(...) 静态调用直通（信息框 的英文原名写法）。</summary>
    private string? TranspileWindowStaticCall(MemberCallNode call)
    {
        if (call.InstanceName is not ("MessageBox" or "消息框")) return null;
        if (call.MethodName is not ("Show" or "显示")) return null;
        if (call.Args.Count is 0 or > 4)
            throw new InvalidOperationException("MessageBox.Show 支持 1 到 4 个参数（消息、标题、按钮、图标）。");
        return $"System.Windows.MessageBox.Show({string.Join(", ", call.Args.Select(arg => Expr(arg)))})";
    }

    private bool TryTranspileFormAction(MemberAccessNode access, out string expression)
    {
        if (TryResolveFormName(access.InstanceName, out string? formName))
        {
            EnsureFormSourceImported(formName!, access.Line, access.Col);
            string formLiteral = Literal(formName!);
            expression = access.MemberName switch
            {
                "窗口打开" => $"Epl_ShowForm({formLiteral})",
                "窗口隐藏" => $"Epl_HideForm({formLiteral})",
                "销毁" => $"Epl_CloseForm({formLiteral})",
                _ => string.Empty,
            };
            return expression.Length > 0;
        }
        expression = string.Empty;
        return false;
    }

    private void ValidateVisualControlMember(string instanceName, string property)
    {
        instanceName = ResolveControlInstanceName(instanceName);
        if (!_formMode || !_designerControlNames.TryGetValue(instanceName, out int count))
            throw new InvalidOperationException($"找不到窗体组件“{instanceName}”。");
        if (count != 1)
            throw new InvalidOperationException($"组件名称“{instanceName}”在多个窗体中重复，无法唯一确定。");
        string type = _designerControlTypes[instanceName][0];
        if (type == "TrendChart" && property is ("SeriesName" or "Unit" or "MinValue" or "MaxValue" or "TimeWindowSeconds" or "ValueTickInterval" or "TimeTickIntervalSeconds" or "LineColor" or "GridColor" or "AxisColor" or "PlotBackground" or "SurfaceColor" or "BorderColor" or "StrokeThickness" or "StrokeDashArray" or "XAxisMode" or "InteractionMode" or "TimeFormat" or "ValueFormat" or "AutoScale" or "ShowLegend" or "LegendToggleEnabled" or "ShowEmptyHint" or "ShowMarkers" or "ShowCurrentValue" or "ZoomEnabled" or "MaximumSamples" or "SeriesNames" or "ExportCsv" or "IsZoomed" or "AddPoint" or "AddHistory" or "AddSeries" or "AddSeriesPoint" or "AddSeriesPoints" or "AddSeriesHistory" or "SetSeriesVisible" or "SetSeriesStyle" or "ImportCsv" or "FitToData" or "ClearPoints" or "Value" or "CurrentValue" or "ElapsedSeconds" or "SampleCount")) return;
        if (type == "Timer" && property is ("Interval" or "IsEnabled")) return;
        if (type == "FileWatcher" && property is ("DirectoryPath" or "Filter" or "IncludeSubdirectories" or "IsRunning" or "LastPath" or "LastChangeType")) return;
        if (type == "FileManager" && property == "BaseDirectory") return;
        if (type == "DatabaseConnection" && property is ("Profile" or "Provider" or "Host" or "Port" or "DatabaseName" or "UserName" or "SecretFilePath" or "UseTls" or "TimeoutMs")) return;
        if (type == "SerialPort" && property is ("PortName" or "BaudRate" or "DataBits" or "Parity" or "StopBits" or "Handshake" or "ReadTimeoutMs" or "WriteTimeoutMs" or "NewLine" or "EncodingName" or "DtrEnable" or "RtsEnable" or "IsOpen" or "BytesToRead" or "AvailablePortNames" or "AvailablePortNamesArray")) return;
        if (type == "CipCommunication" && property is ("RemoteAddress" or "Port" or "TimeoutMs" or "BoolAsInt" or "AllowWrites" or "IsConnected")) return;
        if (type == "CanBus" && property is ("Channel" or "BitrateKbps" or "ReadTimeoutMs" or "AllowTransmit" or "IsOpen" or "LastId" or "LastLength" or "LastIsExtended" or "LastDataHex")) return;
        if (type == "Modbus" && property is ("ConnectionMode" or "TransportType" or "RemoteAddress" or "Port" or "TimeoutMs" or "UnitId" or "SerialPortName" or "BaudRate" or "DataBits" or "Parity" or "StopBits" or "AllowWrites" or "IsOpen" or "LastError")) return;
        if (type == "Mqtt" && property is ("Role" or "Host" or "Port" or "TimeoutMs" or "ClientId" or "Username" or "Password" or "RpcTopicPrefix" or "UseTls" or "AllowUntrustedCertificates" or "QosLevel" or "Retained" or "KeepAliveSeconds" or "LastWillTopic" or "LastWillPayload" or "LastWillQos" or "LastWillRetained" or "IsConnected" or "IsRunning" or "IsOpen" or "LastTopic" or "LastPayload" or "LastFileName" or "LastRpcRequestId" or "LastRpcMethod" or "LastRpcPayload" or "LastError")) return;
        if (type == "WebSocketClient" && property is ("Url" or "TimeoutMs" or "IsConnected")) return;
        if (type == "WebSocketServer" && property is ("BindAddress" or "Port" or "TimeoutMs" or "IsRunning" or "IsClientConnected" or "LocalEndpoint")) return;
        if (type == "CameraCapture" && property is ("IsRunning" or "CameraIndex" or "IsSimulated" or "ProviderName")) return;
        if (type == "OpenCV" && property is ("SourcePath" or "OutputPath" or "LastOperation" or "Width" or "Height" or "Channels" or "ContourCount" or "DefectCount" or "TotalDefectArea" or "LargestDefectArea" or "InspectionThreshold" or "MinimumDefectArea" or "InspectionPassed" or "InspectionCycleTimeMs" or "TotalInspections" or "PassedInspections" or "FailedInspections" or "HasInspectionResult" or "IsLoaded" or "HasSelectedRoi" or "RoiX" or "RoiY" or "RoiWidth" or "RoiHeight")) return;
        if (type == "OpcUaClient" && property is ("EndpointUrl" or "TimeoutMs" or "UseSecurity" or "TrustServerCertificate" or "AllowWrites" or "IsConnected" or "IsDemoServerRunning")) return;
        if (type is "OmronFinsUdp" or "OmronFinsTcp" && property is ("RemoteAddress" or "RemotePort" or "TimeoutMs" or "DestinationNode" or "SourceNode" or "ServiceId" or "AllowWrites" or "IsConnected")) return;
        if (type == "TcpServer" && property is ("IsRunning" or "IsClientConnected" or "LocalEndpoint" or "ClientRemoteEndpoint")) return;
        if (type == "TcpClient" && property is ("IsConnected" or "LocalEndpoint" or "RemoteEndpoint")) return;
        bool supported = property switch
        {
            "Text" => type is not ("CipCommunication" or "TcpServer" or "TcpClient" or "SerialPort" or "TrendChart" or "Border"),
            "Background" => type is "Button" or "RepeatButton" or "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "CheckBox" or "RadioButton" or "ToggleButton" or "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView" or "TabControl" or "Slider" or "ScrollBar" or "ProgressBar" or "DatePicker" or "Calendar" or "GroupBox" or "Expander" or "Separator" or "Frame" or "Menu" or "ToolBar" or "StatusBar" or "Label" or "TextBlock" or "Border",
            "Foreground" => type is "Button" or "RepeatButton" or "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "CheckBox" or "RadioButton" or "ToggleButton" or "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView" or "TabControl" or "Slider" or "ScrollBar" or "ProgressBar" or "DatePicker" or "Calendar" or "GroupBox" or "Expander" or "Separator" or "Frame" or "Menu" or "ToolBar" or "StatusBar" or "Label" or "TextBlock",
            "IsEnabled" or "IsVisible" or "ToolTip" => type is not ("CipCommunication" or "TcpServer" or "TcpClient" or "SerialPort"),
            "Width" or "Height" or "Opacity" or "Visibility" => type is not ("CipCommunication" or "TcpServer" or "TcpClient" or "SerialPort" or "Timer" or "FileWatcher" or "FileManager" or "DatabaseConnection" or "CameraCapture" or "OpenCV" or "OpcUaClient" or "OmronFinsUdp" or "OmronFinsTcp" or "Mqtt" or "Modbus" or "CanBus" or "WebSocketClient" or "WebSocketServer"),
            "FontSize" or "FontWeight" => type is not ("CipCommunication" or "TcpServer" or "TcpClient" or "SerialPort" or "Timer" or "FileWatcher" or "FileManager" or "DatabaseConnection" or "CameraCapture" or "OpenCV" or "OpcUaClient" or "OmronFinsUdp" or "OmronFinsTcp" or "Mqtt" or "Modbus" or "CanBus" or "WebSocketClient" or "WebSocketServer"),
            "Minimum" or "Maximum" => type is "Slider" or "ScrollBar" or "ProgressBar",
            "IsReadOnly" => type is "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "DataGrid" or "DatabaseTable",
            "BorderBrush" or "BorderThickness" => type is "Button" or "RepeatButton" or "TextBox" or "MultilineTextBox" or "RichTextBox" or "PasswordBox" or "CheckBox" or "RadioButton" or "ToggleButton" or "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView" or "TabControl" or "Slider" or "ScrollBar" or "ProgressBar" or "DatePicker" or "Calendar" or "GroupBox" or "Expander" or "Separator" or "Frame" or "Menu" or "ToolBar" or "StatusBar" or "Label" or "TextBlock" or "Border",
            "Value" => type is "Slider" or "ScrollBar" or "ProgressBar",
            "IsExpanded" => type == "Expander",
            "AddPoint" or "ClearPoints" => type is "Polyline" or "TrendChart",
            "AddHistory" or "SeriesName" or "Unit" or "MinValue" or "MaxValue" or "TimeWindowSeconds" or "ValueTickInterval" or "TimeTickIntervalSeconds" or "LineColor" or "GridColor" or "AxisColor" or "PlotBackground" or "SurfaceColor" or "BorderColor" or "CurrentValue" or "ElapsedSeconds" or "SampleCount" or "XAxisMode" or "InteractionMode" or "TimeFormat" or "ValueFormat" or "AutoScale" or "ShowLegend" or "ShowEmptyHint" or "ShowMarkers" or "ShowCurrentValue" or "ZoomEnabled" or "MaximumSamples" or "SeriesNames" or "ExportCsv" or "IsZoomed" or "AddSeries" or "AddSeriesPoint" or "AddSeriesPoints" or "AddSeriesHistory" or "SetSeriesVisible" or "SetSeriesStyle" or "ImportCsv" or "FitToData" => type == "TrendChart",
            "Fill" or "Stroke" => type is "Line" or "Polyline" or "Polygon" or "Rectangle" or "Ellipse" or "Path",
            "StrokeThickness" or "StrokeDashArray" => type is "Line" or "Polyline" or "Polygon" or "Rectangle" or "Ellipse" or "Path" or "TrendChart",
            "IsChecked" => type is "CheckBox" or "RadioButton" or "ToggleButton",
            "SelectedIndex" or "SelectedItem" => type is "ComboBox" or "ListBox" or "ListView" or "DataGrid" or "DatabaseTable" or "TreeView",
            "ItemsSource" => type is "ComboBox" or "ListBox" or "ListView" or "DataGrid",
            _ => false,
        };
        if (!supported)
            throw new InvalidOperationException($"组件“{instanceName}”（{type}）不支持属性“{property}”。");
    }

    private static string NormalizeControlProperty(string property) => property switch
    {
        "text" or "文本" or "内容" => "Text",
        "width" or "Width" or "宽度" => "Width",
        "height" or "Height" or "高度" => "Height",
        "opacity" or "Opacity" or "透明度" => "Opacity",
        "fontSize" or "FontSize" or "字号" => "FontSize",
        "fontWeight" or "FontWeight" or "字重" => "FontWeight",
        "minimum" or "Minimum" or "最小值" => "Minimum",
        "maximum" or "Maximum" or "最大值" => "Maximum",
        "isReadOnly" or "IsReadOnly" or "只读" => "IsReadOnly",
        "visibility" or "Visibility" or "可见性" => "Visibility",
        "background" or "Background" or "背景" or "背景色" => "Background",
        "foreground" or "Foreground" or "前景" or "前景色" => "Foreground",
        "borderBrush" or "BorderBrush" or "边框颜色" or "边框色" => "BorderBrush",
        "borderThickness" or "BorderThickness" or "边框粗细" => "BorderThickness",
        "isExpanded" or "IsExpanded" or "展开" => "IsExpanded",
        "fill" or "Fill" or "填充" => "Fill",
        "stroke" or "Stroke" or "描边" => "Stroke",
        "strokeThickness" or "StrokeThickness" or "线宽" => "StrokeThickness",
        "strokeDashArray" or "StrokeDashArray" or "线型" => "StrokeDashArray",
        "enabled" or "IsEnabled" or "启用" => "IsEnabled",
        "IsRunning" or "正在运行" => "IsRunning",
        "IsClientConnected" or "客户端已连接" => "IsClientConnected",
        "IsConnected" or "已连接" => "IsConnected",
        "IsOpen" or "已打开" => "IsOpen",
        "LastTopic" or "最近主题" => "LastTopic",
        "LastPayload" or "最近消息" => "LastPayload",
        "LastFileName" or "最近文件名" => "LastFileName",
        "LastRpcRequestId" or "最近RPC请求ID" => "LastRpcRequestId",
        "LastRpcMethod" or "最近RPC方法" => "LastRpcMethod",
        "LastRpcPayload" or "最近RPC请求内容" => "LastRpcPayload",
        "BytesToRead" or "待读字节数" => "BytesToRead",
        "BitrateKbps" or "CAN波特率" or "波特率" => "BitrateKbps",
        "Channel" or "CAN通道" or "通道" => "Channel",
        "LastId" or "最近帧ID" => "LastId",
        "LastLength" or "最近帧长度" => "LastLength",
        "LastIsExtended" or "最近帧为扩展帧" => "LastIsExtended",
        "LastDataHex" or "最近帧数据" => "LastDataHex",
        "AllowTransmit" or "允许发送" => "AllowTransmit",
        "AvailablePortNames" or "可用串口" => "AvailablePortNames",
        "AvailablePortNamesArray" or "可用串口数组" => "AvailablePortNamesArray",
        "ItemsSource" or "数据源" => "ItemsSource",
        "PortName" or "portName" or "端口名" or "串口名" => "PortName",
        "BaudRate" or "baudRate" or "波特率" => "BaudRate",
        "DataBits" or "dataBits" or "数据位" => "DataBits",
        "Parity" or "校验位" => "Parity",
        "StopBits" or "停止位" => "StopBits",
        "Handshake" or "流控制" or "握手" => "Handshake",
        "ReadTimeoutMs" or "读取超时" => "ReadTimeoutMs",
        "WriteTimeoutMs" or "写入超时" => "WriteTimeoutMs",
        "NewLine" or "行结束符" => "NewLine",
        "EncodingName" or "编码名称" => "EncodingName",
        "DtrEnable" or "DTR" => "DtrEnable",
        "RtsEnable" or "RTS" => "RtsEnable",
        "interval" or "Interval" or "间隔" => "Interval",
        "EndpointUrl" or "endpointUrl" or "Endpoint" or "端点" => "EndpointUrl",
        "TimeoutMs" or "timeoutMs" or "超时" => "TimeoutMs",
        "UseSecurity" or "useSecurity" or "启用安全" => "UseSecurity",
        "TrustServerCertificate" or "trustServerCertificate" or "信任服务器证书" => "TrustServerCertificate",
        "本地端点" or "LocalEndpoint" => "LocalEndpoint",
        "远程端点" or "RemoteEndpoint" => "RemoteEndpoint",
        "客户端远程端点" or "ClientRemoteEndpoint" => "ClientRemoteEndpoint",
        "AllowWrites" or "allowWrites" or "允许写入" => "AllowWrites",
        "BrokerRole" or "角色" => "Role",
        "MqttHost" or "服务器地址" => "Host",
        "ClientId" or "客户端ID" => "ClientId",
        "Username" or "用户名" => "Username",
        "Password" or "密码" => "Password",
        "RpcTopicPrefix" or "RPC主题前缀" => "RpcTopicPrefix",
        "BaseDirectory" or "baseDirectory" or "RootDirectory" or "根目录" => "BaseDirectory",
        "DirectoryPath" or "directoryPath" or "目录" or "监视目录" => "DirectoryPath",
        "Filter" or "filter" or "筛选" or "文件筛选" => "Filter",
        "IncludeSubdirectories" or "includeSubdirectories" or "包含子目录" => "IncludeSubdirectories",
        "LastPath" or "lastPath" or "最后路径" => "LastPath",
        "LastChangeType" or "lastChangeType" or "最后变化类型" => "LastChangeType",
        "visible" or "IsVisible" or "可见" => "IsVisible",
        "tooltip" or "ToolTip" or "提示" => "ToolTip",
        "value" or "Value" or "值" => "Value",
        "checked" or "IsChecked" or "选中" => "IsChecked",
        "SelectedIndex" or "selectedIndex" or "选择索引" => "SelectedIndex",
        "SelectedItem" or "selectedItem" or "选择项" => "SelectedItem",
        _ => property,
    };

    /// <summary>
    /// 按组件类型把中文属性别名映射到真实属性名。
    /// 同一个中文词在不同组件上含义不同（例如 MQTT 的“地址”是 Host，
    /// Modbus/CIP 的“地址”是 RemoteAddress），因此必须结合组件类型判断。
    /// 代码里写的属性赋值发生在组件创建之后，始终覆盖设计器属性面板中的值。
    /// </summary>
    private static string NormalizeComponentProperty(string type, string property) => (type, property) switch
    {
        ("Timer", "时间" or "间隔毫秒" or "触发间隔") => "Interval",
        // 全局别名“波特率”先被规范化为 CAN 的 BitrateKbps，串口需按类型纠正。
        ("SerialPort", "BitrateKbps" or "CAN波特率") => "BaudRate",
        ("CipCommunication", "地址" or "目标地址" or "远程地址" or "IP") => "RemoteAddress",
        ("CipCommunication", "端口" or "目标端口") => "Port",
        ("Modbus", "地址" or "目标地址" or "远程地址" or "IP") => "RemoteAddress",
        ("Modbus", "端口" or "目标端口") => "Port",
        ("OmronFinsUdp" or "OmronFinsTcp", "地址" or "目标地址" or "远程地址" or "IP") => "RemoteAddress",
        ("OmronFinsUdp" or "OmronFinsTcp", "端口" or "目标端口") => "RemotePort",
        ("Mqtt", "地址" or "主机" or "服务器") => "Host",
        ("Mqtt", "端口" or "代理端口") => "Port",
        ("OpcUaClient", "地址" or "端点地址") => "EndpointUrl",
        ("TcpClient", "地址" or "目标地址" or "远程地址" or "IP") => "RemoteAddress",
        ("TcpClient", "端口" or "目标端口") => "Port",
        _ => property,
    };

    private static string CipMemberCallArgs(MemberCallNode call, int expectedArgumentCount, Func<string> generate)
    {
        if (call.Args.Count != expectedArgumentCount)
            throw new InvalidOperationException($"组件方法“{call.MethodName}”需要 {expectedArgumentCount} 个参数，实际为 {call.Args.Count} 个。");
        return generate();
    }

    private static string CipMemberCallArgs(MemberCallNode call, int minArgumentCount, int maxArgumentCount, Func<string> generate)
    {
        if (call.Args.Count < minArgumentCount || call.Args.Count > maxArgumentCount)
            throw new InvalidOperationException($"组件方法“{call.MethodName}”需要 {minArgumentCount} 到 {maxArgumentCount} 个参数，实际为 {call.Args.Count} 个。");
        return generate();
    }

    private static string[] ParseItems(string items) => items.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string Literal(string value) => JsonSerializer.Serialize(value,
        new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static string Number(double value) => value.ToString("0.#################", CultureInfo.InvariantCulture);

    // ---------- 表达式 ----------

    private string Expr(ExprNode node) => node switch
    {
        NumberNode n => n.RawText ?? n.Value.ToString("0.#################", CultureInfo.InvariantCulture),
        StringNode s => "\"" + EscapeString(s.Value) + "\"",
        VerbatimStringNode v => "@\"" + v.Value.Replace("\"", "\"\"") + "\"",
        InterpolatedStringNode interpolated => TranspileInterpolatedString(interpolated),
        CharacterNode character => "'" + EscapeCharacter(character.Value) + "'",
        UninitializedNode => "default",
        BoolNode b => b.Value ? "true" : "false",
        NullNode => "null",
        IdentifierNode i => GetVariableReference(i.Name),
        ArrayLiteralNode array => $"new dynamic[] {{ {string.Join(", ", array.Items.Select(Expr))} }}",
        ObjectCreationNode creation => $"new {CSharpType(creation.TypeName)}()",
        ArrayCreationNode creation => $"new {CSharpType(creation.ElementType)}[Convert.ToInt32({Expr(creation.Length)}, CultureInfo.InvariantCulture)]",
        IndexAccessNode indexAccess => $"{Expr(indexAccess.Target)}[{IndexArgument(indexAccess.Index)}]",
        CastNode cast => $"({CSharpType(cast.TypeName)})({Expr(cast.Value)})",
        ConditionalNode conditional => $"({Expr(conditional.Condition)} ? {Expr(conditional.WhenTrue)} : {Expr(conditional.WhenFalse)})",
        BinaryNode b => EmitBinaryExpression(b),
        UnaryNode u => EmitUnaryExpression(u),
        MemberCallNode memberCall => TranspileMemberCall(memberCall),
        NullConditionalMemberCallNode memberCall => $"{GetVariableReference(memberCall.InstanceName)}?.{memberCall.MethodName}{GenericTypeArguments(memberCall.TypeArguments)}({string.Join(", ", memberCall.Args.Select(Expr))})",
        MemberAccessNode memberAccess => TranspileMemberAccess(memberAccess),
        NullConditionalMemberAccessNode memberAccess => $"{GetVariableReference(memberAccess.InstanceName)}?.{memberAccess.MemberName}",
        CallNode c => TranspileCall(c),
        _ => throw new InvalidOperationException($"未知表达式节点 {node.GetType().Name}"),
    };

    private string TranspileAddTrayMenuItem(CallNode call)
    {
        if (call.Args.Count != 2)
            throw new InvalidOperationException($"命令“{call.Name}”需要 2 个参数，实际为 {call.Args.Count} 个。");
        if (call.Args[1] is not StringNode handlerArgument)
            throw new InvalidOperationException("添加托盘菜单项的第二个参数必须是无参数子程序的名称字符串。");
        string handlerName = handlerArgument.Value;
        FuncDeclNode? function = _currentProgram?.Funcs.FirstOrDefault(item => item.Name == handlerName);
        if (function is null)
            throw new InvalidOperationException($"托盘菜单项处理子程序“{handlerName}”不存在。");
        if (function.Params.Count != 0)
            throw new InvalidOperationException($"托盘菜单项处理子程序“{handlerName}”不能声明参数。");
        if (_functionSourcePaths is not null && _functionSourcePaths.TryGetValue(handlerName, out string? sourcePath))
            EnsureSourceImported(sourcePath, handlerName, call.Line, call.Col);
        return $"Epl_AddTrayMenuItem({Expr(call.Args[0])}, () => Epl_{handlerName}())";
    }

    private string TranspileCall(CallNode c)
    {
        if (c.TypeArguments is { Count: > 0 })
            throw new InvalidOperationException("泛型方法调用需要使用类型限定形式，例如 类型.方法<类型参数>(参数)。");
        if (_functionSourcePaths is not null && _functionSourcePaths.TryGetValue(c.Name, out string? sourcePath))
            EnsureSourceImported(sourcePath, c.Name, c.Line, c.Col);
        EnsureStringTargetImport(c);
        return c.Name switch
        {
            "输出" => $"RuntimeLib.Print({string.Join(", ", c.Args.Select(Expr))})",
            "输入" => $"RuntimeLib.InputLine({string.Join(", ", c.Args.Select(Expr))})",
            "远程数据库测试连接" => WindowCall(c, 1, args => $"global::EplStudio.Runtime.Database.RemoteDatabaseConnector.TestConnection(({args[0]}) as global::EplStudio.Runtime.Database.DatabaseConnectionProfile ?? throw new InvalidOperationException(\"远程数据库资料无效。\"))"),
            "远程数据库标量查询" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.RemoteDatabaseConnector.ExecuteScalar(({args[0]}) as global::EplStudio.Runtime.Database.DatabaseConnectionProfile ?? throw new InvalidOperationException(\"远程数据库资料无效。\"), Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? args[2] : "null")})"),
            "远程数据库只读查询" => WindowCall(c, 2, 4, args => $"global::EplStudio.Runtime.Database.RemoteDatabaseConnector.ExecuteReadOnlyRows(({args[0]}) as global::EplStudio.Runtime.Database.DatabaseConnectionProfile ?? throw new InvalidOperationException(\"远程数据库资料无效。\"), Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length >= 3 ? args[2] : "null")}, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "500")})"),
            "远程数据库执行SQL" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.RemoteDatabaseConnector.ExecuteNonQuery(({args[0]}) as global::EplStudio.Runtime.Database.DatabaseConnectionProfile ?? throw new InvalidOperationException(\"远程数据库资料无效。\"), Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? args[2] : "null")})"),
            "数据库连接资料" => WindowCall(c, 8, args => $"global::EplStudio.Runtime.Database.DatabaseConnectionProfile.Validate(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture), Convert.ToString({args[3]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[4]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[5]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[6]}, CultureInfo.CurrentCulture), Convert.ToInt32({args[7]}, CultureInfo.InvariantCulture))"),
            "SQLite创建数据库" => WindowCall(c, 1, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.CreateDatabase(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SQLite配置历史数据库" => WindowCall(c, 1, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ConfigureHistorianDatabase(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SQLite备份数据库" => WindowCall(c, 2, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.BackupDatabase(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SQLite校验数据库完整性" => WindowCall(c, 1, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ValidateDatabaseIntegrity(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SQLite恢复为副本" => WindowCall(c, 2, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.RestoreDatabaseCopy(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SQLite执行SQL" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ExecuteNonQuery(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? args[2] : "null")})"),
            "SQLite执行事务" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ExecuteTransaction(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]}, {(args.Length == 3 ? args[2] : "null")})"),
            "SQLite执行迁移" => WindowCall(c, 2, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ApplyMigrations(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "CSV刷新表格" => TranspileCsvRefreshTableCall(c),
            "CSV设置表格可编辑" => TranspileCsvSetTableEditableCall(c),
            "CSV保存表格" => TranspileCsvSaveTableCall(c),
            "CSV撤销表格" => TranspileCsvDiscardTableCall(c),
            "设置向导模式" => TranspileWizardCall(c, 2, 2, "Epl_SetWizardMode"),
            "向导下一步" => TranspileWizardCall(c, 1, 1, "Epl_MoveWizardPage", direction: 1),
            "向导上一步" => TranspileWizardCall(c, 1, 1, "Epl_MoveWizardPage", direction: -1),
            "向导跳转到页" => TranspileWizardCall(c, 2, 2, "Epl_GoToWizardPage", includePageIndex: true),
            "向导当前页" => TranspileWizardCall(c, 1, 1, "Epl_GetWizardPageIndex"),
            "向导页数" => TranspileWizardCall(c, 1, 1, "Epl_GetWizardPageCount"),
            "SQLite刷新表格" => TranspileSqliteRefreshTableCall(c),
            "SQLite刷新表格分页" => TranspileSqliteRefreshTablePageCall(c),
            "SQLite设置表格可编辑" => TranspileSqliteSetTableEditableCall(c),
            "SQLite提交表格" => TranspileSqliteCommitTableCall(c),
            "SQLite撤销表格" => TranspileSqliteDiscardTableCall(c),
            "SQLite导出CSV" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ExportTableCsv(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? $"Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture)" : "10000")})"),
            "SQLite导入CSV" => WindowCall(c, 3, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ImportTableCsv(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[2]})"),
            "SQLite参数化查询" => WindowCall(c, 3, 4, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ExecuteParameterizedReadOnlyQuery(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[2]}, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "500")})"),
            "SQLite查询单值" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.Database.SqliteDataSource.ExecuteScalar(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? args[2] : "null")})"),
            "Base64编码" => WindowCall(c, 1, args => $"CryptoFunctions.Base64Encode(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "Base64解码" => WindowCall(c, 1, args => $"CryptoFunctions.Base64Decode(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "十六进制编码" => WindowCall(c, 1, args => $"CryptoFunctions.HexEncode({args[0]})"),
            "十六进制解码" => WindowCall(c, 1, args => $"CryptoFunctions.HexDecode(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "SHA256文本" => WindowCall(c, 1, args => $"CryptoFunctions.Sha256Hex(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "分页报表文本" => WindowCall(c, 2, 3, args => $"global::EplStudio.Runtime.ReportFunctions.ExportPagedText({args[0]}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 3 ? $"Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture)" : "25")})"),
            "导出报表打印预览" => WindowCall(c, 3, 4, args => $"global::EplStudio.Runtime.ReportFunctions.ExportHtmlPreview({args[0]}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "25")})"),
            "导出报表CSV" => WindowCall(c, 2, args => $"global::EplStudio.Runtime.ReportFunctions.ExportCsv({args[0]}, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "生成AES256密钥" => WindowCall(c, 0, _ => "CryptoFunctions.GenerateAes256KeyBase64()"),
            "保护文本当前用户" => WindowCall(c, 1, args => $"CryptoFunctions.ProtectTextForCurrentWindowsUser(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "恢复保护文本当前用户" => WindowCall(c, 1, args => $"CryptoFunctions.UnprotectTextForCurrentWindowsUser(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "AESGCM加密" => WindowCall(c, 2, args => $"CryptoFunctions.AesGcmEncryptToBase64(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "AESGCM解密" => WindowCall(c, 2, args => $"CryptoFunctions.AesGcmDecryptFromBase64(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "ModbusCRC16" => WindowCall(c, 1, args => $"ModbusFunctions.ComputeCrc16({args[0]})"),
            "Modbus附加CRC16" => WindowCall(c, 1, args => $"ModbusFunctions.AppendCrc16({args[0]})"),
            "Modbus校验CRC16" => WindowCall(c, 1, args => $"ModbusFunctions.ValidateCrc16({args[0]})"),
            "Modbus读线圈请求" => WindowCall(c, 3, args => $"ModbusFunctions.BuildReadCoilsRequest(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "Modbus解析读线圈响应" => WindowCall(c, 3, args => $"ModbusFunctions.ParseReadCoilsResponse({args[0]}, Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "Modbus读保持寄存器请求" => WindowCall(c, 3, args => $"ModbusFunctions.BuildReadHoldingRegistersRequest(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "Modbus读输入寄存器请求" => WindowCall(c, 3, args => $"ModbusFunctions.BuildReadInputRegistersRequest(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "Modbus解析读寄存器响应" => WindowCall(c, 3, args => $"ModbusFunctions.ParseReadHoldingRegistersResponse({args[0]}, Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "Modbus解析读输入寄存器响应" => WindowCall(c, 3, args => $"ModbusFunctions.ParseReadInputRegistersResponse({args[0]}, Convert.ToInt32({args[1]}, CultureInfo.InvariantCulture), Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture))"),
            "和校验8" => WindowCall(c, 1, args => $"ModbusFunctions.ComputeChecksum8({args[0]})"),
            "附加和校验8" => WindowCall(c, 1, args => $"ModbusFunctions.AppendChecksum8({args[0]})"),
            "校验和校验8" => WindowCall(c, 1, args => $"ModbusFunctions.ValidateChecksum8({args[0]})"),
            "注册表读取文本" => WindowCall(c, 3, 4, args => $"WindowsSystemSupport.ReadRegistryString(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToString({args[3]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")})"),
            "注册表写入文本" => WindowCall(c, 4, args => $"WindowsSystemSupport.WriteRegistryString(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[3]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "注册表读取整数" => WindowCall(c, 3, 4, args => $"WindowsSystemSupport.ReadRegistryInteger(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length == 4 ? $"Convert.ToInt64({args[3]}, CultureInfo.CurrentCulture)" : "0L")})"),
            "注册表写入整数" => WindowCall(c, 4, args => $"WindowsSystemSupport.WriteRegistryInteger(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToInt64({args[3]}, CultureInfo.CurrentCulture))"),
            "注册表值存在" => WindowCall(c, 3, args => $"WindowsSystemSupport.RegistryValueExists(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "注册表删除值" => WindowCall(c, 3, args => $"WindowsSystemSupport.DeleteRegistryValue(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "取特殊目录" => WindowCall(c, 1, args => $"WindowsSystemSupport.GetSpecialFolderPath(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "取执行文件名" => WindowCall(c, 0, _ => "WindowsSystemSupport.GetExecutablePath()"),
            "创建快捷方式" => WindowCall(c, 2, 5, args => $"WindowsSystemSupport.CreateShortcut(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length > 2 ? $"Convert.ToString({args[2]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")}, {(args.Length > 3 ? $"Convert.ToString({args[3]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")}, {(args.Length > 4 ? $"Convert.ToString({args[4]}, CultureInfo.CurrentCulture) ?? string.Empty" : "string.Empty")})"),
            "删除快捷方式" => WindowCall(c, 1, args => $"WindowsSystemSupport.DeleteShortcut(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "查询进程快照" => WindowCall(c, 0, 1, args => $"global::EplStudio.Runtime.ProcessDiagnostics.GetProcessSnapshot({(args.Length == 1 ? $"Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture)" : "200")})"),
            "运行受控进程" => WindowCall(c, 1, 4, args => $"global::EplStudio.Runtime.ProcessDiagnostics.RunToCompletion(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {(args.Length > 1 ? args[1] : "null")}, {(args.Length > 2 ? $"Convert.ToInt32({args[2]}, CultureInfo.InvariantCulture)" : "10000")}, {(args.Length > 3 ? $"Convert.ToInt32({args[3]}, CultureInfo.InvariantCulture)" : "1048576")})"),
            "终止进程树" => WindowCall(c, 1, args => $"global::EplStudio.Runtime.ProcessDiagnostics.KillProcessTree(Convert.ToInt32({args[0]}, CultureInfo.InvariantCulture))"),
            "授权本地桌面自动化" => WindowCall(c, 1, args => $"Epl_DesktopAutomationAuthorize({args[0]})"),
            "取消桌面自动化" => WindowCall(c, 0, _ => "Epl_DesktopAutomationCancel()"),
            "本机REST服务启动" or "本机REST服务处理请求" or "本机REST服务停止" => TranspileNetworkCall(c),
            "HTTP获取" => TranspileNetworkCall(c),
            "HTTP提交" => TranspileNetworkCall(c),
            "HTTP请求" => TranspileNetworkCall(c),
            "HTTP代理请求" => TranspileNetworkCall(c),
            "HTTP下载文件" => TranspileNetworkCall(c),
            "HTTP代理下载文件" => TranspileNetworkCall(c),
            "HTTP断点续传下载" => TranspileNetworkCall(c),
            "HTTP代理断点续传下载" => TranspileNetworkCall(c),
            "WebSocket请求文本" => TranspileNetworkCall(c),
            "FTP列出目录" or "FTP下载文件" or "FTP断点续传下载" or "FTP上传文件" or "FTP断点续传上传" or "FTP删除文件" or "FTP创建目录" => TranspileFtpCall(c),
            "邮件SMTP发送" or "邮件POP3收取" => TranspileMailCall(c),
            "域名解析" => TranspileNetworkCall(c),
            "本机IP地址" => TranspileNetworkCall(c),
            "网络Ping" => TranspileNetworkCall(c),
            "UDP发送文本" => TranspileNetworkCall(c),
            "UDP接收文本" => TranspileNetworkCall(c),
            "UDP监听文本" => TranspileNetworkCall(c),
            "UDP广播文本" => TranspileNetworkCall(c),
            "UDP发送十六进制" => TranspileNetworkCall(c),
            "UDP接收十六进制" => TranspileNetworkCall(c),
            "UDP回环文本" => TranspileNetworkCall(c),
            "UDP回环十六进制" => TranspileNetworkCall(c),
            "UDP发送字节" => TranspileNetworkCall(c),
            "UDP接收字节" => TranspileNetworkCall(c),
            "本地时间戳" => TranspileNetworkCall(c),
            "创建线程" => TranspileCreateThread(c),
            "获取当前线程" => RequireArgumentCount(c, 0, "获取当前线程", () => "global::System.Threading.Thread.CurrentThread"),
            "线程休眠" => RequireArgumentCount(c, 1, "线程休眠", () => $"global::System.Threading.Thread.Sleep(Convert.ToInt32({Expr(c.Args[0])}, CultureInfo.InvariantCulture))"),
            "让出线程" => RequireArgumentCount(c, 0, "让出线程", () => "global::System.Threading.Thread.Yield()"),
            "当前线程编号" => RequireArgumentCount(c, 0, "当前线程编号", () => "global::System.Threading.Thread.CurrentThread.ManagedThreadId"),
            "按键是否按下" when _formMode => WindowCall(c, 1, args => $"System.Windows.Input.Keyboard.IsKeyDown(Epl_ParseKey({args[0]}))"),
            "设置控件位置" when _formMode => WindowCall(c, 3, args => $"Epl_SetControlPosition(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]}, {args[2]})"),
            "控件文本" when _formMode => $"Epl_GetControlText({string.Join(", ", c.Args.Select(Expr))})",
            "设置控件文本" when _formMode => $"Epl_SetControlText({string.Join(", ", c.Args.Select(Expr))})",
            "打开文件对话框" when _formMode => TranspileFileDialogCall(c, save: false),
            "保存文件对话框" when _formMode => TranspileFileDialogCall(c, save: true),
            "信息框" when _formMode => $"System.Windows.MessageBox.Show({string.Join(", ", c.Args.Select(Expr))})",
            // 弹出询问/确认返回逻辑（按钮 + 图标 + 返回值由转译器封装），其余三个纯提示。
            "弹出询问" when _formMode => RequireArgumentCountRange(c, 1, 2, "弹出询问", () =>
            {
                string title = c.Args.Count == 2 ? Expr(c.Args[1]) : Literal("询问");
                return $"(System.Windows.MessageBox.Show({Expr(c.Args[0])}, {title}, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)";
            }),
            "弹出确认" when _formMode => RequireArgumentCountRange(c, 1, 2, "弹出确认", () =>
            {
                string title = c.Args.Count == 2 ? Expr(c.Args[1]) : Literal("确认");
                return $"(System.Windows.MessageBox.Show({Expr(c.Args[0])}, {title}, MessageBoxButton.OKCancel, MessageBoxImage.Information) == MessageBoxResult.OK)";
            }),
            "弹出警告" when _formMode => RequireArgumentCountRange(c, 1, 2, "弹出警告", () =>
            {
                string title = c.Args.Count == 2 ? Expr(c.Args[1]) : Literal("警告");
                return $"System.Windows.MessageBox.Show({Expr(c.Args[0])}, {title}, MessageBoxButton.OK, MessageBoxImage.Warning)";
            }),
            "弹出错误" when _formMode => RequireArgumentCountRange(c, 1, 2, "弹出错误", () =>
            {
                string title = c.Args.Count == 2 ? Expr(c.Args[1]) : Literal("错误");
                return $"System.Windows.MessageBox.Show({Expr(c.Args[0])}, {title}, MessageBoxButton.OK, MessageBoxImage.Error)";
            }),
            "弹出提示" when _formMode => RequireArgumentCountRange(c, 1, 2, "弹出提示", () =>
            {
                string title = c.Args.Count == 2 ? Expr(c.Args[1]) : Literal("提示");
                return $"System.Windows.MessageBox.Show({Expr(c.Args[0])}, {title}, MessageBoxButton.OK, MessageBoxImage.Information)";
            }),
            "弹出询问" or "弹出确认" or "弹出警告" or "弹出错误" or "弹出提示"
                => throw new InvalidOperationException("弹窗函数只能在窗口程序中使用；控制台程序请使用 输出()。"),
            "显示窗体" when _formMode => $"Epl_ShowForm({string.Join(", ", c.Args.Select(Expr))})",
            "隐藏窗体" when _formMode => $"Epl_HideForm({string.Join(", ", c.Args.Select(Expr))})",
            "关闭窗体" when _formMode => $"Epl_CloseForm({string.Join(", ", c.Args.Select(Expr))})",
            "设置窗体标题" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormTitle({args[0]}, {args[1]})"),
            "设置窗体尺寸" when _formMode => WindowCall(c, 3, args => $"Epl_SetFormSize({args[0]}, {args[1]}, {args[2]})"),
            "设置窗体位置" when _formMode => WindowCall(c, 3, args => $"Epl_SetFormPosition({args[0]}, {args[1]}, {args[2]})"),
            "设置窗体状态" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormState({args[0]}, {args[1]})"),
            "执行窗体操作" when _formMode => WindowCall(c, 2, args => $"Epl_PerformWindowAction(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "设置窗体图标" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormIcon({args[0]}, {args[1]})"),
            "设置窗体背景色" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormBackground({args[0]}, {args[1]})"),
            "设置窗体主题" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormTheme(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "设置窗体无边框" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormBorderless(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            "启用窗体拖动" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormDrag(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            "设置窗体透明度" when _formMode => WindowCall(c, 2, args => $"Epl_SetFormOpacity(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "设置窗体属性" when _formMode => WindowCall(c, 3, args => $"Epl_SetFormProperty(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[2]})"),
            "取窗体属性" when _formMode => WindowCall(c, 2, args => $"Epl_GetFormProperty(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString({args[1]}, CultureInfo.CurrentCulture) ?? string.Empty)"),
            "窗体淡入" when _formMode => WindowCall(c, 2, args => $"Epl_FadeIn(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "绑定窗体快捷键" when _formMode => WindowCall(c, 3, args => $"Epl_BindFormShortcut(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]}, {args[2]})"),
            "设置窗体置顶" when _formMode => WindowCall(c, 2, args => $"Epl_GetForm(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty).Topmost = Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture)"),
            "设置窗体任务栏显示" when _formMode => WindowCall(c, 2, args => $"Epl_GetForm(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty).ShowInTaskbar = Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture)"),
            "设置窗体可调整" when _formMode => WindowCall(c, 2, args => $"Epl_GetForm(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty).ResizeMode = Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture) ? ResizeMode.CanResize : ResizeMode.NoResize"),
            "记住窗体状态" when _formMode => WindowCall(c, 2, args => $"Epl_RememberFormState(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            "启动时最小化" when _formMode => WindowCall(c, 2, args => $"Epl_SetStartupMinimized(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            "关闭时隐藏到托盘" when _formMode => WindowCall(c, 2, args => $"Epl_CloseToTray(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean({args[1]}, CultureInfo.CurrentCulture))"),
            "关闭确认" when _formMode => WindowCall(c, 2, args => $"Epl_CloseConfirmation(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]})"),
            "启用系统托盘" when _formMode => WindowCall(c, 2, 3, args => $"Epl_EnableTray(Convert.ToString({args[0]}, CultureInfo.CurrentCulture) ?? string.Empty, {args[1]}, {(args.Length == 3 ? args[2] : "null")})"),
            "添加托盘菜单项" when _formMode => TranspileAddTrayMenuItem(c),
            "添加托盘菜单分隔线" when _formMode => WindowCall(c, 0, _ => "Epl_AddTrayMenuSeparator()"),
            "清空托盘菜单" when _formMode => WindowCall(c, 0, _ => "Epl_ClearTrayMenu()"),
            "设置托盘图标" when _formMode => WindowCall(c, 1, args => $"Epl_SetTrayIcon({args[0]})"),
            "恢复托盘默认图标" when _formMode => WindowCall(c, 0, _ => "Epl_SetTrayIcon(\"default\")"),
            "设置开机自启" when _formMode => WindowCall(c, 1, args => $"Epl_SetStartup(Convert.ToBoolean({args[0]}, CultureInfo.CurrentCulture))"),
            "开机自启_当前用户" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.EnableCurrentUser()"),
            "开机自启_全部用户" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.EnableAllUsers()"),
            "开机自启_启动文件夹" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.EnableStartupFolder()"),
            "取消自启" or "取消开机自启" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.CancelCurrentUserStartup()"),
            "取消开机自启_当前用户" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.DisableCurrentUser()"),
            "取消开机自启_全部用户" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.DisableAllUsers()"),
            "取消开机自启_启动文件夹" when _formMode => WindowCall(c, 0, _ => "WindowsStartupManager.DisableStartupFolder()"),
            "确保单实例" when _formMode => WindowCall(c, 0, _ => "Epl_EnsureSingleInstance()"),
            "读取布尔标签" when _formMode => CipCall(c, 2, () => $"Epl_GetCipClient({Expr(c.Args[0])}).ReadBoolTag({Expr(c.Args[1])})"),
            "读取整数标签" when _formMode => CipCall(c, 2, () => $"Epl_GetCipClient({Expr(c.Args[0])}).ReadInt16Tag({Expr(c.Args[1])})"),
            "写入布尔标签" when _formMode => CipCall(c, 3, () => $"Epl_CipWriteBool({Expr(c.Args[0])}, {Expr(c.Args[1])}, {Expr(c.Args[2])})"),
            "写入整数标签" when _formMode => CipCall(c, 3, () => $"Epl_CipWriteInt16({Expr(c.Args[0])}, {Expr(c.Args[1])}, {Expr(c.Args[2])})"),
            "API调用" => TranspileNativeApiCall(c),
            "sizeof" => TranspileSizeOf(c),
            "typeof" => TranspileTypeOf(c),
            _ => $"Epl_{c.Name}({string.Join(", ", c.Args.Select(Expr))})",
        };
    }

    private static string GenericTypeArguments(List<string>? typeArguments) =>
        typeArguments is { Count: > 0 }
            ? $"<{string.Join(", ", typeArguments.Select(typeName => CSharpType(typeName)))}>"
            : string.Empty;

    private string TranspileMemberAccess(MemberAccessNode access)
    {
        EnsureFormImportForQualifiedName(access.InstanceName, access.Line, access.Col);
        if (access.InstanceName is "文本" or "字符串" or "string" or "String" &&
            access.MemberName is "Empty" or "空文本")
            return "string.Empty";
        // 数学常量：数学.圆周率 / 数学.自然常数
        if (access.InstanceName is "数学" or "Math" && access.MemberName is "圆周率" or "PI" or "Pi")
            return "global::System.Math.PI";
        if (access.InstanceName is "数学" or "Math" && access.MemberName is "自然常数" or "E")
            return "global::System.Math.E";
        // 窗口流：消息框按钮 / 图标 / 返回值枚举允许直接写 C# 原名或中文别名，
        // 否则这些裸类型名会被当成窗体组件名校验而报 EPL3001。
        if (IsWindowEnumTypeName(access.InstanceName) && !_declaredVariableNames.Contains(access.InstanceName))
        {
            string? enumMember = MapWindowEnumMember(access.InstanceName, access.MemberName);
            if (enumMember is null)
                throw new InvalidOperationException(
                    $"类型“{access.InstanceName}”不支持成员“{access.MemberName}”；可用成员见 语言规范 消息框小节。");
            return $"global::System.Windows.{WindowEnumClrName(access.InstanceName)}.{enumMember}";
        }
        // 数组 / 集合 / 字符串变量的长度属性（含中文 数量）不再被误判为窗体控件（EPL3001）
        if (access.MemberName is "Length" or "LongLength" or "Count" or "数量" &&
            _declaredVariableNames.Contains(access.InstanceName))
            return $"{GetVariableReference(access.InstanceName)}.{(access.MemberName is "数量" ? "Count" : access.MemberName)}";
        // 时间类型的静态属性：日期时间.当前 / UtcNow / 今天 / 最小值，时间间隔.零 …
        if (IsTimeStaticTypeName(access.InstanceName) && !_declaredVariableNames.Contains(access.InstanceName))
        {
            string? staticTimeProperty = MapTimeStaticProperty(access.InstanceName, access.MemberName);
            if (staticTimeProperty is null)
                throw new InvalidOperationException(
                    $"时间类型“{access.InstanceName}”不支持属性“{access.MemberName}”；可用 当前/现在/UTC/今天/最小值/最大值/零。");
            return staticTimeProperty;
        }
        // DateTime / TimeSpan / DateTimeOffset 变量的实例属性（年月日时分秒、星期、TotalDays …）
        if (_timeInstanceVariables.Contains(access.InstanceName))
        {
            string? timeProperty = MapTimeInstanceProperty(access.MemberName);
            if (timeProperty is null)
                throw new InvalidOperationException(
                    $"时间变量“{access.InstanceName}”不支持属性“{access.MemberName}”；可用 年/月/日/时/分/秒/星期/日期部分/当天时间/总天数/总小时数/总分钟数/时区偏移。");
            return $"{GetVariableReference(access.InstanceName)}.{timeProperty}";
        }
        return TryTranspileFormAction(access, out string formAction)
            ? formAction
            : _threadInstanceVariables.Contains(access.InstanceName)
                ? $"{access.InstanceName}.{NormalizeThreadMember(access.MemberName)}"
                : _textInstanceVariables.Contains(access.InstanceName) ||
                  _textInstanceVariables.Contains(access.InstanceName.Split('.')[0]) ||
                  _classInstanceVariables.Contains(access.InstanceName) ||
                  _classInstanceVariables.Contains(access.InstanceName.Split('.')[0]) ||
                  _classNames.Contains(access.InstanceName)
                    ? $"{access.InstanceName}.{access.MemberName}"
                    : access.InstanceName.Contains('.', StringComparison.Ordinal) &&
                      !_designerControlNames.ContainsKey(access.InstanceName)
                        ? $"global::{access.InstanceName}.{access.MemberName}"
                        : ControlProperty(access);
    }

    private string TranspileMemberCall(MemberCallNode call)
    {
        EnsureFormImportForQualifiedName(call.InstanceName, call.Line, call.Col);
        if (call.TypeArguments is { Count: > 0 })
        {
            string method = $"{call.MethodName}{GenericTypeArguments(call.TypeArguments)}({string.Join(", ", call.Args.Select(Expr))})";
            if (call.InstanceName.Contains('.', StringComparison.Ordinal) &&
                !_classInstanceVariables.Contains(call.InstanceName) &&
                !_classInstanceVariables.Contains(call.InstanceName.Split('.')[0]) &&
                !_classNames.Contains(call.InstanceName))
                return $"global::{call.InstanceName}.{method}";
            if (_formMode)
            {
                string controlName = ResolveControlInstanceName(call.InstanceName);
                if (_designerControlNames.ContainsKey(controlName))
                    throw new InvalidOperationException("窗体控件不支持泛型方法调用。");
            }
            return $"{GetVariableReference(call.InstanceName)}.{method}";
        }
        if (call.InstanceName == "Console")
            return call.MethodName switch
            {
                "WriteLine" => $"global::System.Console.WriteLine({string.Join(", ", call.Args.Select(Expr))})",
                "Write" => $"global::System.Console.Write({string.Join(", ", call.Args.Select(Expr))})",
                "ReadLine" when call.Args.Count == 0 => "global::System.Console.ReadLine()",
                "ReadKey" when call.Args.Count == 0 => "global::System.Console.ReadKey()",
                _ => throw new InvalidOperationException($"Console.{call.MethodName} 的参数不受支持。"),
            };
        if (_threadInstanceVariables.Contains(call.InstanceName))
            return TranspileThreadMemberCall(call);
        if (_collectionInstanceVariables.Contains(call.InstanceName))
            return $"{call.InstanceName}.{MapCollectionMethod(call.MethodName)}({string.Join(", ", call.Args.Select(Expr))})";
        if (_textInstanceVariables.Contains(call.InstanceName) ||
            _textInstanceVariables.Contains(call.InstanceName.Split('.')[0]))
            return TranspileTextMemberCall(call);
        if (_timeInstanceVariables.Contains(call.InstanceName) ||
            _timeInstanceVariables.Contains(call.InstanceName.Split('.')[0]))
            return TranspileTimeMemberCall(call);
        // 数学 / 数组静态工具：EPL 不支持 Lambda，数组按值查找与存在判断用 Array.IndexOf 实现
        string? mathCall = TranspileMathCall(call);
        if (mathCall is not null) return mathCall;
        string? arrayCall = TranspileArrayCall(call);
        if (arrayCall is not null) return arrayCall;
        string? conversionCall = TranspileTypeConversionCall(call);
        if (conversionCall is not null) return conversionCall;
        string? encodingCall = TranspileEncodingCall(call);
        if (encodingCall is not null) return encodingCall;
        string? timeStaticCall = TranspileTimeStaticCall(call);
        if (timeStaticCall is not null) return timeStaticCall;
        string? frameworkCall = TranspileFrameworkStaticCall(call);
        if (frameworkCall is not null) return frameworkCall;
        string? windowStaticCall = TranspileWindowStaticCall(call);
        if (windowStaticCall is not null) return windowStaticCall;
        if (call.MethodName == "ToString")
        {
            if (call.Args.Count > 1)
                throw new InvalidOperationException("ToString() 最多接受一个格式字符串参数，例如 值.ToString(\"F2\")、时间.ToString(\"yyyy-MM-dd HH:mm:ss\")。");
            string receiver = _pointerVariableNames.Contains(call.InstanceName)
                ? $"(*{GetVariableReference(call.InstanceName)})"
                : call.InstanceName;
            return call.Args.Count == 0
                ? $"{receiver}.ToString()"
                : $"{receiver}.ToString({Expr(call.Args[0])})";
        }
        if (_classInstanceVariables.Contains(call.InstanceName) ||
            _classInstanceVariables.Contains(call.InstanceName.Split('.')[0]) ||
            _classNames.Contains(call.InstanceName))
            return $"{call.InstanceName}.{call.MethodName}({string.Join(", ", call.Args.Select(Expr))})";
        if (_formMode)
        {
            string controlName = ResolveControlInstanceName(call.InstanceName);

            // 订阅回调会在通信线程收到值变化后写目标控件；控件名写错时过去只会在回调里抛未处理异常。
            if (call.MethodName is "SubscribeToControl" or "订阅到控件" &&
                call.Args.Count >= 2 && call.Args[1] is StringNode targetControl &&
                _designerControlTypes.TryGetValue(controlName, out string[]? receiverTypes) &&
                receiverTypes.Any(type => type is "OpcUaClient" or "CipCommunication"))
                ValidateControlNameLiteral(targetControl.Value, call.MethodName);
            if (_designerControlNames.ContainsKey(controlName))
                return CipMemberCall(call with { InstanceName = controlName });
        }
        if (call.InstanceName.Contains('.', StringComparison.Ordinal))
            return $"global::{call.InstanceName}.{call.MethodName}({string.Join(", ", call.Args.Select(Expr))})";
        return CipMemberCall(call);
    }

    private string TranspileTextMemberCall(MemberCallNode call)
    {
        string method = call.MethodName switch
        {
            "Trim" or "去除首尾空白" => "Trim",
            "TrimStart" or "去除开头空白" => "TrimStart",
            "TrimEnd" or "去除结尾空白" => "TrimEnd",
            "ToUpper" or "转大写" => "ToUpper",
            "ToLower" or "转小写" => "ToLower",
            "ToUpperInvariant" or "转大写固定" => "ToUpperInvariant",
            "ToLowerInvariant" or "转小写固定" => "ToLowerInvariant",
            "ToString" or "转文本" => "ToString",
            "Contains" or "包含" => "Contains",
            "StartsWith" or "开头是" => "StartsWith",
            "EndsWith" or "结尾是" => "EndsWith",
            "Replace" or "替换" => "Replace",
            "IndexOf" or "查找位置" => "IndexOf",
            "LastIndexOf" or "查找末位置" => "LastIndexOf",
            "Substring" or "截取" => "Substring",
            "Split" or "分割" => "Split",
            "Insert" or "插入" => "Insert",
            "Remove" or "移除" => "Remove",
            "PadLeft" or "左填充" => "PadLeft",
            "PadRight" or "右填充" => "PadRight",
            "CompareTo" or "比较" => "CompareTo",
            "Equals" or "等于" => "Equals",
            "Normalize" or "规范化" => "Normalize",
            "ToCharArray" or "转字符数组" => "ToCharArray",
            _ => throw new InvalidOperationException($"文本变量“{call.InstanceName}”不支持字符串方法“{call.MethodName}”。"),
        };
        (int min, int max) = method switch
        {
            "Trim" or "TrimStart" or "TrimEnd" or "ToUpper" or "ToLower" or
            "ToUpperInvariant" or "ToLowerInvariant" or "ToString" or "ToCharArray" => (0, 0),
            "Normalize" => (0, 1),
            "Contains" or "StartsWith" or "EndsWith" or "CompareTo" or "Equals" or "Split" => (1, 1),
            "IndexOf" or "LastIndexOf" or "PadLeft" or "PadRight" or "Remove" or "Substring" => (1, 2),
            "Replace" or "Insert" => (2, 2),
            _ => (1, 1),
        };
        if (call.Args.Count < min || call.Args.Count > max)
        {
            string range = min == max ? min.ToString() : $"{min}～{max}";
            throw new InvalidOperationException($"字符串方法“{method}”需要 {range} 个参数，实际为 {call.Args.Count} 个。");
        }
        var arguments = call.Args.Select(Expr).ToList();
        if (method == "Normalize" && arguments.Count == 1)
        {
            if (call.Args[0] is not StringNode formNode)
                throw new InvalidOperationException("字符串方法“Normalize”的规范化形式参数必须是字符串字面量（FormC/FormD/FormKC/FormKD）。");
            string form = formNode.Value switch
            {
                "FormC" or "规范C" or "标准合成" => "FormC",
                "FormD" or "规范D" or "标准分解" => "FormD",
                "FormKC" or "兼容合成" => "FormKC",
                "FormKD" or "兼容分解" => "FormKD",
                _ => throw new InvalidOperationException($"不支持的规范化形式“{formNode.Value}”；可用 FormC/FormD/FormKC/FormKD。"),
            };
            arguments[0] = $"global::System.Text.NormalizationForm.{form}";
        }
        return $"{GetVariableReference(call.InstanceName)}.{method}({string.Join(", ", arguments)})";
    }

    private string? TranspileFrameworkStaticCall(MemberCallNode call)
    {
        string? typeName = call.InstanceName switch
        {
            "文件" or "File" => "global::System.IO.File",
            "目录" or "Directory" => "global::System.IO.Directory",
            "路径" or "Path" => "global::System.IO.Path",
            "正则" or "Regex" => "global::System.Text.RegularExpressions.Regex",
            "文本" or "字符串" or "string" or "String" => "global::System.String",
            _ => null,
        };
        if (typeName is null) return null;
        string? methodName = (call.InstanceName, call.MethodName) switch
        {
            ("文件" or "File", "存在" or "Exists") => "Exists",
            ("文件" or "File", "读取全部文本" or "ReadAllText") => "ReadAllText",
            ("文件" or "File", "写入全部文本" or "WriteAllText") => "WriteAllText",
            ("文件" or "File", "追加全部文本" or "AppendAllText") => "AppendAllText",
            ("文件" or "File", "删除" or "Delete") => "Delete",
            ("目录" or "Directory", "存在" or "Exists") => "Exists",
            ("目录" or "Directory", "创建" or "CreateDirectory") => "CreateDirectory",
            ("目录" or "Directory", "删除" or "Delete") => "Delete",
            ("目录" or "Directory", "获取文件列表" or "GetFiles") => "GetFiles",
            ("路径" or "Path", "合并" or "Combine") => "Combine",
            ("路径" or "Path", "获取文件名" or "GetFileName") => "GetFileName",
            ("路径" or "Path", "获取扩展名" or "GetExtension") => "GetExtension",
            ("正则" or "Regex", "匹配" or "IsMatch") => "IsMatch",
            ("正则" or "Regex", "查找" or "Match") => "Match",
            ("正则" or "Regex", "替换" or "Replace") => "Replace",
            ("正则" or "Regex", "分割" or "Split") => "Split",
            ("文本" or "字符串" or "string" or "String", "判空" or "是否为空" or "IsNullOrEmpty") => "IsNullOrEmpty",
            ("文本" or "字符串" or "string" or "String", "判空白" or "是否为空白" or "IsNullOrWhiteSpace") => "IsNullOrWhiteSpace",
            ("文本" or "字符串" or "string" or "String", "格式化" or "Format") => "Format",
            ("文本" or "字符串" or "string" or "String", "拼接" or "Concat") => "Concat",
            ("文本" or "字符串" or "string" or "String", "连接" or "Join") => "Join",
            ("文本" or "字符串" or "string" or "String", "比较" or "Compare") => "Compare",
            ("文本" or "字符串" or "string" or "String", "相等" or "Equals") => "Equals",
            _ => null,
        };
        if (methodName is null)
            throw new InvalidOperationException($"类型“{call.InstanceName}”不支持方法“{call.MethodName}”。");
        return $"{typeName}.{methodName}({string.Join(", ", call.Args.Select(Expr))})";
    }

    /// <summary>数学函数：数学.四舍五入(值) / Math.Round(值, 位数) 等，含中文别名与参数个数校验。</summary>
    private string? TranspileMathCall(MemberCallNode call)
    {
        if (call.InstanceName is not ("数学" or "Math")) return null;
        string method = call.MethodName switch
        {
            "四舍五入" or "Round" => "Round",
            "向下取整" or "Floor" => "Floor",
            "向上取整" or "Ceiling" => "Ceiling",
            "绝对值" or "Abs" => "Abs",
            "取较大值" or "Max" => "Max",
            "取较小值" or "Min" => "Min",
            "平方根" or "Sqrt" => "Sqrt",
            "幂运算" or "Pow" => "Pow",
            "截尾" or "Truncate" => "Truncate",
            "取符号" or "Sign" => "Sign",
            _ => throw new InvalidOperationException(
                $"数学不支持方法“{call.MethodName}”；可用 四舍五入/向下取整/向上取整/绝对值/取较大值/取较小值/平方根/幂运算/截尾/取符号。"),
        };
        (int min, int max) = method switch
        {
            "Round" => (1, 2),
            "Max" or "Min" or "Pow" => (2, 2),
            _ => (1, 1),
        };
        if (call.Args.Count < min || call.Args.Count > max)
            throw new InvalidOperationException(
                $"数学.{call.MethodName} 需要 {min}{(max > min ? "～" + max : string.Empty)} 个参数，实际为 {call.Args.Count} 个。");
        return $"global::System.Math.{method}({string.Join(", ", call.Args.Select(Expr))})";
    }

    /// <summary>数组静态工具。EPL 不支持 Lambda/Predicate，因此「存在」按 IndexOf &gt;= 0 实现，「查找」等价「查找位置」。</summary>
    private string? TranspileArrayCall(MemberCallNode call)
    {
        if (call.InstanceName is not ("数组" or "Array")) return null;
        string method = call.MethodName switch
        {
            "排序" or "Sort" => "Sort",
            "反转" or "Reverse" => "Reverse",
            "清空" or "Clear" => "Clear",
            "查找位置" or "IndexOf" or "查找" or "Find" => "IndexOf",
            "存在" or "Exists" => "Exists",
            _ => throw new InvalidOperationException(
                $"数组不支持方法“{call.MethodName}”；可用 排序/反转/清空/查找位置/存在（Array.Find/Exists(Predicate) 走 C# 路径）。"),
        };
        if (method is "IndexOf" or "Exists")
        {
            if (call.Args.Count != 2)
                throw new InvalidOperationException($"数组.{call.MethodName} 需要 2 个参数（数组、待查值），实际为 {call.Args.Count} 个。");
            string find = $"global::System.Array.IndexOf({Expr(call.Args[0])}, {Expr(call.Args[1])})";
            return method == "Exists" ? $"({find} >= 0)" : find;
        }
        if (call.Args.Count != 1)
            throw new InvalidOperationException($"数组.{call.MethodName} 需要 1 个参数（数组），实际为 {call.Args.Count} 个。");
        string arrayExpr = Expr(call.Args[0]);
        if (method == "Clear")
            return $"global::System.Array.Clear({arrayExpr}, 0, {arrayExpr}.Length)";
        return $"global::System.Array.{method}({arrayExpr})";
    }

    /// <summary>索引参数：字符串字面量或文本变量（字典键）直接输出，其余按整数下标处理。</summary>
    private string IndexArgument(ExprNode index) => index switch
    {
        StringNode or VerbatimStringNode or InterpolatedStringNode => Expr(index),
        IdentifierNode id when _textInstanceVariables.Contains(id.Name) => Expr(index),
        _ => $"Convert.ToInt32({Expr(index)}, CultureInfo.InvariantCulture)",
    };

    /// <summary>集合实例方法的中英别名映射；未登记的名字原样透传（兼容 C# 原名）。</summary>
    private static string MapCollectionMethod(string name) => name switch
    {
        "添加" => "Add",
        "批量添加" => "AddRange",
        "移除" => "Remove",
        "按位置移除" => "RemoveAt",
        "清空" => "Clear",
        "包含" => "Contains",
        "判断键存在" or "含键" => "ContainsKey",
        "安全取值" => "TryGetValue",
        "查找位置" => "IndexOf",
        "插入" => "Insert",
        "排序" => "Sort",
        "反转" => "Reverse",
        "入队" => "Enqueue",
        "出队" => "Dequeue",
        "入栈" => "Push",
        "出栈" => "Pop",
        "查看" => "Peek",
        "转为数组" => "ToArray",
        _ => name,
    };

    /// <summary>转换.* 中文别名映射到 Convert.ToXxx；未登记的名字原样透传（兼容 C# 原名）。</summary>
    private static string MapConvertMethod(string name) => name switch
    {
        "转布尔" => "ToBoolean",
        "转字节" => "ToByte",
        "转字符" => "ToChar",
        "转时间" => "ToDateTime",
        "转高精度" => "ToDecimal",
        "转小数" => "ToDouble",
        "转短整数" => "ToInt16",
        "转整数" => "ToInt32",
        "转长整数" => "ToInt64",
        "转有符号字节" => "ToSByte",
        "转单精度" => "ToSingle",
        "转文本" => "ToString",
        "转无符号短整数" => "ToUInt16",
        "转无符号整数" => "ToUInt32",
        "转无符号长整数" => "ToUInt64",
        _ => name,
    };

    /// <summary>是否泛型集合类型（用 CSharpType 归一化后判断，兼容中文与 C# 类型名）。</summary>
    private static bool IsCollectionType(string? typeName)
    {
        if (typeName is null) return false;
        string type = CSharpType(typeName);
        return type.StartsWith("List<", StringComparison.Ordinal) ||
               type.StartsWith("Dictionary<", StringComparison.Ordinal) ||
               type.StartsWith("HashSet<", StringComparison.Ordinal) ||
               type.StartsWith("Queue<", StringComparison.Ordinal) ||
               type.StartsWith("Stack<", StringComparison.Ordinal) ||
               type.StartsWith("SortedSet<", StringComparison.Ordinal) ||
               type.StartsWith("SortedList<", StringComparison.Ordinal) ||
               type.StartsWith("SortedDictionary<", StringComparison.Ordinal);
    }

    /// <summary>把 编码.UTF8.取字节(文本) 这类调用转成 System.Text.Encoding 静态方法。</summary>
    private string? TranspileEncodingCall(MemberCallNode call)
    {
        string? encoding = call.InstanceName switch
        {
            "编码.UTF8" or "Encoding.UTF8" or "UTF8" => "UTF8",
            "编码.Unicode" or "Encoding.Unicode" or "Unicode" => "Unicode",
            "编码.BigEndianUnicode" or "Encoding.BigEndianUnicode" or "BigEndianUnicode" => "BigEndianUnicode",
            "编码.UTF32" or "Encoding.UTF32" or "UTF32" => "UTF32",
            "编码.ASCII" or "Encoding.ASCII" or "ASCII" => "ASCII",
            "编码.Latin1" or "Encoding.Latin1" or "Latin1" => "Latin1",
            _ => null,
        };
        if (encoding is null) return null;
        string method = call.MethodName switch
        {
            "取字节" or "GetBytes" => "GetBytes",
            "取文本" or "GetString" => "GetString",
            "取字节数" or "GetByteCount" => "GetByteCount",
            _ => throw new InvalidOperationException(
                $"编码“{call.InstanceName}”不支持方法“{call.MethodName}”；可用 取字节/GetBytes、取文本/GetString、取字节数/GetByteCount。"),
        };
        if (call.Args.Count != 1)
            throw new InvalidOperationException($"编码方法“{method}”需要 1 个参数，实际为 {call.Args.Count} 个。");
        return $"global::System.Text.Encoding.{encoding}.{method}({Expr(call.Args[0])})";
    }

    /// <summary>把时间/间隔/带时区时间变量的实例方法转成 System.DateTime / TimeSpan / DateTimeOffset 成员。</summary>
    private string TranspileTimeMemberCall(MemberCallNode call)
    {
        string? method = MapTimeInstanceMethod(call.MethodName);
        if (method is null)
            throw new InvalidOperationException(
                $"时间变量“{call.InstanceName}”不支持方法“{call.MethodName}”；可用 加年/加月/加天/加小时/加分/加秒/时间差/转本地时间/转UTC时间/转文本。");
        int expected = method switch
        {
            "ToString" => -1, // 0 或 1 个格式串
            "ToLocalTime" or "ToUniversalTime" or "Duration" or "Negate" => 0,
            _ => 1,
        };
        if (expected < 0)
        {
            if (call.Args.Count > 1)
                throw new InvalidOperationException("时间变量的 ToString 最多接受 1 个格式字符串，例如 时间.ToString(\"yyyy-MM-dd HH:mm:ss\")。");
        }
        else if (call.Args.Count != expected)
            throw new InvalidOperationException($"时间方法“{method}”需要 {expected} 个参数，实际为 {call.Args.Count} 个。");
        // 链式访问（如 时刻.星期.转文本()）里最后一段也要换成 C# 属性名
        string receiver = GetVariableReference(call.InstanceName);
        int dot = receiver.LastIndexOf('.');
        if (dot > 0 && MapTimeInstanceProperty(receiver[(dot + 1)..]) is string mappedProperty)
            receiver = receiver[..(dot + 1)] + mappedProperty;
        return $"{receiver}.{method}({string.Join(", ", call.Args.Select(Expr))})";
    }

    /// <summary>把 日期时间.按格式解析(…) / 时间间隔.由天数创建(…) 等静态调用转成 System 时间类型方法。</summary>
    private string? TranspileTimeStaticCall(MemberCallNode call)
    {
        if (!IsTimeStaticTypeName(call.InstanceName)) return null;
        string typeName = call.InstanceName switch
        {
            "日期时间" or "时间" or "DateTime" => "global::System.DateTime",
            "时间间隔" or "TimeSpan" => "global::System.TimeSpan",
            _ => "global::System.DateTimeOffset",
        };
        string? parseMethod = call.MethodName switch
        {
            "TryParse" or "安全解析" => "TryParse",
            "TryParseExact" or "按格式解析" or "精确解析" => "TryParseExact",
            _ => null,
        };
        if (parseMethod is not null)
        {
            if (parseMethod == "TryParseExact")
            {
                if (typeName != "global::System.DateTime")
                    throw new InvalidOperationException("按格式解析 目前只支持 日期时间 类型。");
                if (call.Args.Count != 3 || call.Args[2] is not IdentifierNode exactOutput)
                    throw new InvalidOperationException("日期时间.按格式解析 需要 3 个参数：输入文本、格式串、已声明的结果变量。");
                return $"{typeName}.TryParseExact({Expr(call.Args[0])}, {Expr(call.Args[1])}, CultureInfo.InvariantCulture, DateTimeStyles.None, out {GetVariableReference(exactOutput.Name)})";
            }
            if (call.Args.Count != 2 || call.Args[1] is not IdentifierNode output)
                throw new InvalidOperationException("TryParse 需要 2 个参数：输入文本和已声明的结果变量。");
            return $"{typeName}.TryParse({Expr(call.Args[0])}, out {GetVariableReference(output.Name)})";
        }
        string? method = call.MethodName switch
        {
            "Parse" or "解析" => "Parse",
            "由天数创建" or "FromDays" => "FromDays",
            "由小时数创建" or "FromHours" => "FromHours",
            "由分钟数创建" or "FromMinutes" => "FromMinutes",
            "由秒数创建" or "FromSeconds" => "FromSeconds",
            "由毫秒数创建" or "FromMilliseconds" => "FromMilliseconds",
            "由刻度创建" or "FromTicks" => "FromTicks",
            "比较" or "Compare" => "Compare",
            "是否闰年" or "IsLeapYear" => "IsLeapYear",
            "月天数" or "DaysInMonth" => "DaysInMonth",
            _ => null,
        };
        if (method is null)
            throw new InvalidOperationException(
                $"时间类型“{call.InstanceName}”不支持方法“{call.MethodName}”；可用 Parse / TryParse / 按格式解析 / 由天数创建 / 由小时数创建 / 由分钟数创建 / 由秒数创建 / 比较 / 是否闰年 / 月天数。");
        int expected = method is "Compare" or "DaysInMonth" ? 2 : 1;
        if (call.Args.Count != expected)
            throw new InvalidOperationException($"时间方法“{method}”需要 {expected} 个参数，实际为 {call.Args.Count} 个。");
        return $"{typeName}.{method}({string.Join(", ", call.Args.Select(Expr))})";
    }

    private string TranspileCreateThread(CallNode call)
    {
        if (call.Args.Count is < 1 or > 2 || call.Args[0] is not IdentifierNode subprogram)
            throw new InvalidOperationException("创建线程 需要一个无参 EPL 子程序名称，可选第二个参数指定是否为后台线程。");
        FuncDeclNode? function = _currentProgram?.Funcs.FirstOrDefault(candidate => candidate.Name == subprogram.Name);
        if (function is null)
            throw new InvalidOperationException($"创建线程 找不到 EPL 子程序“{subprogram.Name}”。");
        if (function.Params.Count != 0)
            throw new InvalidOperationException($"线程入口子程序“{subprogram.Name}”不能有参数。");
        string isBackground = call.Args.Count == 2
            ? $"Convert.ToBoolean({Expr(call.Args[1])}, CultureInfo.InvariantCulture)"
            : "true";
        return $"new global::System.Threading.Thread(() => {{ Epl_{subprogram.Name}(); }}) {{ IsBackground = {isBackground} }}";
    }

    private static string RequireArgumentCount(CallNode call, int expected, string name, Func<string> generate)
    {
        if (call.Args.Count != expected)
            throw new InvalidOperationException($"{name} 需要 {expected} 个参数，实际为 {call.Args.Count} 个。");
        return generate();
    }

    private string TranspileNetworkCall(CallNode call)
    {
        string[] args = call.Args.Select(Expr).ToArray();
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string Integer(int index) => $"Convert.ToInt32({args[index]}, CultureInfo.CurrentCulture)";
        const string runtime = "global::EplStudio.Runtime.Communication.NetworkFunctions";
        const string localRest = "global::EplStudio.Runtime.Communication.LocalRestServerFunctions";
        return call.Name switch
        {
            "本机REST服务启动" => RequireArgumentCount(call, 1, call.Name, () => $"{localRest}.Start({Integer(0)})"),
            "本机REST服务处理请求" => RequireArgumentCountRange(call, 0, 1, call.Name, () => $"{localRest}.HandleOneRequest({(args.Length == 1 ? Integer(0) : "10000")})"),
            "本机REST服务停止" => RequireArgumentCount(call, 0, call.Name, () => $"{localRest}.Stop()"),
            "本机REST故障配置" => RequireArgumentCountRange(call, 1, 2, call.Name, () => $"{localRest}.ConfigureFault({Text(0)}, {(args.Length == 2 ? Integer(1) : "0")})"),
            "本机REST故障清除" => RequireArgumentCount(call, 0, call.Name, () => $"{localRest}.ClearFault()"),
            "本机TLS测试服务启动" => RequireArgumentCount(call, 1, call.Name, () => $"{localRest}.StartTlsTestServer({Integer(0)})"),
            "本机TLS测试服务停止" => RequireArgumentCount(call, 0, call.Name, () => $"{localRest}.StopTlsTestServer()"),
            "本机回环分帧演练" => RequireArgumentCountRange(call, 1, 2, call.Name, () => $"{localRest}.RunLoopbackFraming({Text(0)}, {(args.Length == 2 ? Integer(1) : "4")})"),
            "HTTP获取" => RequireArgumentCountRange(call, 1, 2, call.Name, () =>
                $"{runtime}.HttpGetText({Text(0)}, {(args.Length == 2 ? Integer(1) : "10000")})"),
            "HTTP提交" => RequireArgumentCountRange(call, 2, 4, call.Name, () =>
                $"{runtime}.HttpPostText({Text(0)}, {Text(1)}, {(args.Length >= 3 ? Text(2) : "\"text/plain\"")}, {(args.Length == 4 ? Integer(3) : "10000")})"),
            "HTTP请求" => RequireArgumentCountRange(call, 2, 6, call.Name, () =>
                $"{runtime}.HttpRequestText({Text(0)}, {Text(1)}, {(args.Length > 2 ? Text(2) : "string.Empty")}, {(args.Length > 3 ? Text(3) : "string.Empty")}, {(args.Length > 4 ? Text(4) : "\"application/json\"")}, {(args.Length > 5 ? Integer(5) : "10000")})"),
            "HTTP代理请求" => RequireArgumentCountRange(call, 3, 7, call.Name, () =>
                $"{runtime}.HttpProxyRequestText({Text(0)}, {Text(1)}, {Text(2)}, {(args.Length > 3 ? Text(3) : "string.Empty")}, {(args.Length > 4 ? Text(4) : "string.Empty")}, {(args.Length > 5 ? Text(5) : "\"application/json\"")}, {(args.Length > 6 ? Integer(6) : "10000")})"),
            "HTTP下载文件" => RequireArgumentCountRange(call, 2, 3, call.Name, () =>
                $"{runtime}.HttpDownloadFile({Text(0)}, {Text(1)}, {(args.Length == 3 ? Integer(2) : "30000")})"),
            "HTTP代理下载文件" => RequireArgumentCountRange(call, 3, 4, call.Name, () =>
                $"{runtime}.HttpProxyDownloadFile({Text(0)}, {Text(1)}, {Text(2)}, {(args.Length == 4 ? Integer(3) : "30000")})"),
            "HTTP断点续传下载" => RequireArgumentCountRange(call, 2, 3, call.Name, () =>
                $"{runtime}.HttpResumeDownloadFile({Text(0)}, {Text(1)}, {(args.Length == 3 ? Integer(2) : "30000")})"),
            "HTTP代理断点续传下载" => RequireArgumentCountRange(call, 3, 4, call.Name, () =>
                $"{runtime}.HttpProxyResumeDownloadFile({Text(0)}, {Text(1)}, {Text(2)}, {(args.Length == 4 ? Integer(3) : "30000")})"),
            "WebSocket请求文本" => RequireArgumentCountRange(call, 2, 3, call.Name, () =>
                $"global::EplStudio.Runtime.Communication.WebSocketFunctions.RequestText({Text(0)}, {Text(1)}, {(args.Length == 3 ? Integer(2) : "10000")})"),
            "域名解析" => RequireArgumentCount(call, 1, call.Name, () => $"{runtime}.ResolveHostName({Text(0)})"),
            "本机IP地址" => RequireArgumentCount(call, 0, call.Name, () => $"{runtime}.GetLocalIpAddresses()"),
            "网络Ping" => RequireArgumentCountRange(call, 1, 2, call.Name, () =>
                $"{runtime}.PingHost({Text(0)}, {(args.Length == 2 ? Integer(1) : "3000")})"),
            "UDP发送文本" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpSendText({Text(0)}, {Integer(1)}, {Text(2)})"),
            "UDP接收文本" => RequireArgumentCountRange(call, 1, 2, call.Name, () =>
                $"{runtime}.UdpReceiveText({Integer(0)}, {(args.Length == 2 ? Integer(1) : "5000")})"),
            "UDP监听文本" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpReceiveTextOnAddress({Text(0)}, {Integer(1)}, {Integer(2)})"),
            "UDP广播文本" => RequireArgumentCount(call, 2, call.Name, () =>
                $"{runtime}.UdpBroadcastText({Integer(0)}, {Text(1)})"),
            "UDP发送十六进制" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpSendHex({Text(0)}, {Integer(1)}, {Text(2)})"),
            "UDP接收十六进制" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpReceiveHex({Text(0)}, {Integer(1)}, {Integer(2)})"),
            "UDP回环文本" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpLoopbackText({Integer(0)}, {Text(1)}, {Integer(2)})"),
            "UDP回环十六进制" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpLoopbackHex({Integer(0)}, {Text(1)}, {Integer(2)})"),
            "UDP发送字节" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpSendBytes({Text(0)}, {Integer(1)}, {args[2]})"),
            "UDP接收字节" => RequireArgumentCount(call, 3, call.Name, () =>
                $"{runtime}.UdpReceiveBytes({Text(0)}, {Integer(1)}, {Integer(2)})"),
            "本地时间戳" => RequireArgumentCount(call, 0, call.Name, () => $"{runtime}.LocalTimestamp()"),
            _ => throw new InvalidOperationException($"未知网络函数：{call.Name}"),
        };
    }

    private string TranspileFtpCall(CallNode call)
    {
        string[] args = call.Args.Select(Expr).ToArray();
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string Integer(int index) => $"Convert.ToInt32({args[index]}, CultureInfo.CurrentCulture)";
        string Tls(int index) => $"Convert.ToBoolean({args[index]}, CultureInfo.CurrentCulture)";
        const string runtime = "global::EplStudio.Runtime.Communication.FtpFunctions";
        return call.Name switch
        {
            "FTP列出目录" => RequireArgumentCountRange(call, 4, 7, call.Name, () =>
                $"{runtime}.ListDirectory({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {(args.Length > 4 ? Text(4) : "\"/\"")}, {(args.Length > 5 ? Tls(5) : "false")}, {(args.Length > 6 ? Integer(6) : "30000")})"),
            "FTP下载文件" => RequireArgumentCountRange(call, 6, 8, call.Name, () =>
                $"{runtime}.DownloadFile({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {Text(5)}, {(args.Length > 6 ? Tls(6) : "false")}, {(args.Length > 7 ? Integer(7) : "30000")})"),
            "FTP断点续传下载" => RequireArgumentCountRange(call, 6, 8, call.Name, () =>
                $"{runtime}.ResumeDownloadFile({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {Text(5)}, {(args.Length > 6 ? Tls(6) : "false")}, {(args.Length > 7 ? Integer(7) : "30000")})"),
            "FTP上传文件" => RequireArgumentCountRange(call, 6, 8, call.Name, () =>
                $"{runtime}.UploadFile({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {Text(5)}, {(args.Length > 6 ? Tls(6) : "false")}, {(args.Length > 7 ? Integer(7) : "30000")})"),
            "FTP断点续传上传" => RequireArgumentCountRange(call, 6, 8, call.Name, () =>
                $"{runtime}.ResumeUploadFile({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {Text(5)}, {(args.Length > 6 ? Tls(6) : "false")}, {(args.Length > 7 ? Integer(7) : "30000")})"),
            "FTP删除文件" => RequireArgumentCountRange(call, 5, 7, call.Name, () =>
                $"{runtime}.DeleteFile({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {(args.Length > 5 ? Tls(5) : "false")}, {(args.Length > 6 ? Integer(6) : "30000")})"),
            "FTP创建目录" => RequireArgumentCountRange(call, 5, 7, call.Name, () =>
                $"{runtime}.CreateDirectory({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {(args.Length > 5 ? Tls(5) : "false")}, {(args.Length > 6 ? Integer(6) : "30000")})"),
            _ => throw new InvalidOperationException($"未知 FTP 函数：{call.Name}"),
        };
    }

    private string TranspileMailCall(CallNode call)
    {
        string[] args = call.Args.Select(Expr).ToArray();
        string Text(int index) => $"Convert.ToString({args[index]}, CultureInfo.CurrentCulture) ?? string.Empty";
        string Integer(int index) => $"Convert.ToInt32({args[index]}, CultureInfo.CurrentCulture)";
        const string runtime = "global::EplStudio.Runtime.Communication.MailFunctions";
        return call.Name switch
        {
            "邮件SMTP发送" => RequireArgumentCountRange(call, 8, 11, call.Name, () =>
                $"{runtime}.SendSmtpEmail({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {Text(4)}, {Text(5)}, {Text(6)}, {Text(7)}, {(args.Length > 8 ? Text(8) : "\"StartTls\"")}, {(args.Length > 9 ? Integer(9) : "30000")}, {(args.Length > 10 ? Text(10) : "string.Empty")})"),
            "邮件POP3收取" => RequireArgumentCountRange(call, 4, 7, call.Name, () =>
                $"{runtime}.ReadPop3Inbox({Text(0)}, {Integer(1)}, {Text(2)}, {Text(3)}, {(args.Length > 4 ? Integer(4) : "10")}, {(args.Length > 5 ? Text(5) : "\"StartTls\"")}, {(args.Length > 6 ? Integer(6) : "30000")})"),
            _ => throw new InvalidOperationException($"未知邮件函数：{call.Name}"),
        };
    }

    private static string RequireArgumentCountRange(CallNode call, int minimum, int maximum, string name, Func<string> generate)
    {
        if (call.Args.Count < minimum || call.Args.Count > maximum)
            throw new InvalidOperationException($"{name} 需要 {minimum} 到 {maximum} 个参数，实际为 {call.Args.Count} 个。");
        return generate();
    }

    private string TranspileThreadMemberCall(MemberCallNode call)
    {
        string thread = call.InstanceName;
        return call.MethodName switch
        {
            "Start" or "启动" => CipMemberCallArgs(call, 0, () => $"{thread}.Start()"),
            "Join" or "等待" => CipMemberCallArgs(call, 0, 1, () => call.Args.Count == 0
                ? $"{thread}.Join()"
                : $"{thread}.Join(Convert.ToInt32({Expr(call.Args[0])}, CultureInfo.InvariantCulture))"),
            "Interrupt" or "中断" => CipMemberCallArgs(call, 0, () => $"{thread}.Interrupt()"),
            _ => throw new InvalidOperationException($"线程对象“{thread}”不支持方法“{call.MethodName}”。"),
        };
    }

    private static bool IsThreadType(string? typeName) => typeName is "线程" or "Thread";

    // ---------- 时间 / 间隔 / 带时区时间 ----------

    /// <summary>判断变量声明的类型名是否属于时间值类型（可空标记与数组后缀会被剥离）。</summary>
    private static bool IsTimeType(string? typeName)
    {
        if (typeName is null) return false;
        string name = typeName.TrimEnd('?');
        if (name.EndsWith("[]", StringComparison.Ordinal)) name = name[..^2];
        return IsTimeStaticTypeName(name);
    }

    private static bool IsTimeStaticTypeName(string name) => name is
        "日期时间" or "时间" or "DateTime" or "时间间隔" or "TimeSpan" or
        "带时区时间" or "时区时间" or "DateTimeOffset";

    /// <summary>时间类型的静态属性：日期时间.当前 / UtcNow / 今天 / 最小值 …，时间间隔.零 …</summary>
    private static string? MapTimeStaticProperty(string typeName, string memberName) => (typeName, memberName) switch
    {
        ("日期时间" or "时间" or "DateTime", "当前" or "现在" or "本机当前时间" or "Now") => "global::System.DateTime.Now",
        ("日期时间" or "时间" or "DateTime", "UTC" or "UtcNow" or "协调世界时" or "世界时") => "global::System.DateTime.UtcNow",
        ("日期时间" or "时间" or "DateTime", "今天" or "Today") => "global::System.DateTime.Today",
        ("日期时间" or "时间" or "DateTime", "最小值" or "MinValue") => "global::System.DateTime.MinValue",
        ("日期时间" or "时间" or "DateTime", "最大值" or "MaxValue") => "global::System.DateTime.MaxValue",
        ("带时区时间" or "时区时间" or "DateTimeOffset", "当前" or "现在" or "Now") => "global::System.DateTimeOffset.Now",
        ("带时区时间" or "时区时间" or "DateTimeOffset", "UTC" or "UtcNow" or "世界时") => "global::System.DateTimeOffset.UtcNow",
        ("带时区时间" or "时区时间" or "DateTimeOffset", "最小值" or "MinValue") => "global::System.DateTimeOffset.MinValue",
        ("带时区时间" or "时区时间" or "DateTimeOffset", "最大值" or "MaxValue") => "global::System.DateTimeOffset.MaxValue",
        ("时间间隔" or "TimeSpan", "零" or "Zero") => "global::System.TimeSpan.Zero",
        ("时间间隔" or "TimeSpan", "最小值" or "MinValue") => "global::System.TimeSpan.MinValue",
        ("时间间隔" or "TimeSpan", "最大值" or "MaxValue") => "global::System.TimeSpan.MaxValue",
        ("时间间隔" or "TimeSpan", "每天刻度" or "TicksPerDay") => "global::System.TimeSpan.TicksPerDay",
        ("时间间隔" or "TimeSpan", "每小时刻度" or "TicksPerHour") => "global::System.TimeSpan.TicksPerHour",
        ("时间间隔" or "TimeSpan", "每分钟刻度" or "TicksPerMinute") => "global::System.TimeSpan.TicksPerMinute",
        ("时间间隔" or "TimeSpan", "每秒刻度" or "TicksPerSecond") => "global::System.TimeSpan.TicksPerSecond",
        ("时间间隔" or "TimeSpan", "每毫秒刻度" or "TicksPerMillisecond") => "global::System.TimeSpan.TicksPerMillisecond",
        _ => null,
    };

    /// <summary>DateTime / TimeSpan / DateTimeOffset 共有或各自的实例属性（含中文别名）。</summary>
    private static string? MapTimeInstanceProperty(string memberName) => memberName switch
    {
        "年" or "Year" => "Year",
        "月" or "Month" => "Month",
        "日" or "Day" => "Day",
        "时" or "Hour" => "Hour",
        "分" or "Minute" => "Minute",
        "秒" or "Second" => "Second",
        "毫秒" or "Millisecond" => "Millisecond",
        "星期" or "DayOfWeek" => "DayOfWeek",
        "年内第几天" or "DayOfYear" => "DayOfYear",
        "日期部分" or "Date" => "Date",
        "当天时间" or "TimeOfDay" => "TimeOfDay",
        "刻度" or "Ticks" => "Ticks",
        "时间种类" or "Kind" => "Kind",
        "天数" or "Days" => "Days",
        "小时数" or "Hours" => "Hours",
        "分钟数" or "Minutes" => "Minutes",
        "秒数" or "Seconds" => "Seconds",
        "总天数" or "TotalDays" => "TotalDays",
        "总小时数" or "TotalHours" => "TotalHours",
        "总分钟数" or "TotalMinutes" => "TotalMinutes",
        "总秒数" or "TotalSeconds" => "TotalSeconds",
        "总毫秒数" or "TotalMilliseconds" => "TotalMilliseconds",
        "时区偏移" or "Offset" => "Offset",
        "UTC时间" or "UtcDateTime" => "UtcDateTime",
        "本地时间" or "LocalDateTime" => "LocalDateTime",
        "无时区时间" or "DateTime" => "DateTime",
        _ => null,
    };

    /// <summary>时间值类型允许调用的实例方法（含中文别名）。</summary>
    private static string? MapTimeInstanceMethod(string memberName) => memberName switch
    {
        "加年" or "AddYears" => "AddYears",
        "加月" or "AddMonths" => "AddMonths",
        "加天" or "AddDays" => "AddDays",
        "加小时" or "AddHours" => "AddHours",
        "加分" or "AddMinutes" => "AddMinutes",
        "加秒" or "AddSeconds" => "AddSeconds",
        "加毫秒" or "AddMilliseconds" => "AddMilliseconds",
        "时间差" or "减" or "Subtract" => "Subtract",
        "加上" or "Add" => "Add",
        "转本地时间" or "ToLocalTime" => "ToLocalTime",
        "转UTC时间" or "ToUniversalTime" => "ToUniversalTime",
        "绝对值" or "Duration" => "Duration",
        "取反" or "Negate" => "Negate",
        "转文本" or "ToString" => "ToString",
        _ => null,
    };

    private static bool IsExceptionType(string typeName) => typeName is
        "异常" or "Exception" or "IO异常" or "IOException" or "参数异常" or "ArgumentException";

    private static string NormalizeThreadMember(string memberName) => memberName switch
    {
        "名称" => "Name",
        "是否存活" => "IsAlive",
        "是否后台" => "IsBackground",
        "托管线程编号" => "ManagedThreadId",
        _ => memberName,
    };

    private string? TranspileTypeConversionCall(MemberCallNode call)
    {
        string[] convertMethodNames =
        {
            "ToBoolean", "ToByte", "ToChar", "ToDateTime", "ToDecimal", "ToDouble", "ToInt16", "ToInt32", "ToInt64",
            "ToSByte", "ToSingle", "ToString", "ToUInt16", "ToUInt32", "ToUInt64",
        };
        if (call.InstanceName is "Convert" or "转换")
        {
            string convertMethod = MapConvertMethod(call.MethodName);
            if (!convertMethodNames.Contains(convertMethod, StringComparer.Ordinal)) return null;
            if (convertMethod == "ToString" && call.Args.Count == 2)
            {
                string value = Expr(call.Args[0]);
                string toBase = Expr(call.Args[1]);
                return $"Convert.ToString(Convert.ToInt32({value}, CultureInfo.InvariantCulture), Convert.ToInt32({toBase}, CultureInfo.InvariantCulture))";
            }
            if (call.Args.Count != 1)
                throw new InvalidOperationException($"Convert.{convertMethod} 目前需要一个参数；ToString 也支持指定进制。");
            string singleValue = Expr(call.Args[0]);
            return convertMethod == "ToString"
                ? $"Convert.ToString({singleValue}, CultureInfo.CurrentCulture) ?? string.Empty"
                : $"Convert.{convertMethod}({singleValue}, CultureInfo.CurrentCulture)";
        }

        string csharpType = CSharpType(call.InstanceName);
        if (!IsConversionType(csharpType)) return null;
        if (call.MethodName == "Parse")
        {
            if (call.Args.Count != 1)
                throw new InvalidOperationException($"{csharpType}.Parse 目前需要且只接受一个参数。");
            return $"{csharpType}.Parse({Expr(call.Args[0])})";
        }
        if (call.MethodName == "TryParse")
        {
            if (call.Args.Count != 2 || call.Args[1] is not IdentifierNode output)
                throw new InvalidOperationException($"{csharpType}.TryParse 需要两个参数：输入文本和已声明的结果变量。");
            return $"{csharpType}.TryParse({Expr(call.Args[0])}, out {GetVariableReference(output.Name)})";
        }
        return null;
    }

    private static bool IsConversionType(string typeName) => typeName is
        "bool" or "byte" or "char" or "DateTime" or "decimal" or "double" or "float" or "short" or "int" or "long" or "sbyte" or "uint" or "ulong" or "ushort";

    private static string TranspileTypeOf(CallNode call)
    {
        if (call.Args.Count != 1 || call.Args[0] is not IdentifierNode typeName)
            throw new InvalidOperationException("typeof 需要且只接受一个类型名称，例如 typeof(string)。");
        return $"typeof({CSharpType(typeName.Name)})";
    }

    private static string TranspileSizeOf(CallNode call)
    {
        if (call.Args.Count != 1 || call.Args[0] is not IdentifierNode typeName)
            throw new InvalidOperationException("sizeof 需要且只接受一个基元类型名称，例如 sizeof(整数)。");
        string[] supportedTypes =
        {
            "bool", "byte", "char", "decimal", "double", "float", "int", "long", "sbyte", "short", "uint", "ulong", "ushort",
            "逻辑", "字节", "字符", "十进制", "小数", "单精度小数", "整数", "长整数", "有符号字节", "短整数", "无符号整数", "无符号长整数", "无符号短整数",
        };
        if (!supportedTypes.Contains(typeName.Name, StringComparer.Ordinal))
            throw new InvalidOperationException($"sizeof 不支持类型“{typeName.Name}”。");
        return $"sizeof({CSharpType(typeName.Name)})";
    }

    private string FormatIncrement(string name, int amount) =>
        $"{GetVariableReference(name)}{(amount > 0 ? "++" : "--")}";

    private string EmitUnaryExpression(UnaryNode unary)
    {
        string operand = Expr(unary.Operand);
        return unary.Op switch
        {
            "pre++" => $"(++{operand})",
            "pre--" => $"(--{operand})",
            "post++" => $"({operand}++)",
            "post--" => $"({operand}--)",
            "&" or "*" => $"({unary.Op}{operand})",
            _ => $"({unary.Op} {operand})",
        };
    }

    private string EmitBinaryExpression(BinaryNode binary)
    {
        bool leftIsPointer = IsPointerValue(binary.Left);
        bool rightIsPointer = IsPointerValue(binary.Right);
        if (!leftIsPointer && !rightIsPointer)
            return $"({Expr(binary.Left)} {binary.Op} {Expr(binary.Right)})";

        if (binary.Op == "+" && leftIsPointer != rightIsPointer)
        {
            ExprNode pointer = leftIsPointer ? binary.Left : binary.Right;
            ExprNode offset = leftIsPointer ? binary.Right : binary.Left;
            return $"({Expr(pointer)} + Convert.ToInt32({Expr(offset)}, CultureInfo.InvariantCulture))";
        }
        if (binary.Op == "-" && leftIsPointer && !rightIsPointer)
            return $"({Expr(binary.Left)} - Convert.ToInt32({Expr(binary.Right)}, CultureInfo.InvariantCulture))";
        throw new InvalidOperationException("指针仅支持与整数偏移量进行加减；不支持指针间运算或比较。");
    }

    private bool IsPointerValue(ExprNode expression) => expression switch
    {
        IdentifierNode identifier => _pointerVariableNames.Contains(identifier.Name),
        UnaryNode { Op: "&" } => true,
        BinaryNode { Op: "+" } binary => IsPointerValue(binary.Left) || IsPointerValue(binary.Right),
        BinaryNode { Op: "-" } binary => IsPointerValue(binary.Left) && !IsPointerValue(binary.Right),
        _ => false,
    };

    /// <summary>
    /// EPL 的 $"" / $@"" / $""" """ 展开成等价的 string.Concat 拼接：
    /// 洞内的 EPL 表达式照常递归转译，因此 值.ToString("F2") 这类带格式串的调用可以直接放进插值里。
    /// 用拼接而不是生成 C# 插值字符串，可避开「洞内双引号需特殊转义」的解析限制。
    /// </summary>
    private string TranspileInterpolatedString(InterpolatedStringNode node)
    {
        var pieces = new List<string>();
        for (int i = 0; i < node.LiteralParts.Count; i++)
        {
            string literal = node.Verbatim
                ? "@\"" + node.LiteralParts[i].Replace("\"", "\"\"") + "\""
                : "\"" + EscapeString(node.LiteralParts[i]) + "\"";
            pieces.Add(literal);
            if (i < node.Holes.Count)
                pieces.Add("(" + Expr(node.Holes[i]) + ")");
        }
        return $"global::System.String.Concat({string.Join(", ", pieces)})";
    }

    private static string EscapeString(string s) =>
        s.Replace("\\", "\\\\")
         .Replace("\"", "\\\"")
         .Replace("\0", "\\0")
         .Replace("\a", "\\a")
         .Replace("\b", "\\b")
         .Replace("\f", "\\f")
         .Replace("\n", "\\n")
         .Replace("\r", "\\r")
         .Replace("\t", "\\t")
         .Replace("\v", "\\v");

    private static string EscapeCharacter(char value) => value switch
    {
        '\0' => "\\0",
        '\a' => "\\a",
        '\b' => "\\b",
        '\\' => "\\\\",
        '\'' => "\\'",
        '\f' => "\\f",
        '\n' => "\\n",
        '\r' => "\\r",
        '\t' => "\\t",
        '\v' => "\\v",
        _ => value.ToString(),
    };

    // ---------- 行输出与映射 ----------

    private void Emit(int sourceLine, string text)
    {
        _lines.Add(_indent + text);
        _map.Add(sourceLine);
        _columnMap.Add(sourceLine > 0 ? _currentSourceColumn : 0);
        _sourceFilePathMap.Add(_currentSourceFilePath);
    }

    private void Push() => _indent += "    ";
    private void Pop() => _indent = _indent.Length >= 4 ? _indent[..^4] : "";
}
