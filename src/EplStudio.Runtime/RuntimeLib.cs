using System.Text;

namespace EplStudio.Runtime;

/// <summary>
/// 易语言风格标准库：被转译生成的 EXE 引用。
/// 第一版只做控制台常用命令，M6 再扩充文件/日期/字符串等。
/// </summary>
public static class RuntimeLib
{
    /// <summary>输出：多个参数用空格连接，尾部换行。</summary>
    public static void Print(params object?[] values)
    {
        EnsureUtf8OutputEncoding();
        Console.WriteLine(Join(values));
    }

    /// <summary>输出（不换行）。</summary>
    public static void PrintNoNewline(params object?[] values)
    {
        EnsureUtf8OutputEncoding();
        Console.Write(Join(values));
    }

    /// <summary>输入：打印提示后从控制台读一行，返回文本。</summary>
    public static string InputLine(object? tip = null)
    {
        if (tip is not null)
        {
            EnsureUtf8OutputEncoding();
            Console.Write(tip);
        }
        return Console.ReadLine() ?? "";
    }

    /// <summary>输入数字：读一行并转成整数，失败返回 0。</summary>
    public static double InputNumber(object? tip = null)
    {
        string? text = InputLine(tip);
        return double.TryParse(text, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0;
    }

    private static void EnsureUtf8OutputEncoding()
    {
        if (Console.OutputEncoding.CodePage != Encoding.UTF8.CodePage)
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }

    private static string Join(object?[] values)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            if (values[i] is not null) sb.Append(values[i]);
        }
        return sb.ToString();
    }
}
