using System.Data;
using System.Data.Common;
using System.Data.OleDb;
using Microsoft.Data.SqlClient;
using MySqlConnector;

namespace EplStudio.Runtime.Database;

public sealed class RemoteDatabaseConnector : IDisposable
{
    public const int MaximumResultRows = 10000;
    private DbConnection? _connection;

    public bool IsConnected => _connection?.State == ConnectionState.Open;

    public static bool TestConnection(DatabaseConnectionProfile profile)
    {
        profile = ValidateProfile(profile);
        using var connector = new RemoteDatabaseConnector();
        connector.Connect(profile, ReadSecret(profile));
        return connector.IsConnected;
    }

    public static object? ExecuteScalar(DatabaseConnectionProfile profile, string sql, IEnumerable<object?>? parameters = null)
    {
        profile = ValidateProfile(profile);
        using var connector = new RemoteDatabaseConnector();
        connector.Connect(profile, ReadSecret(profile));
        return connector.ExecuteScalar(sql, parameters);
    }

    public static IReadOnlyList<string[]> ExecuteReadOnlyRows(DatabaseConnectionProfile profile, string sql, IEnumerable<object?>? parameters = null, int maxRows = 500)
    {
        profile = ValidateProfile(profile);
        using var connector = new RemoteDatabaseConnector();
        connector.Connect(profile, ReadSecret(profile));
        return connector.ExecuteReadOnlyRows(sql, parameters, maxRows);
    }

    public static long ExecuteNonQuery(DatabaseConnectionProfile profile, string sql, IEnumerable<object?>? parameters = null)
    {
        profile = ValidateProfile(profile);
        using var connector = new RemoteDatabaseConnector();
        connector.Connect(profile, ReadSecret(profile));
        return connector.ExecuteNonQuery(sql, parameters);
    }

    public void Connect(DatabaseConnectionProfile profile, string secretValue)
    {
        profile = ValidateProfile(profile);
        if (profile.Provider != "ACCESS") ArgumentException.ThrowIfNullOrWhiteSpace(secretValue);

        DbConnection connection = profile.Provider switch
        {
            "MYSQL" => new MySqlConnection(CreateMySqlConnectionString(profile, secretValue)),
            "SQLSERVER" => new SqlConnection(CreateSqlServerConnectionString(profile, secretValue)),
            "ACCESS" => new OleDbConnection(CreateAccessConnectionString(profile)),
            _ => throw new ArgumentException("不支持的数据库供应商。", nameof(profile)),
        };

        try
        {
            connection.Open();
            _connection?.Dispose();
            _connection = connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public long ExecuteNonQuery(string sql, IEnumerable<object?>? parameters = null)
    {
        DbConnection connection = GetConnection();
        using DbCommand command = connection.CreateCommand();
        command.CommandText = ValidateMutationSql(sql);
        AddParameters(command, parameters);
        return command.ExecuteNonQuery();
    }

    public object? ExecuteScalar(string sql, IEnumerable<object?>? parameters = null)
    {
        DbConnection connection = GetConnection();
        using DbCommand command = connection.CreateCommand();
        command.CommandText = ValidateReadOnlySql(sql);
        AddParameters(command, parameters);
        return command.ExecuteScalar();
    }

    public IReadOnlyList<string[]> ExecuteReadOnlyRows(string sql, IEnumerable<object?>? parameters = null, int maxRows = 500)
    {
        if (maxRows is < 1 or > MaximumResultRows)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "查询行数必须在 1 到 10000 之间。");
        DbConnection connection = GetConnection();
        using DbCommand command = connection.CreateCommand();
        command.CommandText = ValidateReadOnlySql(sql);
        AddParameters(command, parameters);
        using DbDataReader reader = command.ExecuteReader(CommandBehavior.SequentialAccess);

        var rows = new List<string[]>();
        int columnCount = reader.FieldCount;
        while (rows.Count < maxRows && reader.Read())
        {
            var row = new string[columnCount];
            for (int index = 0; index < columnCount; index++)
                row[index] = reader.IsDBNull(index) ? string.Empty : Convert.ToString(reader.GetValue(index), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            rows.Add(row);
        }
        return rows;
    }

    public void Disconnect()
    {
        _connection?.Close();
        _connection?.Dispose();
        _connection = null;
    }

    public void Dispose() => Disconnect();

    private DbConnection GetConnection()
    {
        if (_connection?.State != ConnectionState.Open)
            throw new InvalidOperationException("远程数据库尚未连接，请先连接。");
        return _connection;
    }

    private static void AddParameters(DbCommand command, IEnumerable<object?>? parameters)
    {
        if (parameters is null) return;
        int index = 0;
        foreach (object? value in parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = $"p{index}";
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
            index++;
            if (index > 1000)
                throw new ArgumentOutOfRangeException(nameof(parameters), "单条 SQL 最多支持 1000 个参数。");
        }
    }

    private static string ValidateReadOnlySql(string sql)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        string normalized = sql.TrimStart().ToUpperInvariant();
        if (!(normalized.StartsWith("SELECT", StringComparison.Ordinal) || normalized.StartsWith("WITH", StringComparison.Ordinal) || normalized.StartsWith("SHOW", StringComparison.Ordinal) || normalized.StartsWith("EXPLAIN", StringComparison.Ordinal)))
            throw new ArgumentException("远程只读查询只允许 SELECT、WITH、SHOW 或 EXPLAIN。", nameof(sql));
        if (sql.Contains(';') && sql.Trim().Count(character => character == ';') != 1)
            throw new ArgumentException("远程查询不允许多条 SQL。");
        return sql;
    }

    private static string ValidateMutationSql(string sql)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        string normalized = sql.TrimStart().ToUpperInvariant();
        if (!(normalized.StartsWith("INSERT", StringComparison.Ordinal) || normalized.StartsWith("UPDATE", StringComparison.Ordinal) || normalized.StartsWith("DELETE", StringComparison.Ordinal) || normalized.StartsWith("REPLACE", StringComparison.Ordinal)))
            throw new ArgumentException("远程写入只允许 INSERT、UPDATE、DELETE 或 REPLACE。", nameof(sql));
        if (sql.Contains(';') && sql.Trim().Count(character => character == ';') != 1)
            throw new ArgumentException("远程写入不允许多条 SQL。");
        return sql;
    }

