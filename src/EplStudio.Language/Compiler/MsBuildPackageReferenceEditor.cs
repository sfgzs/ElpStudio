using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EplStudio.Language.Compiler;

public sealed class MsBuildPackageReferenceEditor
{
    private static readonly Regex PackageIdPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant);
    private static readonly Regex PackageVersionPattern = new(@"^[0-9A-Za-z][0-9A-Za-z.+-]*$", RegexOptions.CultureInvariant);
    private readonly Dictionary<string, XElement> _packageItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly XDocument _document;
    private readonly XElement _root;
    private readonly string _newline;

    private MsBuildPackageReferenceEditor(XDocument document, XElement root, string newline)
    {
        _document = document;
        _root = root;
        _newline = newline;
    }

    public IReadOnlyList<NuGetPackageReference> Packages { get; private set; } = Array.Empty<NuGetPackageReference>();

    public static MsBuildPackageReferenceEditor Parse(string projectXml)
    {
        ArgumentNullException.ThrowIfNull(projectXml);
        string newline = projectXml.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" :
            projectXml.Contains('\r') ? "\r" : "\n";
        XDocument document = XDocument.Parse(projectXml, LoadOptions.PreserveWhitespace);
        XElement root = document.Root ?? throw new InvalidDataException("C# 项目文件缺少根 Project 元素。");
        if (root.Descendants().Any(element => element.Name.LocalName == "Import"))
            throw new InvalidDataException("项目包含显式 MSBuild Import；请直接编辑相关项目文件。");
        if (root.Descendants().Where(element => element.Name.LocalName == "ManagePackageVersionsCentrally")
            .Any(element => string.Equals(element.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("项目启用了中央包版本管理；请在 Directory.Packages.props 中管理包版本。");

        XElement[] packageItems = root.Descendants().Where(element => element.Name.LocalName == "PackageReference").ToArray();
        if (packageItems.Any(item => item.Attribute("Condition") is not null || item.Parent?.Attribute("Condition") is not null))
            throw new InvalidDataException("项目包含带条件的 PackageReference 或 ItemGroup；请直接编辑项目文件。");

        var editor = new MsBuildPackageReferenceEditor(document, root, newline);
        var packages = new List<NuGetPackageReference>();
        foreach (XElement item in packageItems)
        {
            string id = (item.Attribute("Include")?.Value ?? "").Trim();
            string version = (item.Attribute("Version")?.Value ??
                item.Elements().FirstOrDefault(element => element.Name.LocalName == "Version")?.Value ?? "").Trim();
            if (item.Attribute("Update") is not null || !PackageIdPattern.IsMatch(id) || !PackageVersionPattern.IsMatch(version) ||
                id.Contains('$') || version.Contains('$') || item.Attribute("VersionOverride") is not null ||
                item.Elements().Any(element => element.Name.LocalName == "VersionOverride"))
                throw new InvalidDataException("项目中存在未固定版本或使用 MSBuild 属性的 PackageReference；当前管理器只支持显式包 ID 和版本。");
            if (!editor._packageItems.TryAdd(id, item))
                throw new InvalidDataException($"项目中有重复的 PackageReference：{id}。请先在项目文件中合并重复项。");
            packages.Add(new NuGetPackageReference(id, version));
        }

        editor.Packages = packages.OrderBy(package => package.Id, StringComparer.OrdinalIgnoreCase).ToArray();
        return editor;
    }

    public bool UpdatePackages(IEnumerable<NuGetPackageReference> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);
        NuGetPackageReference[] desired = packages.ToArray();
        var desiredById = new Dictionary<string, NuGetPackageReference>(StringComparer.OrdinalIgnoreCase);
        foreach (NuGetPackageReference package in desired)
        {
            if (package is null || !PackageIdPattern.IsMatch(package.Id) || !PackageVersionPattern.IsMatch(package.Version))
                throw new ArgumentException("NuGet 包 ID 或版本格式无效。", nameof(packages));
            if (!desiredById.TryAdd(package.Id, package))
                throw new ArgumentException($"NuGet 包 ID 重复：{package.Id}。", nameof(packages));
        }

        bool changed = false;
        foreach ((string id, XElement item) in _packageItems)
        {
            if (desiredById.ContainsKey(id)) continue;
            item.Remove();
            changed = true;
        }

        foreach (NuGetPackageReference package in desired)
        {
            if (_packageItems.TryGetValue(package.Id, out XElement? item))
            {
                XAttribute? versionAttribute = item.Attribute("Version");
                XElement? versionElement = item.Elements().FirstOrDefault(element => element.Name.LocalName == "Version");
                if (versionAttribute is not null && !string.Equals(versionAttribute.Value, package.Version, StringComparison.Ordinal))
                {
                    versionAttribute.Value = package.Version;
                    changed = true;
                }
                if (versionElement is not null && !string.Equals(versionElement.Value.Trim(), package.Version, StringComparison.Ordinal))
                {
                    versionElement.Value = package.Version;
                    changed = true;
                }
                continue;
            }

            XElement? itemGroup = _root.Elements().FirstOrDefault(element =>
                element.Name.LocalName == "ItemGroup" && element.Attribute("Condition") is null);
            var newReference = new XElement(_root.Name.Namespace + "PackageReference",
                new XAttribute("Include", package.Id), new XAttribute("Version", package.Version));
            if (itemGroup is null)
            {
                itemGroup = new XElement(_root.Name.Namespace + "ItemGroup",
                    new XText(_newline + "    "), newReference, new XText(_newline + "  "));
                _root.Add(new XText(_newline + "  "), itemGroup, new XText(_newline));
            }
            else
            {
                itemGroup.Add(new XText(_newline + "    "), newReference, new XText(_newline + "  "));
            }
            changed = true;
        }

        Packages = desired.OrderBy(package => package.Id, StringComparer.OrdinalIgnoreCase).ToArray();
        return changed;
    }

    public void Save(System.Xml.XmlWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _document.Save(writer);
    }
}
