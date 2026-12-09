using System.Globalization;
using EplStudio.Language.Ast;
using EplStudio.Language.Diagnostics;
using EplStudio.Language.Lexer;
using EplLexer = EplStudio.Language.Lexer.Lexer;

namespace EplStudio.Language.Parser;

/// <summary>
/// 手写递归下降 Parser。
/// 语法（MVP 子集，语句以 ; 结尾，块用 { }）：
///   程序   := (子程序声明 | 语句)*
///   子程序 := 子程序 标识符 (参数列表?) { 语句* }
///   语句   := 变量 标识符 = 表达式 ;
///          |  标识符 = 表达式 ;
///          |  如果 (表达式) { 语句* } [否则 { 语句* }]
///          |  循环 (表达式) { 语句* }
///          |  返回 [表达式] ;
///          |  { 语句* }
///          |  表达式 ;
/// </summary>
public sealed class Parser
{
    private readonly List<Token> _tokens;
    private readonly List<ParseException> _diagnostics = new();
    private readonly List<string> _usingDirectives = new();
    private int _pos;
    private bool _pendingGenericClose;

    public IReadOnlyList<ParseException> Diagnostics => _diagnostics;

    public Parser(List<Token> tokens)
    {
        _tokens = tokens;
    }

    public ProgramNode ParseProgram()
    {
        ProgramNode program = ParseProgramRecovering();
        if (_diagnostics.Count > 0) throw _diagnostics[0];
        return program;
    }

    public ProgramNode ParseProgramRecovering()
    {
        _diagnostics.Clear();
        _usingDirectives.Clear();
        _pendingGenericClose = false;
        var top = new List<AstNode>();
        var funcs = new List<FuncDeclNode>();
        var classes = new List<ClassDeclNode>();
        var interfaces = new List<InterfaceDeclNode>();
        var enums = new List<EnumDeclNode>();
        while (!Check(TokenKind.Eof))
        {
            int positionBeforeStatement = _pos;
            try
            {
                ParseTopLevelDeclaration(top, funcs, classes, interfaces, enums);
            }
            catch (ParseException ex)
            {
                _diagnostics.Add(ex);
                _pendingGenericClose = false;
                SynchronizeAfterError(ex.Line, positionBeforeStatement);
            }
        }

        for (int index = classes.Count - 1; index >= 0; index--)
        {
            ClassDeclNode declaration = classes[index];
            if (declaration.IsStruct) continue;
            ClassMethodNode[] entryPoints = declaration.Members.OfType<ClassMethodNode>()
                .Where(method => method.Name == "Main" && method.IsStatic).ToArray();
            if (entryPoints.Length == 0) continue;
            if (entryPoints.Length > 1 || entryPoints[0].ReturnType is not ("void" or "动态"))
                throw new ParseException("C# 类入口仅支持一个 static void Main 方法", declaration.Line, declaration.Col);
            ClassMethodNode entryPoint = entryPoints[0];
            top.AddRange(entryPoint.Body.Statements);
            var remainingMembers = declaration.Members.Where(member => !ReferenceEquals(member, entryPoint)).ToList();
            if (remainingMembers.Count == 0)
                classes.RemoveAt(index);
            else
                classes[index] = declaration with { Members = remainingMembers };
        }

        return new ProgramNode(top, funcs, 1, 1, classes, interfaces, enums, _usingDirectives.ToList());
    }

    private void ParseTopLevelDeclaration(List<AstNode> top, List<FuncDeclNode> funcs,
        List<ClassDeclNode> classes, List<InterfaceDeclNode> interfaces, List<EnumDeclNode> enums)
    {
        if (Current.Kind == TokenKind.Identifier && Current.Text is "using" or "引用")
        {
            ParseUsingDirective();
            return;
        }
        if (Current.Kind == TokenKind.Identifier && Current.Text == "namespace")
        {
            ParseNamespaceDeclaration(top, funcs, classes, interfaces, enums);
            return;
        }

        string visibility = Check(TokenKind.Public) || Check(TokenKind.Protected) || Check(TokenKind.Private)
            ? ParseVisibility()
            : "私有";
        bool isStatic = Check(TokenKind.Static);
        if (isStatic) Expect(TokenKind.Static);
        bool isConst = Check(TokenKind.Const);
        if (isConst) Expect(TokenKind.Const);
        if (Check(TokenKind.Func))
            funcs.Add(ParseFuncDecl(visibility, true));
        else if (!isConst && IsTypedVariableStart() && PeekTypeDeclarationHasParameters(isStatic))
            funcs.Add(ParseTypedFuncDecl(visibility, true));
        else if (isConst)
            top.Add(ParseTypedVariableDeclaration(true, visibility, isConst: true));
        else if (Check(TokenKind.Class) || Check(TokenKind.Struct))
            classes.Add(ParseClassDecl(visibility));
        else if (Check(TokenKind.Interface))
            interfaces.Add(ParseInterfaceDecl(visibility));
        else if (Check(TokenKind.Enum))
            enums.Add(ParseEnumDecl(visibility));
        else
            top.Add(ParseStatement());
    }

    private void ParseUsingDirective()
    {
        Token directive = Expect(TokenKind.Identifier);
        string directiveName = directive.Text == "引用" ? "引用" : "using";
        Token firstName = Expect(TokenKind.Identifier, $"{directiveName} 指令缺少页面或命名空间名称");
        var name = new System.Text.StringBuilder(firstName.Text);
        while (Check(TokenKind.Dot))
        {
            Expect(TokenKind.Dot);
            Token part = Expect(TokenKind.Identifier, $"{directiveName} 指令中的名称无效");
            name.Append('.').Append(part.Text);
        }
        _usingDirectives.Add(name.ToString());
        ExpectSemicolon($"{directiveName} 指令");
    }

    private void ParseNamespaceDeclaration(List<AstNode> top, List<FuncDeclNode> funcs,
        List<ClassDeclNode> classes, List<InterfaceDeclNode> interfaces, List<EnumDeclNode> enums)
    {
        Expect(TokenKind.Identifier);
        Expect(TokenKind.Identifier, "namespace 缺少名称");
        while (Check(TokenKind.Dot))
        {
            Expect(TokenKind.Dot);
            Expect(TokenKind.Identifier, "namespace 名称无效");
        }
        Expect(TokenKind.LBrace, "namespace 缺少左花括号 '{'");
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
            ParseTopLevelDeclaration(top, funcs, classes, interfaces, enums);
        Expect(TokenKind.RBrace, "namespace 缺少右花括号 '}'");
    }

    private string ParseVisibility()
    {
        if (Check(TokenKind.Public)) { Expect(TokenKind.Public); return "公开"; }
        if (Check(TokenKind.Protected)) { Expect(TokenKind.Protected); return "扩展"; }
        if (Check(TokenKind.Private)) { Expect(TokenKind.Private); return "私有"; }
        return "私有";
    }

