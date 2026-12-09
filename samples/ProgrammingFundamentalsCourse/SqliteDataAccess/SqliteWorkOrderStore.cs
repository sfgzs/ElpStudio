#nullable enable annotations
using Microsoft.Data.Sqlite;

public sealed class SqliteWorkOrderStore
{
    private const int CurrentSchemaVersion = 1;
    private readonly string _connectionString;

    public SqliteWorkOrderStore(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("数据库路径不能为空。", nameof(databasePath));

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath),
            Pooling = false,
            ForeignKeys = true,
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        int schemaVersion = Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        if (schemaVersion > CurrentSchemaVersion)
            throw new InvalidOperationException($"数据库版本 {schemaVersion} 高于示例支持的版本 {CurrentSchemaVersion}。");

        if (schemaVersion == 0)
        {
            command.CommandText = """
                CREATE TABLE WorkOrders (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    DeviceId TEXT NOT NULL CHECK(length(trim(DeviceId)) BETWEEN 1 AND 32),
                    Description TEXT NOT NULL CHECK(length(trim(Description)) BETWEEN 1 AND 200),
                    CreatedAtUtc TEXT NOT NULL
                );
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void Add(WorkOrderDraft draft) => AddBatch([draft]);

    public void AddBatch(IEnumerable<WorkOrderDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO WorkOrders (DeviceId, Description, CreatedAtUtc)
            VALUES ($deviceId, $description, $createdAtUtc);
            """;

        SqliteParameter deviceId = command.Parameters.Add("$deviceId", SqliteType.Text);
        SqliteParameter description = command.Parameters.Add("$description", SqliteType.Text);
        SqliteParameter createdAtUtc = command.Parameters.Add("$createdAtUtc", SqliteType.Text);

        foreach (WorkOrderDraft draft in drafts)
        {
            ArgumentNullException.ThrowIfNull(draft);
            string normalizedDeviceId = draft.DeviceId?.Trim() ?? "";
            string normalizedDescription = draft.Description?.Trim() ?? "";
            if (normalizedDeviceId.Length is 0 or > 32)
                throw new ArgumentException("设备编号必须为 1 到 32 个字符。", nameof(drafts));
            if (normalizedDescription.Length is 0 or > 200)
                throw new ArgumentException("工单描述必须为 1 到 200 个字符。", nameof(drafts));

            deviceId.Value = normalizedDeviceId;
            description.Value = normalizedDescription;
            createdAtUtc.Value = draft.CreatedAtUtc.ToUniversalTime().ToString("O");
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<WorkOrderRecord> GetAll()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, DeviceId, Description, CreatedAtUtc
            FROM WorkOrders
            ORDER BY Id;
            """;

        using SqliteDataReader reader = command.ExecuteReader();
        var workOrders = new List<WorkOrderRecord>();
        while (reader.Read())
        {
            workOrders.Add(new WorkOrderRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                DateTimeOffset.Parse(reader.GetString(3), System.Globalization.CultureInfo.InvariantCulture)));
        }

        return workOrders;
    }
}

public sealed record WorkOrderDraft(string DeviceId, string Description, DateTimeOffset CreatedAtUtc);
public sealed record WorkOrderRecord(long Id, string DeviceId, string Description, DateTimeOffset CreatedAtUtc);
