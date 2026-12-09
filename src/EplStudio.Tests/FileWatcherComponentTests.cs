using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class FileWatcherComponentTests
{
    [Fact]
    public async Task Start_RaisesChangedAndExposesLatestFileChange()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "epl-watcher-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var watcher = new FileWatcherComponent(directory, "*.txt");
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            watcher.Changed += (_, _) => changed.TrySetResult();

            watcher.Start();
            string filePath = Path.Combine(directory, "new.txt");
            await File.WriteAllTextAsync(filePath, "watch me");
            await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.True(watcher.IsRunning);
            Assert.Equal(Path.GetFullPath(filePath), watcher.LastPath);
            Assert.Contains(watcher.LastChangeType, new[] { "Created", "Changed" });

            watcher.Stop();
            Assert.False(watcher.IsRunning);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Configuration_CannotChangeWhileRunningButCanChangeAfterStop()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "epl-watcher-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string otherDirectory = Path.Combine(directory, "other");
        Directory.CreateDirectory(otherDirectory);
        try
        {
            using var watcher = new FileWatcherComponent(directory);
            watcher.Start();

            Assert.Throws<InvalidOperationException>(() => watcher.DirectoryPath = otherDirectory);
            Assert.Throws<InvalidOperationException>(() => watcher.Filter = "*.log");
            Assert.Throws<InvalidOperationException>(() => watcher.IncludeSubdirectories = true);

            watcher.Stop();
            watcher.DirectoryPath = otherDirectory;
            watcher.Filter = "*.log";
            watcher.IncludeSubdirectories = true;
            Assert.Equal(Path.GetFullPath(otherDirectory), watcher.DirectoryPath);
            Assert.Equal("*.log", watcher.Filter);
            Assert.True(watcher.IncludeSubdirectories);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
