using HarmonyLib;

namespace Thronefall.Trainer.Host
{
    internal sealed class DamageMultiplier : HostFeature
    {
        private readonly TargetSelection _targets = new TargetSelection("伤害倍率");
        private readonly ConfigEntry<float> _factor = GameControls.Number("伤害倍率", "倍率", 2);
        private static DamageMultiplier _active;
        
        public override string Id => "damage_multiplier";
        public override string Page => "战斗与移动";
        public override string Title => "伤害倍率";
        public override string Note => "按攻击来源多选，覆盖普通攻击及已识别来源的爆炸、延迟和持续伤害。只放大正数伤害，不改变治疗；0倍可取消所选来源的伤害。";
        public override Persistence Persistence => Persistence.LocalOnly;
        protected override void OnBuildControls(FeatureControls ui)
        {
            ui.Number("伤害倍率", () => _factor.Value, value => _factor.Value = value);
            _targets.Draw(ui);
        }
        protected override void OnEnable(Harmony harmony)
        {
            DamageSources.Install(harmony);
            FeaturePatch.Prefix<DamageMultiplier>(harmony, GameApi.Method("Hp", "TakeDamage", typeof(bool), typeof(float), GameApi.TaggedType, typeof(bool), typeof(bool)), nameof(Prefix));
            _active = this;
        }
        protected override void OnDisable() { _active = null; DamageSources.Clear(); }
        internal static void Prefix(ref float __0, object __1)
        {
            var feature = _active;
            object source = GameApi.Live(__1) ?? DamageSources.Current;
            if (feature != null && __0 > 0 && feature._targets.Matches(source)) __0 = NumberRules.Multiply(__0, GameControls.Finite(feature._factor.Value, 1));
        }
    }
}
