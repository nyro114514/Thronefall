// 游戏专用命中链路：仅当前来源的调用栈/已登记的生成物生效，不修改共享Weapon或prefab。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Host
{
    internal sealed class AttackReach
    {
        private AttackReach() { }
        internal static readonly FieldInfo PriorityAttackDistance = Compatibility.Field(GameApi.Type("TargetPriorityExt"), "attackDistance", typeof(float));
        private static readonly Type WeaponType = GameApi.Type("Weapon");
        private static readonly Type ProjectileType = GameApi.Type("AimbotProjectile");
        private static readonly Type SplashType = GameApi.Type("SplashDamageArea");
        private static readonly FieldInfo AttackerFx = Compatibility.Field(WeaponType, "fxSpawnOnAttacker", typeof(GameObject));
        private static readonly FieldInfo SplashRadius = Compatibility.Field(SplashType, "sphereRadius", typeof(float));
        private static readonly FieldInfo SplashBox = Compatibility.Field(SplashType, "boxSize", typeof(Vector3));
        private static readonly FieldInfo SplashShape = Compatibility.Field(SplashType, "shape", GameApi.Type("SplashDamageArea+EShape"));
        private static readonly FieldInfo ProjectileSource = Compatibility.Field(ProjectileType, "firedBy", GameApi.TaggedType);
        private static readonly FieldInfo BoomerangSource = Compatibility.Field(GameApi.Type("BoomerangProjectile"), "source", GameApi.TaggedType);
        private static readonly FieldInfo ExplosionPriority = Compatibility.Field(GameApi.Type("ExplosionWeapon"), "targetPriority", GameApi.PriorityType);
        private static readonly List<Context> Contexts = new List<Context>();
        private static readonly List<SplashContext> Splashes = new List<SplashContext>();
        private static readonly Dictionary<object, Context> Acting = new Dictionary<object, Context>();
        private static readonly Dictionary<Component, object> Owners = new Dictionary<Component, object>();
        private static readonly Dictionary<object, AttackRange.Frame> Effects = new Dictionary<object, AttackRange.Frame>();
        private static Context Current => Contexts.Count == 0 ? null : Contexts[Contexts.Count - 1];

        internal static void Install(Harmony harmony)
        {
            var spawnFx = GameApi.Method("Weapon", "SpawnAttackFx", typeof(void), typeof(GameObject), typeof(Vector3), typeof(Vector3), GameApi.Type("Hp"), typeof(Vector3), GameApi.TaggedType, typeof(float), typeof(bool));
            FeaturePatch.Prefix<AttackReach>(harmony, spawnFx, nameof(FxPrefix));
            FeaturePatch.Postfix<AttackReach>(harmony, spawnFx, nameof(FxPostfix));
            var areaQuery = GameApi.Method("SplashDamageArea", "AddReiveDamageHpScriptsInAreaToList", typeof(void), typeof(List<>).MakeGenericType(GameApi.Type("Hp")));
            FeaturePatch.Prefix<AttackReach>(harmony, areaQuery, nameof(ShapePrefix));
            FeaturePatch.Transpiler<AttackReach>(harmony, areaQuery, nameof(ShapeArguments));
            FeaturePatch.Prefix<AttackReach>(harmony, GameApi.Method("ExplosionWeapon", "Explode", typeof(int), typeof(Transform), typeof(Action), typeof(Action), typeof(float), typeof(float)), nameof(ExplosionPrefix));

            foreach (var type in ProjectileType.Assembly.GetTypes())
            {
                if (!ProjectileType.IsAssignableFrom(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.Name == "Fire")
                    {
                        FeaturePatch.Prefix<AttackReach>(harmony, method, nameof(ProjectilePrefix));
                        FeaturePatch.Postfix<AttackReach>(harmony, method, nameof(ActorPostfix));
                    }
                    else if (method.Name == "Update" || method.Name == "DestroyProjectile") ActorPatch(harmony, method);
                    if (method.Name == "SpawnWeaponObjectOnHit" || method.Name == "SpawnProjectileObjectOnHit")
                        FeaturePatch.Transpiler<AttackReach>(harmony, method, nameof(TrackSpawns));
                }
            }
            foreach (string type in new[] { "SpawnMA", "SpawnWithFreeMA" })
                FeaturePatch.Transpiler<AttackReach>(harmony, GameApi.Method(type, "Attack", typeof(void)), nameof(TrackSpawns));
            foreach (string type in new[] { "SpawnAttackAfter", "SpawnAttackOnCollision", "AttackByTimeOrCollision" })
                foreach (var method in GameApi.Type(type).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (method.Name == "Update" || method.Name == "Fire" || method.Name == "Detonate" || method.Name == "OnTriggerEnter") ActorPatch(harmony, method);

            var healArea = GameApi.Type("HealAndDamageArea");
            FeaturePatch.Prefix<AttackReach>(harmony, Compatibility.Method(healArea, "OnEnable", typeof(void), Type.EmptyTypes), nameof(AreaEnabled));
            FeaturePatch.Postfix<AttackReach>(harmony, Compatibility.Method(healArea, "OnDisable", typeof(void), Type.EmptyTypes), nameof(AreaDisabled));
            var tick = Compatibility.Method(healArea, "EffectTick", typeof(bool), Type.EmptyTypes);
            FeaturePatch.Prefix<AttackReach>(harmony, tick, nameof(AreaPrefix));
            FeaturePatch.Postfix<AttackReach>(harmony, tick, nameof(AreaPostfix));
        }
        private static void ActorPatch(Harmony harmony, MethodInfo method)
        {
            FeaturePatch.Prefix<AttackReach>(harmony, method, nameof(ActorPrefix));
            FeaturePatch.Postfix<AttackReach>(harmony, method, nameof(ActorPostfix));
        }
        internal static Context Enter(object source)
        {
            if (!AttackRange.TryFactor(source, out _)) return null;
            var context = new Context(source); Contexts.Add(context); return context;
        }
        private static object Owner(object actor)
        {
            if (actor is Component component && Owners.TryGetValue(component, out var owner)) return owner;
            if (BoomerangSource.DeclaringType.IsInstanceOfType(actor)) return GameApi.Live(BoomerangSource.GetValue(actor));
            return ProjectileType.IsInstanceOfType(actor) ? GameApi.Live(ProjectileSource.GetValue(actor)) : null;
        }
        internal static void ActorPrefix(object __instance, out Context __state)
        {
            __state = null;
            if (Acting.ContainsKey(__instance)) return;
            __state = Enter(Owner(__instance));
            if (__state != null) Acting.Add(__instance, __state);
        }
        internal static void ActorPostfix(object __instance, Context __state)
        {
            if (__state == null) return;
            __state.Dispose(); Acting.Remove(__instance);
        }
        internal static void ProjectilePrefix(object __instance, object _firedBy, ref float _chaseRange, out Context __state)
        {
            __state = null;
            if (Acting.ContainsKey(__instance) || !AttackRange.TryFactor(_firedBy, out float factor)) return;
            __state = Enter(_firedBy); Acting.Add(__instance, __state);
            _chaseRange = NumberRules.Multiply(_chaseRange, factor);
        }
        internal static void FxPrefix(object __instance, GameObject _fxPrefab, Vector3 _spawnPosition, object _attacker, out SplashContext __state)
        {
            __state = null;
            // 只扩大施放者处的近战判定；命中目标处的爆炸不会把中心再向远方推一次。
            if (_fxPrefab != (GameObject)AttackerFx.GetValue(__instance)) return;
            object source = GameApi.Live(_attacker) ?? Current?.Source;
            if (!AttackRange.TryFactor(source, out float factor) || factor == 1) return;
            __state = new SplashContext(_spawnPosition, factor); Splashes.Add(__state);
        }
        internal static void FxPostfix(SplashContext __state) { if (__state != null) Splashes.Remove(__state); }
        internal static bool ShapePrefix(object __instance)
        {
            if (Splashes.Count == 0) return true;
            // 部分特效有未使用的NaN尺寸或暂时无效的子物体坐标；不能因此打断整次攻击。
            if (!ShapeState.CanScale((Component)__instance, Splashes[Splashes.Count - 1])) return false;
            return true;
        }
        internal static Vector3 QueryPosition(Transform transform)
        {
            var position = transform.position;
            if (Splashes.Count == 0) return position;
            var context = Splashes[Splashes.Count - 1];
            return context.Origin + ShapeState.Scale(position - context.Origin, context.Factor);
        }
        internal static float QueryRadius(object area)
        {
            float value = (float)SplashRadius.GetValue(area);
            return Splashes.Count == 0 ? value : NumberRules.Multiply(value, Splashes[Splashes.Count - 1].Factor);
        }
        internal static Vector3 QueryBox(object area)
        {
            var value = (Vector3)SplashBox.GetValue(area);
            return Splashes.Count == 0 ? value : ShapeState.Scale(value, Splashes[Splashes.Count - 1].Factor);
        }
        internal static IEnumerable<CodeInstruction> ShapeArguments(IEnumerable<CodeInstruction> instructions)
        {
            var position = typeof(Transform).GetProperty("position").GetGetMethod();
            foreach (var instruction in instructions)
            {
                string replacement = null;
                if (instruction.Calls(position)) replacement = nameof(QueryPosition);
                else if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, SplashRadius)) replacement = nameof(QueryRadius);
                else if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, SplashBox)) replacement = nameof(QueryBox);
                if (replacement != null) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(AttackReach), replacement); }
                yield return instruction;
            }
        }
        internal static bool ExplosionPrefix(object __instance, ref float maxRange, ref int __result)
        {
            if (!AttackRange.TryFactor(Current?.Source, out float factor)) return true;
            if (factor == 0) { __result = 0; return false; }
            float original = maxRange > 0 ? maxRange : (float)GameApi.PriorityRange.GetValue(ExplosionPriority.GetValue(__instance));
            maxRange = NumberRules.Multiply(original, factor);
            return true;
        }
        internal static void AreaEnabled(object __instance)
        {
            var component = (Component)__instance;
            Owners.Remove(component);
            if (Current != null) Owners[component] = Current.Source;
        }
        internal static void AreaDisabled(object __instance) => Owners.Remove((Component)__instance);
        internal static void AreaPrefix(object __instance, out AttackRange.Frame __state)
        {
            __state = null;
            object owner = Owner(__instance) ?? Current?.Source;
            if (Effects.ContainsKey(__instance) || !AttackRange.TryFactor(owner, out float factor)) return;
            __state = new AttackRange.Frame(__instance) { Context = Enter(owner) };
            Effects.Add(__instance, __state);
            __state.Scale(__instance, Compatibility.Field(__instance.GetType(), "range", typeof(float)), factor);
        }
        internal static void AreaPostfix(AttackRange.Frame __state)
        {
            if (__state == null) return;
            __state.Restore(); Effects.Remove(__state.Owner);
        }
        internal static void RememberSpawn(UnityEngine.Object value)
        {
            if (Current == null || !(value is GameObject obj)) return;
            // 只扫描刚生成的效果，不逐帧或全场扫描。延迟攻击保留原施放者，未知来源不猜为国王。
            foreach (var component in obj.GetComponentsInChildren<MonoBehaviour>(true))
                if (component && (component.GetType().Name == "SpawnAttackAfter" || component.GetType().Name == "SpawnAttackOnCollision"
                    || component.GetType().Name == "AttackByTimeOrCollision" || GameApi.Type("WeaponDamageDealer").IsInstanceOfType(component)))
                    Owners[component] = Current.Source;
        }
        internal static IEnumerable<CodeInstruction> TrackSpawns(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(UnityEngine.Object)
                    && method.Name == "Instantiate" && typeof(UnityEngine.Object).IsAssignableFrom(method.ReturnType))
                {
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AttackReach), nameof(RememberSpawn)));
                }
            }
        }
        internal static void RestorePending()
        {
            foreach (var effect in Effects.Values) effect.Restore(); Effects.Clear();
            foreach (var context in Acting.Values) context.Dispose(); Acting.Clear();
            Contexts.Clear(); Splashes.Clear();
            // 只清理已销毁的已登记效果，不扫描场景。
            List<Component> dead = null;
            foreach (var pair in Owners) if (!pair.Key) { if (dead == null) dead = new List<Component>(); dead.Add(pair.Key); }
            if (dead != null) foreach (var key in dead) Owners.Remove(key);
        }
        internal static void Clear() { RestorePending(); Owners.Clear(); }
        internal sealed class Context : IDisposable
        {
            internal readonly object Source;
            internal Context(object source) { Source = source; }
            public void Dispose() => Contexts.Remove(this);
        }
        internal sealed class SplashContext
        {
            internal readonly Vector3 Origin;
            internal readonly float Factor;
            internal SplashContext(Vector3 origin, float factor) { Origin = origin; Factor = factor; }
        }
        internal static class ShapeState
        {
            internal static bool CanScale(Component area, SplashContext context)
            {
                if (!Finite(area.transform.position) || !Finite(context.Origin)) return false;
                bool box = Convert.ToInt32(SplashShape.GetValue(area)) == 1;
                return box ? Finite((Vector3)SplashBox.GetValue(area)) : NumberRules.IsFinite((float)SplashRadius.GetValue(area));
            }
            private static bool Finite(Vector3 value) => NumberRules.IsFinite(value.x) && NumberRules.IsFinite(value.y) && NumberRules.IsFinite(value.z);
            internal static Vector3 Scale(Vector3 value, float factor) => new Vector3(Signed(value.x, factor), Signed(value.y, factor), Signed(value.z, factor));
            private static float Signed(float value, float factor) => Math.Sign(value) * NumberRules.Multiply(Math.Abs(value), factor);
        }
    }
}
