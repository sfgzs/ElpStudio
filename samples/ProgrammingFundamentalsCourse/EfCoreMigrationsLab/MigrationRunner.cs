#nullable enable annotations
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EfCoreMigrationsLab;

/// <summary>用 user_version 表达结构版本，演示迁移、备份恢复与乐观并发，不依赖设计期工具。</summary>
public sealed class MigrationRunner
{
    public const int CurrentVersion = 2;

    private readonly string _databasePath;

    public MigrationRunner(string databasePath) => _databasePath = databasePath;

    public async Task<int> ReadVersionAsync()
    {
        await using var connection = new SqliteConnection(MigrationDbContext.ConnectionStringFor(_databasePath));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<MigrationReport> InitializeAsync()
    {
        int fromVersion = await ReadVersionAsync();
        if (fromVersion > CurrentVersion)
            throw new InvalidOperationException(
                $"数据库结构版本 {fromVersion} 高于本案例支持的 {CurrentVersion}，拒绝降级或误写。");

        var applied = new List<string>();
        if (fromVersion < 1)
        {
            await ExecuteInTransactionAsync(
                "CREATE TABLE WorkOrders (Id TEXT NOT NULL CONSTRAINT PK_WorkOrders PRIMARY KEY, " +
                "DeviceId TEXT NOT NULL, Description TEXT NOT NULL, CreatedAtUtc TEXT NOT NULL);",
                "PRAGMA user_version = 1;");
            applied.Add("1：创建 WorkOrders 基础表");
        }

        if (fromVersion < 2)
        {
            await ExecuteInTransactionAsync(
                "ALTER TABLE WorkOrders ADD COLUMN Priority INTEGER NOT NULL DEFAULT 0;",
                "ALTER TABLE WorkOrders ADD COLUMN RowVersion INTEGER NOT NULL DEFAULT 0;",
                "PRAGMA user_version = 2;");
            applied.Add("2：增加 Priority 与 RowVersion");
        }

        return new MigrationReport(fromVersion, CurrentVersion, applied);
    }

    public async Task<OrderSnapshot> AddOrderAsync(string deviceId, string description)
    {
        await using var db = new MigrationDbContext(_databasePath);
        var order = new WorkOrderEntity
        {
            Id = Guid.NewGuid(),
            DeviceId = deviceId,
            Description = description,
            CreatedAtUtc = DateTime.UtcNow,
            Priority = 0,
            RowVersion = 1
        };
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync();
        return ToSnapshot(order);
    }

    public async Task<bool> TryUpdateAsync(Guid id, string description, uint expectedVersion)
    {
        await using var db = new MigrationDbContext(_databasePath);
        WorkOrderEntity? order = await db.WorkOrders.SingleOrDefaultAsync(item => item.Id == id);
        if (order is null)
            return false;

        db.Entry(order).Property(item => item.RowVersion).OriginalValue = expectedVersion;
        order.Description = description;
        order.RowVersion = expectedVersion + 1;
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<OrderSnapshot>> ListAsync()
    {
        await using var db = new MigrationDbContext(_databasePath);
        return await db.WorkOrders
            .OrderBy(order => order.CreatedAtUtc)
            .Select(order => new OrderSnapshot(
                order.Id, order.DeviceId, order.Description, order.Priority, order.RowVersion))
            .ToListAsync();
    }

    public async Task BackupAsync(string backupPath)
    {
        string escaped = backupPath.Replace("'", "''", StringComparison.Ordinal);
        await using var connection = new SqliteConnection(MigrationDbContext.ConnectionStringFor(_databasePath));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"VACUUM INTO '{escaped}'";
        await command.ExecuteNonQueryAsync();
    }

    public Task RestoreAsync(string backupPath)
    {
        if (!File.Exists(backupPath))
            throw new FileNotFoundException("找不到备份文件。", backupPath);
        File.Copy(backupPath, _databasePath, overwrite: true);
        return Task.CompletedTask;
    }

    private async Task ExecuteInTransactionAsync(params string[] statements)
    {
        await using var connection = new SqliteConnection(MigrationDbContext.ConnectionStringFor(_databasePath));
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (string statement in statements)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = (SqliteTransaction?)transaction;
            command.CommandText = statement;
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }

    private static OrderSnapshot ToSnapshot(WorkOrderEntity order) =>
        new(order.Id, order.DeviceId, order.Description, order.Priority, order.RowVersion);
}
