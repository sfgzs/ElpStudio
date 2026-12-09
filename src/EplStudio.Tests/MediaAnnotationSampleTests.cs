using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class MediaAnnotationSampleTests
{
    [Fact]
    public void MediaAnnotationSampleTranspilesMediaInkAndRichTextOperations()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "MediaAnnotationDemo");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("MainForm", manifest.RootElement.GetProperty("MainFormName").GetString());
        Assert.Equal("1.0.1", manifest.RootElement.GetProperty("Version").GetString());
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Contains(form.Controls, control => control.Type == "MediaElement");
        Assert.Contains(form.Controls, control => control.Type == "InkCanvas");
        Assert.Contains(form.Controls, control => control.Type == "RichTextBox");
        Assert.Contains(form.Controls, control => control.Name == "选择文件按钮" && control.ClickHandler == "选择媒体文件");
        Assert.Contains(form.Controls, control => control.Name == "媒体路径" && control.Type == "TextBox");

        string staleCopyRoot = Path.Combine(Path.GetTempPath(), "EplStudio-MediaSampleTests", Guid.NewGuid().ToString("N"));
        string staleCopy = Path.Combine(staleCopyRoot, "MediaAnnotationDemo");
        Directory.CreateDirectory(staleCopy);
        File.WriteAllText(Path.Combine(staleCopy, "project.json"), "{\"Name\":\"旧版\",\"Version\":\"1.0.0\",\"EntryFile\":\"main.e\",\"MainFormName\":\"MainForm\"}");
        try
        {
            string updatedCopy = LearningSampleStore.GetWritableSamplePath(
                Path.Combine(AppContext.BaseDirectory, "Samples"), staleCopyRoot, "MediaAnnotationDemo");
            Assert.Equal(Path.Combine(staleCopyRoot, "MediaAnnotationDemo-v1.0.1"), updatedCopy);
            Assert.Contains("选择文件按钮", File.ReadAllText(Path.Combine(updatedCopy, "forms", "MainForm.json")));
        }
        finally
        {
            if (Directory.Exists(staleCopyRoot)) Directory.Delete(staleCopyRoot, recursive: true);
        }

        ProgramNode program = new Parser(new Lexer(
            File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"))).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_OpenFileDialog(Convert.ToString(\"媒体文件|*.mp4;*.wmv;*.avi;*.mov;*.m4v;*.mp3;*.wav;*.wma;*.m4a", generated);
        Assert.Contains("选择本地音频或视频", generated);
        Assert.Contains("Epl_SetControlText(\"媒体路径\",", generated);
        Assert.Contains("Epl_SetMediaSource(\"媒体播放器\"", generated);
        Assert.Contains("Epl_GetMediaElement(\"媒体播放器\").Play()", generated);
        Assert.Contains("Epl_GetMediaElement(\"媒体播放器\").Pause()", generated);
        Assert.Contains("Epl_GetMediaElement(\"媒体播放器\").Stop()", generated);
        Assert.Contains("Epl_GetInkCanvas(\"标注画布\").Strokes.Clear()", generated);
        Assert.Contains("new System.Windows.Documents.TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd).Text", generated);
        Assert.Contains("case RichTextBox richTextBox", generated);
    }
}
