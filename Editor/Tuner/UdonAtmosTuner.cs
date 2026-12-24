#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public partial class UdonAtmosTuner : EditorWindow
    {
        private enum Lang { EN = 0, JA = 1, ZH = 2 }
        private const string LangPrefKey = "neunOrchid.udonAtmos.Lang";

        private static readonly int ID_Time         = Shader.PropertyToID("_UdonAtmo_Time");
        private static readonly int ID_SunDir       = Shader.PropertyToID("_UdonAtmo_SunDir");
        private static readonly int ID_MoonDir      = Shader.PropertyToID("_UdonAtmo_MoonDir");
        private static readonly int ID_WeatherState = Shader.PropertyToID("_UdonAtmo_WeatherState");

        private Lang _lang = Lang.EN;
        private readonly string[] _langLabels = { "EN", "日本語", "中文" };

        private float _hour = 14.0f;
        private float _sunAzimuth = 35.0f;
        private float _clouds = 0.48f;
        private float _rain = 0.0f;
        private float _wetness = 0.0f;
        private float _windAngle = 45.0f;
        private float _windSpeed = 1.0f;
        private bool _animateWind = true;

        private readonly UdonAtmosWindController _wind = new UdonAtmosWindController();

        private double _lastTime;
        private Vector2 _scroll;
        private Material _skyMat;

        private Font _fontEN;
        private Font _fontJA;
        private Font _fontZH;

        private GUIStyle _brandTitleStyle;
        private GUIStyle _brandSubStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _miniBtnStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _valueBoxStyle;
        private GUIStyle _statusStyle;

        private Color GoldAccent => EditorGUIUtility.isProSkin
            ? new Color(0.84f, 0.72f, 0.48f, 1f)
            : new Color(0.70f, 0.56f, 0.32f, 1f);

        private Color TrackBg => EditorGUIUtility.isProSkin
            ? new Color(0.11f, 0.11f, 0.12f, 1f)
            : new Color(0.78f, 0.78f, 0.80f, 1f);

        [MenuItem("neunOrchid/udonAtmos", priority = 0)]
        public static void Open()
        {
            var win = GetWindow<UdonAtmosTuner>("udonAtmos");
            win.minSize = new Vector2(380, 560);
        }

        private void OnEnable()
        {
            _lang = (Lang)EditorPrefs.GetInt(LangPrefKey, (int)Lang.EN);
            _lastTime = EditorApplication.timeSinceStartup;

            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
            LoadBrandFonts();
            InvalidateStyles();
            RefreshSkyMaterial();
            LoadDramaTable();
            _wind.Reset(_windAngle, _windSpeed);
            ApplyGlobals();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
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
            Font fallback = GetFallbackEditorFont();
            switch (_lang)
            {
                case Lang.JA: return _fontJA ?? _fontZH ?? _fontEN ?? fallback;
                case Lang.ZH: return _fontZH ?? _fontJA ?? _fontEN ?? fallback;
                default: return _fontEN ?? _fontZH ?? _fontJA ?? fallback;
            }
        }

        private void InvalidateStyles()
        {
            _brandTitleStyle = null;
            _brandSubStyle = null;
            _sectionHeaderStyle = null;
            _btnStyle = null;
            _miniBtnStyle = null;
            _labelStyle = null;
            _valueBoxStyle = null;
            _statusStyle = null;
        }

        private void EnsureStyles(Font baseFont)
        {
            Font safeFont = baseFont ?? GetFallbackEditorFont();
            GUIStyle baseLabel = EditorStyles.label ?? GUI.skin.label;
            GUIStyle baseBold = EditorStyles.boldLabel ?? baseLabel;
            GUIStyle baseMini = EditorStyles.miniLabel ?? baseLabel;
            GUIStyle baseMiniBtn = EditorStyles.miniButton ?? GUI.skin.button;
            GUIStyle baseNumber = EditorStyles.numberField ?? GUI.skin.textField;
            GUIStyle baseButton = GUI.skin.button ?? baseLabel;

            bool isDark = EditorGUIUtility.isProSkin;
            Font brandFont = (_fontEN != null && _fontEN.dynamic) ? _fontEN : safeFont;
            Color titleColor = isDark ? new Color(0.95f, 0.93f, 0.88f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f);

            _brandTitleStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                font = brandFont,
                fontSize = 24,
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
            _brandSubStyle.normal.textColor = GoldAccent;

            _sectionHeaderStyle = new GUIStyle(baseBold)
            {
                font = safeFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _sectionHeaderStyle.normal.textColor = titleColor;

            _btnStyle = new GUIStyle(baseButton)
            {
                alignment = TextAnchor.MiddleCenter,
                font = safeFont,
                fontSize = 12,
                fontStyle = FontStyle.Normal
            };

            _miniBtnStyle = new GUIStyle(baseMiniBtn)
            {
                alignment = TextAnchor.MiddleCenter,
                font = safeFont,
                fontSize = 11,
                fontStyle = FontStyle.Normal
            };

            _labelStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                font = safeFont,
                fontSize = 11
            };
            _labelStyle.normal.textColor = titleColor;

            _valueBoxStyle = new GUIStyle(baseNumber)
            {
                alignment = TextAnchor.MiddleRight,
                font = safeFont,
                fontSize = 11
            };

            _statusStyle = new GUIStyle(baseMini)
            {
                alignment = TextAnchor.MiddleLeft,
                font = safeFont,
                fontSize = 11
            };
            _statusStyle.normal.textColor = GoldAccent;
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

        private void RefreshSkyMaterial()
        {
            if (RenderSettings.skybox != null &&
                RenderSettings.skybox.shader != null &&
                RenderSettings.skybox.shader.name == "neunOrchid/udonAtmos/Sky")
            {
                _skyMat = RenderSettings.skybox;
            }
            else
            {
                _skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/neunOrchid/udonAtmos/Generated/M_UdonAtmos_Sky.mat");
            }
        }

        private void OnEditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastTime), 0f, 0.1f);
            _lastTime = now;

            bool needsRepaint = _wind.Tick(dt, _animateWind);

            if (UpdateDrama(dt))
            {
                needsRepaint = true;
                Repaint();
            }

            if (needsRepaint)
            {
                if (_wind.IsShifting) Repaint();
                SceneView.RepaintAll();
            }
        }

        private void OnGUI()
        {
            Font activeFont = GetActiveUIFont();

            Font prevSkinFont = GUI.skin != null ? GUI.skin.font : null;
            Font prevLabelFont = EditorStyles.label != null ? EditorStyles.label.font : null;
            Font prevMiniLabelFont = EditorStyles.miniLabel != null ? EditorStyles.miniLabel.font : null;
            Font prevMiniBoldFont = EditorStyles.miniBoldLabel != null ? EditorStyles.miniBoldLabel.font : null;
            Font prevPopupFont = EditorStyles.popup != null ? EditorStyles.popup.font : null;
            Font prevToggleFont = EditorStyles.toggle != null ? EditorStyles.toggle.font : null;

            if (GUI.skin != null) GUI.skin.font = activeFont;
            if (EditorStyles.label != null) EditorStyles.label.font = activeFont;
            if (EditorStyles.miniLabel != null) EditorStyles.miniLabel.font = activeFont;
            if (EditorStyles.miniBoldLabel != null) EditorStyles.miniBoldLabel.font = activeFont;
            if (EditorStyles.popup != null) EditorStyles.popup.font = activeFont;
            if (EditorStyles.toggle != null) EditorStyles.toggle.font = activeFont;

            try
            {
                if (_brandTitleStyle == null || _brandSubStyle == null || _sectionHeaderStyle == null || _labelStyle == null)
                    EnsureStyles(activeFont);

                DrawLanguageBar();

                _scroll = EditorGUILayout.BeginScrollView(_scroll);

                DrawBrandHeader();
                EditorGUILayout.Space(8);

                DrawPresets();
                EditorGUILayout.Space(8);
                DrawAtmosphereControls();
                EditorGUILayout.Space(8);
                DrawCloudMaterialParams();
                EditorGUILayout.Space(8);
                DrawDramaTable();
                EditorGUILayout.Space(8);
                DrawStatusReadout();

                EditorGUILayout.EndScrollView();
            }
            finally
            {
                if (GUI.skin != null) GUI.skin.font = prevSkinFont;
                if (EditorStyles.label != null) EditorStyles.label.font = prevLabelFont;
                if (EditorStyles.miniLabel != null) EditorStyles.miniLabel.font = prevMiniLabelFont;
                if (EditorStyles.miniBoldLabel != null) EditorStyles.miniBoldLabel.font = prevMiniBoldFont;
                if (EditorStyles.popup != null) EditorStyles.popup.font = prevPopupFont;
                if (EditorStyles.toggle != null) EditorStyles.toggle.font = prevToggleFont;
            }
        }

        private void DrawLanguageBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                int next = GUILayout.Toolbar((int)_lang, _langLabels, _miniBtnStyle ?? EditorStyles.miniButton, GUILayout.Width(160));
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

            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("UDONATMOS", titleStyle, GUILayout.Height(30));
            EditorGUILayout.LabelField("NEUNORCHID  ·  STUDIO", subStyle, GUILayout.Height(15));
            EditorGUILayout.Space(4);

            Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(lineRect.x + 24f, lineRect.y, lineRect.width - 48f, 1f), new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.75f));
        }

        private void DrawPresets()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("Presets", "プリセット", "快捷预设"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                EditorGUILayout.Space(3);

                GUIStyle btn = _btnStyle ?? GUI.skin.button;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(T("Dawn", "夜明け", "拂晓"), btn, GUILayout.Height(24))) ApplyPreset(6.1f, 0.38f, 0.0f, 0.8f);
                    if (GUILayout.Button(T("Noon", "快晴", "正午晴"), btn, GUILayout.Height(24))) ApplyPreset(12.5f, 0.25f, 0.0f, 0.6f);
                    if (GUILayout.Button(T("Cloudy", "曇り", "多云"), btn, GUILayout.Height(24))) ApplyPreset(13.5f, 0.62f, 0.0f, 1.0f);
                    if (GUILayout.Button(T("Sunset", "夕焼け", "黄昏"), btn, GUILayout.Height(24))) ApplyPreset(17.9f, 0.52f, 0.0f, 0.9f);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(T("Rain", "雨", "阴雨"), btn, GUILayout.Height(24))) ApplyPreset(14.0f, 0.88f, 0.65f, 1.6f);
                    if (GUILayout.Button(T("Storm", "嵐", "暴风雨"), btn, GUILayout.Height(24))) ApplyPreset(15.5f, 1.00f, 1.00f, 3.0f);
                    if (GUILayout.Button(T("Night", "晴夜", "月夜晴"), btn, GUILayout.Height(24))) ApplyPreset(23.0f, 0.30f, 0.0f, 0.6f);
                    if (GUILayout.Button(T("Overcast", "曇夜", "月夜厚云"), btn, GUILayout.Height(24))) ApplyPreset(1.5f, 0.72f, 0.0f, 1.1f);
                }
            }
        }

        private void ApplyPreset(float hour, float clouds, float rain, float windSpeed)
        {
            StopDramaPlayback();
            _hour = hour;
            _clouds = clouds;
            _rain = rain;
            _wetness = Mathf.Clamp01(rain * 1.1f);
            _windSpeed = windSpeed;
            ApplyGlobals();
        }

        private void ApplyCloudMaterial(float scale, float soft, float light)
        {
            if (_skyMat == null) return;
            Undo.RecordObject(_skyMat, "Adjust Sky Cloud Params");
            _skyMat.SetFloat("_CloudScale", scale);
            _skyMat.SetFloat("_CloudSoftness", soft);
            _skyMat.SetFloat("_CloudLightStrength", light);
            EditorUtility.SetDirty(_skyMat);
            SceneView.RepaintAll();
        }

        private float DrawGoldSlider(string label, float value, float min, float max)
        {
            Rect row = EditorGUILayout.GetControlRect(false, 20f);
            float labelW = 104f;
            float numW = 48f;
            float gap = 8f;

            Rect labelRect = new Rect(row.x, row.y, labelW, row.height);
            Rect sliderRect = new Rect(row.x + labelW + gap, row.y, Mathf.Max(40f, row.width - labelW - numW - gap * 2f), row.height);
            Rect numRect = new Rect(row.xMax - numW, row.y + 1f, numW, row.height - 2f);

            GUI.Label(labelRect, label, _labelStyle ?? EditorStyles.label);

            int controlID = GUIUtility.GetControlID(FocusType.Passive, sliderRect);
            Event e = Event.current;

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (sliderRect.Contains(e.mousePosition) && e.button == 0)
                    {
                        GUIUtility.hotControl = controlID;
                        float t = Mathf.InverseLerp(sliderRect.x, sliderRect.xMax, e.mousePosition.x);
                        value = Mathf.Lerp(min, max, t);
                        GUI.changed = true;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlID)
                    {
                        float t = Mathf.InverseLerp(sliderRect.x, sliderRect.xMax, e.mousePosition.x);
                        value = Mathf.Lerp(min, max, t);
                        GUI.changed = true;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlID)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
            }

            if (e.type == EventType.Repaint)
            {
                float norm = Mathf.InverseLerp(min, max, value);
                float trackH = 4f;
                float trackY = sliderRect.y + (sliderRect.height - trackH) * 0.5f;

                Rect trackRect = new Rect(sliderRect.x, trackY, sliderRect.width, trackH);
                EditorGUI.DrawRect(trackRect, TrackBg);

                Rect fillRect = new Rect(sliderRect.x, trackY, sliderRect.width * norm, trackH);
                EditorGUI.DrawRect(fillRect, GoldAccent);

                float thumbW = 6f;
                float thumbH = 12f;
                float thumbX = Mathf.Clamp(sliderRect.x + sliderRect.width * norm - thumbW * 0.5f, sliderRect.x, sliderRect.xMax - thumbW);
                float thumbY = sliderRect.y + (sliderRect.height - thumbH) * 0.5f;
                Color thumbColor = GUIUtility.hotControl == controlID
                    ? new Color(1f, 0.96f, 0.85f, 1f)
                    : new Color(0.95f, 0.92f, 0.85f, 1f);
                EditorGUI.DrawRect(new Rect(thumbX, thumbY, thumbW, thumbH), thumbColor);
            }

            value = Mathf.Clamp(EditorGUI.FloatField(numRect, (float)Math.Round(value, 2), _valueBoxStyle ?? EditorStyles.numberField), min, max);
            return value;
        }

        private void DrawStatusReadout()
        {
            ComputeSunAndDay(out Vector3 sunDir, out float dayFactor);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                int hh = Mathf.FloorToInt(_hour);
                int mm = Mathf.FloorToInt((_hour - hh) * 60f);
                string windStateLabel = _wind.IsShifting ? " · 柔和换向中" : "";
                EditorGUILayout.LabelField(
                    $"{hh:00}:{mm:00}   ·   DayFactor: {dayFactor:F2}   ·   SunY: {sunDir.y:F2}{windStateLabel}",
                    _statusStyle ?? EditorStyles.miniLabel);
            }
        }

        private void ComputeSunAndDay(out Vector3 sunDir, out float dayFactor)
        {
            float elevAngle = ((_hour - 6.0f) / 12.0f) * Mathf.PI;
            float sinE = Mathf.Sin(elevAngle);
            float cosE = Mathf.Cos(elevAngle);
            float azRad = _sunAzimuth * Mathf.Deg2Rad;

            sunDir = new Vector3(
                cosE * Mathf.Cos(azRad),
                sinE,
                cosE * Mathf.Sin(azRad)
            ).normalized;

            dayFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.22f, sunDir.y));
        }

        private void ApplyGlobals()
        {
            ComputeSunAndDay(out Vector3 sunDir, out float dayFactor);
            Vector3 moonDir = -sunDir;

            _wind.SetTarget(_windAngle, _windSpeed);

            Shader.SetGlobalVector(ID_Time, new Vector4(_hour / 24f, _hour, dayFactor, 0f));
            Shader.SetGlobalVector(ID_SunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            Shader.SetGlobalVector(ID_MoonDir, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            Shader.SetGlobalVector(ID_WeatherState, new Vector4(_rain, 0f, _clouds, _wetness));
            _wind.PushShaderGlobals();

            Light sunLight = RenderSettings.sun;
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.LookRotation(-sunDir);
                sunLight.intensity = Mathf.Lerp(0.08f, 1.2f, dayFactor) * Mathf.Lerp(1.0f, 0.35f, _rain);
                sunLight.color = Color.Lerp(new Color(0.55f, 0.68f, 0.95f), new Color(1.0f, 0.96f, 0.88f), dayFactor);
            }

            SceneView.RepaintAll();
        }
    }
}
#endif