    private ClassDeclNode ParseClassDecl(string visibility)
    {
        bool isStruct = Check(TokenKind.Struct);
        Token keyword = Expect(isStruct ? TokenKind.Struct : TokenKind.Class);
        string name = Expect(TokenKind.Identifier, isStruct ? "结构体名称缺失" : "类名称缺失").Text;
        string? baseType = null;
        var implementedInterfaces = new List<string>();
        if (Check(TokenKind.Lt))
        {
            Expect(TokenKind.Lt);
            do
            {
                Token kind = Current;
                if (kind.Kind is not (TokenKind.Identifier or TokenKind.Interface))
                    throw new ParseException("类类型列表需要‘基类型’或‘接口’标记", kind.Line, kind.Col);
                Expect(kind.Kind);
                Expect(TokenKind.Assign, "类类型声明缺少 '='");
                string targetType = Expect(TokenKind.Identifier, "父类或接口名称缺失").Text;
                if (kind.Text == "基类型")
                {
                    if (isStruct) throw new ParseException("结构体不能继承基类", kind.Line, kind.Col);
                    if (baseType is not null) throw new ParseException("一个类只能声明一个基类型", kind.Line, kind.Col);
                    baseType = targetType;
                }
                else if (kind.Text == "接口") implementedInterfaces.Add(targetType);
                else throw new ParseException($"未知类类型标记‘{kind.Text}’", kind.Line, kind.Col);
                if (!Check(TokenKind.Comma)) break;
                Expect(TokenKind.Comma);
            } while (true);
            Expect(TokenKind.Gt, "类类型声明缺少 '>'");
        }
        Expect(TokenKind.LBrace, "类声明缺少左花括号 '{'");
        var members = new List<AstNode>();
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
        {
            string memberVisibility = ParseVisibility();
            bool isStatic = Check(TokenKind.Static);
            if (isStatic) Expect(TokenKind.Static);
            bool isConst = Check(TokenKind.Const);
            if (isConst) Expect(TokenKind.Const);
            if (!isConst && Current.Kind == TokenKind.Identifier && Current.Text == "属性")
                members.Add(ParsePropertyDecl(memberVisibility, isIndexer: false));
            else if (!isConst && Current.Kind == TokenKind.Identifier && Current.Text == "索引器")
                members.Add(ParsePropertyDecl(memberVisibility, isIndexer: true));
            else if (!isConst && Check(TokenKind.Func))
            {
                Token methodKeyword = Expect(TokenKind.Func);
                Token methodName = ExpectIdentifierLike("方法名称缺失");
                List<string> parameters = ParseParameterNames(methodName.Text);
                BlockNode body = ParseBlock();
                members.Add(new ClassMethodNode(methodName.Text, "动态", parameters, memberVisibility, body, methodKeyword.Line, methodKeyword.Col, IsStatic: isStatic));
            }
            else if (!isConst && IsTypedVariableStart() && PeekTypeDeclarationHasParameters(false))
            {
                FuncDeclNode method = ParseTypedFuncDecl(memberVisibility, isStatic);
                members.Add(new ClassMethodNode(method.Name, method.ReturnType, method.Params, method.Visibility, method.Body,
                    method.Line, method.Col, method.ParameterTypes, method.IsStatic));
            }
            else if (IsTypedVariableStart())
            {
                AstNode declarations = ParseTypedVariableDeclaration(true, memberVisibility, isConst);
                if (declarations is VariableDeclarationGroupNode group)
                    members.AddRange(group.Declarations);
                else
                    members.Add(declarations);
            }
            else
                throw new ParseException("类成员必须是字段或子程序", Current.Line, Current.Col);
        }
        Expect(TokenKind.RBrace, "类声明缺少右花括号 '}'");
        return new ClassDeclNode(name, baseType, visibility, members, keyword.Line, keyword.Col, implementedInterfaces, isStruct);
    }

    private PropertyDeclNode ParsePropertyDecl(string visibility, bool isIndexer)
    {
        Token keyword = Expect(TokenKind.Identifier);
        string typeName = ParseTypeReference();
        if (Check(TokenKind.LBracket))
        {
            Expect(TokenKind.LBracket);
            Expect(TokenKind.RBracket, "属性类型数组需要空方括号 '[]'");
            typeName += "[]";
        }
        string name = isIndexer
            ? string.Empty
            : Expect(TokenKind.Identifier, "属性名称缺失").Text;
        string? indexTypeName = null;
        string? indexName = null;
        if (isIndexer)
        {
            if (Current.Kind == TokenKind.Identifier && Peek(1).Kind == TokenKind.LParen)
                Expect(TokenKind.Identifier);
            Expect(TokenKind.LParen, "索引器缺少参数左括号 '(' ");
            indexTypeName = ParseTypeReference();
            indexName = Expect(TokenKind.Identifier, "索引器参数名称缺失").Text;
            Expect(TokenKind.RParen, "索引器缺少参数右括号 ')' ");
        }
        Expect(TokenKind.LBrace, isIndexer ? "索引器缺少左花括号 '{'" : "属性缺少左花括号 '{'");
        bool hasGetter = false;
        bool hasSetter = false;
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
        {
            Token accessor = Expect(TokenKind.Identifier, "属性访问器需要读取或写入");
            if (accessor.Text is "读取" or "取" or "get") hasGetter = true;
            else if (accessor.Text is "写入" or "写" or "set") hasSetter = true;
            else throw new ParseException($"未知属性访问器‘{accessor.Text}’", accessor.Line, accessor.Col);
            ExpectSemicolon("属性访问器");
        }
        Expect(TokenKind.RBrace, isIndexer ? "索引器缺少右花括号 '}'" : "属性缺少右花括号 '}'");
        if (!hasGetter && !hasSetter)
            throw new ParseException("属性至少需要一个读取或写入访问器", keyword.Line, keyword.Col);
        return new PropertyDeclNode(name, typeName, visibility, hasGetter, hasSetter, keyword.Line, keyword.Col,
            isIndexer, indexTypeName, indexName);
    }

    private InterfaceDeclNode ParseInterfaceDecl(string visibility)
    {
        Token keyword = Expect(TokenKind.Interface);
        string name = Expect(TokenKind.Identifier, "接口名称缺失").Text;
        Expect(TokenKind.LBrace, "接口声明缺少左花括号 '{'");
        var methods = new List<(string Name, string ReturnType, List<string> Params)>();
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
        {
            ParseVisibility();
            Expect(TokenKind.Func, "接口成员必须是子程序声明");
            string methodName = Expect(TokenKind.Identifier, "方法名称缺失").Text;
            List<string> parameters = ParseParameterNames(methodName);
            ExpectSemicolon($"接口方法 '{methodName}'");
            methods.Add((methodName, "动态", parameters));
        }
        Expect(TokenKind.RBrace, "接口声明缺少右花括号 '}'");
        return new InterfaceDeclNode(name, visibility, methods, keyword.Line, keyword.Col);
    }

    private EnumDeclNode ParseEnumDecl(string visibility)
    {
        Token keyword = Expect(TokenKind.Enum);
        string name = Expect(TokenKind.Identifier, "枚举名称缺失").Text;
        Expect(TokenKind.LBrace, "枚举声明缺少左花括号 '{'");
        var members = new List<string>();
        if (!Check(TokenKind.RBrace))
        {
            members.Add(Expect(TokenKind.Identifier, "枚举成员名称缺失").Text);
            while (Check(TokenKind.Comma))
            {
                Expect(TokenKind.Comma);
                members.Add(Expect(TokenKind.Identifier, "枚举成员名称缺失").Text);
            }
        }
        Expect(TokenKind.RBrace, "枚举声明缺少右花括号 '}'");
        return new EnumDeclNode(name, visibility, members, keyword.Line, keyword.Col);
    }

    private List<string> ParseParameterNames(string name)
    {
        Expect(TokenKind.LParen, $"'{name}' 缺少左括号 '('");
        var parameters = new List<string>();
        if (!Check(TokenKind.RParen))
        {
            parameters.Add(Expect(TokenKind.Identifier, "参数名必须是标识符").Text);
            while (Check(TokenKind.Comma))
            {
                Expect(TokenKind.Comma);
                parameters.Add(Expect(TokenKind.Identifier, "参数名必须是标识符").Text);
            }
        }
        Expect(TokenKind.RParen, $"'{name}' 缺少右括号 ')'");
        return parameters;
    }

    private bool IsTypedVariableStart()
    {
        if (Current.Kind != TokenKind.Identifier) return false;
        int offset = GetTypeReferenceTokenCount(0);
        if (offset == 0) return false;
        if (Peek(offset).Kind == TokenKind.Question) offset++;
        bool isPointer = false;
        while (Peek(offset).Kind == TokenKind.Star)
        {
            isPointer = true;
            offset++;
        }
        if (Peek(offset).Kind == TokenKind.LBracket && Peek(offset + 1).Kind == TokenKind.RBracket)
            offset += 2;
        if (Peek(offset).Kind != TokenKind.Identifier) return false;
        return !isPointer || Peek(offset + 1).Kind == TokenKind.Assign;
    }

    private bool IsGenericMethodInvocation()
    {
        if (!Check(TokenKind.Lt)) return false;

        int offset = 1;
        while (true)
        {
            int typeLength = GetTypeReferenceTokenCount(offset);
            if (typeLength == 0) return false;
            offset += typeLength;
            if (Peek(offset).Kind != TokenKind.Comma) break;
            offset++;
        }

        return Peek(offset).Kind == TokenKind.LParen ||
            Peek(offset).Kind == TokenKind.Gt && Peek(offset + 1).Kind == TokenKind.LParen;
    }

