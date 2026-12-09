using System.Text;
using System.Xml;
using System.Xml.Linq;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class MsBuildPackageReferenceEditorTests
{
    [Fact]
    public void UpdatePackages_UpdatesAddsAndRemovesReferencesAndPreservesProjectStructure()
    {
        const string projectXml = "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
            "  <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>\r\n" +
            "  <ItemGroup>\r\n" +
            "    <PackageReference Include=\"Old.Package\" Version=\"1.0.0\" />\r\n" +
            "    <PackageReference Include=\"Child.Version\"><Version>2.0.0</Version></PackageReference>\r\n" +
            "    <Reference Include=\"Preserved.Reference\" />\r\n" +
            "  </ItemGroup>\r\n</Project>";
        MsBuildPackageReferenceEditor editor = MsBuildPackageReferenceEditor.Parse(projectXml);

        bool changed = editor.UpdatePackages(new[]
        {
            new NuGetPackageReference("Child.Version", "2.1.0"),
            new NuGetPackageReference("New.Package", "3.0.0"),
        });

        string updatedXml = Serialize(editor);
        XDocument updated = XDocument.Parse(updatedXml);
        XElement root = updated.Root!;
        XElement[] packageItems = root.Descendants().Where(element => element.Name.LocalName == "PackageReference").ToArray();
        Assert.True(changed);
        Assert.Equal(new[] { "Child.Version", "New.Package" },
            packageItems.Select(item => item.Attribute("Include")?.Value).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal("2.1.0", packageItems.Single(item => item.Attribute("Include")?.Value == "Child.Version")
            .Elements().Single(element => element.Name.LocalName == "Version").Value);
        Assert.Equal("3.0.0", packageItems.Single(item => item.Attribute("Include")?.Value == "New.Package").Attribute("Version")?.Value);
        Assert.Contains("<Reference Include=\"Preserved.Reference\" />", updatedXml, StringComparison.Ordinal);
        Assert.Contains("\r\n", updatedXml, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseAndUpdate_HandlesDefaultNamespaceAndExistingAttributeVersion()
    {
        const string projectXml = "<Project xmlns=\"urn:msbuild\">\n" +
            "  <ItemGroup><PackageReference Include=\"Example\" Version=\"1.0.0\" /></ItemGroup>\n" +
            "</Project>";
        MsBuildPackageReferenceEditor editor = MsBuildPackageReferenceEditor.Parse(projectXml);

        Assert.Equal("1.0.0", Assert.Single(editor.Packages).Version);
        Assert.True(editor.UpdatePackages(new[] { new NuGetPackageReference("Example", "1.1.0") }));

        XDocument updated = XDocument.Parse(Serialize(editor));
        Assert.Equal("urn:msbuild", updated.Root!.Name.NamespaceName);
        Assert.Equal("1.1.0", updated.Descendants().Single(element => element.Name.LocalName == "PackageReference")
            .Attribute("Version")?.Value);
    }

    [Fact]
    public void UpdatePackages_ReturnsFalseWhenPackageSetIsUnchanged()
    {
        MsBuildPackageReferenceEditor editor = MsBuildPackageReferenceEditor.Parse(
            "<Project><ItemGroup><PackageReference Include=\"Example\" Version=\"1.0.0\" /></ItemGroup></Project>");

        Assert.False(editor.UpdatePackages(new[] { new NuGetPackageReference("Example", "1.0.0") }));
    }

    [Theory]
    [InlineData("<Project><Import Project=\"extra.props\" /></Project>")]
    [InlineData("<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></Project>")]
    [InlineData("<Project><ItemGroup Condition=\"'$(Configuration)' == 'Debug'\"><PackageReference Include=\"Example\" Version=\"1.0.0\" /></ItemGroup></Project>")]
    [InlineData("<Project><ItemGroup><PackageReference Include=\"Example\" Version=\"$(PackageVersion)\" /></ItemGroup></Project>")]
    [InlineData("<Project><ItemGroup><PackageReference Update=\"Example\" Version=\"1.0.0\" /></ItemGroup></Project>")]
    [InlineData("<Project><ItemGroup><PackageReference Include=\"Example\" /></ItemGroup></Project>")]
    [InlineData("<Project><ItemGroup><PackageReference Include=\"Example\" Version=\"1.0.0\" /><PackageReference Include=\"example\" Version=\"2.0.0\" /></ItemGroup></Project>")]
    public void Parse_RejectsConfigurationsThatCannotBeSafelyEdited(string projectXml)
    {
        Assert.Throws<InvalidDataException>(() => MsBuildPackageReferenceEditor.Parse(projectXml));
    }

    [Fact]
    public void UpdatePackages_RejectsInvalidOrDuplicatePackageEntries()
    {
        MsBuildPackageReferenceEditor editor = MsBuildPackageReferenceEditor.Parse("<Project />");

        Assert.Throws<ArgumentException>(() => editor.UpdatePackages(new[] { new NuGetPackageReference("Bad Id", "1.0.0") }));
        Assert.Throws<ArgumentException>(() => editor.UpdatePackages(new[]
        {
            new NuGetPackageReference("Example", "1.0.0"),
            new NuGetPackageReference("example", "2.0.0"),
        }));
    }

    private static string Serialize(MsBuildPackageReferenceEditor editor)
    {
        using var stream = new MemoryStream();
        using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = false,
            NewLineHandling = NewLineHandling.None,
            OmitXmlDeclaration = true,
        }))
            editor.Save(writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
