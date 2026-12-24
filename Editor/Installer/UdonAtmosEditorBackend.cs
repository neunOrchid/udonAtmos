#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UdonSharp;
using UdonSharpEditor;
using VRC.Udon;

namespace neunOrchid.udonAtmos.Editor
{
    public class UdonAtmosEditorBackend
    {
        public UdonAtmosTime TimeMod { get; private set; }
        public UdonAtmosWeather WeatherMod { get; private set; }
        public UdonAtmosWind WindMod { get; private set; }

        public bool IsComplete => TimeMod != null && WeatherMod != null && WindMod != null;

        private const string SkyShaderName = "neunOrchid/udonAtmos/Sky";
        private const string RainShaderName = "neunOrchid/udonAtmos/RainStreaks";
        private const string WindHeatmapShaderName = "neunOrchid/udonAtmos/WindHeatmap";
        private const string GeneratedFolder = "Assets/neunOrchid/udonAtmos/Generated";
        private const string RainDomeName = "UdonAtmos_RainDome";
        private const string WindFlowPlaneName = "01_WindFlowPlane";

        public void FindModules()
        {
            TimeMod = Object.FindObjectOfType<UdonAtmosTime>();
            WeatherMod = Object.FindObjectOfType<UdonAtmosWeather>();
            WindMod = Object.FindObjectOfType<UdonAtmosWind>();
        }

        public bool HasRainDome()
        {
            GameObject dome = GameObject.Find(RainDomeName);
            if (dome == null) return false;
            var mr = dome.GetComponent<MeshRenderer>();
            return mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader != null &&
                   mr.sharedMaterial.shader.name == RainShaderName;
        }

        public GameObject CreateOrCompleteRig()
        {
            GameObject go = GameObject.Find("UdonAtmos");
            if (go == null)
            {
                go = new GameObject("UdonAtmos");
                Undo.RegisterCreatedObjectUndo(go, "Create UdonAtmos Rig");
            }

            // 清理以前用普通 AddComponent 留下的空/损坏组件
            CleanupBrokenUdonComponents(go);

            // 使用 UdonSharp 专用方法添加，确保自动绑定 Program Asset 与 backing UdonBehaviour
            if (TimeMod == null) TimeMod = go.AddUdonSharpComponent<UdonAtmosTime>();
            if (WeatherMod == null) WeatherMod = go.AddUdonSharpComponent<UdonAtmosWeather>();
            if (WindMod == null) WindMod = go.AddUdonSharpComponent<UdonAtmosWind>();

            // 自动寻找、创建并双向绑定场景里的主方向光 (TimeMod.sunLight + RenderSettings.sun)
            if (TimeMod != null && TimeMod.sunLight == null)
            {
                Light sun = RenderSettings.sun;
                if (sun == null || sun.type != LightType.Directional)
                {
                    foreach (var light in Object.FindObjectsOfType<Light>())
                    {
                        if (light.type == LightType.Directional)
                        {
                            sun = light;
                            break;
                        }
                    }
                }

                if (sun == null)
                {
                    GameObject sunGO = new GameObject("Directional Light");
                    Undo.RegisterCreatedObjectUndo(sunGO, "Create Directional Light");
                    sun = sunGO.AddComponent<Light>();
                    sun.type = LightType.Directional;
                    sunGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                }

                TimeMod.sunLight = sun;
                EditorUtility.SetDirty(TimeMod);
            }

            if (TimeMod != null && RenderSettings.sun != TimeMod.sunLight)
            {
                RenderSettings.sun = TimeMod.sunLight;
            }

            // 刚 AddUdonSharpComponent 完不立刻调用 CopyProxyToUdon，交给 UdonSharp 自动同步
            if (WeatherMod != null) EditorUtility.SetDirty(WeatherMod);
            if (WindMod != null) EditorUtility.SetDirty(WindMod);

            Selection.activeGameObject = go;
            return go;
        }

        private void CleanupBrokenUdonComponents(GameObject go)
        {
            if (go == null) return;

            // 删除没有关联 Program Source 的空 UdonBehaviour
            var udonBehaviours = go.GetComponents<UdonBehaviour>();
            foreach (var ub in udonBehaviours)
            {
                if (ub != null && ub.programSource == null)
                {
                    Undo.DestroyObjectImmediate(ub);
                }
            }

            // 如果已有 Time/Weather/Wind 但 Program Asset 损坏，先移除以便重建
            var t = go.GetComponent<UdonAtmosTime>();
            if (t != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(t) == null)
            {
                Undo.DestroyObjectImmediate(t);
                TimeMod = null;
            }

            var w = go.GetComponent<UdonAtmosWeather>();
            if (w != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(w) == null)
            {
                Undo.DestroyObjectImmediate(w);
                WeatherMod = null;
            }

            var wind = go.GetComponent<UdonAtmosWind>();
            if (wind != null && UdonSharpEditorUtility.GetUdonSharpProgramAsset(wind) == null)
            {
                Undo.DestroyObjectImmediate(wind);
                WindMod = null;
            }
        }