    private List<string> ParseGenericMethodTypeArguments()
    {
        Expect(TokenKind.Lt);
        var arguments = new List<string> { ParseTypeReference() };
        while (Check(TokenKind.Comma))
        {
            Expect(TokenKind.Comma);
            arguments.Add(ParseTypeReference());
        }
        ExpectGenericGreaterThan("泛型方法调用缺少右尖括号 '>'");
        return arguments;
    }

    private int GetTypeReferenceTokenCount(int startOffset)
    {
        if (Peek(startOffset).Kind != TokenKind.Identifier) return 0;
        int offset = startOffset + 1;
        while (Peek(offset).Kind == TokenKind.Dot && Peek(offset + 1).Kind == TokenKind.Identifier)
            offset += 2;
        if (Peek(offset).Kind != TokenKind.Lt)
            return offset - startOffset + (Peek(offset).Kind == TokenKind.Question ? 1 : 0);
        int depth = 0;
        bool hasTypeArgument = false;
        for (; Peek(offset).Kind != TokenKind.Eof; offset++)
        {
            TokenKind kind = Peek(offset).Kind;
            if (kind == TokenKind.Lt) depth++;
            else if (kind == TokenKind.Gt || kind == TokenKind.RightShift)
            {
                depth -= kind == TokenKind.RightShift ? 2 : 1;
                if (depth <= 0)
                    return hasTypeArgument
                        ? offset - startOffset + 1 + (Peek(offset + 1).Kind == TokenKind.Question ? 1 : 0)
                        : 0;
            }
            else if (kind == TokenKind.Identifier) hasTypeArgument = true;
            else if (kind is not (TokenKind.Comma or TokenKind.Dot or TokenKind.LBracket or TokenKind.RBracket)) return 0;
        }
        return 0;
    }

    private string ParseTypeReference()
    {
        string name = Expect(TokenKind.Identifier, "类型名称缺失").Text;
        while (Check(TokenKind.Dot))
        {
            Expect(TokenKind.Dot);
            name += "." + Expect(TokenKind.Identifier, "限定类型名称缺少标识符").Text;
        }
        if (Check(TokenKind.Lt))
        {
            Expect(TokenKind.Lt);
            var arguments = new List<string> { ParseTypeReference() };
            while (Check(TokenKind.Comma))
            {
                Expect(TokenKind.Comma);
                arguments.Add(ParseTypeReference());
            }
            ExpectGenericGreaterThan("泛型类型缺少右尖括号 '>'");
            name = string.Concat(name, "<", string.Join(", ", arguments), ">");
        }
        if (Check(TokenKind.Question))
        {
            Expect(TokenKind.Question);
            name += "?";
        }
        return name;
    }

    private AstNode ParseTypedVariableDeclaration(bool expectSemicolon, string visibility = "私有", bool isConst = false)
    {
        Token type = Current;
        string typeName = ParseTypeReference();
        int pointerDepth = 0;
        while (Check(TokenKind.Star))
        {
            Expect(TokenKind.Star);
            pointerDepth++;
        }
        if (pointerDepth > 1)
            throw new ParseException("目前只支持单级指针类型，例如‘整数* 指针’", type.Line, type.Col);
        bool isArray = false;
        if (Check(TokenKind.LBracket))
        {
            Expect(TokenKind.LBracket);
            Expect(TokenKind.RBracket, "数组类型声明需要空方括号 '[]'");
            isArray = true;
        }
        typeName += new string('*', pointerDepth);
        var declarations = new List<VarDeclNode>();
        do
        {
            Token name = Expect(TokenKind.Identifier, "变量名称缺失");
            ExprNode init;
            if (Check(TokenKind.Assign))
            {
                Expect(TokenKind.Assign);
                init = Check(TokenKind.LBrace) ? ParseBraceArrayInitializer() : ParseExpr();
            }
            else
            {
                if (isConst)
                    throw new ParseException($"常量“{name.Text}”必须在声明时初始化", name.Line, name.Col);
                init = new UninitializedNode(name.Line, name.Col);
            }
            if (isConst && (isArray || pointerDepth > 0 || typeName is "动态" or "dynamic" or "对象" or "object"))
                throw new ParseException("常量必须使用非动态的标量类型", type.Line, type.Col);
            declarations.Add(new VarDeclNode(name.Text, init, type.Line, type.Col, IsArray: isArray, TypeName: typeName, Visibility: visibility, IsConst: isConst));
            if (!Check(TokenKind.Comma)) break;
            Expect(TokenKind.Comma);
        } while (true);
        if (expectSemicolon) ExpectSemicolon("变量声明");
        return declarations.Count == 1
            ? declarations[0]
            : new VariableDeclarationGroupNode(declarations, type.Line, type.Col);
    }

    private FixedNode ParseFixedStatement()
    {
        Token keyword = Expect(TokenKind.Identifier);
        Expect(TokenKind.LParen, "固定 语句缺少左括号 '(' ");
        Token type = Expect(TokenKind.Identifier, "固定 语句缺少指针元素类型");
        int pointerDepth = 0;
        while (Check(TokenKind.Star))
        {
            Expect(TokenKind.Star);
            pointerDepth++;
        }
        if (pointerDepth != 1)
            throw new ParseException("固定 语句需要单级指针类型，例如‘整数* 指针’", type.Line, type.Col);
        Token pointerName = Expect(TokenKind.Identifier, "固定 语句缺少指针名称");
        Expect(TokenKind.Assign, "固定 语句需要 '='");
        Token arrayName = Expect(TokenKind.Identifier, "固定 语句需要数组变量");
        Expect(TokenKind.RParen, "固定 语句缺少右括号 ')' ");
        return new FixedNode(type.Text, pointerName.Text, arrayName.Text, ParseBlock(), keyword.Line, keyword.Col);
    }

    private ArrayLiteralNode ParseBraceArrayInitializer()
    {
        Token open = Expect(TokenKind.LBrace);
        var items = new List<ExprNode>();
        if (!Check(TokenKind.RBrace))
        {
            items.Add(ParseExpr());
            while (Check(TokenKind.Comma))
            {
                Expect(TokenKind.Comma);
                items.Add(ParseExpr());
            }
        }
        Expect(TokenKind.RBrace, "数组初始值缺少右花括号 '}'");
        return new ArrayLiteralNode(items, open.Line, open.Col);
    }

    private void SynchronizeAfterError(int errorLine, int positionBeforeStatement)
    {
        while (!Check(TokenKind.Eof))
        {
            if (Check(TokenKind.Semicolon) || Check(TokenKind.RBrace))
            {
                _pos++;
                return;
            }
            if (_pos > positionBeforeStatement && IsStatementStart(Current.Kind) &&
                (Current.Line > errorLine || _pos > 0 && _tokens[_pos - 1].Line < Current.Line))
                return;
            _pos++;
        }
    }

    private static bool IsStatementStart(TokenKind kind) => kind is
        TokenKind.Var or TokenKind.StaticVar or TokenKind.ArrayVar or TokenKind.If or TokenKind.While or TokenKind.Do or TokenKind.For or TokenKind.ForEach or TokenKind.Break or TokenKind.Continue or TokenKind.Try or TokenKind.Throw or TokenKind.Switch or TokenKind.Return or TokenKind.LBrace or
        TokenKind.Func or TokenKind.Identifier or TokenKind.BuiltinPrint or TokenKind.BuiltinInput or
        TokenKind.BuiltinControlText or TokenKind.BuiltinSetControlText or TokenKind.BuiltinMessageBox or
        TokenKind.BuiltinAskQuestion or TokenKind.BuiltinAskConfirm or TokenKind.BuiltinShowWarning or
        TokenKind.BuiltinShowError or TokenKind.BuiltinShowInfo or
        TokenKind.BuiltinShowForm or TokenKind.BuiltinHideForm or TokenKind.BuiltinCloseForm or
        TokenKind.BuiltinReadBoolTag or TokenKind.BuiltinReadInt16Tag or
        TokenKind.BuiltinWriteBoolTag or TokenKind.BuiltinWriteInt16Tag or TokenKind.BuiltinApiCall or TokenKind.Create;

