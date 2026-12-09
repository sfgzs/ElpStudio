using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class RemoteDatabaseConnectivityLabSampleTests
{
    [Fact]
    public void OpeningUpdatedSampleInstallsNewVersionWithoutOverwritingExistingUserCopy()
    {
        string packagedSamples = Path.Combine(AppContext.BaseDirectory, "Samples");
        string userSamples = Path.Combine(Path.GetTempPath(), $"epl-samples-{Guid.NewGuid():N}");
        string existingSample = Path.Combine(userSamples, "RemoteDatabaseConnectivityLab");
        Directory.CreateDirectory(existingSample);
        File.WriteAllText(Path.Combine(existingSample, "project.json"),
            """{"Name":"旧版案例","Version":"1.0.0","EntryFile":"main.e"}""");

        try
        {
            string updatedSample = LearningSampleStore.GetWritableSamplePath(
                packagedSamples,
                userSamples,
                "RemoteDatabaseConnectivityLab");

            Assert.EndsWith("RemoteDatabaseConnectivityLab-v1.0.2", updatedSample, StringComparison.Ordinal);
            Assert.Equal("1.0.0", ProjectManifestStore.Read(Path.Combine(existingSample, "project.json")).Version);
            Assert.Equal("1.0.2", ProjectManifestStore.Read(Path.Combine(updatedSample, "project.json")).Version);
            Assert.True(File.Exists(Path.Combine(updatedSample, "forms", "MainForm.e")));
        }
        finally
        {
            if (Directory.Exists(userSamples))
                Directory.Delete(userSamples, recursive: true);
        }
    }

    [Fact]
    public void RemoteDatabaseLabLoadsProfilesAndRequiresExplicitConnectionActions()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "RemoteDatabaseConnectivityLab");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        Assert.Equal("1.0.2", project.Version);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal(form.Height, Assert.Single(form.Controls, control => control.Type == "StatusBar").Y +
            Assert.Single(form.Controls, control => control.Type == "StatusBar").Height);
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "MySQL");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "SQLServer");
        Assert.Contains(form.Controls, control => control.Type == "DatabaseConnection" && control.DatabaseProvider == "Access");

        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine + formSource;
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        string[] actions = { "测试MySQL连接", "测试SQLServer连接", "测试Access连接", "查询MySQL只读示例", "查询SQLServer只读示例" };
        foreach (string action in actions)
        {
            Assert.Contains(form.Controls, control => control.ClickHandler == action);
            Assert.Contains($"Epl_{action}", generated);
        }

        Assert.Contains("远程数据库测试连接", formSource);
        Assert.Contains("远程数据库标量查询", formSource);
        Assert.Contains("RemoteDatabaseConnector.TestConnection(", generated);
        Assert.DoesNotContain("Epl_GetDatabaseConnection(\"MySQL连接资料\").Profile", generated);
        Assert.DoesNotContain("Epl_GetDatabaseConnection(\"SQLServer连接资料\").Profile", generated);
        Assert.DoesNotContain("Epl_GetDatabaseConnection(\"Access连接资料\").Profile", generated);
        Assert.Contains("SELECT 1", formSource);
        Assert.DoesNotContain("远程数据库执行SQL", formSource);
        int initializationStart = formSource.IndexOf("子程序 初始化()", StringComparison.Ordinal);
        int firstClickHandler = formSource.IndexOf("子程序 测试MySQL连接()", StringComparison.Ordinal);
        Assert.True(initializationStart >= 0 && firstClickHandler > initializationStart);
        Assert.DoesNotContain(".Profile", formSource[initializationStart..formSource.IndexOf("子程序 测试连接(", StringComparison.Ordinal)]);
        int testHelperStart = formSource.IndexOf("子程序 测试连接(", StringComparison.Ordinal);
        int testTry = formSource.IndexOf("\t尝试 {", testHelperStart, StringComparison.Ordinal);
        int testProfile = formSource.IndexOf("MySQL连接资料.Profile", testHelperStart, StringComparison.Ordinal);
        int testCatch = formSource.IndexOf("\t} 捕获", testHelperStart, StringComparison.Ordinal);
        Assert.True(testTry >= testHelperStart && testProfile > testTry && testCatch > testProfile);
        Assert.InRange(formSource.IndexOf("SQLServer连接资料.Profile", testTry, StringComparison.Ordinal), testTry + 1, testCatch - 1);
        Assert.InRange(formSource.IndexOf("Access连接资料.Profile", testTry, StringComparison.Ordinal), testTry + 1, testCatch - 1);
        int queryHelperStart = formSource.IndexOf("子程序 查询只读标量(", StringComparison.Ordinal);
        int queryTry = formSource.IndexOf("\t尝试 {", queryHelperStart, StringComparison.Ordinal);
        int queryProfile = formSource.IndexOf("MySQL连接资料.Profile", queryHelperStart, StringComparison.Ordinal);
        int queryCatch = formSource.IndexOf("\t} 捕获", queryHelperStart, StringComparison.Ordinal);
        Assert.True(queryTry >= queryHelperStart && queryProfile > queryTry && queryCatch > queryProfile);
        Assert.InRange(formSource.IndexOf("SQLServer连接资料.Profile", queryTry, StringComparison.Ordinal), queryTry + 1, queryCatch - 1);
        Assert.Contains("请核对连接属性、凭据和网络", formSource);
        Assert.Contains("密码", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }
}
