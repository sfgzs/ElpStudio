using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class ImageViewerLabSampleTests
{
    [Fact]
    public void SampleLoadsThreeImageStretchModesAndLocalFilePickerFlow()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ImageViewerLab");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("本地图片浏览与缩放实训 · Image Stretch 对比", form.Title);
        Assert.Contains(form.Controls, control => control.Name == "选择图片按钮" && control.ClickHandler == "选择图片");
        Assert.Contains(form.Controls, control => control.Name == "图片路径" && control.Type == "TextBox");

        DesignerControlDefinition[] previews = form.Controls.Where(control => control.Type == "Image").ToArray();
        Assert.Equal(new[] { "None", "Uniform", "UniformToFill" }, previews.Select(control => control.ImageStretch));
        Assert.All(previews, preview => Assert.Equal("Border", Assert.Single(form.Controls, control => control.Name == preview.ParentName).Type));

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("Epl_OpenFileDialog(Convert.ToString(\"图像文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*\"", generated);
        Assert.Contains("Epl_SetControlText(\"图片路径\",", generated);
        Assert.Contains("case Image image: image.Source = Epl_LoadImage(text); break;", generated);
        Assert.Contains("Epl_SetControlText(\"原始尺寸预览\"", generated);
        Assert.Contains("Epl_SetControlText(\"完整预览\"", generated);
        Assert.Contains("Epl_SetControlText(\"填充预览\"", generated);
        Assert.Contains("图片加载失败：", generated);
    }
}
