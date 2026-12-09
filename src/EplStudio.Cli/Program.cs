using System.Diagnostics;
using System.Text;
using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Diagnostics;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;

namespace EplStudio.Cli;

/// <summary>
/// EplStudio 命令行工具：
///   eplcli tokens <文件.e>           打印词法单元
///   eplcli parse  <文件.e>           打印 AST
///   eplcli build  <文件.e> [-o path] [--library]  生成 EXE 或 DLL
///   eplcli run    <文件.e> [-o exe]              生成并运行 EXE
/// 编译器宿主定位：环境变量 EPL_COMPILER_HOST_DLL，否则 $(AppBase)compilerhost\EplStudio.CompilerHost.dll。
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) { PrintHelp(); return 0; }
            return args[0] switch
            {
                "tokens" => Tokens(args[1..]),
                "parse" => Parse(args[1..]),
                "build" => Build(args[1..], run: false),
                "run" => Build(args[1..], run: true),
                "help" or "-h" or "--help" => Help(),
                _ => Unknown(args[0]),
            };
        }
        catch (ParseException pe)
        {
            Console.Error.WriteLine($"错误 {pe.Line}:{pe.Column}：{pe.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"错误：{ex.Message}");
            return 1;
        }
    }

    private static int Unknown(string cmd)
    {
        Console.Error.WriteLine($"未知命令：{cmd}");
        PrintHelp();
        return 1;
    }

    private static int Help()
    {
        PrintHelp();
        return 0;
    }

    private static string RequireSource(string[] args)
    {
        if (args.Length == 0) throw new InvalidOperationException("缺少 .e 源文件参数。");
        return args[0];
    }

    private static string OptOutput(string[] args, string source, string defaultName)
    {
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "-o" && i + 1 < args.Length) return args[i + 1];
        }
        return Path.Combine(Path.GetDirectoryName(source) ?? ".", defaultName);
    }

    // ---------- tokens ----------
    private static int Tokens(string[] args)
    {
        string src = ReadSource(RequireSource(args));
        var tokens = new Lexer(src).Tokenize();
        foreach (Token t in tokens)
            Console.WriteLine($"{t.Line,4}:{t.Col,-3} {t.Kind,-14} “{t.Text}”");
        return 0;
    }

    // ---------- parse ----------
    private static int Parse(string[] args)
    {
        string src = ReadSource(RequireSource(args));
        var tokens = new Lexer(src).Tokenize();
        var program = new Parser(tokens).ParseProgram();
        Console.WriteLine(new AstPrinter().Print(program));
        return 0;
    }

    // ---------- build / run ----------
    private static int Build(string[] args, bool run)
    {
        string source = RequireSource(args);
        string sourceText = ReadSource(source);
        bool isLibrary = args.Contains("--library", StringComparer.OrdinalIgnoreCase);
        if (run && isLibrary)
            throw new InvalidOperationException("类库没有应用入口，不能使用 run；请使用 build --library 生成 DLL。");
        string extension = isLibrary ? ".dll" : ".exe";
        string outputPath = Path.GetFullPath(OptOutput(args, source, Path.GetFileNameWithoutExtension(source) + extension));

        string? host = FindCompilerHost();
        if (host is null)
            throw new InvalidOperationException("未找到编译器宿主 EplStudio.CompilerHost.dll（可用环境变量 EPL_COMPILER_HOST_DLL 指定）。");

        string workDir = Path.Combine(Path.GetTempPath(), "eplstudio-cli", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);
        string reqPath = Path.Combine(workDir, "request.json");
        string respPath = Path.Combine(workDir, "response.json");

        var request = new BuildRequest
        {
            Source = sourceText,
            OutputExePath = outputPath,
            OutputType = isLibrary ? "library" : "console",
            RuntimeDllPath = LocateRuntimeDll(),
            RuntimeDependencyManifestPath = Path.Combine(AppContext.BaseDirectory, "EplStudio.Cli.deps.json"),
        };
        File.WriteAllText(reqPath, JsonSerializer.Serialize(request), Encoding.UTF8);

        Console.Error.WriteLine($"编译器宿主：{host}");

        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("exec");
        psi.ArgumentList.Add(host);
        psi.ArgumentList.Add(reqPath);
        psi.ArgumentList.Add(respPath);
        using (var p = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 dotnet 进程。"))
        {
            string err = p.StandardError.ReadToEnd();
            string outp = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (err.Length > 0) Console.Error.Write(err);
            if (p.ExitCode != 0) throw new InvalidOperationException($"编译器宿主退出码 {p.ExitCode}。");
        }

        var response = JsonSerializer.Deserialize<BuildResponse>(File.ReadAllText(respPath, Encoding.UTF8))
            ?? new BuildResponse();

        foreach (CompileMessage m in response.Messages)
        {
            string loc = m.Line > 0 ? $"{m.Line}:{m.Column}" : "-";
            Console.Error.WriteLine($"{m.Severity} {m.Code} {loc}：{m.Message}");
        }

        Directory.Delete(workDir, recursive: true);

        if (!response.Ok || response.ExePath is null || !File.Exists(response.ExePath))
        {
            Console.Error.WriteLine("生成失败。");
            return 1;
        }

        Console.WriteLine($"生成成功：{response.ExePath}");

        if (run)
        {
            Console.WriteLine();
            var runPsi = new ProcessStartInfo("dotnet") { UseShellExecute = false };
            runPsi.ArgumentList.Add("exec");
            runPsi.ArgumentList.Add(response.ExePath);
            using var p = Process.Start(runPsi) ?? throw new InvalidOperationException("无法启动程序。");
            p.WaitForExit();
            return p.ExitCode;
        }
        return 0;
    }

    // ---------- helpers ----------
    private static string ReadSource(string path)
    {
        if (!File.Exists(path)) throw new InvalidOperationException($"文件不存在：{path}");
        // .e 为 UTF-8（可含 BOM），ReadAllText 自动识别 BOM
        return File.ReadAllText(path, Encoding.UTF8);
    }

    private static string? FindCompilerHost()
    {
        string? env = Environment.GetEnvironmentVariable("EPL_COMPILER_HOST_DLL");
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
        string local = Path.Combine(AppContext.BaseDirectory, "compilerhost", "EplStudio.CompilerHost.dll");
        return File.Exists(local) ? local : null;
    }

    private static string? LocateRuntimeDll()
    {
        string local = Path.Combine(AppContext.BaseDirectory, "EplStudio.Runtime.dll");
        return File.Exists(local) ? local : null;
    }

    private static void PrintHelp()
    {
        Console.WriteLine(
            """
            EplStudio 命令行工具 v0.1
            用法：
              eplcli tokens <文件.e>            打印词法单元
              eplcli parse  <文件.e>                    打印语法树（AST）
              eplcli build  <文件.e> [-o 输出路径] [--library] 生成 EXE 或 DLL 类库
              eplcli run    <文件.e> [-o exe]             生成并运行 EXE（不支持类库）
            环境变量：
              EPL_COMPILER_HOST_DLL   编译器宿主 DLL 路径（默认 $(AppBase)compilerhost\EplStudio.CompilerHost.dll）
            """);
    }
}