    private static string CreateMySqlConnectionString(DatabaseConnectionProfile profile, string secret)
    {
        var builder = new MySqlConnectionStringBuilder
        {
            Server = profile.Host,
            Port = checked((uint)profile.Port),
            Database = profile.DatabaseName,
            UserID = profile.UserName,
            Password = secret,
            ConnectionTimeout = (uint)Math.Max(1, Math.Min(120, profile.TimeoutMs / 1000)),
            SslMode = profile.UseTls ? MySqlSslMode.Required : MySqlSslMode.None,
            Pooling = true,
        };
        return builder.ConnectionString;
    }

    private static string CreateSqlServerConnectionString(DatabaseConnectionProfile profile, string secret)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = $"{profile.Host},{profile.Port}",
            InitialCatalog = profile.DatabaseName,
            UserID = profile.UserName,
            Password = secret,
            Encrypt = profile.UseTls,
            TrustServerCertificate = false,
            ConnectTimeout = Math.Clamp(profile.TimeoutMs / 1000, 1, 120),
            Pooling = true,
        };
        return builder.ConnectionString;
    }

    private static DatabaseConnectionProfile ValidateProfile(DatabaseConnectionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return DatabaseConnectionProfile.Validate(
            profile.Provider,
            profile.Host,
            profile.Port,
            profile.DatabaseName,
            profile.UserName,
            profile.SecretFilePath,
            profile.UseTls,
            profile.TimeoutMs);
    }

    private static string ReadSecret(DatabaseConnectionProfile profile) =>
        profile.Provider == "ACCESS" ? string.Empty : DatabaseSecretStore.ReadProtectedText(profile.SecretFilePath);

    private static string CreateAccessConnectionString(DatabaseConnectionProfile profile)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Access 连接器仅支持 Windows。");
        if (!File.Exists(profile.DatabaseName))
            throw new FileNotFoundException("Access 数据库文件不存在。", profile.DatabaseName);
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = profile.DatabaseName,
            PersistSecurityInfo = false,
        };
        return builder.ConnectionString;
    }
}

