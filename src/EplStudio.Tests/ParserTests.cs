using EplStudio.Language.Ast;
using EplStudio.Language.Diagnostics;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using Xunit;

namespace EplStudio.Tests;

public class ParserTests
{
    private static ProgramNode Parse(string src) =>
        new Parser(new Lexer(src).Tokenize()).ParseProgram();

    [Fact]
    public void 如果_否则()
    {
        var p = Parse("如果 (真) { 输出(\"a\"); } 否则 { 输出(\"b\"); }");
        var n = Assert.IsType<IfNode>(p.TopLevel[0]);
        Assert.NotNull(n.Else);
        Assert.IsType<BlockNode>(n.Then);
    }

    [Fact]
    public void 如果_无否则()
    {
        var p = Parse("如果 (真) { 输出(\"a\"); }");
        var n = Assert.IsType<IfNode>(p.TopLevel[0]);
        Assert.Null(n.Else);
    }

    [Fact]
    public void 否则如果_允许嵌套条件分支()
    {
        ProgramNode program = Parse("如果 (a == 1) { 输出(1); } 否则 如果 (a == 2) { 输出(2); } 否则 { 输出(0); }");

        IfNode outer = Assert.IsType<IfNode>(Assert.Single(program.TopLevel));
        IfNode nested = Assert.IsType<IfNode>(Assert.Single(Assert.IsType<BlockNode>(outer.Else).Statements));
        Assert.NotNull(nested.Else);
    }

