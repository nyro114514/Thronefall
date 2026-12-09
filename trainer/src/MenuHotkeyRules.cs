using System;

namespace Thronefall.Trainer
{
    internal static class MenuHotkeyRules
    {
        internal static readonly ConsoleKey[] Keys = (ConsoleKey[])Enum.GetValues(typeof(ConsoleKey));
        internal static bool CanBind(ConsoleKey key)
        {
            int k = (int)key;
            return k >= 0x08 && k <= 0x28 && key != ConsoleKey.Escape && Enum.IsDefined(typeof(ConsoleKey), key)
                || k >= 0x2C && k <= 0x2E || k >= 0x30 && k <= 0x39 || k >= 0x41 && k <= 0x5A
                || k >= 0x60 && k <= 0x6F || k >= 0x70 && k <= 0x87
                || k >= 0xBA && k <= 0xC0 || k >= 0xDB && k <= 0xDF || key == ConsoleKey.Oem102;
        }
        internal static bool ValidModifiers(ConsoleModifiers value) => ((int)value & ~7) == 0;
        internal static bool TryKeyName(string name, out ConsoleKey key)
        {
            if (name != null && name.StartsWith("Alpha", StringComparison.Ordinal) && name.Length == 6) name = "D" + name[5];
            if (name != null && name.StartsWith("Keypad", StringComparison.Ordinal) && name.Length == 7 && char.IsDigit(name[6])) name = "NumPad" + name[6];
            switch (name)
            {
                case "Return": case "KeypadEnter": name = "Enter"; break;
                case "Space": name = "Spacebar"; break;
                case "BackQuote": name = "Oem3"; break;
                case "Minus": name = "OemMinus"; break;
                case "KeypadMinus": name = "Subtract"; break;
                case "Equals": name = "OemPlus"; break;
                case "LeftBracket": name = "Oem4"; break;
                case "RightBracket": name = "Oem6"; break;
                case "Backslash": name = "Oem5"; break;
                case "Semicolon": name = "Oem1"; break;
                case "Quote": name = "Oem7"; break;
                case "Comma": name = "OemComma"; break;
                case "Period": name = "OemPeriod"; break;
                case "Slash": name = "Oem2"; break;
                case "KeypadPlus": name = "Add"; break;
                case "KeypadMultiply": name = "Multiply"; break;
                case "KeypadDivide": name = "Divide"; break;
                case "KeypadPeriod": name = "Decimal"; break;
            }
            return Enum.TryParse(name, true, out key) && CanBind(key);
        }
        internal static string Label(ConsoleKey key, ConsoleModifiers modifiers)
        {
            string name = key >= ConsoleKey.D0 && key <= ConsoleKey.D9 ? ((int)key - (int)ConsoleKey.D0).ToString() : key.ToString();
            return ((modifiers & ConsoleModifiers.Control) != 0 ? "Ctrl + " : "")
                + ((modifiers & ConsoleModifiers.Shift) != 0 ? "Shift + " : "")
                + ((modifiers & ConsoleModifiers.Alt) != 0 ? "Alt + " : "") + name;
        }
    }
}
