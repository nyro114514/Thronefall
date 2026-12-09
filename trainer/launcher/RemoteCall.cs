using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

internal static class RemoteCall
{
    internal const int ResultOffset = 0x500;
    internal const int ExceptionOffset = 0x508;
    internal const int ScratchSize = 0x10000;

    internal static byte[] BuildStub(ulong rootDomain, ulong attach, ulong function, ulong a1, ulong a2, ulong a3, ulong a4, ulong resultSlot)
    {
        var stub = new List<byte>();
        Add(stub, 0x48, 0x83, 0xEC, 0x28); // sub rsp, 0x28

        if (rootDomain != 0 && attach != 0 && function != attach)
        {
            AddImm64(stub, 0x48, 0xB9, rootDomain); // mov rcx, rootDomain
            AddImm64(stub, 0x48, 0xB8, attach);     // mov rax, mono_thread_attach
            Add(stub, 0xFF, 0xD0);                  // call rax
        }

        AddImm64(stub, 0x48, 0xB9, a1);
        AddImm64(stub, 0x48, 0xBA, a2);
        AddImm64(stub, 0x49, 0xB8, a3);
        AddImm64(stub, 0x49, 0xB9, a4);
        AddImm64(stub, 0x48, 0xB8, function);
        Add(stub, 0xFF, 0xD0);                      // call rax
        AddImm64(stub, 0x48, 0xB9, resultSlot);
        Add(stub, 0x48, 0x89, 0x01);                // mov [rcx], rax
        Add(stub, 0x48, 0x83, 0xC4, 0x28);          // add rsp, 0x28
        Add(stub, 0xC3);                            // ret
        return stub.ToArray();
    }

    internal static ulong Execute(IntPtr process, ulong scratch, ulong rootDomain, ulong attach, ulong function, params ulong[] args)
    {
        ulong resultSlot = scratch + ResultOffset;
        Write(process, resultSlot, new byte[8]);

        var values = new ulong[4];
        if (args != null)
            for (int i = 0; i < values.Length && i < args.Length; i++) values[i] = args[i];

        byte[] stub = BuildStub(rootDomain, attach, function, values[0], values[1], values[2], values[3], resultSlot);
        if ((ulong)stub.Length > ResultOffset)
            throw new InvalidOperationException("远程 stub 过大。");
        Write(process, scratch, stub);

        IntPtr thread = NativeMethods.CreateRemoteThread(process, IntPtr.Zero, UIntPtr.Zero, scratch, 0, 0, out _);
        if (thread == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateRemoteThread 失败。");

        try
        {
            uint wait = NativeMethods.WaitForSingleObject(thread, 4000);
            if (wait != NativeMethods.WAIT_OBJECT_0)
                throw new TimeoutException("远程 Mono 调用超时。");
        }
        finally
        {
            NativeMethods.CloseHandle(thread);
        }

        return ReadUInt64(process, resultSlot);
    }

    internal static void Write(IntPtr process, ulong address, byte[] buffer)
    {
        if (!NativeMethods.WriteProcessMemory(process, address, buffer, (UIntPtr)buffer.Length, out UIntPtr written) || written.ToUInt64() != (ulong)buffer.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WriteProcessMemory 失败。");
    }

    internal static ulong ReadUInt64(IntPtr process, ulong address)
    {
        var buffer = new byte[8];
        PeExports.Read(process, address, buffer);
        return BitConverter.ToUInt64(buffer, 0);
    }

    private static void Add(List<byte> bytes, params byte[] values) => bytes.AddRange(values);

    private static void AddImm64(List<byte> bytes, byte opcode1, byte opcode2, ulong value)
    {
        bytes.Add(opcode1);
        bytes.Add(opcode2);
        byte[] raw = BitConverter.GetBytes(value);
        bytes.AddRange(raw);
    }
}
