using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class FtpClientSampleTests
{
    [Fact]
    public void FtpSample_ParsesAndTranspilesUserInitiatedOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "FtpClientDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("window", manifest.RootElement.GetProperty("OutputType").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("初始化", form.LoadedHandler);
        Assert.Contains(form.Controls, control => control.Type == "PasswordBox" && control.Name == "密码");
        Assert.Contains(form.Controls, control => control.Type == "CheckBox" && control.Name == "启用FTPS" && control.IsChecked);

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("FtpFunctions.ListDirectory", generated);
        Assert.Contains("FtpFunctions.DownloadFile", generated);
        Assert.Contains("FtpFunctions.ResumeDownloadFile", generated);
        Assert.Contains("FtpFunctions.UploadFile", generated);
        Assert.Contains("FtpFunctions.ResumeUploadFile", generated);
        Assert.Contains("FtpFunctions.DeleteFile", generated);
        Assert.Contains("FtpFunctions.CreateDirectory", generated);
        Assert.DoesNotContain("选项1", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("选项2", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("选项3", generated, StringComparison.Ordinal);
        Assert.Contains("passwordBox => passwordBox.Password", generated);
        Assert.Contains("FTPS", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
        Assert.Contains("FTP断点续传下载", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
        Assert.Contains("FTP断点续传上传", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }

    [Fact]
    public void FtpRuntime_RejectsInvalidConfigurationBeforeConnecting()
    {
        Assert.Throws<ArgumentException>(() => FtpFunctions.ListDirectory("host\r\nUSER attacker", 21, "user", "secret"));
        Assert.Throws<ArgumentOutOfRangeException>(() => FtpFunctions.ListDirectory("localhost", 0, "user", "secret"));
        Assert.Throws<ArgumentException>(() => FtpFunctions.ListDirectory("localhost", 21, "user", "secret", "/safe\r\nDELE /important"));
        Assert.Throws<ArgumentException>(() => FtpFunctions.ListDirectory("localhost", 21, "", "secret"));
        Assert.Throws<ArgumentOutOfRangeException>(() => FtpFunctions.ResumeDownloadFile("localhost", 0, "user", "secret", "/file", "file"));
        Assert.Throws<ArgumentOutOfRangeException>(() => FtpFunctions.ResumeUploadFile("localhost", 0, "user", "secret", "missing-file", "/file"));
    }
}
