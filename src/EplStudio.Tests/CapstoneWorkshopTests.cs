using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EplStudio.Tests;

public sealed class CapstoneWorkshopTests
{
    [Fact]
    public void Settings_UseLaterConfigurationProvidersAndRejectOutOfRangeValues()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Demo:Simulation:DelayMilliseconds"] = "120",
            })
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Demo:Simulation:DelayMilliseconds"] = "0",
            })
            .Build();

        Assert.Equal(0, WorkshopSettings.FromConfiguration(configuration).DelayMilliseconds);

        IConfiguration invalidConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Demo:Simulation:DelayMilliseconds"] = "2001",
            })
            .Build();
        Assert.Throws<InvalidOperationException>(() => WorkshopSettings.FromConfiguration(invalidConfiguration));
    }

    [Fact]
    public async Task Runner_ComposesConfigurationLoggingAndSqlitePersistence()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-capstone-test-{Guid.NewGuid():N}.sqlite");
        try
        {
            var store = new SqliteWorkOrderStore(databasePath);
            var runner = new WorkshopRunner(store, new WorkshopSettings(0), NullLogger<WorkshopRunner>.Instance);

            IReadOnlyList<WorkOrderRecord> records = await runner.RunAsync();

            Assert.Equal(2, records.Count);
            Assert.Equal(new[] { "P-101", "C-204" }, records.Select(record => record.DeviceId));
            Assert.All(records, record => Assert.NotEqual(default, record.CreatedAtUtc));
            Assert.Equal(records, store.GetAll());
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }

    [Fact]
    public async Task Runner_CancellationDoesNotWritePartialBusinessData()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-capstone-cancel-{Guid.NewGuid():N}.sqlite");
        try
        {
            var store = new SqliteWorkOrderStore(databasePath);
            var runner = new WorkshopRunner(store, new WorkshopSettings(2_000), NullLogger<WorkshopRunner>.Instance);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(cancellation.Token));

            Assert.Empty(store.GetAll());
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }
}
