using System;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Host
{
    internal sealed class KingCooldown : HostFeature
    {
        private readonly ConfigEntry<float> _speed = GameControls.Number("国王技能冷却", "恢复速度", 2);
        private readonly ConfigEntry<bool> _instant = TrainerBehaviour.Instance.Config.Bind("国王技能冷却", "无冷却", false);
        private static KingCooldown _active;
        private string _message;
        public override string Id => "king_cooldown";
        public override string Page => "角色与生存";
        public override string Title => "国王主动技能冷却";
        public override string Note => "对应当前武器的主动技能（包括回血/增益），不改变自动回血和普通攻击攻速。";
        public override Persistence Persistence => Persistence.LocalOnly;
        protected override void OnBuildControls(FeatureControls ui)
        {
            ui.Number("冷却恢复速度（倍）", () => _speed.Value, value => _speed.Value = value);
            ui.Toggle("无冷却", () => _instant.Value, value => _instant.Value = value);
            var skill = CurrentSkill;
            ui.Label(skill == null ? "尚未装备主动技能。" : "当前技能：" + skill.GetType().Name + "；剩余 " + Mathf.Max(0, (float)GameApi.ManualCooldown.GetValue(skill)).ToString("0.0") + " 秒");
            ui.Button("立即重置一次", () =>
            {
                if (!Enabled) _message = "请先启用功能。";
                else if (skill == null) _message = "当前没有可用的主动技能。";
                else { GameApi.ManualCooldown.SetValue(skill, 0f); _message = "本次冷却已重置。"; }
            });
            if (_message != null) ui.Label(_message);
        }
        internal static object CurrentSkill
        {
            get { var interaction = GameApi.Interaction; return interaction == null ? null : GameApi.Live(GameApi.ManualWeapon.GetValue(interaction)); }
        }
        protected override void OnEnable(Harmony harmony)
        {
            FeaturePatch.Prefix<KingCooldown>(harmony, GameApi.Method("ManualAttack", "Tick", typeof(void)), nameof(Prefix));
            _active = this;
        }
        protected override void OnDisable() { _active = null; _message = null; }
        internal static void Prefix(object __instance)
        {
            var feature = _active;
            if (feature == null || !ReferenceEquals(__instance, CurrentSkill) || (bool)GameApi.ManualAuto.GetValue(__instance)) return;
            float before = (float)GameApi.ManualCooldown.GetValue(__instance);
            if (before <= 0) return;
            float after = feature._instant.Value ? 0 : Mathf.Max(0, before - Time.deltaTime * (GameControls.Finite(feature._speed.Value, 1) - 1));
            GameApi.ManualCooldown.SetValue(__instance, after);
        }
    }
}
