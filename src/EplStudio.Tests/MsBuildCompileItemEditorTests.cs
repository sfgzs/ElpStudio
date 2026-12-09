using System.Text;
using System.Xml;
using System.Xml.Linq;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class MsBuildCompileItemEditorTests
{
    [Fact]
    public void EnsureFilesIncluded_AddsCSharpFilesWhenDefaultCompileItemsAreDisabled()
    {
        string projectDirectory = Path.Combine(Path.GetTempPath(), "epl-msbuild-compile", Guid.NewGuid().ToString("N"));
        const string projectXml = "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
            "  <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>\r\n" +
            "  <ItemGroup><Compile Include=\"Existing.cs\" /></ItemGroup>\r\n</Project>";
        var editor = MsBuildCompileItemEditor.Parse(projectXml, projectDirectory);
        string newSource = Path.Combine(projectDirectory, "Models", "NewModel.cs");
        string codeBehind = Path.Combine(projectDirectory, "Views", "NewWindow.xaml.cs");

        bool changed = editor.EnsureFilesIncluded(new[] { newSource, codeBehind, Path.Combine(projectDirectory, "Views", "NewWindow.xaml") });

        string updatedXml = Serialize(editor);
        XElement[] includes = XDocument.Parse(updatedXml).Descendants()
            .Where(element => element.Name.LocalName == "Compile")
            .ToArray();
        Assert.True(changed);
        Assert.Equal(3, includes.Length);
        Assert.Contains(includes, item => item.Attribute("Include")?.Value == Path.Combine("Models", "NewModel.cs"));
        Assert.Contains(includes, item => item.Attribute("Include")?.Value == Path.Combine("Views", "NewWindow.xaml.cs"));
        Assert.Contains("\r\n", updatedXml, StringComparison.Ordinal);
        Assert.False(editor.EnsureFilesIncluded(new[] { newSource, codeBehind }));
    }

    [Fact]
    public void EnsureFilesIncluded_LeavesSdkDefaultCompileItemsUnchanged()
    {
        var editor = MsBuildCompileItemEditor.Parse("<Project Sdk=\"Microsoft.NET.Sdk\" />", Path.GetTempPath());

        Assert.False(editor.EnsureFilesIncluded(new[] { Path.Combine(Path.GetTempPath(), "NewSource.cs") }));
    }

    [Theory]
    [InlineData("<Project><PropertyGroup><EnableDefaultCompileItems>$(UseDefaultCompileItems)</EnableDefaultCompileItems></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup Condition=\"'$(Configuration)' == 'Debug'\"><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include=\"**/*.cs\" /></ItemGroup></Project>")]
    [InlineData("<Project><PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Remove=\"Old.cs\" /></ItemGroup></Project>")]
    public void EnsureFilesIncluded_RejectsCompileRulesThatCannotBeSafelyEvaluated(string projectXml)
    {
        var editor = MsBuildCompileItemEditor.Parse(projectXml, Path.GetTempPath());

        Assert.Throws<InvalidDataException>(() => editor.EnsureFilesIncluded(new[] { Path.Combine(Path.GetTempPath(), "NewSource.cs") }));
    }

    private static string Serialize(MsBuildCompileItemEditor editor)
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
