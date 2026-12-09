using System.Buffers.Binary;

namespace EplStudio.Runtime.Communication;

public static class OmronFinsDataTypes
{
    public static bool ParseBoolean(object? value)
    {
        string text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        return text.ToUpperInvariant() switch
        {
            "1" or "TRUE" or "是" => true,
            "0" or "FALSE" or "否" => false,
            _ => throw new FormatException($"BOOL 值“{text}”无效；请输入 1/0、true/false 或 是/否。"),
        };
    }

    public static bool ReadBoolean(ushort[] words)
    {
        RequireWordCount(words, 1);
        return words[0] != 0;
    }

    public static short ReadInt16(ushort[] words)
    {
        RequireWordCount(words, 1);
        return unchecked((short)words[0]);
    }

    public static ushort ReadUInt16(ushort[] words)
    {
        RequireWordCount(words, 1);
        return words[0];
    }

    public static int ReadInt32(ushort[] words)
    {
        RequireWordCount(words, 2);
        return unchecked((int)(((uint)words[0] << 16) | words[1]));
    }

    public static uint ReadUInt32(ushort[] words)
    {
        RequireWordCount(words, 2);
        return ((uint)words[0] << 16) | words[1];
    }

    public static float ReadSingle(ushort[] words)
    {
        RequireWordCount(words, 2);
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, words[0]);
        BinaryPrimitives.WriteUInt16BigEndian(bytes[2..], words[1]);
        return BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(bytes));
    }

    public static ushort[] ToWords(bool value) => [value ? (ushort)1 : (ushort)0];
    public static ushort[] ToWords(short value) => [unchecked((ushort)value)];
    public static ushort[] ToWords(ushort value) => [value];

    public static ushort[] ToWords(int value)
    {
        uint bits = unchecked((uint)value);
        return [(ushort)(bits >> 16), (ushort)bits];
    }

    public static ushort[] ToWords(uint value) => [(ushort)(value >> 16), (ushort)value];

    public static ushort[] ToWords(float value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, BitConverter.SingleToInt32Bits(value));
        return [BinaryPrimitives.ReadUInt16BigEndian(bytes), BinaryPrimitives.ReadUInt16BigEndian(bytes[2..])];
    }

    private static void RequireWordCount(ushort[] words, int expected)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (words.Length != expected)
            throw new ArgumentException($"该类型需要 {expected} 个 16 位字，实际收到 {words.Length} 个。", nameof(words));
    }
}
