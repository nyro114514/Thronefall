using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour
    {
        private sealed class NumberInput { internal string Text, Error, Last; }
        private readonly Dictionary<string, NumberInput> _numberInputs = new Dictionary<string, NumberInput>();
        private string _controlScope = "settings";

        private NumberInput NumberState(string label, string current)
        {
            string key = _controlScope + "/" + label;
            if (!_numberInputs.TryGetValue(key, out var state))
                _numberInputs[key] = state = new NumberInput { Text = current, Last = current };
            if (state.Last != current) { state.Text = current; state.Last = current; state.Error = null; }
            return state;
        }
        private float MenuNumber(string label, float value, float minimum)
        {
            value = NumberRules.ValidOr(value, Math.Max(1f, minimum), minimum);
            var state = NumberState(label, NumberRules.Format(value));
            GUILayout.Label(label + "：" + NumberRules.Format(value));
            float lower = (float)Math.Ceiling(minimum / NumberRules.SliderStep) * NumberRules.SliderStep;
            if (lower <= NumberRules.SliderMaximum)
            {
                bool changedBefore = GUI.changed;
                GUI.changed = false;
                float dragged = MenuSlider(Mathf.Clamp(value, lower, NumberRules.SliderMaximum), lower, NumberRules.SliderMaximum);
                bool draggedByUser = GUI.changed;
                GUI.changed |= changedBefore;
                // 仅在真实拖动时写回，手动输入 50 后重绘不能变成 10。
                if (draggedByUser) { value = NumberRules.SliderValue(value, dragged, draggedByUser, minimum); state.Text = NumberRules.Format(value); state.Error = null; }
            }
            GUILayout.BeginHorizontal();
            state.Text = GUILayout.TextField(state.Text, 48);
            if (GUILayout.Button("应用", GUILayout.Width(60)))
            {
                if (NumberRules.TryNumber(state.Text, minimum, out float parsed)) { value = parsed; state.Error = null; GUI.FocusControl(null); }
                else state.Error = "请输入不小于 " + NumberRules.Format(minimum) + " 的有限数字。";
            }
            if (minimum <= 1 && GUILayout.Button("1 倍", GUILayout.Width(60))) { value = 1; state.Text = "1"; state.Error = null; GUI.FocusControl(null); }
            GUILayout.EndHorizontal();
            if (state.Error != null) GUILayout.Label(state.Error, _mutedStyle);
            else GUILayout.Label("滑杆每格 0.5，最高 10；手动输入不受步长和 10 倍限制。", _mutedStyle);
            state.Last = NumberRules.Format(value);
            return value;
        }
        private int MenuInteger(string label, int value, int minimum, int maximum)
        {
            var state = NumberState(label, value.ToString(CultureInfo.InvariantCulture));
            GUILayout.Label(label);
            GUILayout.BeginHorizontal();
            state.Text = GUILayout.TextField(state.Text, 24);
            if (GUILayout.Button("应用", GUILayout.Width(60)))
            {
                if (NumberRules.TryInteger(state.Text, minimum, maximum, out int parsed)) { value = parsed; state.Error = null; GUI.FocusControl(null); }
                else state.Error = "请输入 " + minimum + "～" + maximum + " 的整数。";
            }
            GUILayout.EndHorizontal();
            if (state.Error != null) GUILayout.Label(state.Error, _mutedStyle);
            state.Last = value.ToString(CultureInfo.InvariantCulture);
            return value;
        }
        private FeatureControls Controls(string scope)
        {
            _controlScope = scope;
            return new FeatureControls(MenuToggle, MenuSlider, MenuChoice, text => GUILayout.Label(text, _mutedStyle),
                MenuNumber, MenuInteger, text => GUILayout.Button(text));
        }
    }
}
