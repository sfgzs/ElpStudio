using System.Collections;
using System.Text;

namespace EplStudio.Runtime;

public static class ReportFunctions
{
    public const int MaximumRows = 100000;

    public static IReadOnlyList<string[]> PaginateTextTable(IEnumerable rows, int pageSize = 25)
    {
        if (pageSize is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "报表每页行数必须在 1 到 1000 之间。");

        var allRows = new List<string[]>();
        foreach (object? row in rows ?? throw new ArgumentNullException(nameof(rows)))
        {
            if (allRows.Count >= MaximumRows)
                throw new InvalidOperationException("报表行数不能超过 100000 行。");
            if (row is not IEnumerable values)
                throw new ArgumentException("报表行必须是二维文本集合。", nameof(rows));

            var strings = new List<string>();
            foreach (object? value in values)
            {
                string text = value?.ToString() ?? string.Empty;
                if (text.Length > 4096)
                    throw new ArgumentException("单元格文本不能超过 4096 个字符。");
                strings.Add(text);
            }
            allRows.Add(strings.ToArray());
            if (allRows.Count > 0 && allRows[0].Length == 0)
                throw new ArgumentException("报表至少需要一列。", nameof(rows));
            if (allRows.All(existing => existing.Length == allRows[0].Length) == false)
                throw new ArgumentException("报表所有行的列数必须一致。", nameof(rows));
        }

        if (allRows.Count == 0)
            return Array.Empty<string[]>();

        var pages = new List<string[]>();
        for (int start = 0; start < allRows.Count; start += pageSize)
        {
            pages.Add(allRows.Skip(start).Take(pageSize).SelectMany(row => row).ToArray());
        }
        return pages;
    }

    public static string ExportHtmlPreview(IEnumerable rows, string title, string path, int pageSize = 25)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("报表标题不能为空。", nameof(title));
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("预览导出路径不能为空。", nameof(path));
        if (pageSize is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "报表每页行数必须在 1 到 1000 之间。");

        var table = new List<string[]>();
        foreach (object? row in rows ?? throw new ArgumentNullException(nameof(rows)))
        {
            if (table.Count >= MaximumRows)
                throw new InvalidOperationException("报表行数不能超过 100000 行。");
            if (row is not IEnumerable values)
                throw new ArgumentException("报表行必须是二维文本集合。", nameof(rows));

            string[] cells = values.Cast<object?>().Select(value => value?.ToString() ?? string.Empty).ToArray();
            if (cells.Any(cell => cell.Length > 4096))
                throw new ArgumentException("单元格文本不能超过 4096 个字符。");
            table.Add(cells);
        }
        if (table.Count == 0)
            throw new ArgumentException("报表至少需要一行。", nameof(rows));
        int columnCount = table[0].Length;
        if (columnCount == 0 || table.Any(row => row.Length != columnCount))
            throw new ArgumentException("报表所有行的列数必须一致且至少一列。", nameof(rows));

        int pageCount = (table.Count + pageSize - 1) / pageSize;
        var html = new StringBuilder();
        html.AppendLine("<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><title>");
        html.Append(EscapeHtml(title)).AppendLine("</title><style>");
        html.AppendLine("@page{size:A4 portrait;margin:18mm}body{font-family:'Microsoft YaHei','SimSun',sans-serif;font-size:10pt;color:#111}h1{font-size:16pt;margin:0 0 8mm}.page{page-break-after:always;min-height:245mm}.page:last-child{page-break-after:auto}table{border-collapse:collapse;width:100%}th,td{border:1px solid #777;padding:5px;text-align:left}th{background:#eee}.footer{position:fixed;bottom:-10mm;left:0;right:0;text-align:center;font-size:9pt;color:#666}");
        html.AppendLine("</style></head><body>");
        for (int pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            html.Append("<section class=\"page\"><h1>").Append(EscapeHtml(title)).Append("</h1><table><tbody>");
            foreach (string[] row in table.Skip(pageIndex * pageSize).Take(pageSize))
            {
                html.Append("<tr>");
                foreach (string cell in row)
                    html.Append("<td>").Append(EscapeHtml(cell)).Append("</td>");
                html.AppendLine("</tr>");
            }
            html.Append("</tbody></table><div class=\"footer\">第 ").Append(pageIndex + 1).Append(" / ").Append(pageCount).AppendLine(" 页</div></section>");
        }
        html.AppendLine("</body></html>");

