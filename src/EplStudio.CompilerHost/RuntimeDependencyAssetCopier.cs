using System.Reflection;
using System.Text;
using System.Text.Json;
using EplStudio.Language.Compiler;

namespace EplStudio.CompilerHost;

internal static class RuntimeDependencyAssetCopier
{
    public static bool TryCopy(BuildRequest request, BuildResponse response, string errorCode, bool includeCanBusNativeRuntime = false)
    {
        if (string.IsNullOrWhiteSpace(request.RuntimeDllPath) ||
            string.IsNullOrWhiteSpace(request.RuntimeDependencyManifestPath)) return true;
        if (!File.Exists(request.RuntimeDependencyManifestPath))
        {
            response.Messages.Add(new CompileMessage
            {
                Severity = "Error", Code = errorCode,
                Message = $"Runtime dependency manifest is missing: {request.RuntimeDependencyManifestPath}",
            });
            return false;
        }

        string outputDirectory = Path.GetFullPath(Path.GetDirectoryName(request.OutputExePath)!);
        string manifestDirectory = Path.GetFullPath(Path.GetDirectoryName(request.RuntimeDependencyManifestPath)!);
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(request.RuntimeDependencyManifestPath, Encoding.UTF8));
            JsonElement root = document.RootElement;
            string targetName = root.GetProperty("runtimeTarget").GetProperty("name").GetString()
                ?? throw new JsonException("Runtime target name is missing.");
            JsonElement target = root.GetProperty("targets").GetProperty(targetName);
            string runtimeName = AssemblyName.GetAssemblyName(request.RuntimeDllPath).Name
                ?? Path.GetFileNameWithoutExtension(request.RuntimeDllPath);
            string runtimePrefix = runtimeName + "/";
            string? runtimeLibraryKey = target.EnumerateObject()
                .Select(property => property.Name)
                .FirstOrDefault(name => name.StartsWith(runtimePrefix, StringComparison.OrdinalIgnoreCase));
            if (runtimeLibraryKey is null)
                throw new JsonException($"Runtime dependency manifest does not contain {runtimeName}.");

            var pendingLibraries = new Queue<string>();
            var visitedLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            pendingLibraries.Enqueue(runtimeLibraryKey);
            string outputRootPrefix = outputDirectory + Path.DirectorySeparatorChar;
            string manifestRootPrefix = manifestDirectory + Path.DirectorySeparatorChar;
            string targetRid = $"win-{request.Platform}";

            void CopyAsset(string sourceRelativePath, string destinationRelativePath)
            {
                foreach (string relativePath in new[] { sourceRelativePath, destinationRelativePath })
                {
                    if (Path.IsPathRooted(relativePath) || relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(".."))
                        throw new JsonException($"Runtime dependency has an invalid asset path: {relativePath}.");
                }

                string sourcePath = Path.GetFullPath(Path.Combine(manifestDirectory, sourceRelativePath));
                string destinationPath = Path.GetFullPath(Path.Combine(outputDirectory, destinationRelativePath));
                if (!sourcePath.StartsWith(manifestRootPrefix, StringComparison.OrdinalIgnoreCase) ||
                    !destinationPath.StartsWith(outputRootPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new JsonException($"Runtime dependency asset is outside its expected directory: {destinationRelativePath}.");
                if (!File.Exists(sourcePath))
                    throw new FileNotFoundException($"Runtime dependency asset is missing: {sourceRelativePath}.", sourcePath);

                Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                if (File.Exists(destinationPath))
                {
                    if (!File.ReadAllBytes(sourcePath).AsSpan().SequenceEqual(File.ReadAllBytes(destinationPath)))
                        throw new IOException($"Runtime dependency conflicts with an existing file: {destinationPath}");
                    return;
                }
                File.Copy(sourcePath, destinationPath);
            }

            while (pendingLibraries.Count > 0)
            {
                string libraryKey = pendingLibraries.Dequeue();
                if (!visitedLibraries.Add(libraryKey)) continue;
                if (!target.TryGetProperty(libraryKey, out JsonElement library))
                    throw new JsonException($"Runtime dependency is missing from target: {libraryKey}.");

                if (library.TryGetProperty("dependencies", out JsonElement dependencies))
                {
                    foreach (JsonProperty dependency in dependencies.EnumerateObject())
                        pendingLibraries.Enqueue($"{dependency.Name}/{dependency.Value.GetString()}");
                }

                if (library.TryGetProperty("runtime", out JsonElement runtimeAssets))
                {
                    foreach (JsonProperty asset in runtimeAssets.EnumerateObject())
                    {
                        if (!asset.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                        string relativePath = asset.Value.TryGetProperty("localPath", out JsonElement localPath)
                            ? localPath.GetString() ?? Path.GetFileName(asset.Name)
                            : Path.GetFileName(asset.Name);
                        CopyAsset(relativePath, relativePath);
                    }
                }

                if (!library.TryGetProperty("runtimeTargets", out JsonElement runtimeTargetAssets)) continue;
                foreach (JsonProperty asset in runtimeTargetAssets.EnumerateObject())
                {
                    if (!asset.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                        !asset.Value.TryGetProperty("assetType", out JsonElement assetType) ||
                        assetType.GetString() is not ("runtime" or "native") ||
                        !asset.Value.TryGetProperty("rid", out JsonElement runtimeIdentifier)) continue;

                    string rid = runtimeIdentifier.GetString() ?? string.Empty;
                    if (!string.Equals(rid, targetRid, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(rid, "win", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(rid, "any", StringComparison.OrdinalIgnoreCase)) continue;

                    string sourceRelativePath = asset.Value.TryGetProperty("localPath", out JsonElement localPath)
                        ? localPath.GetString() ?? asset.Name
                        : asset.Name;
                    CopyAsset(sourceRelativePath, asset.Name);
                }
            }

            if (includeCanBusNativeRuntime)
            {
                string nativeDirectory = Path.Combine(manifestDirectory, "runtimes", targetRid, "native");
                if (Directory.Exists(nativeDirectory))
                {
                    foreach (string nativeFile in Directory.EnumerateFiles(nativeDirectory, "*.dll", SearchOption.AllDirectories))
                    {
                        string relativePath = Path.GetRelativePath(manifestDirectory, nativeFile);
                        CopyAsset(relativePath, relativePath);
                    }
                }
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = errorCode, Message = $"Could not copy EplStudio runtime dependencies: {ex.Message}" });
            return false;
        }
    }
}
