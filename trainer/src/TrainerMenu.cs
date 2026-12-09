// 菜单生命周期、鼠标状态保存/恢复基于 e8xl/HowToFish-Trainer (MIT)，布局精简为单窗口。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour
    {
        private ConfigEntry<ConsoleKey> _menuKey;
        private ConfigEntry<ConsoleModifiers> _menuModifiers;
        private bool _menuKeyDown, _bindingMenuKey;
        private bool _menuEventKeyDown;
        private float _nextMenuToggle;
        private ConsoleKey? _pendingMenuKey;
        private ConsoleModifiers _pendingMenuModifiers;
        private float _pendingMenuKeyTime;
        private readonly HashSet<ConsoleKey> _captureHeldKeys = new HashSet<ConsoleKey>();
        private string MenuHotkeyLabel => MenuHotkeyRules.Label(_menuKey.Value, _menuModifiers.Value);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
        private Rect _window = new Rect(36, 50, 650, 460);
        private bool _menuVisible;
        private CursorLockMode _previousCursorLock;
        private bool _previousCursorVisible;
        private int _blockThroughFrame;
        private object _observedContext;
        private GUISkin _skin;
        private Font _font;
        
        private EventSystem _previousEventSystem;
        private bool _previousEventSystemEnabled;
        private string _menuStatus = "首次使用默认关闭；已保存的功能在可用场景自动恢复。";
        private static bool InputBlocked => Instance && (Instance._menuVisible || Time.frameCount <= Instance._blockThroughFrame);

        private void InitializeMenu()
        {
            _menuKey = Config.Bind("界面", "菜单热键", ConsoleKey.Insert, "打开/关闭中文菜单；在设置页点击后按键自定义，默认 Insert；Esc 用于取消录入。");
            _menuModifiers = Config.Bind("界面", "菜单组合键", (ConsoleModifiers)0, "可组合 Control、Shift、Alt；0 表示无组合键。与菜单热键共同生效。");
            ValidateMenuHotkey();
            _menuKey.SettingChanged += (_, __) => ValidateMenuHotkey();
            _menuModifiers.SettingChanged += (_, __) => ValidateMenuHotkey();
            _menuKeyDown = KeyDown((int)_menuKey.Value);
            InitializeAppearance();
            if (!CoreCompatible) return;
            TryInstall("菜单输入保护", h => GameAdapter.InstallInputProtection(h, () => InputBlocked));
        }

        private void UpdateMenu()
        {
            var context = GameAdapter.Context;
            if (!ReferenceEquals(context, _observedContext))
            { SetMenuVisible(false); DisableGameplay(); _observedContext = context; }
            if (!Application.isFocused) { SetMenuVisible(false); _menuKeyDown = true; _menuEventKeyDown = false; return; }
            if (_bindingMenuKey) { CaptureMenuHotkey(); return; }
            // 使用按下边沿，按住不连跳；组合键必须匹配，避免Ctrl+Insert触发单独Insert。
            short state = GetAsyncKeyState((int)_menuKey.Value);
            bool down = (state & 0x8000) != 0;
            bool pressed = (state & 1) != 0 || down && !_menuKeyDown;
            _menuKeyDown = down;
            if (pressed && CurrentMenuModifiers() == _menuModifiers.Value)
                ToggleMenuFromHotkey();
        }

        private void ToggleMenuFromHotkey()
        {
            if (Time.unscaledTime < _nextMenuToggle) return;
            _nextMenuToggle = Time.unscaledTime + 0.15f;
            if (!HasGroup("菜单输入保护") && !GameAdapter.IsSafeMenuContext) { _menuStatus = "未接入输入保护，菜单未打开。请查看日志并实现GameAdapter。"; Logger.LogWarning(_menuStatus); }
            else SetMenuVisible(!_menuVisible);
        }

        private static ConsoleModifiers EventModifiers(Event e) => (e.control ? ConsoleModifiers.Control : 0)
            | (e.shift ? ConsoleModifiers.Shift : 0) | (e.alt ? ConsoleModifiers.Alt : 0);

        private static bool KeyDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
        private static ConsoleModifiers CurrentMenuModifiers() =>
            (KeyDown(0x11) ? ConsoleModifiers.Control : 0)
            | (KeyDown(0x10) ? ConsoleModifiers.Shift : 0)
            | (KeyDown(0x12) ? ConsoleModifiers.Alt : 0);

        private void ValidateMenuHotkey()
        {
            if (!MenuHotkeyRules.CanBind(_menuKey.Value))
            { Logger.LogWarning("菜单热键无效或为保留键，已恢复Insert。"); _menuKey.Value = ConsoleKey.Insert; }
            if (!MenuHotkeyRules.ValidModifiers(_menuModifiers.Value))
            { Logger.LogWarning("菜单组合键无效，已恢复无组合键。"); _menuModifiers.Value = 0; }
        }

        private void BeginMenuHotkeyCapture()
        {
            _captureHeldKeys.Clear();
            _pendingMenuKey = null;
            foreach (var key in MenuHotkeyRules.Keys) if (KeyDown((int)key)) _captureHeldKeys.Add(key);
            _bindingMenuKey = true;
            GUI.FocusControl(null);
            _menuStatus = "请按新的菜单快捷键，可同时按Ctrl、Shift、Alt；Esc取消。";
        }

        private void CaptureMenuHotkey()
        {
            // 优先用IMGUI同一键盘事件的组合键快照；异步轮询仅补充未送达IMGUI的键。
            if (_pendingMenuKey.HasValue)
            {
                if (Time.unscaledTime >= _pendingMenuKeyTime) CommitMenuHotkey(_pendingMenuKey.Value, _pendingMenuModifiers);
                return;
            }
            foreach (var key in MenuHotkeyRules.Keys)
            {
                short state = GetAsyncKeyState((int)key);
                bool down = (state & 0x8000) != 0;
                bool wasDown = _captureHeldKeys.Contains(key);
                if (down) _captureHeldKeys.Add(key); else _captureHeldKeys.Remove(key);
                if ((state & 1) == 0 && (!down || wasDown)) continue;
                if (key == ConsoleKey.Escape)
                { _bindingMenuKey = false; _menuKeyDown = KeyDown((int)_menuKey.Value); _menuStatus = "已取消，菜单快捷键未改变。"; return; }
                if (!MenuHotkeyRules.CanBind(key)) continue;
                _pendingMenuKey = key;
                _pendingMenuModifiers = CurrentMenuModifiers();
                _pendingMenuKeyTime = Time.unscaledTime + 0.08f;
                return;
            }
        }

        private void CommitMenuHotkey(ConsoleKey key, ConsoleModifiers modifiers)
        {
            _menuModifiers.Value = modifiers;
            _menuKey.Value = key;
            _bindingMenuKey = false; _pendingMenuKey = null;
            _menuKeyDown = true;
            _menuEventKeyDown = true;
            _nextMenuToggle = Time.unscaledTime + 0.15f;
            GetAsyncKeyState((int)key); // 消费录入按键的瞬时状态，防止随后误关菜单。
            _menuStatus = "菜单快捷键已保存：" + MenuHotkeyLabel;
            Logger.LogInfo(_menuStatus);
        }

        private void SetMenuVisible(bool visible)
        {
            if (visible == _menuVisible) return;
            if (visible)
            {
                _previousCursorLock = Cursor.lockState;
                _previousCursorVisible = Cursor.visible;
                _menuVisible = true;
                _previousEventSystem = EventSystem.current;
                if (_previousEventSystem)
                {
                    _previousEventSystemEnabled = _previousEventSystem.enabled;
                    _previousEventSystem.enabled = false;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                _bindingMenuKey = false;
                _menuVisible = false;
                if (_previousEventSystem) _previousEventSystem.enabled = _previousEventSystemEnabled;
                _previousEventSystem = null;
                _blockThroughFrame = Time.frameCount + 2;
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
            }
            Logger.LogInfo(visible ? "中文菜单已打开。" : "中文菜单已关闭，鼠标状态已恢复。");
        }

        private void LateUpdate()
        {
            if (_menuVisible) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (!_bindingMenuKey && Application.isFocused && input.isKey && MenuHotkeyRules.TryKeyName(input.keyCode.ToString(), out var hotkey) && hotkey == _menuKey.Value)
            {
                if (input.type == EventType.KeyUp) _menuEventKeyDown = false;
                else if (input.type == EventType.KeyDown)
                {
                    bool repeated = _menuEventKeyDown; _menuEventKeyDown = true;
                    if (!repeated && EventModifiers(input) == _menuModifiers.Value) { ToggleMenuFromHotkey(); input.Use(); }
                }
            }
            if (!_menuVisible) return;
            // 录入中的键盘事件只交给捕获流程，防止激活按钮或编辑参数。
            if (_bindingMenuKey && Event.current.isKey)
            {
                var e = Event.current;
                if (e.type == EventType.KeyDown && MenuHotkeyRules.TryKeyName(e.keyCode.ToString(), out var key))
                    CommitMenuHotkey(key, EventModifiers(e));
                e.Use();
            }
            EnsureAppearance();
            var previous = GUI.skin;
            var previousMatrix = GUI.matrix;
            float scale = Mathf.Min(Mathf.Clamp(Screen.height / 900f, 0.7f, 1.7f) * SafeUiScale(), Mathf.Min((Screen.width - 16f) / 820f, (Screen.height - 16f) / 590f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.skin = _skin;
            try
            {
                _window.width = 820;
                _window.height = 590;
                _window.x = Mathf.Clamp(_window.x, 0, Screen.width / scale - _window.width);
                _window.y = Mathf.Clamp(_window.y, 0, Screen.height / scale - _window.height);
                _window = GUI.Window(706041, _window, DrawWindow, string.Empty);
            }
            finally { GUI.skin = previous; GUI.matrix = previousMatrix; }
        }

        private void DrawWindow(int id)
        {
            DrawGlassWindow();
        }

        private void DisposeMenu()
        {
            SetMenuVisible(false);
            if (_skin) Destroy(_skin);
            if (_font) Destroy(_font);
            foreach (var texture in _uiTextures) if (texture) Destroy(texture);
            _uiTextures.Clear();
        }
    }
}
