using EplStudio.CompilerHost;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class NuGetRuntimeAssetCopierTests
{
    [Fact]
    public void TryCopy_KeepsExistingAssemblyWhenNuGetAssetHasSameIdentity()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-NuGetAssetTests", Guid.NewGuid().ToString("N"));
        string packageOutputDirectory = Path.Combine(root, "packages");
        string outputDirectory = Path.Combine(root, "output");
        Directory.CreateDirectory(packageOutputDirectory);
        Directory.CreateDirectory(outputDirectory);
        string fileName = "CollisionFixture.dll";
        string packageAssetPath = Path.Combine(packageOutputDirectory, fileName);
        string outputAssetPath = Path.Combine(outputDirectory, fileName);
        byte[] assembly = File.ReadAllBytes(typeof(NuGetRuntimeAssetCopierTests).Assembly.Location);
        File.WriteAllBytes(packageAssetPath, assembly.Concat(new byte[] { 0 }).ToArray());
        File.WriteAllBytes(outputAssetPath, assembly);

        try
        {
            var request = new BuildRequest
            {
                OutputExePath = Path.Combine(outputDirectory, "Sample.exe"),
                NuGetBuildOutputDirectory = packageOutputDirectory,
            };
            var response = new BuildResponse();

            bool copied = NuGetRuntimeAssetCopier.TryCopy(request, response, "TEST");

            Assert.True(copied);
            Assert.Empty(response.Messages);
            Assert.Equal(assembly, File.ReadAllBytes(outputAssetPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolveAssemblyConflict_UsesHigherSourceVersion()
    {
        var resolution = NuGetRuntimeAssetCopier.ResolveAssemblyConflict(
            "Microsoft.Extensions.Caching.Abstractions", new Version(10, 0, 0, 0),
            "Microsoft.Extensions.Caching.Abstractions", new Version(8, 0, 0, 0));
        Assert.Equal(AssemblyAssetConflictResolution.UseSource, resolution);
    }

    [Fact]
    public void ResolveAssemblyConflict_KeepsHigherDestinationVersion()
    {
        var resolution = NuGetRuntimeAssetCopier.ResolveAssemblyConflict(
            "Microsoft.Extensions.Caching.Abstractions", new Version(8, 0, 0, 0),
            "Microsoft.Extensions.Caching.Abstractions", new Version(10, 0, 0, 0));
        Assert.Equal(AssemblyAssetConflictResolution.KeepDestination, resolution);
    }

    [Fact]
    public void ResolveAssemblyConflict_DifferentSimpleNamesRemainConflicts()
    {
        var resolution = NuGetRuntimeAssetCopier.ResolveAssemblyConflict(
            "EplStudio.Tests", new Version(1, 0, 0, 0),
            "EplStudio.Runtime", new Version(1, 0, 0, 0));
        Assert.Equal(AssemblyAssetConflictResolution.ReportConflict, resolution);
    }

    [Fact]
    public void ResolveAssemblyConflict_NonManagedFilesRemainConflicts()
    {
        Assert.Equal(AssemblyAssetConflictResolution.ReportConflict,
            NuGetRuntimeAssetCopier.ResolveAssemblyConflict(null, null, null, null));
    }

    /// <summary>
    /// Real-world regression: the host ships Microsoft.Extensions.Caching.Abstractions 10.0.0.0,
    /// EF Core 8.0.34 restores 8.0.0.0. Both land on the same output path; the build must not
    /// fail with CS2017 and the higher assembly version must be the one left on disk.
    /// The two copies come from the local NuGet cache; when a machine has only one version the
    /// pure-logic tests above still cover the decision, so this test quietly returns.
    /// </summary>
    [Fact]
    public void TryCopy_UnifiesSameAssemblyAtDifferentVersions()
    {
        string? older = FindCachedCachingAbstractions("8.0.0");
        string? newer = FindCachedCachingAbstractions("10.0.15");
        if (older is null || newer is null) return;

        string root = Path.Combine(Path.GetTempPath(), "EplStudio-NuGetAssetTests", Guid.NewGuid().ToString("N"));
        string packageOutputDirectory = Path.Combine(root, "packages");
        string outputDirectory = Path.Combine(root, "output");
        Directory.CreateDirectory(packageOutputDirectory);
        Directory.CreateDirectory(outputDirectory);
        string fileName = "CollisionFixture.dll";
        string packageAssetPath = Path.Combine(packageOutputDirectory, fileName);
        string outputAssetPath = Path.Combine(outputDirectory, fileName);
        File.Copy(older, packageAssetPath);
        File.Copy(newer, outputAssetPath);

        try
        {
            var request = new BuildRequest
            {
                OutputExePath = Path.Combine(outputDirectory, "Sample.exe"),
                NuGetBuildOutputDirectory = packageOutputDirectory,
            };
            var response = new BuildResponse();

            bool copied = NuGetRuntimeAssetCopier.TryCopy(request, response, "TEST");

            Assert.True(copied);
            Assert.Empty(response.Messages);
            Assert.Equal(File.ReadAllBytes(newer), File.ReadAllBytes(outputAssetPath));

            // Reverse direction: the NuGet package is newer and must replace the host copy.
            File.Copy(newer, packageAssetPath, overwrite: true);
            File.Copy(older, outputAssetPath, overwrite: true);
            Assert.True(NuGetRuntimeAssetCopier.TryCopy(request, response, "TEST"));
            Assert.Empty(response.Messages);
            Assert.Equal(File.ReadAllBytes(newer), File.ReadAllBytes(outputAssetPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string? FindCachedCachingAbstractions(string version)
    {
        string packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        string path = Path.Combine(packages, "microsoft.extensions.caching.abstractions", version,
            "lib", "net8.0", "Microsoft.Extensions.Caching.Abstractions.dll");
        return File.Exists(path) ? path : null;
    }

    [Fact]
    public void TryCopy_ReportsConflictWhenAssemblyIdentityDiffers()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-NuGetAssetTests", Guid.NewGuid().ToString("N"));
        string packageOutputDirectory = Path.Combine(root, "packages");
        string outputDirectory = Path.Combine(root, "output");
        Directory.CreateDirectory(packageOutputDirectory);
        Directory.CreateDirectory(outputDirectory);
        string fileName = "CollisionFixture.dll";
        string packageAssetPath = Path.Combine(packageOutputDirectory, fileName);
        string outputAssetPath = Path.Combine(outputDirectory, fileName);
        File.Copy(typeof(NuGetRuntimeAssetCopierTests).Assembly.Location, packageAssetPath);
        File.Copy(typeof(EplStudio.Runtime.Communication.SerialPortComponent).Assembly.Location, outputAssetPath);

        try
        {
            var request = new BuildRequest
            {
                OutputExePath = Path.Combine(outputDirectory, "Sample.exe"),
                NuGetBuildOutputDirectory = packageOutputDirectory,
            };
            var response = new BuildResponse();

            bool copied = NuGetRuntimeAssetCopier.TryCopy(request, response, "TEST");

            Assert.False(copied);
            Assert.Contains(response.Messages, message => message.Code == "TEST" && message.Message.Contains("conflicts with an existing file", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
