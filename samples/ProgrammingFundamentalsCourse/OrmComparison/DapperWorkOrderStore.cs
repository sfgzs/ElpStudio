using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace OrmComparison;

/// <summary>Dapper 实现：直接写 SQL，参数绑定、事务和结果映射由案例代码显式负责。</summary>
public sealed class DapperWorkOrderStore
{
    private readonly string _connectionString;

    public DapperWorkOrderStore(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS WorkOrders (
                Id INTEGER NOT NULL CONSTRAINT PK_WorkOrders PRIMARY KEY AUTOINCREMENT,
                DeviceId TEXT NOT NULL,
                Description TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL
            );
            """);
    }

    public void AddBatch(IEnumerable<WorkOrderDraft> drafts)
    {
        var items = new List<WorkOrderDraft>();
        foreach (WorkOrderDraft draft in drafts)
        {
            WorkOrderRules.EnsureValid(draft);
            items.Add(draft);
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        foreach (WorkOrderDraft draft in items)
        {
            connection.Execute(
                "INSERT INTO WorkOrders (DeviceId, Description, CreatedAtUtc) VALUES (@DeviceId, @Description, @CreatedAtUtc);",
                new
                {
                    draft.DeviceId,
                    draft.Description,
                    CreatedAtUtc = WorkOrderRules.FormatTimestamp(draft.CreatedAtUtc)
                },
                transaction);
        }
        transaction.Commit();
    }

    public IReadOnlyList<WorkOrderEntity> GetAll()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        List<WorkOrderRow> rows = connection.Query<WorkOrderRow>(
            "SELECT Id, DeviceId, Description, CreatedAtUtc FROM WorkOrders ORDER BY Id;").ToList();

        return rows.Select(row => new WorkOrderEntity
        {
            Id = row.Id,
            DeviceId = row.DeviceId,
            Description = row.Description,
            CreatedAtUtc = DateTime.Parse(row.CreatedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
        }).ToList();
    }

    private sealed class WorkOrderRow
    {
        public long Id { get; set; }
        public string DeviceId { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CreatedAtUtc { get; set; } = string.Empty;
    }
}
