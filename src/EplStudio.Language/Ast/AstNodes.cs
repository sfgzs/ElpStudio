namespace EplStudio.Language.Ast;

/// <summary>
/// AST 根节点：顶层语句（进 Main 入口） + 子程序集合。
/// 每个节点携带源码行列号，供转译行号映射与错误定位。
/// </summary>
public abstract record AstNode(int Line, int Col);

public record ProgramNode(List<AstNode> TopLevel, List<FuncDeclNode> Funcs, int Line, int Col,
    List<ClassDeclNode>? Classes = null, List<InterfaceDeclNode>? Interfaces = null, List<EnumDeclNode>? Enums = null,
    List<string>? UsingDirectives = null)
    : AstNode(Line, Col);

public record FuncDeclNode(string Name, List<string> Params, BlockNode Body, int Line, int Col,
    string ReturnType = "动态", string Visibility = "私有", bool IsStatic = true, List<string>? ParameterTypes = null)
    : AstNode(Line, Col);

public record ClassDeclNode(string Name, string? BaseType, string Visibility, List<AstNode> Members, int Line, int Col,
    List<string>? ImplementedInterfaces = null, bool IsStruct = false)
    : AstNode(Line, Col);

public record ClassMethodNode(string Name, string ReturnType, List<string> Params, string Visibility, BlockNode Body, int Line, int Col,
    List<string>? ParameterTypes = null, bool IsStatic = false)
    : AstNode(Line, Col);

public record PropertyDeclNode(string Name, string TypeName, string Visibility, bool HasGetter, bool HasSetter,
    int Line, int Col, bool IsIndexer = false, string? IndexTypeName = null, string? IndexName = null)
    : AstNode(Line, Col);

public record InterfaceDeclNode(string Name, string Visibility, List<(string Name, string ReturnType, List<string> Params)> Methods, int Line, int Col)
    : AstNode(Line, Col);

public record EnumDeclNode(string Name, string Visibility, List<string> Members, int Line, int Col)
    : AstNode(Line, Col);

public record BlockNode(List<AstNode> Statements, int Line, int Col)
    : AstNode(Line, Col);

// ---------- 语句 ----------

// 变量 x = 值;
public record VarDeclNode(string Name, ExprNode Init, int Line, int Col, bool IsStatic = false, bool IsArray = false, string? TypeName = null, string Visibility = "私有", bool IsConst = false)
    : AstNode(Line, Col);

public record VariableDeclarationGroupNode(List<VarDeclNode> Declarations, int Line, int Col)
    : AstNode(Line, Col);

public record UninitializedNode(int Line, int Col) : ExprNode(Line, Col);

public record ForNode(AstNode? Initializer, ExprNode Condition, AstNode? Iterator, BlockNode Body, int Line, int Col)
    : AstNode(Line, Col);

public record ForeachNode(string TypeName, string Name, ExprNode Collection, BlockNode Body, int Line, int Col)
    : AstNode(Line, Col);

public record DoWhileNode(BlockNode Body, ExprNode Condition, int Line, int Col)
    : AstNode(Line, Col);

public record BreakNode(int Line, int Col) : AstNode(Line, Col);

public record ContinueNode(int Line, int Col) : AstNode(Line, Col);

public record ThrowNode(ExprNode? Exception, int Line, int Col) : AstNode(Line, Col);

public record CatchClauseNode(string? TypeName, string? VariableName, BlockNode Body, int Line, int Col)
    : AstNode(Line, Col);

public record TryNode(BlockNode Body, List<CatchClauseNode> Catches, BlockNode? Finally, int Line, int Col)
    : AstNode(Line, Col);

public record SwitchCaseNode(ExprNode? Value, BlockNode Body, int Line, int Col) : AstNode(Line, Col);

public record SwitchNode(ExprNode Value, List<SwitchCaseNode> Cases, int Line, int Col) : AstNode(Line, Col);

public record IncrementNode(string Name, int Amount, int Line, int Col) : AstNode(Line, Col);

public record IndexAssignNode(string Name, ExprNode Index, ExprNode Value, int Line, int Col, string Operator = "=")
    : AstNode(Line, Col);

// x = 值;
public record AssignNode(string Name, ExprNode Value, int Line, int Col, string Operator = "=")
    : AstNode(Line, Col);

