using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Thronefall.Trainer.Host
{
    internal sealed class AttackRange : HostFeature
    {
        private readonly TargetSelection _targets = new TargetSelection("攻击范围");
        private readonly ConfigEntry<float> _factor = GameControls.Number("攻击范围", "倍率", 2);
        private static AttackRange _active;
        private static readonly Dictionary<object, Frame> Pending = new Dictionary<object, Frame>();
        private static readonly Dictionary<Type, FieldInfo[]> Fields = new Dictionary<Type, FieldInfo[]>();
        
        public override string Id => "attack_range";
        public override string Page => "战斗与移动";
        public override string Title => "攻击范围";
        public override string Note => "同步修改索敌、近战伤害区域、技能有效距离和投射物追踪距离。可多选来源；保留最小射程、伤害数值与地形阻挡，特效大小保持原样。";
        public override Persistence Persistence => Persistence.LocalOnly;
        protected override void OnBuildControls(FeatureControls ui)
        {
            ui.Number("有效攻击范围倍率", () => _factor.Value, value => _factor.Value = value);
            _targets.Draw(ui);
        }
        protected override void OnEnable(Harmony harmony)
        {
            foreach (var method in GameApi.AttackMethods())
            {
                FeaturePatch.Prefix<AttackRange>(harmony, method, nameof(Prefix));
                FeaturePatch.Postfix<AttackRange>(harmony, method, nameof(Postfix));
            }
            AttackReach.Install(harmony);
            _active = this;
        }
        protected override void OnDisable() { _active = null; RestorePending(); AttackReach.Clear(); }

        internal static bool TryFactor(object source, out float factor)
        {
            factor = _active == null ? 1 : GameControls.Finite(_active._factor.Value, 1);
            return _active != null && _active._targets.Matches(source);
        }

        // 仅在当前攻击调用栈内覆盖参数，结束立即恢复。嵌套 override/base 去重。
        internal static void Prefix(object __instance, out Frame __state)
        {
            __state = null;
            var feature = _active;
            if (feature == null || Pending.ContainsKey(__instance) || !feature._targets.Matches(__instance)) return;
            float factor = GameControls.Finite(feature._factor.Value, 1);
            var frame = new Frame(__instance);
            frame.Context = AttackReach.Enter(__instance);
            __state = frame;
            Pending.Add(__instance, frame);
            try
            {
                foreach (var field in RangeFields(__instance.GetType()))
                {
                    if (field.FieldType == typeof(float)) frame.Scale(__instance, field, factor);
                    else if (field.GetValue(__instance) is IEnumerable list)
                        foreach (object priority in list) if (priority != null)
                        {
                            frame.Scale(priority, GameApi.PriorityRange, factor);
                            if (AttackReach.PriorityAttackDistance.DeclaringType.IsInstanceOfType(priority))
                                frame.Scale(priority, AttackReach.PriorityAttackDistance, factor);
                        }
                }
            }
            catch { frame.Restore(); Pending.Remove(__instance); throw; }
        }
        internal static void Postfix(Frame __state)
        {
            if (__state == null) return;
            __state.Restore(); Pending.Remove(__state.Owner);
        }
        internal static void RestorePending()
        {
            // 原游戏异常跳过 postfix 时，下帧或停用时恢复。
            foreach (var frame in Pending.Values) frame.Restore();
            Pending.Clear();
            AttackReach.RestorePending();
        }
        private static FieldInfo[] RangeFields(Type type)
        {
            if (Fields.TryGetValue(type, out var cached)) return cached;
            var result = new List<FieldInfo>();
            for (var current = type; current != null && current != typeof(UnityEngine.MonoBehaviour); current = current.BaseType)
                foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if ((field.FieldType == typeof(float) && (field.Name == "range" || field.Name == "_range" || field.Name == "maxRange" || field.Name == "_outerRadius" || field.Name == "explosionRange" || field.Name == "nonTargetRange")) ||
                        (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(List<>) && GameApi.PriorityType.IsAssignableFrom(field.FieldType.GetGenericArguments()[0]))) result.Add(field);
            return Fields[type] = result.ToArray();
        }
        internal sealed class Frame
        {
            internal readonly object Owner;
            internal IDisposable Context;
            private readonly List<Edit> _edits = new List<Edit>();
            internal Frame(object owner) => Owner = owner;
            internal void Scale(object target, FieldInfo field, float factor)
            {
                foreach (var edit in _edits) if (ReferenceEquals(edit.Target, target) && edit.Field == field) return;
                float before = (float)field.GetValue(target);
                if (before < 0 || float.IsInfinity(before) || float.IsNaN(before)) return;
                var value = new Edit { Target = target, Field = field, Original = before, Applied = NumberRules.Multiply(before, factor) };
                _edits.Add(value); field.SetValue(target, value.Applied);
            }
            internal void Restore()
            {
                for (int i = _edits.Count - 1; i >= 0; i--)
                {
                    var edit = _edits[i];
                    if (GameApi.Live(edit.Target) == null) continue;
                    if ((float)edit.Field.GetValue(edit.Target) == edit.Applied) edit.Field.SetValue(edit.Target, edit.Original);
                }
                _edits.Clear();
                Context?.Dispose(); Context = null;
            }
        }
        private sealed class Edit { internal object Target; internal FieldInfo Field; internal float Original, Applied; }
    }
}