    private FuncDeclNode ParseFuncDecl(string visibility = "私有", bool isStatic = true)
    {
        Token kw = Expect(TokenKind.Func);
        Token nameTok = ExpectIdentifierLike("子程序名称缺失");
        List<string> parameters = ParseParameterNames(nameTok.Text);
        BlockNode body = ParseBlock();
        return new FuncDeclNode(nameTok.Text, parameters, body, kw.Line, kw.Col, "动态", visibility, isStatic);
    }

    private bool PeekTypeDeclarationHasParameters(bool isStatic)
    {
        int typeLength = GetTypeReferenceTokenCount(0);
        if (typeLength == 0) return false;
        int nameOffset = typeLength;
        if (Peek(nameOffset).Kind == TokenKind.Question) nameOffset++;
        while (Peek(nameOffset).Kind == TokenKind.Star) nameOffset++;
        if (Peek(nameOffset).Kind == TokenKind.LBracket && Peek(nameOffset + 1).Kind == TokenKind.RBracket)
            nameOffset += 2;
        return Peek(nameOffset + 1).Kind == TokenKind.LParen;
    }

    private FuncDeclNode ParseTypedFuncDecl(string visibility, bool isStatic)
    {
        Token returnType = Current;
        string returnTypeName = ParseTypeReference();
        if (Check(TokenKind.LBracket))
        {
            Expect(TokenKind.LBracket);
            Expect(TokenKind.RBracket, "返回数组类型需要空方括号 '[]'");
            returnTypeName += "[]";
        }
        Token name = ExpectIdentifierLike("方法名称缺失");
        Expect(TokenKind.LParen, "启动方法缺少左括号 '('");
        var names = new List<string>();
        var types = new List<string>();
        if (!Check(TokenKind.RParen))
        {
            do
            {
                Token type = Current;
                string typeName = ParseTypeReference();
                int pointerDepth = 0;
                while (Check(TokenKind.Star))
                {
                    Expect(TokenKind.Star);
                    pointerDepth++;
                }
                if (pointerDepth > 1)
                    throw new ParseException("目前只支持单级指针参数，例如‘整数* 指针’", type.Line, type.Col);
                if (pointerDepth == 0 && Check(TokenKind.LBracket))
                {
                    Expect(TokenKind.LBracket);
                    Expect(TokenKind.RBracket, "数组参数类型需要空方括号 '[]'");
                    typeName += "[]";
                }
                names.Add(Expect(TokenKind.Identifier, "参数名称缺失").Text);
                types.Add(typeName + new string('*', pointerDepth));
                if (!Check(TokenKind.Comma)) break;
                Expect(TokenKind.Comma);
            } while (true);
        }
        Expect(TokenKind.RParen, "启动方法缺少右括号 ')'");
        BlockNode body = ParseBlock();
        return new FuncDeclNode(name.Text, names, body, returnType.Line, returnType.Col,
            returnTypeName, visibility, isStatic, types);
    }

    private AstNode ParseStatement()
    {
        switch (Current.Kind)
        {
            case TokenKind.Var:
            case TokenKind.StaticVar:
            case TokenKind.ArrayVar:
            {
                Token kw = Current;
                Expect(kw.Kind);
                Token name = Expect(TokenKind.Identifier, "变量名称缺失");
                Expect(TokenKind.Assign, $"变量 '{name.Text}' 需要初始值，如：变量 {name.Text} = 0;");
                ExprNode init = ParseExpr();
                ExpectSemicolon($"变量声明 '{name.Text}'");
                return new VarDeclNode(name.Text, init, kw.Line, kw.Col,
                    IsStatic: kw.Kind == TokenKind.StaticVar,
                    IsArray: kw.Kind == TokenKind.ArrayVar || init is ArrayLiteralNode);
            }
            case TokenKind.Const:
                Expect(TokenKind.Const);
                if (!IsTypedVariableStart())
                    throw new ParseException("常量声明需要指定类型，例如：常量 整数 最大数量 = 100;", Current.Line, Current.Col);
                return ParseTypedVariableDeclaration(true, isConst: true);
            case TokenKind.For:
                return ParseForStatement();
            case TokenKind.ForEach:
                return ParseForEachStatement();
            case TokenKind.Do:
                return ParseDoWhileStatement();
            case TokenKind.Break:
            {
                Token keyword = Expect(TokenKind.Break);
                ExpectSemicolon("跳出");
                return new BreakNode(keyword.Line, keyword.Col);
            }
            case TokenKind.Continue:
            {
                Token keyword = Expect(TokenKind.Continue);
                ExpectSemicolon("继续");
                return new ContinueNode(keyword.Line, keyword.Col);
            }
            case TokenKind.Try:
                return ParseTryStatement();
            case TokenKind.Throw:
            {
                Token keyword = Expect(TokenKind.Throw);
                ExprNode? exception = Check(TokenKind.Semicolon) ? null : ParseExpr();
                ExpectSemicolon("抛出");
                return new ThrowNode(exception, keyword.Line, keyword.Col);
            }
            case TokenKind.Switch:
                return ParseSwitchStatement();
            case TokenKind.If:
            {
                Token kw = Current;
                Expect(TokenKind.If);
                Expect(TokenKind.LParen, "如果 语句缺少左括号 '('，如：如果 (a == 1) { … }");
                ExprNode cond = ParseExpr();
                Expect(TokenKind.RParen, "如果 语句条件缺少右括号 ')'");
                BlockNode then = ParseBlock();
                BlockNode? els = null;
                if (Check(TokenKind.Else))
                {
                    Token elseKeyword = Expect(TokenKind.Else);
                    if (Check(TokenKind.If))
                    {
                        AstNode nestedIf = ParseStatement();
                        els = new BlockNode(new List<AstNode> { nestedIf }, elseKeyword.Line, elseKeyword.Col);
                    }
                    else
                    {
                        els = ParseBlock();
                    }
                }
                return new IfNode(cond, then, els, kw.Line, kw.Col);
            }
            case TokenKind.While:
            {
                Token kw = Current;
                Expect(TokenKind.While);
                Expect(TokenKind.LParen, "循环 语句缺少左括号 '('，如：循环 (i < 10) { … }");
                ExprNode cond = ParseExpr();
                Expect(TokenKind.RParen, "循环 语句条件缺少右括号 ')'");
                BlockNode body = ParseBlock();
                return new WhileNode(cond, body, kw.Line, kw.Col);
            }
            case TokenKind.Return:
            {
                Token kw = Current;
                Expect(TokenKind.Return);
                ExprNode? value = Check(TokenKind.Semicolon) ? null : ParseExpr();
                ExpectSemicolon("返回");
                return new ReturnNode(value, kw.Line, kw.Col);
            }
            case TokenKind.LBrace:
                return ParseBlock();
            default:
            {
                // 赋值 vs 表达式语句：支持变量赋值和组件属性赋值。
                Token first = Current;
                if (first.Kind == TokenKind.Identifier && first.Text == "固定") return ParseFixedStatement();
                if (IsTypedVariableStart()) return ParseTypedVariableDeclaration(true);
                if (first.Kind == TokenKind.Star && Peek(1).Kind == TokenKind.Identifier && IsAssignmentOperator(Peek(2).Kind))
                {
                    Expect(TokenKind.Star);
                    Token pointer = Expect(TokenKind.Identifier);
                    Token assignment = Current;
                    Expect(assignment.Kind);
                    ExprNode value = ParseExpr();
                    ExpectSemicolon("指针解引用赋值");
                    return new PointerAssignNode(pointer.Text, value, first.Line, first.Col, AssignmentOperatorText(assignment.Kind));
                }
                if (first.Kind == TokenKind.Identifier && (Peek(1).Kind is TokenKind.Increment or TokenKind.Decrement))
                {
                    Expect(TokenKind.Identifier);
                    Token op = Current;
                    Expect(op.Kind);
                    ExpectSemicolon("自增/自减语句");
                    return new IncrementNode(first.Text, op.Kind == TokenKind.Increment ? 1 : -1, first.Line, first.Col);
                }
                if (first.Kind == TokenKind.Identifier && Peek(1).Kind == TokenKind.LBracket)
                {
                    Expect(TokenKind.Identifier);
                    Expect(TokenKind.LBracket);
                    ExprNode index = ParseExpr();
                    Expect(TokenKind.RBracket, "数组下标缺少右括号 ']' ");
                    if (!IsAssignmentOperator(Current.Kind))
                        throw new ParseException("数组元素赋值缺少赋值运算符", Current.Line, Current.Col);
                    Token assignment = Current;
                    Expect(assignment.Kind);
                    ExprNode value = ParseExpr();
                    ExpectSemicolon($"数组 '{first.Text}' 元素赋值");
                    return new IndexAssignNode(first.Text, index, value, first.Line, first.Col, AssignmentOperatorText(assignment.Kind));
                }
                if (first.Kind == TokenKind.Identifier && IsAssignmentOperator(Peek(1).Kind))
                {
                    Expect(TokenKind.Identifier);
                    Token assignment = Current;
                    Expect(assignment.Kind);
                    ExprNode value = ParseExpr();
                    ExpectSemicolon($"赋值给 '{first.Text}'");
                    return new AssignNode(first.Text, value, first.Line, first.Col, AssignmentOperatorText(assignment.Kind));
                }
                if (first.Kind == TokenKind.Identifier && Peek(1).Kind == TokenKind.Dot)
                {
                    int pathTokenCount = 1;
                    while (Peek(pathTokenCount).Kind == TokenKind.Dot && Peek(pathTokenCount + 1).Kind == TokenKind.Identifier)
                        pathTokenCount += 2;
                    if (IsAssignmentOperator(Peek(pathTokenCount).Kind))
                    {
                        var memberPath = new List<string> { Expect(TokenKind.Identifier).Text };
                        while (Check(TokenKind.Dot))
                        {
                            Expect(TokenKind.Dot);
                            memberPath.Add(Expect(TokenKind.Identifier, "成员名称缺失").Text);
                        }
                        Token assignment = Current;
                        Expect(assignment.Kind);
                        ExprNode value = ParseExpr();
                        ExpectSemicolon($"设置组件属性 '{string.Join('.', memberPath)}'");
                        return new MemberAssignNode(string.Join('.', memberPath.Take(memberPath.Count - 1)), memberPath[^1], value,
                            first.Line, first.Col, AssignmentOperatorText(assignment.Kind));
                    }
                }
                ExprNode expr = ParseExpr();
                ExpectSemicolon("语句");
                return new ExprStmtNode(expr, first.Line, first.Col);
            }
        }
    }

