using System.Text.Json;
using EplStudio.App;
using Xunit;

namespace EplStudio.Tests;

public sealed class LearningSampleStoreTests
{
    [Fact]
    public void UpgradesCachedSiemensOpcUaSampleToLoopbackServerLesson()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "SiemensOpcUa");
        Directory.CreateDirectory(Path.Combine(oldSample, "forms"));
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "forms", "MainForm.json"), """{"Name":"MainForm","Controls":[]}""");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "SiemensOpcUa");

            string packagedVersion = ProjectManifestStore.Read(
                Path.Combine(packagedSamples, "SiemensOpcUa", "project.json")).Version;
            Assert.Equal(Path.Combine(userSamples, $"SiemensOpcUa-v{packagedVersion}"), openedPath);
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            Assert.Contains(form.RootElement.GetProperty("Controls").EnumerateArray(), control =>
                control.GetProperty("Name").GetString() == "启动模拟服务器按钮");
            Assert.Equal("1.0.0", ProjectManifestStore.Read(Path.Combine(oldSample, "project.json")).Version);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensNewVersionBesideOldCopyWithoutReplacingUserFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(root, "packaged");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string packagedSample = Path.Combine(packagedSamples, "EtherNetIPLoopback");
        string oldSample = Path.Combine(userSamples, "EtherNetIPLoopback");
        Directory.CreateDirectory(packagedSample);
        Directory.CreateDirectory(oldSample);
        WriteProject(packagedSample, "1.6.0");
        File.WriteAllText(Path.Combine(packagedSample, "forms.e"), "new sample contents");
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "my-notes.txt"), "keep my learning notes");
        File.WriteAllText(Path.Combine(oldSample, "forms.e"), "my edited old sample");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "EtherNetIPLoopback");

            Assert.Equal(Path.Combine(userSamples, "EtherNetIPLoopback-v1.6.0"), openedPath);
            Assert.Equal(Path.Combine(openedPath, "project.json"), Path.GetFullPath(Path.Combine(openedPath, "project.json")));
            Assert.Equal("my edited old sample", File.ReadAllText(Path.Combine(oldSample, "forms.e")));
            Assert.Equal("keep my learning notes", File.ReadAllText(Path.Combine(oldSample, "my-notes.txt")));
            Assert.Equal("new sample contents", File.ReadAllText(Path.Combine(openedPath, "forms.e")));

            File.WriteAllText(Path.Combine(openedPath, "my-new-notes.txt"), "new version notes");
            string reopenedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "EtherNetIPLoopback");

            Assert.Equal(openedPath, reopenedPath);
            Assert.DoesNotContain("EtherNetIPLoopback\\EtherNetIPLoopback", reopenedPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("new version notes", File.ReadAllText(Path.Combine(reopenedPath, "my-new-notes.txt")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolvesHistoryPathForOldWindowsStartupSampleToNewVersionWithoutReplacingOldCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "WindowsStartupDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.2.0");
        File.WriteAllText(Path.Combine(oldSample, "main.e"), "preserve the old project");

        try
        {
            string resolvedDirectory = LearningSampleStore.ResolveUserSamplePath(packagedSamples, userSamples, oldSample);
            string resolvedManifest = LearningSampleStore.ResolveUserSamplePath(
                packagedSamples, userSamples, Path.Combine(oldSample, "project.json"));

            string expectedPath = Path.Combine(userSamples, "WindowsStartupDemo-v1.2.1");
            Assert.Equal(expectedPath, resolvedDirectory);
            Assert.Equal(expectedPath, resolvedManifest);
            Assert.Equal("preserve the old project", File.ReadAllText(Path.Combine(oldSample, "main.e")));
            Assert.DoesNotContain("自启项目名称", File.ReadAllText(Path.Combine(expectedPath, "main.e")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensFixedMarsMazeLayoutBesideStaleVersionWithoutOverwritingIt()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "MarsMazeQuest");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "keep old notes");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "MarsMazeQuest");

            Assert.Equal(Path.Combine(userSamples, "MarsMazeQuest-v1.0.1"), openedPath);
            Assert.Equal("keep old notes", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            JsonElement controls = form.RootElement.GetProperty("Controls");
            JsonElement[] directionButtons = controls.EnumerateArray()
                .Where(control => control.GetProperty("Name").GetString() is "左移按钮" or "下移按钮" or "右移按钮")
                .OrderBy(control => control.GetProperty("X").GetDouble())
                .ToArray();
            Assert.Equal(3, directionButtons.Length);
            Assert.All(directionButtons, control => Assert.Equal(78, control.GetProperty("Width").GetDouble()));
            Assert.True(directionButtons[0].GetProperty("X").GetDouble() + directionButtons[0].GetProperty("Width").GetDouble() <= directionButtons[1].GetProperty("X").GetDouble());
            Assert.True(directionButtons[1].GetProperty("X").GetDouble() + directionButtons[1].GetProperty("Width").GetDouble() <= directionButtons[2].GetProperty("X").GetDouble());
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedWizardDemoWithPopulatedPagesBesideExistingUserCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "WizardDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "WizardDemo");

            Assert.Equal(Path.Combine(userSamples, "WizardDemo-v1.0.1"), openedPath);
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            JsonElement[] pageChildren = form.RootElement.GetProperty("Controls").EnumerateArray()
                .Where(control => control.TryGetProperty("ParentName", out JsonElement parent) && parent.GetString() == "步骤向导")
                .ToArray();
            Assert.Equal(9, pageChildren.Length);
            Assert.Equal(3, pageChildren.Count(control => control.GetProperty("ParentTabIndex").GetInt32() == 0));
            Assert.Equal(4, pageChildren.Count(control => control.GetProperty("ParentTabIndex").GetInt32() == 1));
            Assert.Equal(2, pageChildren.Count(control => control.GetProperty("ParentTabIndex").GetInt32() == 2));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedToolboxDemoBesideExistingUserCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "ToolboxPluginDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.1.0");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "ToolboxPluginDemo");

            Assert.Equal(Path.Combine(userSamples, "ToolboxPluginDemo-v1.1.1"), openedPath);
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            JsonElement controls = form.RootElement.GetProperty("Controls");
            Assert.All(controls.EnumerateArray().Where(control => control.GetProperty("Type").GetString() == "TextBlock"), control =>
                Assert.Equal("#FF3478F6", control.GetProperty("Foreground").GetString()));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedCloseConfirmationDemoBesideExistingUserCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "CloseConfirmationDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "CloseConfirmationDemo");

            Assert.Equal(Path.Combine(userSamples, "CloseConfirmationDemo-v1.0.1"), openedPath);
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            Assert.Contains("关闭已取消：窗口仍在运行", File.ReadAllText(Path.Combine(openedPath, "main.e")));
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            Assert.Contains(form.RootElement.GetProperty("Controls").EnumerateArray(), control =>
                control.GetProperty("Name").GetString() == "尝试关闭按钮");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedEplNuGetPackageDemoBesideStaleCachedCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "EplNuGetPackageDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "main.e"), "New\n输出(1);");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "EplNuGetPackageDemo");

            Assert.Equal(Path.Combine(userSamples, "EplNuGetPackageDemo-v1.0.1"), openedPath);
            Assert.Equal("New\n输出(1);", File.ReadAllText(Path.Combine(oldSample, "main.e")));
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            string updatedSource = File.ReadAllText(Path.Combine(openedPath, "main.e"));
            Assert.DoesNotContain(updatedSource.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None), line => line == "New");
            Assert.Contains("JToken.DeepEquals", updatedSource, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedSerialPortDemoWithPortDropdownBesideStaleCachedCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "SerialPortDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "SerialPortDemo");

            Assert.Equal(Path.Combine(userSamples, "SerialPortDemo-v1.1.0"), openedPath);
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            using JsonDocument form = JsonDocument.Parse(File.ReadAllText(Path.Combine(openedPath, "forms", "MainForm.json")));
            Assert.Contains(form.RootElement.GetProperty("Controls").EnumerateArray(), control =>
                control.GetProperty("Type").GetString() == "ComboBox" && control.GetProperty("Name").GetString() == "端口选择");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void OpensUpdatedCSharpNuGetPackageDemoBesideStaleCachedCopy()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string oldSample = Path.Combine(userSamples, "NuGetPackageDemo");
        Directory.CreateDirectory(oldSample);
        WriteProject(oldSample, "1.0.0");
        File.WriteAllText(Path.Combine(oldSample, "main.cs"), "Console.WriteLine(\\\"old\\\");");
        File.WriteAllText(Path.Combine(oldSample, "user-notes.txt"), "preserve my copy");

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "NuGetPackageDemo");

            Assert.Equal(Path.Combine(userSamples, "NuGetPackageDemo-v1.0.4"), openedPath);
            Assert.Equal("Console.WriteLine(\\\"old\\\");", File.ReadAllText(Path.Combine(oldSample, "main.cs")));
            Assert.Equal("preserve my copy", File.ReadAllText(Path.Combine(oldSample, "user-notes.txt")));
            string updatedSource = File.ReadAllText(Path.Combine(openedPath, "main.cs"));
            Assert.Contains("Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);", updatedSource, StringComparison.Ordinal);
            Assert.Contains("System.Text.Json.JsonSerializer.Serialize", updatedSource, StringComparison.Ordinal);
            Assert.Contains("JsonConvert.SerializeObject", updatedSource, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FallsBackToNextRootWhenPrimaryRootIsNotWritable()
    {
        if (!OperatingSystem.IsWindows()) return;
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(root, "packaged");
        string deniedRoot = Path.Combine(root, "Denied", "Samples");
        string fallbackRoot = Path.Combine(root, "Fallback", "Samples");
        string packagedSample = Path.Combine(packagedSamples, "MiniSample");
        Directory.CreateDirectory(packagedSample);
        WriteProject(packagedSample, "1.0.0");
        File.WriteAllText(Path.Combine(packagedSample, "main.e"), "' mini entry");
        Directory.CreateDirectory(deniedRoot);

        string identity = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        var deniedInfo = new DirectoryInfo(deniedRoot);
        System.Security.AccessControl.DirectorySecurity security = deniedInfo.GetAccessControl();
        var denyRule = new System.Security.AccessControl.FileSystemAccessRule(
            identity,
            System.Security.AccessControl.FileSystemRights.CreateDirectories
            | System.Security.AccessControl.FileSystemRights.WriteData,
            System.Security.AccessControl.AccessControlType.Deny);
        security.AddAccessRule(denyRule);
        deniedInfo.SetAccessControl(security);
        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(
                new[] { deniedRoot, fallbackRoot }, packagedSamples, "MiniSample");

            Assert.StartsWith(fallbackRoot, openedPath, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(Path.Combine(openedPath, "project.json")));
        }
        finally
        {
            security.RemoveAccessRule(denyRule);
            deniedInfo.SetAccessControl(security);
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MovesAsideBrokenVersionedDirectoryAndInstallsFresh()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(root, "packaged");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string packagedSample = Path.Combine(packagedSamples, "MiniBroken");
        string plainCopy = Path.Combine(userSamples, "MiniBroken");
        string versionedCopy = Path.Combine(userSamples, "MiniBroken-v2.0.0");
        Directory.CreateDirectory(packagedSample);
        WriteProject(packagedSample, "2.0.0");
        File.WriteAllText(Path.Combine(packagedSample, "main.e"), "' new entry");
        Directory.CreateDirectory(plainCopy);
        WriteProject(plainCopy, "1.0.0");
        Directory.CreateDirectory(versionedCopy); // 上次安装中断：有目录但缺 project.json

        try
        {
            string openedPath = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "MiniBroken");

            Assert.Equal(versionedCopy, openedPath);
            Assert.True(File.Exists(Path.Combine(openedPath, "project.json")));
            Assert.NotEmpty(Directory.GetDirectories(userSamples, "MiniBroken-v2.0.0.damaged-*"));
            Assert.True(Directory.Exists(plainCopy));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CleansStaleInstallingDirectoryWithReadOnlyFile()
    {
        string root = Path.Combine(Path.GetTempPath(), "EplStudio-LearningSampleTests", Guid.NewGuid().ToString("N"));
        string packagedSamples = Path.Combine(root, "packaged");
        string userSamples = Path.Combine(root, "Documents", "Samples");
        string packagedSample = Path.Combine(packagedSamples, "MiniStale");
        Directory.CreateDirectory(packagedSample);
        WriteProject(packagedSample, "1.0.0");
        File.WriteAllText(Path.Combine(packagedSample, "main.e"), "' entry");
        Directory.CreateDirectory(userSamples);
        string staleDirectory = Path.Combine(userSamples, ".MiniStale-v1.0.0.installing-0123456789abcdef");
        Directory.CreateDirectory(staleDirectory);
        string staleFile = Path.Combine(staleDirectory, "half-copied.txt");
        File.WriteAllText(staleFile, "stale");
        File.SetAttributes(staleFile, File.GetAttributes(staleFile) | FileAttributes.ReadOnly);
        Directory.SetLastWriteTimeUtc(staleDirectory, DateTime.UtcNow.AddMinutes(-10));

        try
        {
            _ = LearningSampleStore.GetWritableSamplePath(packagedSamples, userSamples, "MiniStale");

            Assert.False(Directory.Exists(staleDirectory));
        }
        finally
        {
            if (File.Exists(staleFile)) File.SetAttributes(staleFile, FileAttributes.Normal);
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static void WriteProject(string directory, string version)
    {
        File.WriteAllText(Path.Combine(directory, "project.json"), JsonSerializer.Serialize(new
        {
            Name = "EtherNetIPLoopback",
            Version = version,
            EntryFile = "main.e",
        }));
        File.WriteAllText(Path.Combine(directory, "main.e"), "' sample entry");
    }
}
