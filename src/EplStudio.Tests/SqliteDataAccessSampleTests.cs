using Xunit;

namespace EplStudio.Tests;

public sealed class SqliteDataAccessSampleTests
{
    [Fact]
    public void LocalSqliteStore_BindsParametersAndRollsBackInvalidBatch()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-sqlite-test-{Guid.NewGuid():N}.sqlite");
        try
        {
            var store = new SqliteWorkOrderStore(databasePath);
            store.Initialize();
            store.Initialize();
            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString()))
            {
                connection.Open();
                using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version;";
                Assert.Equal(1L, command.ExecuteScalar());
            }

            store.AddBatch([
                new WorkOrderDraft("P-101", "更换轴承", DateTimeOffset.Parse("2026-01-02T03:04:05+00:00")),
                new WorkOrderDraft("C-204", "检查护罩", DateTimeOffset.Parse("2026-01-02T03:05:05+00:00")),
            ]);

            Assert.Throws<ArgumentException>(() => store.AddBatch([
                new WorkOrderDraft("A-010", "先写入但稍后回滚", DateTimeOffset.UtcNow),
                new WorkOrderDraft(" ", "无效设备编号", DateTimeOffset.UtcNow),
            ]));

            const string sqlLikeInput = "x';DROP TABLE WorkOrders;--";
            store.Add(new WorkOrderDraft(sqlLikeInput, "作为普通字段写入", DateTimeOffset.UtcNow));
            IReadOnlyList<WorkOrderRecord> records = store.GetAll();

            Assert.Equal(3, records.Count);
            Assert.Equal(new[] { "P-101", "C-204", sqlLikeInput }, records.Select(record => record.DeviceId));
            Assert.DoesNotContain(records, record => record.Description == "先写入但稍后回滚");
            Assert.Equal("作为普通字段写入", Assert.Single(records, record => record.DeviceId == sqlLikeInput).Description);
            Assert.Equal("更换轴承", records[0].Description);
            Assert.Equal(DateTimeOffset.Parse("2026-01-02T03:04:05+00:00"), records[0].CreatedAtUtc);
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }

    [Fact]
    public void LocalSqliteStore_RejectsDatabaseSchemaNewerThanSupported()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-sqlite-future-{Guid.NewGuid():N}.sqlite");
        try
        {
            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString()))
            {
                connection.Open();
                using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version = 99;";
                command.ExecuteNonQuery();
            }

            var store = new SqliteWorkOrderStore(databasePath);
            Assert.Throws<InvalidOperationException>(store.Initialize);
        }
        finally
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }
    }
}
