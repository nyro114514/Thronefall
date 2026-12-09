using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Host
{
    internal sealed class AttackSpeed : HostFeature
    {
        private readonly ConfigEntry<float> _factor = GameControls.Number("普通攻击攻速", "倍率", 2);
        private readonly TargetSelection _targets = new TargetSelection("普通攻击攻速");
        private static AttackSpeed _active;
        private static readonly MethodInfo DeltaGetter = typeof(Time).GetProperty("deltaTime").GetGetMethod();
        public override string Id => "attack_speed";
        public override string Page => "战斗与移动";
        public override string Title => "普通攻击攻速";
        public override string Note => "只改变所选对象的普通攻击计时；0 暂停普通攻击，1 为原速。主动技能冷却、移动与动画速度保持原样。极高倍率仍受游戏每帧攻击次数限制。";
        public override Persistence Persistence => Persistence.LocalOnly;
        protected override void OnBuildControls(FeatureControls ui)
        {
            ui.Number("攻速倍率", () => _factor.Value, value => _factor.Value = value);
            _targets.Draw(ui);
        }
        protected override void OnEnable(Harmony harmony)
        {
            int count = 0;
            foreach (var type in GameApi.AutoType.Assembly.GetTypes())
            {
                if (!GameApi.AutoType.IsAssignableFrom(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.GetMethodBody() == null || !HasTimer(OriginalInstructions(method))) continue;
                    FeaturePatch.Transpiler<AttackSpeed>(harmony, method, nameof(Timers));
                    FeaturePatch.Prefix<AttackSpeed>(harmony, method, nameof(CanTick));
                    count++;
                }
            }
            if (count == 0) throw new MissingMethodException("没有发现已核实的普通攻击计时器。");
            var manualTick = GameApi.Method("ManualAttack", "Tick", typeof(void));
            if (!HasTimer(OriginalInstructions(manualTick))) throw new MissingMethodException("国王普通攻击计时器签名已变化。");
            FeaturePatch.Transpiler<AttackSpeed>(harmony, manualTick, nameof(Timers));
            FeaturePatch.Prefix<AttackSpeed>(harmony, manualTick, nameof(CanTick));
            _active = this;
        }
        protected override void OnDisable() => _active = null;

        private static IEnumerable<CodeInstruction> OriginalInstructions(MethodInfo target)
        {
            // 模板使用Mono版Harmony；反射避开netstandard与net48的ILGenerator编译期类型差异。
            foreach (var method in typeof(PatchProcessor).GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (method.Name == "GetOriginalInstructions")
                {
                    var args = new object[method.GetParameters().Length]; args[0] = target;
                    return (IEnumerable<CodeInstruction>)method.Invoke(null, args);
                }
            throw new MissingMethodException("Harmony.PatchProcessor.GetOriginalInstructions");
        }
        private static void MoveMetadata(CodeInstruction from, CodeInstruction to, string name)
        {
            var field = typeof(CodeInstruction).GetField(name);
            var source = (IList)field.GetValue(from); var destination = (IList)field.GetValue(to);
            foreach (var value in source) destination.Add(value);
            source.Clear();
        }

        private static bool Selected(object attack)
        {
            var active = _active;
            return active != null && (!GameApi.ManualType.IsInstanceOfType(attack) || (bool)GameApi.ManualAuto.GetValue(attack)) && active._targets.Matches(attack);
        }
        internal static bool CanTick(object __instance) => !Selected(__instance) || GameControls.Finite(_active._factor.Value, 1) > 0;
        internal static float AttackDelta(object attack)
        {
            float delta = Time.deltaTime;
            if (!Selected(attack)) return delta;
            return (float)Math.Min(float.MaxValue, (double)delta * GameControls.Finite(_active._factor.Value, 1));
        }
        internal static float AdvanceTimer(float remaining, object attack)
        {
            if (!Selected(attack)) return remaining - Time.deltaTime;
            // 游戏最多每帧攻击一次，超出的时间不积成负无穷或停用后的长时间连发。
            return (float)Math.Max(-Math.Max(0, Time.deltaTime), (double)remaining - AttackDelta(attack));
        }
        private static bool TimerAt(IList<CodeInstruction> code, int i)
        {
            if (i + 2 >= code.Count || !code[i].Calls(DeltaGetter) || code[i + 1].opcode != OpCodes.Sub || code[i + 2].opcode != OpCodes.Stfld) return false;
            var field = code[i + 2].operand as FieldInfo;
            return field != null && (field.Name == "cooldown" && (field.DeclaringType == GameApi.AutoType || field.DeclaringType == GameApi.ManualType)
                || field.Name == "DamageTimer" && field.DeclaringType.FullName == "AutoAttackFlamethrower+ItemTimer");
        }
        internal static bool HasTimer(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            for (int i = 0; i < code.Count; i++) if (TimerAt(code, i)) return true;
            return false;
        }
        internal static IEnumerable<CodeInstruction> Timers(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var replacement = typeof(AttackSpeed).GetMethod(nameof(AdvanceTimer), BindingFlags.Static | BindingFlags.NonPublic);
            for (int i = 0; i < code.Count; i++)
            {
                if (TimerAt(code, i))
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    MoveMetadata(code[i], load, "labels"); MoveMetadata(code[i], load, "blocks");
                    yield return load;
                    code[i].opcode = OpCodes.Call; code[i].operand = replacement;
                    yield return code[i];
                    i++; // AdvanceTimer 已包含减法，下一条原始 sub 不再执行。
                    continue;
                }
                yield return code[i];
            }
        }
    }
}