    private TryNode ParseTryStatement()
    {
        Token keyword = Expect(TokenKind.Try);
        BlockNode body = ParseBlock();
        var catches = new List<CatchClauseNode>();
        while (Check(TokenKind.Catch))
        {
            Token catchKeyword = Expect(TokenKind.Catch);
            string? typeName = null;
            string? variableName = null;
            if (Check(TokenKind.LParen))
            {
                Expect(TokenKind.LParen);
                typeName = ParseTypeReference();
                variableName = Expect(TokenKind.Identifier, "捕获变量名称缺失").Text;
                Expect(TokenKind.RParen, "捕获声明缺少右括号 ')' ");
            }
            catches.Add(new CatchClauseNode(typeName, variableName, ParseBlock(), catchKeyword.Line, catchKeyword.Col));
        }
        BlockNode? finallyBody = null;
        if (Check(TokenKind.Finally))
        {
            Expect(TokenKind.Finally);
            finallyBody = ParseBlock();
        }
        if (catches.Count == 0 && finallyBody is null)
            throw new ParseException("尝试语句至少需要一个捕获或最后代码块", keyword.Line, keyword.Col);
        return new TryNode(body, catches, finallyBody, keyword.Line, keyword.Col);
    }

    private AstNode ParseForEachStatement()
    {
        Token keyword = Expect(TokenKind.ForEach);
        Expect(TokenKind.LParen, "遍历 缺少左括号 '('");
        string typeName = ParseTypeReference();
        if (Check(TokenKind.LBracket))
        {
            Expect(TokenKind.LBracket);
            Expect(TokenKind.RBracket, "遍历变量数组类型需要空方括号 '[]'");
            typeName += "[]";
        }
        Token name = Expect(TokenKind.Identifier, "遍历变量名称缺失");
        Expect(TokenKind.In, "遍历变量后需要‘in’或‘在’及集合表达式");
        ExprNode collection = ParseExpr();
        Expect(TokenKind.RParen, "遍历 缺少右括号 ')'");
        return new ForeachNode(typeName, name.Text, collection, ParseBlock(), keyword.Line, keyword.Col);
    }

    private AstNode ParseDoWhileStatement()
    {
        Token keyword = Expect(TokenKind.Do);
        BlockNode body = ParseBlock();
        Expect(TokenKind.While, "执行循环块后需要‘循环 (条件)’");
        Expect(TokenKind.LParen, "执行循环条件缺少左括号 '(' ");
        ExprNode condition = ParseExpr();
        Expect(TokenKind.RParen, "执行循环条件缺少右括号 ')'");
        ExpectSemicolon("执行循环条件");
        return new DoWhileNode(body, condition, keyword.Line, keyword.Col);
    }

    private AstNode ParseForStatement()
    {
        Token keyword = Expect(TokenKind.For);
        Expect(TokenKind.LParen, "C循环 缺少左括号 '('");
        AstNode? initializer = null;
        if (!Check(TokenKind.Semicolon))
        {
            if (Check(TokenKind.Const))
            {
                Expect(TokenKind.Const);
                initializer = ParseTypedVariableDeclaration(false, isConst: true);
            }
            else if (IsTypedVariableStart()) initializer = ParseTypedVariableDeclaration(false);
            else initializer = ParseForAssignmentOrIncrement(false);
        }
        Expect(TokenKind.Semicolon, "C循环初始化部分缺少分号 ';'");
        ExprNode condition = Check(TokenKind.Semicolon) ? new BoolNode(true, Current.Line, Current.Col) : ParseExpr();
        Expect(TokenKind.Semicolon, "C循环条件部分缺少分号 ';'");
        AstNode? iterator = Check(TokenKind.RParen) ? null : ParseForAssignmentOrIncrement(true);
        Expect(TokenKind.RParen, "C循环缺少右括号 ')'");
        return new ForNode(initializer, condition, iterator, ParseBlock(), keyword.Line, keyword.Col);
    }

    private AstNode ParseForAssignmentOrIncrement(bool withoutSemicolon)
    {
        if (Check(TokenKind.Increment) || Check(TokenKind.Decrement))
        {
            Token prefix = Current;
            Expect(prefix.Kind);
            Token variable = Expect(TokenKind.Identifier, "C循环前置自增/自减需要变量名");
            return new IncrementNode(variable.Text, prefix.Kind == TokenKind.Increment ? 1 : -1, variable.Line, variable.Col);
        }
        Token name = Expect(TokenKind.Identifier, "C循环更新部分需要变量名");
        AstNode result;
        if (Check(TokenKind.Increment) || Check(TokenKind.Decrement))
        {
            Token op = Current;
            Expect(op.Kind);
            result = new IncrementNode(name.Text, op.Kind == TokenKind.Increment ? 1 : -1, name.Line, name.Col);
        }
        else
        {
            if (!IsAssignmentOperator(Current.Kind))
                throw new ParseException("C循环更新部分需要赋值运算符或 ++/--", Current.Line, Current.Col);
            Token assignment = Current;
            Expect(assignment.Kind);
            result = new AssignNode(name.Text, ParseExpr(), name.Line, name.Col, AssignmentOperatorText(assignment.Kind));
        }
        if (!withoutSemicolon && Check(TokenKind.Semicolon)) return result;
        return result;
    }

