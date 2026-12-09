using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class PublishArtifactVerifierTests
{
    [Fact]
    public void VerifyDirectory_AcceptsExeLicenseAndGeneratesSha256Manifest()
    {
        string directory = CreateTempDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "EplStudio.exe"), "exe");
            Directory.CreateDirectory(Path.Combine(directory, "ThirdPartyLicenses"));
            File.WriteAllText(Path.Combine(directory, "ThirdPartyLicenses", "sample-license.txt"), "license");

            var verifier = new PublishArtifactVerifier();
            PublishArtifactVerifier.VerificationResult result = verifier.VerifyDirectory(directory);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
            Assert.Single(result.Sha256Manifest, entry => entry.EndsWith("  EplStudio.exe", StringComparison.Ordinal));

            string manifestPath = verifier.WriteSha256Manifest(directory, Path.Combine(directory, "SHA256SUMS.txt"));
            Assert.True(File.Exists(manifestPath));
            Assert.Throws<IOException>(() => verifier.WriteSha256Manifest(directory, manifestPath));
            Assert.Contains("  ThirdPartyLicenses/sample-license.txt", File.ReadAllText(manifestPath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void VerifyDirectory_ReportsMissingExeAndLicense()
    {
        string directory = CreateTempDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "readme.txt"), "not executable");
            var verifier = new PublishArtifactVerifier();

            PublishArtifactVerifier.VerificationResult result = verifier.VerifyDirectory(directory);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.Contains("*.exe", StringComparison.Ordinal));
            Assert.Contains(result.Errors, error => error.Contains("许可证", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "EplStudio-PublishVerifier", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
