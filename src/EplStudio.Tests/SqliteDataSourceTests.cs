using EplStudio.Language.Ast;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Database;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EplStudio.Tests;

public sealed class SqliteDataSourceTests
{
    [Fact]
    public void CreateDatabase_CreatesEmptyDatabaseWithoutOverwritingExistingFile()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"eplstudio-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.CreateDatabase(databasePath);

            Assert.True(File.Exists(databasePath));
            Assert.Empty(SqliteDataSource.GetTableNames(databasePath));
            var builder = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false };
            using (var connection = new SqliteConnection(builder.ToString()))
            {
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE Existing (Id INTEGER PRIMARY KEY);";
                command.ExecuteNonQuery();
            }

            Assert.Throws<IOException>(() => SqliteDataSource.CreateDatabase(databasePath));
            Assert.Equal(new[] { "Existing" }, SqliteDataSource.GetTableNames(databasePath));
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    [Fact]
    public void ExecuteNonQuery_EnforcesForeignKeyConstraints()
    {
        string databasePath = CreateDatabase();
        try
        {
            SqliteDataSource.ExecuteNonQuery(databasePath, "CREATE TABLE ParentRecords (Id INTEGER PRIMARY KEY);");
            SqliteDataSource.ExecuteNonQuery(databasePath,
                "CREATE TABLE ChildRecords (ParentId INTEGER NOT NULL REFERENCES ParentRecords(Id));");

            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteNonQuery(
                databasePath,
                "INSERT INTO ChildRecords (ParentId) VALUES ($p0);",
                new object?[] { 999 }));
            Assert.Equal(0L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM ChildRecords;"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void BackupDatabase_CreatesConsistentSnapshotAndNeverOverwrites()
    {
        string databasePath = CreateDatabase();
        string backupPath = Path.Combine(Path.GetTempPath(), $"eplstudio-backup-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.BackupDatabase(databasePath, backupPath);

            Assert.True(File.Exists(backupPath));
            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(backupPath, "SELECT COUNT(*) FROM Items;"));
            Assert.Equal(new[] { "Items" }, SqliteDataSource.GetTableNames(backupPath));
            Assert.Throws<IOException>(() => SqliteDataSource.BackupDatabase(databasePath, backupPath));
            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(backupPath, "SELECT COUNT(*) FROM Items;"));
            Assert.Throws<ArgumentException>(() => SqliteDataSource.BackupDatabase(databasePath, databasePath));
        }
        finally
        {
            File.Delete(databasePath);
            if (File.Exists(backupPath)) File.Delete(backupPath);
        }
    }

    [Fact]
    public void RestoreDatabaseCopy_CreatesVerifiedCopyWithoutReplacingSourceOrExistingDestination()
    {
        string databasePath = CreateDatabase();
        string backupPath = Path.Combine(Path.GetTempPath(), $"eplstudio-backup-{Guid.NewGuid():N}.sqlite");
        string restoredPath = Path.Combine(Path.GetTempPath(), $"eplstudio-restored-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.BackupDatabase(databasePath, backupPath);
            SqliteDataSource.ExecuteNonQuery(databasePath, "INSERT INTO Items (Name) VALUES ('newer source row');");

            SqliteDataSource.RestoreDatabaseCopy(backupPath, restoredPath);

            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(restoredPath, "SELECT COUNT(*) FROM Items;"));
            Assert.Equal(4L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
            Assert.Throws<IOException>(() => SqliteDataSource.RestoreDatabaseCopy(backupPath, restoredPath));
            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(restoredPath, "SELECT COUNT(*) FROM Items;"));
            Assert.Throws<ArgumentException>(() => SqliteDataSource.RestoreDatabaseCopy(backupPath, backupPath));
        }
        finally
        {
            File.Delete(databasePath);
            if (File.Exists(backupPath)) File.Delete(backupPath);
            if (File.Exists(restoredPath)) File.Delete(restoredPath);
        }
    }

    [Fact]
    public void RestoreDatabaseCopy_RejectsCorruptBackupAndDoesNotPublishDestination()
    {
        string corruptPath = Path.Combine(Path.GetTempPath(), $"eplstudio-corrupt-backup-{Guid.NewGuid():N}.sqlite");
        string restoredPath = Path.Combine(Path.GetTempPath(), $"eplstudio-rejected-restored-{Guid.NewGuid():N}.sqlite");
        try
        {
            File.WriteAllBytes(corruptPath, new byte[] { 1, 2, 3, 4, 5 });

            Assert.ThrowsAny<Exception>(() => SqliteDataSource.RestoreDatabaseCopy(corruptPath, restoredPath));
            Assert.False(File.Exists(restoredPath));
        }
        finally
        {
            if (File.Exists(corruptPath)) File.Delete(corruptPath);
            if (File.Exists(restoredPath)) File.Delete(restoredPath);
        }
    }

    [Fact]
    public void ValidateDatabaseIntegrity_AcceptsValidDatabaseAndRejectsCorruption()
    {
        string databasePath = CreateDatabase();
        string corruptPath = Path.Combine(Path.GetTempPath(), $"eplstudio-corrupt-{Guid.NewGuid():N}.sqlite");
        try
        {
            SqliteDataSource.ValidateDatabaseIntegrity(databasePath);

            File.WriteAllBytes(corruptPath, new byte[] { 1, 2, 3, 4, 5 });
            Assert.ThrowsAny<Exception>(() => SqliteDataSource.ValidateDatabaseIntegrity(corruptPath));
        }
        finally
        {
            File.Delete(databasePath);
            if (File.Exists(corruptPath)) File.Delete(corruptPath);
        }
    }

    [Fact]
    public void ReadTablePage_ReturnsDeterministicPagesAndConsistentTotalForTablesAndViews()
    {
        string databasePath = CreateDatabase();
        try
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString()))
            {
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "CREATE VIEW ItemNames AS SELECT Name FROM Items;";
                command.ExecuteNonQuery();
            }

            (System.Data.DataTable firstPage, long totalRows) = SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 2);
            (System.Data.DataTable secondPage, long secondPageTotal) = SqliteDataSource.ReadTablePage(databasePath, "Items", 2, 2);
            (System.Data.DataTable emptyPage, long emptyPageTotal) = SqliteDataSource.ReadTablePage(databasePath, "Items", 3, 2);
            (System.Data.DataTable viewPage, long viewTotal) = SqliteDataSource.ReadTablePage(databasePath, "ItemNames", 2, 2);

            Assert.Equal(3, totalRows);
            Assert.Equal(totalRows, secondPageTotal);
            Assert.Equal(totalRows, emptyPageTotal);
            Assert.Equal(3, viewTotal);
            Assert.Equal(new long[] { 1, 2 }, firstPage.Rows.Cast<System.Data.DataRow>().Select(row => (long)row["Id"]));
            Assert.Equal(new long[] { 3 }, secondPage.Rows.Cast<System.Data.DataRow>().Select(row => (long)row["Id"]));
            Assert.Empty(emptyPage.Rows);
            Assert.Equal(new[] { "third" }, viewPage.Rows.Cast<System.Data.DataRow>().Select(row => (string)row["Name"]));

            Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 0, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 1001));
            Assert.Empty(SqliteDataSource.ReadTablePage(databasePath, "Items", int.MaxValue, 1000).Table.Rows);

            (System.Data.DataTable filteredPage, long filteredTotal) = SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, "Name", descending: true, "Name", "fir");
            (System.Data.DataTable injectedPage, long injectedTotal) = SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, "Name", descending: false, "Name", "' OR 1=1 --");
            (System.Data.DataTable allSortedPage, long allSortedTotal) = SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, "Name", descending: true, string.Empty, string.Empty);

            Assert.Equal(1, filteredTotal);
            Assert.Equal(new[] { "first" }, filteredPage.Rows.Cast<System.Data.DataRow>().Select(row => (string)row["Name"]));
            Assert.Equal(0, injectedTotal);
            Assert.Empty(injectedPage.Rows);
            Assert.Equal(3, allSortedTotal);
            Assert.Equal(new[] { "third", "second", "first" }, allSortedPage.Rows.Cast<System.Data.DataRow>().Select(row => (string)row["Name"]));
            Assert.Throws<ArgumentException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, "Missing", false, string.Empty, string.Empty));
            Assert.Throws<ArgumentException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, string.Empty, false, "Missing", "value"));
            Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDataSource.ReadTablePage(databasePath, "Items", 1, 10, string.Empty, false, "Name", new string('x', 257)));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ReadTable_MarksLoadedRowsAsUnchangedForExplicitEditing()
    {
        string databasePath = CreateDatabase();
        try
        {
            var table = SqliteDataSource.ReadTable(databasePath, "Items");

            Assert.All(table.Rows.Cast<System.Data.DataRow>(), row => Assert.Equal(System.Data.DataRowState.Unchanged, row.RowState));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyTableChanges_CommitsUpdatesAndDeletesAtomically()
    {
        string databasePath = CreateDatabase();
        try
        {
            var table = SqliteDataSource.ReadTable(databasePath, "Items");
            table.Rows[0]["Name"] = "updated";
            table.Rows[1].Delete();

            int affectedRows = SqliteDataSource.ApplyTableChanges(databasePath, "Items", table);

            Assert.Equal(2, affectedRows);
            Assert.Equal(2L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
            Assert.Equal("updated", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 1;"));
            Assert.All(table.Rows.Cast<System.Data.DataRow>(), row => Assert.Equal(System.Data.DataRowState.Unchanged, row.RowState));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyTableChanges_RollsBackAllChangesAndRetainsPendingEditsOnFailure()
    {
        string databasePath = CreateDatabase();
        try
        {
            SqliteDataSource.ExecuteNonQuery(databasePath, "CREATE UNIQUE INDEX UX_Items_Name ON Items(Name);");
            var table = SqliteDataSource.ReadTable(databasePath, "Items");
            table.Rows[0]["Name"] = "duplicate";
            table.Rows[1]["Name"] = "duplicate";

            Assert.Throws<SqliteException>(() => SqliteDataSource.ApplyTableChanges(databasePath, "Items", table));

            Assert.Equal("first", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 1;"));
            Assert.Equal("second", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 2;"));
            Assert.Equal(System.Data.DataRowState.Modified, table.Rows[0].RowState);
            Assert.Equal(System.Data.DataRowState.Modified, table.Rows[1].RowState);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyTableChanges_RejectsStaleRowsWithoutOverwritingConcurrentEdits()
    {
        string databasePath = CreateDatabase();
        try
        {
            var table = SqliteDataSource.ReadTable(databasePath, "Items");
            table.Rows[0]["Name"] = "local edit";
            SqliteDataSource.ExecuteNonQuery(databasePath, "UPDATE Items SET Name = $p0 WHERE Id = $p1;", new object?[] { "external edit", 1 });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                () => SqliteDataSource.ApplyTableChanges(databasePath, "Items", table));

            Assert.Contains("其他操作修改", exception.Message);
            Assert.Equal("external edit", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 1;"));
            Assert.Equal(System.Data.DataRowState.Modified, table.Rows[0].RowState);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyTableChanges_RejectsPrimaryKeyEdits()
    {
        string databasePath = CreateDatabase();
        try
        {
            var table = SqliteDataSource.ReadTable(databasePath, "Items");
            table.Rows[0]["Id"] = 99L;

            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ApplyTableChanges(databasePath, "Items", table));

            Assert.Equal("first", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 1;"));
            Assert.Null(SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 99;"));
            Assert.Equal(System.Data.DataRowState.Modified, table.Rows[0].RowState);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ValidateTableEditable_RejectsTablesWithoutASinglePrimaryKey()
    {
        string databasePath = CreateDatabase();
        try
        {
            SqliteDataSource.ExecuteNonQuery(databasePath, "CREATE TABLE NoKey (Value TEXT);");
            SqliteDataSource.ExecuteNonQuery(databasePath, "CREATE TABLE CompositeKey (A INTEGER, B INTEGER, PRIMARY KEY (A, B));");
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ValidateTableEditable(databasePath, "NoKey"));
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ValidateTableEditable(databasePath, "CompositeKey"));
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ValidateTableEditable(databasePath, "Missing"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ReadTable_ReturnsRowsAndHonorsLimit()
    {
        string databasePath = CreateDatabase();
        try
        {
            IReadOnlyList<string> tables = SqliteDataSource.GetTableNames(databasePath);
            var rows = SqliteDataSource.ReadTable(databasePath, "Items", maxRows: 2);

            Assert.Contains("Items", tables);
            Assert.Equal(2, rows.Rows.Count);
            Assert.Equal("first", rows.Rows[0]["Name"]);
            Assert.Equal("second", rows.Rows[1]["Name"]);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ExecuteNonQueryAndParameterizedQueries_SupportCrudWithoutValueInterpolation()
    {
        string databasePath = CreateDatabase();
        const string injectionText = "x'); DROP TABLE Items; --";
        try
        {
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath, "INSERT INTO Items (Name) VALUES ($p0);", new object?[] { injectionText }));
            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath, "UPDATE Items SET Name = $p0 WHERE Id = $p1;", new object?[] { "updated", 1 }));
            Assert.Equal("updated", SqliteDataSource.ExecuteScalar(
                databasePath, "SELECT Name FROM Items WHERE Id = $p0;", new object?[] { 1 }));

            var matchedRows = SqliteDataSource.ExecuteParameterizedReadOnlyQuery(
                databasePath, "SELECT Name FROM Items WHERE Name = $p0;", new object?[] { injectionText });
            Assert.Single(matchedRows.Rows);
            Assert.Equal(injectionText, matchedRows.Rows[0]["Name"]);
            Assert.Equal(4L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));

            Assert.Equal(1, SqliteDataSource.ExecuteNonQuery(
                databasePath, "DELETE FROM Items WHERE Id = $p0;", new object?[] { 1 }));
            Assert.Equal(3, SqliteDataSource.ReadTable(databasePath, "Items").Rows.Count);
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ExecuteNonQuery(databasePath, "SELECT 1;"));
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ExecuteNonQuery(
                databasePath, "WITH selected AS (SELECT 1) DELETE FROM Items;"));
            Assert.Throws<FileNotFoundException>(() => SqliteDataSource.ExecuteNonQuery(
                Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.sqlite"), "DELETE FROM Items;"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyMigrations_TracksVersionsAndIsIdempotent()
    {
        string databasePath = CreateDatabase();
        try
        {
            int schemaVersion = SqliteDataSource.ApplyMigrations(databasePath, new[]
            {
                "CREATE TABLE MigrationLog (Id INTEGER PRIMARY KEY);",
                "ALTER TABLE MigrationLog ADD COLUMN Description TEXT;",
            });

            Assert.Equal(2, schemaVersion);
            Assert.Equal(2, SqliteDataSource.ApplyMigrations(databasePath, new[]
            {
                "CREATE TABLE MigrationLog (Id INTEGER PRIMARY KEY);",
                "ALTER TABLE MigrationLog ADD COLUMN Description TEXT;",
            }));
            Assert.Equal(2, ReadUserVersion(databasePath));
            Assert.Contains("MigrationLog", SqliteDataSource.GetTableNames(databasePath));
            Assert.Equal(2L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM pragma_table_info('MigrationLog');"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyMigrations_RollsBackSchemaAndVersionWhenMigrationFails()
    {
        string databasePath = CreateDatabase();
        try
        {
            Assert.Throws<SqliteException>(() => SqliteDataSource.ApplyMigrations(databasePath, new[]
            {
                "CREATE TABLE MigrationShouldRollback (Id INTEGER PRIMARY KEY);",
                "ALTER TABLE MissingTable ADD COLUMN Value TEXT;",
            }));

            Assert.DoesNotContain("MigrationShouldRollback", SqliteDataSource.GetTableNames(databasePath));
            Assert.Equal(0, ReadUserVersion(databasePath));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ApplyMigrations_RejectsUnsupportedVersionsAndMultipleStatements()
    {
        string databasePath = CreateDatabase();
        try
        {
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ApplyMigrations(databasePath, new[]
            {
                "CREATE TABLE FirstMigration (Id INTEGER); DELETE FROM Items;",
            }));
            SetUserVersion(databasePath, 2);
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ApplyMigrations(databasePath, new[]
            {
                "CREATE TABLE FirstMigration (Id INTEGER);",
            }));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void CsvExportAndImport_ExcludeGeneratedIdAndAppendRowsAtomically()
    {
        string databasePath = CreateDatabase();
        try
        {
            IReadOnlyList<string[]> exported = SqliteDataSource.ExportTableCsv(databasePath, "Items");
            Assert.Equal(new[] { "Name" }, exported[0]);
            Assert.Equal(4, exported.Count);

            int importedCount = SqliteDataSource.ImportTableCsv(databasePath, "Items", new[]
            {
                new[] { "Name" },
                new[] { "from csv, with quotes \"and\" newline\\nsecond line" },
                new[] { "another row" },
            });

            Assert.Equal(2, importedCount);
            Assert.Equal(5L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
            Assert.Equal("from csv, with quotes \"and\" newline\\nsecond line", SqliteDataSource.ExecuteScalar(
                databasePath, "SELECT Name FROM Items WHERE Name = $p0;", new object?[] { "from csv, with quotes \"and\" newline\\nsecond line" }));
            Assert.Equal(6, SqliteDataSource.ExportTableCsv(databasePath, "Items").Count);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void CsvImport_RejectsInvalidSchemaAndRollsBackAllRowsOnConstraintFailure()
    {
        string databasePath = CreateDatabase();
        try
        {
            SqliteDataSource.ExecuteNonQuery(databasePath, "CREATE UNIQUE INDEX UX_Items_Name ON Items(Name);");
            Assert.Throws<ArgumentException>(() => SqliteDataSource.ImportTableCsv(databasePath, "Items", new[]
            {
                new[] { "Name", "Unknown" },
                new[] { "one", "two" },
            }));
            Assert.Throws<ArgumentException>(() => SqliteDataSource.ImportTableCsv(databasePath, "Items", new[]
            {
                new[] { "Name" },
                new[] { "valid row" },
                Array.Empty<string>(),
            }));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ImportTableCsv(databasePath, "Items", new[]
            {
                new[] { "Name" },
                new[] { "would rollback" },
                new[] { "first" },
            }));
            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void EplSqliteCsvCommandsTranspileToRuntimeImportExportApis()
    {
        ProgramNode program = new Parser(new Lexer("变量 导出数据 = SQLite导出CSV(\"data.db\", \"Items\"); 整数 导入行数 = SQLite导入CSV(\"data.db\", \"Items\", 导出数据);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("SqliteDataSource.ExportTableCsv(", generated);
        Assert.Contains("SqliteDataSource.ImportTableCsv(", generated);
    }

    [Fact]
    public void ExecuteTransaction_CommitsAllCommandsOrRollsBackOnFailure()
    {
        string databasePath = CreateDatabase();
        try
        {
            IReadOnlyList<int> affectedRows = SqliteDataSource.ExecuteTransaction(
                databasePath,
                new[] { "INSERT INTO Items (Name) VALUES ($p0);", "UPDATE Items SET Name = $p0 WHERE Id = $p1;" },
                new IReadOnlyList<object?>[]
                {
                    new object?[] { "transactional" },
                    new object?[] { "updated", 4 },
                });

            Assert.Equal(new[] { 1, 1 }, affectedRows);
            Assert.Equal("updated", SqliteDataSource.ExecuteScalar(databasePath, "SELECT Name FROM Items WHERE Id = 4;"));
            Assert.Throws<SqliteException>(() => SqliteDataSource.ExecuteTransaction(
                databasePath,
                new[] { "INSERT INTO Items (Name) VALUES ($p0);", "INSERT INTO MissingTable (Name) VALUES ($p0);" },
                new IReadOnlyList<object?>[]
                {
                    new object?[] { "must rollback" },
                    new object?[] { "failure" },
                }));

            Assert.Equal(4L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
            Assert.Equal(0L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items WHERE Name = $p0;", new object?[] { "must rollback" }));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ExecuteTransaction_RejectsInvalidBatchesBeforeExecutingAndRequiresOneStatementPerItem()
    {
        string databasePath = CreateDatabase();
        try
        {
            Assert.Throws<ArgumentException>(() => SqliteDataSource.ExecuteTransaction(
                databasePath,
                new[] { "INSERT INTO Items (Name) VALUES ($p0);" },
                new IReadOnlyList<object?>[] { new object?[] { "one" }, new object?[] { "extra" } }));
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ExecuteTransaction(
                databasePath, new[] { "INSERT INTO Items (Name) VALUES ('x'); DELETE FROM Items;" }));
            Assert.Throws<InvalidOperationException>(() => SqliteDataSource.ExecuteTransaction(
                databasePath, new[] { "SELECT COUNT(*) FROM Items;" }));
            Assert.Equal(3L, SqliteDataSource.ExecuteScalar(databasePath, "SELECT COUNT(*) FROM Items;"));
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void ExecuteReadOnlyQuery_AllowsSelectAndRejectsWrites()
    {
        string databasePath = CreateDatabase();
        try
        {
            var rows = SqliteDataSource.ExecuteReadOnlyQuery(databasePath, "select COUNT(*) AS Total FROM Items;");

            Assert.Equal(1, rows.Rows.Count);
            Assert.Equal(3L, rows.Rows[0]["Total"]);
            Assert.Throws<InvalidOperationException>(() =>
                SqliteDataSource.ExecuteReadOnlyQuery(databasePath, "DELETE FROM Items;"));
            Assert.Throws<SqliteException>(() =>
                SqliteDataSource.ExecuteReadOnlyQuery(databasePath, "WITH selected AS (SELECT 1) DELETE FROM Items;"));
            Assert.Equal(3, SqliteDataSource.ReadTable(databasePath, "Items").Rows.Count);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void EplSqliteBackupAndRestoreCommandsTranspileToRuntimeDatabaseCopyApis()
    {
        ProgramNode program = new Parser(new Lexer("SQLite备份数据库(\"data.db\", \"data-backup.db\"); SQLite校验数据库完整性(\"data-backup.db\"); SQLite恢复为副本(\"data-backup.db\", \"data-restored.db\");").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("SqliteDataSource.BackupDatabase(", generated);
        Assert.Contains("SqliteDataSource.ValidateDatabaseIntegrity(", generated);
        Assert.Contains("SqliteDataSource.RestoreDatabaseCopy(", generated);
    }

    [Fact]
    public void EplSqliteCommandsTranspileToParameterizedRuntimeCalls()
    {
        ProgramNode program = new Parser(new Lexer("变量 参数 = [\"设备 A\", 7]; 变量 受影响 = SQLite执行SQL(\"data.db\", \"INSERT INTO Items (Name, Qty) VALUES ($p0, $p1)\", 参数); 变量 记录数 = SQLite查询单值(\"data.db\", \"SELECT COUNT(*) FROM Items\");").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("SqliteDataSource.ExecuteNonQuery(", generated);
        Assert.Contains("SqliteDataSource.ExecuteScalar(", generated);
        Assert.Contains("参数", generated);
        Assert.DoesNotContain("String.Format", generated);
    }

    [Fact]
    public void EplSqliteTransactionCommandTranspilesToRuntimeTransactionApi()
    {
        ProgramNode program = new Parser(new Lexer("文本[] 命令 = [\"INSERT INTO Items (Name) VALUES ($p0)\", \"UPDATE Items SET Name = $p0 WHERE Id = $p1\"]; 变量 参数集 = [[\"设备 A\"], [\"设备 B\", 7]]; 变量 影响行数 = SQLite执行事务(\"data.db\", 命令, 参数集);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("SqliteDataSource.ExecuteTransaction(", generated);
        Assert.Contains("命令", generated);
        Assert.Contains("参数集", generated);
    }

    [Fact]
    public void EplSqliteMigrationCommandTranspilesToRuntimeMigrationApi()
    {
        ProgramNode program = new Parser(new Lexer("文本[] 迁移 = [\"CREATE TABLE Items (Id INTEGER PRIMARY KEY)\"]; 整数 版本 = SQLite执行迁移(\"data.db\", 迁移);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("SqliteDataSource.ApplyMigrations(", generated);
        Assert.Contains("迁移", generated);
    }

    private static int ReadUserVersion(string databasePath)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false };
        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void SetUserVersion(string databasePath, int version)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false };
        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"PRAGMA user_version = {version};";
        command.ExecuteNonQuery();
    }

    private static string CreateDatabase()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"eplstudio-{Guid.NewGuid():N}.sqlite");
        var builder = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false };
        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Items (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL); INSERT INTO Items (Name) VALUES ('first'), ('second'), ('third');";
        command.ExecuteNonQuery();
        return databasePath;
    }
}
