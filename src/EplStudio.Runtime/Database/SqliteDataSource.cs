using System.Collections;
using System.Data;
using Microsoft.Data.Sqlite;

namespace EplStudio.Runtime.Database;

public static class SqliteDataSource
{
    public static void CreateDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string fullPath = Path.GetFullPath(databasePath);
        using (new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = fullPath,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
            };
            using var connection = new SqliteConnection(builder.ToString());
            connection.Open();
        }
        catch
        {
            File.Delete(fullPath);
            throw;
        }
    }

    public static void BackupDatabase(string databasePath, string backupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        string sourcePath = Path.GetFullPath(databasePath);
        string destinationPath = Path.GetFullPath(backupPath);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("备份目标不能与源数据库路径相同。", nameof(backupPath));

        using SqliteConnection source = OpenReadOnlyConnection(sourcePath);
        using (new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = destinationPath,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
            };
            using var destination = new SqliteConnection(builder.ToString());
            destination.Open();
            source.BackupDatabase(destination);
        }
        catch
        {
            File.Delete(destinationPath);
            throw;
        }
    }

    public static void RestoreDatabaseCopy(string backupPath, string restoredPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(restoredPath);
        string sourcePath = Path.GetFullPath(backupPath);
        string destinationPath = Path.GetFullPath(restoredPath);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("恢复副本不能与备份文件路径相同。", nameof(restoredPath));

        using SqliteConnection source = OpenReadOnlyConnection(sourcePath);
        using (new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = destinationPath,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
            };
            using var destination = new SqliteConnection(builder.ToString());
            destination.Open();
            source.BackupDatabase(destination);
            ValidateDatabaseIntegrity(destination);
        }
        catch
        {
            File.Delete(destinationPath);
            throw;
        }
    }

    public static void ConfigureHistorianDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        string? journalMode = command.ExecuteScalar() as string;
        if (!string.Equals(journalMode, "wal", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"无法启用 SQLite WAL 模式，当前模式为：{journalMode ?? "未知"}。");
        command.CommandText = "PRAGMA wal_autocheckpoint = 1000;";
        command.ExecuteNonQuery();
    }

    public static void ValidateDatabaseIntegrity(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        ValidateDatabaseIntegrity(connection);
    }

    private static void ValidateDatabaseIntegrity(SqliteConnection connection)
    {
        using SqliteCommand integrityCheck = connection.CreateCommand();
        integrityCheck.CommandText = "PRAGMA integrity_check;";
        using SqliteDataReader reader = integrityCheck.ExecuteReader();
        var results = new List<string>();
        while (reader.Read())
            results.Add(Convert.ToString(reader.GetValue(0)) ?? string.Empty);

        if (results.Count != 1 || !string.Equals(results[0], "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"数据库完整性检查失败：{(results.Count == 0 ? "无结果" : string.Join("；", results))}");
    }

    public static IReadOnlyList<string> GetTableNames(string databasePath)
    {
        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_schema WHERE type IN ('table', 'view') AND name NOT LIKE 'sqlite_%' ORDER BY name;";
        using SqliteDataReader reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));
        return names;
    }

    public static int ApplyMigrations(string databasePath, IEnumerable migrationCommands)
    {
        ArgumentNullException.ThrowIfNull(migrationCommands);
        var commands = new List<string>();
        foreach (object? item in migrationCommands)
        {
            if (item is not string commandText || string.IsNullOrWhiteSpace(commandText))
                throw new ArgumentException("Every migration must be a non-empty SQL string.", nameof(migrationCommands));
            if (commands.Count == 1000)
                throw new ArgumentOutOfRangeException(nameof(migrationCommands), "A migration set must contain no more than 1000 commands.");
            ValidateMutationCommand(commandText);
            if (ContainsMultipleStatements(commandText))
                throw new InvalidOperationException("Each migration item must contain exactly one SQL statement.");
            commands.Add(commandText);
        }

        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        using SqliteTransaction transaction = connection.BeginTransaction();
        int currentVersion;
        using (SqliteCommand versionCommand = connection.CreateCommand())
        {
            versionCommand.Transaction = transaction;
            versionCommand.CommandText = "PRAGMA user_version;";
            currentVersion = Convert.ToInt32(versionCommand.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        if (currentVersion < 0 || currentVersion > commands.Count)
            throw new InvalidOperationException("The database schema version is not supported by the supplied migration list.");

        for (int index = currentVersion; index < commands.Count; index++)
        {
            using SqliteCommand migrationCommand = connection.CreateCommand();
            migrationCommand.Transaction = transaction;
            migrationCommand.CommandText = commands[index];
            migrationCommand.ExecuteNonQuery();

            using SqliteCommand updateVersionCommand = connection.CreateCommand();
            updateVersionCommand.Transaction = transaction;
            updateVersionCommand.CommandText = $"PRAGMA user_version = {index + 1};";
            updateVersionCommand.ExecuteNonQuery();
        }

        transaction.Commit();
        return commands.Count;
    }

    public static DataTable ReadTable(string databasePath, string tableName, int maxRows = 500)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        if (maxRows is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "Row limit must be between 1 and 10000.");

        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {QuoteIdentifier(tableName)} LIMIT $maxRows;";
        command.Parameters.AddWithValue("$maxRows", maxRows);
        return ReadResult(command, maxRows);
    }

    public static (DataTable Table, long TotalRows) ReadTablePage(string databasePath, string tableName, int pageNumber, int pageSize) =>
        ReadTablePage(databasePath, tableName, pageNumber, pageSize, string.Empty, descending: false, string.Empty, string.Empty);

    public static (DataTable Table, long TotalRows) ReadTablePage(
        string databasePath,
        string tableName,
        int pageNumber,
        int pageSize,
        string sortColumn,
        bool descending,
        string filterColumn,
        string filterText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ArgumentNullException.ThrowIfNull(sortColumn);
        ArgumentNullException.ThrowIfNull(filterColumn);
        ArgumentNullException.ThrowIfNull(filterText);
        if (pageNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), "页码必须大于等于 1。");
        if (pageSize is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "每页行数必须在 1 到 1000 之间。");
        if (filterText.Length > 256)
            throw new ArgumentOutOfRangeException(nameof(filterText), "筛选文本最多 256 个字符。");
        long offset = checked(((long)pageNumber - 1) * pageSize);

        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        using SqliteTransaction transaction = connection.BeginTransaction(deferred: true);
        string escapedTableName = QuoteIdentifier(tableName);
        string[] columns;
        using (SqliteCommand schemaCommand = connection.CreateCommand())
        {
            schemaCommand.Transaction = transaction;
            schemaCommand.CommandText = $"SELECT * FROM {escapedTableName} LIMIT 0;";
            using SqliteDataReader schemaReader = schemaCommand.ExecuteReader();
            columns = Enumerable.Range(0, schemaReader.FieldCount).Select(schemaReader.GetName).ToArray();
        }
        if (columns.Length == 0)
            throw new InvalidOperationException($"SQLite 表或视图“{tableName}”没有可分页的列。");
        if (columns.Distinct(StringComparer.OrdinalIgnoreCase).Count() != columns.Length)
            throw new InvalidOperationException($"SQLite 表或视图“{tableName}”存在重名列，无法执行安全的列筛选或排序。");

        string? selectedSortColumn = string.IsNullOrWhiteSpace(sortColumn) ? null : ResolvePageColumn(columns, sortColumn, nameof(sortColumn));
        string? selectedFilterColumn = string.IsNullOrEmpty(filterText)
            ? null
            : ResolvePageColumn(columns, filterColumn, nameof(filterColumn));
        string whereClause = selectedFilterColumn is null
            ? string.Empty
            : $" WHERE instr(CAST({QuoteIdentifier(selectedFilterColumn)} AS TEXT), $filterText) > 0";
        string orderClause;
        if (selectedSortColumn is null)
        {
            orderClause = string.Join(", ", Enumerable.Range(1, columns.Length));
        }
        else
        {
            IEnumerable<string> tieBreakers = columns
                .Where(column => !column.Equals(selectedSortColumn, StringComparison.OrdinalIgnoreCase))
                .Select(QuoteIdentifier);
            orderClause = string.Join(", ", new[] { QuoteIdentifier(selectedSortColumn) + (descending ? " DESC" : " ASC") }.Concat(tieBreakers));
        }

        long totalRows;
        using (SqliteCommand countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = $"SELECT COUNT(*) FROM {escapedTableName}{whereClause};";
            if (selectedFilterColumn is not null)
                countCommand.Parameters.AddWithValue("$filterText", filterText);
            totalRows = Convert.ToInt64(countCommand.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }

        using SqliteCommand pageCommand = connection.CreateCommand();
        pageCommand.Transaction = transaction;
        pageCommand.CommandText = $"SELECT * FROM {escapedTableName}{whereClause} ORDER BY {orderClause} LIMIT $pageSize OFFSET $offset;";
        if (selectedFilterColumn is not null)
            pageCommand.Parameters.AddWithValue("$filterText", filterText);
        pageCommand.Parameters.AddWithValue("$pageSize", pageSize);
        pageCommand.Parameters.AddWithValue("$offset", offset);
        return (ReadResult(pageCommand, pageSize), totalRows);
    }

    private static string ResolvePageColumn(IEnumerable<string> columns, string requestedColumn, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(requestedColumn))
            throw new ArgumentException("使用筛选或排序时必须指定列名。", parameterName);
        return columns.FirstOrDefault(column => column.Equals(requestedColumn, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"SQLite 表格中不存在列“{requestedColumn}”。", parameterName);
    }

    public static void ValidateTableEditable(string databasePath, string tableName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        _ = GetEditablePrimaryKey(connection, tableName);
    }

    public static int ApplyTableChanges(string databasePath, string tableName, DataTable table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ArgumentNullException.ThrowIfNull(table);
        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        (string[] columnNames, string primaryKey) = GetEditablePrimaryKey(connection, tableName);
        if (table.Columns.Count != columnNames.Length || columnNames.Where((name, index) =>
            !table.Columns[index].ColumnName.Equals(name, StringComparison.OrdinalIgnoreCase)).Any())
            throw new InvalidOperationException("数据表格列结构与 SQLite 表结构不一致；请重新加载后再提交。");
        if (table.Rows.Cast<DataRow>().Any(row => row.RowState == DataRowState.Added))
            throw new InvalidOperationException("表格编辑不支持新增行；请使用参数化 INSERT 或 CSV 导入。");

        string escapedTableName = QuoteIdentifier(tableName);
        string escapedPrimaryKey = QuoteIdentifier(primaryKey);
        string[] updateColumns = columnNames.Where(column => !column.Equals(primaryKey, StringComparison.OrdinalIgnoreCase)).ToArray();
        DataRow[] changedRows = table.Rows.Cast<DataRow>()
            .Where(row => row.RowState is DataRowState.Modified or DataRowState.Deleted)
            .ToArray();
        if (changedRows.Any(row => row.RowState == DataRowState.Modified && updateColumns.Length == 0))
            throw new InvalidOperationException("只有主键列的表不支持编辑。");

        using SqliteTransaction transaction = connection.BeginTransaction();
        int affectedRows = 0;
        foreach (DataRow row in changedRows)
        {
            object originalKey = row[primaryKey, DataRowVersion.Original];
            using (SqliteCommand checkCommand = connection.CreateCommand())
            {
                checkCommand.Transaction = transaction;
                checkCommand.CommandText = $"SELECT * FROM {escapedTableName} WHERE {escapedPrimaryKey} = $key;";
                checkCommand.Parameters.AddWithValue("$key", originalKey);
                using SqliteDataReader reader = checkCommand.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("记录已在数据库中被删除；本次表格提交已回滚，请撤销并重新加载。");
                for (int ordinal = 0; ordinal < columnNames.Length; ordinal++)
                {
                    object expected = row[columnNames[ordinal], DataRowVersion.Original];
                    object actual = reader.GetValue(ordinal);
                    if (!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(expected, actual))
                        throw new InvalidOperationException("记录已在数据库中被其他操作修改；本次表格提交已回滚，请撤销并重新加载。");
                }
            }

            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            if (row.RowState == DataRowState.Deleted)
            {
                command.CommandText = $"DELETE FROM {escapedTableName} WHERE {escapedPrimaryKey} = $key;";
                command.Parameters.AddWithValue("$key", row[primaryKey, DataRowVersion.Original]);
            }
            else
            {
                object currentKey = row[primaryKey, DataRowVersion.Current];
                if (!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(originalKey, currentKey))
                    throw new InvalidOperationException("主键不可编辑；请撤销修改后重试。");

                string setClause = string.Join(", ", updateColumns.Select((column, index) => $"{QuoteIdentifier(column)} = $v{index}"));
                command.CommandText = $"UPDATE {escapedTableName} SET {setClause} WHERE {escapedPrimaryKey} = $key;";
                command.Parameters.AddWithValue("$key", originalKey);
                for (int index = 0; index < updateColumns.Length; index++)
                {
                    object value = row[updateColumns[index], DataRowVersion.Current];
                    command.Parameters.AddWithValue($"$v{index}", value is DBNull ? DBNull.Value : value);
                }
            }

            int changed = command.ExecuteNonQuery();
            if (changed != 1)
                throw new InvalidOperationException("记录未能更新；本次表格提交已回滚，请检查数据库约束并重新加载。");
            affectedRows += changed;
        }

        transaction.Commit();
        table.AcceptChanges();
        return affectedRows;
    }

    public static IReadOnlyList<string[]> ExportTableCsv(string databasePath, string tableName, int maxRows = 10000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        if (maxRows is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "CSV row limit must be between 1 and 10000.");

        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        string escapedTableName = tableName.Replace("\"", "\"\"", StringComparison.Ordinal);
        bool isTable;
        using (SqliteCommand typeCommand = connection.CreateCommand())
        {
            typeCommand.CommandText = "SELECT type FROM sqlite_schema WHERE name = $name COLLATE NOCASE LIMIT 1;";
            typeCommand.Parameters.AddWithValue("$name", tableName);
            string? type = typeCommand.ExecuteScalar() as string;
            if (type is not ("table" or "view"))
                throw new InvalidOperationException($"SQLite 表或视图“{tableName}”不存在。");
            isTable = type == "table";
        }

        var columns = new List<(string Name, string Type, int PrimaryKeyOrder)>();
        using (SqliteCommand columnsCommand = connection.CreateCommand())
        {
            columnsCommand.CommandText = $"PRAGMA table_info(\"{escapedTableName}\");";
            using SqliteDataReader columnReader = columnsCommand.ExecuteReader();
            while (columnReader.Read())
                columns.Add((columnReader.GetString(1), columnReader.GetString(2), columnReader.GetInt32(5)));
        }

        bool hasGeneratedIntegerPrimaryKey = isTable && columns.Count(column => column.PrimaryKeyOrder > 0) == 1 &&
            columns.Any(column => column.PrimaryKeyOrder > 0 && column.Type.Trim().Equals("INTEGER", StringComparison.OrdinalIgnoreCase));
        var exportColumns = columns
            .Where(column => !hasGeneratedIntegerPrimaryKey || column.PrimaryKeyOrder == 0)
            .Select(column => column.Name)
            .ToArray();
        if (exportColumns.Length == 0)
            throw new InvalidOperationException("该表没有可导出的非自增列。");

        string selectColumns = string.Join(", ", exportColumns.Select(column => $"\"{column.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {selectColumns} FROM \"{escapedTableName}\" LIMIT $maxRows;";
        command.Parameters.AddWithValue("$maxRows", maxRows);
        using SqliteDataReader reader = command.ExecuteReader();
        var rows = new List<string[]> { exportColumns };
        while (reader.Read())
        {
            var values = new string[reader.FieldCount];
            for (int ordinal = 0; ordinal < reader.FieldCount; ordinal++)
            {
                object value = reader.GetValue(ordinal);
                if (value is byte[])
                    throw new InvalidOperationException("CSV 导出不支持 SQLite BLOB 字段，避免二进制数据被静默转换或损坏。");
                values[ordinal] = value is DBNull ? string.Empty : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            }
            rows.Add(values);
        }
        return rows;
    }

    public static int ImportTableCsv(string databasePath, string tableName, IEnumerable csvRows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ArgumentNullException.ThrowIfNull(csvRows);
        var rows = new List<string[]>();
        foreach (object? rowValue in csvRows)
        {
            if (rows.Count == 10001)
                throw new ArgumentOutOfRangeException(nameof(csvRows), "CSV 导入最多允许 10000 条数据记录。");
            if (rowValue is not IEnumerable fields || rowValue is string)
                throw new ArgumentException("CSV 每一行必须是字段集合。", nameof(csvRows));
            var values = new List<string>();
            foreach (object? field in fields)
            {
                if (field is not string text)
                    throw new ArgumentException("CSV 字段必须是文本。", nameof(csvRows));
                values.Add(text);
            }
            rows.Add(values.ToArray());
        }
        if (rows.Count == 0)
            return 0;

        string[] headers = rows[0];
        if (headers.Length == 0 || headers.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("CSV 首行必须包含非空列名。", nameof(csvRows));
        if (rows.Skip(1).Any(row => row.Length != headers.Length))
            throw new ArgumentException("CSV 每条数据记录的字段数必须与首行列名一致。", nameof(csvRows));

        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        string escapedTableName = tableName.Replace("\"", "\"\"", StringComparison.Ordinal);
        bool isTable;
        using (SqliteCommand typeCommand = connection.CreateCommand())
        {
            typeCommand.CommandText = "SELECT type FROM sqlite_schema WHERE name = $name COLLATE NOCASE LIMIT 1;";
            typeCommand.Parameters.AddWithValue("$name", tableName);
            isTable = string.Equals(typeCommand.ExecuteScalar() as string, "table", StringComparison.Ordinal);
        }
        if (!isTable)
            throw new InvalidOperationException($"SQLite 表“{tableName}”不存在，CSV 导入不支持写入视图。");

        var schemaColumns = new List<(string Name, string Type, int PrimaryKeyOrder)>();
        using (SqliteCommand columnsCommand = connection.CreateCommand())
        {
            columnsCommand.CommandText = $"PRAGMA table_info(\"{escapedTableName}\");";
            using SqliteDataReader columnReader = columnsCommand.ExecuteReader();
            while (columnReader.Read())
                schemaColumns.Add((columnReader.GetString(1), columnReader.GetString(2), columnReader.GetInt32(5)));
        }
        if (schemaColumns.Count == 0)
            throw new InvalidOperationException($"SQLite 表“{tableName}”不存在或没有可写列。");

        bool hasGeneratedIntegerPrimaryKey = schemaColumns.Count(column => column.PrimaryKeyOrder > 0) == 1 &&
            schemaColumns.Any(column => column.PrimaryKeyOrder > 0 && column.Type.Trim().Equals("INTEGER", StringComparison.OrdinalIgnoreCase));
        if (hasGeneratedIntegerPrimaryKey && headers.Any(header => schemaColumns.Any(column =>
            column.PrimaryKeyOrder > 0 && column.Name.Equals(header, StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("CSV 不应包含 INTEGER 主键列；该列由 SQLite 自动生成。", nameof(csvRows));

        var mappedColumns = new List<string>(headers.Length);
        var seenHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string header in headers)
        {
            if (!seenHeaders.Add(header))
                throw new ArgumentException($"CSV 列名“{header}”重复。", nameof(csvRows));
            string? actualName = schemaColumns.FirstOrDefault(column => column.Name.Equals(header, StringComparison.OrdinalIgnoreCase)).Name;
            if (actualName is null)
                throw new ArgumentException($"CSV 列“{header}”不属于 SQLite 表“{tableName}”。", nameof(csvRows));
            mappedColumns.Add(actualName);
        }

        string quotedColumns = string.Join(", ", mappedColumns.Select(column => $"\"{column.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));
        string placeholders = string.Join(", ", Enumerable.Range(0, headers.Length).Select(index => $"$p{index}"));
        using SqliteTransaction transaction = connection.BeginTransaction();
        foreach (string[] row in rows.Skip(1))
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"INSERT INTO \"{escapedTableName}\" ({quotedColumns}) VALUES ({placeholders});";
            for (int index = 0; index < row.Length; index++)
                command.Parameters.AddWithValue($"$p{index}", row[index]);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        return rows.Count - 1;
    }

    public static DataTable ExecuteReadOnlyQuery(string databasePath, string query, int maxRows = 500) =>
        ExecuteParameterizedReadOnlyQuery(databasePath, query, Array.Empty<object?>(), maxRows);

    public static DataTable ExecuteParameterizedReadOnlyQuery(
        string databasePath,
        string query,
        IReadOnlyList<object?> parameters,
        int maxRows = 500)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentNullException.ThrowIfNull(parameters);
        if (maxRows is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "Row limit must be between 1 and 10000.");
        ValidateReadOnlyQuery(query);

        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = query;
        AddParameters(command, parameters);
        return ReadResult(command, maxRows);
    }

    public static int ExecuteNonQuery(string databasePath, string commandText, IReadOnlyList<object?>? parameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandText);
        ValidateMutationCommand(commandText);

        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        AddParameters(command, parameters ?? Array.Empty<object?>());
        return command.ExecuteNonQuery();
    }

    public static object? ExecuteScalar(string databasePath, string query, IReadOnlyList<object?>? parameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ValidateReadOnlyQuery(query);

        using SqliteConnection connection = OpenReadOnlyConnection(databasePath);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = query;
        AddParameters(command, parameters ?? Array.Empty<object?>());
        return command.ExecuteScalar();
    }

    public static IReadOnlyList<int> ExecuteTransaction(
        string databasePath,
        IEnumerable commandTexts,
        IEnumerable? parameterSets = null)
    {
        ArgumentNullException.ThrowIfNull(commandTexts);
        var commands = new List<string>();
        foreach (object? item in commandTexts)
        {
            if (item is not string commandText || string.IsNullOrWhiteSpace(commandText))
                throw new ArgumentException("Every transaction command must be a non-empty SQL string.", nameof(commandTexts));
            if (commands.Count == 1000)
                throw new ArgumentOutOfRangeException(nameof(commandTexts), "A transaction must contain between 1 and 1000 commands.");
            ValidateMutationCommand(commandText);
            if (ContainsMultipleStatements(commandText))
                throw new InvalidOperationException("Each transaction item must contain exactly one SQL statement.");
            commands.Add(commandText);
        }
        if (commands.Count == 0)
            throw new ArgumentOutOfRangeException(nameof(commandTexts), "A transaction must contain between 1 and 1000 commands.");

        var parametersByCommand = new List<IReadOnlyList<object?>>();
        if (parameterSets is not null)
        {
            foreach (object? parameterSet in parameterSets)
            {
                if (parameterSet is not IEnumerable parameters || parameterSet is string)
                    throw new ArgumentException("Each transaction parameter set must be a parameter array.", nameof(parameterSets));
                parametersByCommand.Add(parameters.Cast<object?>().ToArray());
            }
        }
        if (parametersByCommand.Count != 0 && parametersByCommand.Count != commands.Count)
            throw new ArgumentException("Parameter-set count must be zero or match the command count.", nameof(parameterSets));

        using SqliteConnection connection = OpenReadWriteConnection(databasePath);
        using SqliteTransaction transaction = connection.BeginTransaction();
        var affectedRows = new int[commands.Count];
        for (int index = 0; index < commands.Count; index++)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = commands[index];
            if (parametersByCommand.Count > 0)
                AddParameters(command, parametersByCommand[index]);
            affectedRows[index] = command.ExecuteNonQuery();
        }
        transaction.Commit();
        return affectedRows;
    }

    private static bool ContainsMultipleStatements(string sql)
    {
        char quote = '\0';
        bool hasTerminator = false;
        for (int index = 0; index < sql.Length; index++)
        {
            char current = sql[index];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    if (index + 1 < sql.Length && sql[index + 1] == quote)
                    {
                        index++;
                        continue;
                    }
                    quote = '\0';
                }
                continue;
            }

            if (current is '\'' or '"' or '`')
            {
                quote = current;
                continue;
            }
            if (current == '[')
            {
                int closingBracket = sql.IndexOf(']', index + 1);
                if (closingBracket < 0) return false;
                index = closingBracket;
                continue;
            }
            if (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-')
            {
                int lineEnd = sql.IndexOfAny(['\r', '\n'], index + 2);
                if (lineEnd < 0) return hasTerminator;
                index = lineEnd;
                continue;
            }
            if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                int commentEnd = sql.IndexOf("*/", index + 2, StringComparison.Ordinal);
                if (commentEnd < 0) return false;
                index = commentEnd + 1;
                continue;
            }
            if (current != ';')
            {
                if (hasTerminator && !char.IsWhiteSpace(current)) return true;
                continue;
            }

            if (hasTerminator) return true;
            hasTerminator = true;
        }
        return quote != '\0';
    }

    private static (string[] ColumnNames, string PrimaryKey) GetEditablePrimaryKey(SqliteConnection connection, string tableName)
    {
        string escapedTableName = QuoteIdentifier(tableName);
        using (SqliteCommand typeCommand = connection.CreateCommand())
        {
            typeCommand.CommandText = "SELECT type FROM sqlite_schema WHERE name = $name COLLATE NOCASE LIMIT 1;";
            typeCommand.Parameters.AddWithValue("$name", tableName);
            if (!string.Equals(typeCommand.ExecuteScalar() as string, "table", StringComparison.Ordinal))
                throw new InvalidOperationException($"只能编辑真实 SQLite 表；“{tableName}”不存在或是视图。");
        }

        var columns = new List<(string Name, int PrimaryKeyOrder)>();
        using (SqliteCommand columnsCommand = connection.CreateCommand())
        {
            columnsCommand.CommandText = $"PRAGMA table_info({escapedTableName});";
            using SqliteDataReader reader = columnsCommand.ExecuteReader();
            while (reader.Read())
                columns.Add((reader.GetString(1), reader.GetInt32(5)));
        }
        var primaryKeys = columns.Where(column => column.PrimaryKeyOrder > 0).OrderBy(column => column.PrimaryKeyOrder).ToArray();
        if (primaryKeys.Length != 1)
            throw new InvalidOperationException("可编辑表格必须具有且仅具有一个主键列。");
        return (columns.Select(column => column.Name).ToArray(), primaryKeys[0].Name);
    }

    private static string QuoteIdentifier(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static void AddParameters(SqliteCommand command, IReadOnlyList<object?> parameters)
    {
        for (int index = 0; index < parameters.Count; index++)
            command.Parameters.AddWithValue($"$p{index}", parameters[index] ?? DBNull.Value);
    }

    private static void ValidateReadOnlyQuery(string query)
    {
        string firstKeyword = GetFirstKeyword(query);
        if (!string.Equals(firstKeyword, "SELECT", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(firstKeyword, "WITH", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(firstKeyword, "EXPLAIN", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("仅允许执行 SELECT、WITH 或 EXPLAIN 查询。");
    }

    private static void ValidateMutationCommand(string commandText)
    {
        string firstKeyword = GetFirstKeyword(commandText).ToUpperInvariant();
        if (firstKeyword is not ("INSERT" or "UPDATE" or "DELETE" or "REPLACE" or "CREATE" or "ALTER" or "DROP"))
            throw new InvalidOperationException("只允许执行 INSERT、UPDATE、DELETE、REPLACE、CREATE、ALTER 或 DROP 命令。");
    }

    private static string GetFirstKeyword(string sql) =>
        sql.TrimStart().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    private static DataTable ReadResult(SqliteCommand command, int maxRows)
    {
        using SqliteDataReader reader = command.ExecuteReader();
        var table = new DataTable();
        for (int ordinal = 0; ordinal < reader.FieldCount; ordinal++)
        {
            string columnName = reader.GetName(ordinal);
            if (string.IsNullOrEmpty(columnName))
                columnName = $"Column{ordinal + 1}";
            string uniqueName = columnName;
            int suffix = 2;
            while (table.Columns.Contains(uniqueName))
                uniqueName = $"{columnName}_{suffix++}";
            table.Columns.Add(uniqueName, typeof(object));
        }

        int rowCount = 0;
        while (rowCount < maxRows && reader.Read())
        {
            object[] values = new object[reader.FieldCount];
            reader.GetValues(values);
            table.Rows.Add(values);
            rowCount++;
        }
        table.AcceptChanges();
        return table;
    }

    private static SqliteConnection OpenReadWriteConnection(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string fullPath = Path.GetFullPath(databasePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("SQLite database file was not found; create it before executing commands.", fullPath);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            ForeignKeys = true,
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout = 5000; PRAGMA synchronous = NORMAL; PRAGMA wal_autocheckpoint = 1000;";
        command.ExecuteNonQuery();
        return connection;
    }

    private static SqliteConnection OpenReadOnlyConnection(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string fullPath = Path.GetFullPath(databasePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("SQLite database file was not found.", fullPath);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            ForeignKeys = true,
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout = 5000; PRAGMA query_only = ON;";
        command.ExecuteNonQuery();
        return connection;
    }
}
