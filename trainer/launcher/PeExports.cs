using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;

internal sealed class PeExports
{
    private readonly Dictionary<string, ulong> _exports = new Dictionary<string, ulong>(StringComparer.Ordinal);

    internal int Count => _exports.Count;
    internal bool TryGet(string name, out ulong address) => _exports.TryGetValue(name, out address);

    internal static PeExports Read(IntPtr process, ulong moduleBase)
    {
        var result = new PeExports();
        uint e_lfanew = ReadUInt32(process, moduleBase + 0x3C);
        ulong ntHeaders = moduleBase + e_lfanew;
        uint exportRva = ReadUInt32(process, ntHeaders + 0x88);
        if (exportRva == 0) return result;

        ulong exportDirectory = moduleBase + exportRva;
        uint nameCount = ReadUInt32(process, exportDirectory + 0x18);
        uint functionsRva = ReadUInt32(process, exportDirectory + 0x1C);
        uint namesRva = ReadUInt32(process, exportDirectory + 0x20);
        uint ordinalsRva = ReadUInt32(process, exportDirectory + 0x24);
        ulong names = moduleBase + namesRva;
        ulong ordinals = moduleBase + ordinalsRva;
        ulong functions = moduleBase + functionsRva;

        for (uint i = 0; i < nameCount; i++)
        {
            uint nameRva = ReadUInt32(process, names + i * 4);
            string name = ReadUtf8(process, moduleBase + nameRva, 128);
            if (string.IsNullOrEmpty(name)) continue;
            ushort ordinal = ReadUInt16(process, ordinals + i * 2);
            uint functionRva = ReadUInt32(process, functions + (ulong)ordinal * 4);
            if (functionRva == 0) continue;
            result._exports[name] = moduleBase + functionRva;
        }
        return result;
    }

    internal static uint ReadUInt32(IntPtr process, ulong address)
    {
        var buffer = new byte[4];
        Read(process, address, buffer);
        return BitConverter.ToUInt32(buffer, 0);
    }

    internal static ushort ReadUInt16(IntPtr process, ulong address)
    {
        var buffer = new byte[2];
        Read(process, address, buffer);
        return BitConverter.ToUInt16(buffer, 0);
    }

    internal static void Read(IntPtr process, ulong address, byte[] buffer)
    {
        if (!NativeMethods.ReadProcessMemory(process, address, buffer, (UIntPtr)buffer.Length, out UIntPtr read) || read.ToUInt64() != (ulong)buffer.Length)
            throw new Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error(), "ReadProcessMemory 失败。");
    }

    private static string ReadUtf8(IntPtr process, ulong address, int maximum)
    {
        var buffer = new List<byte>(maximum);
        for (int i = 0; i < maximum; i++)
        {
            var one = new byte[1];
            Read(process, address + (ulong)i, one);
            if (one[0] == 0) break;
            buffer.Add(one[0]);
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
