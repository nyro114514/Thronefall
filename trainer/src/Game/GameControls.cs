namespace Thronefall.Trainer
{
    // 倍率配置不附加滑杆上限；所有输入界面由公共 Number 控件提供。
    internal static class GameControls
    {
        internal static ConfigEntry<float> Number(string section, string key, float value) =>
            TrainerBehaviour.Instance.Config.Bind(section, key, value, key);
        internal static float Finite(float value, float fallback, float minimum = 0) => NumberRules.ValidOr(value, fallback, minimum);
    }
}
