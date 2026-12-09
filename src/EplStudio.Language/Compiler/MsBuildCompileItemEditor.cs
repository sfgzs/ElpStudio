using System.Xml.Linq;

namespace EplStudio.Language.Compiler;

public sealed class MsBuildCompileItemEditor
{
    private readonly XDocument _document;
    private readonly XElement _root;
    private readonly string _projectDirectory;
    private readonly string _newline;

    private MsBuildCompileItemEditor(XDocument document, XElement root, string projectDirectory, string newline)
    {
        _document = document;
        _root = root;
        _projectDirectory = Path.GetFullPath(projectDirectory);
        _newline = newline;
    }

    public static MsBuildCompileItemEditor Parse(string projectXml, string projectDirectory)
    {
        ArgumentNullException.ThrowIfNull(projectXml);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        string newline = projectXml.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" :
            projectXml.Contains('\r') ? "\r" : "\n";
        XDocument document = XDocument.Parse(projectXml, LoadOptions.PreserveWhitespace);
        XElement root = document.Root ?? throw new InvalidDataException("C# 项目文件缺少根 Project 元素。");
        return new MsBuildCompileItemEditor(document, root, projectDirectory, newline);
    }

    public bool EnsureFilesIncluded(IEnumerable<string> sourceFiles)
    {
        ArgumentNullException.ThrowIfNull(sourceFiles);
        string[] files = sourceFiles.Where(file => Path.GetExtension(file).Equals(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) return false;

        if (_root.Descendants().Any(element => element.Name.LocalName == "Import"))
            throw new InvalidDataException("项目包含显式 MSBuild Import；无法安全判断新源码的包含规则，请直接编辑项目文件。");

        XElement[] compileElements = _root.Descendants().Where(element => element.Name.LocalName == "Compile").ToArray();
        XElement[] compileProperties = _root.Descendants().Where(element => element.Name.LocalName == "EnableDefaultCompileItems").ToArray();
        if (compileElements.Any(item => item.Attribute("Condition") is not null || item.Parent?.Attribute("Condition") is not null ||
            item.Attribute("Remove") is not null || item.Attribute("Update") is not null))
            throw new InvalidDataException("项目包含带条件的 Compile 项或 Compile Remove/Update；无法安全判断新源码是否已包含，请直接编辑项目文件。");
        if (compileElements.Any(item => item.Attribute("Include")?.Value.Contains('*') == true || item.Attribute("Include")?.Value.Contains('?') == true))
            throw new InvalidDataException("项目使用 Compile 通配符；请确认项目文件中的源码包含规则后再添加文件。");

        bool defaultCompileDisabled = false;
        foreach (XElement property in compileProperties)
        {
            if (property.Attribute("Condition") is not null || property.Parent?.Attribute("Condition") is not null)
                throw new InvalidDataException("EnableDefaultCompileItems 使用条件设置，无法安全判断源码包含规则。");
            string value = property.Value.Trim();
            if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)) defaultCompileDisabled = true;
            else if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)) defaultCompileDisabled = false;
            else throw new InvalidDataException("EnableDefaultCompileItems 使用了无法静态解析的值，无法判断源码包含规则。");
        }
        if (!defaultCompileDisabled) return false;

        var includedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (XElement item in compileElements)
        {
            string? include = item.Attribute("Include")?.Value;
            if (string.IsNullOrWhiteSpace(include)) continue;
            includedFiles.Add(Path.GetFullPath(Path.IsPathRooted(include)
                ? include
                : Path.Combine(_projectDirectory, include.Replace('\u005c', Path.DirectorySeparatorChar))));
        }

        var newIncludes = files.Where(file => !includedFiles.Contains(file)).ToArray();
        if (newIncludes.Length == 0) return false;
        XElement? itemGroup = _root.Elements().FirstOrDefault(element =>
            element.Name.LocalName == "ItemGroup" && element.Attribute("Condition") is null);
        if (itemGroup is null)
        {
            itemGroup = new XElement(_root.Name.Namespace + "ItemGroup");
            _root.Add(new XText(_newline + "  "), itemGroup, new XText(_newline));
        }

        foreach (string file in newIncludes)
        {
            string relativePath = Path.GetRelativePath(_projectDirectory, file)
                .Replace(Path.DirectorySeparatorChar, '\u005c').Replace(Path.AltDirectorySeparatorChar, '\u005c');
            itemGroup.Add(new XText(_newline + "    "),
                new XElement(_root.Name.Namespace + "Compile", new XAttribute("Include", relativePath)),
                new XText(_newline + "  "));
        }
        return true;
    }

    public void Save(System.Xml.XmlWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _document.Save(writer);
    }
}
