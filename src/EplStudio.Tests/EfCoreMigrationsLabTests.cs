using EfCoreMigrationsLab;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EplStudio.Tests;

public sealed class EfCoreMigrationsLabTests
{
    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"epl-ef-migrations-{Guid.NewGuid():N}.sqlite");

    [Fact]
    public async Task Initialize_AppliesBothMigrationsAndIsIdempotent()
    {
        string databasePath = NewDatabasePath();
        try
        {
            var runner = new MigrationRunner(databasePath);
            MigrationReport first = await runner.InitializeAsync();
            MigrationReport second = await runner.InitializeAsync();

            Assert.Equal(0, first.FromVersion);
            Assert.Equal(2, first.Applied.Count);
            Assert.Equal(2, second.FromVersion);
            Assert.Empty(second.Applied);
            Assert.Equal(2, await runner.ReadVersionAsync());

            await using var connection = new SqliteConnection(MigrationDbContext.ConnectionStringFor(databasePath));
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info(WorkOrders);";
            await using SqliteDataReader reader = await command.ExecuteReaderAsync();
            var columns = new List<string>();
            while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
            Assert.Contains("Priority", columns);
            Assert.Contains("RowVersion", columns);
        }
        finally
        {
            Delete(databasePath);
        }
    }

    [Fact]
    public async Task Initialize_RejectsNewerSchema()
    {
        string databasePath = NewDatabasePath();
        try
        {
            await using (var connection = new SqliteConnection(MigrationDbContext.ConnectionStringFor(databasePath)))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version = 99;";
                await command.ExecuteNonQueryAsync();
            }

            var runner = new MigrationRunner(databasePath);
            await Assert.ThrowsAsync<InvalidOperationException>(() => runner.InitializeAsync());
        }
        finally
        {
            Delete(databasePath);
        }
    }

    [Fact]
    public async Task TryUpdate_RejectsStaleRowVersion()
    {
        string databasePath = NewDatabasePath();
        try
        {
            var runner = new MigrationRunner(databasePath);
            await runner.InitializeAsync();
            OrderSnapshot order = await runner.AddOrderAsync("P-101", "更换轴承");

            Assert.True(await runner.TryUpdateAsync(order.Id, "第一次更新", order.RowVersion));
            Assert.False(await runner.TryUpdateAsync(order.Id, "过期更新", order.RowVersion));
            Assert.True(await runner.TryUpdateAsync(order.Id, "第二次更新", order.RowVersion + 1));

            OrderSnapshot saved = Assert.Single(await runner.ListAsync());
            Assert.Equal("第二次更新", saved.Description);
            Assert.Equal(order.RowVersion + 2, saved.RowVersion);
        }
        finally
        {
            Delete(databasePath);
        }
    }

    [Fact]
    public async Task BackupAndRestore_ReturnToBackupPoint()
    {
        string databasePath = NewDatabasePath();
        string backupPath = databasePath + ".backup";
        try
        {
            var runner = new MigrationRunner(databasePath);
            await runner.InitializeAsync();
            await runner.AddOrderAsync("P-101", "备份点工单");
            await runner.BackupAsync(backupPath);
            await runner.AddOrderAsync("C-204", "备份后新增工单");

            await runner.RestoreAsync(backupPath);

            OrderSnapshot restored = Assert.Single(await runner.ListAsync());
            Assert.Equal("备份点工单", restored.Description);
            Assert.Equal(2, await runner.ReadVersionAsync());
        }
        finally
        {
            Delete(databasePath);
            Delete(backupPath);
        }
    }

    private static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
