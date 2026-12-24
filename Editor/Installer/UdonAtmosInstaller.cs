#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public class UdonAtmosInstaller : EditorWindow
    {
        private enum Lang { EN = 0, JA = 1, ZH = 2 }
        private const string LangPrefKey = "neunOrchid.udonAtmos.Lang";

        private Lang _lang = Lang.EN;
        private readonly string[] _langLabels = { "EN", "日本語", "中文" };

        private UdonAtmosEditorBackend _backend;
        private Vector2 _scroll;
        private bool _showAdvanced = false;

        private Font _fontEN; // 仅用于顶部品牌大标题/副标题
        private Font _fontJA; // ShipporiMincho-Regular
        private Font _fontZH; // SourceHanSerifCN-Regular-1

        private GUIStyle _brandTitleStyle;
        private GUIStyle _brandSubStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _primaryBtnStyle;
        private GUIStyle _secondaryBtnStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _miniStatusStyle;
        private GUIStyle _foldoutStyle;
        private GUIStyle _langBarStyle;

        [MenuItem("neunOrchid/udonAtmos Installer")]
        public static void Open()
        {
            var win = GetWindow<UdonAtmosInstaller>("udonAtmos Installer");
            win.minSize = new Vector2(380, 460);
        }

        private void OnEnable()
        {
            _lang = (Lang)EditorPrefs.GetInt(LangPrefKey, (int)Lang.EN);
            EnsureBackend();
            LoadBrandFonts();
            InvalidateStyles();
        }

        private void EnsureBackend()
        {
            if (_backend == null)
                _backend = new UdonAtmosEditorBackend();
            _backend.FindModules();
        }

        private void LoadBrandFonts()
        {
            _fontEN = LoadFontExactOrContains("Cinzel-VariableFont_wght", "Cinzel");
            _fontJA = LoadFontExactOrContains("ShipporiMincho-Regular", "ShipporiMincho");
            _fontZH = LoadFontExactOrContains("SourceHanSerifCN-Regular-1", "SourceHanSerifCN");
        }

        private Font LoadFontExactOrContains(string exactName, string fallbackKeyword)
        {
            string brandingDir = "Assets/neunOrchid/udonAtmos/Branding";
            if (!AssetDatabase.IsValidFolder(brandingDir)) return null;

            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { brandingDir });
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

        private Font GetFallbackEditorFont()
        {
            if (EditorStyles.label != null && EditorStyles.label.font != null)
                return EditorStyles.label.font;
            return Font.CreateDynamicFontFromOSFont("Arial", 12);
        }

        private Font GetActiveUIFont()
        {
            switch (_lang)
            {
                case Lang.JA: return _fontJA != null ? _fontJA : _fontZH;
                case Lang.ZH: return _fontZH != null ? _fontZH : _fontJA;
                default: return null; // EN 正文走系统默认无衬线，避免 Cinzel 串味
            }
        }

        private void InvalidateStyles()
        {
            _brandTitleStyle = null;
            _brandSubStyle = null;
            _sectionHeaderStyle = null;
            _primaryBtnStyle = null;
            _secondaryBtnStyle = null;
            _labelStyle = null;
            _miniStatusStyle = null;
            _foldoutStyle = null;
            _langBarStyle = null;
        }

        private void EnsureStyles()
        {
            Font fallbackFont = GetFallbackEditorFont();
            GUIStyle baseLabel = EditorStyles.label ?? GUI.skin.label;
            GUIStyle baseBold = EditorStyles.boldLabel ?? baseLabel;
            GUIStyle baseMini = EditorStyles.miniLabel ?? baseLabel;
            GUIStyle baseMiniBtn = EditorStyles.miniButton ?? GUI.skin.button;
            GUIStyle baseFoldout = EditorStyles.foldout ?? baseLabel;
            GUIStyle baseButton = GUI.skin.button ?? baseLabel;

            bool isDark = EditorGUIUtility.isProSkin;
            Font uiFont = GetActiveUIFont();
            Font brandFont = (_fontEN != null && _fontEN.dynamic) ? _fontEN : (uiFont ?? fallbackFont);

            Color titleColor = isDark ? new Color(0.95f, 0.93f, 0.88f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f);
            Color accentColor = isDark ? new Color(0.84f, 0.72f, 0.48f, 1f) : new Color(0.72f, 0.59f, 0.36f, 1f);

            _brandTitleStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                font = brandFont,
                fontSize = 26,
                fontStyle = FontStyle.Normal,
                richText = false
            };
            _brandTitleStyle.normal.textColor = titleColor;

            _brandSubStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                font = brandFont,
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                richText = false
            };
            _brandSubStyle.normal.textColor = accentColor;

            _langBarStyle = new GUIStyle(baseMiniBtn)
            {
                alignment = TextAnchor.MiddleCenter,
                font = uiFont,
                fontSize = 11
            };

            _sectionHeaderStyle = new GUIStyle(baseBold)
            {
                font = uiFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _sectionHeaderStyle.normal.textColor = titleColor;

            _primaryBtnStyle = new GUIStyle(baseButton)
            {
                alignment = TextAnchor.MiddleCenter,
                font = uiFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };

            _secondaryBtnStyle = new GUIStyle(baseButton)
            {
                alignment = TextAnchor.MiddleCenter,
                font = uiFont,
                fontSize = 11,
                fontStyle = FontStyle.Normal
            };

            _labelStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                font = uiFont,
                fontSize = 12
            };
            _labelStyle.normal.textColor = titleColor;

            _miniStatusStyle = new GUIStyle(baseMini)
            {
                alignment = TextAnchor.MiddleRight,
                font = uiFont,
                fontSize = 11
            };
            _miniStatusStyle.normal.textColor = accentColor;

            _foldoutStyle = new GUIStyle(baseFoldout)
            {
                font = uiFont,
                fontSize = 12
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

        private void OnGUI()
        {
            if (_backend == null)
                EnsureBackend();

            if (_brandTitleStyle == null || _brandSubStyle == null || _sectionHeaderStyle == null || _langBarStyle == null)
                EnsureStyles();

            DrawLanguageBar();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            DrawBrandHeader();
            EditorGUILayout.Space(8);

            bool hasCore = _backend != null && _backend.TimeMod != null && _backend.WeatherMod != null && _backend.WindMod != null;
            bool hasSun = _backend != null && _backend.TimeMod != null && _backend.TimeMod.sunLight != null;
            bool hasSky = RenderSettings.skybox != null &&
                          RenderSettings.skybox.shader != null &&
                          RenderSettings.skybox.shader.name == "neunOrchid/udonAtmos/Sky";
            bool hasRain = _backend != null && _backend.HasRainDome();
            bool allReady = hasCore && hasSun && hasSky;

            DrawStatusCard(hasCore, hasSun, hasSky, hasRain, allReady);
            EditorGUILayout.Space(10);

            DrawPrimaryAction(allReady);
            EditorGUILayout.Space(8);

            DrawAdvancedFoldout();

            EditorGUILayout.EndScrollView();
        }

        private void DrawLanguageBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                int next = GUILayout.Toolbar((int)_lang, _langLabels, _langBarStyle ?? EditorStyles.miniButton, GUILayout.Width(160));
                if (next != (int)_lang)
                {
                    _lang = (Lang)next;
                    EditorPrefs.SetInt(LangPrefKey, next);
                    InvalidateStyles();
                    Repaint();
                }
            }
        }

        private void DrawBrandHeader()
        {
            GUIStyle titleStyle = _brandTitleStyle ?? EditorStyles.boldLabel;
            GUIStyle subStyle = _brandSubStyle ?? EditorStyles.miniLabel;

            Color accentColor = EditorGUIUtility.isProSkin
                ? new Color(0.84f, 0.72f, 0.48f, 0.85f)
                : new Color(0.72f, 0.59f, 0.36f, 0.9f);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("UDONATMOS", titleStyle, GUILayout.Height(34));
            EditorGUILayout.LabelField("NEUNORCHID  ·  INSTALLER", subStyle, GUILayout.Height(16));
            EditorGUILayout.Space(6);

            Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(lineRect.x + 24f, lineRect.y, lineRect.width - 48f, 1f), accentColor);
            EditorGUILayout.Space(4);
        }

        private void DrawStatusCard(bool hasCore, bool hasSun, bool hasSky, bool hasRain, bool allReady)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string header = allReady
                        ? T("SCENE READY", "シーン準備完了", "场景已就绪")
                        : T("SETUP REQUIRED", "未設定の項目があります", "当前场景尚未配置完成");
                    EditorGUILayout.LabelField(header, _sectionHeaderStyle ?? EditorStyles.boldLabel);

                    if (GUILayout.Button(T("REFRESH", "更新", "刷新"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Width(72)))
                    {
                        EnsureBackend();
                    }
                }

                EditorGUILayout.Space(4);
                DrawStatusRow(T("Core Modules (Time / Weather / Wind)", "コア機能 (時間 / 天候 / 風)", "核心组件（时间 / 天气 / 风力）"), hasCore);
                DrawStatusRow(T("Sun Light (Directional Light)", "太陽光 (Directional Light)", "太阳光（Directional Light）"), hasSun);
                DrawStatusRow(T("Dynamic Skybox Material", "ダイナミックスカイボックス", "动态天空盒材质"), hasSky);
                DrawStatusRow(T("Rain Streaks Dome (Optional)", "雨幕ドーム (任意)", "雨幕穹顶（可选）"), hasRain);
            }
        }

        private void DrawPrimaryAction(bool allReady)
        {
            string mainBtnText = allReady
                ? T("VERIFY / REPAIR SCENE SETUP", "設定を再確認 / 修復する", "重新检查 / 修复场景配置")
                : T("INSTALL TO CURRENT SCENE", "現在のシーンにインストール", "一键安装到当前场景");

            if (GUILayout.Button(mainBtnText, _primaryBtnStyle ?? GUI.skin.button, GUILayout.Height(36)))
            {
                EnsureBackend();
                _backend.CreateOrCompleteRig();
                _backend.CreateAndApplySkyMaterial();
                _backend.CreateOrFindRainDome();
                _backend.CreateAndApplyWindHeatmapMaterial();
                _backend.FindModules();
                ShowNotification(new GUIContent(T("Setup Complete", "セットアップ完了", "配置完成")));
            }

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(!allReady))
            {
                if (GUILayout.Button(T("OPEN TUNER", "チューナーを開く (Tuner)", "打开参数调节器 (Tuner)"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(28)))
                {
                    EditorApplication.ExecuteMenuItem("neunOrchid/udonAtmos");
                }
            }
        }

        private void DrawAdvancedFoldout()
        {
            _showAdvanced = EditorGUILayout.Foldout(_showAdvanced, T("Advanced", "詳細オプション", "高级选项"), true, _foldoutStyle ?? EditorStyles.foldout);
            if (!_showAdvanced) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(T("CREATE CORE ONLY", "コアのみ作成", "仅创建/补全核心组件"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                    {
                        EnsureBackend();
                        _backend.CreateOrCompleteRig();
                        _backend.FindModules();
                    }
                    if (GUILayout.Button(T("APPLY SKYBOX ONLY", "スカイのみ適用", "仅生成/应用天空盒"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                    {
                        EnsureBackend();
                        _backend.CreateAndApplySkyMaterial();
                    }
                }

                EditorGUILayout.Space(2);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(T("CREATE RAIN DOME", "雨幕ドーム作成", "创建/修复雨幕穹顶"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                    {
                        EnsureBackend();
                        _backend.CreateOrFindRainDome();
                    }
                    if (GUILayout.Button(T("APPLY WIND HEATMAP", "風力ヒートマップ適用", "生成/应用风力热力图材质"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                    {
                        EnsureBackend();
                        _backend.CreateAndApplyWindHeatmapMaterial();
                    }
                }

                EditorGUILayout.Space(2);
                if (GUILayout.Button(T("SAVE RIG AS PREFAB", "現在の設定を Prefab 保存", "保存为 Prefab"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                {
                    EnsureBackend();
                    _backend.SaveAsPrefab();
                    ShowNotification(new GUIContent(T("Prefab Saved", "Prefab を保存しました", "Prefab 已保存")));
                }
            }
        }

        private void DrawStatusRow(string label, bool ok)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Color prev = GUI.color;
                GUI.color = ok ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.65f, 0.45f);
                GUILayout.Label(ok ? "●" : "○", _labelStyle ?? EditorStyles.label, GUILayout.Width(18));
                GUI.color = prev;
                EditorGUILayout.LabelField(label, _labelStyle ?? EditorStyles.label);
                string statusText = ok
                    ? T("Ready", "完了", "已就绪")
                    : T("Missing", "未設定", "缺失");
                EditorGUILayout.LabelField(statusText, _miniStatusStyle ?? EditorStyles.miniLabel, GUILayout.Width(58));
            }
        }
    }
}
#endif