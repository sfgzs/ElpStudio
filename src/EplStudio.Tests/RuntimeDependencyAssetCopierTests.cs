using System.Text.Json;
using EplStudio.CompilerHost;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class RuntimeDependencyAssetCopierTests
{
    [Fact]
    public void TryCopy_CopiesTransitiveWindowsRuntimeAndMatchingNativeRidAssets()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-RuntimeAssetTests", Guid.NewGuid().ToString("N"));
        string manifestDirectory = Path.Combine(root, "manifest");
        string outputDirectory = Path.Combine(root, "output");
        Directory.CreateDirectory(manifestDirectory);
        Directory.CreateDirectory(outputDirectory);

        try
        {
            WriteAsset(manifestDirectory, "System.IO.Ports.dll", "managed-port-assembly");
            WriteAsset(manifestDirectory, "runtimes/win/lib/net8.0/System.IO.Ports.dll", "windows-port-assembly");
            WriteAsset(manifestDirectory, "runtimes/win-x64/native/port-native.dll", "x64-native-assembly");
            WriteAsset(manifestDirectory, "runtimes/win-x64/native/PCANBasic.dll", "x64-pcan-basic");
            WriteAsset(manifestDirectory, "runtimes/win-x86/native/port-native.dll", "x86-native-assembly");
            WriteAsset(manifestDirectory, "runtimes/win-x86/native/PCANBasic.dll", "x86-pcan-basic");

            string manifestPath = Path.Combine(manifestDirectory, "runtime.deps.json");
            File.WriteAllText(manifestPath, CreateDependencyManifest());
            var request = new BuildRequest
            {
                OutputExePath = Path.Combine(outputDirectory, "Sample.exe"),
                Platform = "x64",
                RuntimeDllPath = typeof(EplStudio.Runtime.Communication.SerialPortComponent).Assembly.Location,
                RuntimeDependencyManifestPath = manifestPath,
            };
            var response = new BuildResponse();

            bool copied = RuntimeDependencyAssetCopier.TryCopy(request, response, "TEST", includeCanBusNativeRuntime: true);

            Assert.True(copied);
            Assert.Empty(response.Messages);
            Assert.Equal("managed-port-assembly", File.ReadAllText(Path.Combine(outputDirectory, "System.IO.Ports.dll")));
            Assert.Equal("windows-port-assembly", File.ReadAllText(Path.Combine(outputDirectory, "runtimes", "win", "lib", "net8.0", "System.IO.Ports.dll")));
            Assert.Equal("x64-native-assembly", File.ReadAllText(Path.Combine(outputDirectory, "runtimes", "win-x64", "native", "port-native.dll")));
            Assert.Equal("x64-pcan-basic", File.ReadAllText(Path.Combine(outputDirectory, "runtimes", "win-x64", "native", "PCANBasic.dll")));
            Assert.False(File.Exists(Path.Combine(outputDirectory, "runtimes", "win-x86", "native", "port-native.dll")));
            Assert.False(File.Exists(Path.Combine(outputDirectory, "runtimes", "win-x86", "native", "PCANBasic.dll")));

            string nonCanOutputDirectory = Path.Combine(root, "non-can-output");
            Directory.CreateDirectory(nonCanOutputDirectory);
            request.OutputExePath = Path.Combine(nonCanOutputDirectory, "Sample.exe");
            bool copiedWithoutCan = RuntimeDependencyAssetCopier.TryCopy(request, response, "TEST");

            Assert.True(copiedWithoutCan);
            Assert.Empty(response.Messages);
            Assert.False(File.Exists(Path.Combine(nonCanOutputDirectory, "runtimes", "win-x64", "native", "PCANBasic.dll")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateDependencyManifest()
    {
        const string targetName = ".NETCoreApp,Version=v8.0";
        var libraries = new Dictionary<string, object>
        {
            ["EplStudio.Runtime/1.0.0"] = new
            {
                dependencies = new Dictionary<string, string> { ["System.IO.Ports"] = "8.0.0" },
            },
            ["System.IO.Ports/8.0.0"] = new
            {
                dependencies = new Dictionary<string, string> { ["runtime.native.System.IO.Ports"] = "8.0.0" },
                runtime = new Dictionary<string, object>
                {
                    ["lib/net8.0/System.IO.Ports.dll"] = new { localPath = "System.IO.Ports.dll" },
                },
                runtimeTargets = new Dictionary<string, object>
                {
                    ["runtimes/win/lib/net8.0/System.IO.Ports.dll"] = new
                    {
                        rid = "win", assetType = "runtime", localPath = "runtimes/win/lib/net8.0/System.IO.Ports.dll",
                    },
                },
            },
            ["runtime.native.System.IO.Ports/8.0.0"] = new
            {
                runtimeTargets = new Dictionary<string, object>
                {
                    ["runtimes/win-x64/native/port-native.dll"] = new
                    {
                        rid = "win-x64", assetType = "native", localPath = "runtimes/win-x64/native/port-native.dll",
                    },
                    ["runtimes/win-x86/native/port-native.dll"] = new
                    {
                        rid = "win-x86", assetType = "native", localPath = "runtimes/win-x86/native/port-native.dll",
                    },
                },
            },
        };
        var manifest = new
        {
            runtimeTarget = new { name = targetName, signature = "" },
            targets = new Dictionary<string, object> { [targetName] = libraries },
        };
        return JsonSerializer.Serialize(manifest);
    }

    private static void WriteAsset(string root, string relativePath, string content)
    {
        string path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
