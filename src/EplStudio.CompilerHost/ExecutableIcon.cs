using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace EplStudio.CompilerHost;

internal static class ExecutableIcon
{
    private static readonly IntPtr ResourceIcon = new(3);
    private static readonly IntPtr ResourceGroupIcon = new(14);
    private static readonly IntPtr GroupIconName = new(1);

    public static void Apply(string executablePath, string iconPath)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows 图标资源只能写入 Windows 可执行文件。");

        byte[] icon = File.ReadAllBytes(iconPath);
        if (icon.Length < 6 ||
            BinaryPrimitives.ReadUInt16LittleEndian(icon.AsSpan(0, 2)) != 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(icon.AsSpan(2, 2)) != 1)
            throw new InvalidDataException($"ICO 图标格式无效：{iconPath}");

        int imageCount = BinaryPrimitives.ReadUInt16LittleEndian(icon.AsSpan(4, 2));
        if (imageCount == 0 || icon.Length < 6 + imageCount * 16)
            throw new InvalidDataException($"ICO 图标目录无效：{iconPath}");

        var group = new byte[6 + imageCount * 14];
        BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(0, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(2, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(4, 2), checked((ushort)imageCount));

        for (int index = 0; index < imageCount; index++)
        {
            int entryOffset = 6 + index * 16;
            uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(icon.AsSpan(entryOffset + 8, 4));
            uint imageOffset = BinaryPrimitives.ReadUInt32LittleEndian(icon.AsSpan(entryOffset + 12, 4));
            uint imageDataStart = checked((uint)(6 + imageCount * 16));
            if (imageSize == 0 || imageOffset < imageDataStart || imageOffset > icon.Length || imageSize > icon.Length - imageOffset)
                throw new InvalidDataException($"ICO 图标图像数据无效：{iconPath}");

            int groupEntryOffset = 6 + index * 14;
            Buffer.BlockCopy(icon, entryOffset, group, groupEntryOffset, 12);
            BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(groupEntryOffset + 12, 2), checked((ushort)(index + 1)));
        }

        IntPtr update = BeginUpdateResource(executablePath, false);
        if (update == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"无法打开 EXE 图标资源：{executablePath}");

        bool committed = false;
        try
        {
            for (int index = 0; index < imageCount; index++)
            {
                int entryOffset = 6 + index * 16;
                uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(icon.AsSpan(entryOffset + 8, 4));
                uint imageOffset = BinaryPrimitives.ReadUInt32LittleEndian(icon.AsSpan(entryOffset + 12, 4));
                byte[] image = icon.AsSpan(checked((int)imageOffset), checked((int)imageSize)).ToArray();
                if (!UpdateResource(update, ResourceIcon, new IntPtr(index + 1), 0, image, checked((uint)image.Length)))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), $"无法写入 EXE 图标资源：{executablePath}");
            }

            if (!UpdateResource(update, ResourceGroupIcon, GroupIconName, 0, group, checked((uint)group.Length)))
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"无法写入 EXE 图标组资源：{executablePath}");

            if (!EndUpdateResource(update, false))
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"无法保存 EXE 图标资源：{executablePath}");
            committed = true;
        }
        finally
        {
            if (!committed)
                EndUpdateResource(update, true);
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "BeginUpdateResourceW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr BeginUpdateResource(string fileName, [MarshalAs(UnmanagedType.Bool)] bool deleteExistingResources);

    [DllImport("kernel32.dll", EntryPoint = "UpdateResourceW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateResource(IntPtr update, IntPtr type, IntPtr name, ushort language, byte[] data, uint dataSize);

    [DllImport("kernel32.dll", EntryPoint = "EndUpdateResourceW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EndUpdateResource(IntPtr update, [MarshalAs(UnmanagedType.Bool)] bool discard);
}
