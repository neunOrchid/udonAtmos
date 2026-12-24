#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public class UdonAtmosGrassBuilder : EditorWindow
    {
        private enum Lang { EN = 0, JA = 1, ZH = 2 }

        private const string LangPrefKey = "neunOrchid.udonAtmos.Lang";

        private Lang _lang = Lang.EN;
        private readonly string[] _langLabels = { "EN", "日本語", "中文" };

        private Font _fontEN, _fontJA, _fontZH;
        private GUIStyle _brandTitleStyle, _brandSubStyle, _sectionHeaderStyle;
        private GUIStyle _primaryBtnStyle, _secondaryBtnStyle, _fieldLabelStyle, _valueBoxStyle, _readoutStyle;

        private Renderer _targetSurface;
        private bool _useCustomRegion = false;
        private Vector2 _customCenterXZ = Vector2.zero;
        private Vector2 _customSizeXZ = new Vector2(12f, 12f);
        private float _edgePadding = 0.25f;

        private GrassBladeSegments _segments = GrassBladeSegments.TwoSeg_3Tri;
        private float _clumpDensity = 120f; // 单位密度无上限：滑条 0.5~500，数字框可填任意正数（如上万）
        private int _bladesPerClump = 3;
        private float _bladeHeightMin = 0.26f;
        private float _bladeHeightMax = 0.48f;
        private float _bladeWidth = 0.065f;
        private float _clumpRadius = 0.14f;
        private int _randomSeed = 1337;

        private bool _skipObstacles = true;
        private float _obstacleClearance = 0.18f;
        private float _obstacleCheckHeight = 0.35f;
        private bool _castShadows = false;
        private Material _customMaterial;

        private GrassWindLinkState _windState = new GrassWindLinkState();
        private Vector2 _scroll;

        private Color GoldAccent => EditorGUIUtility.isProSkin
            ? new Color(0.84f, 0.72f, 0.48f, 1f)
            : new Color(0.70f, 0.56f, 0.32f, 1f);

        private Color TrackBg => EditorGUIUtility.isProSkin
            ? new Color(0.11f, 0.11f, 0.12f, 1f)
            : new Color(0.78f, 0.78f, 0.80f, 1f);

        [MenuItem("neunOrchid/udonAtmos Grass Builder", priority = 3)]
        public static void Open()
        {
            var win = GetWindow<UdonAtmosGrassBuilder>("Grass Builder");
            win.minSize = new Vector2(390, 620);
        }

        private void OnEnable()
        {
            _lang = (Lang)EditorPrefs.GetInt(LangPrefKey, (int)Lang.EN);
            LoadBrandFonts();
            InvalidateStyles();
            _windState = GrassFieldBuildService.RefreshWindMeta(ref _targetSurface, true);
        }

        private void LoadBrandFonts()
        {
            _fontEN = LoadFont("Cinzel-VariableFont_wght", "Cinzel");
            _fontJA = LoadFont("ShipporiMincho-Regular", "ShipporiMincho");
            _fontZH = LoadFont("SourceHanSerifCN-Regular-1", "SourceHanSerifCN");
        }

        private Font LoadFont(string exact, string keyword)
        {
            const string dir = "Assets/neunOrchid/udonAtmos/Branding";
            if (!AssetDatabase.IsValidFolder(dir)) return null;
            Font fallback = null;
            foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileName, exact, StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Font>(path);
                if (fallback == null && fileName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    fallback = AssetDatabase.LoadAssetAtPath<Font>(path);
            }
            return fallback;
        }

        private Font GetFont()
        {
            Font fallback = (EditorStyles.label != null && EditorStyles.label.font != null)
                ? EditorStyles.label.font
                : Font.CreateDynamicFontFromOSFont("Arial", 12);
            switch (_lang)
            {
                case Lang.JA: return _fontJA ?? _fontZH ?? _fontEN ?? fallback;
                case Lang.ZH: return _fontZH ?? _fontJA ?? _fontEN ?? fallback;
                default: return _fontEN ?? _fontZH ?? _fontJA ?? fallback;
            }
        }

        private void InvalidateStyles()
        {
            _brandTitleStyle = _brandSubStyle = _sectionHeaderStyle = null;
            _primaryBtnStyle = _secondaryBtnStyle = _fieldLabelStyle = _valueBoxStyle = _readoutStyle = null;
        }

        private void EnsureStyles()
        {
            Font font = GetFont();
            GUIStyle baseLabel = EditorStyles.label ?? GUI.skin.label;
            GUIStyle baseBold = EditorStyles.boldLabel ?? baseLabel;
            GUIStyle baseMini = EditorStyles.miniLabel ?? baseLabel;
            GUIStyle baseNum = EditorStyles.numberField ?? GUI.skin.textField;
            GUIStyle baseBtn = GUI.skin.button ?? baseLabel;
            Color titleColor = EditorGUIUtility.isProSkin ? new Color(0.95f, 0.93f, 0.88f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f);

            _brandTitleStyle = new GUIStyle(baseLabel) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 24 };
            _brandTitleStyle.normal.textColor = titleColor;
            _brandSubStyle = new GUIStyle(baseLabel) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 10 };
            _brandSubStyle.normal.textColor = GoldAccent;
            _sectionHeaderStyle = new GUIStyle(baseBold) { font = font, fontSize = 12 };
            _sectionHeaderStyle.normal.textColor = titleColor;
            _primaryBtnStyle = new GUIStyle(baseBtn) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 13, fontStyle = FontStyle.Bold };
            _secondaryBtnStyle = new GUIStyle(baseBtn) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 12 };
            _fieldLabelStyle = new GUIStyle(baseLabel) { alignment = TextAnchor.MiddleLeft, font = font, fontSize = 11 };
            _fieldLabelStyle.normal.textColor = titleColor;
            _valueBoxStyle = new GUIStyle(baseNum) { alignment = TextAnchor.MiddleRight, font = font, fontSize = 11 };
            _readoutStyle = new GUIStyle(baseMini) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 11 };
            _readoutStyle.normal.textColor = GoldAccent;
        }

        private string T(string en, string ja, string zh) => _lang == Lang.JA ? ja : (_lang == Lang.ZH ? zh : en);

        private float DrawGoldSlider(string label, float value, float min, float max, bool clampMax = true)
        {
            Rect row = EditorGUILayout.GetControlRect(false, 20f);
            const float labelW = 142f, numW = 54f, gap = 8f;
            Rect lRect = new Rect(row.x, row.y, labelW, row.height);
            Rect sRect = new Rect(row.x + labelW + gap, row.y, Mathf.Max(40f, row.width - labelW - numW - gap * 2f), row.height);
            Rect nRect = new Rect(row.xMax - numW, row.y + 1f, numW, row.height - 2f);

            GUI.Label(lRect, label, _fieldLabelStyle ?? EditorStyles.label);

            int id = GUIUtility.GetControlID(FocusType.Passive, sRect);
            Event e = Event.current;
            if ((e.type == EventType.MouseDown && sRect.Contains(e.mousePosition) && e.button == 0) ||
                (e.type == EventType.MouseDrag && GUIUtility.hotControl == id))
            {
                if (e.type == EventType.MouseDown) GUIUtility.hotControl = id;
                value = Mathf.Lerp(min, max, Mathf.InverseLerp(sRect.x, sRect.xMax, e.mousePosition.x));
                GUI.changed = true;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }

            if (e.type == EventType.Repaint)
            {
                float norm = Mathf.Clamp01(Mathf.InverseLerp(min, max, value));
                float ty = sRect.y + (sRect.height - 4f) * 0.5f;
                EditorGUI.DrawRect(new Rect(sRect.x, ty, sRect.width, 4f), TrackBg);
                EditorGUI.DrawRect(new Rect(sRect.x, ty, sRect.width * norm, 4f), GoldAccent);
                float tx = Mathf.Clamp(sRect.x + sRect.width * norm - 3f, sRect.x, sRect.xMax - 6f);
                EditorGUI.DrawRect(new Rect(tx, sRect.y + (sRect.height - 12f) * 0.5f, 6f, 12f), new Color(0.95f, 0.92f, 0.85f, 1f));
            }

            float shown = GUIUtility.hotControl == id ? value : (float)Math.Round(value, 3);
            float entered = EditorGUI.FloatField(nRect, shown, _valueBoxStyle ?? EditorStyles.numberField);
            return clampMax ? Mathf.Clamp(entered, min, max) : Mathf.Max(min, entered);
        }

        private int DrawGoldIntSlider(string label, int value, int min, int max)
        {
            return Mathf.RoundToInt(DrawGoldSlider(label, value, min, max, true));
        }

        private void OnGUI()
        {
            if (_brandTitleStyle == null || _fieldLabelStyle == null) EnsureStyles();

            float prevLabelW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 146f;

            bool doRefresh = false;
            bool doGenerate = false;
            bool doClear = false;

            try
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

                using (var scrollScope = new EditorGUILayout.ScrollViewScope(_scroll))
                {
                    _scroll = scrollScope.scrollPosition;

                    EditorGUILayout.Space(4);
                    EditorGUILayout.LabelField("UDONATMOS", _brandTitleStyle ?? EditorStyles.boldLabel, GUILayout.Height(30));
                    EditorGUILayout.LabelField("NEUNORCHID  ·  LOW-POLY GRASS", _brandSubStyle ?? EditorStyles.miniLabel, GUILayout.Height(15));
                    EditorGUILayout.Space(5);
                    Rect lineRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(new Rect(lineRect.x + 24f, lineRect.y, lineRect.width - 48f, 1f), new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.85f));
                    EditorGUILayout.Space(8);

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(T("WIND LINK", "風場リンク", "风场联动"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                            if (GUILayout.Button(T("REFRESH", "再読込", "同步风场"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Width(84), GUILayout.Height(20)))
                            {
                                doRefresh = true;
                            }
                        }

                        if (_windState.HasMeta && _windState.FlowDirTex != null)
                        {
                            EditorGUILayout.HelpBox(
                                T($"Linked (Meta): {_windState.WindMeta.floorName} ({_windState.WindMeta.boundsSize.x:F1}×{_windState.WindMeta.boundsSize.z:F1}m, {_windState.WindMeta.windAngleDeg:F0}°)",
                                  $"連携中 (Meta): {_windState.WindMeta.floorName} ({_windState.WindMeta.boundsSize.x:F1}×{_windState.WindMeta.boundsSize.z:F1}m, {_windState.WindMeta.windAngleDeg:F0}°)",
                                  $"已联动 (Meta): {_windState.WindMeta.floorName}（{_windState.WindMeta.boundsSize.x:F1}×{_windState.WindMeta.boundsSize.z:F1}m，{_windState.WindMeta.windAngleDeg:F0}°）"),
                                MessageType.None);
                        }
                        else if (_windState.HasPreviewBounds && _windState.FlowDirTex != null)
                        {
                            EditorGUILayout.HelpBox(
                                T($"Linked (Preview Plane): {_windState.PreviewBounds.size.x:F1}×{_windState.PreviewBounds.size.z:F1}m",
                                  $"連携中 (Preview): {_windState.PreviewBounds.size.x:F1}×{_windState.PreviewBounds.size.z:F1}m",
                                  $"已从预览平面读取范围：{_windState.PreviewBounds.size.x:F1}×{_windState.PreviewBounds.size.z:F1}m"),
                                MessageType.None);
                        }
                        else
                        {
                            EditorGUILayout.HelpBox(
                                T("No baked flow map found. Bake wind first (grass will stay upright instead of using global wind).",
                                  "ベイク済み風場が見つかりません。先に風場をベイクしてください。",
                                  "未找到有效的烘焙风场图；草地不会回退全局风，请先烘焙一次风场。"),
                                MessageType.Warning);
                        }
                    }

                    EditorGUILayout.Space(6);

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(T("PLACEMENT (SINGLETON)", "配置範囲（単一）", "铺设范围（全局唯一一片）"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                        EditorGUILayout.Space(3);

                        _targetSurface = (Renderer)EditorGUILayout.ObjectField(
                            T("Target Floor", "対象地面", "目标地面"), _targetSurface, typeof(Renderer), true);

                        _useCustomRegion = EditorGUILayout.ToggleLeft(
                            T("Custom Sub-Region (XZ)", "部分領域を指定", "自定义局部区域 (XZ)"), _useCustomRegion, _fieldLabelStyle ?? EditorStyles.label);

                        if (_useCustomRegion)
                        {
                            _customCenterXZ = EditorGUILayout.Vector2Field(T("Center XZ", "中心 XZ", "区域中心 XZ"), _customCenterXZ);
                            _customSizeXZ = EditorGUILayout.Vector2Field(T("Size XZ (m)", "サイズ XZ (m)", "区域尺寸 XZ (m)"), _customSizeXZ);
                            _customSizeXZ.x = Mathf.Max(0.5f, _customSizeXZ.x);
                            _customSizeXZ.y = Mathf.Max(0.5f, _customSizeXZ.y);
                        }
                        else
                        {
                            _edgePadding = DrawGoldSlider(T("Edge Padding (m)", "余白 (m)", "边缘内缩 (m)"), _edgePadding, 0f, 5f);
                        }

                        _skipObstacles = EditorGUILayout.ToggleLeft(
                            T("Skip Obstacles / Walls", "壁・障害物を避ける", "自动避开建筑与墙体"), _skipObstacles, _fieldLabelStyle ?? EditorStyles.label);
                        if (_skipObstacles)
                        {
                            _obstacleClearance = DrawGoldSlider(T("Wall Clearance (m)", "壁との距離 (m)", "避障半径 (m)"), _obstacleClearance, 0.04f, 0.8f);
                            _obstacleCheckHeight = DrawGoldSlider(T("Check Height (m)", "判定高さ (m)", "检测高度 (m)"), _obstacleCheckHeight, 0.1f, 1.5f);
                        }
                    }

                    EditorGUILayout.Space(6);

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(T("LOW-POLY MESH", "ローポリ形状", "低模草叶（密度不设上限）"), _sectionHeaderStyle ?? EditorStyles.boldLabel);
                        EditorGUILayout.Space(3);

                        _segments = (GrassBladeSegments)EditorGUILayout.EnumPopup(T("Blade Geometry", "草の分割数", "单叶面数"), _segments);
                        _clumpDensity = DrawGoldSlider(T("Clumps / m² (No Cap)", "密度 (株/m² 上限なし)", "簇密度 (/m² 不设上限)"), _clumpDensity, 0.5f, 500f, false);
                        _bladesPerClump = DrawGoldIntSlider(T("Blades / Clump", "1株の本数", "每簇叶片数"), _bladesPerClump, 1, 5);
                        _bladeHeightMin = DrawGoldSlider(T("Height Min (m)", "最小高さ (m)", "最小高度 (m)"), _bladeHeightMin, 0.08f, 1.2f);
                        _bladeHeightMax = DrawGoldSlider(T("Height Max (m)", "最大高さ (m)", "最大高度 (m)"), _bladeHeightMax, 0.12f, 1.6f);
                        if (_bladeHeightMax < _bladeHeightMin) _bladeHeightMax = _bladeHeightMin;
                        _bladeWidth = DrawGoldSlider(T("Blade Width (m)", "葉幅 (m)", "叶片宽度 (m)"), _bladeWidth, 0.02f, 0.22f);
                        _clumpRadius = DrawGoldSlider(T("Clump Spread (m)", "株の広がり (m)", "簇内散布半径"), _clumpRadius, 0.0f, 0.45f);
                        _randomSeed = EditorGUILayout.IntField(T("Random Seed", "ランダムシード", "随机种子"), _randomSeed);

                        _castShadows = EditorGUILayout.ToggleLeft(
                            T("Cast Shadows (Costly)", "影を落とす", "投射阴影（较耗性能）"), _castShadows, _fieldLabelStyle ?? EditorStyles.label);
                        _customMaterial = (Material)EditorGUILayout.ObjectField(
                            T("Custom Material", "カスタム材質", "自定义材质 (可选)"), _customMaterial, typeof(Material), false);
                    }

                    EditorGUILayout.Space(6);

                    Vector2 estSize = GrassFieldBuildService.GetEffectiveRegionSize(_useCustomRegion, _customSizeXZ, _targetSurface, _edgePadding);
                    long estClumps = Math.Max(1L, (long)Math.Round((double)estSize.x * estSize.y * _clumpDensity));
                    int trisPerBlade = _segments == GrassBladeSegments.OneSeg_1Tri ? 1 : 3;
                    long estTris = estClumps * _bladesPerClump * trisPerBlade;
                    EditorGUILayout.LabelField(
                        T($"Estimate: ~{estClumps:N0} clumps  ·  ~{estTris:N0} tris  (1 Draw Call)",
                          $"概算: 約 {estClumps:N0} 株  ·  約 {estTris:N0} tris  (1 Draw Call)",
                          $"预估：约 {estClumps:N0} 簇  ·  约 {estTris:N0} 三角面（1 Draw Call）"),
                        _readoutStyle ?? EditorStyles.miniLabel);

                    EditorGUILayout.Space(6);

                    using (new EditorGUI.DisabledScope(_targetSurface == null && !_useCustomRegion))
                    {
                        if (GUILayout.Button(T("GENERATE SINGLE GRASS FIELD", "単一の草メッシュを生成", "生成/替换唯一草地"), _primaryBtnStyle ?? GUI.skin.button, GUILayout.Height(36)))
                        {
                            doGenerate = true;
                        }
                    }

                    EditorGUILayout.Space(4);
                    if (GUILayout.Button(T("CLEAR ALL GRASS FIELDS", "すべての草を削除", "清空场景草地"), _secondaryBtnStyle ?? GUI.skin.button, GUILayout.Height(24)))
                    {
                        doClear = true;
                    }
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = prevLabelW;
            }

            if (doRefresh)
            {
                _windState = GrassFieldBuildService.RefreshWindMeta(ref _targetSurface, true);
                GrassFieldBuildService.SyncMaterialWindOnly(_windState, _targetSurface);
            }
            if (doGenerate)
            {
                HandleGenerate();
            }
            if (doClear)
            {
                GrassFieldBuildService.ClearAllGrassObjects();
            }
        }

        private void HandleGenerate()
        {
            Vector2 sizeXZ = GrassFieldBuildService.GetEffectiveRegionSize(_useCustomRegion, _customSizeXZ, _targetSurface, _edgePadding);
            double targetClumpsD = Math.Max(1.0, Math.Round((double)sizeXZ.x * sizeXZ.y * _clumpDensity));
            int vertsPerBlade = _segments == GrassBladeSegments.OneSeg_1Tri ? 3 : 5;

            if (targetClumpsD > GrassFieldBuildService.WarnClumpThreshold)
            {
                int trisPerBlade = _segments == GrassBladeSegments.OneSeg_1Tri ? 1 : 3;
                double estTris = targetClumpsD * _bladesPerClump * trisPerBlade;
                double estVerts = targetClumpsD * _bladesPerClump * vertsPerBlade;
                bool proceed = EditorUtility.DisplayDialog(
                    T("Large Grass Mesh", "大規模草メッシュ", "超大规模草地确认"),
                    T($"This will generate ~{targetClumpsD:N0} clumps (~{estVerts:N0} verts, ~{estTris:N0} tris). Continue?",
                      $"約 {targetClumpsD:N0} 株（約 {estVerts:N0} verts, 約 {estTris:N0} tris）を生成します。続行しますか？",
                      $"本次将按单位密度生成约 {targetClumpsD:N0} 簇（约 {estVerts:N0} 顶点 / {estTris:N0} 三角面），可能会短暂卡顿。确认继续吗？"),
                    T("Generate", "生成", "继续生成"),
                    T("Cancel", "キャンセル", "取消"));
                if (!proceed) return;
            }

            var req = new GrassFieldBuildRequest
            {
                TargetSurface = _targetSurface,
                UseCustomRegion = _useCustomRegion,
                CustomCenterXZ = _customCenterXZ,
                CustomSizeXZ = _customSizeXZ,
                EdgePadding = _edgePadding,
                Segments = _segments,
                ClumpDensity = _clumpDensity,
                BladesPerClump = _bladesPerClump,
                BladeHeightMin = _bladeHeightMin,
                BladeHeightMax = _bladeHeightMax,
                BladeWidth = _bladeWidth,
                ClumpRadius = _clumpRadius,
                RandomSeed = _randomSeed,
                SkipObstacles = _skipObstacles,
                ObstacleClearance = _obstacleClearance,
                ObstacleCheckHeight = _obstacleCheckHeight,
                CastShadows = _castShadows,
                CustomMaterial = _customMaterial
            };

            GrassFieldBuildResult result = GrassFieldBuildService.GenerateGrassField(
                req,
                out _windState,
                (msg, progress) => EditorUtility.DisplayProgressBar("UdonAtmos Grass Builder", msg, progress));

            if (result.PlacedClumps == 0 || result.GrassObject == null)
            {
                EditorUtility.DisplayDialog(
                    "Grass Builder",
                    T("No valid grass spots found. Check Target Floor and Obstacle Clearance.",
                      "配置可能な位置がありません。",
                      "没有找到可种草的位置，请检查目标地面和避障半径。"),
                    "OK");
                return;
            }

            ShowNotification(new GUIContent(T(
                $"Generated {result.PlacedClumps:N0} clumps ({result.TriangleCount:N0} tris)",
                $"{result.PlacedClumps:N0} 株生成完了",
                $"已生成 {result.PlacedClumps:N0} 簇（{result.TriangleCount:N0} 面）")));
        }
    }
}
#endif