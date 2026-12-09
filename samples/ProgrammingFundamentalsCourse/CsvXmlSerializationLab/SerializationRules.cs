#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace CsvXmlSerializationLab;

public static class CsvRules
{
    /// <summary>含分隔符、引号或换行时用双引号包裹，内部引号翻倍。</summary>
    public static string Escape(string field)
    {
        string value = field ?? "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    public static List<string> ParseLine(string line)
    {
        if (line is null) throw new ArgumentNullException(nameof(line));
        var fields = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                    else inQuotes = false;
                }
                else current.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }

    public static string ToCsv(IEnumerable<string[]> rows)
    {
        if (rows is null) throw new ArgumentNullException(nameof(rows));
        return string.Join("\n", rows.Select(r => string.Join(",", r.Select(Escape))));
    }

    public static List<string[]> FromCsv(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => ParseLine(line).ToArray())
            .ToList();
    }
}

public static class XmlRules
{
    public static string ToXml(IEnumerable<(string DeviceId, string Description)> rows)
    {
        if (rows is null) throw new ArgumentNullException(nameof(rows));
        var root = new XElement("WorkOrders", rows.Select(r =>
            new XElement("WorkOrder",
                new XElement("DeviceId", r.DeviceId),
                new XElement("Description", r.Description))));
        return root.ToString(SaveOptions.DisableFormatting);
    }

    public static List<(string DeviceId, string Description)> FromXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml)) throw new ArgumentException("XML 不能为空", nameof(xml));
        XDocument document = XDocument.Parse(xml);
        return document.Root!.Elements("WorkOrder")
            .Select(e => ((string?)e.Element("DeviceId") ?? "", (string?)e.Element("Description") ?? ""))
            .ToList();
    }
}

public static class EncodingRules
{
    public static bool HasUtf8Bom(byte[] bytes)
        => bytes is { Length: >= 3 } && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;

    public static string DecodeUtf8(byte[] bytes)
    {
        if (bytes is null) throw new ArgumentNullException(nameof(bytes));
        int offset = HasUtf8Bom(bytes) ? 3 : 0;
        return new UTF8Encoding(false).GetString(bytes, offset, bytes.Length - offset);
    }

    public static byte[] EncodeUtf8(string text, bool withBom)
    {
        byte[] body = new UTF8Encoding(false).GetBytes(text ?? "");
        if (!withBom) return body;
        byte[] preamble = Encoding.UTF8.GetPreamble();
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    public static string DescribeBom()
        => "UTF-8 BOM 是可选的字节序标记；读取时要跳过前 3 字节，否则第一个字段名会多出不可见字符。写出用不带 BOM 的 UTF8Encoding(false) 更利于跨工具交换。";
}