    [Fact]
    public void 空条件成员访问和调用_解析为独立节点()
    {
        ProgramNode program = Parse("输出(对象?.名称); 输出(对象?.获取(1));");
        CallNode propertyPrint = Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[0]).Expr);
        CallNode methodPrint = Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[1]).Expr);

        Assert.IsType<NullConditionalMemberAccessNode>(Assert.Single(propertyPrint.Args));
        NullConditionalMemberCallNode call = Assert.IsType<NullConditionalMemberCallNode>(Assert.Single(methodPrint.Args));
        Assert.Equal("获取", call.MethodName);
        Assert.Single(call.Args);
    }

    [Fact]
    public void 泛型方法调用_解析嵌套和多个类型参数且不影响运算符()
    {
        ProgramNode program = Parse("类型.方法<字典<文本, 列表<整数>>, 整数>(值); 输出(a < b); 输出(a >> b); 输出(对象?.获取<文本>(值));");

        MemberCallNode call = Assert.IsType<MemberCallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[0]).Expr);
        Assert.Equal(new[] { "字典<文本, 列表<整数>>", "整数" }, call.TypeArguments);
        BinaryNode comparison = Assert.IsType<BinaryNode>(Assert.Single(Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[1]).Expr).Args));
        Assert.Equal("<", comparison.Op);
        BinaryNode rightShift = Assert.IsType<BinaryNode>(Assert.Single(Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[2]).Expr).Args));
        Assert.Equal(">>", rightShift.Op);
        NullConditionalMemberCallNode nullConditionalCall = Assert.IsType<NullConditionalMemberCallNode>(Assert.Single(Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[3]).Expr).Args));
        Assert.Equal(new[] { "文本" }, nullConditionalCall.TypeArguments);
    }

    [Fact]
    public void 循环()
    {
        var p = Parse("循环 (真) { 输出(1); }");
        var n = Assert.IsType<WhileNode>(p.TopLevel[0]);
        Assert.IsType<BoolNode>(n.Cond);
    }

    [Fact]
    public void 循环语法_解析foreach_doWhile_break_continue及无限for()
    {
        ProgramNode program = Parse("整数[] 数组 = {1, 2}; 遍历(整数 项目 在 数组) { 如果 (项目 == 1) { 继续; } 跳出; } 执行 { 继续; } 循环(假); C循环(; ; ) { break; continue; }");

        ForeachNode foreachLoop = Assert.IsType<ForeachNode>(program.TopLevel[1]);
        Assert.Equal("整数", foreachLoop.TypeName);
        Assert.Equal("项目", foreachLoop.Name);
        Assert.Equal("数组", Assert.IsType<IdentifierNode>(foreachLoop.Collection).Name);
        Assert.IsType<ContinueNode>(Assert.IsType<IfNode>(foreachLoop.Body.Statements[0]).Then.Statements[0]);
        Assert.IsType<BreakNode>(foreachLoop.Body.Statements[1]);
        DoWhileNode doWhile = Assert.IsType<DoWhileNode>(program.TopLevel[2]);
        Assert.IsType<ContinueNode>(Assert.Single(doWhile.Body.Statements));
        ForNode infiniteFor = Assert.IsType<ForNode>(program.TopLevel[3]);
        Assert.Null(infiniteFor.Initializer);
        Assert.True(Assert.IsType<BoolNode>(infiniteFor.Condition).Value);
        Assert.Null(infiniteFor.Iterator);
    }

    [Fact]
    public void CSharp循环关键字别名_解析所有循环结构及条件分支()
    {
        ProgramNode program = Parse("int a = 10; while (a < 20) { if (a == 15) { a++; continue; } a = a + 1; } for (int i = 0; i < 2; i++) { foreach (int item in items) { if (item == i) { break; } else { continue; } } } do { a--; } while (a > 0); for (;;) { break; }");

        Assert.Equal(5, program.TopLevel.Count);
        WhileNode whileLoop = Assert.IsType<WhileNode>(program.TopLevel[1]);
        Assert.IsType<IfNode>(whileLoop.Body.Statements[0]);
        ForNode forLoop = Assert.IsType<ForNode>(program.TopLevel[2]);
        ForeachNode foreachLoop = Assert.IsType<ForeachNode>(Assert.Single(forLoop.Body.Statements));
        Assert.IsType<IfNode>(Assert.Single(foreachLoop.Body.Statements));
        Assert.IsType<DoWhileNode>(program.TopLevel[3]);
        ForNode infiniteFor = Assert.IsType<ForNode>(program.TopLevel[4]);
        Assert.True(Assert.IsType<BoolNode>(infiniteFor.Condition).Value);
    }

    [Fact]
    public void EPL引用指令_解析中文引用并兼容using()
    {
        ProgramNode program = Parse("引用 MainForm; using System.Collections.Generic; 输出(1);");

        Assert.Equal(new[] { "MainForm", "System.Collections.Generic" }, program.UsingDirectives);
        Assert.Single(program.TopLevel);
    }

    [Fact]
    public void CSharp教程程序外壳_解析using_namespace_class_Main和泛型集合()
    {
        ProgramNode program = Parse("using System; using System.Collections.Generic; namespace Loops { class Program { static void Main(string[] args) { int[] values = new int[] { 0, 1, 1, 2 }; List<string> names = new List<string>(); names.Add(\"Runoob\"); foreach (int value in values) { Console.WriteLine(value); } Console.ReadKey(); } } }");

        Assert.Equal(5, program.TopLevel.Count);
        Assert.IsType<ForeachNode>(program.TopLevel[3]);
        Assert.IsType<ExprStmtNode>(program.TopLevel[4]);
        Assert.Empty(program.Classes!);
        Assert.Equal(new[] { "System", "System.Collections.Generic" }, program.UsingDirectives);
        VarDeclNode list = Assert.IsType<VarDeclNode>(program.TopLevel[1]);
        Assert.Equal("List<string>", list.TypeName);
    }

    [Fact]
    public void CSharp静态Main入口_提取为程序入口语句()
    {
        ProgramNode program = Parse("namespace Demo { class Sample { static void Main(string[] args) { int value = 1; Console.WriteLine(value); } } }");

        Assert.Equal(2, program.TopLevel.Count);
        Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        Assert.Empty(program.Classes!);
    }

    [Fact]
    public void 子程序_声明与返回()
    {
        var p = Parse("子程序 加(a, b) { 返回 a + b; }");
        var f = Assert.Single(p.Funcs);
        Assert.Equal("加", f.Name);
        Assert.Equal(new[] { "a", "b" }, f.Params);
        Assert.IsType<ReturnNode>(f.Body.Statements[0]);
    }

    [Fact]
    public void 缺分号_报错带行号()
    {
        var ex = Assert.Throws<ParseException>(() => Parse("输出(1);\n输出(2)"));
        Assert.Equal(2, ex.Line);
        Assert.Contains("分号", ex.Message);
    }

    [Fact]
    public void 缺少右括号_报错()
    {
        Assert.Throws<ParseException>(() => Parse("如果 (真 { }"));
    }

    [Fact]
    public void 内置函数必须带括号()
    {
        Assert.Throws<ParseException>(() => Parse("输出 1;"));
    }

    [Fact]
    public void 多行语法错误_一次恢复并收集多个诊断()
    {
        var parser = new Parser(new Lexer("输出(1)\n输出(2)\n输出(3);").Tokenize());

        ProgramNode program = parser.ParseProgramRecovering();

        Assert.Equal(2, parser.Diagnostics.Count);
        Assert.Equal(new[] { 2, 3 }, parser.Diagnostics.Select(diagnostic => diagnostic.Line));
        Assert.Single(program.TopLevel);
        Assert.All(program.TopLevel, node => Assert.IsType<ExprStmtNode>(node));
    }

    [Fact]
    public void 乘除优先于加减()
    {
        var p = Parse("循环 (1 + 2 * 3 > 0) {}");
        var w = Assert.IsType<WhileNode>(p.TopLevel[0]);
        var gt = Assert.IsType<BinaryNode>(w.Cond);
        Assert.Equal(">", gt.Op);
        var plus = Assert.IsType<BinaryNode>(gt.Left);
        Assert.Equal("+", plus.Op);
        var star = Assert.IsType<BinaryNode>(plus.Right);
        Assert.Equal("*", star.Op);
    }

    [Fact]
    public void 运算符优先级_位运算移位逻辑与条件表达式()
    {
        ProgramNode program = Parse("输出(1 + 2 << 3 == 4 & 5 ^ 6 | 7 && 真 || 假 ? 8 : 9 ? 10 : 11);");
        ConditionalNode outer = Assert.IsType<ConditionalNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[0]).Expr is CallNode call ? call.Args[0] : null);
        Assert.IsType<ConditionalNode>(outer.WhenFalse);
        BinaryNode logicalOr = Assert.IsType<BinaryNode>(outer.Condition);
        Assert.Equal("||", logicalOr.Op);
        BinaryNode logicalAnd = Assert.IsType<BinaryNode>(logicalOr.Left);
        Assert.Equal("&&", logicalAnd.Op);
        BinaryNode bitOr = Assert.IsType<BinaryNode>(logicalAnd.Left);
        Assert.Equal("|", bitOr.Op);
        BinaryNode bitXor = Assert.IsType<BinaryNode>(bitOr.Left);
        Assert.Equal("^", bitXor.Op);
        BinaryNode bitAnd = Assert.IsType<BinaryNode>(bitXor.Left);
        Assert.Equal("&", bitAnd.Op);
        BinaryNode equals = Assert.IsType<BinaryNode>(bitAnd.Left);
        Assert.Equal("==", equals.Op);
        BinaryNode shift = Assert.IsType<BinaryNode>(equals.Left);
        Assert.Equal("<<", shift.Op);
        Assert.Equal("+", Assert.IsType<BinaryNode>(shift.Left).Op);
    }

    [Fact]
    public void 真_假字面量()
    {
        var p = Parse("如果 (真) {} 如果 (假) {}");
        var n1 = Assert.IsType<IfNode>(p.TopLevel[0]);
        var n2 = Assert.IsType<IfNode>(p.TopLevel[1]);
        Assert.True(Assert.IsType<BoolNode>(n1.Cond).Value);
        Assert.False(Assert.IsType<BoolNode>(n2.Cond).Value);
    }

    [Fact]
    public void 变量声明与赋值()
    {
        var p = Parse("变量 x = 1;\nx = 2;");
        Assert.IsType<VarDeclNode>(p.TopLevel[0]);
        Assert.IsType<AssignNode>(p.TopLevel[1]);
    }

    [Fact]
    public void 强类型变量_允许无初值和同类型列表声明()
    {
        ProgramNode program = Parse("整数 i, j, k; 短整数 a; a = 10; 整数 d = 3, f = 5;");

        VariableDeclarationGroupNode group = Assert.IsType<VariableDeclarationGroupNode>(program.TopLevel[0]);
        Assert.Equal(new[] { "i", "j", "k" }, group.Declarations.Select(declaration => declaration.Name));
        Assert.All(group.Declarations, declaration => Assert.IsType<UninitializedNode>(declaration.Init));
        Assert.IsType<UninitializedNode>(Assert.IsType<VarDeclNode>(program.TopLevel[1]).Init);
        Assert.IsType<AssignNode>(program.TopLevel[2]);
        Assert.Equal(new[] { "d", "f" }, Assert.IsType<VariableDeclarationGroupNode>(program.TopLevel[3]).Declarations.Select(declaration => declaration.Name));
    }

    [Fact]
    public void 静态变量和数组声明及下标读写()
    {
        ProgramNode program = Parse("静态变量 次数 = 0; 数组变量 数值 = [1, 2]; 数值[0] = 3; 变量 首项 = 数值[0];");

        VarDeclNode staticVariable = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        Assert.True(staticVariable.IsStatic);
        Assert.False(staticVariable.IsArray);

        VarDeclNode arrayVariable = Assert.IsType<VarDeclNode>(program.TopLevel[1]);
        Assert.False(arrayVariable.IsStatic);
        Assert.True(arrayVariable.IsArray);
        Assert.Equal(2, Assert.IsType<ArrayLiteralNode>(arrayVariable.Init).Items.Count);
        Assert.IsType<IndexAssignNode>(program.TopLevel[2]);
        Assert.IsType<IndexAccessNode>(Assert.IsType<VarDeclNode>(program.TopLevel[3]).Init);
    }

    [Fact]
    public void 启动方法_支持对照表中的强类型签名()
    {
        ProgramNode program = Parse("公开 静态 整数 启动(文本[] 参数) { 返回 0; }");
        FuncDeclNode startup = Assert.Single(program.Funcs);

        Assert.Equal("启动", startup.Name);
        Assert.Equal("整数", startup.ReturnType);
        Assert.True(startup.IsStatic);
        Assert.Equal(new[] { "文本[]" }, startup.ParameterTypes);
    }

    [Fact]
    public void 类型数组创建_switch和C循环()
    {
        ProgramNode program = Parse("整数 数量 = 3; 整数[] 项目 = {1, 2, 3}; 整数[] 新数组 = 创建 整数[数量]; 假如(数量) { 为 1: 输出(1); 为其他: 输出(0); } C循环(整数 i = 0; i < 10; i++) { 输出(i); }");

        Assert.Equal("整数", Assert.IsType<VarDeclNode>(program.TopLevel[0]).TypeName);
        Assert.True(Assert.IsType<VarDeclNode>(program.TopLevel[1]).IsArray);
        Assert.IsType<ArrayCreationNode>(Assert.IsType<VarDeclNode>(program.TopLevel[2]).Init);
        Assert.IsType<SwitchNode>(program.TopLevel[3]);
        ForNode loop = Assert.IsType<ForNode>(program.TopLevel[4]);
        Assert.IsType<VarDeclNode>(loop.Initializer);
        Assert.IsType<IncrementNode>(loop.Iterator);
    }

    [Fact]
    public void 常量_必须有类型且必须初始化()
    {
        ProgramNode program = Parse("常量 整数 最大数量 = 100;");
        VarDeclNode declaration = Assert.IsType<VarDeclNode>(Assert.Single(program.TopLevel));

        Assert.True(declaration.IsConst);
        Assert.Equal("整数", declaration.TypeName);
        Assert.IsType<NumberNode>(declaration.Init);
        Assert.Throws<ParseException>(() => Parse("常量 整数 缺少初值;"));
    }

    [Fact]
    public void 显式类型转换_解析为Cast节点()
    {
        ProgramNode program = Parse("整数 值 = (int)3.7; 逻辑 成功 = (逻辑)真; 变量 原样 = (值);");

        CastNode cast = Assert.IsType<CastNode>(Assert.IsType<VarDeclNode>(program.TopLevel[0]).Init);
        Assert.Equal("int", cast.TypeName);
        Assert.IsType<NumberNode>(cast.Value);
        Assert.IsType<CastNode>(Assert.IsType<VarDeclNode>(program.TopLevel[1]).Init);
        Assert.IsType<IdentifierNode>(Assert.IsType<VarDeclNode>(program.TopLevel[2]).Init);
    }

    [Fact]
    public void 指针声明取地址解引用及赋值()
    {
        ProgramNode program = Parse("整数 值 = 10; 整数* 指针 = &值; *指针 = 20; 输出(*指针);");

        VarDeclNode pointer = Assert.IsType<VarDeclNode>(program.TopLevel[1]);
        Assert.Equal("整数*", pointer.TypeName);
        UnaryNode address = Assert.IsType<UnaryNode>(pointer.Init);
        Assert.Equal("&", address.Op);
        Assert.Equal("值", Assert.IsType<IdentifierNode>(address.Operand).Name);
        Assert.IsType<PointerAssignNode>(program.TopLevel[2]);
        CallNode output = Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[3]).Expr);
        Assert.Equal("*", Assert.IsType<UnaryNode>(Assert.Single(output.Args)).Op);
    }

    [Fact]
    public void 指针参数和固定语句_解析类型与作用域()
    {
        ProgramNode program = Parse("公开 整数 修改(整数* 指针) { 返回 *指针; } 固定 (整数* 数组指针 = 数组) { 输出(数组指针[0]); }");

        FuncDeclNode function = Assert.Single(program.Funcs);
        Assert.Equal("整数*", Assert.Single(function.ParameterTypes!));
        FixedNode fixedStatement = Assert.IsType<FixedNode>(Assert.Single(program.TopLevel));
        Assert.Equal("整数", fixedStatement.TypeName);
        Assert.Equal("数组指针", fixedStatement.PointerName);
        Assert.Equal("数组", fixedStatement.ArrayName);
    }

    [Fact]
    public void 指针语法不改变普通乘法表达式解析()
    {
        ProgramNode program = Parse("左 * 右;");

        BinaryNode multiplication = Assert.IsType<BinaryNode>(Assert.IsType<ExprStmtNode>(Assert.Single(program.TopLevel)).Expr);
        Assert.Equal("*", multiplication.Op);
    }

    [Fact]
    public void 二级指针_给出语法诊断()
    {
        ParseException exception = Assert.Throws<ParseException>(() => Parse("整数** 指针 = 0;"));

        Assert.Contains("单级指针", exception.Message);
    }

    [Fact]
    public void 类接口枚举及对象创建()
    {
        ProgramNode program = Parse("公开 类 样例 <基类型 = 基类, 接口 = 可运行> { 公开 整数 值 = 1; 公开 整数 获取(整数 加数) { 返回 值 + 加数; } 公开 子程序 运行() { } } 公开 接口 可运行 { 子程序 运行(); } 公开 枚举 状态 { 空闲, 运行中 } 样例 对象 = 创建 样例(); 输出(对象.获取());");

        Assert.Equal("基类", Assert.Single(program.Classes!).BaseType);
        Assert.Equal("可运行", Assert.Single(program.Classes[0].ImplementedInterfaces!));
        Assert.Contains(program.Classes[0].Members, node => node is VarDeclNode { Visibility: "公开", TypeName: "整数" });
        Assert.Contains(program.Classes[0].Members, node => node is ClassMethodNode { Name: "获取", ReturnType: "整数", ParameterTypes: ["整数"] });
        Assert.Contains(program.Classes[0].Members, node => node is ClassMethodNode { Name: "运行", Visibility: "公开" });
        Assert.Single(Assert.Single(program.Interfaces!).Methods);
        Assert.Equal(new[] { "空闲", "运行中" }, Assert.Single(program.Enums!).Members);
        Assert.IsType<ObjectCreationNode>(Assert.IsType<VarDeclNode>(program.TopLevel[0]).Init);
        CallNode output = Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[1]).Expr);
        Assert.IsType<MemberCallNode>(Assert.Single(output.Args));
    }

    [Fact]
    public void 托管程序集类型_解析限定命名空间和静态调用()
    {
        ProgramNode program = Parse("Demo.Services.Widget widget = 创建 Demo.Services.Widget(); 输出(Demo.Services.Widget.Create()); 输出(widget.Child.Run());");

        VarDeclNode declaration = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        Assert.Equal("Demo.Services.Widget", declaration.TypeName);
        Assert.Equal("Demo.Services.Widget", Assert.IsType<ObjectCreationNode>(declaration.Init).TypeName);
        MemberCallNode staticCall = Assert.IsType<MemberCallNode>(Assert.Single(Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[1]).Expr).Args));
        Assert.Equal("Demo.Services.Widget.Create", staticCall.InstanceName + "." + staticCall.MethodName);
        MemberCallNode chainedCall = Assert.IsType<MemberCallNode>(Assert.Single(Assert.IsType<CallNode>(Assert.IsType<ExprStmtNode>(program.TopLevel[2]).Expr).Args));
        Assert.Equal("widget.Child", chainedCall.InstanceName);
        Assert.Equal("Run", chainedCall.MethodName);
    }

    [Fact]
    public void 结构体与可空类型_解析声明和空值()
    {
        ProgramNode program = Parse("公开 结构体 坐标 { 公开 整数 横坐标 = 0; 公开 整数 获取() { 返回 横坐标; } } 整数? 可选值 = 空值; 可空<长整数> 长值 = 空值;");

        ClassDeclNode coordinate = Assert.Single(program.Classes!);
        Assert.True(coordinate.IsStruct);
        Assert.Null(coordinate.BaseType);
        Assert.Contains(coordinate.Members, member => member is VarDeclNode { TypeName: "整数" });
        Assert.Contains(coordinate.Members, member => member is ClassMethodNode { Name: "获取" });
        Assert.Equal("整数?", Assert.IsType<VarDeclNode>(program.TopLevel[0]).TypeName);
        Assert.IsType<NullNode>(Assert.IsType<VarDeclNode>(program.TopLevel[0]).Init);
        Assert.Equal("可空<长整数>", Assert.IsType<VarDeclNode>(program.TopLevel[1]).TypeName);
    }

    [Fact]
    public void 异常处理_解析尝试捕获最后和抛出()
    {
        ProgramNode program = Parse("尝试 { 输出(\"try\"); } 捕获(IO异常 错误) { 输出(\"catch\"); } 最后 { 输出(\"finally\"); } 抛出 空值;");

        TryNode tryStatement = Assert.IsType<TryNode>(program.TopLevel[0]);
        CatchClauseNode clause = Assert.Single(tryStatement.Catches);
        Assert.Equal("IO异常", clause.TypeName);
        Assert.Equal("错误", clause.VariableName);
        Assert.NotNull(tryStatement.Finally);
        Assert.IsType<ThrowNode>(program.TopLevel[1]);
    }

    [Fact]
    public void 属性和索引器_解析中文读写访问器()
    {
        ProgramNode program = Parse("类 容器 { 公开 属性 整数 数量 { 读取; 写入; } 公开 索引器 文本 项(整数 索引) { 读取; } }");

        PropertyDeclNode property = Assert.IsType<PropertyDeclNode>(program.Classes![0].Members[0]);
        Assert.Equal("数量", property.Name);
        Assert.True(property.HasGetter);
        Assert.True(property.HasSetter);
        PropertyDeclNode indexer = Assert.IsType<PropertyDeclNode>(program.Classes[0].Members[1]);
        Assert.True(indexer.IsIndexer);
        Assert.Equal("文本", indexer.TypeName);
        Assert.Equal("整数", indexer.IndexTypeName);
        Assert.Equal("索引", indexer.IndexName);
        Assert.True(indexer.HasGetter);
        Assert.False(indexer.HasSetter);
    }

    [Fact]
    public void 结构体_拒绝继承基类()
    {
        ParseException exception = Assert.Throws<ParseException>(() => Parse("结构体 坐标 <基类型 = 对象> { }"));

        Assert.Contains("结构体不能继承基类", exception.Message);
    }

    [Fact]
    public void 输出_作为表达式语句()
    {
        var p = Parse("输出(\"hi\");");
        var e = Assert.IsType<ExprStmtNode>(p.TopLevel[0]);
        var c = Assert.IsType<CallNode>(e.Expr);
        Assert.Equal("输出", c.Name);
    }

    [Fact]
    public void 窗体内置命令_均解析为调用()
    {
        var p = Parse("变量 输入内容 = 控件文本(\"编辑框1\"); 设置控件文本(\"标签1\", 输入内容); 信息框(\"完成\");");
        var declaration = Assert.IsType<VarDeclNode>(p.TopLevel[0]);
        Assert.Equal("控件文本", Assert.IsType<CallNode>(declaration.Init).Name);
        var setText = Assert.IsType<ExprStmtNode>(p.TopLevel[1]);
        Assert.Equal("设置控件文本", Assert.IsType<CallNode>(setText.Expr).Name);
        var message = Assert.IsType<ExprStmtNode>(p.TopLevel[2]);
        Assert.Equal("信息框", Assert.IsType<CallNode>(message.Expr).Name);
    }

    [Fact]
    public void API调用_作为内置调用解析()
    {
        var program = Parse("""
            变量 进程号 = API调用("kernel32.dll", "GetCurrentProcessId", "uint");
            API调用("user32.dll", "MessageBoxW", "int", "pointer", 0, "string", "内容", "string", "标题", "uint", 0);
            """);

        var declaration = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        Assert.Equal("API调用", Assert.IsType<CallNode>(declaration.Init).Name);
        var statement = Assert.IsType<ExprStmtNode>(program.TopLevel[1]);
        Assert.Equal(11, Assert.IsType<CallNode>(statement.Expr).Args.Count);
    }

    [Fact]
    public void 通讯标签命令_解析为内置调用()
    {
        var program = Parse("""变量 状态 = 读取布尔标签("PLC1", "Run"); 写入整数标签("PLC1", "Count", 3);""");
        var declaration = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        Assert.Equal("读取布尔标签", Assert.IsType<CallNode>(declaration.Init).Name);
        var write = Assert.IsType<ExprStmtNode>(program.TopLevel[1]);
        Assert.Equal("写入整数标签", Assert.IsType<CallNode>(write.Expr).Name);
    }

    [Fact]
    public void 通讯组件_支持中文和英文成员调用()
    {
        var program = Parse("""变量 状态 = PLC1.ReadBoolTag("Run"); PLC1.读取整数标签("Count");""");
        var declaration = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        var readBool = Assert.IsType<MemberCallNode>(declaration.Init);
        Assert.Equal("PLC1", readBool.InstanceName);
        Assert.Equal("ReadBoolTag", readBool.MethodName);
        var readInt = Assert.IsType<ExprStmtNode>(program.TopLevel[1]);
        Assert.Equal("读取整数标签", Assert.IsType<MemberCallNode>(readInt.Expr).MethodName);
    }

    [Fact]
    public void 组件属性_支持读取和赋值语法()
    {
        var program = Parse("变量 文本 = 按钮1.Text; 按钮1.Text = \"完成\";");
        var declaration = Assert.IsType<VarDeclNode>(program.TopLevel[0]);
        var access = Assert.IsType<MemberAccessNode>(declaration.Init);
        Assert.Equal("按钮1", access.InstanceName);
        Assert.Equal("Text", access.MemberName);
        var assignment = Assert.IsType<MemberAssignNode>(program.TopLevel[1]);
        Assert.Equal("按钮1", assignment.InstanceName);
        Assert.Equal("Text", assignment.MemberName);
    }

    [Fact]
    public void 一元取反()
    {
        var p = Parse("如果 (!真) {}");
        var n = Assert.IsType<IfNode>(p.TopLevel[0]);
        var u = Assert.IsType<UnaryNode>(n.Cond);
        Assert.Equal("!", u.Op);
    }
}
