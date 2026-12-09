// [FIXED] 功能只声明控件，模板统一管理输入、布局和验证。
using System;

namespace Thronefall.Trainer
{
    internal sealed class FeatureControls
    {
        private readonly Func<bool, string, bool> _toggle;
        private readonly Func<float, float, float, float> _slider;
        private readonly Func<string, int, string[], int> _choice;
        private readonly Action<string> _label;
        private readonly Func<string, float, float, float> _number;
        private readonly Func<string, int, int, int, int> _integer;
        private readonly Func<string, bool> _button;

        internal FeatureControls(Func<bool, string, bool> toggle, Func<float, float, float, float> slider,
            Func<string, int, string[], int> choice, Action<string> label, Func<string, float, float, float> number,
            Func<string, int, int, int, int> integer, Func<string, bool> button)
        { _toggle = toggle; _slider = slider; _choice = choice; _label = label; _number = number; _integer = integer; _button = button; }

        internal bool Toggle(string label, Func<bool> get, Action<bool> set)
        { bool old = get(), next = _toggle(old, label); if (next != old) set(next); return next; }
        // 连续滑条仅用于透明度等参数；倍率一律用 Number。
        internal float Slider(string label, float min, float max, Func<float> get, Action<float> set)
        { float old = get(), next = _slider(old, min, max); if (next != old) set(next); return next; }
        internal float Number(string label, Func<float> get, Action<float> set, float minimum = 0f)
        { float old = get(), next = _number(label, old, minimum); if (!next.Equals(old)) set(next); return next; }
        internal int Integer(string label, Func<int> get, Action<int> set, int minimum = 0, int maximum = int.MaxValue)
        { int old = get(), next = _integer(label, old, minimum, maximum); if (next != old) set(next); return next; }
        internal int Choice(string label, string[] options, Func<int> get, Action<int> set)
        { int old = get(), next = _choice(label, old, options); if (next != old) set(next); return next; }
        internal void Button(string label, Action action) { if (_button(label)) action(); }
        internal void Label(string text) => _label(text);
    }
}
