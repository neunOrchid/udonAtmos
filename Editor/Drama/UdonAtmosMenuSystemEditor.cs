#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UdonSharpEditor;
using neunOrchid.udonAtmos.Runtime;

namespace neunOrchid.udonAtmos.Editor
{
    [CustomEditor(typeof(UdonAtmosMenuSystem))]
    public class UdonAtmosMenuSystemEditor : UnityEditor.Editor
    {
        private enum Lang { EN = 0, JA = 1, ZH = 2 }
        private const string LangPrefKey = "neunOrchid.udonAtmos.Lang";

        private Lang _lang = Lang.EN;
        private readonly string[] _langLabels = { "EN", "日本語", "中文" };

        private bool _showRefs = false;

        private Font _fontEN;
        private Font _fontJA;
        private Font _fontZH;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _miniBtnStyle;

        private Color GoldAccent => EditorGUIUtility.isProSkin
            ? new Color(0.84f, 0.72f, 0.48f, 1f)
            : new Color(0.70f, 0.56f, 0.32f, 1f);

        private void OnEnable()
        {
            _lang = (Lang)EditorPrefs.GetInt(LangPrefKey, (int)Lang.EN);
            _fontEN = LoadFont("Cinzel-VariableFont_wght", "Cinzel");
            _fontJA = LoadFont("ShipporiMincho-Regular", "ShipporiMincho");
            _fontZH = LoadFont("SourceHanSerifCN-Regular-1", "SourceHanSerifCN");
            _titleStyle = null;
        }

        private Font GetActiveFont()
        {
            Font fallback = EditorStyles.label != null ? EditorStyles.label.font : null;
            switch (_lang)
            {
                case Lang.JA: return _fontJA ?? _fontZH ?? _fontEN ?? fallback;
                case Lang.ZH: return _fontZH ?? _fontJA ?? _fontEN ?? fallback;
                default: return _fontEN ?? _fontZH ?? _fontJA ?? fallback;
            }
        }

        private void EnsureStyles()
        {
            Font active = GetActiveFont();
            Font brand = (_fontEN != null && _fontEN.dynamic) ? _fontEN : active;
            Color titleColor = EditorGUIUtility.isProSkin
                ? new Color(0.95f, 0.93f, 0.88f, 1f)
                : new Color(0.14f, 0.13f, 0.12f, 1f);

            _titleStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                font = brand,
                fontSize = 16,
                fontStyle = FontStyle.Normal
            };
            _titleStyle.normal.textColor = titleColor;

            _subStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                font = brand,
                fontSize = 9
            };
            _subStyle.normal.textColor = GoldAccent;

