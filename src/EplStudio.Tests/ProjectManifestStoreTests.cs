using System.Text.Json;
using EplStudio.App;
using Xunit;

namespace EplStudio.Tests;

public class ProjectManifestStoreTests
{
    [Fact]
    public void Read_接受无schemaVersion的旧工程并使用当前版本默认值()
    {
        string path = WriteTemporaryManifest("""{"Name":"Legacy","EntryFile":"main.e"}""");
        try
        {
            EplProject project = ProjectManifestStore.Read(path);

            Assert.Equal("Legacy", project.Name);
            Assert.Equal("main.e", project.EntryFile);
            Assert.Equal(ProjectManifestStore.CurrentSchemaVersion, project.SchemaVersion);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_拒绝不支持的schemaVersion并提供版本说明()
    {
        string path = WriteTemporaryManifest("""{"schemaVersion":2,"Name":"Future","EntryFile":"main.e"}""");
        try
        {
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ProjectManifestStore.Read(path));

            Assert.Contains("schemaVersion：2", exception.Message);
            Assert.Contains("当前支持版本为 1", exception.Message);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Name\":\"MissingEntry\"}")]
    [InlineData("{\"EntryFile\":\"main.e\"}")]
    public void Read_拒绝空根节点或缺少必要字段(string json)
    {
        string path = WriteTemporaryManifest(json);
        try
        {
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ProjectManifestStore.Read(path));
            Assert.Contains("工程文件", exception.Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_拒绝指向工程目录外的入口文件()
    {
        string json = JsonSerializer.Serialize(new EplProject
        {
            Name = "Escape",
            EntryFile = Path.Combine("..", "outside.e")
        });
        string path = WriteTemporaryManifest(json);
        try
        {
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ProjectManifestStore.Read(path));
            Assert.Contains("必须位于工程目录内", exception.Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Write_以当前SchemaVersion原子替换已有工程清单()
    {
        string path = WriteTemporaryManifest("old content");
        try
        {
            var project = new EplProject { Name = "Saved", EntryFile = "main.e", SchemaVersion = 0 };
            ProjectManifestStore.Write(path, project, new JsonSerializerOptions { WriteIndented = true });

            EplProject reloaded = ProjectManifestStore.Read(path);
            Assert.Equal("Saved", reloaded.Name);
            Assert.Equal(ProjectManifestStore.CurrentSchemaVersion, reloaded.SchemaVersion);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}.*.tmp"));
        }
        finally { File.Delete(path); }
    }

    private static string WriteTemporaryManifest(string contents)
    {
        string path = Path.Combine(Path.GetTempPath(), $"eplstudio-project-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, contents);
        return path;
    }
}
