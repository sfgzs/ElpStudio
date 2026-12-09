using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime.Database;
using Xunit;

namespace EplStudio.Tests;

public sealed class DatabaseConnectionProfileTests
{
    [Fact]
    public void Validate_AcceptsSupportedProvidersAndBuildsRedactedProfile()
    {
        string mysqlSecretPath = Path.Combine(Path.GetTempPath(), $"epl-mysql-{Guid.NewGuid():N}.bin");
        string sqlServerSecretPath = Path.Combine(Path.GetTempPath(), $"epl-sqlserver-{Guid.NewGuid():N}.bin");
        try
        {
        File.WriteAllBytes(mysqlSecretPath, new byte[] { 1, 2, 3 });
        File.WriteAllBytes(sqlServerSecretPath, new byte[] { 1, 2, 3 });
        DatabaseConnectionProfile mysql = DatabaseConnectionProfile.Validate(
            "MySQL", "db.example.test", 3306, "inventory", "app", mysqlSecretPath, true, 5000);

        Assert.Equal("MYSQL", mysql.Provider);
        Assert.True(mysql.UseTls);
        Assert.Equal(5000, mysql.TimeoutMs);
        Assert.Contains("[PROTECTED]", mysql.ToRedactedJson());
        Assert.DoesNotContain("\"Password\"", mysql.ToRedactedJson(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Credential\"", mysql.ToRedactedJson(), StringComparison.OrdinalIgnoreCase);

        DatabaseConnectionProfile sqlServer = DatabaseConnectionProfile.Validate(
            "SQLServer", "db.example.test", 1433, "workorders", "app", sqlServerSecretPath, true, 10000);
        Assert.Equal("SQLSERVER", sqlServer.Provider);

        DatabaseConnectionProfile access = DatabaseConnectionProfile.Validate(
            "Access", "", 0, "C:\\Data\\assets.accdb", "app", "C:\\Secrets\\access.bin", false, 10000);
        Assert.Equal("ACCESS", access.Provider);
        }
        finally
        {
            if (File.Exists(mysqlSecretPath)) File.Delete(mysqlSecretPath);
            if (File.Exists(sqlServerSecretPath)) File.Delete(sqlServerSecretPath);
        }
    }

    [Fact]
    public void Validate_RejectsInvalidPortsTlsAndSecretSources()
    {
        Assert.Throws<ArgumentException>(() => DatabaseConnectionProfile.Validate("Oracle", "db", 1521, "db", "app", "C:\\secret.bin", true, 5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => DatabaseConnectionProfile.Validate("MySQL", "db", 0, "db", "app", "C:\\secret.bin", true, 5000));
        Assert.Throws<ArgumentException>(() => DatabaseConnectionProfile.Validate("Access", "", 1433, "C:\\Data\\assets.accdb", "app", "C:\\secret.bin", false, 5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => DatabaseConnectionProfile.Validate("SQLServer", "db", 1433, "db", "app", "C:\\secret.bin", true, 99));
        Assert.Throws<ArgumentException>(() => DatabaseConnectionProfile.Validate("SQLServer", "db", 1433, "db", "app", "", true, 5000));
        Assert.Throws<NotSupportedException>(() => DatabaseConnectionProfile.Validate("SQLite", "", 0, "data.db", "", "C:\\secret.bin", false, 5000));
    }

    [Fact]
    public void DesignerDatabaseConnectionComponentTranspilesWithoutConnectingAutomatically()
    {
        var form = new FormDefinition
        {
            Name = "MainForm",
            Controls =
            {
                new DesignerControlDefinition
                {
                    Type = "DatabaseConnection",
                    Name = "MySQL资料",
                    DatabaseProvider = "MySQL",
                    DatabaseHost = "127.0.0.1",
                    DatabasePort = 3306,
                    DatabaseName = "inventory",
                    DatabaseUserName = "app",
                    DatabaseSecretFilePath = "database.eplsecret",
                    DatabaseUseTls = true,
                    DatabaseTimeoutMs = 10000,
                },
            },
        };
        ProgramNode program = new Parser(new Lexer("子程序 测试连接() { 逻辑 已连接 = 远程数据库测试连接(MySQL资料.Profile); }").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("EplDatabaseConnections[\"MainForm.MySQL资料\"]", generated);
        Assert.Contains("Epl_GetDatabaseConnection(\"MySQL资料\")", generated);
        Assert.DoesNotContain("Epl_GetDatabaseConnection(\"MySQL资料\").Profile", generated);
        Assert.DoesNotContain("Epl_ValidateDatabaseConnection", generated);
        Assert.Contains("RemoteDatabaseConnector.TestConnection(", generated);
        int formCleanupHelper = generated.IndexOf("private static void Epl_FormClosed", StringComparison.Ordinal);
        Assert.True(formCleanupHelper >= 0);
        Assert.DoesNotContain("RemoteDatabaseConnector.TestConnection(", generated[..formCleanupHelper]);
        Assert.Contains("SecretFilePath = Path.GetFullPath", generated);
        Assert.DoesNotContain("Password = \"", generated);
    }

    [Fact]
    public void EplDatabaseProfileCommandTranspilesToValidatedRuntimeApi()
    {
        ProgramNode program = new Parser(new Lexer("变量 资料 = 数据库连接资料(\"MySQL\", \"db.example.test\", 3306, \"inventory\", \"app\", \"C:\\\\Secrets\\\\mysql.bin\", 真, 5000);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("DatabaseConnectionProfile.Validate(", generated);
    }
}
