// [FIXED] Harmony 版本兼容：逐个方法按 ID 卸载，避开已过时的 UnpatchAll(id)。
using System.Linq;
using HarmonyLib;

namespace Thronefall.Trainer
{
    internal static class HarmonyCompat
    {
        internal static void Unpatch(Harmony harmony, string harmonyId)
        {
            if (harmony == null || harmonyId == null) return;
            foreach (var method in harmony.GetPatchedMethods().ToArray())
                harmony.Unpatch(method, HarmonyPatchType.All, harmonyId);
        }
    }
}
