using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;

namespace EplStudio.Tests;

/// <summary>
/// 按 CompilerHost 的方式把多窗体 EPL 案例转译成 C#：
/// 保留每个子程序来自哪个 .e 文件，避免编译期控件名校验把子窗体代码错认到主窗体。
/// </summary>
internal static class EplProjectTestHelper
{
    public static (string Generated, List<FormDefinition> Forms) TranspileProject(
        string caseName, string? extraCode = null)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Samples", caseName);
        using JsonDocument manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "project.json")));

        var forms = manifest.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(name => JsonSerializer.Deserialize<FormDefinition>(
                File.ReadAllText(Path.Combine(directory, "forms", name.GetString() + ".json")))!)
            .ToList();
        string mainFormName = manifest.RootElement.TryGetProperty("MainFormName", out JsonElement main)
            ? main.GetString() ?? "MainForm"
            : "MainForm";

        string[] sourcePaths = Directory.EnumerateFiles(directory, "*.e", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string mainSourcePath = sourcePaths.FirstOrDefault(path =>
            string.Equals(Path.GetFileName(path), "main.e", StringComparison.OrdinalIgnoreCase))
            ?? sourcePaths[0];

        var topLevel = new List<AstNode>();
        var functions = new List<FuncDeclNode>();
        var classes = new List<ClassDeclNode>();
        var interfaces = new List<InterfaceDeclNode>();
        var enums = new List<EnumDeclNode>();
        var functionSourcePaths = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (string path in sourcePaths)
            AppendSource(path, File.ReadAllText(path));

        if (!string.IsNullOrWhiteSpace(extraCode))
            AppendSource(mainSourcePath, extraCode);

        var program = new ProgramNode(topLevel, functions, 1, 1, classes, interfaces, enums);
        string generated = new CSharpTranspiler().Transpile(
            program, forms, mainFormName, mainSourcePath, functionSourcePaths).CSharp;
        return (generated, forms);

        void AppendSource(string path, string source)
        {
            ProgramNode parsed = new Parser(new Lexer(source).Tokenize()).ParseProgram();
            topLevel.AddRange(parsed.TopLevel);
            functions.AddRange(parsed.Funcs);
            classes.AddRange(parsed.Classes ?? new List<ClassDeclNode>());
            interfaces.AddRange(parsed.Interfaces ?? new List<InterfaceDeclNode>());
            enums.AddRange(parsed.Enums ?? new List<EnumDeclNode>());
            foreach (FuncDeclNode function in parsed.Funcs)
                functionSourcePaths[function.Name] = path;
        }
    }
}
