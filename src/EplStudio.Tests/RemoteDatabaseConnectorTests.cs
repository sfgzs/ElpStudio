using EplStudio.Runtime.Database;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class RemoteDatabaseConnectorTests
{
    [Fact]
    public void Connector_RejectsQueryBeforeConnectionAndOnlyAllowsReadOnlyStatements()
    {
        using var connector = new RemoteDatabaseConnector();

        Assert.False(connector.IsConnected);
        Assert.Throws<InvalidOperationException>(() => connector.ExecuteScalar("SELECT 1"));
        Assert.Throws<InvalidOperationException>(() => connector.ExecuteNonQuery("DELETE FROM Items WHERE Id = @p0", new object[] { 1 }));
    }

    [Fact]
    public void TestConnection_RejectsIncompleteProfileBeforeReadingSecretOrConnecting()
    {
        var profile = new DatabaseConnectionProfile
        {
            Provider = "MySQL",
            Host = "127.0.0.1",
            Port = 3306,
            DatabaseName = "",
            UserName = "user",
            SecretFilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".secret"),
            UseTls = true,
            TimeoutMs = 10000,
        };

        ArgumentException exception = Assert.Throws<ArgumentException>(() => RemoteDatabaseConnector.TestConnection(profile));

        Assert.Equal("databaseName", exception.ParamName);
    }

    [Fact]
    public void ProfileAndSecretStoreKeepSecretsOutOfValidationJson()
    {
        DatabaseConnectionProfile profile = DatabaseConnectionProfile.Validate(
            "Access", "", 0, "C:\\Data\\asset.accdb", "", "C:\\Secrets\\access.bin", false, 5000);

        string redacted = profile.ToRedactedJson();
        Assert.Contains("[PROTECTED]", redacted);
        Assert.DoesNotContain("\"Password\"", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Credential\"", redacted, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EplRemoteDatabaseCommandsTranspileToProtectedConnectorApis()
    {
        var program = new Parser(new Lexer("变量 资料 = 数据库连接资料(\"MySQL\", \"db.example.test\", 3306, \"inventory\", \"app\", \"C:\\\\Secrets\\\\mysql.bin\", 真, 5000); 变量 结果 = 远程数据库测试连接(资料); 变量 单值 = 远程数据库标量查询(资料, \"SELECT COUNT(*) FROM Items\", [1]); 变量 行 = 远程数据库只读查询(资料, \"SELECT Id FROM Items\", null, 500); 变量 写入 = 远程数据库执行SQL(资料, \"UPDATE Items SET Name = ?\", [\"设备\"]);").Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("RemoteDatabaseConnector.TestConnection(", generated);
        Assert.Contains("RemoteDatabaseConnector.ExecuteScalar(", generated);
        Assert.Contains("RemoteDatabaseConnector.ExecuteReadOnlyRows(", generated);
        Assert.Contains("RemoteDatabaseConnector.ExecuteNonQuery(", generated);
    }

    [Fact]
    public void SecretStoreRejectsMissingAndOversizedProtectedFiles()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bin");
        Assert.Throws<FileNotFoundException>(() => DatabaseSecretStore.ReadProtectedText(missing));

        string oversized = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            if (!OperatingSystem.IsWindows()) return;
            File.WriteAllBytes(oversized, new byte[65537]);
            Assert.Throws<InvalidDataException>(() => DatabaseSecretStore.ReadProtectedText(oversized));
        }
        finally
        {
            if (File.Exists(oversized)) File.Delete(oversized);
        }
    }
}
