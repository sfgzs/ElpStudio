using EplStudio.Language.Compiler;

namespace EplStudio.App;

/// <summary>工程模型（project.json）。</summary>
public sealed class EplProject
{
    public int SchemaVersion { get; set; } = ProjectManifestStore.CurrentSchemaVersion;
    public string Name { get; set; } = "未命名工程";
    public string Version { get; set; } = "1.0.0";
    public string OutputType { get; set; } = "window";
    public string Platform { get; set; } = "x64";
    public string TargetFramework { get; set; } = "net8.0";
    public string Language { get; set; } = "epl";
    public string EntryFile { get; set; } = "main.e";
    public List<string> FormNames { get; set; } = new() { "MainForm" };
    public string MainFormName { get; set; } = "MainForm";
    public List<string> AssemblyReferences { get; set; } = new();
    public List<NuGetPackageReference> NuGetPackages { get; set; } = new();
}
