// Win32 RT_GROUP_ICON -> ICO，保留原游戏图标的所有尺寸。
// 格式：https://devblogs.microsoft.com/oldnewthing/20120720-00/?p=7083
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace UnityTrainer.Build
{
    public static class GameIcon
    {
        private delegate bool EnumName(IntPtr module, IntPtr type, IntPtr name, IntPtr parameter);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumResourceNames(IntPtr module, IntPtr type, EnumName callback, IntPtr parameter);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint SizeofResource(IntPtr module, IntPtr resource);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
        [DllImport("kernel32.dll")] private static extern IntPtr LockResource(IntPtr resource);
        [DllImport("kernel32.dll")] private static extern bool FreeLibrary(IntPtr module);

        private static byte[] Read(IntPtr module, IntPtr name, int type)
        {
            IntPtr resource = FindResource(module, name, (IntPtr)type);
            if (resource == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "找不到图标资源。");
            uint size = SizeofResource(module, resource);
            if (size == 0 || size > 64 * 1024 * 1024) throw new InvalidDataException("图标资源长度异常。");
            IntPtr data = LockResource(LoadResource(module, resource));
            if (data == IntPtr.Zero) throw new InvalidDataException("无法读取图标资源。");
            var bytes = new byte[(int)size]; Marshal.Copy(data, bytes, 0, bytes.Length); return bytes;
        }
        public static void Export(string executable, string destination)
        {
            // 只映射资源，不执行目标程序的代码。
            IntPtr module = LoadLibraryEx(Path.GetFullPath(executable), IntPtr.Zero, 0x2 | 0x20);
            if (module == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "不能读取游戏图标。");
            try
            {
                byte[] group = null; Exception failure = null;
                EnumName callback = (handle, type, name, parameter) =>
                {
                    try { group = Read(handle, name, 14); } catch (Exception ex) { failure = ex; }
                    return false;
                };
                EnumResourceNames(module, (IntPtr)14, callback, IntPtr.Zero);
                GC.KeepAlive(callback);
                if (failure != null) throw failure;
                if (group == null || group.Length < 6) throw new InvalidDataException("游戏没有内嵌图标；请通过 -GameIcon 指定 ICO。");
                using (var input = new BinaryReader(new MemoryStream(group)))
                using (var output = new MemoryStream())
                using (var writer = new BinaryWriter(output))
                {
                    ushort reserved = input.ReadUInt16(), kind = input.ReadUInt16(), count = input.ReadUInt16();
                    if (reserved != 0 || kind != 1 || count == 0 || count > 256 || group.Length < 6 + count * 14)
                        throw new InvalidDataException("图标目录格式异常。");
                    writer.Write(reserved); writer.Write(kind); writer.Write(count);
                    var images = new List<byte[]>();
                    uint offset = (uint)(6 + count * 16);
                    for (int i = 0; i < count; i++)
                    {
                        byte[] dimensions = input.ReadBytes(8);
                        uint length = input.ReadUInt32(); ushort id = input.ReadUInt16();
                        byte[] bytes = Read(module, (IntPtr)id, 3);
                        if (length != bytes.Length) throw new InvalidDataException("图标分组与图像长度不匹配。");
                        writer.Write(dimensions); writer.Write(length); writer.Write(offset);
                        offset = checked(offset + length); images.Add(bytes);
                    }
                    foreach (var bytes in images) writer.Write(bytes);
                    writer.Flush(); File.WriteAllBytes(destination, output.ToArray());
                }
            }
            finally { FreeLibrary(module); }
        }
    }
}
