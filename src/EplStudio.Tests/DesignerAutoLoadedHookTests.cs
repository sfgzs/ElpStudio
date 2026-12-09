using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

/// <summary>
/// 回归：设计器会把空的 LoadedHandler 无条件填成“&lt;窗体名&gt;_InitializeWindow”，
/// 但旧版代码页生成端只认 ASCII 标识符，中文窗体名不会生成同名子程序，
/// 于是校验阶段报 EPL3001，生成阶段还会 emit 对不存在方法的调用。
/// </summary>
public class DesignerAutoLoadedHookTests
{
    private const string FormName = "取值与查找Lab";
    private const string HookName = FormName + "_InitializeWindow";

    private static ProgramNode Parse(string source) =>
        new Parser(new Lexer(source).Tokenize()).ParseProgram();

    [Fact]
    public void 中文窗体_默认初始化钩子缺失时按未配置处理()
    {
        var form = new FormDefinition { Name = FormName, LoadedHandler = HookName };

        string generated = new CSharpTranspiler().Transpile(Parse("子程序 取查取值() {}"), form).CSharp;

        Assert.DoesNotContain("Epl_" + HookName + "()", generated);
    }

    [Fact]
    public void 中文窗体_默认初始化钩子带数字后缀时同样放行()
    {
        var form = new FormDefinition { Name = FormName, LoadedHandler = HookName + "2" };

        string generated = new CSharpTranspiler().Transpile(Parse("子程序 取查取值() {}"), form).CSharp;

        Assert.DoesNotContain("Epl_" + HookName + "2()", generated);
    }

    [Fact]
    public void 中文窗体_默认初始化钩子已实现时正常绑定()
    {
        var program = Parse("子程序 " + HookName + "() {}");
        var form = new FormDefinition { Name = FormName, LoadedHandler = HookName };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplWindow.Loaded += (_, _) => Epl_" + HookName + "();", generated);
    }

    [Fact]
    public void 中文窗体_自定义名称缺失时仍严格报错()
    {
        var form = new FormDefinition { Name = FormName, LoadedHandler = "自定义加载" };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new CSharpTranspiler().Transpile(Parse(""), form));

        Assert.Contains("不存在", error.Message);
    }

    [Fact]
    public void 中文窗体_形似占位名但带非数字后缀仍严格校验()
    {
        var form = new FormDefinition { Name = FormName, LoadedHandler = HookName + "Extra" };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new CSharpTranspiler().Transpile(Parse(""), form));

        Assert.Contains("不存在", error.Message);
    }
}
