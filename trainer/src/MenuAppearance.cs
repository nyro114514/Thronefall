// 仅界面：缓存圆角纹理，保留原功能入口与菜单输入生命周期。半透明，无背景模糊。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour
    {
        private ConfigEntry<float> _uiScale, _uiOpacity;
        private readonly List<Texture2D> _uiTextures = new List<Texture2D>();
        private GUIStyle _panelStyle, _cardStyle, _headingStyle, _mutedStyle, _selectedStyle, _fixedLabelStyle, _headerKeyStyle;
        private GUIStyle _brandStyle, _cardTitleStyle, _navStyle;
        private GUIStyle _subnavStyle, _subnavSelectedStyle;
        private readonly string[] _subSelection = new string[PageNames.Length];
        private readonly Vector2[] _subnavScroll = new Vector2[PageNames.Length];
        private GUIStyle _choiceStyle, _choiceListStyle, _choiceItemStyle, _choiceSelectedItemStyle, _choiceArrowStyle;
        private Texture2D _roundWhite, _switchOn, _switchOff, _knob, _rowHover, _rowPressed;
        private readonly Texture2D[] _navIcons = new Texture2D[PageNames.Length];
        private int _page;
        private readonly Vector2[] _pageScroll = new Vector2[PageNames.Length];
        private string _openChoice;
        private static readonly string[] PageNames = { "角色与生存", "战斗与移动", "物品与资源", "设置" };
        private static readonly Color Ink = new Color(0.27f, 0.32f, 0.38f);
        private static readonly Color Blue = new Color(0.36f, 0.57f, 0.83f);

        private void InitializeAppearance()
        {
            _uiScale = Config.Bind("界面", "界面缩放", 1f, new ConfigDescription("调整菜单大小。", new AcceptableValueRange<float>(0.7f, 1.4f)));
            _uiOpacity = Config.Bind("界面", "面板透明度", 0.88f, new ConfigDescription("越低越能看到游戏背景；不包含背景模糊。", new AcceptableValueRange<float>(0.65f, 0.98f)));
        }
        private float SafeUiScale() => float.IsNaN(_uiScale.Value) || float.IsInfinity(_uiScale.Value) ? 1f : Mathf.Clamp(_uiScale.Value, 0.7f, 1.4f);
        private Texture2D Rounded(Color color, float radius = 12)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - Mathf.Clamp(x + 0.5f, radius, size - radius);
                float dy = y + 0.5f - Mathf.Clamp(y + 0.5f, radius, size - radius);
                var c = color; c.a *= Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy)); pixels[y * size + x] = c;
            }
            texture.SetPixels(pixels); texture.Apply(); _uiTextures.Add(texture); return texture;
        }
        private GUIStyle Surface(Color color, int padding = 12)
        {
            var style = new GUIStyle { border = new RectOffset(16, 16, 16, 16), padding = new RectOffset(padding, padding, padding, padding) };
            style.normal.background = Rounded(color); return style;
        }
        private void EnsureAppearance()
        {
            if (_skin) return;
            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 15);
            _skin = Instantiate(GUI.skin); _skin.font = _font;
            _skin.window = new GUIStyle { padding = new RectOffset(), margin = new RectOffset() };
            _skin.label = new GUIStyle(_skin.label) { fontSize = 14, wordWrap = true, padding = new RectOffset(0, 0, 5, 5) };
            _skin.label.normal.textColor = Ink;
            _skin.button = Surface(new Color(0.86f, 0.90f, 0.94f, 0.8f), 8);
            _skin.button.margin = new RectOffset(0, 0, 4, 4);
            _skin.button.fontSize = 14; _skin.button.alignment = TextAnchor.MiddleCenter;
            _skin.button.normal.textColor = Ink;
            _skin.button.hover.background = Rounded(new Color(0.79f, 0.87f, 0.96f)); _skin.button.hover.textColor = Ink;
            _skin.button.active.background = Rounded(new Color(0.66f, 0.79f, 0.94f)); _skin.button.active.textColor = Ink;
            _skin.button.onNormal.background = _skin.button.active.background; _skin.button.onNormal.textColor = Ink;
            _skin.textField = new GUIStyle(_skin.button) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 8, 8) };
            _skin.horizontalSlider = Surface(new Color(0.76f, 0.82f, 0.89f), 0); _skin.horizontalSlider.fixedHeight = 6; _skin.horizontalSlider.margin = new RectOffset(4, 4, 12, 10);
            _skin.horizontalSliderThumb = new GUIStyle { fixedWidth = 16, fixedHeight = 16 };
            _skin.horizontalSliderThumb.normal.background = Rounded(Blue, 32);
            _skin.horizontalSliderThumb.hover.background = _skin.horizontalSliderThumb.active.background = _skin.horizontalSliderThumb.normal.background;
            _skin.verticalScrollbar = Surface(new Color(0.78f, 0.83f, 0.89f, 0.5f), 0); _skin.verticalScrollbar.fixedWidth = 8;
            _skin.verticalScrollbarThumb = Surface(new Color(0.58f, 0.68f, 0.80f, 0.7f), 0);
            _skin.verticalScrollbarUpButton = new GUIStyle { fixedHeight = 0 };
            _skin.verticalScrollbarDownButton = new GUIStyle { fixedHeight = 0 };
            _panelStyle = Surface(Color.white, 0);
            _cardStyle = Surface(new Color(0.97f, 0.985f, 1f, 0.77f), 16);
            _fixedLabelStyle = new GUIStyle(_skin.label) { font = _font, wordWrap = false, padding = new RectOffset(), alignment = TextAnchor.MiddleLeft };
            _choiceStyle = new GUIStyle(_skin.button) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 36, 0, 0) };
            _choiceArrowStyle = new GUIStyle(_fixedLabelStyle) { alignment = TextAnchor.MiddleCenter };
            _choiceListStyle = Surface(new Color(0.97f, 0.985f, 1f, 0.77f), 4);
            _choiceListStyle.margin = new RectOffset(0, 0, 2, 4);
            _choiceItemStyle = new GUIStyle(_skin.label) { alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 12, 6, 6), margin = new RectOffset() };
            _choiceItemStyle.hover.background = Rounded(new Color(0.79f, 0.87f, 0.96f), 1);
            _choiceItemStyle.hover.textColor = Ink;
            _choiceItemStyle.active.background = _choiceItemStyle.hover.background;
            _choiceItemStyle.active.textColor = Ink;
            _choiceSelectedItemStyle = new GUIStyle(_choiceItemStyle) { fontStyle = FontStyle.Bold };
            _choiceSelectedItemStyle.normal.background = Rounded(new Color(0.66f, 0.79f, 0.94f), 1);
            _headingStyle = new GUIStyle(_fixedLabelStyle) { fontSize = 20, fontStyle = FontStyle.Bold };
            _brandStyle = new GUIStyle(_fixedLabelStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            _cardTitleStyle = new GUIStyle(_fixedLabelStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            _mutedStyle = new GUIStyle(_skin.label) { fontSize = 12, padding = new RectOffset() }; _mutedStyle.normal.textColor = new Color(0.43f, 0.49f, 0.56f);
            _headerKeyStyle = new GUIStyle(_mutedStyle) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
            _selectedStyle = new GUIStyle(_skin.button); _selectedStyle.normal.background = Rounded(new Color(0.80f, 0.88f, 0.98f));
            _navStyle = new GUIStyle(_skin.button);
            _navStyle.normal.background = null;
            _subnavStyle = new GUIStyle(_skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(14, 14, 10, 10) };
            _subnavStyle.normal.background = null;
            _subnavSelectedStyle = new GUIStyle(_subnavStyle);
            _subnavSelectedStyle.normal.background = Rounded(new Color(0.08f, 0.52f, 1f));
            _subnavSelectedStyle.normal.textColor = Color.white;
            _rowHover = Rounded(new Color(0.56f, 0.69f, 0.85f, 0.24f), 10);
            _rowPressed = Rounded(new Color(0.40f, 0.58f, 0.81f, 0.34f), 10);
            _subnavSelectedStyle.hover.background = Rounded(new Color(0.04f, 0.40f, 0.84f));
            _subnavSelectedStyle.hover.textColor = Color.white;
            _subnavSelectedStyle.active.background = _subnavSelectedStyle.hover.background;
            _subnavSelectedStyle.active.textColor = Color.white;
            _roundWhite = Rounded(Color.white);
            _switchOn = Capsule(96, 56, new Color(0.08f, 0.52f, 1f));
            _switchOff = Capsule(96, 56, new Color(0.68f, 0.72f, 0.78f));
            _knob = Capsule(48, 48, Color.white);
            for (int i = 0; i < _navIcons.Length; i++) _navIcons[i] = CreateNavIcon(new[] { 0, 2, 3, 4 }[i]);
        }
        private void DrawDivider(Rect rect)
        {
            var previous = GUI.color;
            GUI.color = new Color(0.76f, 0.82f, 0.89f, 0.4f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
        private void TintPanel(Rect rect)
        {
            var color = GUI.color;
            float opacity = _uiOpacity.Value;
            GUI.color = new Color(0.94f, 0.965f, 0.99f, float.IsNaN(opacity) || float.IsInfinity(opacity) ? 0.88f : Mathf.Clamp(opacity, 0.65f, 0.98f));
            GUI.Box(rect, GUIContent.none, _panelStyle); GUI.color = color;
        }
        // 按真实宽高绘制胶囊，避免把正方形圆角纹理拉成长椭圆。
        private Texture2D Capsule(int width, int height, Color color)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            float radius = height / 2f;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                float centerX = Mathf.Clamp(x + 0.5f, radius, width - radius);
                float distance = new Vector2(x + 0.5f - centerX, y + 0.5f - radius).magnitude;
                var pixel = color; pixel.a *= Mathf.Clamp01(radius - distance); pixels[y * width + x] = pixel;
            }
            texture.SetPixels(pixels); texture.Apply(); _uiTextures.Add(texture); return texture;
        }
        private bool MenuToggle(bool value, string label)
        {
            var rect = GUILayoutUtility.GetRect(0, 42, GUILayout.ExpandWidth(true));
            // 整行命中，使用缓存纹理；悬停不改变功能选择，不创建逐帧纹理。
            if (Event.current.type == EventType.Repaint && GUI.enabled && rect.Contains(Event.current.mousePosition))
                GUI.DrawTexture(rect, Input.GetMouseButton(0) ? _rowPressed : _rowHover);
            bool next = GUI.Button(rect, new GUIContent("", (value ? "关闭" : "开启") + label), GUIStyle.none) ? !value : value;
            GUI.Label(new Rect(rect.x, rect.y, rect.width - 62, rect.height), label);
            var color = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(color.r, color.g, color.b, color.a * 0.42f);
            var track = new Rect(rect.xMax - 48, rect.y + (rect.height - 28) / 2, 48, 28);
            GUI.DrawTexture(track, value ? _switchOn : _switchOff);
            GUI.DrawTexture(new Rect(track.x + (value ? 23 : 3), track.y + 3, 22, 22), _knob);
            GUI.color = color; return next;
        }
        private float MenuSlider(float value, float min, float max)
        {
            var rect = GUILayoutUtility.GetRect(20, 10000, 30, 30, GUILayout.ExpandWidth(true));
            var track = new Rect(rect.x + 6, rect.y + 13, Mathf.Max(1, rect.width - 12), 5);
            var color = GUI.color;
            GUI.color = new Color(0.76f, 0.82f, 0.89f, GUI.enabled ? 1 : 0.45f); GUI.DrawTexture(track, Texture2D.whiteTexture);
            track.width *= Mathf.InverseLerp(min, max, value);
            GUI.color = new Color(Blue.r, Blue.g, Blue.b, GUI.enabled ? 1 : 0.4f); GUI.DrawTexture(track, Texture2D.whiteTexture);
            GUI.color = color;
            return GUI.HorizontalSlider(new Rect(rect.x, rect.y + 8, rect.width, 16), value, min, max, GUIStyle.none, _skin.horizontalSliderThumb);
        }
        private int MenuChoice(string label, int value, string[] options)
        {
            if (options == null || options.Length == 0) return value;
            value = Mathf.Clamp(value, 0, options.Length - 1);
            var rect = GUILayoutUtility.GetRect(0, 36, GUILayout.ExpandWidth(true));
            if (GUI.Button(rect, label + "：" + options[value], _choiceStyle))
                _openChoice = _openChoice == label ? null : label;
            bool expanded = _openChoice == label;
            GUI.Label(new Rect(rect.xMax - 32, rect.y, 28, rect.height), expanded ? "▴" : "▾", _choiceArrowStyle);
            if (expanded)
            {
                // 连续列表共用一个面板；各行没有独立按钮边框或间距。
                GUILayout.BeginVertical(_choiceListStyle);
                for (int i = 0; i < options.Length; i++)
                {
                    if (GUILayout.Button((i == value ? "✓  " : "　 ") + options[i],
                        i == value ? _choiceSelectedItemStyle : _choiceItemStyle, GUILayout.MinHeight(32)))
                    { value = i; _openChoice = null; }
                }
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }
            return value;
        }
        private void Card(string title, Color accent, Action content)
        {
            GUILayout.BeginVertical(_cardStyle);
            var rect = GUILayoutUtility.GetRect(0, 36, GUILayout.ExpandWidth(true));
            var previous = GUI.color; GUI.color = accent; GUI.DrawTexture(new Rect(rect.x, rect.y + 8, 3, 16), _roundWhite); GUI.color = previous;
            GUI.Label(new Rect(rect.x + 12, rect.y, rect.width - 12, 32), title, _cardTitleStyle);
            GUI.color = new Color(0.76f, 0.82f, 0.89f, 0.4f); GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1, rect.width, 1), Texture2D.whiteTexture); GUI.color = previous;
            GUILayout.Space(8);
            content(); GUILayout.EndVertical(); GUILayout.Space(12);
        }

        private void DrawGlassWindow()
        {
            TintPanel(new Rect(0, 0, 820, 590));
            DrawDivider(new Rect(20, 76, 780, 1));
            DrawDivider(new Rect(20, 542, 780, 1));
            GUI.Label(new Rect(20, 14, 188, 28), Name, _brandStyle);
            GUI.Label(new Rect(20, 42, 188, 20), RoleLabel + " · " + MenuHotkeyLabel, _headerKeyStyle);
            for (int i = 0; i < PageNames.Length; i++)
            {
                float width = (820 - 220 - 12 - 8 * (PageNames.Length - 1)) / (float)PageNames.Length;
                var button = new Rect(220 + i * (width + 8), 18, width, 40);
                if (GUI.Button(button, GUIContent.none, _page == i ? _selectedStyle : _navStyle))
                { _page = i; _openChoice = null; _bindingMenuKey = false; GUI.FocusControl(null); }
                var color = GUI.color; GUI.color = _page == i ? Blue : Ink;
                GUI.DrawTexture(new Rect(button.x + 7, button.y + 10, 20, 20), _navIcons[i]); GUI.color = color;
                GUI.Label(new Rect(button.x + 32, button.y, button.width - 36, 40), PageNames[i], _fixedLabelStyle);
            }
            GUI.Label(new Rect(20, 88, 470, 30), PageNames[_page], _headingStyle);
            if (GUI.Button(new Rect(630, 88, 124, 30), _featureStates != null && _featureStates.Suspended ? "恢复之前功能" : "全部临时停用")) ToggleAllFeatures();
            if (GUI.Button(new Rect(764, 88, 36, 30), "×")) SetMenuVisible(false);
            GUILayout.BeginArea(new Rect(20, 136, 780, 394));
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(168));
            _subnavScroll[_page] = GUILayout.BeginScrollView(_subnavScroll[_page]);
            DrawSectionNavigation();
            GUILayout.EndScrollView(); GUILayout.EndVertical(); GUILayout.Space(16);
            GUILayout.BeginVertical(GUILayout.Width(596));
            _pageScroll[_page] = GUILayout.BeginScrollView(_pageScroll[_page]);
            if (_page == 3)
            {
                if (_subSelection[_page] == "diagnostics") Card("身份与诊断", Blue, DrawDiagnostics);
                else { _controlScope = "appearance"; Card("界面与保存", Blue, DrawAppearanceSettings); }
            }
            else DrawFeatureCards(PageNames[_page]);
            GUILayout.EndScrollView(); GUILayout.EndVertical(); GUILayout.EndHorizontal(); GUILayout.EndArea();
            GUI.Label(new Rect(20, 552, 780, 32), _menuStatus, _mutedStyle);
            GUI.DragWindow(new Rect(0, 0, 212, 76));
        }
        private void SelectSection(string id)
        {
            if (_subSelection[_page] == id) return;
            _subSelection[_page] = id; _pageScroll[_page] = Vector2.zero;
            _openChoice = null; GUI.FocusControl(null);
        }
        private void SectionButton(string id, string title)
        {
            if (GUILayout.Button(title, _subSelection[_page] == id ? _subnavSelectedStyle : _subnavStyle, GUILayout.MinHeight(44))) SelectSection(id);
        }
        private void DrawSectionNavigation()
        {
            if (_page == 3)
            {
                if (_subSelection[_page] == null) _subSelection[_page] = "appearance";
                SectionButton("appearance", "界面与保存"); SectionButton("diagnostics", "身份与诊断"); return;
            }
            string first = null; bool exists = false;
            foreach (var feature in Features)
            {
                if (feature.Page != PageNames[_page]) continue;
                if (first == null) first = feature.Id;
                if (feature.Id == _subSelection[_page]) exists = true;
            }
            if (!exists) _subSelection[_page] = first;
            foreach (var feature in Features) if (feature.Page == PageNames[_page]) SectionButton(feature.Id, feature.Title);
            if (first == null) GUILayout.Label("暂无功能", _mutedStyle);
        }
        private void DrawDiagnostics()
        {
            GUILayout.Label(Name + " " + Version);
            GUILayout.Label("身份：" + RoleLabel);
            GUILayout.Label(CoreCompatible ? "已核对的程序集匹配" : "未通过检查：" + CompatibilityError);
            GUILayout.Label("输入保护：" + (HasGroup("菜单输入保护") ? "已安装，仍需游戏内验收" : "未接入"));
            GUILayout.Label("锚点：" + (GameAdapter.MainThreadAnchor != null ? "已配置" : "未配置"));
            foreach (var error in _groupErrors.Values) GUILayout.Label(error);
            GUILayout.Label(GameAdapter.Status, _mutedStyle);
        }
        private void DrawFeatureCards(string page)
        {
            foreach (var feature in Features)
                if (feature.Page == page && feature.Id == _subSelection[_page]) { Card(feature.Title, Blue, () => DrawFeature(feature)); return; }
            Card("功能接入", Blue, () => GUILayout.Label("尚未注册功能。请完成游戏适配。"));
        }
        private void DrawFeature(ITrainerFeature feature)
        {
            GUILayout.Label(feature.Note, _mutedStyle);
            bool hostLocked = feature.Scope == FeatureScope.Host && RoleOverride.Effective(GameAdapter.Role) == NetworkRole.Client;
            bool previous = GUI.enabled;
            GUI.enabled = previous && !hostLocked && GameplayAvailable;
            bool selected = _featureStates.Selected(feature.Id);
            string state = !selected ? "已关闭" : _featureStates.Suspended ? "已选择（全部临时停用）" : feature.Enabled ? "已启用" : "已选择（等待可用场景或重试）";
            bool next = MenuToggle(selected, state);
            if (next != selected) { _featureStates.Select(feature.Id, next); RestoreSelectedFeatures(); }
            feature.BuildControls(Controls(feature.Id));
            GUI.enabled = previous;
            if (hostLocked) GUILayout.Label("仅房主可用。", _mutedStyle);
            if (!GameplayAvailable) GUILayout.Label("游戏版本未通过检查或启动器已关闭。", _mutedStyle);
            if (!string.IsNullOrEmpty(feature.Error)) GUILayout.Label(feature.Error, _mutedStyle);
        }
        private Texture2D CreateNavIcon(int icon)
        {
            // 先画入纹理再整体缩放，避免缩放后的GUI旋转把图标线段画到窗口外。
            var lines = new List<Vector4>();
            void Line(float a, float b, float c, float d) => lines.Add(new Vector4(a, b, c, d));
            void Circle(float x, float y, float r)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI / 12, b = (i + 1) * Mathf.PI / 12;
                    Line(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, x + Mathf.Cos(b) * r, y + Mathf.Sin(b) * r);
                }
            }
            if (icon == 0) { Circle(12, 6, 3); Line(5, 21, 5, 18); Line(5, 18, 9, 13); Line(9, 13, 15, 13); Line(15, 13, 19, 18); Line(19, 18, 19, 21); }
            else if (icon == 1) { Line(3, 12, 9, 6); Line(9, 6, 16, 7); Line(16, 7, 21, 12); Line(21, 12, 16, 17); Line(16, 17, 9, 18); Line(9, 18, 3, 12); Line(3, 12, 2, 6); Line(2, 6, 7, 8); Line(3, 12, 2, 18); Line(2, 18, 7, 16); Circle(16, 11, 0.6f); }
            else if (icon == 2) { Circle(12, 12, 7); Line(12, 1, 12, 8); Line(12, 16, 12, 23); Line(1, 12, 8, 12); Line(16, 12, 23, 12); Circle(12, 12, 1); }
            else if (icon == 3) { Line(3, 8, 21, 8); Line(21, 8, 21, 21); Line(21, 21, 3, 21); Line(3, 21, 3, 8); Line(8, 8, 8, 4); Line(8, 4, 16, 4); Line(16, 4, 16, 8); Line(3, 13, 21, 13); Line(12, 11, 12, 15); }
            else for (int i = 0; i < 3; i++) { float y = 5 + i * 7, x = i == 1 ? 16 : 8; Line(3, y, 21, y); Circle(x, y, 2); }
            const int size = 48;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / 2, 24 - (y + 0.5f) / 2);
                float distance = float.MaxValue;
                foreach (var line in lines)
                {
                    var a = new Vector2(line.x, line.y); var d = new Vector2(line.z - line.x, line.w - line.y);
                    distance = Mathf.Min(distance, (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
                }
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01((1.05f - distance) * 2));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels); texture.Apply(); _uiTextures.Add(texture); return texture;
        }
        private void DrawAppearanceSettings()
        {
            GUILayout.Label($"界面大小 {SafeUiScale():0.00} 倍");
            _uiScale.Value = MenuSlider(SafeUiScale(), 0.7f, 1.4f);
            GUILayout.Label($"面板不透明度 {_uiOpacity.Value:P0}");
            _uiOpacity.Value = MenuSlider(_uiOpacity.Value, 0.65f, 0.98f);
            GUILayout.Label("半透明显示，不模糊游戏背景。", _mutedStyle);
            GUILayout.Label("菜单快捷键：" + MenuHotkeyLabel);
            if (GUILayout.Button(_bindingMenuKey ? "正在等待按键…点击取消" : "更改快捷键（点击后按键）"))
            {
                if (_bindingMenuKey) { _bindingMenuKey = false; _menuStatus = "已取消，快捷键未改变。"; }
                else BeginMenuHotkeyCapture();
            }
            GUILayout.Label(_bindingMenuKey ? "请按新按键，可搭配Ctrl、Shift、Alt；Esc取消。" : "支持字母、数字、功能键及组合键；请避开游戏常用键。", _mutedStyle);
            if (GUILayout.Button("保存参数与启用状态")) { Config.Save(); _menuStatus = "参数与功能选择已保存；下次进入可用场景后自动恢复。"; }
            if (GUILayout.Button("恢复界面默认")) { _bindingMenuKey = false; _uiScale.Value = 1; _uiOpacity.Value = 0.88f; _menuKey.Value = ConsoleKey.Insert; _menuModifiers.Value = 0; }
            GUILayout.Label("配置文件位置（参数调整会自动保存）");
            GUILayout.Label(Config.ConfigFilePath, _mutedStyle);
            if (GUILayout.Button("复制配置文件路径")) { GUIUtility.systemCopyBuffer = Config.ConfigFilePath; _menuStatus = "配置文件路径已复制。"; }
            GUILayout.Label("参数和功能选择自动保存；切关后恢复选择。全部临时停用保留组合，暂停期间保存也不会丢失。", _mutedStyle);
        }
    }
}
