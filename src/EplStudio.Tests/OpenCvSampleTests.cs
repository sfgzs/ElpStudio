using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using System.Text.Json;
using Xunit;

namespace EplStudio.Tests;

public sealed class OpenCvSampleTests
{
    [Fact]
    public void SampleSplitsInspectionDatasetAndCameraIntoNavigableWorkspacesWithBottomStatusBars()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "OpenCvImageProcessing");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("1.3.0", project.Version);
        Assert.Equal(new[] { "MainForm", "InspectionForm", "DatasetForm", "CameraForm" }, project.FormNames);
        var forms = project.FormNames.Select(name => JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", name + ".json")))!).ToList();
        Assert.All(forms, form => Assert.Contains(form.Controls, control => control.Type == "StatusBar"));
        Assert.All(forms, form => Assert.Equal("NoResize", form.ResizeMode));
        Assert.All(forms, form => Assert.False(form.Resizable));
        Assert.All(forms, form => Assert.InRange(form.Width, 700, 1200));
        Assert.All(forms, form => Assert.InRange(form.Height, 500, 900));
        Assert.Contains(forms.Single(form => form.Name == "MainForm").Controls, control => control.ClickHandler == "打开检测工作区");
        Assert.Contains(forms.Single(form => form.Name == "MainForm").Controls, control => control.ClickHandler == "打开数据标注工作区");
        Assert.Contains(forms.Single(form => form.Name == "MainForm").Controls, control => control.ClickHandler == "打开相机工作区");
        Assert.Contains(forms.Single(form => form.Name == "InspectionForm").Controls, control => control.Type == "OpenCV" && control.Name == "OpenCVInspect");
        Assert.Contains(forms.Single(form => form.Name == "DatasetForm").Controls, control => control.Type == "OpenCV" && control.Name == "OpenCVDataset");
        Assert.Contains(forms.Single(form => form.Name == "CameraForm").Controls, control => control.Type == "CameraCapture" && control.Name == "CameraSource");

        var sourcePaths = new[] { Path.Combine(sampleDirectory, "main.e") }
            .Concat(project.FormNames.Select(name => Path.Combine(sampleDirectory, "forms", name + ".e")))
            .ToArray();
        foreach (FormDefinition form in forms)
        {
            string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", form.Name + ".e"));
            foreach (var control in form.Controls.Where(control => control.Type == "Button" && !string.IsNullOrWhiteSpace(control.ClickHandler)))
                Assert.Contains($"子程序 {control.ClickHandler}()", formSource, StringComparison.Ordinal);
        }
        var parsed = sourcePaths.Select(path => (Path: path, Program: new Parser(new Lexer(File.ReadAllText(path)).Tokenize()).ParseProgram())).ToArray();
        ProgramNode program = new(parsed.SelectMany(item => item.Program.TopLevel).ToList(),
            parsed.SelectMany(item => item.Program.Funcs).ToList(), 1, 1);
        var functionSources = parsed.SelectMany(item => item.Program.Funcs.Select(function => (function.Name, item.Path)))
            .ToDictionary(item => item.Name, item => item.Path, StringComparer.Ordinal);
        var imports = parsed.ToDictionary(item => item.Path,
            item => item.Program.UsingDirectives?.ToArray() ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var formSources = forms.ToDictionary(form => form.Name,
            form => sourcePaths.Single(path => Path.GetFileNameWithoutExtension(path).Equals(form.Name, StringComparison.OrdinalIgnoreCase)),
            StringComparer.OrdinalIgnoreCase);
        string generated = new CSharpTranspiler().Transpile(program, forms, project.MainFormName, sourcePaths[0],
            functionSources, sourceImportsByPath: imports, formSourcePaths: formSources).CSharp;

        Assert.Contains("Epl_ShowForm(\"InspectionForm\")", generated);
        Assert.Contains("Epl_ShowForm(\"DatasetForm\")", generated);
        Assert.Contains("Epl_ShowForm(\"CameraForm\")", generated);
        Assert.Contains("Epl_GetCameraCapture(\"CameraSource\").StartSimulation", generated);
        Assert.Contains("Epl_GetOpenCv(\"InspectionForm.OpenCVInspect\").Load", generated);
        Assert.Contains("Epl_GetOpenCv(\"InspectionForm.OpenCVInspect\").SavePreview", generated);
        Assert.Contains("Epl_GetOpenCv(\"OpenCVDataset\").SaveTrainingSample", generated);
        Assert.Contains("Epl_CreateForm", generated);
        Assert.All(project.FormNames, name => Assert.True(File.Exists(Path.Combine(sampleDirectory, "forms", name + ".e"))));
    }

    [Fact]
    public void ReopensOlderInstalledVisionSampleAsVersionedCopy()
    {
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(Path.GetTempPath(), "EplStudio-OpenCvSampleUpgrade", Guid.NewGuid().ToString("N"));
        string oldSample = Path.Combine(userSamples, "OpenCvImageProcessing");
        Directory.CreateDirectory(oldSample);
        File.WriteAllText(Path.Combine(oldSample, "project.json"), "{\"Name\":\"Old vision sample\",\"Version\":\"1.0.0\",\"EntryFile\":\"main.e\"}");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "keep existing notes");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "OpenCvImageProcessing");

            Assert.Equal(Path.Combine(userSamples, "OpenCvImageProcessing-v1.3.0"), openedPath);
            Assert.Equal("keep existing notes", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            Assert.True(File.Exists(Path.Combine(openedPath, "vision-ai", "vision_dataset.py")));
        }
        finally
        {
            if (Directory.Exists(userSamples)) Directory.Delete(userSamples, recursive: true);
        }
    }
}