        string fullPath = Path.GetFullPath(path);
        if (!fullPath.EndsWith(".html", StringComparison.OrdinalIgnoreCase) && !fullPath.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("打印预览文件必须使用 .html 或 .htm 扩展名。", nameof(path));
        if (File.Exists(fullPath))
            throw new IOException("打印预览目标已存在，拒绝覆盖；请先选择新文件。");
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(fullPath, html.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return fullPath;
    }

    public static string ExportCsv(IEnumerable rows, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("CSV 导出路径不能为空。", nameof(path));

        var table = new StringBuilder();
        int columnCount = -1;
        int rowCount = 0;
        foreach (object? row in rows ?? throw new ArgumentNullException(nameof(rows)))
        {
            if (rowCount >= MaximumRows)
                throw new InvalidOperationException("CSV 导出不能超过 100000 行。");
            if (row is not IEnumerable values)
                throw new ArgumentException("CSV 行必须是二维文本集合。", nameof(rows));

            var cells = new List<string>();
            foreach (object? value in values)
            {
                string text = value?.ToString() ?? string.Empty;
                if (text.Length > 4096)
                    throw new ArgumentException("单元格文本不能超过 4096 个字符。");
                cells.Add(text);
            }
            if (columnCount < 0) columnCount = cells.Count;
            if (cells.Count != columnCount)
                throw new ArgumentException("CSV 所有行的列数必须一致。", nameof(rows));
            if (columnCount == 0)
                throw new ArgumentException("CSV 至少需要一列。", nameof(rows));

            table.AppendLine(string.Join(",", cells.Select(EscapeCsv)));
            rowCount++;
        }

        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        if (File.Exists(fullPath))
            throw new IOException("CSV 报表目标已存在，拒绝覆盖；请先选择新文件或删除现有目标。");

        File.WriteAllText(fullPath, table.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return fullPath;
    }

    public static string ExportPagedText(IEnumerable rows, string title, int pageSize = 25)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("报表标题不能为空。", nameof(title));

        var table = new List<string[]>();
        foreach (object? row in rows ?? throw new ArgumentNullException(nameof(rows)))
        {
            if (table.Count >= MaximumRows)
                throw new InvalidOperationException("报表行数不能超过 100000 行。");
            if (row is not IEnumerable values)
                throw new ArgumentException("报表行必须是二维文本集合。", nameof(rows));
            table.Add(values.Cast<object?>().Select(value => value?.ToString() ?? string.Empty).ToArray());
        }
        if (table.Count == 0)
            throw new ArgumentException("报表至少需要一行。", nameof(rows));

        int columnCount = table[0].Length;
        if (columnCount == 0 || table.Any(row => row.Length != columnCount))
            throw new ArgumentException("报表所有行的列数必须一致且至少一列。", nameof(rows));

        if (pageSize is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "报表每页行数必须在 1 到 1000 之间。");

        var document = new StringBuilder();
        int pageCount = (table.Count + pageSize - 1) / pageSize;
        for (int pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            document.Append(title).Append("  ·  第 ").Append(pageIndex + 1).Append(" / ").Append(pageCount).AppendLine(" 页");
            document.AppendLine(new string('=', 72));
            foreach (string[] row in table.Skip(pageIndex * pageSize).Take(pageSize))
                document.AppendLine(string.Join("  |  ", row));
            document.AppendLine();
        }
        return document.ToString();
    }

    private static string EscapeHtml(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);

    private static string EscapeCsv(string value)
    {
        if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
