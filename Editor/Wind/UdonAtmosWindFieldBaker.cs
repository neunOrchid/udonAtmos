#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public class UdonAtmosWindFieldBaker : EditorWindow
    {
        private enum Lang { EN = 0, JA = 1, ZH = 2 }
        private const string LangPrefKey = "neunOrchid.udonAtmos.Lang";

        private Lang _lang = Lang.EN;
        private readonly string[] _langLabels = { "EN", "日本語", "中文" };

        private Font _fontEN;
        private Font _fontJA;
        private Font _fontZH;

        private GUIStyle _brandTitleStyle;
        private GUIStyle _brandSubStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _primaryBtnStyle;
        private GUIStyle _secondaryBtnStyle;
        private GUIStyle _readoutStyle;
        private GUIStyle _fieldLabelStyle;
        private GUIStyle _valueBoxStyle;
        private GUIStyle _axisLabelXStyle;
        private GUIStyle _axisLabelZStyle;

        private Renderer _targetFloor;
        private Material _flowMat;
        private int _resolution = 512;
        private float _sampleHeight = 0.8f;
        private float _probeRadius = 0.06f;

        private WindPresetDirection _presetDirection = WindPresetDirection.NorthEast_45;
        private bool _snapAlleyToPreset = true;
        private float _windAngle = 45f;
        private float _globalWindSpeed = 1.0f;

        private float _upwindDistance = 12f;
        private float _canyonCheckDist = 6f;
        private float _arrowSpacingMeters = 1.2f;

        private bool _spawnPreviewPlane = true;
        private float _previewHeightOffset = 0.05f;

        private bool _followViewInCompass = true;
        private bool _syncWindToView = false;

        private Vector2 _scroll;

        private Color GoldAccent => EditorGUIUtility.isProSkin
            ? new Color(0.84f, 0.72f, 0.48f, 1f)
            : new Color(0.70f, 0.56f, 0.32f, 1f);

        private Color TrackBg => EditorGUIUtility.isProSkin
            ? new Color(0.11f, 0.11f, 0.12f, 1f)
            : new Color(0.78f, 0.78f, 0.80f, 1f);

        [MenuItem("neunOrchid/udonAtmos Wind Field Baker", priority = 2)]
        public static void Open()
        {
            var win = GetWindow<UdonAtmosWindFieldBaker>("Wind Field Baker");
            win.minSize = new Vector2(390, 580);
        }

        private void OnEnable()
        {
            _lang = (Lang)EditorPrefs.GetInt(LangPrefKey, (int)Lang.EN);
            float prevSpeed = Shader.GetGlobalVector("_UdonAtmo_WindDir").w;
            if (prevSpeed > 0.001f) _globalWindSpeed = Mathf.Clamp(prevSpeed, 0f, 4f);

            LoadBrandFonts();
            InvalidateStyles();
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
        }

        private void OnEditorUpdate()
        {
            if (!_followViewInCompass && !_syncWindToView) return;

            if (_syncWindToView)
            {
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null && sv.camera != null)
                {
                    Vector3 fwd = sv.camera.transform.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude > 1e-4f)
                    {
                        fwd.Normalize();
                        float ang = (Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg + 360f) % 360f;
                        _presetDirection = WindPresetDirection.CustomAngle;
                        _windAngle = ang;
                        Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(fwd.x, 0f, fwd.z, _globalWindSpeed));
                    }
                }
            }

            Repaint();
        }

        private void PushGlobalWindSpeed(float speed)
        {
            _globalWindSpeed = Mathf.Clamp(speed, 0f, 4f);
            Vector4 prev = Shader.GetGlobalVector("_UdonAtmo_WindDir");
            Vector2 dir = new Vector2(prev.x, prev.z);
            if (dir.sqrMagnitude <= 1e-6f)
            {
                float rad = _windAngle * Mathf.Deg2Rad;
                dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            }
            else
            {
                dir.Normalize();
            }
            Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(dir.x, 0f, dir.y, _globalWindSpeed));
            SceneView.RepaintAll();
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

        private Font GetActiveBodyFont()
        {
            Font fallback = GetFallbackEditorFont();
            switch (_lang)
            {
                case Lang.JA: return _fontJA ?? _fontZH ?? _fontEN ?? fallback;
                case Lang.ZH: return _fontZH ?? _fontJA ?? _fontEN ?? fallback;
                default: return _fontEN ?? _fontZH ?? _fontJA ?? fallback;
            }
        }

        private Font GetBrandFont(Font bodyFont)
        {
            if (_lang == Lang.EN && _fontEN != null && _fontEN.dynamic)
                return _fontEN;
            return bodyFont;
        }

        private void InvalidateStyles()
        {
            _brandTitleStyle = null;
            _brandSubStyle = null;
            _sectionHeaderStyle = null;
            _primaryBtnStyle = null;
            _secondaryBtnStyle = null;
            _readoutStyle = null;
            _fieldLabelStyle = null;
            _valueBoxStyle = null;
            _axisLabelXStyle = null;
            _axisLabelZStyle = null;
        }

        private void EnsureStyles()
        {
            Font fallbackFont = GetFallbackEditorFont();
            Font bodyFont = GetActiveBodyFont() ?? fallbackFont;
            Font brandFont = GetBrandFont(bodyFont) ?? fallbackFont;

            GUIStyle baseLabel = EditorStyles.label ?? GUI.skin.label;
            GUIStyle baseBold = EditorStyles.boldLabel ?? baseLabel;
            GUIStyle baseMini = EditorStyles.miniLabel ?? baseLabel;
            GUIStyle baseMiniBold = EditorStyles.miniBoldLabel ?? baseBold;
            GUIStyle baseNumber = EditorStyles.numberField ?? GUI.skin.textField;
            GUIStyle baseButton = GUI.skin.button ?? baseLabel;

            bool isDark = EditorGUIUtility.isProSkin;
            Color titleColor = isDark ? new Color(0.95f, 0.93f, 0.88f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f);
            Color accentColor = GoldAccent;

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
            _brandSubStyle.normal.textColor = accentColor;

            _sectionHeaderStyle = new GUIStyle(baseBold)
            {
                font = bodyFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _sectionHeaderStyle.normal.textColor = titleColor;

            _primaryBtnStyle = new GUIStyle(baseButton)
            {
                alignment = TextAnchor.MiddleCenter,
                font = bodyFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };

            _secondaryBtnStyle = new GUIStyle(baseButton)
            {
                alignment = TextAnchor.MiddleCenter,
                font = bodyFont,
                fontSize = 12,
                fontStyle = FontStyle.Normal
            };

            _readoutStyle = new GUIStyle(baseMini)
            {
                alignment = TextAnchor.MiddleRight,
                font = bodyFont,
                fontSize = 11
            };
            _readoutStyle.normal.textColor = accentColor;

            _fieldLabelStyle = new GUIStyle(baseLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                font = bodyFont,
                fontSize = 11
            };
            _fieldLabelStyle.normal.textColor = titleColor;

            _valueBoxStyle = new GUIStyle(baseNumber)
            {
                alignment = TextAnchor.MiddleRight,
                font = bodyFont,
                fontSize = 11
            };

            _axisLabelXStyle = new GUIStyle(baseMiniBold)
            {
                alignment = TextAnchor.MiddleCenter,
                font = bodyFont,
                fontSize = 10
            };
            _axisLabelXStyle.normal.textColor = new Color(0.95f, 0.45f, 0.45f, 0.95f);

            _axisLabelZStyle = new GUIStyle(baseMiniBold)
            {
                alignment = TextAnchor.MiddleCenter,
                font = bodyFont,
                fontSize = 10
            };
            _axisLabelZStyle.normal.textColor = new Color(0.45f, 0.68f, 0.98f, 0.95f);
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

        private float DrawGoldSlider(string label, float value, float min, float max)
        {
            Rect row = EditorGUILayout.GetControlRect(false, 20f);
            const float labelW = 138f;
            const float numW = 54f;
            const float gap = 8f;

            Rect labelRect = new Rect(row.x, row.y, labelW, row.height);
            Rect sliderRect = new Rect(row.x + labelW + gap, row.y, Mathf.Max(40f, row.width - labelW - numW - gap * 2f), row.height);
            Rect numRect = new Rect(row.xMax - numW, row.y + 1f, numW, row.height - 2f);

            GUI.Label(labelRect, label, _fieldLabelStyle ?? EditorStyles.label);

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
                const float trackH = 4f;
                float trackY = sliderRect.y + (sliderRect.height - trackH) * 0.5f;

                EditorGUI.DrawRect(new Rect(sliderRect.x, trackY, sliderRect.width, trackH), TrackBg);
                EditorGUI.DrawRect(new Rect(sliderRect.x, trackY, sliderRect.width * norm, trackH), GoldAccent);

                const float thumbW = 6f;
                const float thumbH = 12f;
                float thumbX = Mathf.Clamp(sliderRect.x + sliderRect.width * norm - thumbW * 0.5f, sliderRect.x, sliderRect.xMax - thumbW);
                float thumbY = sliderRect.y + (sliderRect.height - thumbH) * 0.5f;
                Color thumbColor = GUIUtility.hotControl == controlID
                    ? new Color(1f, 0.96f, 0.85f, 1f)
                    : new Color(0.95f, 0.92f, 0.85f, 1f);
                EditorGUI.DrawRect(new Rect(thumbX, thumbY, thumbW, thumbH), thumbColor);
            }

            float shown = GUIUtility.hotControl == controlID ? value : (float)Math.Round(value, 2);
            return Mathf.Clamp(EditorGUI.FloatField(numRect, shown, _valueBoxStyle ?? EditorStyles.numberField), min, max);
        }

        private WindFieldBakeRequest CreateBakeRequest()
        {
            return new WindFieldBakeRequest
            {
                TargetFloor = _targetFloor,
                FlowMaterial = _flowMat,
                Resolution = _resolution,
                SampleHeight = _sampleHeight,
                ProbeRadius = _probeRadius,
                PresetDirection = _presetDirection,
                SnapAlleyToPreset = _snapAlleyToPreset,
                WindAngle = _windAngle,
                UpwindDistance = _upwindDistance,
                CanyonCheckDist = _canyonCheckDist,
                ArrowSpacingMeters = _arrowSpacingMeters,
                SpawnPreviewPlane = _spawnPreviewPlane,
                PreviewHeightOffset = _previewHeightOffset
            };
        }

        private void OnGUI()
        {
            if (_brandTitleStyle == null || _brandSubStyle == null || _sectionHeaderStyle == null || _fieldLabelStyle == null)
                EnsureStyles();

            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 146f;

            try
            {
                DrawLanguageBar();

                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                DrawBrandHeader();
                EditorGUILayout.Space(8);

                DrawCompassCard();
                EditorGUILayout.Space(8);

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(T("PRESET WIND", "風向プリセット", "预设风向与风量"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                    EditorGUILayout.Space(4);

                    WindPresetDirection nextPreset = (WindPresetDirection)EditorGUILayout.EnumPopup(
                        T("Direction Preset", "風向プリセット", "风向预设"), _presetDirection);
                    if (nextPreset != _presetDirection)
                    {
                        _presetDirection = nextPreset;
                        if (_presetDirection != WindPresetDirection.CustomAngle)
                            _windAngle = WindFieldBakeService.ResolvePresetAngleDeg(_presetDirection, _windAngle);
                    }

                    _snapAlleyToPreset = EditorGUILayout.ToggleLeft(
                        T("Snap Alley to 45°", "路地を45°に吸着", "巷道吸附到 45° 预设"),
                        _snapAlleyToPreset, _fieldLabelStyle ?? EditorStyles.label);

                    if (_presetDirection == WindPresetDirection.CustomAngle)
                        _windAngle = DrawGoldSlider(T("Custom Angle (+X=0°)", "任意角度 (+X=0°)", "自定义角度 (+X=0°)"), _windAngle, 0f, 360f);
                    else
                        _windAngle = WindFieldBakeService.ResolvePresetAngleDeg(_presetDirection, _windAngle);

                    EditorGUILayout.Space(4);

                    float nextSpeed = DrawGoldSlider(
                        T("Global Wind Scale", "全体風量スケール", "全局风量倍率"),
                        _globalWindSpeed, 0f, 4f);
                    if (!Mathf.Approximately(nextSpeed, _globalWindSpeed))
                        PushGlobalWindSpeed(nextSpeed);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(T("1x Breeze", "1x 微風", "1x 微风"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(20)))
                            PushGlobalWindSpeed(1.0f);
                        if (GUILayout.Button(T("2x Force 5", "2x 風力5", "2x 5级风"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(20)))
                            PushGlobalWindSpeed(2.0f);
                        if (GUILayout.Button(T("3.5x Gale", "3.5x 強風", "3.5x 狂风"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(20)))
                            PushGlobalWindSpeed(3.5f);
                    }
                }

                EditorGUILayout.Space(8);

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(T("BAKE & PREVIEW", "ベイクとプレビュー", "烘焙与预览"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                    EditorGUILayout.Space(4);

                    _targetFloor = (Renderer)EditorGUILayout.ObjectField(
                        new GUIContent(T("Target Floor", "対象地面", "目标地面"), T("Floor renderer", "床 Renderer", "拖入目标地面 Renderer")),
                        _targetFloor, typeof(Renderer), true);

                    _flowMat = (Material)EditorGUILayout.ObjectField(
                        new GUIContent(T("Flow Material", "流向材質", "流向材质 (可选)"), T("Optional", "任意", "留空自动使用 WindFlow Shader")),
                        _flowMat, typeof(Material), false);

                    _resolution = EditorGUILayout.IntPopup(
                        T("Resolution", "解像度", "贴图分辨率"),
                        _resolution,
                        new[] { "128", "256", "512", "1024" },
                        new[] { 128, 256, 512, 1024 });

                    _sampleHeight = DrawGoldSlider(T("Sample Height (m)", "サンプリング高度", "采样高度 (m)"), _sampleHeight, 0.1f, 3.0f);
                    _probeRadius = DrawGoldSlider(T("Probe Radius (m)", "判定半径 (m)", "探测半径 (m)"), _probeRadius, 0.02f, 0.25f);
                    _upwindDistance = DrawGoldSlider(T("Upwind Dist (m)", "風上距離 (m)", "上游遮挡距离"), _upwindDistance, 2f, 30f);
                    _canyonCheckDist = DrawGoldSlider(T("Canyon Dist (m)", "峡谷距離 (m)", "巷道检测距离"), _canyonCheckDist, 1.5f, 20f);
                    _arrowSpacingMeters = DrawGoldSlider(T("Arrow Spacing (m)", "矢印間隔 (m)", "箭头间距 (m)"), _arrowSpacingMeters, 0.4f, 4.0f);

                    EditorGUILayout.Space(4);
                    _spawnPreviewPlane = EditorGUILayout.ToggleLeft(
                        T("Spawn Preview Plane", "プレビュー平面を生成", "生成风力预览平面"),
                        _spawnPreviewPlane, _fieldLabelStyle ?? EditorStyles.label);
                    if (_spawnPreviewPlane)
                        _previewHeightOffset = DrawGoldSlider(T("Height Offset (m)", "高さオフセット", "离地高度 (m)"), _previewHeightOffset, 0.01f, 0.5f);
                }

                EditorGUILayout.Space(8);

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(T("SYNC GLOBAL WIND", "グローバル風向を取得", "读取当前全局风向"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                        {
                            Vector4 wd = Shader.GetGlobalVector("_UdonAtmo_WindDir");
                            if (new Vector2(wd.x, wd.z).sqrMagnitude > 1e-4f)
                            {
                                _presetDirection = WindPresetDirection.CustomAngle;
                                _windAngle = (Mathf.Atan2(wd.z, wd.x) * Mathf.Rad2Deg + 360f) % 360f;
                            }
                            if (wd.w > 0.001f)
                                _globalWindSpeed = Mathf.Clamp(wd.w, 0f, 4f);
                            Repaint();
                        }

                        if (GUILayout.Button(T("USE SCENE VIEW (+X)", "Scene視点の向き (+X)", "以 Scene 视角朝向 (+X)"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                        {
                            SceneView sv = SceneView.lastActiveSceneView;
                            if (sv != null && sv.camera != null)
                            {
                                Vector3 fwd = sv.camera.transform.forward;
                                fwd.y = 0f;
                                if (fwd.sqrMagnitude > 1e-4f)
                                {
                                    fwd.Normalize();
                                    _presetDirection = WindPresetDirection.CustomAngle;
                                    _windAngle = (Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg + 360f) % 360f;
                                    Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(fwd.x, 0f, fwd.z, _globalWindSpeed));
                                    Repaint();
                                }
                            }
                        }
                    }

                    EditorGUILayout.Space(4);

                    using (new EditorGUI.DisabledScope(_targetFloor == null))
                    {
                        if (GUILayout.Button(T("BAKE PRESET WIND", "プリセット風をベイク", "烘焙预设风向"), _primaryBtnStyle ?? GUI.skin.button, GUILayout.Height(36)))
                        {
                            PushGlobalWindSpeed(_globalWindSpeed);
                            var result = WindFieldBakeService.Bake(CreateBakeRequest());

                            if (result.FlowDirTex != null) EditorGUIUtility.PingObject(result.FlowDirTex);
                            SceneView.RepaintAll();
                            ShowNotification(new GUIContent(T("Wind Flow Baked", "ベイク完了", "风力流向烘焙完成")));
                        }

                        EditorGUILayout.Space(4);

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button(T("BAKE 4-DIR SET", "4方向一括ベイク", "批量烘焙 4 向 (0/90/180/270)"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                            {
                                var setResult = WindFieldBakeService.BakePresetSet(CreateBakeRequest(), 4);
                                if (setResult.FlowDirTextures != null && setResult.FlowDirTextures.Length > 0 && setResult.FlowDirTextures[0] != null)
                                    EditorGUIUtility.PingObject(setResult.FlowDirTextures[0]);
                                ShowNotification(new GUIContent(T("4-Dir Wind Set Baked", "4方向ベイク完了", "4 向风场图集烘焙完成")));
                            }

                            if (GUILayout.Button(T("BAKE 8-DIR SET", "8方向一括ベイク", "批量烘焙 8 向 (每45°)"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(26)))
                            {
                                var setResult = WindFieldBakeService.BakePresetSet(CreateBakeRequest(), 8);
                                if (setResult.FlowDirTextures != null && setResult.FlowDirTextures.Length > 0 && setResult.FlowDirTextures[0] != null)
                                    EditorGUIUtility.PingObject(setResult.FlowDirTextures[0]);
                                ShowNotification(new GUIContent(T("8-Dir Wind Set Baked", "8方向ベイク完了", "8 向风场图集烘焙完成")));
                            }
                        }
                    }

                    EditorGUILayout.Space(4);

                    if (GUILayout.Button(T("CLEAR PREVIEW PLANE", "プレビュー平面を削除", "清理预览平面"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(24)))
                    {
                        WindFieldBakeService.ClearPreviewPlane();
                    }
                }

                if (_targetFloor == null)
                {
                    EditorGUILayout.Space(4);
                    EditorGUILayout.HelpBox(
                        T("Assign the floor Renderer first (walls/blocks need Colliders).",
                          "先に地面の Renderer を指定してください。",
                          "请先拖入地面 MeshRenderer（墙体与障碍物需带 Collider）。"),
                        MessageType.Info);
                }

                EditorGUILayout.EndScrollView();
            }
            finally
            {
                EditorGUIUtility.labelWidth = prevLabelWidth;
            }
        }

        private void DrawLanguageBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                int next = GUILayout.Toolbar((int)_lang, _langLabels, _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Width(172), GUILayout.Height(20));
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

            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("UDONATMOS", titleStyle, GUILayout.Height(30));
            EditorGUILayout.LabelField("NEUNORCHID  ·  PRESET WIND", subStyle, GUILayout.Height(15));
            EditorGUILayout.Space(5);

            Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(lineRect.x + 24f, lineRect.y, lineRect.width - 48f, 1f), accentColor);
        }

        private void DrawCompassCard()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(T("WIND DIRECTION (+X = 0°)", "現在の風向 (+X = 0°)", "当前风向 (+X = 0°)"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                    EditorGUILayout.LabelField($"{_windAngle:F0}°  ·  {_globalWindSpeed:F1}x", _readoutStyle ?? EditorStyles.miniLabel, GUILayout.Width(96));
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _followViewInCompass = EditorGUILayout.ToggleLeft(
                        T("View Compass", "視点コンパス", "视角罗盘"), _followViewInCompass, GUILayout.Width(145));
                    _syncWindToView = EditorGUILayout.ToggleLeft(
                        T("Lock to View", "視点追従", "锁定视角"), _syncWindToView);
                }

                Rect box = GUILayoutUtility.GetRect(1f, 96f, GUILayout.ExpandWidth(true));
                Vector2 center = box.center + new Vector2(0f, 4f);
                const float r = 28f;

                float worldRad = _windAngle * Mathf.Deg2Rad;
                Vector3 worldWind = new Vector3(Mathf.Cos(worldRad), 0f, Mathf.Sin(worldRad)).normalized;

                Vector2 drawDir = new Vector2(worldWind.x, -worldWind.z);
                Vector2 axisX = new Vector2(1f, 0f);
                Vector2 axisZ = new Vector2(0f, -1f);

                if (_followViewInCompass)
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null && sv.camera != null)
                    {
                        Vector3 camFwd = sv.camera.transform.forward;
                        camFwd.y = 0f;
                        if (camFwd.sqrMagnitude > 1e-4f) camFwd.Normalize();
                        else camFwd = Vector3.forward;

                        Vector3 camRight = new Vector3(camFwd.z, 0f, -camFwd.x);
                        drawDir = new Vector2(Vector3.Dot(worldWind, camRight), -Vector3.Dot(worldWind, camFwd)).normalized;
                        axisX = new Vector2(Vector3.Dot(Vector3.right, camRight), -Vector3.Dot(Vector3.right, camFwd));
                        axisZ = new Vector2(Vector3.Dot(Vector3.forward, camRight), -Vector3.Dot(Vector3.forward, camFwd));
                    }
                }

                Handles.BeginGUI();
                Color accent = EditorGUIUtility.isProSkin
                    ? new Color(0.84f, 0.72f, 0.48f, 0.9f)
                    : new Color(0.72f, 0.59f, 0.36f, 0.95f);

                Handles.color = new Color(accent.r, accent.g, accent.b, 0.35f);
                Handles.DrawWireDisc(center, Vector3.forward, r);

                Handles.color = new Color(0.95f, 0.35f, 0.35f, 0.70f);
                Handles.DrawAAPolyLine(1.5f, center - axisX * r, center + axisX * r);

                Handles.color = new Color(0.35f, 0.60f, 0.98f, 0.70f);
                Handles.DrawAAPolyLine(1.5f, center - axisZ * r, center + axisZ * r);

                Vector2 start = center - drawDir * (r * 0.65f);
                Vector2 end = center + drawDir * (r * 0.85f);

                Handles.color = accent;
                Handles.DrawAAPolyLine(3f, start, end);

                Vector2 perp = new Vector2(-drawDir.y, drawDir.x);
                Vector2 headL = end - drawDir * 8f + perp * 5f;
                Vector2 headR = end - drawDir * 8f - perp * 5f;
                Handles.DrawAAConvexPolygon(end, headL, headR);
                Handles.EndGUI();

                Vector2 labelXPos = center + axisX * (r + 12f);
                Vector2 labelZPos = center + axisZ * (r + 12f);
                GUI.Label(new Rect(labelXPos.x - 14f, labelXPos.y - 8f, 28f, 16f), "+X", _axisLabelXStyle ?? EditorStyles.miniBoldLabel);
                GUI.Label(new Rect(labelZPos.x - 14f, labelZPos.y - 8f, 28f, 16f), "+Z", _axisLabelZStyle ?? EditorStyles.miniBoldLabel);
            }
        }
    }
}
#endif