    private SwitchNode ParseSwitchStatement()
    {
        Token keyword = Expect(TokenKind.Switch);
        Expect(TokenKind.LParen, "假如 缺少左括号 '('");
        ExprNode value = ParseExpr();
        Expect(TokenKind.RParen, "假如 缺少右括号 ')'");
        Expect(TokenKind.LBrace, "假如 缺少左花括号 '{'");
        var cases = new List<SwitchCaseNode>();
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
        {
            Token label = Current;
            ExprNode? caseValue;
            if (Check(TokenKind.Case))
            {
                Expect(TokenKind.Case);
                caseValue = ParseExpr();
            }
            else if (Check(TokenKind.Default))
            {
                Expect(TokenKind.Default);
                caseValue = null;
            }
            else throw new ParseException("假如语句中需要使用‘为’或‘为其他’标签", Current.Line, Current.Col);
            Expect(TokenKind.Colon, "假如分支标签后缺少冒号 ':'");
            var statements = new List<AstNode>();
            while (!Check(TokenKind.Case) && !Check(TokenKind.Default) && !Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
                statements.Add(ParseStatement());
            cases.Add(new SwitchCaseNode(caseValue, new BlockNode(statements, label.Line, label.Col), label.Line, label.Col));
        }
        Expect(TokenKind.RBrace, "假如语句缺少右花括号 '}'");
        return new SwitchNode(value, cases, keyword.Line, keyword.Col);
    }

    private BlockNode ParseBlock()
    {
        Token open = Expect(TokenKind.LBrace, "缺少左花括号 '{'");
        var stmts = new List<AstNode>();
        while (!Check(TokenKind.RBrace) && !Check(TokenKind.Eof))
            stmts.Add(ParseStatement());
        if (Check(TokenKind.Eof))
            throw new ParseException($"第 {open.Line} 行的块未闭合：缺少 '}}'", open.Line, open.Col);
        Expect(TokenKind.RBrace);
        return new BlockNode(stmts, open.Line, open.Col);
    }

    // ---------- 表达式（遵循 C# 运算符优先级的核心子集） ----------

    private static bool IsAssignmentOperator(TokenKind kind) => kind is
        TokenKind.Assign or TokenKind.PlusAssign or TokenKind.MinusAssign or TokenKind.StarAssign or TokenKind.SlashAssign or
        TokenKind.PercentAssign or TokenKind.LeftShiftAssign or TokenKind.RightShiftAssign or TokenKind.AndAssign or
        TokenKind.OrAssign or TokenKind.XorAssign;

    private static string AssignmentOperatorText(TokenKind kind) => kind switch
    {
        TokenKind.Assign => "=",
        TokenKind.PlusAssign => "+=",
        TokenKind.MinusAssign => "-=",
        TokenKind.StarAssign => "*=",
        TokenKind.SlashAssign => "/=",
        TokenKind.PercentAssign => "%=",
        TokenKind.LeftShiftAssign => "<<=",
        TokenKind.RightShiftAssign => ">>=",
        TokenKind.AndAssign => "&=",
        TokenKind.OrAssign => "|=",
        TokenKind.XorAssign => "^=",
        _ => throw new InvalidOperationException("不支持的赋值运算符。"),
    };

    private ExprNode ParseExpr() => ParseConditional();

    /// <summary>解析一个独立表达式（供插值字符串的 {…} 递归解析）。</summary>
    public ExprNode ParseStandaloneExpression()
    {
        ExprNode node = ParseConditional();
        if (!Check(TokenKind.Eof))
            throw new ParseException("插值表达式末尾有多余内容", Current.Line, Current.Col);
        return node;
    }

    private ExprNode ParseConditional()
    {
        ExprNode condition = ParseNullCoalescing();
        if (!Check(TokenKind.Question)) return condition;
        Token question = Expect(TokenKind.Question);
        ExprNode whenTrue = ParseExpr();
        Expect(TokenKind.Colon, "条件表达式缺少冒号 ':'");
        ExprNode whenFalse = ParseConditional();
        return new ConditionalNode(condition, whenTrue, whenFalse, question.Line, question.Col);
    }

    /// <summary>空合并 ?? 右结合，优先级低于 ||、高于 ?:。</summary>
    private ExprNode ParseNullCoalescing()
    {
        ExprNode left = ParseOr();
        while (Check(TokenKind.QuestionQuestion))
            left = ParseBinaryRight(left, TokenKind.QuestionQuestion, "??", ParseNullCoalescing);
        return left;
    }

    private ExprNode ParseOr()
    {
        ExprNode left = ParseAnd();
        while (Check(TokenKind.OrOr)) left = ParseBinaryRight(left, TokenKind.OrOr, "||", ParseAnd);
        return left;
    }

    private ExprNode ParseAnd()
    {
        ExprNode left = ParseBitwiseOr();
        while (Check(TokenKind.AndAnd)) left = ParseBinaryRight(left, TokenKind.AndAnd, "&&", ParseBitwiseOr);
        return left;
    }

    private ExprNode ParseBitwiseOr()
    {
        ExprNode left = ParseBitwiseXor();
        while (Check(TokenKind.Pipe)) left = ParseBinaryRight(left, TokenKind.Pipe, "|", ParseBitwiseXor);
        return left;
    }

    private ExprNode ParseBitwiseXor()
    {
        ExprNode left = ParseBitwiseAnd();
        while (Check(TokenKind.Caret)) left = ParseBinaryRight(left, TokenKind.Caret, "^", ParseBitwiseAnd);
        return left;
    }

    private ExprNode ParseBitwiseAnd()
    {
        ExprNode left = ParseEquality();
        while (Check(TokenKind.Ampersand)) left = ParseBinaryRight(left, TokenKind.Ampersand, "&", ParseEquality);
        return left;
    }

    private ExprNode ParseEquality()
    {
        ExprNode left = ParseRelational();
        while (Check(TokenKind.Eq) || Check(TokenKind.Ne))
        {
            Token op = Current;
            Expect(op.Kind);
            left = new BinaryNode(left, op.Kind == TokenKind.Eq ? "==" : "!=", ParseRelational(), op.Line, op.Col);
        }
        return left;
    }

    private ExprNode ParseRelational()
    {
        ExprNode left = ParseShift();
        while (Check(TokenKind.Lt) || Check(TokenKind.Le) || Check(TokenKind.Gt) || Check(TokenKind.Ge) || Check(TokenKind.Is) || Check(TokenKind.As))
        {
            Token op = Current;
            string cs = op.Kind switch
            {
                TokenKind.Lt => "<",
                TokenKind.Le => "<=",
                TokenKind.Gt => ">",
                TokenKind.Is => "is",
                TokenKind.As => "as",
                _ => ">=",
            };
            Expect(op.Kind);
            left = new BinaryNode(left, cs, ParseShift(), op.Line, op.Col);
        }
        return left;
    }

    private ExprNode ParseShift()
    {
        ExprNode left = ParseAdditive();
        while (Check(TokenKind.LeftShift) || Check(TokenKind.RightShift))
        {
            Token op = Current;
            Expect(op.Kind);
            left = new BinaryNode(left, op.Kind == TokenKind.LeftShift ? "<<" : ">>", ParseAdditive(), op.Line, op.Col);
        }
        return left;
    }

    private ExprNode ParseAdditive()
    {
        ExprNode left = ParseMultiplicative();
        while (Check(TokenKind.Plus) || Check(TokenKind.Minus))
        {
            Token op = Current;
            Expect(op.Kind);
            left = new BinaryNode(left, op.Kind == TokenKind.Plus ? "+" : "-", ParseMultiplicative(), op.Line, op.Col);
        }
        return left;
    }

    private ExprNode ParseMultiplicative()
    {
        ExprNode left = ParseUnary();
        while (Check(TokenKind.Star) || Check(TokenKind.Slash) || Check(TokenKind.Percent))
        {
            Token op = Current;
            string cs = op.Kind == TokenKind.Star ? "*" : op.Kind == TokenKind.Slash ? "/" : "%";
            Expect(op.Kind);
            left = new BinaryNode(left, cs, ParseUnary(), op.Line, op.Col);
        }
        return left;
    }

    private ExprNode ParseBinaryRight(ExprNode left, TokenKind kind, string op, Func<ExprNode> parseRight)
    {
        Token token = Current;
        Expect(kind);
        return new BinaryNode(left, op, parseRight(), token.Line, token.Col);
    }

    private ExprNode ParseUnary()
    {
        if (Check(TokenKind.Not) || Check(TokenKind.Tilde) || Check(TokenKind.Plus) || Check(TokenKind.Minus) ||
            Check(TokenKind.Increment) || Check(TokenKind.Decrement))
        {
            Token op = Current;
            Expect(op.Kind);
            string unaryOperator = op.Kind switch
            {
                TokenKind.Not => "!",
                TokenKind.Tilde => "~",
                TokenKind.Plus => "+",
                TokenKind.Minus => "-",
                TokenKind.Increment => "pre++",
                _ => "pre--",
            };
            ExprNode operand = ParseUnary();
            if (unaryOperator is "pre++" or "pre--" && operand is not IdentifierNode)
                throw new ParseException("自增/自减运算符只能用于变量", op.Line, op.Col);
            return new UnaryNode(unaryOperator, operand, op.Line, op.Col);
        }
        if (Check(TokenKind.Ampersand))
        {
            Token op = Expect(TokenKind.Ampersand);
            ExprNode operand = ParseUnary();
            if (operand is not IdentifierNode)
                throw new ParseException("取地址运算符 '&' 只能用于变量", op.Line, op.Col);
            return new UnaryNode("&", operand, op.Line, op.Col);
        }
        if (Check(TokenKind.Star))
        {
            Token op = Expect(TokenKind.Star);
            ExprNode operand = ParseUnary();
            return new UnaryNode("*", operand, op.Line, op.Col);
        }
        if (Check(TokenKind.Minus))
        {
            Token op = Expect(TokenKind.Minus);
            return new UnaryNode("-", ParseUnary(), op.Line, op.Col);
        }
        if (IsExplicitCastStart())
        {
            Token open = Expect(TokenKind.LParen);
            Token type = Expect(TokenKind.Identifier);
            Expect(TokenKind.RParen);
            return new CastNode(type.Text, ParseUnary(), open.Line, open.Col);
        }
        return ParsePrimary();
    }

    private bool IsExplicitCastStart() =>
        Check(TokenKind.LParen) && Peek(1).Kind == TokenKind.Identifier && Peek(2).Kind == TokenKind.RParen &&
        IsSupportedCastType(Peek(1).Text) && CanStartUnary(Peek(3).Kind);

    private static bool IsSupportedCastType(string typeName) => typeName is
        "bool" or "byte" or "char" or "decimal" or "double" or "float" or "int" or "long" or "object" or "sbyte" or "short" or "string" or "uint" or "ulong" or "ushort" or "dynamic" or "DateTime" or
        "逻辑" or "字节" or "字符" or "十进制" or "小数" or "单精度小数" or "整数" or "长整数" or "对象" or "有符号字节" or "短整数" or "文本" or "字符串" or "无符号整数" or "无符号长整数" or "无符号短整数" or "动态" or "日期时间";

    private static bool CanStartUnary(TokenKind kind) => kind is
        TokenKind.Identifier or TokenKind.Number or TokenKind.String or TokenKind.VerbatimString or TokenKind.RawString or
        TokenKind.InterpolatedString or TokenKind.InterpolatedVerbatimString or TokenKind.InterpolatedRawString or
        TokenKind.Character or TokenKind.True or TokenKind.False or TokenKind.Null or TokenKind.LParen or TokenKind.LBracket or TokenKind.Create or
        TokenKind.Not or TokenKind.Tilde or TokenKind.Plus or TokenKind.Minus or TokenKind.Increment or TokenKind.Decrement or TokenKind.Ampersand or TokenKind.Star or TokenKind.BuiltinPrint or TokenKind.BuiltinInput or TokenKind.BuiltinControlText or
        TokenKind.BuiltinSetControlText or TokenKind.BuiltinMessageBox or TokenKind.BuiltinAskQuestion or
        TokenKind.BuiltinAskConfirm or TokenKind.BuiltinShowWarning or TokenKind.BuiltinShowError or TokenKind.BuiltinShowInfo or
        TokenKind.BuiltinShowForm or TokenKind.BuiltinHideForm or TokenKind.BuiltinCloseForm or
        TokenKind.BuiltinReadBoolTag or TokenKind.BuiltinReadInt16Tag or TokenKind.BuiltinWriteBoolTag or TokenKind.BuiltinWriteInt16Tag or TokenKind.BuiltinApiCall;

    private static double ParseNumberValue(string text)
    {
        string normalized = text.Replace("_", string.Empty, StringComparison.Ordinal);
        if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            int radix = normalized[1] is 'x' or 'X' ? 16 : 2;
            string digitsAndSuffix = normalized[2..];
            int suffixStart = digitsAndSuffix.Length;
            while (suffixStart > 0 && digitsAndSuffix[suffixStart - 1] is 'u' or 'U' or 'l' or 'L') suffixStart--;
            return Convert.ToUInt64(digitsAndSuffix[..suffixStart], radix);
        }
        int end = normalized.Length;
        while (end > 0 && char.IsLetter(normalized[end - 1])) end--;
        return double.Parse(normalized[..end], NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private ExprNode ParsePrimary()
    {
        Token t = Current;
        switch (t.Kind)
        {
            case TokenKind.Number:
                Expect(TokenKind.Number);
                return new NumberNode(ParseNumberValue(t.Text), t.Line, t.Col, t.Text);
            case TokenKind.String:
                Expect(TokenKind.String);
                return new StringNode(t.Text, t.Line, t.Col);
            case TokenKind.VerbatimString:
            case TokenKind.RawString:
                Expect(t.Kind);
                return new VerbatimStringNode(t.Text, t.Line, t.Col);
            case TokenKind.InterpolatedString:
            case TokenKind.InterpolatedVerbatimString:
            case TokenKind.InterpolatedRawString:
            {
                Expect(t.Kind);
                string[] parts = t.Text.Split(EplLexer.SegmentSeparator);
                var literals = new List<string>();
                var holes = new List<ExprNode>();
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i % 2 == 0) { literals.Add(parts[i]); continue; }
                    string expressionText = parts[i];
                    if (string.IsNullOrWhiteSpace(expressionText))
                        throw new ParseException("插值表达式不能为空", t.Line, t.Col);
                    List<Token> subTokens = new EplLexer(expressionText).Tokenize();
                    holes.Add(new Parser(subTokens).ParseStandaloneExpression());
                }
                return new InterpolatedStringNode(literals, holes,
                    t.Kind != TokenKind.InterpolatedString, t.Line, t.Col);
            }
            case TokenKind.Character:
                Expect(TokenKind.Character);
                return new CharacterNode(t.Text[0], t.Line, t.Col);
            case TokenKind.True:
                Expect(TokenKind.True);
                return new BoolNode(true, t.Line, t.Col);
            case TokenKind.False:
                Expect(TokenKind.False);
                return new BoolNode(false, t.Line, t.Col);
            case TokenKind.Null:
                Expect(TokenKind.Null);
                return new NullNode(t.Line, t.Col);
            case TokenKind.LParen:
            {
                Expect(TokenKind.LParen);
                ExprNode inner = ParseExpr();
                Expect(TokenKind.RParen, "表达式缺少右括号 ')'");
                return inner;
            }
            case TokenKind.Create:
            {
                Expect(TokenKind.Create);
                if (Check(TokenKind.Identifier))
                {
                    string typeName = ParseTypeReference();
                    if (Check(TokenKind.LParen))
                    {
                        Expect(TokenKind.LParen);
                        Expect(TokenKind.RParen, "创建对象目前不接受构造参数");
                        return new ObjectCreationNode(typeName, t.Line, t.Col);
                    }
                    Expect(TokenKind.LBracket, "创建数组需要长度或空数组长度 '[]'");
                    if (Check(TokenKind.RBracket))
                    {
                        Expect(TokenKind.RBracket);
                        if (!Check(TokenKind.LBrace))
                            throw new ParseException("空长度数组创建需要数组初始值", Current.Line, Current.Col);
                        return ParseBraceArrayInitializer();
                    }
                    ExprNode length = ParseExpr();
                    Expect(TokenKind.RBracket, "创建数组缺少右方括号 ']'");
                    return new ArrayCreationNode(typeName, length, t.Line, t.Col);
                }
                if (Check(TokenKind.LParen))
                    return new CallNode(t.Text, ParseCallArguments(t.Text), t.Line, t.Col);
                throw new ParseException("‘创建’需要对象类型、数组长度或作为子程序调用", t.Line, t.Col);
            }
            case TokenKind.LBracket:
            {
                Expect(TokenKind.LBracket);
                var items = new List<ExprNode>();
                if (!Check(TokenKind.RBracket))
                {
                    items.Add(ParseExpr());
                    while (Check(TokenKind.Comma))
                    {
                        Expect(TokenKind.Comma);
                        items.Add(ParseExpr());
                    }
                }
                Expect(TokenKind.RBracket, "数组字面量缺少右括号 ']'");
                return new ArrayLiteralNode(items, t.Line, t.Col);
            }
            case TokenKind.Identifier:
            case TokenKind.BuiltinPrint:
            case TokenKind.BuiltinInput:
            case TokenKind.BuiltinControlText:
            case TokenKind.BuiltinSetControlText:
            case TokenKind.BuiltinMessageBox:
            case TokenKind.BuiltinAskQuestion:
            case TokenKind.BuiltinAskConfirm:
            case TokenKind.BuiltinShowWarning:
            case TokenKind.BuiltinShowError:
            case TokenKind.BuiltinShowInfo:
            case TokenKind.BuiltinShowForm:
            case TokenKind.BuiltinHideForm:
            case TokenKind.BuiltinCloseForm:
            case TokenKind.BuiltinReadBoolTag:
            case TokenKind.BuiltinReadInt16Tag:
            case TokenKind.BuiltinWriteBoolTag:
            case TokenKind.BuiltinWriteInt16Tag:
            case TokenKind.BuiltinApiCall:
            {
                string name = t.Text;
                Expect(t.Kind);
                if (t.Kind == TokenKind.Identifier && (Check(TokenKind.Dot) || Check(TokenKind.QuestionDot)))
                {
                    bool nullConditional = Check(TokenKind.QuestionDot);
                    Expect(nullConditional ? TokenKind.QuestionDot : TokenKind.Dot);
                    Token member = Current;
                    if (!IsCallableName(member.Kind))
                        throw new ParseException("组件成员名称缺失", member.Line, member.Col);
                    Expect(member.Kind);
                    var memberPath = new List<string> { name, member.Text };
                    if (!nullConditional)
                    {
                        while (Check(TokenKind.Dot) && Peek(1).Kind == TokenKind.Identifier)
                        {
                            Expect(TokenKind.Dot);
                            memberPath.Add(Expect(TokenKind.Identifier).Text);
                        }
                    }
                    string instanceName = string.Join(".", memberPath.Take(memberPath.Count - 1));
                    string memberName = memberPath[^1];
                    List<string>? memberTypeArguments = IsGenericMethodInvocation() ? ParseGenericMethodTypeArguments() : null;
                    if (Check(TokenKind.LParen))
                    {
                        List<ExprNode> memberArgs = ParseCallArguments(memberName);
                        return nullConditional
                            ? new NullConditionalMemberCallNode(name, memberName, memberArgs, t.Line, t.Col, memberTypeArguments)
                            : new MemberCallNode(instanceName, memberName, memberArgs, t.Line, t.Col, memberTypeArguments);
                    }
                    if (member.Kind == TokenKind.Identifier)
                        return nullConditional
                            ? new NullConditionalMemberAccessNode(name, memberName, t.Line, t.Col)
                            : new MemberAccessNode(instanceName, memberName, t.Line, t.Col);
                    throw new ParseException($"组件成员 '{memberName}' 不是有效属性或方法", member.Line, member.Col);
                }
                List<string>? typeArguments = IsGenericMethodInvocation() ? ParseGenericMethodTypeArguments() : null;
                if (Check(TokenKind.LParen))
                {
                    List<ExprNode> args = ParseCallArguments(name);
                    return new CallNode(name, args, t.Line, t.Col, typeArguments);
                }
                if (typeArguments is not null)
                    throw new ParseException("泛型方法类型参数后需要调用括号 '('", Current.Line, Current.Col);
                if (t.Kind == TokenKind.Identifier && Check(TokenKind.LBracket))
                {
                    Expect(TokenKind.LBracket);
                    ExprNode index = ParseExpr();
                    Expect(TokenKind.RBracket, "数组下标缺少右括号 ']'");
                    return new IndexAccessNode(new IdentifierNode(name, t.Line, t.Col), index, t.Line, t.Col);
                }
                if (t.Kind == TokenKind.Identifier)
                {
                    var identifier = new IdentifierNode(name, t.Line, t.Col);
                    if (Check(TokenKind.Increment) || Check(TokenKind.Decrement))
                    {
                        Token op = Current;
                        Expect(op.Kind);
                        return new UnaryNode(op.Kind == TokenKind.Increment ? "post++" : "post--", identifier, op.Line, op.Col);
                    }
                    return identifier;
                }
                throw new ParseException($"命令 '{name}' 必须以 '(' 开始调用，如 {name}(…)", t.Line, t.Col);
            }
            default:
                throw new ParseException($"意外的符号 '{t.Text}'", t.Line, t.Col);
        }
    }

