// [FIXED] 复制本文件到 Game/Local 或 Game/Host，改名并填写 TODO。
// [FILL-IN] 这是功能模板；不要直接注册它。
using HarmonyLib;

namespace Thronefall.Trainer
{
    internal sealed class FeatureTemplate : LocalFeature
    {
        private float _factor = 1f;
        public override string Id => "feature_template";
        public override string Page => "角色与生存";
        public override string Title => "功能模板";
        public override string Note => "复制后填写实际效果。";
        public override Persistence Persistence => Persistence.LocalOnly;

        protected override void OnBuildControls(FeatureControls ui)
        {
            ui.Number("倍率", () => _factor, value => _factor = value);
            // ui.Button("立即重置", ResetNow); // 添加实际操作时启用。
        }

        protected override void OnEnable(Harmony harmony)
        {
            // TODO(feature): 用 FeaturePatch.Prefix/Postfix 安装补丁。
            // 补丁方法第一行：if (!TargetGuard.CanModify(target)) return;
        }

        protected override void OnDisable()
        {
            // TODO(feature): 恢复原值或状态。
        }
    }
}
