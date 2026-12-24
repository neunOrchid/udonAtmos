#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public enum WindPresetDirection
    {
        East_0 = 0,
        NorthEast_45 = 1,
        North_90 = 2,
        NorthWest_135 = 3,
        West_180 = 4,
        SouthWest_225 = 5,
        South_270 = 6,
        SouthEast_315 = 7,
        CustomAngle = 8
    }

    [Serializable]
    public struct WindFieldMeta
    {
        public string floorName;
        public Vector3 boundsCenter;
        public Vector3 boundsSize;
        public float sampleHeight;
        public WindPresetDirection presetDirection;
        public float windAngleDeg;
        public bool snapAlleyToPreset;
        public float arrowSpacingMeters;
        public int resolution;
        public string flowDirPng;
    }

    public sealed class WindFieldBakeRequest
    {
        public Renderer TargetFloor;
        public Material FlowMaterial;
        public int Resolution = 512;
        public float SampleHeight = 0.8f;
        public float ProbeRadius = 0.06f;

        public WindPresetDirection PresetDirection = WindPresetDirection.NorthEast_45;
        public bool SnapAlleyToPreset = true;
        public float WindAngle = 45f;

        public float UpwindDistance = 12f;
        public float CanyonCheckDist = 6f;
        public float ArrowSpacingMeters = 1.2f;

        public float MinWakeStrength = 0.16f;
        public float WakeDecayFactor = 0.14f;

        public bool SpawnPreviewPlane = true;
        public float PreviewHeightOffset = 0.05f;
    }

    public sealed class WindFieldBakeResult
    {
        public Texture2D FlowDirTex;
        public string MetaPath;
    }

    public sealed class WindFieldPresetSetResult
    {
        public Texture2D[] FlowDirTextures;
        public float[] AnglesDeg;
        public Vector2[] BaseDirs;
    }

    [InitializeOnLoad]
    public static class WindFieldBakeService
    {
        public const string OutputFolder = "Assets/neunOrchid/udonAtmos/Generated";
        public const string PreviewMatFolder = "Assets/neunOrchid/udonAtmos/Generated/Materials";
        public const string FlowDirFileName = "T_UdonAtmos_WindFlowDir.png";
        public const string MetaFileName = "WindField_Meta.json";
        public const string PreviewRootName = "UdonAtmos_WindPreview";
        public const string PreviewPlaneName = "01_WindFlowPlane";
        public const string FlowShaderName = "neunOrchid/udonAtmos/WindHeatmap";
        public const string GrassShaderName = "neunOrchid/udonAtmos/LowPolyGrass";

        static WindFieldBakeService()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.delayCall += OnDelayedInit;
        }

        private static void OnDelayedInit()
        {
            if (!Application.isPlaying)
                Shader.SetGlobalVector("_UdonAtmo_WindParams", Vector4.zero);
            PushSavedWindGlobals();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                Shader.SetGlobalVector("_UdonAtmo_WindParams", Vector4.zero);
                PushSavedWindGlobals();
                SceneView.RepaintAll();
            }
        }

        public static void PushWindGlobals(Texture2D flowDirTex, Bounds bounds, Vector2 bakedDir)
        {
            float prevSpd = Shader.GetGlobalVector("_UdonAtmo_WindDir").w;
            PushWindGlobals(flowDirTex, bounds, bakedDir, prevSpd > 0.001f ? prevSpd : 1f);
        }

        public static void PushWindGlobals(Texture2D flowDirTex, Bounds bounds, Vector2 bakedDir, float windSpeed)
        {
            Vector4 cur = Shader.GetGlobalVector("_UdonAtmo_WindDir");
            Vector2 dir = bakedDir.sqrMagnitude > 1e-6f ? bakedDir.normalized : new Vector2(cur.x, cur.z);
            float spd = Mathf.Clamp(windSpeed, 0f, 5f);

            if (dir.sqrMagnitude > 1e-6f)
            {
                dir.Normalize();
                Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(dir.x, 0f, dir.y, spd));
            }
            else
            {
                Shader.SetGlobalVector("_UdonAtmo_WindDir", new Vector4(0f, 0f, 0f, spd));
            }

            if (flowDirTex != null)
            {
                Shader.SetGlobalTexture("_UdonAtmo_FlowDirTex", flowDirTex);
                Shader.SetGlobalVector("_UdonAtmo_WindBounds", new Vector4(
                    bounds.min.x,
                    bounds.min.z,
                    Mathf.Max(0.01f, bounds.size.x),
                    Mathf.Max(0.01f, bounds.size.z)));
                Shader.SetGlobalVector("_UdonAtmo_BakedWindDir",
                    bakedDir.sqrMagnitude > 1e-6f ? new Vector4(bakedDir.normalized.x, bakedDir.normalized.y, 0f, 1f) : Vector4.zero);
                Shader.SetGlobalFloat("_UdonAtmo_HasFlowMap", 1f);
            }
            else
            {
                Shader.SetGlobalFloat("_UdonAtmo_HasFlowMap", 0f);
            }
        }

        public static bool TryGetBoundsFromPreviewPlane(out Bounds bounds, out Texture2D flowDirTex)
        {
            bounds = default;
            flowDirTex = null;

            GameObject root = GameObject.Find(PreviewRootName);
            if (root == null) return false;

            Transform plane = root.transform.Find(PreviewPlaneName);
            if (plane == null) return false;

            var mr = plane.GetComponent<MeshRenderer>();
            if (mr == null) return false;

            bounds = mr.bounds;
            if (mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_FlowDirTex"))
                flowDirTex = mr.sharedMaterial.GetTexture("_FlowDirTex") as Texture2D;

            return bounds.size.x > 0.01f && bounds.size.z > 0.01f;
        }

        public static void PushSavedWindGlobals()
        {
            Texture2D tex = null;
            Bounds bounds = default;
            bool hasBounds = false;
            Vector2 dir = Vector2.zero;

            string metaPath = $"{OutputFolder}/{MetaFileName}";
            if (File.Exists(metaPath))
            {
                try
                {
                    WindFieldMeta meta = JsonUtility.FromJson<WindFieldMeta>(File.ReadAllText(metaPath));
                    if (meta.boundsSize.x > 0.01f && meta.boundsSize.z > 0.01f)
                    {
                        bounds = new Bounds(meta.boundsCenter, meta.boundsSize);
                        hasBounds = true;
                        float rad = meta.windAngleDeg * Mathf.Deg2Rad;
                        dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
                    }

                    string texPath = string.IsNullOrEmpty(meta.flowDirPng)
                        ? $"{OutputFolder}/{FlowDirFileName}"
                        : meta.flowDirPng;
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                }
                catch { }
            }

            if (!hasBounds || tex == null)
            {
                if (TryGetBoundsFromPreviewPlane(out Bounds pb, out Texture2D pTex))
                {
                    if (!hasBounds)
                    {
                        bounds = pb;
                        hasBounds = true;
                    }
                    if (tex == null) tex = pTex;
                }
            }

            if (tex == null)
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutputFolder}/{FlowDirFileName}");

            if (hasBounds && tex != null)
            {
                PushWindGlobals(tex, bounds, dir);
            }
            else
            {
                Shader.SetGlobalFloat("_UdonAtmo_HasFlowMap", 0f);
            }
        }

        public static void SyncGrassMaterials(Texture2D flowDirTex, Bounds bounds, Vector2 bakedDir)
        {
            if (flowDirTex == null || bounds.size.x <= 0.01f || bounds.size.z <= 0.01f) return;

            Vector4 wb = new Vector4(
                bounds.min.x,
                bounds.min.z,
                Mathf.Max(0.01f, bounds.size.x),
                Mathf.Max(0.01f, bounds.size.z));
            Vector4 dirVec = bakedDir.sqrMagnitude > 1e-6f
                ? new Vector4(bakedDir.normalized.x, bakedDir.normalized.y, 0f, 1f)
                : Vector4.zero;

            Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.shader == null || m.shader.name != GrassShaderName) continue;

                if (m.HasProperty("_FlowDirTex"))
                {
                    m.SetTexture("_FlowDirTex", flowDirTex);
                    m.SetTextureScale("_FlowDirTex", Vector2.one);
                    m.SetTextureOffset("_FlowDirTex", Vector2.zero);
                }
                if (m.HasProperty("_WindBounds")) m.SetVector("_WindBounds", wb);
                if (m.HasProperty("_BakedBaseDir")) m.SetVector("_BakedBaseDir", dirVec);
                if (m.HasProperty("_AutoSyncGlobal")) m.SetFloat("_AutoSyncGlobal", 1f);

                EditorUtility.SetDirty(m);
                if (EditorUtility.IsPersistent(m)) AssetDatabase.SaveAssetIfDirty(m);
            }
        }

        public static float ResolvePresetAngleDeg(WindPresetDirection preset, float customAngleDeg)
        {
            switch (preset)
            {
                case WindPresetDirection.East_0: return 0f;
                case WindPresetDirection.NorthEast_45: return 45f;
                case WindPresetDirection.North_90: return 90f;
                case WindPresetDirection.NorthWest_135: return 135f;
                case WindPresetDirection.West_180: return 180f;
                case WindPresetDirection.SouthWest_225: return 225f;
                case WindPresetDirection.South_270: return 270f;
                case WindPresetDirection.SouthEast_315: return 315f;
                default: return (customAngleDeg % 360f + 360f) % 360f;
            }
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.InverseLerp(edge0, edge1, x);
            return t * t * (3f - 2f * t);
        }

        public static WindFieldBakeResult Bake(WindFieldBakeRequest req)
        {
            if (req == null || req.TargetFloor == null)
                throw new ArgumentNullException(nameof(req), "TargetFloor is required.");

            Bounds bounds = req.TargetFloor.bounds;
            float baseY = bounds.max.y + req.SampleHeight;

            float angleDeg = ResolvePresetAngleDeg(req.PresetDirection, req.WindAngle);
            req.WindAngle = angleDeg;

            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 globalDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

            int outRes = Mathf.Clamp(req.Resolution, 128, 1024);

            float maxExtent = Mathf.Max(bounds.size.x, bounds.size.z, 0.01f);
            const int maxSimRes = 128;
            int simW = Mathf.Max(32, Mathf.RoundToInt(maxSimRes * (bounds.size.x / maxExtent)));
            int simH = Mathf.Max(32, Mathf.RoundToInt(maxSimRes * (bounds.size.z / maxExtent)));
            float cellWorldSize = maxExtent / maxSimRes;
            float simProbeRadius = Mathf.Max(req.ProbeRadius, cellWorldSize * 0.35f);

            float minWake = Mathf.Clamp(req.MinWakeStrength, 0.04f, 0.6f);
            float decayMeters = Mathf.Clamp(maxExtent * Mathf.Max(req.WakeDecayFactor, 0.02f), 4f, 24f);

            bool[] simSolid = new bool[simW * simH];
            bool[] outSolid = new bool[outRes * outRes];

            Collider floorCol = req.TargetFloor.GetComponent<Collider>();
            bool floorColEnabled = floorCol != null && floorCol.enabled;
            if (floorCol != null) floorCol.enabled = false;

            try
            {
                EditorUtility.DisplayProgressBar("UdonAtmos Fluid Bake", "Sampling obstacles...", 0.1f);

                for (int y = 0; y < simH; y++)
                {
                    float wz = Mathf.Lerp(bounds.min.z, bounds.max.z, (y + 0.5f) / simH);
                    for (int x = 0; x < simW; x++)
                    {
                        float wx = Mathf.Lerp(bounds.min.x, bounds.max.x, (x + 0.5f) / simW);
                        simSolid[y * simW + x] = Physics.CheckSphere(new Vector3(wx, baseY, wz), simProbeRadius);
                    }
                }

                RunFluidWindTunnel(simW, simH, simSolid, globalDir, out Vector2[] cellVel, out float[] water);

                EditorUtility.DisplayProgressBar("UdonAtmos Fluid Bake", "Diffusing leeward wake...", 0.82f);
                DiffuseWakeFlow(
                    simW, simH, simSolid, globalDir,
                    cellWorldSize, minWake, decayMeters,
                    cellVel, water,
                    out Vector2[] finalSimVel, out float[] finalSimStr);

                EditorUtility.DisplayProgressBar("UdonAtmos Fluid Bake", "Exporting high-res wind field...", 0.90f);

                for (int y = 0; y < outRes; y++)
                {
                    float wz = Mathf.Lerp(bounds.min.z, bounds.max.z, (y + 0.5f) / outRes);
                    for (int x = 0; x < outRes; x++)
                    {
                        float wx = Mathf.Lerp(bounds.min.x, bounds.max.x, (x + 0.5f) / outRes);
                        outSolid[y * outRes + x] = Physics.CheckSphere(new Vector3(wx, baseY, wz), req.ProbeRadius);
                    }
                }

                Color[] flowPixels = new Color[outRes * outRes];
                for (int y = 0; y < outRes; y++)
                {
                    float gy = ((y + 0.5f) / outRes) * simH;
                    for (int x = 0; x < outRes; x++)
                    {
                        int idx = y * outRes + x;
                        if (outSolid[idx])
                        {
                            flowPixels[idx] = new Color(0.5f, 0.5f, 0f, 0f);
                            continue;
                        }

                        float gx = ((x + 0.5f) / outRes) * simW;
                        Vector2 vel = SampleOpenVec2(finalSimVel, simSolid, simW, simH, gx, gy);
                        float str = SampleOpenScalar(finalSimStr, simSolid, simW, simH, gx, gy);

                        if (str <= 1e-4f)
                        {
                            str = minWake;
                            vel = globalDir * minWake;
                        }

                        Vector2 dir = (vel.sqrMagnitude > 1e-6f) ? vel.normalized : globalDir;
                        float outStrength = Mathf.Clamp(str, minWake, 1f);

                        flowPixels[idx] = new Color(
                            dir.x * 0.5f + 0.5f,
                            dir.y * 0.5f + 0.5f,
                            outStrength,
                            1f
                        );
                    }
                }

                EnsureFolder(OutputFolder);

                string flowDirPath = $"{OutputFolder}/{FlowDirFileName}";
                SavePng(flowPixels, outRes, flowDirPath);
                Texture2D flowDirTex = AssetDatabase.LoadAssetAtPath<Texture2D>(flowDirPath);

                string metaPath = WriteMetaJson(req, bounds, angleDeg, flowDirPath);

                if (req.SpawnPreviewPlane)
                    RebuildPreviewPlane(req, bounds, flowDirTex);

                if (!Application.isPlaying)
                    Shader.SetGlobalVector("_UdonAtmo_WindParams", Vector4.zero);

                float curSpeed = Shader.GetGlobalVector("_UdonAtmo_WindDir").w;
                PushWindGlobals(flowDirTex, bounds, globalDir, curSpeed > 0.001f ? curSpeed : 1f);
                SyncGrassMaterials(flowDirTex, bounds, globalDir);
                SceneView.RepaintAll();

                return new WindFieldBakeResult
                {
                    FlowDirTex = flowDirTex,
                    MetaPath = metaPath
                };
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (floorCol != null) floorCol.enabled = floorColEnabled;
            }
        }

        public static WindFieldPresetSetResult BakePresetSet(WindFieldBakeRequest req, int directionCount)
        {
            if (req == null || req.TargetFloor == null)
                throw new ArgumentNullException(nameof(req), "TargetFloor is required.");

            directionCount = directionCount >= 8 ? 8 : 4;
            float stepDeg = 360f / directionCount;

            var textures = new Texture2D[directionCount];
            var angles = new float[directionCount];
            var dirs = new Vector2[directionCount];

            // 备份原始参数，避免批量烘焙污染单张烘焙状态
            WindPresetDirection origPreset = req.PresetDirection;
            float origAngle = req.WindAngle;
            bool origPreview = req.SpawnPreviewPlane;

            EnsureFolder(OutputFolder);

            try
            {
                for (int i = 0; i < directionCount; i++)
                {
                    float ang = (i * stepDeg) % 360f;
                    float rad = ang * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

                    req.PresetDirection = WindPresetDirection.CustomAngle;
                    req.WindAngle = ang;
                    req.SpawnPreviewPlane = origPreview && (i == directionCount - 1);

                    Bake(req);

                    string srcPath = $"{OutputFolder}/{FlowDirFileName}";
                    string dstPath = $"{OutputFolder}/T_UdonAtmos_WindFlowDir_{Mathf.RoundToInt(ang):000}.png";

                    if (File.Exists(srcPath))
                    {
                        File.Copy(srcPath, dstPath, true);
                        AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceUpdate);
                        var importer = AssetImporter.GetAtPath(dstPath) as TextureImporter;
                        if (importer != null)
                        {
                            importer.sRGBTexture = false;
                            importer.alphaIsTransparency = false;
                            importer.wrapMode = TextureWrapMode.Clamp;
                            importer.filterMode = FilterMode.Bilinear;
                            importer.mipmapEnabled = false;
                            importer.textureCompression = TextureImporterCompression.Uncompressed;
                            importer.SaveAndReimport();
                        }
                    }

                    textures[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(dstPath);
                    angles[i] = ang;
                    dirs[i] = dir;
                }
            }
            finally
            {
                req.PresetDirection = origPreset;
                req.WindAngle = origAngle;
                req.SpawnPreviewPlane = origPreview;
                EditorUtility.ClearProgressBar();
            }

            return new WindFieldPresetSetResult
            {
                FlowDirTextures = textures,
                AnglesDeg = angles,
                BaseDirs = dirs
            };
        }

        private static void DiffuseWakeFlow(
            int simW,
            int simH,
            bool[] solid,
            Vector2 globalDir,
            float cellWorldSize,
            float minWakeStrength,
            float decayMeters,
            Vector2[] rawVel,
            float[] water,
            out Vector2[] finalVel,
            out float[] finalStr)
        {
            int total = simW * simH;
            float[] coreWeight = new float[total];
            float[] seedStrength = new float[total];
            Vector2[] seedVel = new Vector2[total];
            Vector2[] diffVel = new Vector2[total];

            float[] wakeDist = new float[total];
            float[] baseStrength = new float[total];

            const float infDist = 1e6f;

            for (int i = 0; i < total; i++)
            {
                if (solid[i])
                {
                    coreWeight[i] = 0f;
                    seedStrength[i] = 0f;
                    seedVel[i] = Vector2.zero;
                    diffVel[i] = Vector2.zero;
                    wakeDist[i] = infDist;
                    baseStrength[i] = minWakeStrength;
                    continue;
                }

                Vector2 rv = rawVel[i];
                float spd = rv.magnitude;
                float fDot = (spd > 1e-4f) ? Vector2.Dot(rv / spd, globalDir) : 0f;

                Vector2 cleanVel = rv;
                float backDot = Vector2.Dot(cleanVel, globalDir);
                if (backDot < 0f)
                    cleanVel -= globalDir * backDot;

                float wMask = SmoothRange(0.16f, 0.45f, water[i]);
                float sMask = SmoothRange(0.08f, 0.28f, spd);
                float cw = (fDot < -0.05f) ? 0f : (wMask * sMask);

                float normStr = Mathf.Clamp(spd / 1.35f, minWakeStrength, 1f);

                coreWeight[i] = cw;
                seedStrength[i] = normStr;
                seedVel[i] = cleanVel;

                if (cw >= 0.45f)
                {
                    wakeDist[i] = 0f;
                    baseStrength[i] = normStr;
                    diffVel[i] = cleanVel;
                }
                else
                {
                    wakeDist[i] = infDist;
                    baseStrength[i] = minWakeStrength;
                    diffVel[i] = (cw > 0.01f && cleanVel.sqrMagnitude > 1e-5f)
                        ? cleanVel
                        : (globalDir * 0.25f);
                }
            }

            float stepAx = cellWorldSize;
            float stepDg = cellWorldSize * 1.41421356f;

            for (int sweep = 0; sweep < 8; sweep++)
            {
                for (int y = 0; y < simH; y++)
                {
                    for (int x = 0; x < simW; x++)
                    {
                        int idx = y * simW + x;
                        if (solid[idx] || wakeDist[idx] <= 0f) continue;

                        TryRelaxDist(x, y, -1, 0, stepAx, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, 0, -1, stepAx, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, -1, -1, stepDg, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, 1, -1, stepDg, simW, simH, solid, wakeDist, baseStrength);
                    }
                }

                for (int y = simH - 1; y >= 0; y--)
                {
                    for (int x = simW - 1; x >= 0; x--)
                    {
                        int idx = y * simW + x;
                        if (solid[idx] || wakeDist[idx] <= 0f) continue;

                        TryRelaxDist(x, y, 1, 0, stepAx, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, 0, 1, stepAx, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, 1, 1, stepDg, simW, simH, solid, wakeDist, baseStrength);
                        TryRelaxDist(x, y, -1, 1, stepDg, simW, simH, solid, wakeDist, baseStrength);
                    }
                }
            }

            SmoothOpenScalar(baseStrength, solid, simW, simH, 4);

            const float relaxBias = 0.008f;
            for (int sweep = 0; sweep < 20; sweep++)
            {
                for (int y = 0; y < simH; y++)
                {
                    for (int x = 0; x < simW; x++)
                        RelaxDiffVelCell(x, y, simW, simH, solid, coreWeight, seedVel, diffVel, globalDir, relaxBias);
                }

                for (int y = simH - 1; y >= 0; y--)
                {
                    for (int x = simW - 1; x >= 0; x--)
                        RelaxDiffVelCell(x, y, simW, simH, solid, coreWeight, seedVel, diffVel, globalDir, relaxBias);
                }
            }

            finalVel = new Vector2[total];
            finalStr = new float[total];

            for (int i = 0; i < total; i++)
            {
                if (solid[i])
                {
                    finalVel[i] = Vector2.zero;
                    finalStr[i] = 0f;
                    continue;
                }

                float cw = coreWeight[i];
                float wakeFactor = (wakeDist[i] < infDist * 0.5f)
                    ? Mathf.Exp(-wakeDist[i] / decayMeters)
                    : 0f;

                float diffusedStr = Mathf.Lerp(minWakeStrength, Mathf.Max(minWakeStrength, baseStrength[i] * 0.90f), wakeFactor);
                float outStr = Mathf.Clamp(Mathf.Lerp(diffusedStr, seedStrength[i], cw), minWakeStrength, 1f);

                Vector2 dv = diffVel[i];
                Vector2 dir = (dv.sqrMagnitude > 1e-5f) ? dv.normalized : globalDir;

                if (cw < 0.5f)
                {
                    float fDot = Vector2.Dot(dir, globalDir);
                    if (fDot < 0f)
                    {
                        Vector2 tan = dir - globalDir * fDot;
                        Vector2 blend = tan + globalDir * 0.18f;
                        dir = (blend.sqrMagnitude > 1e-5f) ? blend.normalized : globalDir;
                    }
                }

                finalStr[i] = outStr;
                finalVel[i] = dir * outStr;
            }
        }

        private static void TryRelaxDist(
            int x, int y, int dx, int dy, float stepCost,
            int simW, int simH, bool[] solid, float[] wakeDist, float[] baseStrength)
        {
            int nx = x + dx;
            int ny = y + dy;
            if (nx < 0 || nx >= simW || ny < 0 || ny >= simH) return;

            int nIdx = ny * simW + nx;
            if (solid[nIdx]) return;

            if (dx != 0 && dy != 0 && (solid[y * simW + nx] || solid[ny * simW + x])) return;

            float cand = wakeDist[nIdx] + stepCost;
            int idx = y * simW + x;
            if (cand < wakeDist[idx])
            {
                wakeDist[idx] = cand;
                baseStrength[idx] = baseStrength[nIdx];
            }
        }

        private static void RelaxDiffVelCell(
            int x, int y, int simW, int simH,
            bool[] solid, float[] coreWeight, Vector2[] seedVel, Vector2[] diffVel,
            Vector2 globalDir, float relaxBias)
        {
            int idx = y * simW + x;
            if (solid[idx]) return;

            float cw = coreWeight[idx];
            if (cw >= 0.99f)
            {
                diffVel[idx] = seedVel[idx];
                return;
            }

            Vector2 sum = Vector2.zero;
            float wSum = 0f;

            for (int dy = -1; dy <= 1; dy++)
            {
                int ny = y + dy;
                if (ny < 0 || ny >= simH) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx;
                    if (nx < 0 || nx >= simW) continue;
                    int nIdx = ny * simW + nx;
                    if (solid[nIdx]) continue;
                    if (dx != 0 && dy != 0 && (solid[y * simW + nx] || solid[ny * simW + x])) continue;

                    float w = (dx == 0 || dy == 0) ? 1f : 0.70710678f;
                    sum += diffVel[nIdx] * w;
                    wSum += w;
                }
            }

            Vector2 avg = (wSum > 1e-5f) ? (sum / wSum) : (globalDir * 0.25f);
            avg = avg * (1f - relaxBias) + (globalDir * 0.25f) * relaxBias;
            diffVel[idx] = Vector2.Lerp(avg, seedVel[idx], cw);
        }

        private static void SmoothOpenScalar(float[] field, bool[] solid, int simW, int simH, int passes)
        {
            float[] tmp = new float[field.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < simH; y++)
                {
                    for (int x = 0; x < simW; x++)
                    {
                        int idx = y * simW + x;
                        if (solid[idx])
                        {
                            tmp[idx] = field[idx];
                            continue;
                        }

                        float sum = field[idx] * 2f;
                        float wSum = 2f;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy;
                            if (ny < 0 || ny >= simH) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                int nx = x + dx;
                                if (nx < 0 || nx >= simW) continue;
                                int nIdx = ny * simW + nx;
                                if (solid[nIdx]) continue;
                                if (dx != 0 && dy != 0 && (solid[y * simW + nx] || solid[ny * simW + x])) continue;

                                float w = (dx == 0 || dy == 0) ? 1f : 0.5f;
                                sum += field[nIdx] * w;
                                wSum += w;
                            }
                        }

                        tmp[idx] = sum / wSum;
                    }
                }
                Array.Copy(tmp, field, field.Length);
            }
        }

        private static void RunFluidWindTunnel(
            int simW,
            int simH,
            bool[] solid,
            Vector2 windDir,
            out Vector2[] cellVel,
            out float[] water)
        {
            int strideU = simW + 1;
            float[] u = new float[strideU * simH];
            float[] v = new float[simW * (simH + 1)];
            float[] uTmp = new float[u.Length];
            float[] vTmp = new float[v.Length];

            water = new float[simW * simH];
            float[] waterTmp = new float[simW * simH];

            for (int y = 0; y < simH; y++)
            {
                for (int x = 0; x <= simW; x++)
                    u[y * strideU + x] = windDir.x;
            }
            for (int y = 0; y <= simH; y++)
            {
                for (int x = 0; x < simW; x++)
                    v[y * simW + x] = windDir.y;
            }

            ApplyBoundaries(u, v, water, solid, simW, simH, windDir);
            ProjectIncompressible(u, v, solid, simW, simH, windDir, 45, 1.82f);

            float diag = Mathf.Sqrt(simW * simW + simH * simH);
            int totalSteps = Mathf.Clamp(Mathf.RoundToInt(diag * 1.25f), 140, 240);
            const float dt = 1.0f;

            for (int step = 0; step < totalSteps; step++)
            {
                if ((step & 15) == 0)
                {
                    float p = Mathf.Lerp(0.15f, 0.78f, step / (float)totalSteps);
                    EditorUtility.DisplayProgressBar("UdonAtmos Fluid Bake", $"Simulating fluid flow ({step}/{totalSteps})...", p);
                }

                ApplyBoundaries(u, v, water, solid, simW, simH, windDir);
                ProjectIncompressible(u, v, solid, simW, simH, windDir, 12, 1.82f);

                AdvectVelocity(u, v, uTmp, vTmp, solid, simW, simH, windDir, dt);
                Array.Copy(uTmp, u, u.Length);
                Array.Copy(vTmp, v, v.Length);

                ApplyBoundaries(u, v, water, solid, simW, simH, windDir);
                AdvectWater(water, waterTmp, u, v, solid, simW, simH, windDir, dt);
                Array.Copy(waterTmp, water, water.Length);
            }

            ApplyBoundaries(u, v, water, solid, simW, simH, windDir);
            ProjectIncompressible(u, v, solid, simW, simH, windDir, 24, 1.80f);

            cellVel = new Vector2[simW * simH];
            for (int y = 0; y < simH; y++)
            {
                for (int x = 0; x < simW; x++)
                {
                    int idx = y * simW + x;
                    if (solid[idx])
                    {
                        cellVel[idx] = Vector2.zero;
                        water[idx] = 0f;
                        continue;
                    }

                    float vx = 0.5f * (u[y * strideU + x] + u[y * strideU + (x + 1)]);
                    float vy = 0.5f * (v[y * simW + x] + v[(y + 1) * simW + x]);
                    cellVel[idx] = new Vector2(vx, vy);
                }
            }

            SmoothOpenField(cellVel, solid, simW, simH, 2);
        }

        private static void ApplyBoundaries(
            float[] u, float[] v, float[] water, bool[] solid,
            int simW, int simH, Vector2 windDir)
        {
            int strideU = simW + 1;
            bool inflowLeft = windDir.x > 1e-4f;
            bool inflowRight = windDir.x < -1e-4f;
            bool inflowBottom = windDir.y > 1e-4f;
            bool inflowTop = windDir.y < -1e-4f;

            for (int y = 0; y < simH; y++)
            {
                for (int x = 1; x < simW; x++)
                {
                    if (solid[y * simW + (x - 1)] || solid[y * simW + x])
                        u[y * strideU + x] = 0f;
                }
            }
            for (int y = 1; y < simH; y++)
            {
                for (int x = 0; x < simW; x++)
                {
                    if (solid[(y - 1) * simW + x] || solid[y * simW + x])
                        v[y * simW + x] = 0f;
                }
            }

            for (int y = 0; y < simH; y++)
            {
                int leftCell = y * simW;
                if (solid[leftCell])
                {
                    u[y * strideU] = 0f;
                    water[leftCell] = 0f;
                }
                else if (inflowLeft)
                {
                    u[y * strideU] = windDir.x;
                    water[leftCell] = 1f;
                }
                else
                {
                    u[y * strideU] = u[y * strideU + 1];
                }

                int rightCell = y * simW + (simW - 1);
                if (solid[rightCell])
                {
                    u[y * strideU + simW] = 0f;
                    water[rightCell] = 0f;
                }
                else if (inflowRight)
                {
                    u[y * strideU + simW] = windDir.x;
                    water[rightCell] = 1f;
                }
                else
                {
                    u[y * strideU + simW] = u[y * strideU + (simW - 1)];
                }
            }

            for (int x = 0; x < simW; x++)
            {
                int bottomCell = x;
                if (solid[bottomCell])
                {
                    v[x] = 0f;
                    water[bottomCell] = 0f;
                }
                else if (inflowBottom)
                {
                    v[x] = windDir.y;
                    water[bottomCell] = 1f;
                }
                else
                {
                    v[x] = v[simW + x];
                }

                int topCell = (simH - 1) * simW + x;
                if (solid[topCell])
                {
                    v[simH * simW + x] = 0f;
                    water[topCell] = 0f;
                }
                else if (inflowTop)
                {
                    v[simH * simW + x] = windDir.y;
                    water[topCell] = 1f;
                }
                else
                {
                    v[simH * simW + x] = v[(simH - 1) * simW + x];
                }
            }
        }

        private static void ProjectIncompressible(
            float[] u, float[] v, bool[] solid,
            int simW, int simH, Vector2 windDir,
            int iterations, float overRelax)
        {
            int strideU = simW + 1;
            bool inflowLeft = windDir.x > 1e-4f;
            bool inflowRight = windDir.x < -1e-4f;
            bool inflowBottom = windDir.y > 1e-4f;
            bool inflowTop = windDir.y < -1e-4f;

            for (int iter = 0; iter < iterations; iter++)
            {
                for (int y = 0; y < simH; y++)
                {
                    int rowCell = y * simW;
                    int rowU = y * strideU;
                    int rowV0 = y * simW;
                    int rowV1 = (y + 1) * simW;

                    for (int x = 0; x < simW; x++)
                    {
                        if (solid[rowCell + x]) continue;

                        float sx0 = (x > 0) ? (solid[rowCell + (x - 1)] ? 0f : 1f) : (inflowLeft ? 0f : 1f);
                        float sx1 = (x < simW - 1) ? (solid[rowCell + (x + 1)] ? 0f : 1f) : (inflowRight ? 0f : 1f);
                        float sy0 = (y > 0) ? (solid[(y - 1) * simW + x] ? 0f : 1f) : (inflowBottom ? 0f : 1f);
                        float sy1 = (y < simH - 1) ? (solid[(y + 1) * simW + x] ? 0f : 1f) : (inflowTop ? 0f : 1f);

                        float s = sx0 + sx1 + sy0 + sy1;
                        if (s <= 0f) continue;

                        float div = u[rowU + x + 1] - u[rowU + x] + v[rowV1 + x] - v[rowV0 + x];
                        float p = (-div / s) * overRelax;

                        u[rowU + x]     -= sx0 * p;
                        u[rowU + x + 1] += sx1 * p;
                        v[rowV0 + x]    -= sy0 * p;
                        v[rowV1 + x]    += sy1 * p;
                    }
                }
            }
        }

        private static void AdvectVelocity(
            float[] u, float[] v, float[] uDst, float[] vDst,
            bool[] solid, int simW, int simH, Vector2 windDir, float dt)
        {
            Array.Copy(u, uDst, u.Length);
            Array.Copy(v, vDst, v.Length);

            int strideU = simW + 1;

            for (int y = 0; y < simH; y++)
            {
                for (int x = 1; x < simW; x++)
                {
                    if (solid[y * simW + (x - 1)] || solid[y * simW + x])
                    {
                        uDst[y * strideU + x] = 0f;
                        continue;
                    }

                    float vx = u[y * strideU + x];
                    float vy = 0.25f * (
                        v[y * simW + (x - 1)] +
                        v[y * simW + x] +
                        v[(y + 1) * simW + (x - 1)] +
                        v[(y + 1) * simW + x]);

                    float srcX = x - vx * dt;
                    float srcY = (y + 0.5f) - vy * dt;
                    float nu = SampleU(u, simW, simH, srcX, srcY);

                    float dot = nu * windDir.x + vy * windDir.y;
                    if (dot < 0f)
                        nu -= dot * windDir.x * 0.85f;

                    uDst[y * strideU + x] = nu;
                }
            }

            for (int y = 1; y < simH; y++)
            {
                for (int x = 0; x < simW; x++)
                {
                    if (solid[(y - 1) * simW + x] || solid[y * simW + x])
                    {
                        vDst[y * simW + x] = 0f;
                        continue;
                    }

                    float vx = 0.25f * (
                        u[(y - 1) * strideU + x] +
                        u[(y - 1) * strideU + (x + 1)] +
                        u[y * strideU + x] +
                        u[y * strideU + (x + 1)]);
                    float vy = v[y * simW + x];

                    float srcX = (x + 0.5f) - vx * dt;
                    float srcY = y - vy * dt;
                    float nv = SampleV(v, simW, simH, srcX, srcY);

                    float dot = vx * windDir.x + nv * windDir.y;
                    if (dot < 0f)
                        nv -= dot * windDir.y * 0.85f;

                    vDst[y * simW + x] = nv;
                }
            }
        }

        private static void AdvectWater(
            float[] water, float[] waterDst, float[] u, float[] v,
            bool[] solid, int simW, int simH, Vector2 windDir, float dt)
        {
            int strideU = simW + 1;
            bool inflowLeft = windDir.x > 1e-4f;
            bool inflowRight = windDir.x < -1e-4f;
            bool inflowBottom = windDir.y > 1e-4f;
            bool inflowTop = windDir.y < -1e-4f;

            for (int y = 0; y < simH; y++)
            {
                for (int x = 0; x < simW; x++)
                {
                    int idx = y * simW + x;
                    if (solid[idx])
                    {
                        waterDst[idx] = 0f;
                        continue;
                    }

                    float vx = 0.5f * (u[y * strideU + x] + u[y * strideU + (x + 1)]);
                    float vy = 0.5f * (v[y * simW + x] + v[(y + 1) * simW + x]);

                    float srcX = (x + 0.5f) - vx * dt;
                    float srcY = (y + 0.5f) - vy * dt;

                    if ((srcX < 0f && inflowLeft) || (srcX >= simW && inflowRight) ||
                        (srcY < 0f && inflowBottom) || (srcY >= simH && inflowTop))
                    {
                        waterDst[idx] = 1f;
                        continue;
                    }

                    int sx = Mathf.Clamp(Mathf.FloorToInt(srcX), 0, simW - 1);
                    int sy = Mathf.Clamp(Mathf.FloorToInt(srcY), 0, simH - 1);

                    if (solid[sy * simW + sx])
                    {
                        waterDst[idx] = 0f;
                    }
                    else
                    {
                        waterDst[idx] = SampleOpenScalar(water, solid, simW, simH, srcX, srcY);
                    }
                }
            }
        }

        private static float SampleU(float[] u, int simW, int simH, float gx, float gy)
        {
            int stride = simW + 1;
            float fx = Mathf.Clamp(gx, 0f, simW - 0.0001f);
            float fy = Mathf.Clamp(gy - 0.5f, 0f, simH - 1.0001f);
            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Mathf.Min(x0 + 1, simW);
            int y1 = Mathf.Min(y0 + 1, simH - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            float a = Mathf.Lerp(u[y0 * stride + x0], u[y0 * stride + x1], tx);
            float b = Mathf.Lerp(u[y1 * stride + x0], u[y1 * stride + x1], tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static float SampleV(float[] v, int simW, int simH, float gx, float gy)
        {
            float fx = Mathf.Clamp(gx - 0.5f, 0f, simW - 1.0001f);
            float fy = Mathf.Clamp(gy, 0f, simH - 0.0001f);
            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Mathf.Min(x0 + 1, simW - 1);
            int y1 = Mathf.Min(y0 + 1, simH);
            float tx = fx - x0;
            float ty = fy - y0;

            float a = Mathf.Lerp(v[y0 * simW + x0], v[y0 * simW + x1], tx);
            float b = Mathf.Lerp(v[y1 * simW + x0], v[y1 * simW + x1], tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static float SampleOpenScalar(float[] field, bool[] solid, int simW, int simH, float gx, float gy)
        {
            float fx = Mathf.Clamp(gx - 0.5f, 0f, simW - 1.0001f);
            float fy = Mathf.Clamp(gy - 0.5f, 0f, simH - 1.0001f);
            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Mathf.Min(x0 + 1, simW - 1);
            int y1 = Mathf.Min(y0 + 1, simH - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            float w00 = solid[y0 * simW + x0] ? 0f : (1f - tx) * (1f - ty);
            float w10 = solid[y0 * simW + x1] ? 0f : tx * (1f - ty);
            float w01 = solid[y1 * simW + x0] ? 0f : (1f - tx) * ty;
            float w11 = solid[y1 * simW + x1] ? 0f : tx * ty;

            float wSum = w00 + w10 + w01 + w11;
            if (wSum <= 1e-5f) return 0f;

            return (field[y0 * simW + x0] * w00 +
                    field[y0 * simW + x1] * w10 +
                    field[y1 * simW + x0] * w01 +
                    field[y1 * simW + x1] * w11) / wSum;
        }

        private static Vector2 SampleOpenVec2(Vector2[] field, bool[] solid, int simW, int simH, float gx, float gy)
        {
            float fx = Mathf.Clamp(gx - 0.5f, 0f, simW - 1.0001f);
            float fy = Mathf.Clamp(gy - 0.5f, 0f, simH - 1.0001f);
            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Mathf.Min(x0 + 1, simW - 1);
            int y1 = Mathf.Min(y0 + 1, simH - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            float w00 = solid[y0 * simW + x0] ? 0f : (1f - tx) * (1f - ty);
            float w10 = solid[y0 * simW + x1] ? 0f : tx * (1f - ty);
            float w01 = solid[y1 * simW + x0] ? 0f : (1f - tx) * ty;
            float w11 = solid[y1 * simW + x1] ? 0f : tx * ty;

            float wSum = w00 + w10 + w01 + w11;
            if (wSum <= 1e-5f) return Vector2.zero;

            return (field[y0 * simW + x0] * w00 +
                    field[y0 * simW + x1] * w10 +
                    field[y1 * simW + x0] * w01 +
                    field[y1 * simW + x1] * w11) / wSum;
        }

        private static void SmoothOpenField(Vector2[] vel, bool[] solid, int simW, int simH, int passes)
        {
            Vector2[] tmp = new Vector2[vel.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < simH; y++)
                {
                    for (int x = 0; x < simW; x++)
                    {
                        int idx = y * simW + x;
                        if (solid[idx])
                        {
                            tmp[idx] = Vector2.zero;
                            continue;
                        }

                        Vector2 sum = vel[idx] * 2f;
                        float wSum = 2f;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy;
                            if (ny < 0 || ny >= simH) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                int nx = x + dx;
                                if (nx < 0 || nx >= simW) continue;
                                int nIdx = ny * simW + nx;
                                if (solid[nIdx]) continue;

                                float w = (dx == 0 || dy == 0) ? 1f : 0.5f;
                                sum += vel[nIdx] * w;
                                wSum += w;
                            }
                        }

                        tmp[idx] = sum / wSum;
                    }
                }
                Array.Copy(tmp, vel, vel.Length);
            }
        }

        public static void ClearPreviewPlane()
        {
            GameObject root = GameObject.Find(PreviewRootName);
            if (root != null) Undo.DestroyObjectImmediate(root);

            if (AssetDatabase.IsValidFolder(PreviewMatFolder))
            {
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { PreviewMatFolder });
                foreach (string guid in guids)
                {
                    AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
                }
            }
        }

        private static void RebuildPreviewPlane(WindFieldBakeRequest req, Bounds bounds, Texture2D flowDirTex)
        {
            ClearPreviewPlane();
            EnsureFolder(PreviewMatFolder);

            var root = new GameObject(PreviewRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Wind Flow Preview");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = PreviewPlaneName;
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(bounds.center.x, bounds.max.y + req.PreviewHeightOffset, bounds.center.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(Mathf.Max(0.01f, bounds.size.x), Mathf.Max(0.01f, bounds.size.z), 1f);

            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            var mr = go.GetComponent<MeshRenderer>();
            Shader shader = (req.FlowMaterial != null && req.FlowMaterial.shader != null)
                ? req.FlowMaterial.shader
                : Shader.Find(FlowShaderName);

            if (shader == null)
            {
                shader = Shader.Find("neunOrchid/udonAtmos/WindFlow");
            }

            if (shader != null)
            {
                var mat = req.FlowMaterial != null ? new Material(req.FlowMaterial) : new Material(shader);
                mat.shader = shader;

                if (mat.HasProperty("_FlowDirTex"))
                {
                    mat.SetTexture("_FlowDirTex", flowDirTex);
                    mat.SetTextureScale("_FlowDirTex", Vector2.one);
                    mat.SetTextureOffset("_FlowDirTex", Vector2.zero);
                }
                if (mat.HasProperty("_WindBounds"))
                {
                    mat.SetVector("_WindBounds", new Vector4(
                        bounds.min.x,
                        bounds.min.z,
                        Mathf.Max(0.01f, bounds.size.x),
                        Mathf.Max(0.01f, bounds.size.z)));
                }
                if (mat.HasProperty("_AutoSyncGlobal"))
                {
                    mat.SetFloat("_AutoSyncGlobal", 0f);
                }
                if (mat.HasProperty("_MinCellSize"))
                {
                    mat.SetFloat("_MinCellSize", Mathf.Clamp(req.ArrowSpacingMeters, 0.5f, 4.0f));
                }
                else if (mat.HasProperty("_ArrowDensity"))
                {
                    float maxExtent = Mathf.Max(bounds.size.x, bounds.size.z, 1f);
                    float density = Mathf.Clamp(maxExtent / Mathf.Max(0.25f, req.ArrowSpacingMeters), 2f, 64f);
                    mat.SetFloat("_ArrowDensity", density);
                }

                string matPath = $"{PreviewMatFolder}/M_{PreviewPlaneName}.mat";
                AssetDatabase.CreateAsset(mat, matPath);
                AssetDatabase.ImportAsset(matPath);
                mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath) ?? mat;
            }
            else
            {
                Debug.LogWarning($"[udonAtmos] 未找到风向预览 Shader: {FlowShaderName}");
            }

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static string WriteMetaJson(WindFieldBakeRequest req, Bounds bounds, float angleDeg, string flowDirPath)
        {
            var meta = new WindFieldMeta
            {
                floorName = req.TargetFloor.name,
                boundsCenter = bounds.center,
                boundsSize = bounds.size,
                sampleHeight = req.SampleHeight,
                presetDirection = req.PresetDirection,
                windAngleDeg = angleDeg,
                snapAlleyToPreset = req.SnapAlleyToPreset,
                arrowSpacingMeters = req.ArrowSpacingMeters,
                resolution = req.Resolution,
                flowDirPng = flowDirPath
            };
            string path = $"{OutputFolder}/{MetaFileName}";
            File.WriteAllText(path, JsonUtility.ToJson(meta, true));
            AssetDatabase.ImportAsset(path);
            return path;
        }

        private static void SavePng(Color[] pixels, int res, string path)
        {
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false, true);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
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
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif