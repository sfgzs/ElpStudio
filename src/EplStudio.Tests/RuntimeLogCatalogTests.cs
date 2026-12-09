using EplStudio.App;
using Xunit;

namespace EplStudio.Tests;

public sealed class RuntimeLogCatalogTests
{
    [Fact]
    public void List_ReturnsNewestLogsWithinRequestedCount()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"EplStudioLogs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string oldLog = Path.Combine(directory, "old.log");
            string newLog = Path.Combine(directory, "new.log");
            File.WriteAllText(oldLog, "old");
            File.WriteAllText(newLog, "new");
            File.SetLastWriteTimeUtc(oldLog, DateTime.UtcNow.AddMinutes(-2));
            File.SetLastWriteTimeUtc(newLog, DateTime.UtcNow);
            File.WriteAllText(Path.Combine(directory, "ignore.txt"), "not a log");

            IReadOnlyList<RuntimeLogEntry> logs = RuntimeLogCatalog.List(directory, maxCount: 1);

            RuntimeLogEntry latest = Assert.Single(logs);
            Assert.Equal("new.log", latest.FileName);
            Assert.Equal(3, latest.Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Read_EnforcesBoundedTailAndRejectsPathsOutsideLogDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"EplStudioLogs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "runtime.log"), "0123456789");

            string tail = RuntimeLogCatalog.Read(directory, "runtime.log", maxBytes: 4);

            Assert.StartsWith("[日志较大，仅显示末尾 4 字节；已跳过 6 字节]", tail, StringComparison.Ordinal);
            Assert.EndsWith("6789", tail, StringComparison.Ordinal);
            Assert.Throws<ArgumentException>(() => RuntimeLogCatalog.Read(directory, "..\\secret.log"));
            Assert.Throws<ArgumentException>(() => RuntimeLogCatalog.Read(directory, "runtime.txt"));
            Assert.Throws<ArgumentOutOfRangeException>(() => RuntimeLogCatalog.List(directory, maxCount: 0));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