            _sectionStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                font = active,
                fontSize = 11
            };
            _sectionStyle.normal.textColor = GoldAccent;

            _miniBtnStyle = new GUIStyle(EditorStyles.miniButton)
            {
                font = active,
                fontSize = 10
            };
        }

        private string T(string en, string ja, string zh)
        {
            switch (_lang)
            {
                case Lang.JA: return ja;
                case Lang.ZH: return zh;
                default: return en;
            }
        }

        public override void OnInspectorGUI()
        {
            // 保留 UdonSharp 原生头部（Program Source / Sync 等），校验失败时自动退出
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            if (_titleStyle == null) EnsureStyles();

            serializedObject.Update();

            // 顶部品牌条 + 三语言切换
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField("UDONATMOS MENU", _titleStyle, GUILayout.Height(20));
                    EditorGUILayout.LabelField("NEUNORCHID  ·  STUDIO", _subStyle, GUILayout.Height(12));
                }
                GUILayout.FlexibleSpace();
                int next = GUILayout.Toolbar((int)_lang, _langLabels, _miniBtnStyle, GUILayout.Width(136), GUILayout.Height(20));
                if (next != (int)_lang)
                {
                    _lang = (Lang)next;
                    EditorPrefs.SetInt(LangPrefKey, next);
                    _titleStyle = null;
                    EnsureStyles();
                    Repaint();
                }
            }

            Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(lineRect, new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.7f));
            EditorGUILayout.Space(6);

            // 1. 菜单与跟随设置
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("Menu & HUD Follow", "メニュー・HUD追従", "菜单与 HUD 跟随"), _sectionStyle);
                DrawProp("menuRoot", T("Menu Root", "メニュー本体", "菜单根节点"));
                DrawProp("anchorToWorld", T("Anchor to World", "ワールド固定", "固定在场景位置"));
                DrawProp("worldAnchor", T("World Anchor", "固定ポイント", "固定锚点（可选）"));
                DrawProp("hudOffset", T("HUD Offset", "HUDオフセット", "HUD 偏移"));
                DrawProp("followLerp", T("Follow Lerp", "追従補間速度", "跟随平滑速度"));
                DrawProp("followContinuously", T("Follow Continuously", "常時追従", "持续跟随视角"));
                DrawProp("autoHideSeconds", T("Auto Hide (s)", "自動非表示 (秒)", "自动隐藏 (秒)"));
            }
            EditorGUILayout.Space(4);

            // 2. 风力与风向无级控制
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("Wind Control (Stepless)", "風力・風向 (無段階)", "风力与风向（无级）"), _sectionStyle);
                DrawProp("pushWindGlobals", T("Push Wind Globals", "グローバル風力を送信", "推送全局风力变量"));
                DrawProp("windSpeed", T("Wind Speed (0–3)", "風速 (0–3)", "风速 (0–3)"));
                DrawProp("windAngle", T("Wind Angle (0–360°)", "風向 (0–360°)", "风向 (0–360°)"));
                DrawProp("windSmoothLerp", T("Smooth Lerp", "補間速度", "平滑过渡速度"));
            }
            EditorGUILayout.Space(4);

            // 3. Drama 联动与默认语言
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("Drama & Language", "ドラマ連携・言語", "Drama 联动与默认语言"), _sectionStyle);
                DrawProp("dramaRunner", T("Drama Runner", "Drama Runner", "Drama 控制器"));
                DrawProp("sunAzimuth", T("Sun Azimuth", "太陽方位角", "太阳方位角"));
                SerializedProperty langProp = serializedObject.FindProperty("currentLang");
                if (langProp != null)
                {
                    langProp.intValue = EditorGUILayout.Popup(
                        T("Default Runtime Lang", "起動時の言語", "游戏内默认语言"),
                        Mathf.Clamp(langProp.intValue, 0, 2),
                        _langLabels);
                }
            }
            EditorGUILayout.Space(4);

            // 4. PC / VR 呼出触发设置
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("PC / VR Triggers", "PC / VR 起動トリガー", "PC / VR 呼出触发"), _sectionStyle);
                DrawProp("desktopTriggerMode", T("PC Trigger Mode", "PC 起動方式", "PC 触发模式"));
                DrawProp("desktopSingleInput", T("PC Single Input", "PC 単一入力", "PC 单键输入"));
                EditorGUILayout.Space(2);
                DrawProp("vrTriggerMode", T("VR Trigger Mode", "VR 起動方式", "VR 触发模式"));
                DrawProp("vrSingleInput", T("VR Single Input", "VR 単一入力", "VR 单键输入"));
                DrawProp("vrComboRequireGrabAndUse", T("VR Combo: Grab + Use", "VR 同時押し: Grab + Use", "VR 组合键: Grab + Use"));
                DrawProp("vrComboHoldSeconds", T("VR Hold Seconds", "VR 長押し時間 (秒)", "VR 按住时长 (秒)"));
                EditorGUILayout.Space(2);
                DrawProp("toggleCooldown", T("Toggle Cooldown", "切替クールダウン", "开关冷却时间"));
            }
            EditorGUILayout.Space(4);

            // 5. 默认折叠的内部 UI 引用（避免干扰日常调参）
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _showRefs = EditorGUILayout.Foldout(_showRefs,
                    T("UI Text & Slider References (Auto-Wired)", "UIテキスト・スライダー参照 (自動接続済)", "UI 文本与滑条引用（已自动绑定）"),
                    true);
                if (_showRefs)
                {
                    EditorGUI.indentLevel++;
                    DrawProp("presetsHeaderText", T("Presets Header", "プリセット見出し", "预设标题"));
                    DrawProp("presetButtonTexts", T("Preset Buttons (8)", "プリセットボタン (8)", "预设按钮文本 (8)"), true);
                    DrawProp("windHeaderText", T("Wind Header", "風力見出し", "风力标题"));
                    DrawProp("windSpeedLabelText", T("Wind Speed Label", "風速ラベル", "风速标签"));
                    DrawProp("windSpeedValueText", T("Wind Speed Value", "風速値", "风速数值"));
                    DrawProp("windAngleLabelText", T("Wind Angle Label", "風向ラベル", "风向标签"));
                    DrawProp("windAngleValueText", T("Wind Angle Value", "風向値", "风向数值"));
                    DrawProp("windSpeedSlider", T("Wind Speed Slider", "風速スライダー", "风速滑条"));
                    DrawProp("windAngleSlider", T("Wind Angle Slider", "風向スライダー", "风向滑条"));
                    DrawProp("dramaStateText", T("Drama State", "ドラマ状態", "Drama 状态"));
                    DrawProp("dramaToggleText", T("Drama Toggle Btn", "再生/一時停止文字", "播放/暂停文本"));
                    DrawProp("dramaResetText", T("Drama Reset Btn", "リセット文字", "重置按钮文本"));
                    DrawProp("statusText", T("Status Bar", "ステータスバー", "底部状态栏"));
                    EditorGUI.indentLevel--;
                }
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                UdonSharpEditorUtility.CopyProxyToUdon((UdonSharp.UdonSharpBehaviour)target);
            }
        }

        private void DrawProp(string name, string label, bool includeChildren = false)
        {
            SerializedProperty prop = serializedObject.FindProperty(name);
            if (prop != null)
            {
                EditorGUILayout.PropertyField(prop, new GUIContent(label), includeChildren);
            }
        }

        private Font LoadFont(string exactName, string fallbackKeyword)
        {
            string dir = "Assets/neunOrchid/udonAtmos/Branding";
            if (!AssetDatabase.IsValidFolder(dir)) return null;

            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { dir });
            Font fallback = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileName, exactName, StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Font>(path);
                if (fallback == null && fileName.IndexOf(fallbackKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    fallback = AssetDatabase.LoadAssetAtPath<Font>(path);
            }
            return fallback;
        }
    }
}
#endif