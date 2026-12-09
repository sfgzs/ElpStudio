namespace EplStudio.Language.Diagnostics;

/// <summary>词法/语法错误，携带源码行列号（1 起），消息为中文。</summary>
public sealed class ParseException : Exception
{
    public int Line { get; }
    public int Column { get; }

    public ParseException(string message, int line, int column)
        : base(message)
    {
        Line = line;
        Column = column;
    }
}
