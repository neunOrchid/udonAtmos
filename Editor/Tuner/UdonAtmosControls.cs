#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public partial class UdonAtmosTuner
    {
        private void DrawAtmosphereControls()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(T("Time & Lighting", "時間・ライティング", "时间与光照"), _sectionHeaderStyle);
                EditorGUILayout.Space(2);
                EditorGUI.BeginChangeCheck();

                _hour = DrawGoldSlider(T("Hour", "時刻", "时间 (Hour)"), _hour, 0f, 24f);
                _sunAzimuth = DrawGoldSlider(T("Sun Azimuth", "太陽方位角", "太阳方位角"), _sunAzimuth, 0f, 360f);

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(T("Weather & Wind", "天候・風", "天气与风力"), _sectionHeaderStyle);
                EditorGUILayout.Space(2);
                _clouds = DrawGoldSlider(T("Clouds", "雲量", "云量"), _clouds, 0f, 1f);
                _rain = DrawGoldSlider(T("Rain", "降水量", "降雨"), _rain, 0f, 1f);
                _wetness = DrawGoldSlider(T("Wetness", "濡れ具合", "地表湿润"), _wetness, 0f, 1f);
                _windAngle = DrawGoldSlider(T("Wind Angle", "風向", "风向角度"), _windAngle, 0f, 360f);
                _windSpeed = DrawGoldSlider(T("Wind Speed", "風速", "风速"), _windSpeed, 0f, 5f);

                EditorGUILayout.Space(2);
                _animateWind = EditorGUILayout.Toggle(T("Animate Clouds", "雲を動かす", "自动飘云"), _animateWind);

                if (EditorGUI.EndChangeCheck())
                {
                    StopDramaPlayback();
                    ApplyGlobals();
                }
            }
        }

        private void DrawCloudMaterialParams()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(T("Cloud Material", "雲マテリアル", "云层材质参数"), _sectionHeaderStyle);
                    if (GUILayout.Button(T("Sync", "同期", "同步材质"), _btnStyle, GUILayout.Width(68), GUILayout.Height(18)))
                    {
                        RefreshSkyMaterial();
                    }
                }
                EditorGUILayout.Space(2);

                if (_skyMat == null)
                {
                    EditorGUILayout.HelpBox(
                        T("No udonAtmos Sky material found.", "udonAtmos Sky マテリアルが見つかりません。", "未找到 udonAtmos Sky 材质球。"),
                        MessageType.Warning);
                    return;
                }

                // 快捷风格切换（写实 / 漫画）
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(T("Realistic", "リアル", "写实"), _btnStyle, GUILayout.Height(22)))
                    {
                        StopDramaPlayback();
                        SetSkyFloat("_CloudToonStyle", 0.0f);
                    }
                    if (GUILayout.Button(T("Anime / Toon", "アニメ・漫画", "漫画感"), _btnStyle, GUILayout.Height(22)))
                    {
                        StopDramaPlayback();
                        SetSkyFloat("_CloudToonStyle", 1.0f);
                    }
                }
                EditorGUILayout.Space(3);

                EditorGUI.BeginChangeCheck();
                float scale   = GetSkyFloat("_CloudScale", 1.6f);
                float soft    = GetSkyFloat("_CloudSoftness", 0.22f);
                float light   = GetSkyFloat("_CloudLightStrength", 0.9f);
                float warp    = GetSkyFloat("_CloudWarp", 1.35f);
                float erosion = GetSkyFloat("_CloudErosion", 0.38f);
                float stretch = GetSkyFloat("_CloudStretch", 0.85f);
                float toon    = GetSkyFloat("_CloudToonStyle", 0.0f);
                float godRay  = GetSkyFloat("_GodRayStrength", 0.0f);
                float godSpread = GetSkyFloat("_GodRaySpread", 0.55f);

                scale   = DrawGoldSlider(T("Scale", "スケール", "云层缩放"), scale, 0.5f, 5.0f);
                soft    = DrawGoldSlider(T("Edge Softness", "輪郭の柔らかさ", "边缘柔和度"), soft, 0.05f, 0.5f);
                light   = DrawGoldSlider(T("Sun Scatter", "太陽散乱", "受光散射强度"), light, 0.0f, 2.0f);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(T("Sculpt & Style", "造形・スタイル", "塑形与风格"), _sectionHeaderStyle);
                warp    = DrawGoldSlider(T("Warp", "うねり・扭曲", "翻卷扭曲"), warp, 0.0f, 2.5f);
                erosion = DrawGoldSlider(T("Erosion", "輪郭侵食", "边缘侵蚀"), erosion, 0.0f, 0.8f);
                stretch = DrawGoldSlider(T("Stretch", "横伸び", "横向拉伸"), stretch, 0.4f, 1.8f);
                toon    = DrawGoldSlider(T("Toon Style", "漫画感", "漫画感"), toon, 0.0f, 1.0f);

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(T("God Rays (Tyndall)", "ゴッドレイ (薄明光線)", "丁达尔光 (圣光)"), _sectionHeaderStyle);
                godRay    = DrawGoldSlider(T("Intensity", "強さ", "光柱强度"), godRay, 0.0f, 2.0f);
                godSpread = DrawGoldSlider(T("Spread", "広がり", "放射范围"), godSpread, 0.1f, 1.0f);

                if (EditorGUI.EndChangeCheck())
                {
                    StopDramaPlayback();
                    Undo.RecordObject(_skyMat, "Adjust Sky Cloud Params");
                    ApplyCloudMaterial(scale, soft, light);
                    SetSkyFloatNoUndo("_CloudWarp", warp);
                    SetSkyFloatNoUndo("_CloudErosion", erosion);
                    SetSkyFloatNoUndo("_CloudStretch", stretch);
                    SetSkyFloatNoUndo("_CloudToonStyle", toon);
                    SetSkyFloatNoUndo("_GodRayStrength", godRay);
                    SetSkyFloatNoUndo("_GodRaySpread", godSpread);
                    EditorUtility.SetDirty(_skyMat);
                    SceneView.RepaintAll();
                }
            }
        }

        private float GetSkyFloat(string prop, float fallback)
        {
            if (_skyMat != null && _skyMat.HasProperty(prop))
                return _skyMat.GetFloat(prop);
            return fallback;
        }

        private void SetSkyFloat(string prop, float value)
        {
            if (_skyMat == null || !_skyMat.HasProperty(prop)) return;
            Undo.RecordObject(_skyMat, "Adjust Sky Param");
            _skyMat.SetFloat(prop, value);
            EditorUtility.SetDirty(_skyMat);
            SceneView.RepaintAll();
        }

        private void SetSkyFloatNoUndo(string prop, float value)
        {
            if (_skyMat != null && _skyMat.HasProperty(prop))
                _skyMat.SetFloat(prop, value);
        }
    }
}
#endif