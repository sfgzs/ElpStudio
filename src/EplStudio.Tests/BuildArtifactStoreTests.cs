using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class BuildArtifactStoreTests
{
    [Fact]
    public void TryDeleteBuildDirectory_DeletesOnlyAUniqueChildOfItsRoot()
    {
        string root = CreateTemporaryRoot();
        try
        {
            var store = new BuildArtifactStore(root);
            string buildDirectory = store.CreateBuildDirectory();
            File.WriteAllText(Path.Combine(buildDirectory, "artifact.txt"), "test");
            string outsideDirectory = Path.Combine(root, "nested", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outsideDirectory);

            Assert.False(store.TryDeleteBuildDirectory(outsideDirectory));
            Assert.True(Directory.Exists(outsideDirectory));
            Assert.True(store.TryDeleteBuildDirectory(buildDirectory));
            Assert.False(Directory.Exists(buildDirectory));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CleanupStaleBuildDirectories_RemovesOnlyExpiredGuidDirectories()
    {
        string root = CreateTemporaryRoot();
        try
        {
            var store = new BuildArtifactStore(root);
            string staleDirectory = store.CreateBuildDirectory();
            string freshDirectory = store.CreateBuildDirectory();
            string nonBuildDirectory = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(nonBuildDirectory);
            Directory.SetLastWriteTimeUtc(staleDirectory, DateTime.UtcNow.AddDays(-10));
            Directory.SetLastWriteTimeUtc(nonBuildDirectory, DateTime.UtcNow.AddDays(-10));

            int deleted = store.CleanupStaleBuildDirectories(TimeSpan.FromDays(7));

            Assert.Equal(1, deleted);
            Assert.False(Directory.Exists(staleDirectory));
            Assert.True(Directory.Exists(freshDirectory));
            Assert.True(Directory.Exists(nonBuildDirectory));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryRoot()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "epl-build-artifacts-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
