using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

internal static class MonoBridge
{
    private static readonly string[] MonoModuleNames =
    {
        "mono-2.0-bdwgc.dll",
        "mono-2.0-sgen.dll",
        "mono-2.0.dll",
        "mono.dll"
    };

    internal static string Inject(int processId, string payloadDirectory)
    {
        if (!Environment.Is64BitProcess)
            throw new NotSupportedException("启动器必须为 64 位。");

        IntPtr handle = NativeMethods.OpenProcess(
            NativeMethods.PROCESS_CREATE_THREAD |
            NativeMethods.PROCESS_QUERY_INFORMATION |
            NativeMethods.PROCESS_VM_OPERATION |
            NativeMethods.PROCESS_VM_READ |
            NativeMethods.PROCESS_VM_WRITE,
            false, processId);
        if (handle == IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "OpenProcess 失败。");

        ulong scratch = 0;
        try
        {
            NativeMethods.IsWow64Process(handle, out bool wow64);
            if (wow64) throw new NotSupportedException("目标为 32 位 Mono 进程；本模板只支持 x64。");

            if (!TryFindMonoModule(processId, out ulong moduleBase, out string modulePath))
                throw new InvalidOperationException("未找到 Mono 运行时模块。请确认游戏已启动且为 Unity Mono。");

            PeExports exports = PeExports.Read(handle, moduleBase);
            if (exports.Count == 0) throw new InvalidOperationException("Mono 导出表为空：" + modulePath);

            ulong getRootDomain = Export(exports, "mono_get_root_domain");
            ulong attach = Export(exports, "mono_thread_attach");
            ulong domainAssemblyOpen = Export(exports, "mono_domain_assembly_open");
            ulong assemblyGetImage = Export(exports, "mono_assembly_get_image");
            ulong classFromName = Export(exports, "mono_class_from_name");
            ulong methodFromName = Export(exports, "mono_class_get_method_from_name");
            ulong runtimeInvoke = Export(exports, "mono_runtime_invoke");

            scratch = NativeMethods.VirtualAllocEx(handle, 0, (UIntPtr)RemoteCall.ScratchSize, NativeMethods.MEM_COMMIT | NativeMethods.MEM_RESERVE, NativeMethods.PAGE_EXECUTE_READWRITE);
            if (scratch == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "VirtualAllocEx 失败。");

            ulong stringCursor = scratch + 0x1000;
            ulong WriteString(string text)
            {
                byte[] data = Encoding.UTF8.GetBytes(text + "\0");
                if (stringCursor + (ulong)data.Length >= scratch + 0x8000)
                    throw new InvalidOperationException("远程字符串空间不足。");
                RemoteCall.Write(handle, stringCursor, data);
                ulong result = stringCursor;
                stringCursor += (ulong)((data.Length + 15) & ~15);
                return result;
            }

            ulong rootDomain = 0;
            ulong Call(ulong function, params ulong[] args)
                => RemoteCall.Execute(handle, scratch, rootDomain, attach, function, args);

            rootDomain = RemoteCall.Execute(handle, scratch, 0, 0, getRootDomain);
            if (rootDomain == 0) throw new InvalidOperationException("mono_get_root_domain 返回空。");
            Call(attach, rootDomain);

            string payloadPath = Path.Combine(payloadDirectory, "Thronefall.Trainer.dll");
            if (!File.Exists(payloadPath)) throw new FileNotFoundException("缺少 payload DLL。", payloadPath);

            var dependencies = Directory.GetFiles(payloadDirectory, "*.dll")
                .Where(path => !string.Equals(Path.GetFullPath(path), Path.GetFullPath(payloadPath), StringComparison.OrdinalIgnoreCase))
                .ToList();

            ulong LoadAssembly(string path)
            {
                ulong pathAddress = WriteString(path);
                return Call(domainAssemblyOpen, rootDomain, pathAddress);
            }

            for (int pass = 0; pass < 8 && dependencies.Count > 0; pass++)
            {
                var pending = new List<string>();
                foreach (string dependency in dependencies)
                {
                    try
                    {
                        if (LoadAssembly(dependency) == 0) pending.Add(dependency);
                    }
                    catch
                    {
                        pending.Add(dependency);
                    }
                }
                if (pending.Count == dependencies.Count) break;
                dependencies = pending;
            }

            ulong payload = LoadAssembly(payloadPath);
            if (payload == 0) throw new InvalidOperationException("Mono 拒绝加载 payload：" + payloadPath);

            ulong image = Call(assemblyGetImage, payload);
            if (image == 0) throw new InvalidOperationException("mono_assembly_get_image 返回空。");

            ulong classPointer = Call(classFromName, image, WriteString(""), WriteString("TrainerBootstrap"));
            if (classPointer == 0) throw new InvalidOperationException("未找到 TrainerBootstrap 类。");

            ulong method = Call(methodFromName, classPointer, WriteString("Install"), 0);
            if (method == 0) throw new InvalidOperationException("未找到 TrainerBootstrap.Install()。");

            ulong exceptionSlot = scratch + RemoteCall.ExceptionOffset;
            RemoteCall.Write(handle, exceptionSlot, new byte[8]);
            Call(runtimeInvoke, method, 0, 0, exceptionSlot);
            ulong exception = RemoteCall.ReadUInt64(handle, exceptionSlot);
            if (exception != 0)
            {
                exports.TryGet("mono_object_to_string", out ulong objectToString);
                exports.TryGet("mono_string_length", out ulong stringLength);
                exports.TryGet("mono_string_chars", out ulong stringChars);
                throw new InvalidOperationException("托管入口异常：" + ReadException(handle, Call, exception, objectToString, stringLength, stringChars));
            }

            return "payload 已加载：" + Path.GetFileName(payloadPath) + "；模块=" + Path.GetFileName(modulePath);
        }
        finally
        {
            if (scratch != 0) NativeMethods.VirtualFreeEx(handle, scratch, UIntPtr.Zero, NativeMethods.MEM_RELEASE);
            NativeMethods.CloseHandle(handle);
        }
    }

    private static string ReadException(IntPtr handle, Func<ulong, ulong[], ulong> call, ulong exception, ulong objectToString, ulong stringLength, ulong stringChars)
    {
        try
        {
            if (objectToString == 0 || stringLength == 0 || stringChars == 0) return "(无法读取异常消息)";
            ulong text = call(objectToString, new[] { exception, 0UL });
            if (text == 0) return "(无消息)";
            int length = (int)call(stringLength, new[] { text });
            ulong chars = call(stringChars, new[] { text });
            if (length <= 0 || chars == 0) return "(无消息)";
            length = Math.Min(length, 4096);
            var buffer = new byte[length * 2];
            PeExports.Read(handle, chars, buffer);
            return Encoding.Unicode.GetString(buffer);
        }
        catch
        {
            return "(无法读取异常消息)";
        }
    }

    private static bool TryFindMonoModule(int processId, out ulong moduleBase, out string modulePath)
    {
        moduleBase = 0;
        modulePath = null;
        using (Process process = Process.GetProcessById(processId))
        {
            foreach (ProcessModule module in process.Modules)
            {
                if (MonoModuleNames.Any(name => string.Equals(name, module.ModuleName, StringComparison.OrdinalIgnoreCase)))
                {
                    moduleBase = (ulong)module.BaseAddress.ToInt64();
                    modulePath = module.FileName;
                    return true;
                }
            }
        }
        return false;
    }

    private static ulong Export(PeExports exports, string name)
    {
        if (!exports.TryGet(name, out ulong address))
            throw new MissingMethodException("Mono 缺少导出：" + name);
        return address;
    }
}
