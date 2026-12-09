// 游戏专用来源跟踪：为原生未传伤害来源的爆炸/持续技能提供已核实的调用来源。
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Host
{
    internal sealed class DamageSources
    {
        private DamageSources() { }
        private static readonly List<Scope> Stack = new List<Scope>();
        private static readonly Dictionary<object, Scope> Acting = new Dictionary<object, Scope>();
        private static readonly Dictionary<Component, object> Owners = new Dictionary<Component, object>();
        private static readonly Type Projectile = GameApi.Type("AimbotProjectile");
        private static readonly FieldInfo FiredBy = Compatibility.Field(Projectile, "firedBy", GameApi.TaggedType);
        private static readonly FieldInfo BoomerangSource = Compatibility.Field(GameApi.Type("BoomerangProjectile"), "source", GameApi.TaggedType);
        private static readonly Type Dealer = GameApi.Type("WeaponDamageDealer");
        internal static object Current => Stack.Count == 0 ? null : GameApi.Live(Stack[Stack.Count - 1].Source);
        internal static void Install(Harmony harmony)
        {
            foreach (var method in GameApi.AttackMethods()) PatchActor(harmony, method);
            var weaponAttack = GameApi.Method("Weapon", "Attack", typeof(void), typeof(Vector3), GameApi.Type("Hp"), typeof(Vector3), GameApi.TaggedType, typeof(float), typeof(float));
            FeaturePatch.Prefix<DamageSources>(harmony, weaponAttack, nameof(WeaponPrefix));
            FeaturePatch.Postfix<DamageSources>(harmony, weaponAttack, nameof(ScopePostfix));
            foreach (var type in Projectile.Assembly.GetTypes())
            {
                if (!Projectile.IsAssignableFrom(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.Name == "Fire")
                    {
                        FeaturePatch.Prefix<DamageSources>(harmony, method, nameof(FirePrefix));
                        FeaturePatch.Postfix<DamageSources>(harmony, method, nameof(ActorPostfix));
                    }
                    else if (method.Name == "Update" || method.Name == "DestroyProjectile") PatchActor(harmony, method);
                    if (method.Name == "SpawnWeaponObjectOnHit" || method.Name == "SpawnProjectileObjectOnHit")
                        FeaturePatch.Transpiler<DamageSources>(harmony, method, nameof(Spawns));
                }
            }
            foreach (string type in new[] { "SpawnMA", "SpawnWithFreeMA" })
                FeaturePatch.Transpiler<DamageSources>(harmony, GameApi.Method(type, "Attack", typeof(void)), nameof(Spawns));
            foreach (string type in new[] { "SpawnAttackAfter", "SpawnAttackOnCollision", "AttackByTimeOrCollision" })
                foreach (var method in GameApi.Type(type).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (method.Name == "Update" || method.Name == "Fire" || method.Name == "Detonate" || method.Name == "OnTriggerEnter") PatchActor(harmony, method);
            FeaturePatch.Prefix<DamageSources>(harmony, GameApi.Method("HealAndDamageArea", "OnEnable", typeof(void)), nameof(AreaEnabled));
            FeaturePatch.Postfix<DamageSources>(harmony, GameApi.Method("HealAndDamageArea", "OnDisable", typeof(void)), nameof(AreaDisabled));
            PatchActor(harmony, GameApi.Method("HealAndDamageArea", "EffectTick", typeof(bool)));
        }
        private static void PatchActor(Harmony harmony, MethodInfo method)
        {
            FeaturePatch.Prefix<DamageSources>(harmony, method, nameof(ActorPrefix));
            FeaturePatch.Postfix<DamageSources>(harmony, method, nameof(ActorPostfix));
        }
        internal static Scope Enter(object source)
        {
            source = GameApi.Live(source);
            if (source == null) return null;
            var owner = GameApi.Owner(source);
            if (!owner) return null;
            var scope = new Scope(owner); Stack.Add(scope); return scope;
        }
        private static object Owner(object actor)
        {
            if (actor is Component component && Owners.TryGetValue(component, out var value)) return GameApi.Live(value);
            if (BoomerangSource.DeclaringType.IsInstanceOfType(actor)) return GameApi.Live(BoomerangSource.GetValue(actor));
            if (Projectile.IsInstanceOfType(actor)) return GameApi.Live(FiredBy.GetValue(actor));
            return GameApi.Owner(actor);
        }
        internal static void ActorPrefix(object __instance, out Scope __state)
        {
            __state = null;
            if (Acting.ContainsKey(__instance)) return;
            __state = Enter(Owner(__instance));
            if (__state != null) Acting.Add(__instance, __state);
        }
        internal static void FirePrefix(object __instance, object _firedBy, out Scope __state)
        {
            __state = null;
            if (Acting.ContainsKey(__instance)) return;
            __state = Enter(_firedBy);
            if (__state != null) Acting.Add(__instance, __state);
        }
        internal static void ActorPostfix(object __instance, Scope __state)
        {
            if (__state == null) return;
            __state.Dispose(); Acting.Remove(__instance);
        }
        internal static void WeaponPrefix(object _attacker, out Scope __state) => __state = Enter(_attacker);
        internal static void ScopePostfix(Scope __state) => __state?.Dispose();
        internal static void AreaEnabled(object __instance)
        {
            var component = (Component)__instance; Owners.Remove(component);
            if (Current != null) Owners[component] = Current;
        }
        internal static void AreaDisabled(object __instance) => Owners.Remove((Component)__instance);
        internal static void RememberSpawn(UnityEngine.Object value)
        {
            if (Current == null || !(value is GameObject obj)) return;
            foreach (var component in obj.GetComponentsInChildren<MonoBehaviour>(true))
                if (component && (Dealer.IsInstanceOfType(component) || component.GetType().Name == "SpawnAttackAfter"
                    || component.GetType().Name == "SpawnAttackOnCollision" || component.GetType().Name == "AttackByTimeOrCollision")) Owners[component] = Current;
        }
        internal static IEnumerable<CodeInstruction> Spawns(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(UnityEngine.Object) && method.Name == "Instantiate"
                    && typeof(UnityEngine.Object).IsAssignableFrom(method.ReturnType))
                {
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamageSources), nameof(RememberSpawn)));
                }
            }
        }
        internal static void RestorePending()
        {
            Stack.Clear(); Acting.Clear();
            List<Component> dead = null;
            foreach (var pair in Owners) if (!pair.Key) { if (dead == null) dead = new List<Component>(); dead.Add(pair.Key); }
            if (dead != null) foreach (var key in dead) Owners.Remove(key);
        }
        internal static void Clear() { RestorePending(); Owners.Clear(); }
        internal sealed class Scope : IDisposable
        {
            internal readonly object Source;
            internal Scope(object source) { Source = source; }
            public void Dispose() => Stack.Remove(this);
        }
    }
}
