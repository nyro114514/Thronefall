using Thronefall.Trainer;

internal static class NumberChecks
{
    internal static void Run()
    {
        void Check(bool value, string name) { if (!value) throw new Exception(name); }
        Check(NumberRules.Snap(1.24f) == 1f && NumberRules.Snap(1.25f) == 1.5f, "0.5 步长");
        Check(NumberRules.Snap(30f) == 10f && NumberRules.Snap(-1f) == 0f, "仅滑杆限制 0～10");
        Check(NumberRules.SliderValue(50.25f, 10f, false) == 50.25f, "未操作滑杆时不得钳制手填数值");
        Check(NumberRules.SliderValue(50.25f, 4.7f, true) == 4.5f, "主动拖动才使用步长");
        Check(NumberRules.TryNumber("50.25", 0f, out float number) && number == 50.25f, "手动输入超过 10 且不限制步长");
        Check(NumberRules.TryNumber("0.1", 0f, out number) && number == 0.1f, "手动小数");
        Check(!NumberRules.TryNumber("NaN", 0f, out _) && !NumberRules.TryNumber("Infinity", 0f, out _) && !NumberRules.TryNumber("1e99", 0f, out _), "非有限数字拒绝");
        Check(!NumberRules.TryNumber("-1", 0f, out _) && !NumberRules.TryNumber("oops", 0f, out _), "无效输入拒绝");
        Check(NumberRules.TryInteger("2147483647", 0, int.MaxValue, out int integer) && integer == int.MaxValue, "整数上界");
        Check(!NumberRules.TryInteger("2147483648", 0, int.MaxValue, out _) && !NumberRules.TryInteger("2.5", 0, int.MaxValue, out _), "整数溢出和小数拒绝");
        Check(NumberRules.Multiply(float.MaxValue, 100) == float.MaxValue, "游戏倍率计算不产生无穷大");
        Console.WriteLine("PASS: 数值控件步长、手输无上限、重绘保值、验证及溢出保护。");
    }
}
