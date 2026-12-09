using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace Thronefall.Trainer
{
    // 借鉴 Xocks 的 fail-closed 策略；绑定本机静态核对过的完整程序集，不复用旧内存偏移。
    internal static class Compatibility
    {
        // 填写实际目标游戏的核对结果；空白不能变成允许补丁。
        internal static Dictionary<string, string> Hashes => GameProfile.AssemblyHashes;

        internal static void CheckFiles(string managedDirectory)
        {
            if (Hashes.Count == 0) throw new InvalidOperationException("尚未登记已核对的目标游戏程序集；增强保持关闭。");
            foreach (var entry in Hashes)
            {
                using var stream = File.OpenRead(Path.Combine(managedDirectory, entry.Key));
                using var sha = SHA256.Create();
                string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!string.Equals(actual, entry.Value, StringComparison.Ordinal))
                    throw new InvalidOperationException($"未知版本：{entry.Key}，请重新检查兼容性。");
            }
        }

        internal static MethodInfo Method(Type type, string name, Type returnType, Type[] parameters, bool isStatic = false)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            var method = type.GetMethod(name, flags, null, parameters, null);
            if (method == null || method.IsStatic != isStatic || method.ReturnType != returnType || method.ContainsGenericParameters)
                throw new MissingMethodException($"接口不匹配：{type.FullName}.{name}({string.Join(",", (IEnumerable<Type>)parameters)}) → {returnType.FullName}");
            return method;
        }

        internal static FieldInfo Field(Type type, string name, Type fieldType, bool isStatic = false)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (field == null || field.FieldType != fieldType || field.IsStatic != isStatic)
                throw new MissingFieldException($"字段不匹配：{type.FullName}.{name} → {fieldType.FullName}");
            return field;
        }
    }
}
