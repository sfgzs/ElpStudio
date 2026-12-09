using System.Globalization;
using System.Text;

namespace EplStudio.Runtime.Communication;

internal static class LogixTagPath
{
    public static byte[] Build(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException("CIP 标签地址不能为空。", nameof(address));

        var path = new List<byte>();
        int position = 0;
        while (position < address.Length)
        {
            if (!IsIdentifierStart(address[position]))
                throw InvalidAddress(address);

            int symbolStart = position++;
            while (position < address.Length && IsIdentifierPart(address[position])) position++;
            string symbol = address[symbolStart..position];
            if (symbol.IndexOf(':') >= 0 &&
                (!symbol.StartsWith("Program:", StringComparison.Ordinal) ||
                 symbol.Length == "Program:".Length || symbol.IndexOf(':', "Program:".Length) >= 0))
                throw InvalidAddress(address);

            byte[] symbolBytes = Encoding.UTF8.GetBytes(symbol);
            if (symbolBytes.Length is 0 or > byte.MaxValue)
                throw new ArgumentException("CIP 符号名长度必须为 1 到 255 个 UTF-8 字节。", nameof(address));
            path.Add(0x91);
            path.Add((byte)symbolBytes.Length);
            path.AddRange(symbolBytes);
            if ((symbolBytes.Length & 1) != 0) path.Add(0);

            while (position < address.Length && address[position] == '[')
            {
                position++;
                while (true)
                {
                    int indexStart = position;
                    while (position < address.Length && address[position] is >= '0' and <= '9') position++;
                    if (indexStart == position ||
                        !uint.TryParse(address.AsSpan(indexStart, position - indexStart), NumberStyles.None,
                            CultureInfo.InvariantCulture, out uint index))
                        throw InvalidAddress(address);
                    AppendArrayIndex(path, index);

                    if (position >= address.Length) throw InvalidAddress(address);
                    if (address[position] == ']')
                    {
                        position++;
                        break;
                    }
                    if (address[position] != ',') throw InvalidAddress(address);
                    position++;
                }
            }

            if (position == address.Length) break;
            if (address[position] != '.' || position + 1 == address.Length)
                throw InvalidAddress(address);
            position++;
        }

        if (path.Count == 0 || path.Count / 2 > byte.MaxValue)
            throw new ArgumentException("CIP 标签路径超过协议长度限制。", nameof(address));

        var request = new List<byte>(path.Count + 2)
        {
            (byte)(path.Count / 2),
        };
        request.AddRange(path);
        return request.ToArray();
    }

    private static void AppendArrayIndex(List<byte> path, uint index)
    {
        if (index <= byte.MaxValue)
        {
            path.Add(0x28);
            path.Add((byte)index);
            return;
        }

        path.Add(index <= ushort.MaxValue ? (byte)0x29 : (byte)0x2A);
        path.Add(0);
        path.Add((byte)index);
        path.Add((byte)(index >> 8));
        if (index > ushort.MaxValue)
        {
            path.Add((byte)(index >> 16));
            path.Add((byte)(index >> 24));
        }
    }

    private static bool IsIdentifierStart(char value) => char.IsLetter(value) || value == '_';

    private static bool IsIdentifierPart(char value) => char.IsLetterOrDigit(value) || value is '_' or ':';

    private static ArgumentException InvalidAddress(string address) => new(
        $"Logix 标签地址“{address}”格式无效。支持符号名、Program:MainProgram.标签、成员访问和非负数组下标；type=、x=、class=、slot=、i= 等厂商扩展地址目前不支持。",
        nameof(address));
}