public record PointerAssignNode(string PointerName, ExprNode Value, int Line, int Col, string Operator = "=")
    : AstNode(Line, Col);

public record FixedNode(string TypeName, string PointerName, string ArrayName, BlockNode Body, int Line, int Col)
    : AstNode(Line, Col);

public record MemberAssignNode(string InstanceName, string MemberName, ExprNode Value, int Line, int Col, string Operator = "=")
    : AstNode(Line, Col);

// 表达式作为语句，如 输出("hi"); 或 累加(1);
public record ExprStmtNode(ExprNode Expr, int Line, int Col)
    : AstNode(Line, Col);

// 如果 (条件) { … } 否则 { … }
public record IfNode(ExprNode Cond, BlockNode Then, BlockNode? Else, int Line, int Col)
    : AstNode(Line, Col);

// 循环 (条件) { … }
public record WhileNode(ExprNode Cond, BlockNode Body, int Line, int Col)
    : AstNode(Line, Col);

// 返回 [值];
public record ReturnNode(ExprNode? Value, int Line, int Col)
    : AstNode(Line, Col);

// ---------- 表达式 ----------

public abstract record ExprNode(int Line, int Col) : AstNode(Line, Col);

public record NumberNode(double Value, int Line, int Col, string? RawText = null) : ExprNode(Line, Col);

public record StringNode(string Value, int Line, int Col) : ExprNode(Line, Col);

/// <summary>逐字 / 原始字符串：内容不解释转义，双引号写两遍即可。</summary>
public record VerbatimStringNode(string Value, int Line, int Col) : ExprNode(Line, Col);

/// <summary>插值字符串：LiteralParts 比 Holes 多一项，按「文本-洞-文本-洞-…-文本」交错。</summary>
public record InterpolatedStringNode(List<string> LiteralParts, List<ExprNode> Holes, bool Verbatim, int Line, int Col)
    : ExprNode(Line, Col);

public record CharacterNode(char Value, int Line, int Col) : ExprNode(Line, Col);

public record BoolNode(bool Value, int Line, int Col) : ExprNode(Line, Col);

public record NullNode(int Line, int Col) : ExprNode(Line, Col);

public record IdentifierNode(string Name, int Line, int Col) : ExprNode(Line, Col);

public record CastNode(string TypeName, ExprNode Value, int Line, int Col) : ExprNode(Line, Col);

public record ArrayLiteralNode(List<ExprNode> Items, int Line, int Col) : ExprNode(Line, Col);

public record ObjectCreationNode(string TypeName, int Line, int Col) : ExprNode(Line, Col);

public record ArrayCreationNode(string ElementType, ExprNode Length, int Line, int Col) : ExprNode(Line, Col);

public record IndexAccessNode(ExprNode Target, ExprNode Index, int Line, int Col) : ExprNode(Line, Col);

// Op 为转译目标运算符字符串：算术、比较、位运算、移位与逻辑运算。
public record BinaryNode(ExprNode Left, string Op, ExprNode Right, int Line, int Col)
    : ExprNode(Line, Col);

public record ConditionalNode(ExprNode Condition, ExprNode WhenTrue, ExprNode WhenFalse, int Line, int Col)
    : ExprNode(Line, Col);

// Op 支持一元、取地址、指针解引用和前/后置自增自减。
public record UnaryNode(string Op, ExprNode Operand, int Line, int Col)
    : ExprNode(Line, Col);

public record CallNode(string Name, List<ExprNode> Args, int Line, int Col, List<string>? TypeArguments = null)
    : ExprNode(Line, Col);

public record MemberCallNode(string InstanceName, string MethodName, List<ExprNode> Args, int Line, int Col, List<string>? TypeArguments = null)
    : ExprNode(Line, Col);

public record NullConditionalMemberCallNode(string InstanceName, string MethodName, List<ExprNode> Args, int Line, int Col, List<string>? TypeArguments = null)
    : ExprNode(Line, Col);

public record MemberAccessNode(string InstanceName, string MemberName, int Line, int Col)
    : ExprNode(Line, Col);

public record NullConditionalMemberAccessNode(string InstanceName, string MemberName, int Line, int Col)
    : ExprNode(Line, Col);