    private List<ExprNode> ParseCallArguments(string name)
    {
        Expect(TokenKind.LParen);
        var args = new List<ExprNode>();
        if (!Check(TokenKind.RParen))
        {
            args.Add(ParseExpr());
            while (Check(TokenKind.Comma))
            {
                Expect(TokenKind.Comma);
                args.Add(ParseExpr());
            }
        }
        Expect(TokenKind.RParen, $"'{name}' 调用缺少右括号 ')'");
        return args;
    }

    private static bool IsCallableName(TokenKind kind) => kind is
        TokenKind.Identifier or TokenKind.BuiltinReadBoolTag or TokenKind.BuiltinReadInt16Tag or
        TokenKind.BuiltinWriteBoolTag or TokenKind.BuiltinWriteInt16Tag;

    // ---------- Token 辅助 ----------

    private Token Current => _pendingGenericClose
        ? new Token(TokenKind.Gt, ">", _tokens[Math.Min(_pos - 1, _tokens.Count - 1)].Line, _tokens[Math.Min(_pos - 1, _tokens.Count - 1)].Col + 1)
        : _tokens[Math.Min(_pos, _tokens.Count - 1)];

    private Token Peek(int n)
    {
        if (_pendingGenericClose)
            return n == 0 ? Current : _tokens[Math.Min(_pos + n - 1, _tokens.Count - 1)];
        return _tokens[Math.Min(_pos + n, _tokens.Count - 1)];
    }

