using System.Globalization;
using System.Text;
using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Diagnostics;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

namespace EplStudio.CompilerHost;

/// <summary>
/// 编译宿主进程：用法  EplStudio.CompilerHost <请求文件.json> <响应文件.json>
/// EPL/C# 由 Roslyn 生成 .NET EXE 或 DLL；C++ 通过 Visual Studio MSVC 编译为本机 EXE 或 DLL。
/// 退出码：0 = 响应已写出（成功与否看 response.Ok）；1 = 参数/灾难性错误。
/// </summary>
public static class Program
{
    private static readonly CultureInfo DiagnosticCulture = CultureInfo.GetCultureInfo("zh-CN");

    public static int Main(string[] args)
    {
        CultureInfo.CurrentUICulture = DiagnosticCulture;
        CultureInfo.DefaultThreadCurrentUICulture = DiagnosticCulture;
        if (args.Length >= 3 && string.Equals(args[0], "--complete", StringComparison.Ordinal))
            return CompleteCSharpFromFiles(args[1], args[2]);
        if (args.Length < 2)
        {
            Console.Error.WriteLine("用法: EplStudio.CompilerHost <请求文件.json> <响应文件.json> 或 --complete <请求文件.json> <响应文件.json>");
            return 1;
        }
        string requestPath = args[0];
        string responsePath = args[1];

        BuildResponse response;
        try
        {
            BuildRequest request = JsonSerializer.Deserialize<BuildRequest>(File.ReadAllText(requestPath, Encoding.UTF8))
                ?? new BuildRequest();
            response = Compile(request);
        }
        catch (ParseException pe)
        {
            response = new BuildResponse
            {
                Ok = false,
                Messages =
                {
                    new CompileMessage { Severity = "Error", Code = "EPL1001",
                        Message = pe.Message, Line = pe.Line, Column = pe.Column }
                },
            };
        }
        catch (Exception ex)
        {
            response = new BuildResponse
            {
                Ok = false,
                Messages =
                {
                    new CompileMessage { Severity = "Error", Code = "EPL9999", Message = ex.Message }
                },
            };
        }

        File.WriteAllText(responsePath, JsonSerializer.Serialize(response, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        return 0;
    }

    private static int CompleteCSharpFromFiles(string requestPath, string responsePath)
    {
        CSharpCompletionResponse response;
        try
        {
            CSharpCompletionRequest request = JsonSerializer.Deserialize<CSharpCompletionRequest>(File.ReadAllText(requestPath, Encoding.UTF8))
                ?? new CSharpCompletionRequest();
            response = CompleteCSharp(request);
        }
        catch (Exception ex)
        {
            response = new CSharpCompletionResponse { Error = ex.Message };
        }

        File.WriteAllText(responsePath, JsonSerializer.Serialize(response), new UTF8Encoding(false));
        return 0;
    }

    private static CSharpCompletionResponse CompleteCSharp(CSharpCompletionRequest completionRequest)
    {
        BuildRequest request = completionRequest.Build;
        if (!TryGetTargetFrameworkMajor(request.TargetFramework, out int targetFrameworkMajor))
            return new CSharpCompletionResponse { Error = $"不支持的目标框架：{request.TargetFramework}。" };
        string? runtimeDir = FindRuntimeDir(request.RuntimeDir, request.Platform, targetFrameworkMajor);
        if (runtimeDir is null)
            return new CSharpCompletionResponse { Error = $"未找到 {request.TargetFramework} {request.Platform} 位运行时。" };
        string? referenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.NETCore.App.Ref", targetFrameworkMajor);
        if (referenceDir is null)
            return new CSharpCompletionResponse { Error = $"未找到 {request.TargetFramework} 的 .NET targeting pack。" };

        var references = Directory.GetFiles(referenceDir, "*.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
        if (string.Equals(request.OutputType, "window", StringComparison.OrdinalIgnoreCase))
        {
            string? desktopDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.WindowsDesktop.App.Ref", targetFrameworkMajor);
            if (desktopDir is null)
                return new CSharpCompletionResponse { Error = $"未找到 {request.TargetFramework} 的 Windows Desktop targeting pack。" };
            references.AddRange(Directory.GetFiles(desktopDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }
        if (string.Equals(request.OutputType, "web", StringComparison.OrdinalIgnoreCase))
        {
            string? aspNetCoreDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.AspNetCore.App.Ref", targetFrameworkMajor);
            if (aspNetCoreDir is null)
                return new CSharpCompletionResponse { Error = $"未找到 {request.TargetFramework} 的 ASP.NET Core targeting pack。" };
            references.AddRange(Directory.GetFiles(aspNetCoreDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }

        var referenceResponse = new BuildResponse();
        var nugetDocumentationPaths = new List<string>();
        if (!TryAddAssemblyReferences(request, references, referenceResponse, "CS2010", out _) ||
            !TryAddNuGetPackageReferences(request, references, referenceResponse, "CS2015", nugetDocumentationPaths) ||
            !TryAddProjectMetadataReferences(request, references, referenceResponse))
            return new CSharpCompletionResponse { Error = referenceResponse.Messages.FirstOrDefault()?.Message ?? "无法加载工程引用。" };
        Dictionary<string, System.Xml.Linq.XElement> nugetDocumentation = LoadNuGetDocumentation(nugetDocumentationPaths);

        LanguageVersion languageVersion = LanguageVersion.Latest;
        if (!string.IsNullOrWhiteSpace(request.CSharpLanguageVersion) &&
            !request.CSharpLanguageVersion.Equals("default", StringComparison.OrdinalIgnoreCase) &&
            !LanguageVersionFacts.TryParse(request.CSharpLanguageVersion, out languageVersion))
            return new CSharpCompletionResponse { Error = $"MSBuild 返回了无法识别的 C# 语言版本：{request.CSharpLanguageVersion}" };
        string[] preprocessorSymbols = (request.CSharpDefineConstants ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var parseOptions = new CSharpParseOptions(languageVersion, preprocessorSymbols: preprocessorSymbols);
        NullableContextOptions nullableOptions = ResolveNullableContext(request);
        string activePath = string.IsNullOrWhiteSpace(request.SourceFilePath) ? "source.cs" : Path.GetFullPath(request.SourceFilePath);
        var additionalSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string>? projectCompileFiles = request.ProjectCompileFiles?.Select(file => Path.GetFullPath(
            Path.IsPathRooted(file) ? file : Path.Combine(request.ProjectDirectory ?? Environment.CurrentDirectory, file)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> projectSourcePaths = projectCompileFiles ??
            (!string.IsNullOrWhiteSpace(request.ProjectDirectory) && Directory.Exists(request.ProjectDirectory)
                ? EnumerateAdditionalCSharpFiles(request.ProjectDirectory).Select(Path.GetFullPath)
                : Enumerable.Empty<string>());
        foreach (string file in projectSourcePaths)
            if (File.Exists(file)) additionalSources[file] = File.ReadAllText(file, Encoding.UTF8);
        foreach (SourceFile sourceFile in request.Sources ?? new List<SourceFile>())
        {
            if (Path.GetExtension(sourceFile.FilePath).Equals(".cs", StringComparison.OrdinalIgnoreCase))
            {
                string sourcePath = Path.GetFullPath(Path.IsPathRooted(sourceFile.FilePath)
                    ? sourceFile.FilePath
                    : Path.Combine(request.ProjectDirectory ?? Environment.CurrentDirectory, sourceFile.FilePath));
                if (projectCompileFiles is null || projectCompileFiles.Contains(sourcePath) ||
                    string.Equals(sourcePath, activePath, StringComparison.OrdinalIgnoreCase))
                    additionalSources[sourcePath] = sourceFile.Source;
            }
        }
        additionalSources.Remove(activePath);
        var syntaxTrees = new List<SyntaxTree>
        {
            CSharpSyntaxTree.ParseText(SourceText.From(request.Source, Encoding.UTF8), parseOptions, activePath),
        };
        syntaxTrees.AddRange(additionalSources.Select(pair =>
            CSharpSyntaxTree.ParseText(SourceText.From(pair.Value, Encoding.UTF8), parseOptions, pair.Key)));
        OutputKind outputKind = request.OutputType.ToLowerInvariant() switch
        {
            "library" => OutputKind.DynamicallyLinkedLibrary,
            "window" => OutputKind.WindowsApplication,
            _ => OutputKind.ConsoleApplication,
        };
        var compilation = CSharpCompilation.Create(
            "EplStudio.Intellisense",
            syntaxTrees,
            references,
            new CSharpCompilationOptions(outputKind,
                allowUnsafe: request.CSharpAllowUnsafe ?? true,
                checkOverflow: request.CSharpCheckOverflow ?? false,
                platform: GetRoslynPlatform(request.Platform),
                nullableContextOptions: nullableOptions));

        SyntaxTree activeTree = syntaxTrees[0];
        SemanticModel semanticModel = compilation.GetSemanticModel(activeTree, ignoreAccessibility: false);
        SyntaxNode root = activeTree.GetRoot();
        int position = Math.Clamp(completionRequest.Position, 0, request.Source.Length);
        if (!string.Equals(completionRequest.Operation, "completion", StringComparison.Ordinal))
            return GetCSharpNavigationResponse(completionRequest, compilation, activeTree, position);

        var symbols = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var memberAccess = root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>()
            .Where(node => node.OperatorToken.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.DotToken) &&
                node.OperatorToken.SpanStart < position && node.OperatorToken.Span.End <= position &&
                request.Source[node.OperatorToken.Span.End..position].Trim().All(character => char.IsLetterOrDigit(character) || character == '_'))
            .OrderByDescending(node => node.OperatorToken.SpanStart)
            .FirstOrDefault();
        if (memberAccess is not null)
        {
            ISymbol? receiverSymbol = semanticModel.GetSymbolInfo(memberAccess.Expression).Symbol;
            ITypeSymbol? receiverType = semanticModel.GetTypeInfo(memberAccess.Expression).Type;
            if (receiverType is not null)
            {
                for (ITypeSymbol? type = receiverType; type is not null; type = type.BaseType)
                    foreach (ISymbol symbol in type.GetMembers())
                        if (symbol.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal)
                            symbols.Add(symbol);
            }
            else if (receiverSymbol is INamespaceSymbol namespaceSymbol)
            {
                foreach (ISymbol symbol in namespaceSymbol.GetMembers()) symbols.Add(symbol);
            }
            else if (receiverSymbol is INamedTypeSymbol namedType)
            {
                foreach (ISymbol symbol in namedType.GetMembers()) symbols.Add(symbol);
            }
        }
        else
        {
            foreach (ISymbol symbol in semanticModel.LookupSymbols(position)) symbols.Add(symbol);
            foreach (ISymbol symbol in semanticModel.LookupNamespacesAndTypes(position)) symbols.Add(symbol);
        }

        var response = new CSharpCompletionResponse
        {
            SignatureHelp = GetCSharpSignatureHelp(root, semanticModel, position),
            HoverDocumentation = GetCSharpHoverDocumentation(root, semanticModel, position),
        };
        if (completionRequest.IncludeDiagnostics)
        {
            var reportedReferenceDiagnostics = new HashSet<(string Id, string Message)>();
            int reportedDiagnosticCount = 0;
            foreach (Diagnostic diagnostic in compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning))
            {
                string message = diagnostic.GetMessage(DiagnosticCulture);
                if (!diagnostic.Location.IsInSource &&
                    !reportedReferenceDiagnostics.Add((diagnostic.Id, message)))
                    continue;
                if (reportedDiagnosticCount++ >= 300) break;

                FileLinePositionSpan lineSpan = diagnostic.Location.GetLineSpan();
                LinePosition linePosition = lineSpan.StartLinePosition;
                response.Diagnostics.Add(new CompileMessage
                {
                    Severity = diagnostic.Severity == DiagnosticSeverity.Error ? "Error" : "Warning",
                    Code = diagnostic.Id,
                    Message = message,
                    FilePath = diagnostic.Location.IsInSource ? diagnostic.Location.SourceTree?.FilePath : null,
                    Line = diagnostic.Location.IsInSource ? linePosition.Line + 1 : 0,
                    Column = diagnostic.Location.IsInSource ? linePosition.Character + 1 : 0,
                });
            }
        }
        foreach (ISymbol symbol in symbols
            .Where(symbol => symbol.Kind is not SymbolKind.Alias and not SymbolKind.Label)
            .OrderBy(symbol => symbol.Name, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(GetCompletionPriority)
            .ThenBy(symbol => symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), StringComparer.OrdinalIgnoreCase)
            .Take(500))
        {
            (string insertionText, int selectionLength) = GetCompletionInsertion(symbol);
            string displayText = symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            string description = symbol.Kind switch
            {
                SymbolKind.Method => "方法：" + symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                SymbolKind.Property => "属性：" + symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                SymbolKind.Field => "字段：" + symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                SymbolKind.Namespace => "命名空间：" + symbol.Name,
                SymbolKind.NamedType => "类型：" + symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                _ => symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            };
            string? documentation = GetCompletionDocumentation(symbol, nugetDocumentation);
            if (!string.IsNullOrWhiteSpace(documentation))
                description += Environment.NewLine + documentation;
            response.Items.Add(new CSharpCompletionItem
            {
                DisplayText = displayText,
                InsertionText = insertionText,
                Description = description,
                MatchText = symbol.Name,
                SelectionLength = selectionLength,
                Priority = GetCompletionPriority(symbol),
            });
        }
        if (memberAccess is null)
        {
            foreach (string keyword in CSharpKeywords)
            {
                if (response.Items.Any(item => string.Equals(item.MatchText, keyword, StringComparison.Ordinal))) continue;
                response.Items.Add(new CSharpCompletionItem
                {
                    DisplayText = keyword,
                    InsertionText = keyword,
                    Description = "C# 关键字。",
                    MatchText = keyword,
                });
            }
        }
        return response;
    }

    private static Dictionary<string, System.Xml.Linq.XElement> LoadNuGetDocumentation(IEnumerable<string> documentationPaths)
    {
        var documentation = new Dictionary<string, System.Xml.Linq.XElement>(StringComparer.Ordinal);
        foreach (string path in documentationPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            System.Xml.Linq.XDocument document = System.Xml.Linq.XDocument.Load(path);
            foreach (System.Xml.Linq.XElement member in document.Descendants()
                .Where(element => element.Name.LocalName == "member"))
            {
                string? id = (string?)member.Attribute("name");
                if (!string.IsNullOrWhiteSpace(id)) documentation.TryAdd(id, member);
            }
        }
        return documentation;
    }

    private static string? GetCompletionDocumentation(ISymbol symbol,
        IReadOnlyDictionary<string, System.Xml.Linq.XElement> nugetDocumentation)
    {
        System.Xml.Linq.XElement? member = null;
        string? xml = symbol.GetDocumentationCommentXml();
        if (!string.IsNullOrWhiteSpace(xml))
            member = System.Xml.Linq.XDocument.Parse(xml).Root;
        else if (symbol.GetDocumentationCommentId() is string documentationId)
            nugetDocumentation.TryGetValue(documentationId, out member);
        if (member is null) return null;

        var sections = new List<string>();
        AddDocumentationSection(sections, member, "summary", null);
        if (symbol is IMethodSymbol method)
        {
            foreach (IParameterSymbol parameter in method.Parameters)
                AddDocumentationSection(sections, member, "param", parameter.Name);
            AddDocumentationSection(sections, member, "returns", null);
        }
        return sections.Count == 0 ? null : string.Join(Environment.NewLine, sections);
    }

    private static void AddDocumentationSection(List<string> sections, System.Xml.Linq.XElement member,
        string elementName, string? parameterName)
    {
        System.Xml.Linq.XElement? element = member.Elements()
            .FirstOrDefault(candidate => candidate.Name.LocalName == elementName &&
                (parameterName is null || string.Equals((string?)candidate.Attribute("name"), parameterName, StringComparison.Ordinal)));
        if (element is null) return;

        string text = string.Join(" ", element.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrWhiteSpace(text)) return;
        string label = elementName switch
        {
            "param" => $"参数 {parameterName}",
            "returns" => "返回值",
            _ => string.Empty,
        };
        sections.Add(string.IsNullOrEmpty(label) ? text : $"{label}：{text}");
    }

    private static double GetCompletionPriority(ISymbol symbol)
    {
        if (symbol is not IMethodSymbol method) return 0;
        int requiredParameters = method.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParams);
        return 100 - requiredParameters * 10 - method.Parameters.Length - method.TypeParameters.Length * 5;
    }

    private static (string InsertionText, int SelectionLength) GetCompletionInsertion(ISymbol symbol)
    {
        if (symbol is not IMethodSymbol method || method.MethodKind is not (MethodKind.Ordinary or MethodKind.Constructor))
            return (symbol.Name, 0);

        string methodName = method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;
        IParameterSymbol[] requiredParameters = method.Parameters
            .Where(parameter => !parameter.IsOptional && !parameter.IsParams)
            .ToArray();
        string arguments = string.Join(", ", requiredParameters.Select(parameter => parameter.Name));
        int argumentSelectionLength = requiredParameters.FirstOrDefault()?.Name.Length ?? 0;

        if (method.TypeParameters.Length > 0)
        {
            string typeArguments = string.Join(", ", method.TypeParameters.Select(parameter => parameter.Name));
            return (methodName + "<$" + typeArguments + ">(" + arguments + ")", method.TypeParameters[0].Name.Length);
        }

        if (requiredParameters.Length == 0)
            return (methodName + "($)", 0);

        return (methodName + "($" + arguments + ")", argumentSelectionLength);
    }

    private static CSharpCompletionResponse GetCSharpNavigationResponse(
        CSharpCompletionRequest request, CSharpCompilation compilation, SyntaxTree activeTree, int position)
    {
        SyntaxNode root = activeTree.GetRoot();
        SemanticModel activeModel = compilation.GetSemanticModel(activeTree);
        SyntaxToken token = FindIdentifierToken(root, position);
        ISymbol? target = GetSymbolAtToken(activeModel, token);
        if (target is null)
            return new CSharpCompletionResponse { Error = "光标处没有可导航的 C# 符号。" };

        if (target is IAliasSymbol alias) target = alias.Target;
        var response = new CSharpCompletionResponse { SymbolName = target.Name };
        var sourceLocations = new HashSet<(string Path, int Start)>();
        foreach (Location location in target.Locations.Where(location => location.IsInSource))
        {
            if (location.SourceTree is null) continue;
            FileLinePositionSpan span = location.GetLineSpan();
            if (span.Path.Length == 0) continue;
            sourceLocations.Add((Path.GetFullPath(span.Path), location.SourceSpan.Start));
        }

        string operation = request.Operation;
        if (operation == "rename")
        {
            if (sourceLocations.Count == 0)
                return new CSharpCompletionResponse { Error = "无法重命名引用程序集中的符号；请在工程源代码中选择声明。" };
            string newName = request.NewName?.Trim() ?? "";
            if (!SyntaxFacts.IsValidIdentifier(newName) || SyntaxFacts.GetKeywordKind(newName) != Microsoft.CodeAnalysis.CSharp.SyntaxKind.None)
                return new CSharpCompletionResponse { Error = $"“{newName}”不是有效的 C# 标识符名称。" };
            if (string.Equals(newName, target.Name, StringComparison.Ordinal))
                return new CSharpCompletionResponse { Error = "新名称与当前名称相同。" };
        }
        else if (operation is not ("definition" or "references"))
        {
            return new CSharpCompletionResponse { Error = $"不支持的 C# 语义操作：{operation}。" };
        }

        var renameSpans = new Dictionary<SyntaxTree, List<TextSpan>>();
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            SemanticModel model = compilation.GetSemanticModel(tree);
            SyntaxNode treeRoot = tree.GetRoot();
            string treePath = tree.FilePath.Length == 0 ? "" : Path.GetFullPath(tree.FilePath);
            foreach (SyntaxToken identifier in treeRoot.DescendantTokens().Where(token => token.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.IdentifierToken)))
            {
                ISymbol? symbol = GetSymbolAtToken(model, identifier);
                if (!AreSameSymbol(target, symbol)) continue;
                bool isDefinition = sourceLocations.Contains((treePath, identifier.SpanStart));
                FileLinePositionSpan lineSpan = identifier.GetLocation().GetLineSpan();
                response.References.Add(new CSharpNavigationLocation
                {
                    FilePath = treePath,
                    Line = lineSpan.StartLinePosition.Line + 1,
                    Column = lineSpan.StartLinePosition.Character + 1,
                    Length = identifier.Span.Length,
                    IsDefinition = isDefinition,
                    LineText = treeRoot.GetText().Lines[lineSpan.StartLinePosition.Line].ToString().Trim(),
                });
                if (operation == "rename")
                {
                    if (!renameSpans.TryGetValue(tree, out List<TextSpan>? spans))
                        renameSpans[tree] = spans = new List<TextSpan>();
                    spans.Add(identifier.Span);
                }
            }
        }

        if (operation == "definition")
        {
            var definitions = response.References.Where(reference => reference.IsDefinition).ToList();
            response.References = definitions.Count > 0 ? definitions : response.References.Take(1).ToList();
        }
        else if (operation == "rename")
        {
            if (response.References.Count == 0)
                return new CSharpCompletionResponse { Error = $"未找到符号“{target.Name}”的源代码引用。" };
            CSharpCompilation renamedCompilation = compilation;
            var baselineErrors = compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .GroupBy(GetCSharpErrorDiagnosticKey)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            foreach ((SyntaxTree tree, List<TextSpan> spans) in renameSpans)
            {
                SourceText text = tree.GetText();
                foreach (TextSpan span in spans.OrderByDescending(span => span.Start))
                    text = text.WithChanges(new TextChange(span, request.NewName!.Trim()));
                SyntaxTree renamedTree = tree.WithChangedText(text);
                renamedCompilation = renamedCompilation.ReplaceSyntaxTree(tree, renamedTree);
                response.UpdatedSources.Add(new CSharpSourceUpdate
                {
                    FilePath = Path.GetFullPath(tree.FilePath),
                    Source = text.ToString(),
                    RenamedOccurrences = spans.Count,
                });
            }
            Diagnostic? introducedError = renamedCompilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .GroupBy(GetCSharpErrorDiagnosticKey)
                .FirstOrDefault(group => group.Count() > baselineErrors.GetValueOrDefault(group.Key))?
                .FirstOrDefault();
            if (introducedError is not null)
                return new CSharpCompletionResponse
                {
                    Error = $"重命名会引入编译错误 {introducedError.Id}：{introducedError.GetMessage(DiagnosticCulture)}。未应用修改。",
                };
        }
        return response;
    }

    private static string GetCSharpErrorDiagnosticKey(Diagnostic diagnostic)
    {
        FileLinePositionSpan span = diagnostic.Location.GetLineSpan();
        return $"{diagnostic.Id}|{span.Path}|{span.StartLinePosition.Line}|{diagnostic.GetMessage(DiagnosticCulture)}";
    }

    private static SyntaxToken FindIdentifierToken(SyntaxNode root, int position)
    {
        if (root.FullSpan.Length == 0) return default;
        int safePosition = Math.Clamp(position, 0, root.FullSpan.End - 1);
        SyntaxToken token = root.FindToken(safePosition);
        if (!token.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.IdentifierToken) && safePosition > 0)
            token = root.FindToken(safePosition - 1);
        return token.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.IdentifierToken) ? token : default;
    }

    private static ISymbol? GetSymbolAtToken(SemanticModel model, SyntaxToken token)
    {
        if (token.RawKind == 0) return null;
        for (SyntaxNode? node = token.Parent; node is not null; node = node.Parent)
        {
            SymbolInfo info = model.GetSymbolInfo(node);
            ISymbol? symbol = info.Symbol ?? (info.CandidateSymbols.Length == 1 ? info.CandidateSymbols[0] : null);
            symbol ??= model.GetDeclaredSymbol(node);
            if (symbol is not null) return symbol;
            if (node.Span.Length > token.Span.Length + 16) break;
        }
        return null;
    }

    private static bool AreSameSymbol(ISymbol target, ISymbol? candidate)
    {
        if (candidate is IAliasSymbol alias) candidate = alias.Target;
        if (candidate is null) return false;
        if (SymbolEqualityComparer.Default.Equals(target, candidate) ||
            SymbolEqualityComparer.Default.Equals(target.OriginalDefinition, candidate.OriginalDefinition)) return true;
        if (target is IMethodSymbol targetMethod && candidate is IMethodSymbol candidateMethod)
            return SymbolEqualityComparer.Default.Equals(targetMethod.PartialDefinitionPart, candidateMethod) ||
                SymbolEqualityComparer.Default.Equals(targetMethod.PartialImplementationPart, candidateMethod) ||
                SymbolEqualityComparer.Default.Equals(candidateMethod.PartialDefinitionPart, targetMethod) ||
                SymbolEqualityComparer.Default.Equals(candidateMethod.PartialImplementationPart, targetMethod);
        return false;
    }

    private static string? GetCSharpHoverDocumentation(SyntaxNode root, SemanticModel semanticModel, int position)
    {
        if (root.FullSpan.Length == 0) return null;
        int tokenPosition = Math.Clamp(position, 0, root.FullSpan.End - 1);
        SyntaxNode tokenNode = root.FindToken(tokenPosition).Parent ?? root;
        ISymbol? symbol = null;
        foreach (SyntaxNode node in tokenNode.AncestorsAndSelf())
        {
            symbol = semanticModel.GetSymbolInfo(node).Symbol ?? semanticModel.GetDeclaredSymbol(node);
            if (symbol is not null) break;
        }
        if (symbol is null) return null;

        string documentation = $"C# {symbol.Kind}: {symbol.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)}";
        string? xml = symbol.GetDocumentationCommentXml();
        if (!string.IsNullOrWhiteSpace(xml))
        {
            try
            {
                string? summary = System.Xml.Linq.XDocument.Parse(xml).Descendants()
                    .FirstOrDefault(element => element.Name.LocalName == "summary")?.Value.Trim();
                if (!string.IsNullOrWhiteSpace(summary)) documentation += Environment.NewLine + summary;
            }
            catch (System.Xml.XmlException)
            {
            }
        }
        return documentation;
    }

    private static string? GetCSharpSignatureHelp(SyntaxNode root, SemanticModel semanticModel, int position)
    {
        var invocation = root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax>()
            .Where(node => node.ArgumentList.OpenParenToken.SpanStart < position &&
                (node.ArgumentList.CloseParenToken.IsMissing || node.ArgumentList.CloseParenToken.SpanStart >= position))
            .OrderByDescending(node => node.ArgumentList.OpenParenToken.SpanStart)
            .FirstOrDefault();
        if (invocation is null) return null;

        SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(invocation.Expression);
        IMethodSymbol? boundMethod = symbolInfo.Symbol as IMethodSymbol ?? symbolInfo.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault();
        if (boundMethod is null) return null;

        int activeParameter = invocation.ArgumentList.Arguments.GetSeparators()
            .Count(separator => separator.SpanStart < position);
        int argumentCount = invocation.ArgumentList.Arguments.Count;
        IEnumerable<IMethodSymbol> overloads = boundMethod.ContainingType.GetMembers(boundMethod.Name)
            .OfType<IMethodSymbol>()
            .Where(candidate => candidate.MethodKind == boundMethod.MethodKind)
            .GroupBy(candidate => candidate.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat), StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(candidate => GetOverloadArgumentMismatch(candidate, argumentCount))
            .ThenByDescending(GetCompletionPriority)
            .ThenBy(candidate => candidate.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), StringComparer.OrdinalIgnoreCase);
        IMethodSymbol[] rankedOverloads = overloads.Take(5).ToArray();
        if (rankedOverloads.Length == 0) rankedOverloads = new[] { boundMethod };

        string[] signatures = rankedOverloads.Select((method, index) =>
        {
            string label = index == 0 ? "最匹配" : $"重载 {index + 1}";
            string methodName = method.Name + (method.TypeParameters.Length == 0
                ? string.Empty
                : "<" + string.Join(", ", method.TypeParameters.Select(parameter => parameter.Name)) + ">");
            string parameters = string.Join(", ", method.Parameters.Select((parameter, parameterIndex) =>
            {
                string text = parameter.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                return parameterIndex == activeParameter ? $"【{text}】" : text;
            }));
            return $"{label}: {method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)} {methodName}({parameters})";
        }).ToArray();
        return string.Join(Environment.NewLine, signatures);
    }

    private static int GetOverloadArgumentMismatch(IMethodSymbol method, int argumentCount)
    {
        int requiredCount = method.Parameters.Count(parameter => !parameter.IsOptional && !parameter.IsParams);
        bool hasParams = method.Parameters.LastOrDefault()?.IsParams == true;
        int mismatch = Math.Max(0, requiredCount - argumentCount) * 100;
        if (!hasParams && argumentCount > method.Parameters.Length)
            mismatch += (argumentCount - method.Parameters.Length) * 1000;
        mismatch += Math.Abs(method.Parameters.Length - argumentCount);
        return mismatch;
    }

    private static readonly string[] CSharpKeywords =
    {
        "abstract", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
        "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit",
        "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int",
        "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
        "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof",
        "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong",
        "unchecked", "unsafe", "ushort", "using", "var", "virtual", "void", "volatile", "while",
    };

    private static BuildResponse Compile(BuildRequest request)
    {
        string platform = NormalizePlatform(request.Platform);
        if (platform.Length == 0)
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "EPL2004", Message = $"不支持的目标平台：{request.Platform}（可选 x86 或 x64）。" } } };
        request.Platform = platform;

