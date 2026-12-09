#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Text;
using CsvXmlSerializationLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 序列化：CSV、XML 与 UTF-8 BOM");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 CSV 往返与转义");
    Console.WriteLine("2 XML 往返");
    Console.WriteLine("3 UTF-8 BOM 与编码");
    Console.WriteLine("4 边界说明");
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
    string csv = CsvRules.ToCsv(new[] { new[] { "设备编号", "描述" }, new[] { "P-101", "更换轴承,含逗号" }, new[] { "P-102", "含\"引号\"" } });
    Console.WriteLine(csv);
    var rows = CsvRules.FromCsv(csv);
    Console.WriteLine("还原第 2 行描述：" + rows[1][1]);
    Console.WriteLine(rows.Count == 3 && rows[1][1] == "更换轴承,含逗号" && rows[2][1] == "含\"引号\"" ? "[通过] CSV 往返" : "[失败] CSV 往返");
}

static void Lesson2()
{
    string xml = XmlRules.ToXml(new[] { ("P-101", "更换轴承"), ("P-102", "校准传感器") });
    Console.WriteLine(xml);
    var items = XmlRules.FromXml(xml);
    Console.WriteLine("还原记录数：" + items.Count + "，第一条：" + items[0].DeviceId);
    Console.WriteLine(items.Count == 2 && items[0].DeviceId == "P-101" ? "[通过] XML 往返" : "[失败] XML 往返");
}

static void Lesson3()
{
    byte[] withBom = EncodingRules.EncodeUtf8("设备编号,描述", true);
    byte[] withoutBom = EncodingRules.EncodeUtf8("设备编号,描述", false);
    Console.WriteLine("带 BOM：" + EncodingRules.HasUtf8Bom(withBom) + "，解码 = " + EncodingRules.DecodeUtf8(withBom));
    Console.WriteLine("不带 BOM：" + EncodingRules.HasUtf8Bom(withoutBom) + "，解码 = " + EncodingRules.DecodeUtf8(withoutBom));
    Console.WriteLine(EncodingRules.DecodeUtf8(withBom) == EncodingRules.DecodeUtf8(withoutBom) ? "[通过] BOM 跳过一致" : "[失败] BOM");
    Console.WriteLine(EncodingRules.DescribeBom());
}

static void Lesson4()
{
    Console.WriteLine("[说明] 本例 CSV 解析器不支持字段内换行；大文件应改用流式读取与 CSV 库，不要一次 ReadAllText。");
    Console.WriteLine("[说明] XML 用 XDocument 构造节点，不拼接字符串，避免转义漏洞。");
}
