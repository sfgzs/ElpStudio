using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class NuGetPackageSampleTests
{
    [Fact]
    public void NuGetSample_DeclaresPackageAndUsesItsSerializationAndDynamicJsonApis()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "NuGetPackageDemo");
        EplProject project = JsonSerializer.Deserialize<EplProject>(
            File.ReadAllText(Path.Combine(sampleDirectory, "project.json")))!;
        string source = File.ReadAllText(Path.Combine(sampleDirectory, project.EntryFile));

        Assert.Equal("csharp", project.Language);
        Assert.Equal("console", project.OutputType);
        Assert.Equal("1.0.4", project.Version);
        Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", source, StringComparison.Ordinal);
        var package = Assert.Single(project.NuGetPackages);
        Assert.Equal("Newtonsoft.Json", package.Id);
        Assert.Equal("13.0.3", package.Version);
        Assert.Contains("System.Text.Json.JsonSerializer.Serialize", source, StringComparison.Ordinal);
        Assert.Contains("System.Text.Json.JsonSerializer.Deserialize<Student>", source, StringComparison.Ordinal);
        Assert.Contains("JsonConvert.SerializeObject", source, StringComparison.Ordinal);
        Assert.Contains("JsonConvert.DeserializeObject<Student>", source, StringComparison.Ordinal);
        Assert.Contains("JObject.Parse", source, StringComparison.Ordinal);
        Assert.Contains("SequenceEqual", source, StringComparison.Ordinal);
        Assert.Contains("JsonReaderException", source, StringComparison.Ordinal);
        Assert.Contains("序列化字段往返校验失败", source, StringComparison.Ordinal);
    }

    [Fact]
    public void EplNuGetSample_DeclaresPackageAndTranspilesFullyQualifiedGenericMethodCalls()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "EplNuGetPackageDemo");
        EplProject project = JsonSerializer.Deserialize<EplProject>(
            File.ReadAllText(Path.Combine(sampleDirectory, "project.json")))!;
        string source = File.ReadAllText(Path.Combine(sampleDirectory, project.EntryFile));
        var package = Assert.Single(project.NuGetPackages);
        string generated = new CSharpTranspiler()
            .Transpile(new Parser(new Lexer(source).Tokenize()).ParseProgram()).CSharp;

        Assert.Equal("epl", project.Language);
        Assert.Equal("1.0.1", project.Version);
        Assert.Equal("Newtonsoft.Json", package.Id);
        Assert.Equal("13.0.3", package.Version);
        Assert.Contains("global::Newtonsoft.Json.JsonConvert.SerializeObject", generated, StringComparison.Ordinal);
        Assert.Contains("global::Newtonsoft.Json.JsonConvert.DeserializeObject<string>", generated, StringComparison.Ordinal);
        Assert.Contains("global::Newtonsoft.Json.Linq.JToken.DeepEquals", generated, StringComparison.Ordinal);
        Assert.Contains("global::Newtonsoft.Json.Linq.JToken.Parse", generated, StringComparison.Ordinal);
        Assert.Contains("global::Newtonsoft.Json.JsonConvert.SerializeObject(还原文本)", generated, StringComparison.Ordinal);
    }
}
