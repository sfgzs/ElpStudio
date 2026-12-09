using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public class TranspilerTests
{
    private static TranspileResult Tpl(string src) =>
        new CSharpTranspiler().Transpile(new Parser(new Lexer(src).Tokenize()).ParseProgram());

    [Fact]
    public void 泛型方法调用_转译类型别名与限定类型名()
    {
        TranspileResult result = Tpl("Newtonsoft.Json.JsonConvert.DeserializeObject<字典<文本, 整数>>(json); 类型.转换<文本, 整数>(值);");

        Assert.Contains("global::Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, int>>(json)", result.CSharp, StringComparison.Ordinal);
        Assert.Contains("类型.转换<string, int>(值)", result.CSharp, StringComparison.Ordinal);
    }

    [Fact]
    public void 类库模式_公开类型和子程序可导出且不生成入口点()
    {
        ProgramNode program = new Parser(new Lexer("公开 整数 相加(整数 左, 整数 右) { 返回 左 + 右; } 公开 类 样例 { 公开 整数 值 = 1; }").Tokenize()).ParseProgram();
        TranspileResult result = new CSharpTranspiler().Transpile(
            program, Array.Empty<FormDefinition>(), "MainForm", null, null, libraryMode: true);

        Assert.Contains("public static class Program", result.CSharp);
        Assert.Contains("public static int Epl_相加(int 左, int 右)", result.CSharp);
        Assert.Contains("public class 样例", result.CSharp);
        Assert.DoesNotContain("void Main(", result.CSharp);
    }

    [Fact]
    public void 类库模式_拒绝顶层执行语句()
    {
        ProgramNode program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
            new CSharpTranspiler().Transpile(program, Array.Empty<FormDefinition>(), "MainForm", null, null, libraryMode: true));

        Assert.Contains("顶层执行语句", exception.Message);
    }

    [Fact]
    public void 窗体图标_生成Wpf窗口图标初始化()
    {
        var form = new FormDefinition { Name = "MainForm", IconPath = "resources/Icons/form-1-app.ico" };
        TranspileResult result = new CSharpTranspiler()
            .Transpile(new Parser(new Lexer("").Tokenize()).ParseProgram(), form);

        Assert.Contains("eplWindow.Icon = BitmapFrame.Create(new Uri(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, \"resources/Icons/form-1-app.ico\")), UriKind.Absolute));", result.CSharp);
    }

    [Fact]
    public void 清除窗体图标时_回退到软件默认图标()
    {
        TranspileResult result = new CSharpTranspiler()
            .Transpile(new Parser(new Lexer("").Tokenize()).ParseProgram(), new FormDefinition());

        Assert.Contains("if (string.IsNullOrWhiteSpace(iconPath)) iconPath = Path.Combine(\"resources\", \"Icons\", \"EplStudio.ico\");", result.CSharp);
    }

    [Fact]
    public void 调试构建_断点快照包含当前作用域变量()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("变量 数值 = 1;\n输出(数值);").Tokenize()).ParseProgram());

        Assert.Contains("[\"数值\"] = 数值", result.CSharp);
        Assert.Contains("DebugRuntime.Checkpoint(2, \"\", \"global\", () => new Dictionary<string, object?> { [\"数值\"] = 数值 });", result.CSharp);
    }

    [Fact]
    public void 调试构建_静态变量快照正确解析作用域()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("静态变量 全局值 = 1;\n子程序 更新() { 静态变量 局部值 = 2; 输出(全局值); }").Tokenize()).ParseProgram());

        Assert.Contains("[\"全局值\"] = Epl_StaticValue0", result.CSharp);
        Assert.Contains("[\"局部值\"] = Epl_StaticValue1", result.CSharp);
        Assert.Contains("[\"全局值\"] = Epl_StaticValue0, [\"局部值\"] = Epl_StaticValue1", result.CSharp);
    }

    [Fact]
    public void 调试构建_类方法限定引用全局静态变量()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("静态变量 全局值 = 1; 公开 类 样例 { 公开 整数 获取() { 返回 全局值; } }").Tokenize()).ParseProgram());

        Assert.Contains("internal static dynamic? Epl_StaticValue0;", result.CSharp);
        Assert.Contains("return Program.Epl_StaticValue0;", result.CSharp);
        Assert.Contains("[\"全局值\"] = Program.Epl_StaticValue0", result.CSharp);
    }

    [Fact]
    public void 调试构建_子程序标记调用堆栈范围()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("子程序 处理() { 输出(1); } 公开 类 样例 { 公开 整数 获取(整数 加数) { 返回 加数; } }").Tokenize()).ParseProgram());

        Assert.Contains("DebugRuntime.EnterFunction(\"处理\");", result.CSharp);
        Assert.Contains("DebugRuntime.EnterFunction(\"获取__class\");", result.CSharp);
        Assert.Contains("finally", result.CSharp);
        Assert.Contains("DebugRuntime.ExitFunction();", result.CSharp);
    }

    [Fact]
    public void 调试构建_指针局部变量不会放入对象快照()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("整数 值 = 10; 整数* 指针 = &值; 输出(*指针);").Tokenize()).ParseProgram());

        Assert.DoesNotContain("[\"指针\"] = 指针", result.CSharp);
        Assert.Contains("internal static unsafe class Program", result.CSharp);
    }

    [Fact]
    public void 调试构建_在可执行语句前插入源码检查点()
    {
        TranspileResult result = new CSharpTranspiler(debugging: true)
            .Transpile(new Parser(new Lexer("变量 数值 = 1;\n数值 = 数值 + 1;\n输出(数值);").Tokenize()).ParseProgram());

        Assert.Contains("DebugRuntime.Checkpoint(1, \"\", \"global\", () => new Dictionary<string, object?> {  });", result.CSharp);
        Assert.Contains("DebugRuntime.Checkpoint(2, \"\", \"global\", () => new Dictionary<string, object?> { [\"数值\"] = 数值 });", result.CSharp);
        Assert.Contains("DebugRuntime.Checkpoint(3, \"\", \"global\", () => new Dictionary<string, object?> { [\"数值\"] = 数值 });", result.CSharp);
        Assert.DoesNotContain("DebugRuntime.Checkpoint", Tpl("输出(1);").CSharp);
    }

    [Fact]
    public void 网络命令_转译HTTPUDP和常用网络诊断函数()
    {
        TranspileResult result = Tpl("文本 页面 = HTTP获取(\"https://example.com\"); 文本 响应 = HTTP提交(\"https://example.com\", \"你好\"); " +
            "文本 请求 = HTTP请求(\"POST\", \"https://example.com/api\", \"{}\", \"X-Test: yes\", \"application/json\", 5000); " +
            "文本 下载文件 = HTTP下载文件(\"https://example.com/file\", \"file.bin\"); 文本 地址 = 域名解析(\"localhost\"); " +
            "文本 本机地址 = 本机IP地址(); 逻辑 可达 = 网络Ping(\"127.0.0.1\"); " +
            "UDP发送文本(\"127.0.0.1\", 9000, \"你好\"); UDP广播文本(9000, \"发现\"); 文本 数据报 = UDP接收文本(9000);");

        Assert.Contains("NetworkFunctions.HttpGetText(Convert.ToString(\"https://example.com\", CultureInfo.CurrentCulture) ?? string.Empty, 10000)", result.CSharp);
        Assert.Contains("NetworkFunctions.HttpPostText(Convert.ToString(\"https://example.com\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"你好\", CultureInfo.CurrentCulture) ?? string.Empty, \"text/plain\", 10000)", result.CSharp);
        Assert.Contains("NetworkFunctions.HttpRequestText", result.CSharp);
        Assert.Contains("NetworkFunctions.HttpDownloadFile", result.CSharp);
        Assert.Contains("NetworkFunctions.ResolveHostName", result.CSharp);
        Assert.Contains("NetworkFunctions.GetLocalIpAddresses()", result.CSharp);
        Assert.Contains("NetworkFunctions.PingHost", result.CSharp);
        Assert.Contains("NetworkFunctions.UdpSendText", result.CSharp);
        Assert.Contains("NetworkFunctions.UdpBroadcastText", result.CSharp);
        Assert.Contains("NetworkFunctions.UdpReceiveText(Convert.ToInt32(9000, CultureInfo.CurrentCulture), 5000)", result.CSharp);
    }

    [Fact]
    public void 网络命令_转译显式HTTP代理请求与下载()
    {
        TranspileResult result = Tpl("文本 响应 = HTTP代理请求(\"GET\", \"https://example.com/api\", \"http://127.0.0.1:8888/\"); " +
            "文本 下载 = HTTP代理下载文件(\"https://example.com/file\", \"file.bin\", \"http://127.0.0.1:8888/\");");

        Assert.Contains("NetworkFunctions.HttpProxyRequestText", result.CSharp);
        Assert.Contains("NetworkFunctions.HttpProxyDownloadFile", result.CSharp);
        Assert.Contains("\"application/json\", 10000", result.CSharp);
        Assert.Contains("30000", result.CSharp);
    }

    [Fact]
    public void 网络命令_转译HTTP断点续传和代理续传()
    {
        TranspileResult result = Tpl("文本 普通下载 = HTTP断点续传下载(\"https://example.com/file\", \"file.bin\"); " +
            "文本 代理下载 = HTTP代理断点续传下载(\"https://example.com/file\", \"proxy.bin\", \"http://127.0.0.1:8888/\");");

        Assert.Contains("NetworkFunctions.HttpResumeDownloadFile", result.CSharp);
        Assert.Contains("NetworkFunctions.HttpProxyResumeDownloadFile", result.CSharp);
        Assert.Contains("30000", result.CSharp);
    }

    [Fact]
    public void WebSocket命令_转译文本请求并设置默认超时()
    {
        TranspileResult result = Tpl(
            "文本 响应 = WebSocket请求文本(\"ws://localhost/echo\", \"你好\"); " +
            "文本 自定义超时响应 = WebSocket请求文本(\"wss://localhost/echo\", \"hello\", 5000);");

        Assert.Contains("WebSocketFunctions.RequestText", result.CSharp);
        Assert.Contains("10000", result.CSharp);
        Assert.Contains("5000", result.CSharp);
    }

    [Fact]
    public void WebSocket请求文本_拒绝参数数量不正确()
    {
        TranspileException error = Assert.Throws<TranspileException>(() => Tpl("WebSocket请求文本(\"ws://localhost/echo\");").CSharp);
        Assert.Contains("WebSocket请求文本 需要 2 到 3 个参数", error.Message);
    }

    [Fact]
    public void FTP命令_转译目录和文件操作并填充TLS默认参数()
    {
        TranspileResult result = Tpl(
            "文本 清单 = FTP列出目录(\"localhost\", 21, \"user\", \"secret\"); " +
            "文本 本地路径 = FTP下载文件(\"localhost\", 21, \"user\", \"secret\", \"/a.txt\", \"a.txt\"); " +
            "文本 续传路径 = FTP断点续传下载(\"localhost\", 21, \"user\", \"secret\", \"/a.txt\", \"a.txt\"); " +
            "逻辑 上传成功 = FTP上传文件(\"localhost\", 21, \"user\", \"secret\", \"a.txt\", \"/a.txt\", 真, 5000); " +
            "逻辑 续传上传成功 = FTP断点续传上传(\"localhost\", 21, \"user\", \"secret\", \"a.txt\", \"/a.txt\"); " +
            "逻辑 删除成功 = FTP删除文件(\"localhost\", 21, \"user\", \"secret\", \"/a.txt\"); " +
            "逻辑 创建成功 = FTP创建目录(\"localhost\", 21, \"user\", \"secret\", \"/new\", 真);");

        Assert.Contains("FtpFunctions.ListDirectory", result.CSharp);
        Assert.Contains("FtpFunctions.DownloadFile", result.CSharp);
        Assert.Contains("FtpFunctions.ResumeDownloadFile", result.CSharp);
        Assert.Contains("FtpFunctions.UploadFile", result.CSharp);
        Assert.Contains("FtpFunctions.ResumeUploadFile", result.CSharp);
        Assert.Contains("FtpFunctions.DeleteFile", result.CSharp);
        Assert.Contains("FtpFunctions.CreateDirectory", result.CSharp);
        Assert.Contains("30000", result.CSharp);
        Assert.Contains("5000", result.CSharp);
    }

    [Fact]
    public void GroupBox容器_保留多个嵌套控件并按坐标定位()
    {
        var program = new Parser(new Lexer("子程序 初始化() { }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            [
                new() { Type = "GroupBox", Name = "连接分组", Text = "连接设置", Width = 400, Height = 220 },
                new() { Type = "Label", Name = "主机标签", Text = "服务器主机", ParentName = "连接分组", X = 16, Y = 24, Width = 110, Height = 28 },
                new() { Type = "TextBox", Name = "主机输入", ParentName = "连接分组", X = 132, Y = 24, Width = 220, Height = 32 },
                new() { Type = "Button", Name = "连接按钮", Text = "连接", ParentName = "连接分组", X = 132, Y = 72, Width = 100, Height = 36 },
            ],
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Content = new Canvas { ClipToBounds = true", generated);
        Assert.DoesNotContain("选项1", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("选项2", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("选项3", generated, StringComparison.Ordinal);
        Assert.Contains("Epl_MountNestedControl(eplControl0, eplControl1, \"连接分组\", 16, 24, 0, -1, -1, 1, 1, Dock.Left)", generated);
        Assert.Contains("Epl_MountNestedControl(eplControl0, eplControl2, \"连接分组\", 132, 24, 0, -1, -1, 1, 1, Dock.Left)", generated);
        Assert.Contains("Epl_MountNestedControl(eplControl0, eplControl3, \"连接分组\", 132, 72, 0, -1, -1, 1, 1, Dock.Left)", generated);
        Assert.Contains("panel.Children.Add(child)", generated);
        Assert.Contains("Canvas.SetLeft(child, x)", generated);
        Assert.Contains("EplStudioContainerPlaceholder", generated);
    }

    [Fact]
    public void FTP列出目录_拒绝过少参数()
    {
        TranspileException error = Assert.Throws<TranspileException>(() => Tpl("FTP列出目录(\"localhost\");").CSharp);
        Assert.Contains("FTP列出目录 需要 4 到 7 个参数", error.Message);
    }

    [Fact]
    public void 邮件命令_转译SMTP和POP3并填充默认参数()
    {
        TranspileResult result = Tpl(
            "文本 SMTP状态 = 邮件SMTP发送(\"smtp.example.com\", 587, 用户名, 密码, \"a@example.com\", \"b@example.com\", \"主题\", \"正文\"); " +
            "文本 邮件 = 邮件POP3收取(\"pop.example.com\", 995, 用户名, 密码); " +
            "文本 带附件状态 = 邮件SMTP发送(\"smtp.example.com\", 465, 用户名, 密码, \"a@example.com\", \"b@example.com\", \"主题\", \"正文\", \"SslOnConnect\", 5000, \"report.csv\");");

        Assert.Contains("MailFunctions.SendSmtpEmail", result.CSharp);
        Assert.Contains("MailFunctions.ReadPop3Inbox", result.CSharp);
        Assert.Contains("\"StartTls\", 30000, string.Empty", result.CSharp);
        Assert.Contains("\"StartTls\", 30000)", result.CSharp);
        Assert.Contains("SslOnConnect", result.CSharp);
        Assert.Contains("report.csv", result.CSharp);
    }

    [Fact]
    public void 邮件SMTP发送_拒绝过少参数()
    {
        TranspileException error = Assert.Throws<TranspileException>(() => Tpl("邮件SMTP发送(\"localhost\");").CSharp);
        Assert.Contains("邮件SMTP发送 需要 8 到 11 个参数", error.Message);
    }

    [Fact]
    public void 输出_转译为RuntimeLib_Print()
    {
        var t = Tpl("输出(\"你好，世界\");");
        Assert.Contains("RuntimeLib.Print(\"你好，世界\");", t.CSharp);
    }

    [Fact]
    public void 输入_转译为RuntimeLib_InputLine()
    {
        var t1 = Tpl("输入();");
        var t2 = Tpl("输入(\"姓名：\");");
        Assert.Contains("RuntimeLib.InputLine();", t1.CSharp);
        Assert.Contains("RuntimeLib.InputLine(\"姓名：\");", t2.CSharp);
    }

    [Fact]
    public void 判断语句_支持否则如果嵌套switch和空条件访问()
    {
        TranspileResult result = Tpl("变量 对象 = null; 如果 (真) { 假如(1) { 为 1: 输出(对象?.ToString()); } } 否则 如果 (假) { 输出(对象?.成员); }");

        Assert.Contains("if (true)", result.CSharp);
        Assert.Contains("else", result.CSharp);
        Assert.Contains("switch (1)", result.CSharp);
        Assert.Contains("对象?.ToString()", result.CSharp);
        Assert.Contains("对象?.成员", result.CSharp);
    }

    [Fact]
    public void 变量_转译为dynamic且可重新赋值()
    {
        var t = Tpl("变量 x = 1;\nx = x + 1;");
        Assert.Contains("dynamic x = 1;", t.CSharp);
        Assert.Contains("x = (x + 1);", t.CSharp);
    }

    [Fact]
    public void 静态变量_使用持久字段和首次初始化标志()
    {
        TranspileResult result = Tpl("子程序 计数() { 静态变量 次数 = 0; 次数 = 次数 + 1; 返回 次数; }");

        Assert.Contains("internal static dynamic? Epl_StaticValue0;", result.CSharp);
        Assert.Contains("internal static bool Epl_StaticInitialized0;", result.CSharp);
        Assert.Contains("if (!Epl_StaticInitialized0)", result.CSharp);
        Assert.Contains("Epl_StaticValue0 = 0;", result.CSharp);
        Assert.Contains("Epl_StaticValue0 = (Epl_StaticValue0 + 1);", result.CSharp);
        Assert.Contains("return Epl_StaticValue0;", result.CSharp);
    }

    [Fact]
    public void 文本变量_转译常用字符串操作并检查参数数量()
    {
        TranspileResult result = Tpl("文本 原始 = \" epl \"; 文本 清理 = 原始.Trim(); 清理 = 清理.Replace(\"e\", \"E\"); 清理 = 清理.ToUpper(); 逻辑 含有 = 清理.Contains(\"EPL\"); 整数 位置 = 清理.IndexOf(\"P\");");

        Assert.Contains("原始.Trim()", result.CSharp);
        Assert.Contains("清理.Replace(\"e\", \"E\")", result.CSharp);
        Assert.Contains("清理.ToUpper()", result.CSharp);
        Assert.Contains("清理.Contains(\"EPL\")", result.CSharp);
        Assert.Contains("清理.IndexOf(\"P\")", result.CSharp);

        TranspileException error = Assert.Throws<TranspileException>(() =>
            Tpl("文本 清理 = \"x\"; 清理.Trim(\"x\");"));
        Assert.Contains("字符串方法“Trim”需要 0 个参数", error.Message);
    }

    [Fact]
    public void 数组_转译声明并支持下标读写()
    {
        TranspileResult result = Tpl("数组变量 数值 = [1, 2]; 数值[0] = 3; 输出(数值[0]);");

        Assert.Contains("dynamic[] 数值 = new dynamic[] { 1, 2 };", result.CSharp);
        Assert.Contains("数值[Convert.ToInt32(0, CultureInfo.InvariantCulture)] = 3;", result.CSharp);
        Assert.Contains("RuntimeLib.Print(数值[Convert.ToInt32(0, CultureInfo.InvariantCulture)]);", result.CSharp);
    }

    [Fact]
    public void 全局静态变量和静态数组_在子程序中引用静态字段()
    {
        TranspileResult result = Tpl("静态变量 总数 = 0; 子程序 更新() { 总数 = 总数 + 1; 静态变量 数据 = [1]; 数据[0] = 总数; 输出(数据[0]); }");

        Assert.Contains("Epl_StaticValue0 = 0;", result.CSharp);
        Assert.Contains("Epl_StaticValue0 = (Epl_StaticValue0 + 1);", result.CSharp);
        Assert.Contains("Epl_StaticValue1 = new dynamic[] { 1 };", result.CSharp);
        Assert.Contains("Epl_StaticValue1[Convert.ToInt32(0, CultureInfo.InvariantCulture)] = Epl_StaticValue0;", result.CSharp);
        Assert.Contains("RuntimeLib.Print(Epl_StaticValue1[Convert.ToInt32(0, CultureInfo.InvariantCulture)]);", result.CSharp);
    }

    [Fact]
    public void 常量_生成编译时常量且支持常量表达式和类常量()
    {
        TranspileResult result = Tpl("常量 整数 最大数量 = 0xFF; 常量 整数 双倍数量 = 最大数量 * 2; 常量 文本 标题 = \"第一行\\n第二行\"; C循环(常量 整数 上限 = 3; 上限 > 0; ) { 输出(上限); } 公开 类 配置 { 公开 常量 小数 圆周率 = 3.14159; } 子程序 测试() { 输出(双倍数量); }");

        Assert.Contains("const int 最大数量 = 0xFF;", result.CSharp);
        Assert.Contains("const int 双倍数量 = (最大数量 * 2);", result.CSharp);
        Assert.Contains("const string 标题 = \"第一行\\n第二行\";", result.CSharp);
        Assert.Contains("for (const int 上限 = 3; (上限 > 0); )", result.CSharp);
        Assert.Contains("public const double 圆周率 = 3.14159;", result.CSharp);
        Assert.DoesNotContain("Convert.ToInt32(0xFF", result.CSharp);
    }

    [Fact]
    public void 变量作用域_块内局部离开块后恢复全局静态变量()
    {
        TranspileResult result = Tpl("静态变量 值 = 1; 子程序 测试() { { 变量 值 = 2; 输出(值); } 输出(值); { 变量 临时 = 3; 输出(临时); } { 变量 临时 = 4; 输出(临时); } }");

        Assert.Contains("dynamic 值 = 2;", result.CSharp);
        Assert.Contains("RuntimeLib.Print(值);", result.CSharp);
        Assert.Contains("RuntimeLib.Print(Epl_StaticValue0);", result.CSharp);
        Assert.Contains("dynamic 临时 = 3;", result.CSharp);
        Assert.Contains("dynamic 临时 = 4;", result.CSharp);
    }

    [Fact]
    public void 变量作用域_拒绝嵌套局部变量遮蔽()
    {
        InvalidOperationException error = Assert.ThrowsAny<InvalidOperationException>(() =>
            Tpl("子程序 测试() { 变量 值 = 1; { 变量 值 = 2; } }").CSharp);

        Assert.Contains("不允许此类局部变量遮蔽", error.Message);
    }

    [Fact]
    public void 变量作用域_同块重复声明会报错()
    {
        InvalidOperationException error = Assert.ThrowsAny<InvalidOperationException>(() =>
            Tpl("子程序 测试() { 变量 值 = 1; 变量 值 = 2; }").CSharp);

        Assert.Contains("与当前或外层作用域中的局部变量/参数重名", error.Message);
    }

    [Fact]
    public void 变量作用域_for和switch结束后恢复外层静态变量()
    {
        TranspileResult result = Tpl("静态变量 值 = 10; 子程序 测试() { C循环(整数 值 = 0; 值 < 1; 值++) { } 假如(值) { 为 1: 整数 临时 = 2; 为其他: 输出(0); } 输出(值); }");

        Assert.Contains("for (int 值 = Convert.ToInt32(0, CultureInfo.InvariantCulture); (值 < 1); 值++)", result.CSharp);
        Assert.Contains("RuntimeLib.Print(Epl_StaticValue0);", result.CSharp);
    }

    [Fact]
    public void 普通局部变量和参数_遮蔽同名全局静态变量()
    {
        TranspileResult result = Tpl("静态变量 值 = 1; 子程序 局部() { 变量 值 = 2; 输出(值); } 子程序 参数(值) { 输出(值); }");

        Assert.Contains("dynamic 值 = 2;", result.CSharp);
        Assert.Contains("RuntimeLib.Print(值);", result.CSharp);
        Assert.Contains("private static dynamic Epl_参数(dynamic 值)", result.CSharp);
        Assert.Contains("RuntimeLib.Print(值);", result.CSharp);
        Assert.DoesNotContain("RuntimeLib.Print(Epl_StaticValue0);", result.CSharp);
    }

    [Fact]
    public void 启动方法_成为生成程序入口并接收参数()
    {
        TranspileResult result = Tpl("公开 静态 整数 启动(文本[] 参数) { 返回 0; }");

        Assert.Contains("private static int Main(string[] args)", result.CSharp);
        Assert.Contains("return Epl_启动(args);", result.CSharp);
        Assert.Contains("public static int Epl_启动(string[] 参数)", result.CSharp);
    }

    [Fact]
    public void 循环结构_转译foreachDoWhile循环控制和无限for()
    {
        TranspileResult result = Tpl("整数[] 数组 = {1, 2}; 遍历(int 项目 in 数组) { 如果 (项目 == 1) { 继续; } 跳出; } 执行 { 继续; } 循环(假); C循环(; ; ) { break; continue; }");

        Assert.Contains("foreach (int 项目 in 数组)", result.CSharp);
        Assert.Contains("do", result.CSharp);
        Assert.Contains("while (false);", result.CSharp);
        Assert.Contains("for (; true; )", result.CSharp);
        Assert.Contains("break;", result.CSharp);
        Assert.Contains("continue;", result.CSharp);
    }

    [Fact]
    public void CSharp循环关键字别名_转译为对应控制结构()
    {
        TranspileResult result = Tpl("int a = 10; while (a < 20) { if (a == 15) { a++; continue; } a = a + 1; } for (int i = 0; i < 2; i++) { foreach (int item in items) { if (item == i) { break; } else { continue; } } } do { a--; } while (a > 0); for (;;) { break; }");

        Assert.Contains("while ((a < 20))", result.CSharp);
        Assert.Contains("if ((a == 15))", result.CSharp);
        Assert.Contains("for (int i = Convert.ToInt32(0, CultureInfo.InvariantCulture); (i < 2); i++)", result.CSharp);
        Assert.Contains("foreach (int item in items)", result.CSharp);
        Assert.Contains("do", result.CSharp);
        Assert.Contains("while ((a > 0));", result.CSharp);
        Assert.Contains("for (; true; )", result.CSharp);
        Assert.Contains("continue;", result.CSharp);
        Assert.Contains("break;", result.CSharp);
    }

    [Fact]
    public void CSharp教程程序外壳_转译数组集合循环及控制台调用()
    {
        TranspileResult result = Tpl("using System; using System.Collections.Generic; namespace Loops { class Program { static void Main(string[] args) { int[] values = new int[] { 0, 1, 1, 2 }; List<string> names = new List<string>(); names.Add(\"Runoob\"); foreach (int value in values) { Console.WriteLine(value); } Console.ReadLine(); Console.ReadKey(); } } }");

        Assert.Contains("int[] values = new int[] { Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture) };", result.CSharp);
        Assert.Contains("List<string> names = new List<string>();", result.CSharp);
        Assert.Contains("names.Add(\"Runoob\");", result.CSharp);
        Assert.Contains("foreach (int value in values)", result.CSharp);
        Assert.Contains("global::System.Console.WriteLine(value);", result.CSharp);
        Assert.Contains("global::System.Console.ReadLine();", result.CSharp);
        Assert.Contains("global::System.Console.ReadKey();", result.CSharp);
        Assert.Equal(1, result.CSharp.Split("class Program", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void 类接口枚举及对象成员_转译为CSharp声明和调用()
    {
        TranspileResult result = Tpl("公开 类 样例 <接口 = 可运行> { 公开 整数 值 = 1; 公开 整数 获取(整数 加数) { 返回 值 + 加数; } 公开 子程序 运行() { } } 公开 接口 可运行 { 子程序 运行(); } 公开 枚举 状态 { 空闲, 运行中 } 样例 对象 = 创建 样例(); 输出(对象.获取());");

        Assert.Contains("public class 样例 : 可运行", result.CSharp);
        Assert.Contains("public int 值 = Convert.ToInt32(1, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("public int 获取(int 加数)", result.CSharp);
        Assert.Contains("public interface 可运行", result.CSharp);
        Assert.Contains("dynamic 运行();", result.CSharp);
        Assert.Contains("public enum 状态", result.CSharp);
        Assert.Contains("new 样例()", result.CSharp);
        Assert.Contains("对象.获取()", result.CSharp);
    }

    [Fact]
    public void 托管程序集引用_转译限定类型实例及静态调用()
    {
        TranspileResult result = Tpl("Demo.Services.Widget widget = 创建 Demo.Services.Widget(); 输出(Demo.Services.Widget.Create()); 输出(widget.Child.Run());");

        Assert.Contains("global::Demo.Services.Widget widget = new global::Demo.Services.Widget();", result.CSharp);
        Assert.Contains("global::Demo.Services.Widget.Create()", result.CSharp);
        Assert.Contains("widget.Child.Run()", result.CSharp);
    }

    [Fact]
    public void 结构体与可空类型_转译为CSharp结构和Nullable()
    {
        TranspileResult result = Tpl("公开 结构体 坐标 { 公开 整数 横坐标; 公开 整数 获取() { 返回 横坐标; } } 整数? 可选值 = 空值; 可空<长整数> 长值 = 空值; 坐标 点 = 创建 坐标();");

        Assert.Contains("public struct 坐标", result.CSharp);
        Assert.Contains("public int 横坐标;", result.CSharp);
        Assert.Contains("int? 可选值 = null;", result.CSharp);
        Assert.Contains("long? 长值 = null;", result.CSharp);
        Assert.Contains("坐标 点 = new 坐标();", result.CSharp);
    }

    [Fact]
    public void 异常处理与文件正则调用_转译为框架代码()
    {
        TranspileResult result = Tpl("尝试 { 文件.写入全部文本(\"sample.txt\", \"text\"); } 捕获(IO异常 错误) { 输出(错误.Message); } 最后 { } 变量 命中 = 正则.匹配(\"sample\", \"amp\"); 变量 内容 = 文件.读取全部文本(\"sample.txt\");");

        Assert.Contains("catch (global::System.IO.IOException 错误)", result.CSharp);
        Assert.Contains("finally", result.CSharp);
        Assert.Contains("global::System.IO.File.WriteAllText(\"sample.txt\", \"text\");", result.CSharp);
        Assert.Contains("RuntimeLib.Print(错误.Message);", result.CSharp);
        Assert.Contains("global::System.Text.RegularExpressions.Regex.IsMatch(\"sample\", \"amp\")", result.CSharp);
        Assert.Contains("global::System.IO.File.ReadAllText(\"sample.txt\")", result.CSharp);
    }

    [Fact]
    public void 属性和索引器_转译为CSharp自动访问器()
    {
        TranspileResult result = Tpl("公开 类 容器 { 公开 属性 整数 数量 { 读取; 写入; } 公开 索引器 文本 项(整数 索引) { 读取; } } 容器 对象 = 创建 容器(); 对象.数量 = 1; 文本 读出 = 对象[0];");

        Assert.Contains("public int 数量 { get; set; }", result.CSharp);
        Assert.Contains("public string this[int 索引] { get; }", result.CSharp);
        Assert.Contains("对象.数量 = 1;", result.CSharp);
        Assert.Contains("string 读出 = Convert.ToString(对象[Convert.ToInt32(0, CultureInfo.InvariantCulture)], CultureInfo.CurrentCulture) ?? string.Empty;", result.CSharp);
    }

    [Fact]
    public void 强类型数组_switch与C循环_均生成对应CSharp语句()
    {
        TranspileResult result = Tpl("整数[] 项目 = {1, 2}; 假如(1) { 为 1: 输出(1); 为其他: 输出(0); } C循环(整数 i = 0; i < 3; i++) { 输出(i); }");

        Assert.Contains("int[] 项目 = new int[] { Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture) };", result.CSharp);
        Assert.Contains("switch (1)", result.CSharp);
        Assert.Contains("case 1:", result.CSharp);
        Assert.Contains("default:", result.CSharp);
        Assert.Contains("for (int i = Convert.ToInt32(0, CultureInfo.InvariantCulture); (i < 3); i++)", result.CSharp);
    }

    [Fact]
    public void CSharp基元类型及中文别名_生成对应类型和初始化转换()
    {
        TranspileResult result = Tpl("bool 正确 = 真; byte 字节值 = 1; char 字符值 = 65; decimal 金额 = 1; double 双精度 = 1; float 单精度 = 1; int 整数值 = 1; long 长值 = 1; object 对象值 = 1; sbyte 有符号 = 1; short 短值 = 1; string 文本值 = 1; uint 无符号 = 1; ulong 长无符号 = 1; ushort 短无符号 = 1; 动态 动态值 = 1; 字符 汉字字符 = 65; 十进制 中文金额 = 1; 单精度小数 中文单精度 = 1; 无符号整数 中文无符号 = 1;");

        Assert.Contains("bool 正确 = Convert.ToBoolean(true, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("char 字符值 = Convert.ToChar(65, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("decimal 金额 = Convert.ToDecimal(1, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("float 单精度 = Convert.ToSingle(1, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("object 对象值 = 1;", result.CSharp);
        Assert.Contains("string 文本值 = Convert.ToString(1, CultureInfo.CurrentCulture) ?? string.Empty;", result.CSharp);
        Assert.Contains("dynamic 动态值 = 1;", result.CSharp);
        Assert.Contains("char 汉字字符 = Convert.ToChar(65, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("decimal 中文金额 = Convert.ToDecimal(1, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("float 中文单精度 = Convert.ToSingle(1, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("uint 中文无符号 = Convert.ToUInt32(1, CultureInfo.InvariantCulture);", result.CSharp);
    }

    [Fact]
    public void 变量_支持声明后赋值多重声明和字符字面量()
    {
        TranspileResult result = Tpl("整数 i, j, k; i = 10; j = i; k = 20; 整数 d = 3, f = 5; 字符 名称首字母 = 'x'; 输出(i + j + k + d + f); C循环(整数 a = 0, b = a + 1; a < 2; a++) { 输出(a + b); }");

        Assert.Contains("int i;", result.CSharp);
        Assert.Contains("int j;", result.CSharp);
        Assert.Contains("int k;", result.CSharp);
        Assert.Contains("i = 10;", result.CSharp);
        Assert.Contains("int d = Convert.ToInt32(3, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("int f = Convert.ToInt32(5, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("char 名称首字母 = Convert.ToChar('x', CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("for (int a = Convert.ToInt32(0, CultureInfo.InvariantCulture), b = Convert.ToInt32((a + 1), CultureInfo.InvariantCulture); (a < 2); a++)", result.CSharp);
    }

    [Fact]
    public void 多线程_创建后台线程启动Join并访问线程属性()
    {
        TranspileResult result = Tpl("线程 工作线程 = 创建线程(工作); 工作线程.名称 = \"worker\"; 工作线程.启动(); 工作线程.等待(); 输出(工作线程.是否存活); 线程 当前 = 获取当前线程(); 当前.名称 = \"main\"; 线程休眠(1); 输出(当前线程编号()); 让出线程(); 子程序 工作() { 线程 当前 = 获取当前线程(); 输出(当前.名称); }");

        Assert.Contains("global::System.Threading.Thread 工作线程 = new global::System.Threading.Thread(() => { Epl_工作(); }) { IsBackground = true };", result.CSharp);
        Assert.Contains("工作线程.Name = \"worker\";", result.CSharp);
        Assert.Contains("工作线程.Start();", result.CSharp);
        Assert.Contains("工作线程.Join();", result.CSharp);
        Assert.Contains("global::System.Threading.Thread.Sleep(Convert.ToInt32(1, CultureInfo.InvariantCulture));", result.CSharp);
        Assert.Contains("global::System.Threading.Thread.CurrentThread.ManagedThreadId", result.CSharp);
        Assert.Contains("global::System.Threading.Thread.Yield();", result.CSharp);
    }

    [Fact]
    public void 多线程_拒绝带参数的线程入口()
    {
        InvalidOperationException error = Assert.ThrowsAny<InvalidOperationException>(() =>
            Tpl("创建线程(工作); 子程序 工作(值) { 输出(值); }").CSharp);

        Assert.Contains("不能有参数", error.Message);
    }

    [Fact]
    public void 类型转换_支持显式转换ConvertParseTryParse和ToString()
    {
        TranspileResult result = Tpl("整数 截断值 = (int)3.7; 整数 数值 = 0; 逻辑 成功 = int.TryParse(\"42\", 数值); 整数 解析值 = int.Parse(\"123\"); 整数 转换值 = Convert.ToInt32(\"12\"); 文本 文本值 = 转换值.ToString(); 日期时间 日期 = DateTime.Parse(\"2025-01-01\");");

        Assert.Contains("int 截断值 = Convert.ToInt32((int)(3.7), CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("int 数值 = Convert.ToInt32(0, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("bool 成功 = Convert.ToBoolean(int.TryParse(\"42\", out 数值), CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("int 解析值 = Convert.ToInt32(int.Parse(\"123\"), CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("int 转换值 = Convert.ToInt32(Convert.ToInt32(\"12\", CultureInfo.CurrentCulture), CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("Convert.ToString(转换值.ToString(), CultureInfo.CurrentCulture) ?? string.Empty", result.CSharp);
        Assert.Contains("DateTime 日期 = DateTime.Parse(\"2025-01-01\");", result.CSharp);
    }

    [Fact]
    public void ConvertToString_支持指定进制()
    {
        TranspileResult result = Tpl("文本 Hex值 = Convert.ToString(255, 16);");

        Assert.Contains("Convert.ToString(Convert.ToInt32(255, CultureInfo.InvariantCulture), Convert.ToInt32(16, CultureInfo.InvariantCulture))", result.CSharp);
    }

    [Fact]
    public void 指针_生成unsafe代码并支持取地址解引用和写入()
    {
        TranspileResult result = Tpl("整数 值 = 10; 整数* 指针 = &值; *指针 = 20; *指针 += 2; 输出(*指针);");

        Assert.True(result.RequiresUnsafe);
        Assert.Contains("internal static unsafe class Program", result.CSharp);
        Assert.Contains("int 值 = Convert.ToInt32(10, CultureInfo.InvariantCulture);", result.CSharp);
        Assert.Contains("int* 指针 = (&值);", result.CSharp);
        Assert.Contains("*指针 = 20;", result.CSharp);
        Assert.Contains("*指针 += 2;", result.CSharp);
        Assert.Contains("RuntimeLib.Print((*指针));", result.CSharp);
    }

    [Fact]
    public void sizeof_返回基元类型大小表达式()
    {
        TranspileResult result = Tpl("输出(sizeof(整数)); 输出(sizeof(char)); 输出(typeof(string));");

        Assert.Contains("RuntimeLib.Print(sizeof(int));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(sizeof(char));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(typeof(string));", result.CSharp);
        Assert.False(result.RequiresUnsafe);
    }

    [Fact]
    public void 指针参数_fixed数组偏移及交换方法()
    {
        TranspileResult result = Tpl("整数[] 数组 = {10, 100, 200}; 固定 (整数* 指针 = 数组) { 输出(*指针); 输出(*(指针 + 1)); } 整数 栈值 = 30; 整数* 递增指针 = &栈值; 递增指针++; 递增指针--; 输出(*递增指针); 整数 左值 = 10; 整数 右值 = 20; 交换(&左值, &右值); 公开 整数 交换(整数* 左, 整数* 右) { 整数 临时 = *左; *左 = *右; *右 = 临时; 返回 0; }");

        Assert.True(result.RequiresUnsafe);
        Assert.Contains("fixed (int* 指针 = 数组)", result.CSharp);
        Assert.Contains("递增指针++;", result.CSharp);
        Assert.Contains("递增指针--;", result.CSharp);
        Assert.Contains("*(指针 + Convert.ToInt32(1, CultureInfo.InvariantCulture))", result.CSharp);
        Assert.Contains("internal static unsafe class Program", result.CSharp);
        Assert.Contains("public static int Epl_交换(int* 左, int* 右)", result.CSharp);
        Assert.Contains("*左 = (*右);", result.CSharp);
    }

    [Fact]
    public void 指针_拒绝托管类型和指针间运算()
    {
        InvalidOperationException unsupportedType = Assert.Throws<InvalidOperationException>(() => Tpl("文本* 指针 = 0;"));
        InvalidOperationException pointerArithmetic = Assert.ThrowsAny<InvalidOperationException>(() => Tpl("整数 值 = 1; 整数* 左 = &值; 整数* 右 = &值; 输出(左 + 右);"));

        Assert.Contains("unmanaged 基元类型", unsupportedType.Message);
        Assert.Contains("指针间运算", pointerArithmetic.Message);
    }

    [Fact]
    public void 字符串_反斜杠被转义()
    {
        var t = Tpl("输出(\"a\\\\b\");");
        Assert.Contains("RuntimeLib.Print(\"a\\\\b\");", t.CSharp);
    }

    [Fact]
    public void 运算符_支持位运算条件表达式复合赋值及自增形式()
    {
        TranspileResult result = Tpl("整数 a = 60; 整数 b = 13; a += b; a -= b; a *= b; a /= b; a %= b; a <<= 2; a >>= 2; a &= b; a ^= b; a |= b; 整数[] 数组 = {1}; 数组[0] += a; 公开 类 盒子 { 公开 整数 值 = 1; } 盒子 实例 = 创建 盒子(); 实例.值 += 2; 输出(~a); 输出(++a + a++); 输出(a > b ? a : b); 输出(typeof(string)); 输出(a is int); 输出((object)a as string);");

        Assert.Contains("a += b;", result.CSharp);
        Assert.Contains("a -= b;", result.CSharp);
        Assert.Contains("a *= b;", result.CSharp);
        Assert.Contains("a /= b;", result.CSharp);
        Assert.Contains("a %= b;", result.CSharp);
        Assert.Contains("a &= b;", result.CSharp);
        Assert.Contains("a ^= b;", result.CSharp);
        Assert.Contains("a |= b;", result.CSharp);
        Assert.Contains("a <<= 2;", result.CSharp);
        Assert.Contains("a >>= 2;", result.CSharp);
        Assert.Contains("数组[Convert.ToInt32(0, CultureInfo.InvariantCulture)] += a;", result.CSharp);
        Assert.Contains("实例.值 += 2;", result.CSharp);
        Assert.Contains("RuntimeLib.Print((~ a));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(((++a) + (a++)));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(((a > b) ? a : b));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(typeof(string));", result.CSharp);
        Assert.Contains("RuntimeLib.Print((a is int));", result.CSharp);
        Assert.Contains("RuntimeLib.Print(((object)(a) as string));", result.CSharp);
    }

    [Fact]
    public void 如果_否则_与循环_结构()
    {
        var t = Tpl("如果 (真) { 输出(1); } 否则 { 输出(2); }\n循环 (假) { 输出(3); }");
        Assert.Contains("if (true)", t.CSharp);
        Assert.Contains("else", t.CSharp);
        Assert.Contains("while (false)", t.CSharp);
    }

    [Fact]
    public void 子程序_转译为Epl前缀方法()
    {
        var t = Tpl("子程序 加(a, b) { 返回 a + b; }");
        Assert.Contains("private static dynamic Epl_加(dynamic a, dynamic b)", t.CSharp);
        Assert.Contains("return (a + b);", t.CSharp);
    }

    [Fact]
    public void 动态子程序的无值返回_转译为返回空值()
    {
        TranspileResult result = Tpl("子程序 取消() { 如果 (真) { 返回; } }");

        Assert.Contains("if (true)", result.CSharp);
        Assert.Contains("return null;", result.CSharp);
        Assert.DoesNotContain("return;", result.CSharp);
    }

    [Fact]
    public void 调用用户子程序_加Epl前缀()
    {
        var t = Tpl("子程序 加(a, b) { 返回 a + b; }\n输出(加(1, 2));");
        Assert.Contains("RuntimeLib.Print(Epl_加(1, 2));", t.CSharp);
    }

    [Fact]
    public void 行号映射_生成行对应源码行()
    {
        string src = "输出(1);\n变量 x = 2;\n输出(x);";
        var t = Tpl(src);
        var lines = t.CSharp.Split('\n');
        var map = t.SourceLineByGeneratedLine;
        Assert.True(map.Length == lines.Length, "映射表长度应与生成行数一致");

        int genIdx = lines.Select((l, i) => (l, i)).First(x => x.l.Contains("dynamic x = 2")).i;
        Assert.Equal(2, map[genIdx]);
    }

    [Fact]
    public void 数字_不变式格式()
    {
        var t = Tpl("输出(1.5); 输出(42);");
        Assert.Contains("RuntimeLib.Print(1.5);", t.CSharp);
        Assert.Contains("RuntimeLib.Print(42);", t.CSharp);
    }

    [Fact]
    public void 骨架_命名空间与Main()
    {
        var t = Tpl("输出(1);");
        Assert.StartsWith("// 由 EplStudio 自动生成", t.CSharp);
        Assert.Contains("namespace EplGen", t.CSharp);
        Assert.Contains("private static void Main()", t.CSharp);
    }

    [Fact]
    public void 窗体_转译为WPF并连接事件和控件API()
    {
        var program = new Parser(new Lexer("子程序 提交() { 信息框(控件文本(\"输入框\")); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Title = "示例窗口",
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "提交按钮", Text = "提交", ClickHandler = "提交" },
                new() { Type = "TextBox", Name = "输入框", TextChangedHandler = "提交" },
                new() { Type = "Label", Name = "状态标签", Text = "状态", ClickHandler = "提交", FontFamily = "Microsoft YaHei", Foreground = "#FF112233", Background = "#FFF0F0F0" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("[STAThread]", generated);
        Assert.Contains("new Window { Title = \"示例窗口\"", generated);
        Assert.Contains("eplControl0.Click += (_, _) => Epl_提交();", generated);
        Assert.Contains("eplControl1.TextChanged += (_, _) => Epl_提交();", generated);
        Assert.Contains("eplControl2.MouseLeftButtonUp += (_, _) => Epl_提交();", generated);
        Assert.Contains("eplControl2.FontFamily = new FontFamily(\"Microsoft YaHei\")", generated);
        Assert.Contains("eplControl2.Foreground = (Brush)new BrushConverter().ConvertFromString(\"#FF112233\")!", generated);
        Assert.Contains("eplControl2.Background = (Brush)new BrushConverter().ConvertFromString(\"#FFF0F0F0\")!", generated);
        Assert.Contains("Epl_GetControlText(\"输入框\")", generated);
        Assert.Contains("private static void Epl_SetControlText(string name, object? value)", generated);
        Assert.Contains("AppDomain.CurrentDomain.UnhandledException += (_, e) =>", generated);
        Assert.Contains("程序发生致命异常", generated);
        Assert.Contains("eplApplication.DispatcherUnhandledException += (_, e) =>", generated);
        Assert.Contains("private static string Epl_LogUnhandledException(Exception exception)", generated);
        Assert.Contains("System.Collections.IEnumerable source = targets as System.Collections.IEnumerable", generated);
        Assert.Contains("value is not System.Collections.IEnumerable source", generated);
        Assert.DoesNotContain("IEnumerable source = targets as IEnumerable", generated);
        Assert.DoesNotContain("value is not IEnumerable source", generated);
        Assert.Contains("Environment.SpecialFolder.LocalApplicationData", generated);
        Assert.Contains("Path.GetTempPath()", generated);
        Assert.Contains("eplApplication.Shutdown();", generated);
        Assert.Contains("eplApplication.Run(EplForms[\"MainForm\"]);", generated);
    }

    [Fact]
    public void 窗体_生成控件通用和专有属性()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new()
                {
                    Type = "Button", Name = "按钮", FontWeight = "Bold", FontStyle = "Italic", Padding = 8,
                    HorizontalContentAlignment = "Right", VerticalContentAlignment = "Bottom",
                    Opacity = 0.5, TabIndex = 3, IsTabStop = false,
                },
                new() { Type = "Label", Name = "标签", TextAlignment = "Center", TextWrapping = "NoWrap", TextTrimming = "CharacterEllipsis" },
                new() { Type = "ComboBox", Name = "下拉框", IsEditable = true, SelectedIndex = 1 },
                new() { Type = "ListBox", Name = "列表", SelectionMode = "Extended", SelectedIndex = -1 },
                new() { Type = "ProgressBar", Name = "进度", IsIndeterminate = true },
                new() { Type = "Image", Name = "图片", ImageStretch = "UniformToFill", ImageStretchDirection = "UpOnly", ImageBitmapScalingMode = "NearestNeighbor" },
                new() { Type = "Expander", Name = "折叠面板", IsExpanded = false },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplControl0.FontWeight = FontWeights.Bold;", generated);
        Assert.Contains("eplControl0.FontStyle = FontStyles.Italic;", generated);
        Assert.Contains("eplControl0.Padding = new Thickness(8);", generated);
        Assert.Contains("eplControl0.HorizontalContentAlignment = HorizontalAlignment.Right;", generated);
        Assert.Contains("eplControl0.VerticalContentAlignment = VerticalAlignment.Bottom;", generated);
        Assert.Contains("eplControl0.Opacity = 0.5;", generated);
        Assert.Contains("KeyboardNavigation.SetTabIndex(eplControl0, 3);", generated);
        Assert.Contains("KeyboardNavigation.SetIsTabStop(eplControl0, false);", generated);
        Assert.Contains("eplControl1.TextAlignment = TextAlignment.Center;", generated);
        Assert.Contains("eplControl1.TextWrapping = TextWrapping.NoWrap;", generated);
        Assert.Contains("eplControl1.TextTrimming = TextTrimming.CharacterEllipsis;", generated);
        Assert.Contains("IsEditable = true", generated);
        Assert.Contains("IsReadOnly = false", generated);
        Assert.Contains("IsTextSearchEnabled = true", generated);
        Assert.Contains("MaxDropDownHeight = 200", generated);
        Assert.Contains("ComboBox comboBox when comboBox.IsEditable => comboBox.Text", generated);
        Assert.Contains("case ComboBox comboBox when comboBox.IsEditable: comboBox.Text = text; break;", generated);
        Assert.Contains("SelectionMode = System.Windows.Controls.SelectionMode.Extended", generated);
        Assert.Contains("IsIndeterminate = true", generated);
        Assert.Contains("Stretch = Stretch.UniformToFill", generated);
        Assert.Contains("eplControl5.StretchDirection = StretchDirection.UpOnly", generated);
        Assert.Contains("RenderOptions.SetBitmapScalingMode(eplControl5, BitmapScalingMode.NearestNeighbor)", generated);
        Assert.Contains("IsExpanded = false", generated);
    }

    [Fact]
    public void 窗体_可编辑组合框支持只读搜索和内容改变事件()
    {
        ProgramNode program = new Parser(new Lexer("子程序 输入改变() {} ").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new()
                {
                    Type = "ComboBox", Name = "选项", IsEditable = true, IsReadOnly = true,
                    ComboBoxInitialText = "自定义输入", IsTextSearchEnabled = false, ComboBoxMaxDropDownHeight = 360,
                    TextChangedHandler = "输入改变",
                },
            },
        };
        FormDefinition reopened = System.Text.Json.JsonSerializer.Deserialize<FormDefinition>(
            System.Text.Json.JsonSerializer.Serialize(form))!;

        string generated = new CSharpTranspiler().Transpile(program, reopened).CSharp;

        Assert.Contains("IsEditable = true, IsReadOnly = true, IsTextSearchEnabled = false, MaxDropDownHeight = 360, Text = \"自定义输入\"", generated);
        Assert.Contains("eplControl0.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => Epl_输入改变()));", generated);
    }

    [Fact]
    public void 窗体_文件对话框支持可选参数和取消结果()
    {
        ProgramNode program = new Parser(new Lexer(
            "变量 打开路径 = 打开文件对话框(\"文本文件 (*.txt)|*.txt\", \"选择文本\", \"说明.txt\"); 变量 保存路径 = 保存文件对话框();"
        ).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, new FormDefinition()).CSharp;

        Assert.Contains("Epl_OpenFileDialog(Convert.ToString(\"文本文件 (*.txt)|*.txt\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"选择文本\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"说明.txt\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_SaveFileDialog(\"所有文件 (*.*)|*.*\", \"保存文件\", string.Empty)", generated);
        Assert.Contains("dialog.ShowDialog(Epl_GetDialogOwner()) == true ? dialog.FileName : string.Empty", generated);
        Assert.Contains("OverwritePrompt = true", generated);
        Assert.Contains("CheckFileExists = true", generated);
    }

    [Fact]
    public void 窗体_文件对话框拒绝超出范围的参数数量()
    {
        ProgramNode program = new Parser(new Lexer("打开文件对话框(\"a\", \"b\", \"c\", \"d\");").Tokenize()).ParseProgram();

        TranspileException error = Assert.Throws<TranspileException>(() =>
            new CSharpTranspiler().Transpile(program, new FormDefinition()));

        Assert.Contains("打开文件对话框", error.Message);
        Assert.Contains("0 到 3 个参数", error.Message);
    }

    [Fact]
    public void 窗体_生成布局方向和均匀网格尺寸()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "StackPanel", Name = "堆叠", LayoutOrientation = "Horizontal" },
                new() { Type = "WrapPanel", Name = "换行", LayoutOrientation = "Horizontal" },
                new() { Type = "UniformGrid", Name = "均匀网格", UniformGridRows = 3, UniformGridColumns = 4 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new StackPanel { Orientation = Orientation.Horizontal", generated);
        Assert.Contains("new WrapPanel { Orientation = Orientation.Horizontal", generated);
        Assert.Contains("new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 4", generated);
    }

    [Fact]
    public void 窗体_生成Grid行列定义和DataGrid结构数据()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Grid", Name = "布局", GridRowDefinitions = "Auto;2*", GridColumnDefinitions = "120;*", Items = "占位" },
                new()
                {
                    Type = "DataGrid",
                    Name = "表格",
                    DataGridColumns = new List<DesignerDataGridColumnDefinition>
                    {
                        new() { Header = "名称" },
                        new() { Header = "数量" },
                    },
                    DataGridRows = new List<List<string>> { new() { "螺丝", "12" } },
                },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new RowDefinition { Height = GridLength.Auto }", generated);
        Assert.Contains("new RowDefinition { Height = new GridLength(2, GridUnitType.Star) }", generated);
        Assert.Contains("new ColumnDefinition { Width = new GridLength(120) }", generated);
        Assert.Contains("Epl_CreateGrid(new Grid", generated);
        Assert.Contains("Header = \"名称\", Binding = new System.Windows.Data.Binding(\"[0]\")", generated);
        Assert.Contains("Header = \"数量\", Binding = new System.Windows.Data.Binding(\"[1]\")", generated);
        Assert.Contains("new object?[] { \"螺丝\", \"12\" }", generated);
    }

    [Fact]
    public void 窗体_旧版DataGrid和TreeView项目仍可生成()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "DataGrid", Name = "旧表格", Items = "甲;乙" },
                new() { Type = "TreeView", Name = "旧树", Items = "根;分支" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new DataGrid { ItemsSource = new string[] { \"甲\", \"乙\" }", generated);
        Assert.Contains("new TreeView { ItemsSource = new string[] { \"根\", \"分支\" } }", generated);
    }

    [Fact]
    public void 窗体_生成TreeView层级节点()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new()
                {
                    Type = "TreeView",
                    Name = "目录",
                    TreeViewNodes = new List<DesignerTreeNodeDefinition>
                    {
                        new()
                        {
                            Text = "设备",
                            Children = new List<DesignerTreeNodeDefinition>
                            {
                                new() { Text = "PLC", Children = new List<DesignerTreeNodeDefinition> { new() { Text = "状态" } } },
                            },
                        },
                    },
                },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new TreeView { Items = { new TreeViewItem { Header = \"设备\", Items = { new TreeViewItem { Header = \"PLC\", Items = { new TreeViewItem { Header = \"状态\"", generated);
    }

    [Fact]
    public void 窗体_生成容器子项布局和范围方向()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Grid", Name = "网格" },
                new() { Type = "Button", Name = "网格按钮", ParentName = "网格", X = 24, Y = 24, GridRow = 2, GridColumn = 1, GridRowSpan = 2, GridColumnSpan = 3 },
                new() { Type = "DockPanel", Name = "停靠面板", DockPanelLastChildFill = false },
                new() { Type = "Label", Name = "顶部", ParentName = "停靠面板", DockPanelDock = "Top" },
                new() { Type = "Slider", Name = "竖向滑块", RangeOrientation = "Vertical" },
                new() { Type = "ProgressBar", Name = "竖向进度", RangeOrientation = "Vertical" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains(", 2, 1, 2, 3, Dock.Left);", generated);
        Assert.Contains("Grid.SetRowSpan(child, rowSpan); Grid.SetColumnSpan(child, columnSpan)", generated);
        Assert.Contains("Epl_CreateDockPanel(false)", generated);
        Assert.Contains("DockPanel.SetDock(child, dock)", generated);
        Assert.Contains("DockPanel.SetDock(child, Dock.Left)", generated);
        Assert.Contains("Orientation = Orientation.Vertical", generated);
    }

    [Fact]
    public void 窗体_生成列表视图选择模式和日历行为()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "ListView", Name = "多选列表", Items = "甲;乙", SelectionMode = "Extended" },
                new() { Type = "Calendar", Name = "多范围日历", Text = "2025-03-08", CalendarDisplayMode = "Year", CalendarSelectionMode = "MultipleRange", CalendarFirstDayOfWeek = "Monday" },
                new() { Type = "Calendar", Name = "只读日历", CalendarSelectionMode = "None" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("SelectionMode = System.Windows.Controls.SelectionMode.Extended", generated);
        Assert.Contains("DisplayMode = CalendarMode.Year, SelectionMode = CalendarSelectionMode.MultipleRange, FirstDayOfWeek = DayOfWeek.Monday, SelectedDate = Epl_ParseDate(\"2025-03-08\")", generated);
        Assert.Contains("DisplayMode = CalendarMode.Month, SelectionMode = CalendarSelectionMode.None, FirstDayOfWeek = DayOfWeek.Sunday }", generated);
    }

    [Fact]
    public void 窗体_拒绝无效的日历行为()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Calendar", Name = "无效日历", CalendarSelectionMode = "Unknown" },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("包含无效的属性值", error.Message);
    }

    [Fact]
    public void 窗体_拒绝无效的容器子项布局属性()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Grid", Name = "网格" },
                new() { Type = "Button", Name = "按钮", ParentName = "网格", GridColumnSpan = 0 },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("包含无效的属性值", error.Message);
    }

    [Fact]
    public void 窗体_拒绝超深TreeView节点()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var root = new DesignerTreeNodeDefinition { Text = "节点" };
        DesignerTreeNodeDefinition current = root;
        for (int i = 0; i < 32; i++)
        {
            var child = new DesignerTreeNodeDefinition { Text = "子节点" };
            current.Children.Add(child);
            current = child;
        }
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TreeView", Name = "目录", TreeViewNodes = new List<DesignerTreeNodeDefinition> { root } },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("节点层级、数量或文本无效", error.Message);
    }

    [Fact]
    public void 窗体_拒绝无效的Grid和DataGrid定义()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var invalidGrid = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Grid", Name = "布局", GridRowDefinitions = "Auto;bad*" },
            },
        };
        Assert.Contains("Grid 行列定义无效", Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, invalidGrid)).Message);

        var invalidDataGrid = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new()
                {
                    Type = "DataGrid",
                    Name = "表格",
                    DataGridColumns = new List<DesignerDataGridColumnDefinition> { new() { Header = "名称" }, new() { Header = "数量" } },
                    DataGridRows = new List<List<string>> { new() { "只有一格" } },
                },
            },
        };
        Assert.Contains("每行单元格数必须与列数一致", Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, invalidDataGrid)).Message);
    }

    [Fact]
    public void 窗体_拒绝无效的布局属性()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var invalidOrientation = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "StackPanel", Name = "布局", LayoutOrientation = "Diagonal" },
            },
        };
        var orientationError = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, invalidOrientation));
        Assert.Contains("包含无效的属性值", orientationError.Message);

        var invalidDimensions = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "UniformGrid", Name = "网格", UniformGridColumns = 101 },
            },
        };
        var dimensionsError = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, invalidDimensions));
        Assert.Contains("包含无效的属性值", dimensionsError.Message);
    }

    [Fact]
    public void 窗体_拒绝无效的控件属性选项()
    {
        var program = new Parser(new Lexer("输出(1);").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Image", Name = "图片", ImageStretch = "InvalidValue" },
            },
        };

        var exception = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("包含无效的属性值", exception.Message);
        form.Controls[0].ImageStretch = "Uniform";
        form.Controls[0].ImageStretchDirection = "InvalidValue";
        Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));
        form.Controls[0].ImageStretchDirection = "Both";
        form.Controls[0].ImageBitmapScalingMode = "InvalidValue";
        Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));
    }

    [Fact]
    public void 窗体_生成非可视EtherNetIp组件和标签读写接口()
    {
        var program = new Parser(new Lexer(
            """变量 状态 = 读取布尔标签("PLC1", "Run"); 写入整数标签("PLC1", "Count", 12);"""
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "CipCommunication", Name = "PLC1", RemoteAddress = "192.168.1.10", Port = 44818, TimeoutMs = 2500 },
                new() { Type = "Button", Name = "按钮1" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("""new CipTagComponent { RemoteAddress = "192.168.1.10", Port = 44818, TimeoutMs = 2500, BoolAsInt = false, AllowWrites = false }""", generated);
        Assert.Contains("""EplCipClients["MainForm.PLC1"] = eplCipClient0;""", generated);
        Assert.Contains("""Epl_GetCipClient("PLC1").ReadBoolTag("Run")""", generated);
        Assert.Contains("""Epl_CipWriteInt16("PLC1", "Count", 12)""", generated);
        Assert.DoesNotContain("""EplControls.Add("MainForm.PLC1""", generated);
    }

    [Fact]
    public void 窗体_通讯组件成员调用绑定到对应实例()
    {
        var program = new Parser(new Lexer(
            """变量 状态 = PLC1.ReadBoolTag("Run"); PLC1.写入整数标签("Count", 12); PLC1.Connect();"""
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "CipCommunication", Name = "PLC1" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("dynamic 状态 = Epl_GetCipClient(\"PLC1\").ReadBoolTag(\"Run\");", generated);
        Assert.Contains("Epl_CipWriteInt16(\"PLC1\", \"Count\", 12);", generated);
        Assert.Contains("Epl_GetCipClient(\"PLC1\").Connect();", generated);
    }

    [Fact]
    public void 窗体_未知通讯组件成员调用会报错()
    {
        var program = new Parser(new Lexer("PLC2.ReadBoolTag(\"Run\");").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "CipCommunication", Name = "PLC1" },
            },
        };

        var exception = Assert.ThrowsAny<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("找不到通讯组件“PLC2”", exception.Message);
    }

    [Fact]
    public void WebSocket长连接组件_生成配置实例和连接收发调用()
    {
        ProgramNode program = new Parser(new Lexer(
            "WS连接.Connect(); WS连接.SendText(\"hello\"); 文本 回复 = WS连接.ReceiveText(); WS连接.Disconnect(); 逻辑 已连接 = WS连接.IsConnected; WS连接.TimeoutMs = 7000;"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "WebSocketClient", Name = "WS连接", WebSocketUrl = "ws://127.0.0.1:19093/", WebSocketTimeoutMs = 4000 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new WebSocketClientComponent { Url = \"ws://127.0.0.1:19093/\", TimeoutMs = 4000 }", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"WS连接\").Connect()", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"WS连接\").SendText", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"WS连接\").ReceiveText()", generated);
        Assert.Contains("Epl_GetWebSocketClient(\"WS连接\").TimeoutMs = Convert.ToInt32(7000, CultureInfo.CurrentCulture)", generated);
        Assert.Contains("component.Dispose();", generated);
    }

    [Fact]
    public void 窗体_TCP服务器和客户端生成实例及成员调用()
    {
        var program = new Parser(new Lexer(
            "服务器1.Start(); 变量 等待结果 = 服务器1.WaitForClient(); 客户端1.Connect(); 客户端1.SendLine(\"hello\"); 变量 在线 = 客户端1.IsConnected;"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TcpServer", Name = "服务器1", RemoteAddress = "127.0.0.1", Port = 9000, TimeoutMs = 5000 },
                new() { Type = "TcpClient", Name = "客户端1", RemoteAddress = "localhost", Port = 9000, TimeoutMs = 5000 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new TcpServerComponent { BindAddress = \"127.0.0.1\", Port = 9000, TimeoutMs = 5000 }", generated);
        Assert.Contains("new TcpClientComponent { RemoteAddress = \"localhost\", Port = 9000, TimeoutMs = 5000 }", generated);
        Assert.Contains("Epl_GetTcpServer(\"服务器1\").WaitForClient()", generated);
        Assert.Contains("Epl_GetTcpClient(\"客户端1\").SendLine(Convert.ToString(\"hello\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("component.Dispose();", generated);
    }

    [Fact]
    public void API调用_转译为Runtime原生函数调用()
    {
        var result = Tpl("变量 进程号 = API调用(\"kernel32.dll\", \"GetCurrentProcessId\", \"uint\");");

        Assert.Contains("dynamic 进程号 = NativeApiInvoker.Invoke(\"kernel32.dll\", \"GetCurrentProcessId\", \"uint\");", result.CSharp);
    }

    [Fact]
    public void API调用_无效的参数对数量会报错()
    {
        var program = new Parser(new Lexer("API调用(\"kernel32.dll\", \"GetCurrentProcessId\", \"uint\", \"int\");").Tokenize()).ParseProgram();

        var exception = Assert.ThrowsAny<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program));

        Assert.Contains("类型和值", exception.Message);
    }

    [Fact]
    public void 窗体_组件Text和控件属性成员可读写()
    {
        var program = new Parser(new Lexer(
            "变量 原文本 = 输入框.Text; 输入框.Text = \"新文本\"; 滑块1.Value = 42; 选择框1.IsChecked = 真; 按钮1.Disable(); 按钮1.Hide();"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TextBox", Name = "输入框" },
                new() { Type = "Slider", Name = "滑块1" },
                new() { Type = "CheckBox", Name = "选择框1" },
                new() { Type = "Button", Name = "按钮1" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("dynamic 原文本 = ((dynamic)Epl_GetControlProperty(\"输入框\", \"Text\"));", generated);
        Assert.Contains("Epl_SetControlProperty(\"输入框\", \"Text\", \"新文本\");", generated);
        Assert.Contains("Epl_SetControlProperty(\"滑块1\", \"Value\", 42);", generated);
        Assert.Contains("Epl_SetControlProperty(\"选择框1\", \"IsChecked\", true);", generated);
        Assert.Contains("Epl_SetControlProperty(\"按钮1\", \"IsEnabled\", false);", generated);
        Assert.Contains("Epl_SetControlProperty(\"按钮1\", \"IsVisible\", false);", generated);
    }

    [Fact]
    public void 窗体_生成生命周期和交互事件绑定()
    {
        var program = new Parser(new Lexer(
            "子程序 创建() {} 子程序 激活() {} 子程序 点击() {} 子程序 关闭前() {} 子程序 关闭后() {}"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            LoadedHandler = "创建",
            ActivatedHandler = "激活",
            ClickHandler = "点击",
            ClosingHandler = "关闭前",
            ClosedHandler = "关闭后",
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplWindow.Loaded += (_, _) => Epl_创建();", generated);
        Assert.Contains("eplWindow.Activated += (_, _) => Epl_激活();", generated);
        Assert.Contains("eplWindow.PreviewMouseLeftButtonDown += (_, _) => Epl_点击();", generated);
        Assert.Contains("eplWindow.Closing += (_, _) => Epl_关闭前();", generated);
        Assert.Contains("eplWindow.Closed += (_, _) => Epl_关闭后();", generated);
    }

    [Fact]
    public void 窗体生命周期事件_校验处理器存在且无参数()
    {
        var program = new Parser(new Lexer("子程序 有参数(x) {} ").Tokenize()).ParseProgram();
        var form = new FormDefinition { LoadedHandler = "缺失事件" };
        var missing = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));
        Assert.Contains("MainForm", missing.Message);
        var hasParameters = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, new FormDefinition { LoadedHandler = "有参数" }));
        Assert.Contains("不能声明参数", hasParameters.Message);
    }

    [Fact]
    public void 窗体_Timer组件生成Tick调度和定时器成员访问()
    {
        var program = new Parser(new Lexer(
            "子程序 计时() {} 子程序 开始() { 定时器1.Interval = 25; 定时器1.Start(); 变量 正在运行 = 定时器1.IsEnabled; 定时器1.Stop(); }"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Timer", Name = "定时器1", IntervalMs = 100, TickHandler = "计时" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("var eplTimer0 = new TimerComponent(100);", generated);
        Assert.Contains("int eplTimerTickPending0 = 0;", generated);
        Assert.Contains("if (System.Threading.Interlocked.Exchange(ref eplTimerTickPending0, 1) != 0) return;", generated);
        Assert.Contains("eplWindow.Dispatcher.BeginInvoke(new Action(() =>", generated);
        Assert.Contains("if (EplClosedForms.Contains(\"MainForm\") || !EplForms.TryGetValue(\"MainForm\", out Window? currentWindow) || !ReferenceEquals(currentWindow, eplWindow)) return;", generated);
        Assert.Contains("Epl_计时();", generated);
        Assert.Contains("System.Threading.Volatile.Write(ref eplTimerTickPending0, 0);", generated);
        Assert.Contains("Epl_GetTimer(\"定时器1\").IntervalMs = Convert.ToInt32(25, CultureInfo.CurrentCulture);", generated);
        Assert.Contains("Epl_GetTimer(\"定时器1\").Start();", generated);
        Assert.Contains("dynamic 正在运行 = Epl_GetTimer(\"定时器1\").IsEnabled;", generated);
        Assert.Contains("Epl_GetTimer(\"定时器1\").Stop();", generated);
        Assert.Contains("timer.Dispose();", generated);
    }

    [Fact]
    public void 窗体_文件监视器生成事件调度和组件成员访问()
    {
        var program = new Parser(new Lexer(
            "子程序 变化() {} 子程序 开始() { 文件监视器1.Start(); 变量 路径 = 文件监视器1.LastPath; 变量 类型 = 文件监视器1.LastChangeType; 文件监视器1.Stop(); }"
        ).Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "FileWatcher", Name = "文件监视器1", DirectoryPath = "logs", WatcherFilter = "*.log", IncludeSubdirectories = true, ChangedHandler = "变化" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new FileWatcherComponent(Path.GetFullPath(Path.IsPathRooted(\"logs\") ? \"logs\" : Path.Combine(AppContext.BaseDirectory, \"logs\")), \"*.log\", true)", generated);
        Assert.Contains("eplFileWatcher0.Changed += (_, _) =>", generated);
        Assert.Contains("eplWindow.Dispatcher.BeginInvoke(new Action(() => Epl_变化()))", generated);
        Assert.Contains("Epl_GetFileWatcher(\"文件监视器1\").Start();", generated);
        Assert.Contains("dynamic 路径 = Epl_GetFileWatcher(\"文件监视器1\").LastPath;", generated);
        Assert.Contains("dynamic 类型 = Epl_GetFileWatcher(\"文件监视器1\").LastChangeType;", generated);
        Assert.Contains("Epl_GetFileWatcher(\"文件监视器1\").Stop();", generated);
        Assert.Contains("watcher.Dispose();", generated);
    }

    [Fact]
    public void Tcp组件支持中文操作端点诊断和断开客户端()
    {
        ProgramNode program = new Parser(new Lexer(
            "子程序 网络操作() { 服务端.启动(); 逻辑 监听中 = 服务端.正在运行; 逻辑 有客户端 = 服务端.客户端已连接; 文本 本机端点 = 服务端.本地端点; 文本 客户端端点 = 服务端.客户端远程端点; 服务端.等待客户端(); 服务端.发送文本(\"你好\"); 文本 收到 = 服务端.接收文本(); 服务端.断开客户端(); 客户端.连接(); 逻辑 已连接 = 客户端.已连接; 文本 远程端点 = 客户端.远程端点; 客户端.发送文本(收到); 文本 回复 = 客户端.接收文本(); 客户端.断开(); 服务端.停止(); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TcpServer", Name = "服务端", RemoteAddress = "127.0.0.1", Port = 9000, TimeoutMs = 3000 },
                new() { Type = "TcpClient", Name = "客户端", RemoteAddress = "127.0.0.1", Port = 9000, TimeoutMs = 3000 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_GetTcpServer(\"服务端\").DisconnectClient();", generated);
        Assert.Contains("Epl_GetTcpServer(\"服务端\").LocalEndpoint", generated);
        Assert.Contains("Epl_GetTcpServer(\"服务端\").ClientRemoteEndpoint", generated);
        Assert.Contains("Epl_GetTcpClient(\"客户端\").RemoteEndpoint", generated);
        Assert.Contains("Epl_GetTcpClient(\"客户端\").IsConnected", generated);
        Assert.Contains("Epl_GetTcpClient(\"客户端\").Connect()", generated);
        Assert.Contains("Epl_GetTcpClient(\"客户端\").SendLine", generated);
    }

    [Fact]
    public void OpcUaClient转译真实Session读写及安全配置()
    {
        var program = new Parser(new Lexer("子程序 通讯() { OpcUa.Connect(); 逻辑 已连接 = OpcUa.IsConnected; 逻辑 状态 = OpcUa.ReadBool(\"ns=3;s=DataBlock.Enable\"); 变量 节点 = OpcUa.BrowseNodeDescriptions(\"ns=3;s=DataBlock\"); OpcUa.SubscribeToControl(\"ns=3;s=DataBlock.Enable\", \"结果\"); OpcUa.Unsubscribe(\"ns=3;s=DataBlock.Enable\"); OpcUa.WriteValue(\"ns=3;s=DataBlock.Enable\", 真); OpcUa.Disconnect(); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "OpcUaClient", Name = "OpcUa", OpcUaEndpointUrl = "opc.tcp://192.168.0.10:4840", TimeoutMs = 7000, OpcUaUseSecurity = true, OpcUaTrustServerCertificate = true, AllowWrites = true },
                // 订阅回调要把值写到“结果”；窗体必须声明该控件，否则编译期会直接报缺失。
                new() { Type = "Label", Name = "结果", Text = "等待变化" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new OpcUaClientComponent { EndpointUrl = \"opc.tcp://192.168.0.10:4840\", TimeoutMs = 7000, UseSecurity = true, TrustServerCertificate = true, AllowWrites = true }", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").Connect()", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").ReadBool(Convert.ToString(\"ns=3;s=DataBlock.Enable\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").BrowseNodeDescriptions(Convert.ToString(\"ns=3;s=DataBlock\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").SubscribeToControl(Convert.ToString(\"ns=3;s=DataBlock.Enable\", CultureInfo.CurrentCulture) ?? string.Empty, (global::System.Action<global::EplStudio.Runtime.Communication.OpcUaValueChangedEventArgs>)(change =>", generated);
        Assert.Contains("Application.Current.Dispatcher.BeginInvoke", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").Unsubscribe(Convert.ToString(\"ns=3;s=DataBlock.Enable\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").WriteValue(Convert.ToString(\"ns=3;s=DataBlock.Enable\", CultureInfo.CurrentCulture) ?? string.Empty, true)", generated);
        Assert.Contains("Epl_GetOpcUaClient(\"OpcUa\").Disconnect()", generated);
        Assert.Contains("foreach (OpcUaClientComponent client in EplOpcUaClients.Values.Distinct()) client.Dispose();", generated);
        Assert.Contains("if (capacity == null) Epl_GetCipClient(clientName).WriteStringTag", generated);
        Assert.Contains("else Epl_GetCipClient(clientName).WriteStringTag", generated);
        Assert.DoesNotContain("capacity == null ? Epl_GetCipClient", generated);
    }

    [Fact]
    public void 文件管理器转译方法和根目录属性访问()
    {
        var program = new Parser(new Lexer("子程序 保存() { 文件管理器1.WriteText(\"note.txt\", \"你好\", \"UTF-8\"); 文本 内容 = 文件管理器1.ReadText(\"note.txt\", \"UTF-8\"); 变量 文件 = 文件管理器1.ListFiles(\".\", \"*.txt\", 真); 文件管理器1.WriteXmlElementValue(\"settings.xml\", \"Theme\", \"dark\"); 文本 XML主题 = 文件管理器1.ReadXmlElementValue(\"settings.xml\", \"Theme\", \"light\"); 文件管理器1.WriteJsonValue(\"settings.json\", \"theme\", \"dark\"); 文本 JSON主题 = 文件管理器1.ReadJsonValue(\"settings.json\", \"theme\", \"light\"); 文件管理器1.WriteIniValue(\"settings.ini\", \"App\", \"Theme\", \"dark\"); 文本 主题 = 文件管理器1.ReadIniValue(\"settings.ini\", \"App\", \"Theme\", \"light\"); 字节集 数据 = 文件管理器1.ReadBytes(\"payload.bin\"); 文件管理器1.WriteBytes(\"copy.bin\", 数据); 文本 摘要 = 文件管理器1.GetSha256(\"copy.bin\"); 文件管理器1.CreateZipFromDirectory(\"source\", \"source.zip\"); 文件管理器1.ExtractZip(\"source.zip\", \"restored\"); 文件管理器1.DeleteDirectory(\"old\", 假); 文件管理器1.BaseDirectory = \"data\"; }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "FileManager", Name = "文件管理器1", FileManagerRootDirectory = "workspace" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new FileManagerComponent(Path.IsPathRooted(\"workspace\") ? \"workspace\" : Path.Combine(AppContext.BaseDirectory, \"workspace\"))", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteText(Convert.ToString(\"note.txt\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"你好\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"UTF-8\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadText(Convert.ToString(\"note.txt\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"UTF-8\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ListFiles(Convert.ToString(\".\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"*.txt\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteXmlElementValue(Convert.ToString(\"settings.xml\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"Theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"dark\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadXmlElementValue(Convert.ToString(\"settings.xml\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"Theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"light\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteJsonValue(Convert.ToString(\"settings.json\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"dark\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadJsonValue(Convert.ToString(\"settings.json\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"light\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteIniValue(Convert.ToString(\"settings.ini\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"App\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"Theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"dark\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadIniValue(Convert.ToString(\"settings.ini\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"App\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"Theme\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"light\", CultureInfo.CurrentCulture) ?? string.Empty, \"UTF-8\")", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadBytes(Convert.ToString(\"payload.bin\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteBytes(Convert.ToString(\"copy.bin\", CultureInfo.CurrentCulture) ?? string.Empty, 数据)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").GetSha256(Convert.ToString(\"copy.bin\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").DeleteDirectory(Convert.ToString(\"old\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(false, CultureInfo.CurrentCulture))", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").BaseDirectory = Convert.ToString(\"data\", CultureInfo.CurrentCulture) ?? string.Empty;", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").CreateZipFromDirectory(Convert.ToString(\"source\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"source.zip\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ExtractZip(Convert.ToString(\"source.zip\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToString(\"restored\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
    }

    [Fact]
    public void 文件管理器转译CSV记录读写()
    {
        var program = new Parser(new Lexer("子程序 保存() { 变量 记录 = 文件管理器1.ReadCsv(\"records.csv\"); 文件管理器1.WriteCsv(\"copy.csv\", [[\"编号\", \"名称\"]]); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "FileManager", Name = "文件管理器1", FileManagerRootDirectory = "workspace" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").ReadCsv(Convert.ToString(\"records.csv\", CultureInfo.CurrentCulture) ?? string.Empty)", generated);
        Assert.Contains("Epl_GetFileManager(\"文件管理器1\").WriteCsv(", generated);
    }

    [Fact]
    public void 文件管理器返回的数组可以赋给强类型数组变量()
    {
        var program = new Parser(new Lexer("子程序 扫描() { 文本[] 文件列表 = 文件管理器1.ListFiles(\".\", \"*.txt\"); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "FileManager", Name = "文件管理器1", FileManagerRootDirectory = "workspace" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("string[] 文件列表 = Epl_GetFileManager(\"文件管理器1\").ListFiles(", generated);
        Assert.DoesNotContain("string[] 文件列表 = Convert.ToString(", generated);
    }

    [Fact]
    public void 文件监视器Changed事件必须绑定有效子程序()
    {
        var program = new Parser(new Lexer("子程序 有参数(x) {} ").Tokenize()).ParseProgram();
        var missingHandler = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program,
            new FormDefinition { Controls = new List<DesignerControlDefinition> { new() { Type = "FileWatcher", Name = "文件监视器1", ChangedHandler = "缺失" } } }));
        Assert.Contains("文件变化", missingHandler.Message);
        var emptyPath = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program,
            new FormDefinition { Controls = new List<DesignerControlDefinition> { new() { Type = "FileWatcher", Name = "文件监视器1", DirectoryPath = " " } } }));
        Assert.Contains("目录和筛选模式不能为空", emptyPath.Message);
    }

    [Fact]
    public void 定时器Tick事件要求处理器且间隔有效()
    {
        var program = new Parser(new Lexer("子程序 有参数(x) {} ").Tokenize()).ParseProgram();
        var missingHandler = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program,
            new FormDefinition { Controls = new List<DesignerControlDefinition> { new() { Type = "Timer", Name = "定时器1", TickHandler = "缺失" } } }));
        Assert.Contains("计时触发", missingHandler.Message);
        var invalidInterval = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program,
            new FormDefinition { Controls = new List<DesignerControlDefinition> { new() { Type = "Timer", Name = "定时器1", IntervalMs = 0 } } }));
        Assert.Contains("间隔", invalidInterval.Message);
    }

    [Fact]
    public void 窗体_编辑框生成输入限制滚动和密码行为()
    {
        var program = new Parser(new Lexer("子程序 输入变化() {} ").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TextBox", Name = "账号", InputMaxLength = 32, InputCharacterCasing = "Upper", InputSpellCheckEnabled = true },
                new() { Type = "MultilineTextBox", Name = "备注", InputMaxLength = 8000, InputAcceptsTab = true, InputVerticalScrollBarVisibility = "Visible", InputHorizontalScrollBarVisibility = "Auto" },
                new() { Type = "PasswordBox", Name = "密码", InputMaxLength = 64, PasswordCharacter = "#", TextChangedHandler = "输入变化" },
                new() { Type = "RichTextBox", Name = "说明", InputSpellCheckEnabled = true },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplControl0.MaxLength = 32", generated);
        Assert.Contains("eplControl0.CharacterCasing = CharacterCasing.Upper", generated);
        Assert.Contains("SpellCheck.SetIsEnabled(eplControl0, true)", generated);
        Assert.Contains("eplControl1.AcceptsTab = true", generated);
        Assert.Contains("eplControl1.VerticalScrollBarVisibility = ScrollBarVisibility.Visible", generated);
        Assert.Contains("eplControl1.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto", generated);
        Assert.Contains("eplControl2.PasswordChar = \"#\"[0]", generated);
        Assert.Contains("eplControl2.PasswordChanged += (_, _) => Epl_输入变化()", generated);
        Assert.Contains("SpellCheck.SetIsEnabled(eplControl3, true)", generated);
    }

    [Fact]
    public void 窗体_拒绝无效编辑框输入属性()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TextBox", Name = "无效输入框", InputMaxLength = -1 },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("无效的属性值", error.Message);
    }

    [Fact]
    public void 窗体_按钮生成键盘操作图标外观与重复时序()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "提交", Text = "提交", ButtonIsDefault = true, ButtonIsCancel = true, ButtonClickMode = "Press", ButtonVariant = "Primary", ButtonIconGlyph = "✓", ButtonIconPlacement = "Left", ButtonNormalImagePath = "resources/button.png", ButtonPressedImagePath = "resources/button-pressed.png", ButtonCornerRadius = 8, ButtonBorderColor = "#FF1450AA" },
                new() { Type = "RepeatButton", Name = "递增", Text = "递增", ButtonClickMode = "Hover", ButtonVariant = "Destructive", ButtonIconGlyph = "+", ButtonIconPlacement = "Top", ButtonCornerRadius = 2, RepeatButtonDelayMs = 1000, RepeatButtonIntervalMs = 250 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Content = Epl_CreateButtonContent(\"提交\", \"✓\", \"Left\"), Style = Epl_GetButtonStyle(8)", generated);
        Assert.Contains("eplControl0.ClickMode = ClickMode.Press", generated);
        Assert.Contains("eplControl0.IsDefault = true", generated);
        Assert.Contains("eplControl0.IsCancel = true", generated);
        Assert.Contains("eplControl0.Background = (Brush)new BrushConverter().ConvertFromString(\"#FF2563EB\")!", generated);
        Assert.Contains("eplControl0.BorderBrush = (Brush)new BrushConverter().ConvertFromString(\"#FF1450AA\")!", generated);
        Assert.Contains("Epl_ApplyButtonImages(eplControl0, \"resources/button.png\", \"resources/button-pressed.png\")", generated);
        Assert.Contains("ImageBrush? pressedBrush = pressedImage is null ? null : new ImageBrush(pressedImage)", generated);
        Assert.Contains("ButtonBase.IsPressedProperty", generated);
        Assert.Contains("Content = Epl_CreateButtonContent(\"递增\", \"+\", \"Top\"), Style = Epl_GetButtonStyle(2, true)", generated);
        Assert.Contains("eplControl1.ClickMode = ClickMode.Hover", generated);
        Assert.Contains("eplControl1.Delay = 1000", generated);
        Assert.Contains("eplControl1.Interval = 250", generated);
        Assert.Contains("if (string.IsNullOrEmpty(icon)) return text", generated);
        Assert.Contains("Thickness iconMargin = placement switch", generated);
        Assert.Contains("ButtonBase button => Epl_GetButtonText(button)", generated);
        Assert.Contains("case ButtonBase button when button.Content is Panel panel", generated);
    }

    [Fact]
    public void 窗体_拒绝无效按钮配置()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "无效按钮", ButtonCornerRadius = 25 },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));

        Assert.Contains("无效的属性值", error.Message);
    }

    [Fact]
    public void 窗体_按钮样式与画布客户区尺寸保持一致()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Width = 900,
            Height = 680,
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "开始按钮", Text = "开始" },
                new() { Type = "TextBlock", Name = "说明", Foreground = "#FF20334A", TextWrapping = "Wrap", TextAlignment = "Center", TextTrimming = "CharacterEllipsis" },
                new() { Type = "GroupBox", Name = "容器", Background = "#FFFFFFFF" },
                new() { Type = "TextBox", Name = "单行输入" },
                new() { Type = "MultilineTextBox", Name = "多行输入" },
                new() { Type = "ComboBox", Name = "下拉选择" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplControl1.Foreground = (Brush)new BrushConverter().ConvertFromString(\"#FF20334A\")!;", generated);
        Assert.Contains("eplControl2.Background = (Brush)new BrushConverter().ConvertFromString(\"#FFFFFFFF\")!;", generated);
        Assert.Contains("eplControl1.TextWrapping = TextWrapping.Wrap;", generated);
        Assert.Contains("eplControl1.TextAlignment = TextAlignment.Center;", generated);
        Assert.Contains("eplControl1.TextTrimming = TextTrimming.CharacterEllipsis;", generated);
        Assert.Contains("Padding = new Thickness(4, 1, 4, 1)", generated);
        Assert.Contains("Padding = new Thickness(4)", generated);
        Assert.Contains("Padding = new Thickness(6, 4, 6, 4)", generated);
        Assert.Contains("Style = Epl_GetButtonStyle(4)", generated);
        Assert.Contains("FontFamily = new FontFamily(\"Segoe UI\"), FontSize = 12", generated);
        Assert.Contains("CornerRadius=\\\"4\\\"", generated);
        Assert.Contains("Value=\\\"0.92\\\"", generated);
        Assert.Contains("eplWindow.SizeToContent = SizeToContent.WidthAndHeight", generated);
        Assert.Contains("eplWindow.ContentRendered += (_, _) => eplWindow.SizeToContent = SizeToContent.Manual", generated);
        Assert.Contains("ScrollViewer { Content: Canvas scrollCanvas }", generated);
        Assert.Contains("if (canvas is not null) { canvas.Width = w; canvas.Height = h; }", generated);
        Assert.Contains("if (window.IsLoaded) window.Dispatcher.BeginInvoke", generated);
    }

    [Fact]
    public void 窗体_窗口尺寸策略与画布滚动条属性生效()
    {
        // 同一组 FormDefinition 属性必须同时驱动 EPL 转译路径与 C# 设计器生成路径，
        // 否则属性面板里改了值，EPL 工程仍按硬编码 Auto 生成。
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Name = "MainForm",
            SizeToContentMode = "Manual",
            CanvasHorizontalScrollBarVisibility = "Disabled",
            CanvasVerticalScrollBarVisibility = "Visible"
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("eplWindow.SizeToContent = SizeToContent.Manual", generated);
        Assert.DoesNotContain("eplWindow.SizeToContent = SizeToContent.WidthAndHeight", generated);
        Assert.DoesNotContain("eplWindow.ContentRendered += (_, _) => eplWindow.SizeToContent = SizeToContent.Manual", generated);
        Assert.Contains("HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled", generated);
        Assert.Contains("VerticalScrollBarVisibility = ScrollBarVisibility.Visible", generated);
    }

    [Fact]
    public void 窗体_生成扩展窗口属性()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Name = "MainForm",
            MinWidth = 480,
            MinHeight = 360,
            Topmost = true,
            ShowInTaskbar = false,
            WindowStartupLocation = "Manual",
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("MinWidth = 480, MinHeight = 360", generated);
        Assert.Contains("Topmost = true, ShowInTaskbar = false", generated);
        Assert.Contains("WindowStartupLocation = WindowStartupLocation.Manual", generated);
    }

    [Fact]
    public void 窗体_生成边框调整尺寸状态和手动位置属性()
    {
        var program = new Parser(new Lexer("").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            WindowStyle = "None",
            ResizeMode = "CanResizeWithGrip",
            WindowState = "Maximized",
            WindowStartupLocation = "Manual",
            Left = -120,
            Top = 45,
            MaxWidth = 1200,
            MaxHeight = 900,
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("MaxWidth = 1200, MaxHeight = 900", generated);
        Assert.Contains("WindowStyle = WindowStyle.None", generated);
        Assert.Contains("ResizeMode = ResizeMode.CanResizeWithGrip", generated);
        Assert.Contains("WindowState = WindowState.Maximized", generated);
        Assert.Contains("WindowStartupLocation = WindowStartupLocation.Manual", generated);
        Assert.Contains("Left = -120, Top = 45", generated);

        var legacyForm = new FormDefinition { Resizable = false };
        string legacyGenerated = new CSharpTranspiler().Transpile(program, legacyForm).CSharp;
        Assert.Contains("ResizeMode = ResizeMode.NoResize", legacyGenerated);
        Assert.Contains("WindowStyle = WindowStyle.SingleBorderWindow", legacyGenerated);
        Assert.Contains("MaxWidth = double.PositiveInfinity, MaxHeight = double.PositiveInfinity", legacyGenerated);
    }

    [Fact]
    public void 多窗体_可生成子窗体并按名称打开()
    {
        var program = new Parser(new Lexer("子程序 打开设置() { 显示窗体(\"Settings\"); }").Tokenize()).ParseProgram();
        var forms = new List<FormDefinition>
        {
            new() { Name = "MainForm", Controls = new List<DesignerControlDefinition> { new() { Type = "Button", Name = "按钮" } } },
            new() { Name = "Settings", Controls = new List<DesignerControlDefinition> { new() { Type = "Label", Name = "按钮" } } },
        };

        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm").CSharp;

        Assert.Contains("EplForms.Add(\"Settings\", Epl_CreateForm1());", generated);
        Assert.Contains("Epl_ShowForm(\"Settings\");", generated);
        Assert.Contains("EplControls[\"Settings.按钮\"] = eplControl0;", generated);
        Assert.Contains("eplApplication.MainWindow = EplForms[\"MainForm\"]", generated);
        Assert.Contains("eplApplication.ShutdownMode = ShutdownMode.OnMainWindowClose;", generated);
        Assert.Contains("eplApplication.Run(EplForms[\"MainForm\"]);", generated);
        Assert.Contains("window.IsVisible", generated);
        Assert.Contains("window.Activate();", generated);
        Assert.Contains("candidate.IsActive && !ReferenceEquals(candidate, window)", generated);
        Assert.Contains("owner ??= mainWindow;", generated);
        Assert.Contains("if (!ReferenceEquals(ancestor, window)) continue;", generated);
        Assert.Contains("window.Owner = owner;", generated);
    }

    [Fact]
    public void 窗体_可隐藏关闭并重新创建已关闭窗体()
    {
        var program = new Parser(new Lexer("子程序 切换窗口() { 隐藏窗体(\"MainForm\"); 关闭窗体(\"Settings\"); 显示窗体(\"Settings\"); }").Tokenize()).ParseProgram();
        var forms = new[] { new FormDefinition { Name = "MainForm" }, new FormDefinition { Name = "Settings" } };

        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm").CSharp;

        Assert.Contains("Epl_HideForm(\"MainForm\");", generated);
        Assert.Contains("Epl_CloseForm(\"Settings\");", generated);
        Assert.Contains("EplFormFactories.Add(\"Settings\", Epl_CreateForm1);", generated);
        Assert.Contains("if (EplClosedForms.Remove(name))", generated);
        Assert.Contains("window = EplFormFactories[name]();", generated);
        Assert.Contains("if (EplClosedForms.Contains(name)) return;", generated);
        Assert.Contains("private static void Epl_EnsureControlFormCreated(string name)", generated);
        Assert.Contains("if (!EplClosedForms.Contains(formName)) return;", generated);
        Assert.Contains("Window window = factory();", generated);
        Assert.Contains("Epl_EnsureControlFormCreated(name);", generated);
        Assert.Contains("Epl_FormClosed(\"Settings\")", generated);
        Assert.Contains("Epl_HideForm(\"MainForm\");", generated);
    }

    [Fact]
    public void 窗体_启动和窗口管理功能可由EPL代码调用()
    {
        var program = new Parser(new Lexer(
            "确保单实例(); 记住窗体状态(\"MainForm\", 真); 启动时最小化(\"MainForm\", 假); " +
            "设置窗体标题(\"MainForm\", \"运行时标题\"); 设置窗体尺寸(\"MainForm\", 900, 600); " +
            "设置窗体位置(\"MainForm\", 20, 30); 设置窗体状态(\"MainForm\", \"最大化\"); 执行窗体操作(\"MainForm\", \"切换最大化\"); " +
            "设置窗体图标(\"MainForm\", \"resources/app.ico\"); 设置窗体背景色(\"MainForm\", \"#FF336699\"); 设置窗体主题(\"MainForm\", \"深色\"); " +
            "设置窗体无边框(\"MainForm\", 真); 启用窗体拖动(\"MainForm\", 真); 设置窗体透明度(\"MainForm\", 0.8); " +
            "窗体淡入(\"MainForm\", 0.3); 绑定窗体快捷键(\"MainForm\", \"Ctrl+Shift+M\", \"最小化\"); " +
            "设置窗体置顶(\"MainForm\", 真); 设置窗体任务栏显示(\"MainForm\", 真); 设置窗体可调整(\"MainForm\", 真); " +
            "关闭确认(\"MainForm\", \"确定退出？\"); 启用系统托盘(\"MainForm\", \"示例应用\", \"resources/app.ico\"); " +
            "添加托盘菜单项(\"自定义操作\", \"托盘操作\"); 添加托盘菜单分隔线(); 清空托盘菜单(); " +
            "设置托盘图标(\"warning\"); 恢复托盘默认图标(); 关闭时隐藏到托盘(\"MainForm\", 真); 设置开机自启(假); 子程序 托盘操作() {} ").Tokenize()).ParseProgram();
        var form = new FormDefinition { Name = "MainForm", IconPath = "resources/Icons/demo.ico" };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_EnsureSingleInstance();", generated);
        Assert.Contains("Epl_RememberFormState(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_SetStartupMinimized(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(false, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_SetFormTitle(\"MainForm\", \"运行时标题\");", generated);
        Assert.Contains("Epl_SetFormSize(\"MainForm\", 900, 600);", generated);
        Assert.Contains("Epl_SetFormPosition(\"MainForm\", 20, 30);", generated);
        Assert.Contains("Epl_SetFormState(\"MainForm\", \"最大化\");", generated);
        Assert.Contains("Epl_PerformWindowAction(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"切换最大化\");", generated);
        Assert.Contains("\"切换最大化\" => () => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized", generated);
        Assert.Contains("Action perform = Epl_CreateWindowAction(name, action);", generated);
        Assert.Contains("Epl_SetFormIcon(\"MainForm\", \"resources/app.ico\");", generated);
        Assert.Contains("Epl_SetFormBackground(\"MainForm\", \"#FF336699\");", generated);
        Assert.Contains("Epl_SetFormTheme(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"深色\");", generated);
        Assert.Contains("bool dark = value switch", generated);
        Assert.Contains("control is ButtonBase or TextBoxBase", generated);
        Assert.Contains("LogicalTreeHelper.GetChildren(node)", generated);
        Assert.Contains("未知窗体主题", generated);
        Assert.Contains("Epl_SetFormBorderless(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_SetFormDrag(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_SetFormOpacity(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, 0.8);", generated);
        Assert.Contains("Epl_FadeIn(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, 0.3);", generated);
        Assert.Contains("Epl_BindFormShortcut(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"Ctrl+Shift+M\", \"最小化\");", generated);
        Assert.Contains("Epl_CloseToTray(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, Convert.ToBoolean(true, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("if (enabled && (EplTrayIcon is null || EplTrayMenu?.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Any() != true)) throw new InvalidOperationException(\"关闭时隐藏到托盘前，必须先启用系统托盘并添加至少一个自定义菜单项；建议添加显示窗口和退出应用入口。\");", generated);
        Assert.Contains("Epl_EnableTray(Convert.ToString(\"MainForm\", CultureInfo.CurrentCulture) ?? string.Empty, \"示例应用\", \"resources/app.ico\");", generated);
        Assert.Contains("Path.Combine(AppContext.BaseDirectory, \"resources/Icons/demo.ico\")", generated);
        Assert.Contains("private static System.Drawing.Icon Epl_CreateTrayIcon(object? iconPath)", generated);
        Assert.Contains("EplApplicationIconPath = Path.GetFullPath", generated);
        Assert.Contains("if (File.Exists(EplApplicationIconPath)) return new System.Drawing.Icon(EplApplicationIconPath);", generated);
        Assert.Contains("Assembly.GetEntryAssembly()?.Location", generated);
        Assert.Contains("System.Drawing.Icon.ExtractAssociatedIcon(applicationExecutablePath)", generated);
        Assert.Contains("!Path.GetFileNameWithoutExtension(executablePath).Equals(\"dotnet\", StringComparison.OrdinalIgnoreCase)", generated);
        Assert.Contains("System.Drawing.Icon.ExtractAssociatedIcon(executablePath)", generated);
        Assert.Contains("return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();", generated);
        Assert.Contains("private static void Epl_SetTrayIcon(object? iconPath)", generated);
        Assert.Contains("case \"information\": case \"info\": case \"信息\"", generated);
        Assert.Contains("Epl_AddTrayMenuItem(\"自定义操作\", () => Epl_托盘操作())", generated);
        Assert.Contains("Epl_AddTrayMenuSeparator();", generated);
        Assert.Contains("Epl_ClearTrayMenu();", generated);
        Assert.DoesNotContain("menu.Items.Add(\"隐藏\"", generated);
        Assert.DoesNotContain("menu.Items.Add(\"关于\"", generated);
        Assert.Contains("Epl_AddTrayMenuItem(object? text, Action action)", generated);
        Assert.Contains("Epl_AddTrayMenuSeparator()", generated);
        Assert.Contains("Epl_ClearTrayMenu()", generated);
        Assert.Contains("Epl_SetStartup(Convert.ToBoolean(false, CultureInfo.CurrentCulture));", generated);
        Assert.Contains("Epl_EnablePerMonitorDpi();", generated);
        Assert.Contains("EplDesktopAutomation.Authorize(names);", generated);
        Assert.Contains("EplDesktopAutomation.Cancel();", generated);
        Assert.Contains("UseLayoutRounding = true, SnapsToDevicePixels = true", generated);
        Assert.Contains("DllImport(\"user32.dll\", EntryPoint = \"SetProcessDpiAwarenessContext\", SetLastError = true)", generated);
        Assert.True(generated.IndexOf("EplForms.Add(\"MainForm\"", StringComparison.Ordinal) <
                    generated.IndexOf("Epl_RememberFormState(Convert.ToString", StringComparison.Ordinal));
    }

    [Fact]
    public void 不同代码页的子程序必须引用后才能互相调用并保留文件映射()
    {
        ProgramNode mainProgram = new Parser(new Lexer("引用 ChildForm; 子程序 打开子窗体() { 初始化子窗体(); 显示窗体(\"ChildForm\"); }").Tokenize()).ParseProgram();
        ProgramNode childProgram = new Parser(new Lexer("子程序 初始化子窗体() { 输出(\"ready\"); }").Tokenize()).ParseProgram();
        var program = new EplStudio.Language.Ast.ProgramNode(
            mainProgram.TopLevel,
            mainProgram.Funcs.Concat(childProgram.Funcs).ToList(),
            1,
            1);
        var sources = new Dictionary<string, string>
        {
            ["打开子窗体"] = "main.e",
            ["初始化子窗体"] = "forms\\ChildForm.e",
        };
        var form = new FormDefinition { Name = "MainForm" };
        var childForm = new FormDefinition { Name = "ChildForm" };

        var imports = new Dictionary<string, string[]>
        {
            ["main.e"] = mainProgram.UsingDirectives!.ToArray(),
            ["forms\\ChildForm.e"] = Array.Empty<string>(),
        };
        var formSourcePaths = new Dictionary<string, string> { ["ChildForm"] = "forms\\ChildForm.e" };
        TranspileResult result = new CSharpTranspiler().Transpile(
            program, new[] { form, childForm }, "MainForm", "main.e", sources,
            sourceImportsByPath: imports, formSourcePaths: formSourcePaths);
        int childMethodLine = Array.FindIndex(result.CSharp.Split('\n'), line =>
            line.Contains("private static dynamic Epl_初始化子窗体", StringComparison.Ordinal));

        Assert.Contains("Epl_初始化子窗体();", result.CSharp);
        Assert.Contains("Epl_ShowForm(\"ChildForm\");", result.CSharp);
        Assert.True(childMethodLine >= 0);
        Assert.Equal("forms\\ChildForm.e", result.SourceFilePathByGeneratedLine[childMethodLine]);
    }

    [Fact]
    public void 窗体_工具箱新增控件均可生成且事件受支持()
    {
        var program = new Parser(new Lexer("子程序 处理() { }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "MultilineTextBox", Name = "多行框", TextChangedHandler = "处理" },
                new() { Type = "PasswordBox", Name = "密码框", Text = "不应生成明文" },
                new() { Type = "ToggleButton", Name = "切换按钮", ClickHandler = "处理" },
                new() { Type = "ListView", Name = "列表视图", SelectionChangedHandler = "处理" },
                new() { Type = "DataGrid", Name = "数据表格", Items = "甲;乙", SelectionChangedHandler = "处理" },
                new() { Type = "TreeView", Name = "树视图", SelectionChangedHandler = "处理" },
                new() { Type = "DatePicker", Name = "日期框", Text = "2026-01-02", SelectionChangedHandler = "处理" },
                new() { Type = "Calendar", Name = "日历", SelectionChangedHandler = "处理" },
                new() { Type = "Image", Name = "图像", Text = "resources/Images/logo.png" },
                new() { Type = "GroupBox", Name = "分组框", Text = "分组标题", Items = "内容一;内容二" },
                new() { Type = "Expander", Name = "折叠面板", Text = "可展开", Items = "说明" },
                new() { Type = "Separator", Name = "分隔线" },
                new() { Type = "RepeatButton", Name = "重复按钮", ClickHandler = "处理" },
                new() { Type = "TextBlock", Name = "文本块", Text = "文本" },
                new() { Type = "RichTextBox", Name = "富文本框", Text = "富文本", TextChangedHandler = "处理" },
                new() { Type = "TabControl", Name = "选项卡", Items = "首页;设置", SelectedIndex = 1, SelectionChangedHandler = "处理" },
                new() { Type = "ScrollBar", Name = "滚动条" },
                new() { Type = "Grid", Name = "网格布局", Items = "网格内容" },
                new() { Type = "StackPanel", Name = "堆叠布局", Items = "堆叠内容", LayoutOrientation = "Horizontal" },
                new() { Type = "DockPanel", Name = "停靠布局", Items = "停靠内容" },
                new() { Type = "WrapPanel", Name = "换行布局", Items = "换行内容", LayoutOrientation = "Horizontal" },
                new() { Type = "UniformGrid", Name = "均匀网格", Items = "网格内容", UniformGridRows = 3, UniformGridColumns = 4 },
                new() { Type = "Canvas", Name = "画布", Items = "画布内容" },
                new() { Type = "Viewbox", Name = "缩放框", Items = "缩放内容" },
                new() { Type = "ScrollViewer", Name = "滚动视图", Items = "滚动内容" },
                new() { Type = "Border", Name = "边框", Items = "边框内容" },
                new() { Type = "Frame", Name = "框架", Items = "框架内容" },
                new() { Type = "Menu", Name = "菜单", Items = "文件;编辑" },
                new() { Type = "ToolBar", Name = "工具栏", Items = "保存;撤销" },
                new() { Type = "StatusBar", Name = "状态栏", Items = "就绪" },
                new() { Type = "Rectangle", Name = "矩形" },
                new() { Type = "Ellipse", Name = "椭圆" },
                new() { Type = "Line", Name = "直线", Text = "0,0;100,50" },
                new() { Type = "Polyline", Name = "折线", Text = "0,0;50,50;100,0" },
                new() { Type = "Polygon", Name = "多边形", Text = "0,0;50,100;100,0" },
                new() { Type = "Path", Name = "路径", Text = "M 0,0 L 50,50" },
                new() { Type = "MediaElement", Name = "媒体" },
                new() { Type = "InkCanvas", Name = "墨迹画布" },
                new() { Type = "StackPanel", Name = "嵌套容器", Items = "容器内容" },
                new() { Type = "Button", Name = "容器按钮", Text = "嵌套按钮", ParentName = "嵌套容器", GroupName = "组1", BindingSource = "多行框", BindingProperty = "Text", CustomEventName = "GotFocus", CustomEventHandler = "处理", X = 8, Y = 8 },
                new() { Type = "Button", Name = "选项卡按钮", Text = "页内按钮", ParentName = "选项卡", X = 12, Y = 16 },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("AcceptsReturn = true", generated);
        Assert.Contains("new PasswordBox {}", generated);
        Assert.Contains("Epl_MountNestedControl", generated);
        Assert.Contains($"new TabItem {{ Header = \"首页\", Content = new Canvas(), Foreground = (Brush)new BrushConverter().ConvertFromString(\"{DesignerDefaults.FormForeground}\")! }}", generated);
        Assert.DoesNotContain("首页 内容", generated, StringComparison.Ordinal);
        Assert.Contains("case TabControl tabs when parentTabIndex >= 0 && parentTabIndex < tabs.Items.Count && tabs.Items[parentTabIndex] is TabItem { Content: Canvas tabCanvas }:", generated);
        Assert.Contains("EplStudioContainerPlaceholder", generated);
        Assert.Contains("嵌套容器", generated);
        Assert.Contains("容器按钮", generated);
        Assert.Contains("选项卡按钮", generated);
        Assert.Contains("Epl_BindControl(\"容器按钮\", \"多行框\", \"Text\", \"OneWay\")", generated);
        Assert.Contains(".GotFocus += (_, _) => Epl_处理();", generated);
        Assert.DoesNotContain("不应生成明文", generated);
        Assert.Contains("new System.Windows.Controls.Primitives.ToggleButton", generated);
        Assert.Contains("new DataGridTextColumn", generated);
        Assert.Contains("eplControl4.SelectionChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("eplControl5.SelectedItemChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("eplControl6.SelectedDateChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("eplControl7.SelectedDatesChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("Epl_LoadImage(\"resources/Images/logo.png\")", generated);
        Assert.Contains("分组标题", generated);
        Assert.Contains("说明", generated);
        Assert.Contains("new Separator", generated);
        Assert.Contains("using System.Windows.Documents;", generated);
        Assert.Contains("using System.Windows.Navigation;", generated);
        Assert.Contains("eplControl12.Click += (_, _) => Epl_处理();", generated);
        Assert.Contains("eplControl14.TextChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("eplControl15.SelectionChanged += (_, _) => Epl_处理();", generated);
        Assert.Contains("new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 4", generated);
        Assert.Contains("new StackPanel { Orientation = Orientation.Horizontal", generated);
        Assert.Contains("new WrapPanel { Orientation = Orientation.Horizontal", generated);
        Assert.Contains("NavigationUIVisibility.Hidden", generated);
        Assert.Contains("new System.Windows.Shapes.Polyline", generated);
        Assert.Contains("Geometry.Parse(\"M 0,0 L 50,50\")", generated);
        Assert.Contains("new MediaElement", generated);
        Assert.Contains("new InkCanvas", generated);
    }

    [Fact]
    public void 窗体_选项卡有嵌套控件时必须有有效选中页()
    {
        var program = new Parser(new Lexer("子程序 处理() { }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "TabControl", Name = "选项卡", Items = "主页", SelectedIndex = -1 },
                new() { Type = "Button", Name = "页内按钮", ParentName = "选项卡", ParentTabIndex = 0 },
            },
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));
        Assert.Contains("没有选中的页面", error.Message);
    }

    [Fact]
    public void 窗体_事件处理器必须存在且无参数()
    {
        var program = new Parser(new Lexer("子程序 点击(x) { 输出(x); }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Button", Name = "按钮", ClickHandler = "点击" },
            },
        };

        var error = Assert.Throws<InvalidOperationException>(() => new CSharpTranspiler().Transpile(program, form));
        Assert.Contains("不能声明参数", error.Message);
    }

    [Fact]
    public void 游戏输入_转译按键查询与画布控件定位()
    {
        ProgramNode program = new Parser(new Lexer(
            "子程序 更新() { 如果 (按键是否按下(\"Left\")) { 设置控件位置(\"玩家\", 24, 48); } }").Tokenize()).ParseProgram();
        var form = new FormDefinition
        {
            Controls = new List<DesignerControlDefinition>
            {
                new() { Type = "Canvas", Name = "游戏画布" },
                new() { Type = "Ellipse", Name = "玩家", ParentName = "游戏画布" },
            },
        };

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Keyboard.IsKeyDown(Epl_ParseKey(\"Left\"))", generated);
        Assert.Contains("Epl_SetControlPosition(Convert.ToString(\"玩家\", CultureInfo.CurrentCulture) ?? string.Empty, 24, 48)", generated);
        Assert.Contains("Canvas.SetLeft(control, x); Canvas.SetTop(control, y);", generated);
        Assert.Contains("control.Parent is not Canvas", generated);
        Assert.Contains("未知键盘按键", generated);
    }
}
