using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer
{
    internal sealed class AdapterTargetPolicy : ITargetPolicy
    {
        public bool IsOtherPlayer(object entity) => GameAdapter.IsOtherPlayer(entity);
        public bool IsLocalUsable(object entity) => GameAdapter.IsLocalUsable(entity);
    }

    internal static partial class GameAdapter
    {
        private static readonly ITargetPolicy TargetPolicy = new AdapterTargetPolicy();
        private static Func<bool> _blocked;
        internal static ITargetPolicy Policy => TargetPolicy;
        internal static NetworkRole Role => LocalPlayer != null ? NetworkRole.Singleplayer : NetworkRole.Unknown;
        internal static object LocalPlayer => GameApi.Live(GameApi.PlayerInstance.GetValue(null));
        internal static bool IsLocalPlayer(object entity)
        {
            var player = LocalPlayer as Component;
            var component = entity as Component;
            return player && component && (component.transform == player.transform || component.transform.IsChildOf(player.transform));
        }
        internal static bool IsOtherPlayer(object entity)
        {
            var owner = GameApi.Owner(entity);
            return owner && GameApi.HasTag(owner, "Player") && !IsLocalPlayer(owner);
        }
        internal static bool IsLocalUsable(object entity) => IsLocalPlayer(entity);
        internal static bool IsHost => Role == NetworkRole.Singleplayer;
        internal static bool IsServer => IsHost;
        internal static MethodInfo MainThreadAnchor => GameProfile.MainThreadAnchor;
        internal static object Context => LocalPlayer;
        internal static bool IsSafeMenuContext => LocalPlayer == null;
        internal static string Status => LocalPlayer == null ? "等待进入关卡；已保存的功能选择会自动恢复。快速结算独立可用。" : "国王已定位。范围、伤害与攻速分别多选对象；切关后自动恢复保存的组合。";

        internal static void InstallInputProtection(Harmony harmony, Func<bool> blocked)
        {
            _blocked = blocked ?? throw new ArgumentNullException(nameof(blocked));
            var player = GameApi.Type("Rewired.Player", "Rewired_Core");
            foreach (string name in new[] { "GetButton", "GetButtonDown", "GetButtonUp" })
                FeaturePatch.Prefix<InputProtection>(harmony, Compatibility.Method(player, name, typeof(bool), new[] { typeof(string) }), nameof(InputProtection.Button));
            foreach (string name in new[] { "GetAxis", "GetAxisRaw" })
                FeaturePatch.Prefix<InputProtection>(harmony, Compatibility.Method(player, name, typeof(float), new[] { typeof(string) }), nameof(InputProtection.Axis));
            FeaturePatch.Prefix<InputProtection>(harmony, GameApi.Method("ManualAttack", "TryToAttack", typeof(void)), nameof(InputProtection.Attack));
            FeaturePatch.Prefix<InputProtection>(harmony, GameApi.Method("PlayerInteraction", "RunInteraction", typeof(void)), nameof(InputProtection.Interact));
            FeaturePatch.Prefix<InputProtection>(harmony, GameApi.Method("ManualAttack", "Tick", typeof(void)), nameof(InputProtection.Tick));
            FeaturePatch.Prefix<InputProtection>(harmony, GameApi.Method("PlayerMovement", "MoveScript", typeof(void), typeof(Vector2)), nameof(InputProtection.Move));
        }

        internal static void Tick() { Host.AttackRange.RestorePending(); Host.DamageSources.RestorePending(); RunChecks(); }
        static partial void RunChecks();
        internal static void DisableFeatures() { Host.AttackRange.RestorePending(); Host.DamageSources.RestorePending(); }

        private sealed class InputProtection
        {
            private static bool Blocked => _blocked != null && _blocked();
            internal static bool Button(ref bool __result) { if (!Blocked) return true; __result = false; return false; }
            internal static bool Axis(ref float __result) { if (!Blocked) return true; __result = 0; return false; }
            internal static bool Attack(object __instance) => !Blocked || !IsLocalPlayer(GameApi.Owner(__instance));
            internal static bool Interact(object __instance) => !Blocked || !IsLocalPlayer(__instance);
            internal static void Tick(object __instance)
            {
                if (Blocked && IsLocalPlayer(GameApi.Owner(__instance))) GameApi.ManualBuffer.SetValue(__instance, -1f);
            }
            internal static void Move(object __instance, ref Vector2 __0)
            {
                if (Blocked && IsLocalPlayer(__instance)) __0 = Vector2.zero;
            }
        }
    }
}
