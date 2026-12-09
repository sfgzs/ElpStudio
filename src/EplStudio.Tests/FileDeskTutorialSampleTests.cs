using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class FileDeskTutorialSampleTests
{
    [Fact]
    public void SampleLoadsAndTranspilesSafeSandboxedFileOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "FileDeskTutorial");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("FileDeskData", Assert.Single(form.Controls, control => control.Type == "FileManager").FileManagerRootDirectory);
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "批量归档复制");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "预览扩展名分类");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "执行扩展名分类");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "搜索CSV内容");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "检测重复文件");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "创建可恢复备份");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "校验并恢复可恢复备份");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new FileManagerComponent", generated);
        Assert.Contains(".ListFiles(", generated);
        Assert.Contains(".SearchTextFiles(", generated);
        Assert.Contains(".FindDuplicateFiles(", generated);
        Assert.Contains(".GetTotalDiskSpace(", generated);
        Assert.Contains(".GetAvailableFreeSpace(", generated);
        Assert.Contains(".CopyFilesBatch(", generated);
        Assert.Contains(".MoveFilesBatch(", generated);
        Assert.Contains(".PreviewFilesByExtension(", generated);
        Assert.Contains(".CopyFilesByExtension(", generated);
        Assert.Contains("archive-manifest.csv", generated);
        Assert.Contains("move-manifest.csv", generated);
        Assert.Contains(".ReadCsv(", generated);
        Assert.Contains(".WriteCsv(", generated);
        Assert.Contains(".ReadIniValue(", generated);
        Assert.Contains(".WriteIniValue(", generated);
        Assert.Contains(".ReadJsonValue(", generated);
        Assert.Contains(".WriteJsonValue(", generated);
        Assert.Contains(".ReadXmlElementValue(", generated);
        Assert.Contains(".WriteXmlElementValue(", generated);
        Assert.Contains(".AppendText(", generated);
        Assert.Contains(".CreateZipFromDirectory(", generated);
        Assert.Contains(".ExtractZip(", generated);
        Assert.Contains(".CreateVerifiedBackup(", generated);
        Assert.Contains(".VerifyFileBackup(", generated);
        Assert.Contains(".RestoreFileBackup(", generated);
        Assert.Contains("backup-verification.csv", generated);
        Assert.Contains("backup-restore-manifest.csv", generated);
        Assert.Contains("冲突", generated);
        Assert.Contains("FileDeskData", generated);
        Assert.DoesNotContain(".DeleteFile(", generated);
        Assert.DoesNotContain(".MoveFile(", generated);
    }
}
