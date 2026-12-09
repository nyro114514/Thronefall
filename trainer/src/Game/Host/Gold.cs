using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Host
{
    internal sealed class Gold : HostFeature
    {
        private const int Limit = 1000000;
        private static readonly FieldInfo Balance = Compatibility.Field(GameApi.Type("PlayerInteraction"), "balance", typeof(int));
        private static readonly MethodInfo Add = GameApi.Method("PlayerInteraction", "AddCoin", typeof(void), typeof(int));
        private readonly ConfigEntry<int> _amount = TrainerBehaviour.Instance.Config.Bind("金币", "目标数值", 1000);
        private readonly ConfigEntry<bool> _locked = TrainerBehaviour.Instance.Config.Bind("金币", "锁定余额", false);
        private string _text, _message;
        public override string Id => "gold";
        public override string Page => "物品与资源";
        public override string Title => "金币";
        public override string Note => "修改当前关卡可消费金币。已增加、消费的金币不在关闭后撤回，游戏正常存档可能保存余额。";
        public override Persistence Persistence => Persistence.NativePath;
        protected override void OnBuildControls(FeatureControls ui)
        {
            var player = GameApi.Interaction;
            ui.Label(player == null ? "尚未进入关卡。" : "当前可用金币：" + Balance.GetValue(player));
            if (_text == null) _text = Mathf.Clamp(_amount.Value, 0, Limit).ToString(CultureInfo.InvariantCulture);
            ui.Integer("目标数值 / 增加数量", () => _amount.Value,
                value => { _amount.Value = value; _text = value.ToString(CultureInfo.InvariantCulture); }, 0, Limit);
            ui.Button("设置金币", () => Apply(false));
            ui.Button("增加金币", () => Apply(true));
            ui.Toggle("锁定到目标金币数", () => _locked.Value, value =>
            {
                if (value && !ReadAmount()) return;
                _locked.Value = value;
            });
            if (_locked.Value) ui.Label("锁定目标：" + Mathf.Clamp(_amount.Value, 0, Limit));
            if (_message != null) ui.Label(_message);
        }
        private bool ReadAmount()
        {
            if (!int.TryParse(_text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < 0 || value > Limit)
            { _message = "请输入 0～1,000,000 的整数。"; return false; }
            _amount.Value = value; return true;
        }
        private void Apply(bool add)
        {
            if (!Enabled) { _message = "请先启用功能。"; return; }
            if (!ReadAmount()) return;
            var player = GameApi.Interaction;
            if (player == null) { _message = "请先进入关卡。"; return; }
            int current = (int)Balance.GetValue(player);
            int desired = add ? (int)Math.Min(Limit, Math.Max(0L, (long)current + _amount.Value)) : _amount.Value;
            Set(player, desired);
            _message = "当前金币已设为 " + desired + "。";
        }
        private static void Set(object player, int desired)
        {
            int current = (int)Balance.GetValue(player);
            if (current == desired) return;
            if (desired > current) Add.Invoke(player, new object[] { desired - current });
            else Balance.SetValue(player, desired);
        }
        protected override void OnEnable(Harmony harmony) { _message = null; }
        protected override void OnDisable() { _message = null; }
        protected override void OnTick()
        {
            var player = GameApi.Interaction;
            if (_locked.Value && player != null) Set(player, Mathf.Clamp(_amount.Value, 0, Limit));
        }
    }
}