/// <summary>AST 树打印器（缩进 + 中文节点名）。</summary>
public sealed class AstPrinter
{
    private readonly StringBuilder _sb = new();

    public string Print(ProgramNode program)
    {
        _sb.Clear();
        Line("程序");
        foreach (FuncDeclNode f in program.Funcs) PrintFunc(f, 1);
        foreach (ClassDeclNode declaration in program.Classes ?? new List<ClassDeclNode>())
        {
            Line($"{declaration.Visibility} 类 {declaration.Name}", 1);
            foreach (AstNode member in declaration.Members) PrintNode(member, 2);
        }
        foreach (InterfaceDeclNode declaration in program.Interfaces ?? new List<InterfaceDeclNode>())
            Line($"{declaration.Visibility} 接口 {declaration.Name} ({declaration.Methods.Count} 个方法)", 1);
        foreach (EnumDeclNode declaration in program.Enums ?? new List<EnumDeclNode>())
            Line($"{declaration.Visibility} 枚举 {declaration.Name}: {string.Join(", ", declaration.Members)}", 1);
        foreach (AstNode n in program.TopLevel) PrintNode(n, 1);
        return _sb.ToString();
    }

    private void PrintFunc(FuncDeclNode f, int indent)
    {
        Line($"子程序 {f.Name}({string.Join(", ", f.Params)})", indent);
        PrintBlock(f.Body, indent + 1);
    }

    private void PrintBlock(BlockNode b, int indent)
    {
        Line("{", indent);
        foreach (AstNode n in b.Statements) PrintNode(n, indent + 1);
        Line("}", indent);
    }

    private void PrintNode(AstNode n, int indent)
    {
        switch (n)
        {
            case VarDeclNode v:
                Line($"{(v.TypeName is null ? "变量" : v.TypeName + (v.IsArray ? "[]" : string.Empty))} {v.Name} = {v.Init}", indent);
                break;
            case AssignNode a:
                Line($"赋值 {a.Name} = {a.Value}", indent);
                break;
            case PointerAssignNode pointerAssign:
                Line($"指针解引用赋值 *{pointerAssign.PointerName} = {pointerAssign.Value}", indent);
                break;
            case ExprStmtNode e:
                Line($"表达式 {e.Expr}", indent);
                break;
            case IfNode i:
                Line($"如果 ({i.Cond})", indent);
                PrintBlock(i.Then, indent + 1);
                if (i.Else is not null)
                {
                    Line("否则", indent);
                    PrintBlock(i.Else, indent + 1);
                }
                break;
            case WhileNode w:
                Line($"循环 ({w.Cond})", indent);
                PrintBlock(w.Body, indent + 1);
                break;
            case ForNode forLoop:
                Line($"C循环 ({forLoop.Initializer}; {forLoop.Condition}; {forLoop.Iterator})", indent);
                PrintBlock(forLoop.Body, indent + 1);
                break;
            case SwitchNode switchNode:
                Line($"假如 ({switchNode.Value})", indent);
                foreach (SwitchCaseNode @case in switchNode.Cases)
                {
                    Line(@case.Value is null ? "为其他:" : $"为 {@case.Value}:", indent + 1);
                    PrintBlock(@case.Body, indent + 2);
                }
                break;
            case ReturnNode r:
                Line(r.Value is null ? "返回" : $"返回 {r.Value}", indent);
                break;
            default:
                Line(n.ToString() ?? n.GetType().Name, indent);
                break;
        }
    }

    private void Line(string text, int indent = 0) => _sb.Append(' ', indent * 2).AppendLine(text);
}
