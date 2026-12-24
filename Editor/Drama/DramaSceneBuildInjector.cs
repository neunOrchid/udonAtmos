#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using neunOrchid.udonAtmos.Runtime;

namespace neunOrchid.udonAtmos.Editor
{
    public sealed class DramaSceneBuildInjector : IProcessSceneWithReport
    {
        public const string DramaJsonPath = "Assets/neunOrchid/udonAtmos/Generated/UdonAtmos_Drama.json";
        public const string RunnerObjectName = "UdonAtmos_DramaRunner";

        public int callbackOrder => -50;

        [Serializable]
        private sealed class KeyDto
        {
            public string name;
            public float hour;
            public float sunAzimuth;
            public float clouds;
            public float rain;
            public float wetness;
            public float windAngle;
            public float windSpeed;
            public float cloudScale;
            public float cloudSoftness;
            public float cloudLightStrength;
        }

        [Serializable]
        private sealed class DayDto
        {
            public string name;
            public float durationSeconds = 120f;
            public List<KeyDto> keys = new List<KeyDto>();
        }

        [Serializable]
        private sealed class DramaDto
        {
            public bool loop = true;
            public List<DayDto> days = new List<DayDto>();
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;

            // 仅在包含 VRCSceneDescriptor 的世界场景中自动注入，避免污染普通子场景
            if (!HasVrcSceneDescriptor(scene)) return;

            InjectDramaIntoScene(scene, createIfMissing: true, saveDirty: false);
        }

        public static bool InjectDramaIntoScene(Scene scene, bool createIfMissing = true, bool saveDirty = true)
        {
            if (!File.Exists(DramaJsonPath))
            {
                Debug.LogWarning($"[udonAtmos] Drama JSON not found at '{DramaJsonPath}', skip scene injection.");
                return false;
            }

            DramaDto dto;
            try
            {
                dto = JsonUtility.FromJson<DramaDto>(File.ReadAllText(DramaJsonPath));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[udonAtmos] Failed to parse Drama JSON: {ex.Message}");
                return false;
            }

            if (dto == null || dto.days == null || dto.days.Count == 0)
            {
                Debug.LogWarning("[udonAtmos] Drama JSON has no days to inject.");
                return false;
            }

            UdonAtmosDramaRunner runner = FindRunnerInScene(scene);
            if (runner == null)
            {
                if (!createIfMissing) return false;
                var go = new GameObject(RunnerObjectName);
                SceneManager.MoveGameObjectToScene(go, scene);
                runner = go.AddComponent<UdonAtmosDramaRunner>();
            }

            var dayDurations = new float[dto.days.Count];
            var ghList = new List<float>();
            var sunList = new List<float>();
            var cloudsList = new List<float>();
            var rainList = new List<float>();
            var wetList = new List<float>();
            var windAngleList = new List<float>();
            var windSpeedList = new List<float>();
            var cloudScaleList = new List<float>();
            var cloudSoftList = new List<float>();
            var cloudLightList = new List<float>();

            for (int d = 0; d < dto.days.Count; d++)
            {
                DayDto day = dto.days[d];
                dayDurations[d] = Mathf.Max(1f, day.durationSeconds);
                if (day.keys == null) continue;

                for (int i = 0; i < day.keys.Count; i++)
                {
                    KeyDto k = day.keys[i];
                    ghList.Add(d * 24f + Mathf.Clamp(k.hour, 0f, 24f));
                    sunList.Add(k.sunAzimuth);
                    cloudsList.Add(k.clouds);
                    rainList.Add(k.rain);
                    wetList.Add(k.wetness);
                    windAngleList.Add(k.windAngle);
                    windSpeedList.Add(k.windSpeed);
                    cloudScaleList.Add(k.cloudScale);
                    cloudSoftList.Add(k.cloudSoftness);
                    cloudLightList.Add(k.cloudLightStrength);
                }
            }

            SerializedObject so = new SerializedObject(runner);
            so.FindProperty("loop").boolValue = dto.loop;
            WriteFloatArray(so.FindProperty("dayDurations"), dayDurations);
            WriteFloatArray(so.FindProperty("keyGlobalHours"), ghList.ToArray());
            WriteFloatArray(so.FindProperty("keySunAzimuth"), sunList.ToArray());
            WriteFloatArray(so.FindProperty("keyClouds"), cloudsList.ToArray());
            WriteFloatArray(so.FindProperty("keyRain"), rainList.ToArray());
            WriteFloatArray(so.FindProperty("keyWetness"), wetList.ToArray());
            WriteFloatArray(so.FindProperty("keyWindAngle"), windAngleList.ToArray());
            WriteFloatArray(so.FindProperty("keyWindSpeed"), windSpeedList.ToArray());
            WriteFloatArray(so.FindProperty("keyCloudScale"), cloudScaleList.ToArray());
            WriteFloatArray(so.FindProperty("keyCloudSoftness"), cloudSoftList.ToArray());
            WriteFloatArray(so.FindProperty("keyCloudLightStrength"), cloudLightList.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(runner);
            EditorUtility.SetDirty(runner.gameObject);

            if (saveDirty && !EditorApplication.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[udonAtmos] Injected {ghList.Count} drama keys across {dto.days.Count} day(s) into scene '{scene.name}'.");
            return true;
        }

        private static void WriteFloatArray(SerializedProperty prop, float[] values)
        {
            if (prop == null) return;
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).floatValue = values[i];
        }

        private static UdonAtmosDramaRunner FindRunnerInScene(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                UdonAtmosDramaRunner found = roots[i].GetComponentInChildren<UdonAtmosDramaRunner>(true);
                if (found != null) return found;
            }
            return null;
        }

        private static bool HasVrcSceneDescriptor(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Component[] comps = roots[i].GetComponentsInChildren<Component>(true);
                for (int c = 0; c < comps.Length; c++)
                {
                    Component comp = comps[c];
                    if (comp == null) continue;
                    string typeName = comp.GetType().Name;
                    if (typeName == "VRCSceneDescriptor" || typeName == "PipelineManager")
                        return true;
                }
            }
            return false;
        }
    }
}
#endif