    private bool Check(TokenKind kind) => Current.Kind == kind;

    private Token ExpectIdentifierLike(string message)
    {
        if (Current.Kind == TokenKind.Identifier || Current.Kind == TokenKind.Create)
            return Expect(Current.Kind);
        return Expect(TokenKind.Identifier, message);
    }

    private Token Expect(TokenKind kind, string? message = null)
    {
        Token t = Current;
        if (t.Kind != kind)
        {
            string what = message ?? (kind == TokenKind.Eof ? $"意外的符号 '{t.Text}'" : $"缺少 '{Describe(kind)}'");
            throw new ParseException($"{what}（实际为 '{(t.Kind == TokenKind.Eof ? "文件结尾" : t.Text)}'）", t.Line, t.Col);
        }
        if (_pendingGenericClose && kind == TokenKind.Gt)
            _pendingGenericClose = false;
        else if (_pos < _tokens.Count - 1)
            _pos++;
        return t;
    }

    private Token ExpectGenericGreaterThan(string message)
    {
        if (Check(TokenKind.RightShift))
        {
            Token rightShift = Expect(TokenKind.RightShift);
            _pendingGenericClose = true;
            return rightShift;
        }
        return Expect(TokenKind.Gt, message);
    }

    private void ExpectSemicolon(string what) =>
        Expect(TokenKind.Semicolon, $"{what} 缺少分号 ';'");

    private static string Describe(TokenKind kind) => kind switch
    {
        TokenKind.LParen => "左括号 '('" ,
        TokenKind.RParen => "右括号 ')'",
        TokenKind.LBrace => "左花括号 '{'",
        TokenKind.RBrace => "右花括号 '}'",
        TokenKind.Semicolon => "分号 ';'",
        _ => kind.ToString(),
    };
}
