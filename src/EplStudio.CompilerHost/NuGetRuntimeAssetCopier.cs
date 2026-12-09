using System.Reflection;
using EplStudio.Language.Compiler;

namespace EplStudio.CompilerHost;

/// <summary>How to merge two files that claim the same output path but have different bytes.</summary>
internal enum AssemblyAssetConflictResolution
{
    KeepDestination,
    UseSource,
    ReportConflict,
}

internal static class NuGetRuntimeAssetCopier
{
    public static bool TryCopy(BuildRequest request, BuildResponse response, string code)
    {
        if (string.IsNullOrWhiteSpace(request.NuGetBuildOutputDirectory)) return true;
        if (!Directory.Exists(request.NuGetBuildOutputDirectory))
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"NuGet runtime output directory is missing: {request.NuGetBuildOutputDirectory}" });
            return false;
        }
        string outputDirectory = Path.GetDirectoryName(request.OutputExePath)!;
        string assemblyName = Path.GetFileNameWithoutExtension(request.OutputExePath);
        try
        {
            foreach (string sourcePath in Directory.EnumerateFiles(request.NuGetBuildOutputDirectory, "*", SearchOption.AllDirectories))
            {
                string fileName = Path.GetFileName(sourcePath);
                if (string.Equals(Path.GetFileNameWithoutExtension(fileName), assemblyName, StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) continue;
                string destinationPath = Path.Combine(outputDirectory, Path.GetRelativePath(request.NuGetBuildOutputDirectory, sourcePath));
                Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                if (File.Exists(destinationPath))
                {
                    if (File.ReadAllBytes(sourcePath).AsSpan().SequenceEqual(File.ReadAllBytes(destinationPath)) ||
                        HasSameAssemblyIdentity(sourcePath, destinationPath))
                        continue;

                    // EplStudio copies its own runtime dependency closure first (RuntimeDependencyAssetCopier)
                    // and then overlays the project's NuGet restore output here. The two dependency graphs
                    // can contain the same assembly at different versions, e.g. Microsoft.Extensions.
                    // Caching.Abstractions 10.0.0.0 from the host and 8.0.0.0 from EF Core 8.0.34.
                    // .NET Core allows a newer assembly to satisfy an older reference but not the reverse,
                    // so keep the higher assembly version instead of failing the whole build. Files with
                    // different simple names (or files that are not managed assemblies) stay a hard error.
                    AssemblyAssetConflictResolution resolution = ResolveAssemblyConflict(sourcePath, destinationPath);
                    if (resolution == AssemblyAssetConflictResolution.KeepDestination) continue;
                    if (resolution == AssemblyAssetConflictResolution.UseSource)
                    {
                        File.Copy(sourcePath, destinationPath, overwrite: true);
                        continue;
                    }
                    response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"NuGet runtime asset conflicts with an existing file: {destinationPath}" });
                    return false;
                }
                File.Copy(sourcePath, destinationPath);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            response.Messages.Add(new CompileMessage { Severity = "Error", Code = code, Message = $"Could not copy NuGet runtime assets: {ex.Message}" });
            return false;
        }
    }

    /// <summary>
    /// Resolve a same-path collision between two managed assemblies. When both have the same simple
    /// name but different versions, the higher assembly version wins: it can satisfy both the older
    /// user reference and the newer host runtime reference. Everything else is a genuine conflict.
    /// </summary>
    internal static AssemblyAssetConflictResolution ResolveAssemblyConflict(string sourcePath, string destinationPath)
    {
        AssemblyName? source = TryGetAssemblyName(sourcePath);
        AssemblyName? destination = TryGetAssemblyName(destinationPath);
        return ResolveAssemblyConflict(source?.Name, source?.Version, destination?.Name, destination?.Version);
    }

    internal static AssemblyAssetConflictResolution ResolveAssemblyConflict(
        string? sourceName, Version? sourceVersion,
        string? destinationName, Version? destinationVersion)
    {
        if (string.IsNullOrEmpty(sourceName) || string.IsNullOrEmpty(destinationName) ||
            !string.Equals(sourceName, destinationName, StringComparison.OrdinalIgnoreCase))
            return AssemblyAssetConflictResolution.ReportConflict;

        Version source = sourceVersion ?? new Version(0, 0, 0, 0);
        Version destination = destinationVersion ?? new Version(0, 0, 0, 0);
        return source > destination
            ? AssemblyAssetConflictResolution.UseSource
            : AssemblyAssetConflictResolution.KeepDestination;
    }

    private static AssemblyName? TryGetAssemblyName(string path)
    {
        try
        {
            return AssemblyName.GetAssemblyName(path);
        }
        catch (Exception ex) when (ex is BadImageFormatException or FileLoadException)
        {
            return null;
        }
    }

    private static bool HasSameAssemblyIdentity(string firstPath, string secondPath)
    {
        try
        {
            string? firstIdentity = AssemblyName.GetAssemblyName(firstPath).FullName;
            string? secondIdentity = AssemblyName.GetAssemblyName(secondPath).FullName;
            return firstIdentity is not null &&
                string.Equals(firstIdentity, secondIdentity, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is BadImageFormatException or FileLoadException)
        {
            return false;
        }
    }
}