        string language = request.Language?.Trim().ToLowerInvariant() ?? "epl";
        string outputType = request.OutputType?.Trim().ToLowerInvariant() ?? "console";
        if (outputType is not ("window" or "console" or "library" or "web"))
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "EPL2007", Message = $"不支持的输出类型：{request.OutputType}。" } } };
        request.OutputType = outputType;
        if (outputType == "web" && language != "csharp")
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "EPL2012", Message = "当前输出类型为“网页应用”，但项目语言不是 C#。请在“项目属性”中将语言改为 C#，或选择其他输出类型。" } } };
        if (language == "cpp" && outputType == "window")
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "CPP2003", Message = "C++ 项目不支持窗口程序输出；请选择控制台程序或类库。" } } };
        if (language == "cpp") return CompileCpp(request);
        if (language == "csharp") return CompileCSharp(request);
        if (language != "epl")
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "EPL2000", Message = $"不支持的源语言：{request.Language}" } } };
        if (!TryGetTargetFrameworkMajor(request.TargetFramework, out int targetFrameworkMajor))
            return new BuildResponse { Messages = { new CompileMessage { Severity = "Error", Code = "EPL2006", Message = $"不支持的目标框架：{request.TargetFramework}（需要 net8.0 或更高版本）。" } } };

        var resp = new BuildResponse();
        List<FormDefinition> forms = request.Forms is { Count: > 0 }
            ? request.Forms
            : request.Form is null ? new List<FormDefinition>() : new List<FormDefinition> { request.Form };
        string mainFormName = string.IsNullOrWhiteSpace(request.MainFormName) ? "MainForm" : request.MainFormName;
        List<(string SourcePath, string RelativePath)>? formIcons = PrepareFormIcons(request, forms, resp);
        if (formIcons is null) return resp;

        // ① 解析所有窗体代码页；符号合并到项目作用域，但跨页使用必须显式声明引用。
        List<SourceFile> sourceFiles = request.Sources is { Count: > 0 }
            ? request.Sources
            : new List<SourceFile> { new() { FilePath = request.SourceFilePath ?? "", Source = request.Source } };
        var topLevel = new List<AstNode>();
        var functions = new List<FuncDeclNode>();
        var classes = new List<ClassDeclNode>();
        var interfaces = new List<InterfaceDeclNode>();
        var enums = new List<EnumDeclNode>();
        var functionSourcePaths = new Dictionary<string, string>(StringComparer.Ordinal);
        var typeSourcePaths = new Dictionary<string, string>(StringComparer.Ordinal);
        var sourceImportsByPath = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var globalVariableSourcePaths = new Dictionary<string, string>(StringComparer.Ordinal);
        var parseDiagnostics = new List<(ParseException Diagnostic, string FilePath, string Code)>();
        foreach (SourceFile sourceFile in sourceFiles)
        {
            var lexer = new Lexer(sourceFile.Source);
            List<Token> tokens = lexer.TokenizeRecovering();
            var parser = new Parser(tokens);
            ProgramNode parsed = parser.ParseProgramRecovering();
            sourceImportsByPath[sourceFile.FilePath] = parsed.UsingDirectives?.ToArray() ?? Array.Empty<string>();
            IEnumerable<VarDeclNode> topLevelVariables = parsed.TopLevel.SelectMany(node => node switch
            {
                VarDeclNode declaration => new[] { declaration },
                VariableDeclarationGroupNode group => group.Declarations,
                _ => Enumerable.Empty<VarDeclNode>(),
            });
            foreach (VarDeclNode declaration in topLevelVariables.Where(variable => variable.IsStatic))
                globalVariableSourcePaths[declaration.Name] = sourceFile.FilePath;
            topLevel.AddRange(parsed.TopLevel);
            functions.AddRange(parsed.Funcs);
            classes.AddRange(parsed.Classes ?? new List<ClassDeclNode>());
            interfaces.AddRange(parsed.Interfaces ?? new List<InterfaceDeclNode>());
            enums.AddRange(parsed.Enums ?? new List<EnumDeclNode>());
            foreach (FuncDeclNode function in parsed.Funcs)
                functionSourcePaths[function.Name] = sourceFile.FilePath;
            foreach (ClassDeclNode declaration in parsed.Classes ?? new List<ClassDeclNode>())
                typeSourcePaths[$"class:{declaration.Name}"] = sourceFile.FilePath;
            foreach (InterfaceDeclNode declaration in parsed.Interfaces ?? new List<InterfaceDeclNode>())
                typeSourcePaths[$"interface:{declaration.Name}"] = sourceFile.FilePath;
            foreach (EnumDeclNode declaration in parsed.Enums ?? new List<EnumDeclNode>())
                typeSourcePaths[$"enum:{declaration.Name}"] = sourceFile.FilePath;
            parseDiagnostics.AddRange(lexer.Diagnostics.Select(diagnostic => (diagnostic, sourceFile.FilePath, "EPL1000")));
            parseDiagnostics.AddRange(parser.Diagnostics.Select(diagnostic => (diagnostic, sourceFile.FilePath, "EPL1001")));
        }
        if (parseDiagnostics.Count > 0)
        {
            resp.Messages.AddRange(parseDiagnostics
                .OrderBy(item => item.Diagnostic.Line)
                .ThenBy(item => item.Diagnostic.Column)
                .Select(item => new CompileMessage
                {
                    Severity = "Error",
                    Code = item.Code,
                    Message = item.Diagnostic.Message,
                    FilePath = item.FilePath,
                    Line = item.Diagnostic.Line,
                    Column = item.Diagnostic.Column,
                }));
            return resp;
        }
        ProgramNode program = new(topLevel, functions, 1, 1, classes, interfaces, enums);
        var formSourcePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (FormDefinition form in forms)
        {
            SourceFile? sourceFile = sourceFiles.FirstOrDefault(source =>
                Path.GetFileNameWithoutExtension(source.FilePath).Equals(form.Name, StringComparison.OrdinalIgnoreCase));
            if (sourceFile is not null && !formSourcePaths.ContainsKey(form.Name))
                formSourcePaths.Add(form.Name, sourceFile.FilePath);
        }
        string? mainSourcePath = sourceFiles.FirstOrDefault(source =>
            string.Equals(source.FilePath, request.SourceFilePath, StringComparison.OrdinalIgnoreCase))?.FilePath
            ?? sourceFiles[0].FilePath;

        // ② 转译 → C#，带 .e 行号映射
        TranspileResult t;
        try
        {
            t = new CSharpTranspiler(request.Debugging).Transpile(program, forms, mainFormName, mainSourcePath,
                functionSourcePaths, typeSourcePaths, libraryMode: request.OutputType == "library",
                sourceImportsByPath, formSourcePaths, globalVariableSourcePaths);
        }
        catch (TranspileException ex)
        {
            resp.Messages.Add(new CompileMessage
            {
                Severity = "Error", Code = "EPL3001", Message = ex.Message,
                FilePath = ex.FilePath, Line = ex.Line, Column = ex.Column,
            });
            return resp;
        }
        catch (InvalidOperationException ex)
        {
            resp.Messages.Add(new CompileMessage { Severity = "Error", Code = "EPL3001", Message = ex.Message });
            return resp;
        }
        resp.GeneratedCSharp = t.CSharp;

        // ④ Roslyn 编译
        string? runtimeDir = FindRuntimeDir(request.RuntimeDir, request.Platform, targetFrameworkMajor);
        if (runtimeDir is null)
        {
            resp.Messages.Add(new CompileMessage
            {
                Severity = "Error", Code = "EPL2001",
                Message = $"未找到 {request.TargetFramework} {request.Platform} 位运行时；请安装对应架构和版本的 .NET Runtime 后再编译运行。"
            });
            return resp;
        }

        string? referenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.NETCore.App.Ref", targetFrameworkMajor);
        if (referenceDir is null)
        {
            resp.Messages.Add(new CompileMessage { Severity = "Error", Code = "EPL2008", Message = $"未找到 {request.TargetFramework} 的 .NET targeting pack（参考程序集）；请安装对应 .NET SDK/Targeting Pack。" });
            return resp;
        }
        var references = Directory.GetFiles(referenceDir, "*.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();

        string? desktopRuntimeDir = null;
        string? aspNetCoreRuntimeDir = null;
        if (request.OutputType == "web")
        {
            aspNetCoreRuntimeDir = FindSharedFrameworkDir(runtimeDir, "Microsoft.AspNetCore.App", targetFrameworkMajor);
            if (aspNetCoreRuntimeDir is null)
            {
                resp.Messages.Add(new CompileMessage { Severity = "Error", Code = "EPL2013", Message = $"未找到与 {request.TargetFramework} 匹配的 ASP.NET Core Runtime，无法生成网页应用。" });
                return resp;
            }
            string? aspNetCoreReferenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.AspNetCore.App.Ref", targetFrameworkMajor);
            if (aspNetCoreReferenceDir is null)
            {
                resp.Messages.Add(new CompileMessage { Severity = "Error", Code = "EPL2014", Message = $"未找到 {request.TargetFramework} 的 ASP.NET Core targeting pack；请安装对应 .NET SDK。" });
                return resp;
            }
            references.AddRange(Directory.GetFiles(aspNetCoreReferenceDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }

        if (forms.Count > 0)
        {
            desktopRuntimeDir = FindDesktopRuntimeDir(runtimeDir, targetFrameworkMajor);
            if (desktopRuntimeDir is null)
            {
                resp.Messages.Add(new CompileMessage
                {
                    Severity = "Error", Code = "EPL2002",
                    Message = $"未找到与 {request.TargetFramework} 匹配的 Windows Desktop Runtime，无法生成窗体程序。"
                });
                return resp;
            }
            string? desktopReferenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.WindowsDesktop.App.Ref", targetFrameworkMajor);
            if (desktopReferenceDir is null)
            {
                resp.Messages.Add(new CompileMessage { Severity = "Error", Code = "EPL2009", Message = $"未找到 {request.TargetFramework} 的 Windows Desktop targeting pack；无法编译窗体程序。" });
                return resp;
            }
            references.AddRange(Directory.GetFiles(desktopReferenceDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }

        if (!string.IsNullOrEmpty(request.RuntimeDllPath) && File.Exists(request.RuntimeDllPath))
            references.Add(MetadataReference.CreateFromFile(request.RuntimeDllPath));
        if (!TryAddAssemblyReferences(request, references, resp, "EPL2011", out List<string> assemblyReferencePaths))
            return resp;
        if (!TryAddNuGetPackageReferences(request, references, resp, "EPL2015"))
            return resp;

        string generatedSource = t.CSharp;
        var tree = CSharpSyntaxTree.ParseText(SourceText.From(generatedSource, Encoding.UTF8),
            new CSharpParseOptions(LanguageVersion.Latest), path: request.SourceFilePath ?? "EPL-generated.cs");
        var compilation = CSharpCompilation.Create(
            assemblyName: Path.GetFileNameWithoutExtension(request.OutputExePath),
            syntaxTrees: new[] { tree },
            references: references,
            options: new CSharpCompilationOptions(
                request.OutputType == "library"
                    ? OutputKind.DynamicallyLinkedLibrary
                    : forms.Count == 0 ? OutputKind.ConsoleApplication : OutputKind.WindowsApplication,
                optimizationLevel: OptimizationLevel.Debug,
                deterministic: true,
                allowUnsafe: t.RequiresUnsafe,
                platform: GetRoslynPlatform(request.Platform),
                nullableContextOptions: ResolveNullableContext(request)));

        using (var ms = new MemoryStream())
        using (var pdb = request.Debugging ? new MemoryStream() : null)
        {
            EmitResult emit = pdb is null
                ? compilation.Emit(ms)
                : compilation.Emit(ms, pdbStream: pdb,
                    options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
            if (emit.Success)
            {
                bool usesDatabaseTable = forms.Any(form => form.Controls.Any(control => control.Type == "DatabaseTable"));
                if (usesDatabaseTable)
                {
                    string runtimeOutputDirectory = string.IsNullOrWhiteSpace(request.RuntimeDllPath)
                        ? ""
                        : Path.GetDirectoryName(request.RuntimeDllPath)!;
                    string[] requiredSqliteFiles =
                    {
                        "Microsoft.Data.Sqlite.dll",
                        "SQLitePCLRaw.batteries_v2.dll",
                        "SQLitePCLRaw.core.dll",
                        "SQLitePCLRaw.provider.e_sqlite3.dll",
                        Path.Combine("runtimes", $"win-{request.Platform}", "native", "e_sqlite3.dll"),
                    };
                    string? missingSqliteFile = requiredSqliteFiles.FirstOrDefault(relativePath =>
                        !File.Exists(Path.Combine(runtimeOutputDirectory, relativePath)));
                    if (missingSqliteFile is not null)
                    {
                        resp.Messages.Add(new CompileMessage
                        {
                            Severity = "Error",
                            Code = "EPL2005",
                            Message = $"缺少 SQLite 运行时依赖：{missingSqliteFile}。请通过 NuGet 还原 SQLite 包后重新生成。",
                        });
                        return resp;
                    }
                }

                Directory.CreateDirectory(Path.GetDirectoryName(request.OutputExePath)!);
                File.WriteAllBytes(request.OutputExePath, ms.ToArray());
                if (pdb is not null)
                    File.WriteAllBytes(Path.ChangeExtension(request.OutputExePath, ".pdb"), pdb.ToArray());

                if (request.OutputType != "library" &&
                    !TryApplyExecutableIcon(request, request.OutputExePath, resp,
                        GetMainFormIconPath(forms, formIcons, mainFormName)))
                    return resp;

                if (request.OutputType != "library")
                {
                    // runtimeconfig.json：框架依赖，rollForward 放宽补丁版本
                    // 文件名约定：app 名去扩展名 → sample.exe ⇒ sample.runtimeconfig.json
                    string version = Path.GetFileName(runtimeDir); // 如 8.0.34
                    string rcPath = Path.ChangeExtension(request.OutputExePath, ".runtimeconfig.json");
                    object[] frameworks = request.OutputType == "web"
                        ? new object[]
                        {
                            new { name = "Microsoft.NETCore.App", version },
                            new { name = "Microsoft.AspNetCore.App", version = Path.GetFileName(aspNetCoreRuntimeDir!) },
                        }
                        : forms.Count == 0
                            ? new object[] { new { name = "Microsoft.NETCore.App", version } }
                            : new object[]
                            {
                                new { name = "Microsoft.NETCore.App", version },
                                new { name = "Microsoft.WindowsDesktop.App", version = Path.GetFileName(desktopRuntimeDir!) },
                            };
                    File.WriteAllText(rcPath, JsonSerializer.Serialize(new
                    {
                        runtimeOptions = new
                        {
                            tfm = request.TargetFramework,
                            rollForward = "LatestMinor",
                            frameworks,
                        },
                    }, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
                    resp.RuntimeConfigPath = rcPath;
                    resp.RuntimeHostPath = GetDotnetHostPath(runtimeDir);
                }

                // 复制 EplStudio.Runtime.dll 到输出目录
                if (!TryCopyAssemblyReferences(assemblyReferencePaths, request.OutputExePath, resp, "EPL2010"))
                    return resp;

                if (!string.IsNullOrEmpty(request.RuntimeDllPath) && File.Exists(request.RuntimeDllPath))
                {
                    string dest = Path.Combine(Path.GetDirectoryName(request.OutputExePath)!,
                        Path.GetFileName(request.RuntimeDllPath));
                    if (!string.Equals(Path.GetFullPath(dest), Path.GetFullPath(request.RuntimeDllPath),
                            StringComparison.OrdinalIgnoreCase))
                        File.Copy(request.RuntimeDllPath, dest, overwrite: true);

                    string runtimeOutputDirectory = Path.GetDirectoryName(request.RuntimeDllPath)!;
                    string outputDirectory = Path.GetDirectoryName(request.OutputExePath)!;
                    foreach (string dependencyPath in Directory.EnumerateFiles(runtimeOutputDirectory, "*", SearchOption.TopDirectoryOnly))
                    {
                        string dependencyName = Path.GetFileName(dependencyPath);
                        if (!dependencyName.Equals("Microsoft.Data.Sqlite.dll", StringComparison.OrdinalIgnoreCase) &&
                            !dependencyName.StartsWith("SQLitePCLRaw.", StringComparison.OrdinalIgnoreCase)) continue;
                        string dependencyTarget = Path.Combine(outputDirectory, dependencyName);
                        if (!string.Equals(Path.GetFullPath(dependencyTarget), Path.GetFullPath(dependencyPath), StringComparison.OrdinalIgnoreCase))
                            File.Copy(dependencyPath, dependencyTarget, overwrite: true);
                    }

                    string nativeRelativePath = Path.Combine("runtimes", $"win-{request.Platform}", "native", "e_sqlite3.dll");
                    string nativeSourcePath = Path.Combine(runtimeOutputDirectory, nativeRelativePath);
                    if (File.Exists(nativeSourcePath))
                    {
                        string nativeTargetPath = Path.Combine(outputDirectory, nativeRelativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(nativeTargetPath)!);
                        File.Copy(nativeSourcePath, nativeTargetPath, overwrite: true);
                    }
                }
                bool usesCanBus = forms.Any(form => form.Controls.Any(control => control.Type == "CanBus"));
                if (!RuntimeDependencyAssetCopier.TryCopy(request, resp, "EPL2018", usesCanBus))
                    return resp;

                string resourceRoot = string.IsNullOrWhiteSpace(request.ProjectDirectory)
                    ? ""
                    : Path.Combine(request.ProjectDirectory, "resources");
                if (forms.Count > 0 && resourceRoot.Length > 0 && Directory.Exists(resourceRoot))
                {
                    string outputResourceRoot = Path.Combine(Path.GetDirectoryName(request.OutputExePath)!, "resources");
                    foreach (string sourceFile in Directory.EnumerateFiles(resourceRoot, "*", SearchOption.AllDirectories))
                    {
                        string relativePath = Path.GetRelativePath(resourceRoot, sourceFile);
                        string targetFile = Path.Combine(outputResourceRoot, relativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                        File.Copy(sourceFile, targetFile, overwrite: true);
                    }
                }
                if (request.OutputType == "web" && !TryCopyWebRoot(request.ProjectDirectory, request.OutputExePath, resp))
                    return resp;
                if (!NuGetRuntimeAssetCopier.TryCopy(request, resp, "EPL2017"))
                    return resp;
                if (!TryCopyNuGetDepsFile(request, resp, "EPL2016"))
                    return resp;
                if (!TryMergeRuntimeDependenciesIntoDepsFile(request, resp, "EPL2019"))
                    return resp;

                foreach ((string sourcePath, string relativePath) in formIcons)
                {
                    string targetPath = Path.Combine(Path.GetDirectoryName(request.OutputExePath)!, relativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                    File.Copy(sourcePath, targetPath, overwrite: true);
                }

                resp.Ok = true;
                resp.ExePath = request.OutputExePath;
                return resp;
            }

            // 编译失败：把 Roslyn Diagnostic 映射回 .e 行号
            foreach (Diagnostic d in emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                int genLine = 0, genCol = 0;
                if (d.Location.IsInSource)
                {
                    var lp = d.Location.GetLineSpan().StartLinePosition;
                    genLine = lp.Line + 1;
                    genCol = lp.Character + 1;
                }
                int srcLine = genLine > 0 && genLine <= t.SourceLineByGeneratedLine.Length
                    ? t.SourceLineByGeneratedLine[genLine - 1] : 0;
                string? sourceFilePath = genLine > 0 && genLine <= t.SourceFilePathByGeneratedLine.Length
                    ? t.SourceFilePathByGeneratedLine[genLine - 1] : request.SourceFilePath;
                int srcColumn = genLine > 0 && genLine <= t.SourceColumnByGeneratedLine.Length
                    ? t.SourceColumnByGeneratedLine[genLine - 1] : 0;
                bool hasSourceLocation = srcLine > 0;
                string message = d.GetMessage(DiagnosticCulture);
                if (!hasSourceLocation && genLine > 0)
                    message = $"生成的 C# 第 {genLine} 行、第 {genCol} 列：{message}";
                resp.Messages.Add(new CompileMessage
                {
                    Severity = "Error",
                    Code = d.Id,
                    Message = message,
                    FilePath = hasSourceLocation ? sourceFilePath : null,
                    Line = srcLine,
                    Column = hasSourceLocation ? srcColumn : 0,
                });
            }
        }
        return resp;
    }

    private static string NormalizePlatform(string? platform) => platform?.Trim().ToLowerInvariant() switch
    {
        "x86" => "x86",
        "x64" => "x64",
        _ => "",
    };

    private static Platform GetRoslynPlatform(string platform) => platform switch
    {
        "x86" => Platform.X86,
        "x64" => Platform.X64,
        _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "目标平台必须为 x86 或 x64。"),
    };

    /// <summary>
    /// Resolve the C# nullable reference type context.
    /// When the project does not declare one explicitly, only the annotation context is enabled:
    /// string? and friends become legal (no CS8632) without turning on nullable analysis warnings
    /// (no new CS86xx diagnostics for existing code). Explicit settings from MSBuild still win.
    /// </summary>
    private static NullableContextOptions ResolveNullableContext(BuildRequest request)
    {
        string? setting = request.CSharpNullable?.Trim();
        if (string.IsNullOrEmpty(setting))
            return NullableContextOptions.Annotations;
        return setting.ToLowerInvariant() switch
        {
            "enable" => NullableContextOptions.Enable,
            "warnings" => NullableContextOptions.Warnings,
            "annotations" => NullableContextOptions.Annotations,
            "disable" => NullableContextOptions.Disable,
            _ => NullableContextOptions.Annotations,
        };
    }

    private static List<(string SourcePath, string RelativePath)>? PrepareFormIcons(
        BuildRequest request, List<FormDefinition> forms, BuildResponse response)
    {
        var icons = new List<(string SourcePath, string RelativePath)>();
        string baseDirectory = !string.IsNullOrWhiteSpace(request.ProjectDirectory)
            ? request.ProjectDirectory
            : Path.GetDirectoryName(request.SourceFilePath) ?? Environment.CurrentDirectory;

        string defaultIconPath = GetDefaultIconPath(request);
        for (int index = 0; index < forms.Count; index++)
        {
            FormDefinition form = forms[index];
            if (string.IsNullOrWhiteSpace(form.IconPath))
            {
                if (!File.Exists(defaultIconPath))
                {
                    response.Messages.Add(new CompileMessage
                    {
                        Severity = "Error",
                        Code = "EPL3010",
                        Message = $"找不到默认窗体图标：{defaultIconPath}",
                    });
                    return null;
                }

                const string defaultRelativePath = "resources/Icons/EplStudio.ico";
                icons.Add((defaultIconPath, defaultRelativePath));
                form.IconPath = defaultRelativePath;
                continue;
            }
            if (!string.Equals(Path.GetExtension(form.IconPath), ".ico", StringComparison.OrdinalIgnoreCase))
            {
                response.Messages.Add(new CompileMessage
                {
                    Severity = "Error",
                    Code = "EPL3002",
                    Message = $"窗体“{form.Name}”的图标必须是 .ico 文件：{form.IconPath}"
                });
                return null;
            }

            string sourcePath = Path.GetFullPath(Path.IsPathRooted(form.IconPath)
                ? form.IconPath
                : Path.Combine(baseDirectory, form.IconPath));
            if (!File.Exists(sourcePath))
            {
                response.Messages.Add(new CompileMessage
                {
                    Severity = "Error",
                    Code = "EPL3002",
                    Message = $"找不到窗体“{form.Name}”的 ICO 图标：{sourcePath}"
                });
                return null;
            }

            using (var stream = File.OpenRead(sourcePath))
            {
                byte[] header = new byte[6];
                if (stream.Read(header, 0, header.Length) != header.Length ||
                    header[0] != 0 || header[1] != 0 || header[2] != 1 || header[3] != 0 ||
                    header[4] == 0 && header[5] == 0)
                {
                    response.Messages.Add(new CompileMessage
                    {
                        Severity = "Error",
                        Code = "EPL3002",
                        Message = $"窗体“{form.Name}”的 ICO 文件无效：{sourcePath}"
                    });
                    return null;
                }
            }

            string fileName = $"form-{index + 1}-{Path.GetFileName(sourcePath)}";
            string relativePath = Path.Combine("resources", "Icons", fileName).Replace(Path.DirectorySeparatorChar, '/');
            icons.Add((sourcePath, relativePath));
            form.IconPath = relativePath;
        }

        return icons;
    }

    private static BuildResponse CompileCSharp(BuildRequest request)
    {
        var response = new BuildResponse();
        if (!TryGetTargetFrameworkMajor(request.TargetFramework, out int targetFrameworkMajor))
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2006", Message = $"不支持的目标框架：{request.TargetFramework}（需要 net8.0 或更高版本）。" });
            return response;
        }
        string? runtimeDir = FindRuntimeDir(request.RuntimeDir, request.Platform, targetFrameworkMajor);
        if (runtimeDir is null)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2001", Message = $"未找到 {request.TargetFramework} {request.Platform} 位运行时；请安装对应架构和版本的 .NET Runtime 后再编译运行。" });
            return response;
        }

        string? referenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.NETCore.App.Ref", targetFrameworkMajor);
        if (referenceDir is null)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2008", Message = $"未找到 {request.TargetFramework} 的 .NET targeting pack（参考程序集）；请安装对应 .NET SDK/Targeting Pack。" });
            return response;
        }
        var references = Directory.GetFiles(referenceDir, "*.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
        string? desktopRuntimeDir = null;
        bool isWindow = string.Equals(request.OutputType, "window", StringComparison.OrdinalIgnoreCase);
        bool isWeb = string.Equals(request.OutputType, "web", StringComparison.OrdinalIgnoreCase);
        bool isLibrary = string.Equals(request.OutputType, "library", StringComparison.OrdinalIgnoreCase);
        string? aspNetCoreRuntimeDir = null;
        if (isWeb)
        {
            aspNetCoreRuntimeDir = FindSharedFrameworkDir(runtimeDir, "Microsoft.AspNetCore.App", targetFrameworkMajor);
            if (aspNetCoreRuntimeDir is null)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2012", Message = $"未找到与 {request.TargetFramework} 匹配的 ASP.NET Core Runtime，无法生成网页应用。" });
                return response;
            }
            string? aspNetCoreReferenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.AspNetCore.App.Ref", targetFrameworkMajor);
            if (aspNetCoreReferenceDir is null)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2013", Message = $"未找到 {request.TargetFramework} 的 ASP.NET Core targeting pack；请安装对应 .NET SDK。" });
                return response;
            }
            references.AddRange(Directory.GetFiles(aspNetCoreReferenceDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }
        if (isWindow)
        {
            desktopRuntimeDir = FindDesktopRuntimeDir(runtimeDir, targetFrameworkMajor);
            if (desktopRuntimeDir is null)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2002", Message = $"未找到与 {request.TargetFramework} 匹配的 Windows Desktop Runtime，无法生成 WPF 程序。" });
                return response;
            }
            string? desktopReferenceDir = FindReferenceAssemblyDir(runtimeDir, "Microsoft.WindowsDesktop.App.Ref", targetFrameworkMajor);
            if (desktopReferenceDir is null)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2009", Message = $"未找到 {request.TargetFramework} 的 Windows Desktop targeting pack；无法编译 WPF 程序。" });
                return response;
            }
            references.AddRange(Directory.GetFiles(desktopReferenceDir, "*.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
        }

        if (!string.IsNullOrWhiteSpace(request.RuntimeDllPath))
        {
            if (!File.Exists(request.RuntimeDllPath))
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2003", Message = $"EplStudio runtime library was not found: {request.RuntimeDllPath}" });
                return response;
            }
            references.Add(MetadataReference.CreateFromFile(request.RuntimeDllPath));
        }
        if (!TryAddAssemblyReferences(request, references, response, "CS2010", out List<string> assemblyReferencePaths))
            return response;
        if (!TryAddNuGetPackageReferences(request, references, response, "CS2015"))
            return response;

        string source = request.Source;
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        string entryPath = string.IsNullOrWhiteSpace(request.SourceFilePath) ? "" : Path.GetFullPath(request.SourceFilePath);
        string entrySourcePath = request.SourceFilePath ?? "source.cs";
        var sourceFiles = new List<(string Text, string Path)> { (source, entrySourcePath) };
        if (!string.IsNullOrWhiteSpace(request.ProjectDirectory) && Directory.Exists(request.ProjectDirectory))
        {
            foreach (string file in EnumerateAdditionalCSharpFiles(request.ProjectDirectory))
            {
                if (entryPath.Length > 0 && string.Equals(Path.GetFullPath(file), entryPath, StringComparison.OrdinalIgnoreCase))
                    continue;
                string additionalSource = File.ReadAllText(file, Encoding.UTF8);
                sourceFiles.Add((additionalSource, file));
            }
        }

        // 设计器代码必须在收集完所有 code-behind 源码之后生成：生成器需要知道窗体 partial
        // 类里实际声明了哪些实例方法，才能只为已实现的事件处理器生成绑定。设计器双击控件时
        // 会把 ClickHandler 写成 EplStudio_<控件名>_Click 并插入一个静态类空方法；若盲目生成
        // this.X() 就会引用不存在的方法，触发 CS1061。
        if (isWindow && request.Forms.Count > 0)
        {
            HashSet<string> codeBehindMethods = CollectDesignerFormMethods(request.Forms, sourceFiles, parseOptions);
            string designerSource = DesignerFormCodeGenerator.Generate(
                request.Forms, codeBehindMethods, out IReadOnlyList<string> missingHandlers);
            sourceFiles.Add((designerSource, "Designer.g.cs"));
            foreach (string entry in missingHandlers)
                response.Messages.Add(new CompileMessage
                {
                    Severity = "Warning",
                    Code = "EPLDESIGN1",
                    Message = $"设计器事件处理器 {entry} 尚未在窗体 code-behind 中实现，本次未连接该事件，控件不会响应；请在该窗体的 partial 类中添加 private void 方法后重新构建。"
                });
        }

        // WPF 窗口要求入口线程为 STA。顶层语句由 Roslyn 合成 <Main>$，不带 [STAThread]，
        // 运行到 Window 构造会抛 InvalidOperationException；这里把纯顶层语句入口补成显式
        // [STAThread] Main。已有显式入口/线程模型或复杂结构时守卫一律不改写。
        if (isWindow)
        {
            for (int index = 0; index < sourceFiles.Count; index++)
            {
                (string text, string path) = sourceFiles[index];
                if (string.Equals(path, "Designer.g.cs", StringComparison.Ordinal)) continue;
                if (!CSharpWindowEntryPointGuard.TryWrapWithStaThread(text, path, out string wrapped)) continue;
                sourceFiles[index] = (wrapped, path);
                break; // C# 只允许一个编译单元含顶层语句。
            }
        }

        var syntaxTrees = sourceFiles
            .Select(file => CSharpSyntaxTree.ParseText(SourceText.From(file.Text, Encoding.UTF8), parseOptions,
                path: file.Path))
            .ToList();
        var compilation = CSharpCompilation.Create(
            Path.GetFileNameWithoutExtension(request.OutputExePath),
            syntaxTrees, references,
            new CSharpCompilationOptions(isLibrary
                    ? OutputKind.DynamicallyLinkedLibrary
                    : isWindow ? OutputKind.WindowsApplication : OutputKind.ConsoleApplication,
                optimizationLevel: OptimizationLevel.Debug, deterministic: true, allowUnsafe: true,
                platform: GetRoslynPlatform(request.Platform),
                nullableContextOptions: ResolveNullableContext(request)));
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputExePath)!);
        using var stream = new FileStream(request.OutputExePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var pdb = request.Debugging
            ? new FileStream(Path.ChangeExtension(request.OutputExePath, ".pdb"), FileMode.Create, FileAccess.Write, FileShare.None)
            : null;
        EmitResult emit = pdb is null
            ? compilation.Emit(stream)
            : compilation.Emit(stream, pdbStream: pdb,
                options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
        if (!emit.Success)
        {
            stream.Dispose();
            File.Delete(request.OutputExePath);
            foreach (Diagnostic diagnostic in emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                var position = diagnostic.Location.IsInSource ? diagnostic.Location.GetLineSpan().StartLinePosition : default;
                response.Messages.Add(new CompileMessage
                {
                    Severity = "Error", Code = diagnostic.Id,                    Message = diagnostic.GetMessage(DiagnosticCulture),
                    FilePath = diagnostic.Location.SourceTree?.FilePath,
                    Line = diagnostic.Location.IsInSource ? position.Line + 1 : 0,
                    Column = diagnostic.Location.IsInSource ? position.Character + 1 : 0,
                });
            }
            return response;
        }

        stream.Dispose();
        if (!isLibrary && !TryApplyExecutableIcon(request, request.OutputExePath, response))
            return response;

        string? runtimeConfig = null;
        if (!isLibrary)
        {
            string version = Path.GetFileName(runtimeDir);
            string? desktopVersion = isWindow ? Path.GetFileName(desktopRuntimeDir!) : null;
            object[] frameworks = isWeb
                ? new object[]
                {
                    new { name = "Microsoft.NETCore.App", version },
                    new { name = "Microsoft.AspNetCore.App", version = Path.GetFileName(aspNetCoreRuntimeDir!) },
                }
                : isWindow
                    ? new object[] { new { name = "Microsoft.NETCore.App", version }, new { name = "Microsoft.WindowsDesktop.App", version = desktopVersion } }
                    : new object[] { new { name = "Microsoft.NETCore.App", version } };
            runtimeConfig = Path.ChangeExtension(request.OutputExePath, ".runtimeconfig.json");
            File.WriteAllText(runtimeConfig, JsonSerializer.Serialize(new
            {
                runtimeOptions = new { tfm = request.TargetFramework, rollForward = "LatestMinor", frameworks },
            }, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        if (!TryCopyAssemblyReferences(assemblyReferencePaths, request.OutputExePath, response, "CS2011"))
            return response;
        if (!string.IsNullOrWhiteSpace(request.RuntimeDllPath) && File.Exists(request.RuntimeDllPath))
        {
            string runtimeCopy = Path.Combine(Path.GetDirectoryName(request.OutputExePath)!, Path.GetFileName(request.RuntimeDllPath));
            if (!string.Equals(Path.GetFullPath(runtimeCopy), Path.GetFullPath(request.RuntimeDllPath), StringComparison.OrdinalIgnoreCase))
                File.Copy(request.RuntimeDllPath, runtimeCopy, overwrite: true);
        }
        bool usesCanBus = syntaxTrees.Any(tree => tree.GetText().ToString().Contains("CanBusComponent", StringComparison.Ordinal));
        if (!RuntimeDependencyAssetCopier.TryCopy(request, response, "CS2018", usesCanBus))
            return response;
        if (isWeb && !TryCopyWebRoot(request.ProjectDirectory, request.OutputExePath, response))
            return response;
        if (!NuGetRuntimeAssetCopier.TryCopy(request, response, "CS2017"))
            return response;
        if (!TryCopyNuGetDepsFile(request, response, "CS2016"))
            return response;
        if (!TryMergeRuntimeDependenciesIntoDepsFile(request, response, "CS2019"))
            return response;
        response.Ok = true;
        response.ExePath = request.OutputExePath;
        response.RuntimeConfigPath = runtimeConfig;
        response.RuntimeHostPath = isLibrary ? null : GetDotnetHostPath(runtimeDir);
        return response;
    }

    private static bool TryAddAssemblyReferences(BuildRequest request, List<MetadataReference> references,
        BuildResponse response, string code, out List<string> assemblyReferencePaths)
    {
        assemblyReferencePaths = new List<string>();
        var seenPaths = references.OfType<PortableExecutableReference>()
            .Where(reference => !string.IsNullOrWhiteSpace(reference.FilePath))
            .Select(reference => Path.GetFullPath(reference.FilePath!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.RuntimeDllPath) && File.Exists(request.RuntimeDllPath))
            fileNames.Add(Path.GetFileName(request.RuntimeDllPath));
        foreach (string configuredPath in request.AssemblyReferences ?? new List<string>())
        {
            try
            {
                string fullPath = Path.GetFullPath(Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(request.ProjectDirectory ?? Environment.CurrentDirectory, configuredPath));
                if (!File.Exists(fullPath))
                {
                    response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"找不到托管程序集引用：{configuredPath}" });
                    return false;
                }
                if (!seenPaths.Add(fullPath)) continue;
                if (string.Equals(Path.GetFileName(fullPath), Path.GetFileName(request.OutputExePath), StringComparison.OrdinalIgnoreCase))
                {
                    response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"程序集引用“{configuredPath}”与当前生成文件同名。" });
                    return false;
                }
                if (!fileNames.Add(Path.GetFileName(fullPath)))
                {
                    response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"多个托管程序集引用具有相同文件名“{Path.GetFileName(fullPath)}”，无法安全复制到输出目录。" });
                    return false;
                }
                references.Add(MetadataReference.CreateFromFile(fullPath));
                assemblyReferencePaths.Add(fullPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or BadImageFormatException or System.IO.FileLoadException)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"无法读取托管程序集引用“{configuredPath}”：{ex.Message}" });
                return false;
            }
        }
        return true;
    }

    private static bool TryAddProjectMetadataReferences(BuildRequest request, List<MetadataReference> references,
        BuildResponse response)
    {
        var seenPaths = references.OfType<PortableExecutableReference>()
            .Where(reference => !string.IsNullOrWhiteSpace(reference.FilePath))
            .Select(reference => Path.GetFullPath(reference.FilePath!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string referencePath in request.ProjectMetadataReferences ?? new List<string>())
        {
            try
            {
                string fullPath = Path.GetFullPath(Path.IsPathRooted(referencePath)
                    ? referencePath
                    : Path.Combine(request.ProjectDirectory ?? Environment.CurrentDirectory, referencePath));
                if (!File.Exists(fullPath))
                {
                    response.Messages.Add(new CompileMessage
                    {
                        Severity = "Error",
                        Code = "CS2011",
                        Message = $"MSBuild 解析的程序集引用不存在：{referencePath}",
                    });
                    return false;
                }
                if (seenPaths.Add(fullPath)) references.Add(MetadataReference.CreateFromFile(fullPath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or BadImageFormatException or System.IO.FileLoadException)
            {
                response.Messages.Add(new CompileMessage
                {
                    Severity = "Error",
                    Code = "CS2011",
                    Message = $"无法加载 MSBuild 程序集引用“{referencePath}”：{ex.Message}",
                });
                return false;
            }
        }
        return true;
    }

    private static bool TryAddNuGetPackageReferences(BuildRequest request, List<MetadataReference> references,
        BuildResponse response, string code, List<string>? documentationPaths = null)
    {
        if (request.NuGetPackages is not { Count: > 0 }) return true;
        if (string.IsNullOrWhiteSpace(request.NuGetAssetsFilePath) || !File.Exists(request.NuGetAssetsFilePath))
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = "NuGet package assets file is missing; restore project packages before building." });
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(request.NuGetAssetsFilePath, Encoding.UTF8));
            JsonElement root = document.RootElement;
            JsonElement targets = root.GetProperty("targets");
            JsonProperty[] availableTargets = targets.EnumerateObject().ToArray();
            JsonProperty target = availableTargets.FirstOrDefault(item =>
                string.Equals(item.Name, request.TargetFramework, StringComparison.OrdinalIgnoreCase) ||
                item.Name.EndsWith("Version=v" + request.TargetFramework[3..], StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(target.Name) && availableTargets.Length == 1)
                target = availableTargets[0];
            if (string.IsNullOrEmpty(target.Name))
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"NuGet assets do not contain a target for {request.TargetFramework}." });
                return false;
            }

            var packageFolders = root.GetProperty("packageFolders").EnumerateObject()
                .Select(folder => folder.Name).ToArray();
            JsonElement libraries = root.GetProperty("libraries");
            var existingFileNames = references.OfType<PortableExecutableReference>()
                .Where(reference => !string.IsNullOrWhiteSpace(reference.FilePath))
                .Select(reference => Path.GetFileName(reference.FilePath!))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty library in target.Value.EnumerateObject())
            {
                if (!libraries.TryGetProperty(library.Name, out JsonElement libraryMetadata) ||
                    !libraryMetadata.TryGetProperty("type", out JsonElement type) || type.GetString() != "package" ||
                    !libraryMetadata.TryGetProperty("path", out JsonElement packagePathElement) ||
                    !library.Value.TryGetProperty("compile", out JsonElement compileAssets)) continue;
                string packagePath = packagePathElement.GetString() ?? "";
                foreach (JsonProperty asset in compileAssets.EnumerateObject())
                {
                    if (asset.Name.EndsWith("/_._", StringComparison.Ordinal) || asset.Name.Equals("_._", StringComparison.Ordinal)) continue;
                    string? assemblyPath = packageFolders
                        .Select(folder => Path.Combine(folder, packagePath, asset.Name.Replace('/', Path.DirectorySeparatorChar)))
                        .FirstOrDefault(File.Exists);
                    if (assemblyPath is null)
                    {
                        response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"NuGet compile asset is missing: {library.Name}/{asset.Name}" });
                        return false;
                    }
                    string fileName = Path.GetFileName(assemblyPath);
                    if (!existingFileNames.Add(fileName)) continue;
                    string documentationPath = Path.ChangeExtension(assemblyPath, ".xml");
                    if (documentationPaths is not null && File.Exists(documentationPath))
                        documentationPaths.Add(documentationPath);
                    references.Add(MetadataReference.CreateFromFile(assemblyPath));
                }
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"Could not resolve NuGet compile assets: {ex.Message}" });
            return false;
        }
    }

    private static bool TryCopyNuGetDepsFile(BuildRequest request, BuildResponse response, string code)
    {
        if (string.IsNullOrWhiteSpace(request.NuGetBuildOutputDirectory) ||
            string.Equals(request.OutputType, "library", StringComparison.OrdinalIgnoreCase)) return true;
        string assemblyName = Path.GetFileNameWithoutExtension(request.OutputExePath);
        string sourcePath = Path.Combine(request.NuGetBuildOutputDirectory, assemblyName + ".deps.json");
        if (!File.Exists(sourcePath))
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"NuGet dependency manifest was not produced: {sourcePath}" });
            return false;
        }
        try
        {
            System.Text.Json.Nodes.JsonNode manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(sourcePath, Encoding.UTF8))
                ?? throw new JsonException("NuGet dependency manifest is empty.");
            if (manifest["libraries"] is System.Text.Json.Nodes.JsonObject libraries &&
                manifest["targets"] is System.Text.Json.Nodes.JsonObject targets)
            {
                string[] rootProjectKeys = libraries
                    .Where(pair => pair.Value?["type"]?.GetValue<string>() == "project" &&
                                   pair.Key.StartsWith(assemblyName + "/", StringComparison.OrdinalIgnoreCase))
                    .Select(pair => pair.Key).ToArray();
                if (string.Equals(Path.GetExtension(request.OutputExePath), ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (System.Text.Json.Nodes.JsonObject target in targets.Select(pair => pair.Value).OfType<System.Text.Json.Nodes.JsonObject>())
                    foreach (string projectKey in rootProjectKeys)
                    {
                        if (target[projectKey]?["runtime"] is not System.Text.Json.Nodes.JsonObject runtimeAssets) continue;
                        string dllName = assemblyName + ".dll";
                        if (!runtimeAssets.TryGetPropertyValue(dllName, out System.Text.Json.Nodes.JsonNode? asset)) continue;
                        runtimeAssets.Remove(dllName);
                        runtimeAssets[assemblyName + ".exe"] = asset;
                    }
                }

                if (!string.IsNullOrWhiteSpace(request.RuntimeDllPath) && File.Exists(request.RuntimeDllPath))
                {
                    System.Reflection.AssemblyName runtimeAssembly = System.Reflection.AssemblyName.GetAssemblyName(request.RuntimeDllPath);
                    string runtimeName = runtimeAssembly.Name ?? Path.GetFileNameWithoutExtension(request.RuntimeDllPath);
                    string runtimeVersion = runtimeAssembly.Version?.ToString(3) ?? "1.0.0";
                    string runtimeLibraryKey = $"{runtimeName}/{runtimeVersion}";
                    string runtimeFileName = Path.GetFileName(request.RuntimeDllPath);
                    foreach (System.Text.Json.Nodes.JsonObject target in targets.Select(pair => pair.Value).OfType<System.Text.Json.Nodes.JsonObject>())
                    {
                        foreach (string projectKey in rootProjectKeys)
                        {
                            if (target[projectKey] is not System.Text.Json.Nodes.JsonObject rootProject) continue;
                            if (rootProject["dependencies"] is not System.Text.Json.Nodes.JsonObject dependencies)
                            {
                                dependencies = new System.Text.Json.Nodes.JsonObject();
                                rootProject["dependencies"] = dependencies;
                            }
                            dependencies[runtimeName] = runtimeVersion;
                        }

                        System.Text.Json.Nodes.JsonObject runtimeAsset = new()
                        {
                            ["runtime"] = new System.Text.Json.Nodes.JsonObject { [runtimeFileName] = new System.Text.Json.Nodes.JsonObject() },
                        };
                        target[runtimeLibraryKey] = runtimeAsset;
                    }
                    libraries[runtimeLibraryKey] = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "project",
                        ["serviceable"] = false,
                        ["sha512"] = "",
                    };
                }
            }
            File.WriteAllText(Path.ChangeExtension(request.OutputExePath, ".deps.json"), manifest.ToJsonString(), new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"Could not copy NuGet dependency manifest: {ex.Message}" });
            return false;
        }
    }

    private static bool TryMergeRuntimeDependenciesIntoDepsFile(BuildRequest request, BuildResponse response, string code)
    {
        if (string.IsNullOrWhiteSpace(request.RuntimeDllPath) ||
            string.IsNullOrWhiteSpace(request.RuntimeDependencyManifestPath) ||
            string.Equals(request.OutputType, "library", StringComparison.OrdinalIgnoreCase)) return true;
        if (!File.Exists(request.RuntimeDependencyManifestPath))
        {
            response.Messages.Add(new CompileMessage
            {
                Severity = "Error", Code = code,
                Message = $"Runtime dependency manifest is missing: {request.RuntimeDependencyManifestPath}",
            });
            return false;
        }

        string outputPath = Path.ChangeExtension(request.OutputExePath, ".deps.json");
        string assemblyName = Path.GetFileNameWithoutExtension(request.OutputExePath);
        try
        {
            System.Text.Json.Nodes.JsonObject sourceManifest =
                System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(request.RuntimeDependencyManifestPath, Encoding.UTF8))
                    as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException("Runtime dependency manifest is not a JSON object.");
            string sourceTargetName = sourceManifest["runtimeTarget"]?["name"]?.GetValue<string>()
                ?? throw new JsonException("Runtime dependency target name is missing.");
            System.Text.Json.Nodes.JsonObject sourceTargets = sourceManifest["targets"] as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException("Runtime dependency targets are missing.");
            System.Text.Json.Nodes.JsonObject sourceTarget = sourceTargets[sourceTargetName] as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException($"Runtime dependency target is missing: {sourceTargetName}.");
            System.Text.Json.Nodes.JsonObject sourceLibraries = sourceManifest["libraries"] as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException("Runtime dependency libraries are missing.");

            System.Reflection.AssemblyName runtimeAssembly = System.Reflection.AssemblyName.GetAssemblyName(request.RuntimeDllPath);
            string runtimeName = runtimeAssembly.Name ?? Path.GetFileNameWithoutExtension(request.RuntimeDllPath);
            string runtimeVersion = runtimeAssembly.Version?.ToString(3) ?? "1.0.0";
            string runtimePrefix = runtimeName + "/";
            string? runtimeLibraryKey = sourceTarget.Select(pair => pair.Key)
                .FirstOrDefault(name => name.StartsWith(runtimePrefix, StringComparison.OrdinalIgnoreCase));
            if (runtimeLibraryKey is null)
                throw new JsonException($"Runtime dependency manifest does not contain {runtimeName}.");

            var dependencyQueue = new Queue<string>();
            var runtimeLibraryKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dependencyQueue.Enqueue(runtimeLibraryKey);
            while (dependencyQueue.Count > 0)
            {
                string libraryKey = dependencyQueue.Dequeue();
                if (!runtimeLibraryKeys.Add(libraryKey)) continue;
                if (sourceTarget[libraryKey] is not System.Text.Json.Nodes.JsonObject library)
                    throw new JsonException($"Runtime dependency is missing from target: {libraryKey}.");
                if (library["dependencies"] is System.Text.Json.Nodes.JsonObject dependencies)
                {
                    foreach (KeyValuePair<string, System.Text.Json.Nodes.JsonNode?> dependency in dependencies)
                    {
                        string version = dependency.Value?.GetValue<string>()
                            ?? throw new JsonException($"Runtime dependency version is missing: {dependency.Key}.");
                        dependencyQueue.Enqueue($"{dependency.Key}/{version}");
                    }
                }
                if (sourceLibraries[libraryKey] is null)
                    throw new JsonException($"Runtime dependency metadata is missing: {libraryKey}.");
            }

            System.Text.Json.Nodes.JsonObject destinationManifest;
            if (File.Exists(outputPath))
            {
                destinationManifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(outputPath, Encoding.UTF8))
                    as System.Text.Json.Nodes.JsonObject
                    ?? throw new JsonException("Generated dependency manifest is not a JSON object.");
            }
            else
            {
                destinationManifest = new System.Text.Json.Nodes.JsonObject();
                foreach (KeyValuePair<string, System.Text.Json.Nodes.JsonNode?> property in sourceManifest)
                    if (property.Key is not ("targets" or "libraries"))
                        destinationManifest[property.Key] = property.Value?.DeepClone();
                destinationManifest["targets"] = new System.Text.Json.Nodes.JsonObject();
                destinationManifest["libraries"] = new System.Text.Json.Nodes.JsonObject();
            }

            System.Text.Json.Nodes.JsonObject destinationTargets = destinationManifest["targets"] as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException("Generated dependency targets are missing.");
            System.Text.Json.Nodes.JsonObject destinationLibraries = destinationManifest["libraries"] as System.Text.Json.Nodes.JsonObject
                ?? throw new JsonException("Generated dependency libraries are missing.");
            string destinationTargetName = destinationManifest["runtimeTarget"]?["name"]?.GetValue<string>() ?? sourceTargetName;
            if (destinationTargets.Count == 0)
                destinationTargets[destinationTargetName] = new System.Text.Json.Nodes.JsonObject();

            string[] rootProjectKeys = destinationLibraries
                .Where(pair => pair.Value?["type"]?.GetValue<string>() == "project" &&
                               pair.Key.StartsWith(assemblyName + "/", StringComparison.OrdinalIgnoreCase))
                .Select(pair => pair.Key).ToArray();
            if (rootProjectKeys.Length == 0)
            {
                string rootProjectKey = assemblyName + "/1.0.0";
                rootProjectKeys = new[] { rootProjectKey };
                destinationLibraries[rootProjectKey] = new System.Text.Json.Nodes.JsonObject
                {
                    ["type"] = "project",
                    ["serviceable"] = false,
                    ["sha512"] = "",
                };
                foreach (System.Text.Json.Nodes.JsonObject target in destinationTargets.Select(pair => pair.Value).OfType<System.Text.Json.Nodes.JsonObject>())
                {
                    target[rootProjectKey] = new System.Text.Json.Nodes.JsonObject
                    {
                        ["dependencies"] = new System.Text.Json.Nodes.JsonObject(),
                        ["runtime"] = new System.Text.Json.Nodes.JsonObject
                        {
                            [Path.GetFileName(request.OutputExePath)] = new System.Text.Json.Nodes.JsonObject(),
                        },
                    };
                }
            }

            foreach (string libraryKey in runtimeLibraryKeys)
            {
                destinationLibraries[libraryKey] = sourceLibraries[libraryKey]!.DeepClone();
                foreach (System.Text.Json.Nodes.JsonObject target in destinationTargets.Select(pair => pair.Value).OfType<System.Text.Json.Nodes.JsonObject>())
                    target[libraryKey] = sourceTarget[libraryKey]!.DeepClone();
            }
            foreach (System.Text.Json.Nodes.JsonObject target in destinationTargets.Select(pair => pair.Value).OfType<System.Text.Json.Nodes.JsonObject>())
            foreach (string projectKey in rootProjectKeys)
            {
                if (target[projectKey] is not System.Text.Json.Nodes.JsonObject rootProject) continue;
                if (rootProject["dependencies"] is not System.Text.Json.Nodes.JsonObject dependencies)
                {
                    dependencies = new System.Text.Json.Nodes.JsonObject();
                    rootProject["dependencies"] = dependencies;
                }
                dependencies[runtimeName] = runtimeVersion;
            }

            File.WriteAllText(outputPath, destinationManifest.ToJsonString(), new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"Could not merge EplStudio runtime dependencies: {ex.Message}" });
            return false;
        }
    }

    private static bool TryCopyAssemblyReferences(IEnumerable<string> assemblyReferencePaths, string outputPath,
        BuildResponse response, string code)
    {
        string outputDirectory = Path.GetDirectoryName(outputPath)!;
        foreach (string sourcePath in assemblyReferencePaths)
        {
            string destinationPath = Path.Combine(outputDirectory, Path.GetFileName(sourcePath));
            if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                File.Copy(sourcePath, destinationPath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"无法复制托管程序集引用“{sourcePath}”到输出目录：{ex.Message}" });
                return false;
            }
        }
        return true;
    }

    private static IEnumerable<string> EnumerateAdditionalCSharpFiles(string projectDirectory)
    {
        string[] excludedDirectories = { "bin", "obj", ".git", ".vs", ".wpf-temp" };
        foreach (string file in Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(projectDirectory, file);
            if (relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(part => excludedDirectories.Contains(part, StringComparer.OrdinalIgnoreCase)))
                continue;
            yield return file;
        }
    }

    /// <summary>
    /// 收集窗体 partial 类中已声明的非 static 实例方法名，供设计器生成器判断事件处理器是否存在。
    /// 只认与窗体同名的类，避免把设计器自动生成的静态类方法（如 EplStudioDesignerHandlers_*
    /// 里的 EplStudio______Click）误判为可绑定的 code-behind 方法。
    /// </summary>
    private static HashSet<string> CollectDesignerFormMethods(
        IReadOnlyList<FormDefinition> forms,
        IReadOnlyList<(string Text, string Path)> sources,
        CSharpParseOptions parseOptions)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var formClassNames = new HashSet<string>(
            forms.Select(form => DesignerFormCodeGenerator.Identifier(form.Name)), StringComparer.Ordinal);
        foreach ((string text, string path) in sources)
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText(
                SourceText.From(text, Encoding.UTF8), parseOptions, path: path).GetCompilationUnitRoot();
            foreach (ClassDeclarationSyntax type in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!formClassNames.Contains(type.Identifier.ValueText)) continue;
                foreach (MethodDeclarationSyntax method in type.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Modifiers.Any(SyntaxKind.StaticKeyword)) continue;
                    result.Add(method.Identifier.ValueText);
                }
            }
        }
        return result;
    }

    private static BuildResponse CompileCpp(BuildRequest request)
    {
        var response = new BuildResponse { RequiresDotnetHost = false };
        string? environmentScript = FindMsvcEnvironmentScript(request.Platform);
        if (environmentScript is null)
        {
            response.Messages.Add(new CompileMessage
            {
                Severity = "Error", Code = "CPP2001",
                Message = $"未找到 MSVC {request.Platform} 编译工具链。请在 Visual Studio Installer 中安装“使用 C++ 的桌面开发”工具和 Windows SDK。",
            });
            return response;
        }

        string outputDirectory = Path.GetDirectoryName(request.OutputExePath)!;
        Directory.CreateDirectory(outputDirectory);
        string sourcePath = Path.ChangeExtension(request.OutputExePath, ".cpp");
        string objectPath = Path.ChangeExtension(request.OutputExePath, ".obj");
        bool isLibrary = string.Equals(request.OutputType, "library", StringComparison.OrdinalIgnoreCase);
        string source = request.Debugging && !isLibrary ? AddNativeDebugBreak(request.Source) : request.Source;
        File.WriteAllText(sourcePath, source, new UTF8Encoding(false));
        string debugOptions = request.Debugging ? "/Zi /DEBUG " : "";
        string libraryOptions = isLibrary ? "/LD " : "";
        string command = $"call \"{environmentScript}\" >nul && cl /nologo /W3 /utf-8 /std:c++20 {debugOptions}{libraryOptions}/Fe:\"{request.OutputExePath}\" /Fo:\"{objectPath}\" \"{sourcePath}\"";
        var startInfo = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = outputDirectory,
        };
        startInfo.Arguments = "/d /c " + command;
        using var process = System.Diagnostics.Process.Start(startInfo)
            ?? throw new InvalidOperationException("无法启动 MSVC C++ 编译器进程。");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        string output = stdout.GetAwaiter().GetResult() + Environment.NewLine + stderr.GetAwaiter().GetResult();
        if (process.ExitCode != 0 || !File.Exists(request.OutputExePath))
        {
            foreach (string line in output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
            {
                var match = System.Text.RegularExpressions.Regex.Match(line, @"\((\d+)\)\s*:\s*(error|warning)\s+([^:]+):\s*(.*)");
                response.Messages.Add(new CompileMessage
                {
                    Severity = match.Success ? (match.Groups[2].Value == "error" ? "Error" : "Warning") : "Error",
                    Code = match.Success ? match.Groups[3].Value : "CPP2002",
                    Message = match.Success ? match.Groups[4].Value : line.Trim(),
                    Line = match.Success && int.TryParse(match.Groups[1].Value, out int lineNumber) ? lineNumber : 0,
                });
            }
            if (response.Messages.Count == 0)
                response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CPP2002", Message = "MSVC 编译失败，未返回诊断信息。" });
            return response;
        }

        if (!isLibrary && !TryApplyExecutableIcon(request, request.OutputExePath, response))
            return response;

        response.Ok = true;
        response.ExePath = request.OutputExePath;
        return response;
    }

    private static string? GetMainFormIconPath(List<FormDefinition> forms,
        List<(string SourcePath, string RelativePath)>? formIcons, string mainFormName)
    {
        FormDefinition? mainForm = forms.FirstOrDefault(form =>
            string.Equals(form.Name, mainFormName, StringComparison.OrdinalIgnoreCase));
        if (mainForm is null || string.IsNullOrWhiteSpace(mainForm.IconPath) || formIcons is null)
            return null;

        string relativeIconPath = mainForm.IconPath.Replace('\\', '/');
        foreach ((string sourcePath, string relativePath) in formIcons)
        {
            if (string.Equals(relativePath.Replace('\\', '/'), relativeIconPath, StringComparison.OrdinalIgnoreCase))
                return sourcePath;
        }
        return null;
    }

    private static string GetDefaultIconPath(BuildRequest request)
    {
        string configuredPath = request.DefaultIconPath ?? Path.Combine("Assets", "EplStudio.ico");
        return Path.GetFullPath(Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(AppContext.BaseDirectory, configuredPath));
    }

    private static bool TryApplyExecutableIcon(BuildRequest request, string outputPath,
        BuildResponse response, string? preferredIconPath = null)
    {
        string iconPath = !string.IsNullOrWhiteSpace(preferredIconPath)
            ? preferredIconPath
            : GetDefaultIconPath(request);
        if (!File.Exists(iconPath))
        {
            response.Messages.Add(new CompileMessage
            {
                Severity = "Error",
                Code = "EPL3010",
                Message = $"找不到用于 EXE 的 ICO 图标：{iconPath}",
            });
            return false;
        }

        try
        {
            ExecutableIcon.Apply(outputPath, iconPath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            response.Messages.Add(new CompileMessage
            {
                Severity = "Error",
                Code = "EPL3010",
                Message = $"无法将 ICO 图标写入 EXE：{ex.Message}",
            });
            return false;
        }
    }

    private static string AddNativeDebugBreak(string source)
    {
        var entryPoint = System.Text.RegularExpressions.Regex.Match(source,
            @"\b(?:int|void)\s+(?:w?main)\s*\([^)]*\)\s*\{", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if (!entryPoint.Success)
            throw new InvalidOperationException("调试 C++ 程序需要定义 main 或 wmain 入口函数。");
        int insertAt = entryPoint.Index + entryPoint.Length;
        return "#include <intrin.h>" + Environment.NewLine + source.Insert(insertAt, Environment.NewLine + "    __debugbreak();");
    }

    private static string? FindMsvcEnvironmentScript(string platform)
    {
        string? programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (string.IsNullOrEmpty(programFilesX86)) return null;
        string vswhere = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(vswhere)) return null;
        var startInfo = new System.Diagnostics.ProcessStartInfo(vswhere)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-latest");
        startInfo.ArgumentList.Add("-products");
        startInfo.ArgumentList.Add("*");
        startInfo.ArgumentList.Add("-requires");
        startInfo.ArgumentList.Add("Microsoft.VisualStudio.Component.VC.Tools.x86.x64");
        startInfo.ArgumentList.Add("-property");
        startInfo.ArgumentList.Add("installationPath");
        using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(startInfo);
        if (process is null) return null;
        string installationPath = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        if (process.ExitCode != 0 || installationPath.Length == 0) return null;
        string scriptName = platform == "x86" ? "vcvars32.bat" : "vcvars64.bat";
        string script = Path.Combine(installationPath, "VC", "Auxiliary", "Build", scriptName);
        return File.Exists(script) ? script : null;
    }

    private static Version? GetDirectoryVersion(string path) =>
        Version.TryParse(Path.GetFileName(path), out Version? version) ? version : null;

    private static string? FindRuntimeDir(string? overrideDir, string platform, int targetFrameworkMajor)
    {
        if (!string.IsNullOrEmpty(overrideDir) && Directory.Exists(overrideDir) &&
            Version.TryParse(Path.GetFileName(overrideDir), out Version? overrideVersion) && overrideVersion.Major == targetFrameworkMajor)
            return overrideDir;

        string architectureSuffix = platform == "x86" ? "_X86" : "_X64";
        string? architectureRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT" + architectureSuffix);
        string? defaultRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(architectureRoot)) candidates.Add(architectureRoot);
        if (platform == "x86")
        {
            if (!string.IsNullOrWhiteSpace(programFilesX86)) candidates.Add(Path.Combine(programFilesX86, "dotnet"));
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(defaultRoot)) candidates.Add(defaultRoot);
            if (!string.IsNullOrWhiteSpace(programFiles)) candidates.Add(Path.Combine(programFiles, "dotnet"));
        }

        foreach (string baseDir in candidates.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
        {
            string shared = Path.Combine(baseDir, "shared", "Microsoft.NETCore.App");
            if (!Directory.Exists(shared)) continue;
            string? dir = Directory.GetDirectories(shared)
                .Where(path => GetDirectoryVersion(path)?.Major == targetFrameworkMajor)
                .OrderByDescending(GetDirectoryVersion)
                .FirstOrDefault();
            if (dir is not null) return dir;
        }
        return null;
    }

    private static string? FindReferenceAssemblyDir(string runtimeDir, string packName, int targetFrameworkMajor)
    {
        DirectoryInfo? root = Directory.GetParent(runtimeDir)?.Parent?.Parent;
        if (root is null) return null;
        string packRoot = Path.Combine(root.FullName, "packs", packName);
        if (!Directory.Exists(packRoot)) return null;
        return Directory.GetDirectories(packRoot)
            .Where(path => GetDirectoryVersion(path)?.Major == targetFrameworkMajor)
            .OrderByDescending(GetDirectoryVersion)
            .Select(path => Path.Combine(path, "ref", $"net{targetFrameworkMajor}.0"))
            .FirstOrDefault(Directory.Exists);
    }

    private static string GetDotnetHostPath(string runtimeDir)
    {
        DirectoryInfo? root = Directory.GetParent(runtimeDir)?.Parent?.Parent;
        if (root is null)
            throw new InvalidOperationException($"无法从运行时目录解析 dotnet host：{runtimeDir}");
        string hostPath = Path.Combine(root.FullName, "dotnet.exe");
        if (!File.Exists(hostPath))
            throw new FileNotFoundException($"未找到目标架构的 .NET host：{hostPath}", hostPath);
        return hostPath;
    }

    private static bool TryGetTargetFrameworkMajor(string? targetFramework, out int major)
    {
        major = 0;
        string framework = targetFramework ?? "";
        System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(
            framework, "^net(?<major>[0-9]+)\\.0$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success &&
            int.TryParse(match.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out major) && major >= 8;
    }

    private static string? FindSharedFrameworkDir(string runtimeDir, string frameworkName, int targetFrameworkMajor)
    {
        DirectoryInfo? root = Directory.GetParent(runtimeDir)?.Parent?.Parent;
        if (root is null) return null;
        string frameworkDirectory = Path.Combine(root.FullName, "shared", frameworkName);
        if (!Directory.Exists(frameworkDirectory)) return null;
        return Directory.GetDirectories(frameworkDirectory)
            .Where(path => GetDirectoryVersion(path)?.Major == targetFrameworkMajor)
            .OrderByDescending(GetDirectoryVersion)
            .FirstOrDefault();
    }

    private static bool TryCopyWebRoot(string? projectDirectory, string outputPath, BuildResponse response)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory)) return true;
        string sourceRoot = Path.Combine(projectDirectory, "wwwroot");
        if (!Directory.Exists(sourceRoot)) return true;
        string outputRoot = Path.Combine(Path.GetDirectoryName(outputPath)!, "wwwroot");
        try
        {
            foreach (string sourceFile in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
            {
                string targetFile = Path.Combine(outputRoot, Path.GetRelativePath(sourceRoot, sourceFile));
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                File.Copy(sourceFile, targetFile, overwrite: true);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = "CS2014", Message = $"无法复制网页静态文件：{ex.Message}" });
            return false;
        }
    }

    private static string? FindDesktopRuntimeDir(string runtimeDir, int targetFrameworkMajor)
    {
        DirectoryInfo? root = Directory.GetParent(runtimeDir)?.Parent?.Parent;
        if (root is null) return null;
        string shared = Path.Combine(root.FullName, "shared", "Microsoft.WindowsDesktop.App");
        if (!Directory.Exists(shared)) return null;

        string runtimeVersion = Path.GetFileName(runtimeDir);
        string exact = Path.Combine(shared, runtimeVersion);
        if (Directory.Exists(exact)) return exact;
        return Directory.GetDirectories(shared)
            .Where(path => GetDirectoryVersion(path)?.Major == targetFrameworkMajor)
            .OrderByDescending(GetDirectoryVersion)
            .FirstOrDefault();
    }
}