        public Material CreateAndApplySkyMaterial()
        {
            Shader shader = Shader.Find(SkyShaderName);
            if (shader == null)
            {
                Debug.LogError($"[udonAtmos] 未找到 Shader: {SkyShaderName}，请检查 Sky/Shaders/udonAtmos_Sky.shader 是否编译成功。");
                return null;
            }

            EnsureFolder(GeneratedFolder);
            string matPath = $"{GeneratedFolder}/M_UdonAtmos_Sky.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }

            RenderSettings.skybox = mat;
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(mat);
            return mat;
        }

        public GameObject CreateOrFindRainDome()
        {
            Shader rainShader = Shader.Find(RainShaderName);
            if (rainShader == null)
            {
                Debug.LogWarning($"[udonAtmos] 未找到 Shader: {RainShaderName}，已跳过创建雨幕穹顶。");
                return null;
            }

            EnsureFolder(GeneratedFolder);
            string matPath = $"{GeneratedFolder}/M_UdonAtmos_RainStreaks.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(rainShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != rainShader)
            {
                mat.shader = rainShader;
                EditorUtility.SetDirty(mat);
            }

            GameObject rig = GameObject.Find("UdonAtmos");
            GameObject dome = GameObject.Find(RainDomeName);
            if (dome == null)
            {
                dome = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                dome.name = RainDomeName;
                Undo.RegisterCreatedObjectUndo(dome, "Create UdonAtmos Rain Dome");

                Collider col = dome.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);

                dome.transform.localScale = new Vector3(40f, 20f, 40f);
                dome.transform.position = Vector3.zero;
                if (rig != null) dome.transform.SetParent(rig.transform, false);
            }

            var mr = dome.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(dome);
            return dome;
        }

        public Material CreateAndApplyWindHeatmapMaterial()
        {
            Shader shader = Shader.Find(WindHeatmapShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[udonAtmos] 未找到 Shader: {WindHeatmapShaderName}，已跳过自动套用热力图材质。");
                return null;
            }

            EnsureFolder(GeneratedFolder);
            string matPath = $"{GeneratedFolder}/M_UdonAtmos_WindHeatmap.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }

            GameObject plane = GameObject.Find(WindFlowPlaneName);
            if (plane != null)
            {
                var mr = plane.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Undo.RecordObject(mr, "Apply Wind Heatmap Material");
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    EditorUtility.SetDirty(mr);
                }
            }

            AssetDatabase.SaveAssets();
            return mat;
        }

        public GameObject SaveAsPrefab()
        {
            GameObject go = CreateOrCompleteRig();
            EnsureFolder(GeneratedFolder);
            string prefabPath = $"{GeneratedFolder}/UdonAtmos_Rig.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(go, prefabPath, InteractionMode.UserAction);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(prefab);
            return prefab;
        }

        public void PushPreviewGlobals(float cloudOverride)
        {
            if (TimeMod != null)
            {
                float t = TimeMod.timeOfDay;
                float sunRad = (t - 0.25f) * Mathf.PI * 2f;
                float tiltRad = TimeMod.sunTiltAngle * Mathf.Deg2Rad;
                Vector3 sunDir = new Vector3(
                    Mathf.Cos(sunRad),
                    Mathf.Sin(sunRad) * Mathf.Cos(tiltRad),
                    Mathf.Sin(sunRad) * Mathf.Sin(tiltRad)
                ).normalized;

                float dayFactor = Mathf.Clamp01(sunDir.y * 2.5f + 0.5f);
                Shader.SetGlobalVector("_UdonAtmo_Time", new Vector4(t, (float)EditorApplication.timeSinceStartup, dayFactor, 0f));
                Shader.SetGlobalVector("_UdonAtmo_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, Mathf.Clamp01(sunDir.y + 0.15f)));
                Shader.SetGlobalVector("_UdonAtmo_MoonDir", new Vector4(-sunDir.x, -sunDir.y, -sunDir.z, Mathf.Clamp01(-sunDir.y + 0.15f)));
            }

            if (WeatherMod != null)
            {
                Vector4[] presets =
                {
                    new Vector4(0.00f, 0.00f, 0.10f, 0.0f),
                    new Vector4(0.00f, 0.00f, 0.65f, 0.0f),
                    new Vector4(0.75f, 0.00f, 0.85f, 0.0f),
                    new Vector4(1.00f, 0.00f, 0.95f, 1.0f),
                    new Vector4(0.00f, 0.80f, 0.75f, 0.0f),
                };
                Vector4 w = presets[Mathf.Clamp(WeatherMod.targetWeatherIndex, 0, presets.Length - 1)];
                if (cloudOverride >= 0f) w.z = cloudOverride;
                Shader.SetGlobalVector("_UdonAtmo_WeatherState", w);
            }

            if (WindMod != null)
            {
                float rad = WindMod.windAngle * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)).normalized;
                float spd = WindMod.overrideSpeed ? WindMod.manualWindSpeed : WindMod.targetWindIndex * 0.45f;
                Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(dir.x, 0f, dir.z, spd));
                Shader.SetGlobalVector("_UdonAtmo_WindParams", new Vector4(0.25f, 0.8f, 1f, (float)EditorApplication.timeSinceStartup * (0.5f + spd)));
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif