using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class MailClientSampleTests
{
    [Fact]
    public void MailSample_ParsesAndTranspilesUserInitiatedOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "MailClientDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("初始化", form.LoadedHandler);
        Assert.Contains(form.Controls, control => control.Type == "PasswordBox" && control.Name == "密码");
        Assert.Contains(form.Controls, control => control.Name == "发送邮件按钮" && control.ClickHandler == "发送邮件");
        Assert.Contains(form.Controls, control => control.Name == "收取邮件按钮" && control.ClickHandler == "读取收件箱");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("MailFunctions.SendSmtpEmail", generated);
        Assert.Contains("MailFunctions.ReadPop3Inbox", generated);
        Assert.Contains("passwordBox => passwordBox.Password", generated);
        Assert.Contains("StartTls", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
        Assert.Contains("本地邮件服务器", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }

    [Fact]
    public void MailRuntime_RejectsInvalidConfigurationBeforeConnecting()
    {
        Assert.Throws<ArgumentException>(() => MailFunctions.SendSmtpEmail("localhost", 25, "user", "secret", "sender@example.com", "recipient@example.com", "subject", "body", "invalid"));
        Assert.Throws<ArgumentOutOfRangeException>(() => MailFunctions.SendSmtpEmail("localhost", 0, "user", "secret", "sender@example.com", "recipient@example.com", "subject", "body"));
        Assert.Throws<ArgumentException>(() => MailFunctions.ReadPop3Inbox("localhost", 995, "user", "secret", 1, "invalid"));
        Assert.Throws<ArgumentOutOfRangeException>(() => MailFunctions.ReadPop3Inbox("localhost", 995, "user", "secret", 51));
    }
}
