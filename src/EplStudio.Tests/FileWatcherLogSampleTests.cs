using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class FileWatcherLogSampleTests
{
    [Fact]
    public void FileWatcherSampleUsesAnIsolatedWorkspaceAndTranspilesItsLifecycleHandlers()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "FileWatcherLogDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        DesignerControlDefinition watcher = Assert.Single(form.Controls, control => control.Type == "FileWatcher");
        Assert.Equal("FileWatcherLabWorkspace\\Inbox", watcher.DirectoryPath);
        Assert.Equal("*.log", watcher.WatcherFilter);
        Assert.False(watcher.IncludeSubdirectories);
        Assert.Equal("文件变化", watcher.ChangedHandler);
        Assert.Contains(form.Controls, control => control.Type == "FileManager" && control.FileManagerRootDirectory == "FileWatcherLabWorkspace");

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("new FileWatcherComponent", generated);
        Assert.Contains("Epl_GetFileWatcher(\"日志监视器\").Start();", generated);
        Assert.Contains("Epl_GetFileWatcher(\"日志监视器\").Stop();", generated);
        Assert.Contains("eplFileWatcher", generated);
        Assert.Contains("LastPath", generated);
        Assert.Contains("LastChangeType", generated);
        Assert.Contains(".WriteText(Convert.ToString(", generated);
        Assert.Contains("machine.log", generated);
        Assert.Contains("安全范围：仅使用程序目录下", File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")));
    }
}
