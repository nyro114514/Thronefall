using System;
using System.Globalization;

namespace Thronefall.Trainer
{
    // 无 Unity 依赖：滑杆范围与手动数值的合法范围明确分开。
    internal static class NumberRules
    {
        internal const float SliderMaximum = 10f;
        internal const float SliderStep = 0.5f;
        internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static float ValidOr(float value, float fallback = 1f, float minimum = 0f) => IsFinite(value) && value >= minimum ? value : fallback;
        internal static float Snap(float value, float minimum = 0f)
        {
            float lower = (float)Math.Ceiling(minimum / SliderStep) * SliderStep;
            return Math.Max(lower, Math.Min(SliderMaximum, (float)Math.Round(value / SliderStep, MidpointRounding.AwayFromZero) * SliderStep));
        }
        internal static float SliderValue(float current, float dragged, bool changedByUser, float minimum = 0f) => changedByUser ? Snap(dragged, minimum) : current;
        internal static bool TryNumber(string text, float minimum, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && IsFinite(value) && value >= minimum;
        internal static bool TryInteger(string text, int minimum, int maximum, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum;
        internal static string Format(float value) => value.ToString("G9", CultureInfo.InvariantCulture);
        internal static float Multiply(float value, float factor) => (float)Math.Min(float.MaxValue, (double)value * factor);
    }
}
