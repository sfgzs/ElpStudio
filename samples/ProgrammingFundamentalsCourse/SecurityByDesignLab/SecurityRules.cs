#nullable enable annotations
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SecurityByDesignLab;

public static class SecurityRules
{
    /// <summary>构造参数化 SQL：用户输入只进参数字典，绝不拼进 SQL 文本。</summary>
    public static (string Sql, Dictionary<string, object> Parameters) BuildQuery(string table, string userInput)
    {
        if (string.IsNullOrWhiteSpace(table)) throw new ArgumentException("表名不能为空", nameof(table));
        if (!Regex.IsMatch(table, "^[A-Za-z_][A-Za-z0-9_]*$"))
            throw new ArgumentException("表名只允许标识符字符", nameof(table));
        string sql = "SELECT * FROM " + table + " WHERE DeviceId = @deviceId";
        var parameters = new Dictionary<string, object> { ["@deviceId"] = userInput ?? "" };
        return (sql, parameters);
    }

    public static bool UserInputAbsentFromSql((string Sql, Dictionary<string, object> Parameters) query, string userInput)
        => !query.Sql.Contains(userInput, StringComparison.Ordinal)
           && query.Parameters.ContainsKey("@deviceId")
           && Equals(query.Parameters["@deviceId"], userInput);

    /// <summary>路径遍历防护：解析为绝对路径后必须仍在根目录之下。</summary>
    public static bool IsSafePath(string root, string candidate)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate)) return false;
        string rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string candidateFull;
        try { candidateFull = Path.GetFullPath(Path.Combine(rootFull, candidate)); }
        catch (ArgumentException) { return false; }
        return candidateFull.Equals(rootFull, StringComparison.OrdinalIgnoreCase)
            || candidateFull.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static byte[] HashPassword(string password, byte[] salt, int iterations = 100_000)
    {
        if (password is null) throw new ArgumentNullException(nameof(password));
        if (salt is null || salt.Length < 8) throw new ArgumentException("salt 至少 8 字节", nameof(salt));
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
    }

    public static bool VerifyPassword(string password, byte[] salt, byte[] expected)
        => CryptographicOperations.FixedTimeEquals(HashPassword(password, salt), expected);

    private static readonly Regex SecretLine = new(
        @"(?i)(password|apikey|token|secret)\s*[=:]\s*\S+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string RedactSecrets(string? line)
        => line is null ? "" : SecretLine.Replace(line, "$1=***");

    public static string DescribeInjection()
        => "拼接 SQL 会把 ' OR 1=1 -- 变成查询逻辑；参数化让用户输入始终被当作数据。表名不能参数化，所以必须白名单校验标识符。";
}
