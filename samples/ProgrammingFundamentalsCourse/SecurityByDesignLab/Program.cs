#nullable enable annotations
using System;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.IO;
using SecurityByDesignLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 安全编码：参数化查询、口令哈希与路径防护");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 参数化查询防注入");
    Console.WriteLine("2 表名白名单与路径防护");
    Console.WriteLine("3 口令哈希与常量时间比较");
    Console.WriteLine("4 凭据不落日志");
    Console.WriteLine("0 运行全部");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static void RunAll()
{
    Lesson1();
    Lesson2();
    Lesson3();
    Lesson4();
}

static void Lesson1()
{
    string evil = "' OR 1=1 --";
    var query = SecurityRules.BuildQuery("WorkOrders", evil);
    Console.WriteLine("SQL：" + query.Sql);
    Console.WriteLine("参数 @deviceId = " + query.Parameters["@deviceId"]);
    Console.WriteLine(SecurityRules.UserInputAbsentFromSql(query, evil) ? "[通过] 用户输入未进入 SQL 文本" : "[失败] 参数化");
    Console.WriteLine(SecurityRules.DescribeInjection());
}

static void Lesson2()
{
    try { SecurityRules.BuildQuery("WorkOrders; DROP TABLE Users", "x"); Console.WriteLine("[失败] 未拒绝非法表名"); }
    catch (ArgumentException) { Console.WriteLine("[通过] 表名白名单生效"); }
    string root = Path.Combine(Path.GetTempPath(), "epl-safe-root");
    Console.WriteLine("安全子路径 = " + SecurityRules.IsSafePath(root, "data/orders.csv"));
    Console.WriteLine("遍历路径 = " + SecurityRules.IsSafePath(root, "../../etc/passwd"));
    Console.WriteLine(SecurityRules.IsSafePath(root, "data/orders.csv") && !SecurityRules.IsSafePath(root, "../../etc/passwd") ? "[通过] 路径遍历被拒绝" : "[失败] 路径防护");
}

static void Lesson3()
{
    byte[] salt = new byte[16]; RandomNumberGenerator.Fill(salt);
    byte[] hash = SecurityRules.HashPassword("Epl@2026", salt);
    Console.WriteLine("PBKDF2-SHA256 哈希长度 = " + hash.Length + " 字节，验证正确口令 = " + SecurityRules.VerifyPassword("Epl@2026", salt, hash));
    Console.WriteLine("验证错误口令 = " + SecurityRules.VerifyPassword("wrong", salt, hash));
    Console.WriteLine(hash.Length == 32 && SecurityRules.VerifyPassword("Epl@2026", salt, hash) && !SecurityRules.VerifyPassword("wrong", salt, hash) ? "[通过] 口令哈希" : "[失败] 口令哈希");
}

static void Lesson4()
{
    string logLine = "连接串 password=hunter2 apikey=ABCD";
    Console.WriteLine("脱敏后：" + SecurityRules.RedactSecrets(logLine));
    Console.WriteLine(!SecurityRules.RedactSecrets(logLine).Contains("hunter2") ? "[通过] 凭据脱敏" : "[失败] 凭据脱敏");
}
