// [FIXED] 补丁安装器：Game/ 目录只能通过它挂补丁，便于统一审计。
using System.Reflection;
using HarmonyLib;

namespace Thronefall.Trainer
{
    internal static class FeaturePatch
    {
        internal static void Transpiler<T>(Harmony harmony, MethodInfo target, string methodName)
        {
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(T), methodName));
        }

        internal static void Prefix<T>(Harmony harmony, MethodInfo target, string methodName)
        {
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(T), methodName));
        }

        internal static void Postfix<T>(Harmony harmony, MethodInfo target, string methodName)
        {
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(T), methodName));
        }
    }
}
