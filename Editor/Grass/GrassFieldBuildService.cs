#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace neunOrchid.udonAtmos.Editor
{
    public enum GrassBladeSegments
    {
        OneSeg_1Tri = 1,
        TwoSeg_3Tri = 2
    }

    public sealed class GrassWindLinkState
    {
        public bool HasMeta;
        public WindFieldMeta WindMeta;
        public bool HasPreviewBounds;
        public Bounds PreviewBounds;
        public Vector2 BakedBaseDir = Vector2.zero;
        public Texture2D FlowDirTex;

        public Bounds GetActiveWindBounds(Renderer fallbackSurface)
        {
            if (HasMeta) return new Bounds(WindMeta.boundsCenter, WindMeta.boundsSize);
            if (HasPreviewBounds) return PreviewBounds;
            if (fallbackSurface != null) return fallbackSurface.bounds;
            return new Bounds(Vector3.zero, new Vector3(50f, 1f, 50f));
        }

        public Vector4 ComputeWindBoundsVector(Renderer fallbackSurface)
        {
            Bounds b = GetActiveWindBounds(fallbackSurface);
            return new Vector4(b.min.x, b.min.z, Mathf.Max(0.01f, b.size.x), Mathf.Max(0.01f, b.size.z));
        }
    }

    public sealed class GrassFieldBuildRequest
    {
        public Renderer TargetSurface;
        public bool UseCustomRegion = false;
        public Vector2 CustomCenterXZ = Vector2.zero;
        public Vector2 CustomSizeXZ = new Vector2(12f, 12f);
        public float EdgePadding = 0.25f;

        public GrassBladeSegments Segments = GrassBladeSegments.TwoSeg_3Tri;
        public float ClumpDensity = 120f;
        public int BladesPerClump = 3;
        public float BladeHeightMin = 0.26f;
        public float BladeHeightMax = 0.48f;
        public float BladeWidth = 0.065f;
        public float ClumpRadius = 0.14f;
        public int RandomSeed = 1337;

        public bool SkipObstacles = true;
        public float ObstacleClearance = 0.18f;
        public float ObstacleCheckHeight = 0.35f;
        public bool CastShadows = false;
        public Material CustomMaterial;
    }

    public sealed class GrassFieldBuildResult
    {
        public GameObject GrassObject;
        public Mesh Mesh;
        public Material Material;
        public int PlacedClumps;
        public int TriangleCount;
    }

    public static class GrassFieldBuildService
    {
        public const string GrassOutputFolder = "Assets/neunOrchid/udonAtmos/Generated/Grass";
        public const string GrassShaderName = "neunOrchid/udonAtmos/LowPolyGrass";
        public const string SingletonGrassName = "UdonAtmos_GrassField";
        public const int WarnClumpThreshold = 100000;

        public static Vector2 GetEffectiveRegionSize(
            bool useCustomRegion,
            Vector2 customSizeXZ,
            Renderer targetSurface,
            float edgePadding)
        {
            if (useCustomRegion) return customSizeXZ;
            if (targetSurface != null)
            {
                Bounds b = targetSurface.bounds;
                return new Vector2(
                    Mathf.Max(0.2f, b.size.x - edgePadding * 2f),
                    Mathf.Max(0.2f, b.size.z - edgePadding * 2f)
                );
            }
            return customSizeXZ;
        }

        public static GrassWindLinkState RefreshWindMeta(ref Renderer targetSurface, bool autoAssignFloor)
        {
            var state = new GrassWindLinkState();
            string metaPath = $"{WindFieldBakeService.OutputFolder}/{WindFieldBakeService.MetaFileName}";

            if (File.Exists(metaPath))
            {
                try
                {
                    WindFieldMeta parsed = JsonUtility.FromJson<WindFieldMeta>(File.ReadAllText(metaPath));
                    if (parsed.boundsSize.x > 0.01f && parsed.boundsSize.z > 0.01f)
                    {
                        state.WindMeta = parsed;
                        state.HasMeta = true;
                        float rad = parsed.windAngleDeg * Mathf.Deg2Rad;
                        state.BakedBaseDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

                        string texPath = string.IsNullOrEmpty(parsed.flowDirPng)
                            ? $"{WindFieldBakeService.OutputFolder}/{WindFieldBakeService.FlowDirFileName}"
                            : parsed.flowDirPng;
                        state.FlowDirTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

                        if (autoAssignFloor && targetSurface == null && !string.IsNullOrEmpty(parsed.floorName))
                        {
                            GameObject floorGo = GameObject.Find(parsed.floorName);
                            if (floorGo != null) targetSurface = floorGo.GetComponent<Renderer>();
                        }
                    }
                }
                catch
                {
                    state.HasMeta = false;
                }
            }

            if (WindFieldBakeService.TryGetBoundsFromPreviewPlane(out Bounds pb, out Texture2D pTex))
            {
                state.PreviewBounds = pb;
                state.HasPreviewBounds = true;
                if (state.FlowDirTex == null) state.FlowDirTex = pTex;
            }

            if (state.FlowDirTex == null)
            {
                state.FlowDirTex = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"{WindFieldBakeService.OutputFolder}/{WindFieldBakeService.FlowDirFileName}");
            }

            if (!state.HasMeta)
            {
                Vector4 gDir = Shader.GetGlobalVector("_UdonAtmo_BakedWindDir");
                Vector2 g2 = new Vector2(gDir.x, gDir.y);
                if (g2.sqrMagnitude > 1e-4f) state.BakedBaseDir = g2.normalized;
            }

            return state;
        }

        public static List<GameObject> FindAllExistingGrassObjects()
        {
            var found = new List<GameObject>();
            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;

                bool isGrassName = string.Equals(mr.gameObject.name, SingletonGrassName, StringComparison.Ordinal);
                bool isGrassShader = mr.sharedMaterial != null &&
                                     mr.sharedMaterial.shader != null &&
                                     mr.sharedMaterial.shader.name == GrassShaderName;

                if (isGrassName || isGrassShader)
                {
                    if (!found.Contains(mr.gameObject))
                        found.Add(mr.gameObject);
                }
            }
            return found;
        }

        public static void ClearAllGrassObjects()
        {
            List<GameObject> existing = FindAllExistingGrassObjects();
            for (int i = 0; i < existing.Count; i++)
            {
                if (existing[i] != null)
                    Undo.DestroyObjectImmediate(existing[i]);
            }
        }

        public static void SyncMaterialWindOnly(GrassWindLinkState windState, Renderer targetSurface)
        {
            if (windState == null) return;

            if (!Application.isPlaying)
                Shader.SetGlobalVector("_UdonAtmo_WindParams", Vector4.zero);

            Bounds wb = windState.GetActiveWindBounds(targetSurface);
            if (windState.FlowDirTex != null)
                WindFieldBakeService.PushWindGlobals(windState.FlowDirTex, wb, windState.BakedBaseDir);
            else
                WindFieldBakeService.PushSavedWindGlobals();

            Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.shader == null || m.shader.name != GrassShaderName) continue;

                ApplyWindPropsToMaterial(m, windState, targetSurface);
                EditorUtility.SetDirty(m);
                if (EditorUtility.IsPersistent(m))
                    AssetDatabase.SaveAssetIfDirty(m);
            }

            SceneView.RepaintAll();
        }

        public static void ApplyWindPropsToMaterial(Material mat, GrassWindLinkState windState, Renderer targetSurface)
        {
            if (mat == null || windState == null) return;
            Vector4 wb = windState.ComputeWindBoundsVector(targetSurface);
            if (mat.HasProperty("_WindBounds")) mat.SetVector("_WindBounds", wb);
            if (mat.HasProperty("_FlowDirTex"))
            {
                mat.SetTexture("_FlowDirTex", windState.FlowDirTex);
                mat.SetTextureScale("_FlowDirTex", Vector2.one);
                mat.SetTextureOffset("_FlowDirTex", Vector2.zero);
            }
            if (mat.HasProperty("_BakedBaseDir"))
                mat.SetVector("_BakedBaseDir", new Vector4(windState.BakedBaseDir.x, windState.BakedBaseDir.y, 0f, 1f));
            if (mat.HasProperty("_AutoSyncGlobal"))
                mat.SetFloat("_AutoSyncGlobal", 1f);
        }

        public static GrassFieldBuildResult GenerateGrassField(
            GrassFieldBuildRequest req,
            out GrassWindLinkState windState,
            Action<string, float> onProgress = null)
        {
            if (req == null)
                throw new ArgumentNullException(nameof(req));

            Renderer targetSurface = req.TargetSurface;
            windState = RefreshWindMeta(ref targetSurface, false);
            EnsureFolder(GrassOutputFolder);

            Bounds floorBounds = targetSurface != null
                ? targetSurface.bounds
                : new Bounds(
                    new Vector3(req.CustomCenterXZ.x, 0f, req.CustomCenterXZ.y),
                    new Vector3(req.CustomSizeXZ.x, 1f, req.CustomSizeXZ.y));

            Vector2 centerXZ = req.UseCustomRegion
                ? req.CustomCenterXZ
                : new Vector2(floorBounds.center.x, floorBounds.center.z);
            Vector2 sizeXZ = GetEffectiveRegionSize(req.UseCustomRegion, req.CustomSizeXZ, targetSurface, req.EdgePadding);

            double targetClumpsD = Math.Max(1.0, Math.Round((double)sizeXZ.x * sizeXZ.y * req.ClumpDensity));
            int targetClumps = targetClumpsD > int.MaxValue ? int.MaxValue : (int)targetClumpsD;

            float minX = centerXZ.x - sizeXZ.x * 0.5f;
            float minZ = centerXZ.y - sizeXZ.y * 0.5f;

            Collider floorCol = targetSurface != null ? targetSurface.GetComponent<Collider>() : null;
            GameObject previewRoot = GameObject.Find(WindFieldBakeService.PreviewRootName);

            // 单例策略：保留一个现有对象用于更新，删除场景里其他重复草地对象
            List<GameObject> existingAll = FindAllExistingGrassObjects();
            GameObject keepGo = null;
            for (int i = 0; i < existingAll.Count; i++)
            {
                GameObject cand = existingAll[i];
                if (cand == null) continue;
                if (keepGo == null)
                {
                    keepGo = cand;
                    keepGo.name = SingletonGrassName;
                }
                else
                {
                    Undo.DestroyObjectImmediate(cand);
                }
            }

            float aspect = sizeXZ.x / Mathf.Max(sizeXZ.y, 0.01f);
            int gridX = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(targetClumps * aspect)));
            int gridZ = Mathf.Max(1, Mathf.CeilToInt(targetClumps / (float)gridX));
            float cellW = sizeXZ.x / gridX;
            float cellD = sizeXZ.y / gridZ;

            int vertsPerBlade = req.Segments == GrassBladeSegments.OneSeg_1Tri ? 3 : 5;
            int trisIdxPerBlade = req.Segments == GrassBladeSegments.OneSeg_1Tri ? 3 : 9;
            var rng = new System.Random(req.RandomSeed);

            int initVerts = (int)Math.Min(2_000_000L, (long)targetClumps * req.BladesPerClump * vertsPerBlade);
            int initTris = (int)Math.Min(4_000_000L, (long)targetClumps * req.BladesPerClump * trisIdxPerBlade);
            var verts = new List<Vector3>(initVerts);
            var norms = new List<Vector3>(initVerts);
            var uv0s = new List<Vector2>(initVerts);
            var uv1s = new List<Vector2>(initVerts);
            var tris = new List<int>(initTris);

            Vector3 pivotWorld = new Vector3(centerXZ.x, floorBounds.max.y, centerXZ.y);
            int placedClumps = 0;

            try
            {
                for (int gz = 0; gz < gridZ; gz++)
                {
                    if ((gz & 15) == 0 && gridZ > 32)
                        onProgress?.Invoke($"Generating grass ({placedClumps:N0} clumps)...", gz / (float)gridZ);

                    for (int gx = 0; gx < gridX; gx++)
                    {
                        float wx = minX + (gx + (float)rng.NextDouble()) * cellW;
                        float wz = minZ + (gz + (float)rng.NextDouble()) * cellD;

                        float wy = floorBounds.max.y;
                        Vector3 surfaceNormal = Vector3.up;

                        if (floorCol != null)
                        {
                            float rayTop = floorBounds.max.y + 4f;
                            float rayLen = floorBounds.size.y + 8f;
                            if (floorCol.Raycast(new Ray(new Vector3(wx, rayTop, wz), Vector3.down), out RaycastHit hit, rayLen))
                            {
                                wy = hit.point.y;
                                // 保持世界朝上生长，避免在球体或陡坡上变成毛球
                                surfaceNormal = Vector3.up;
                            }
                            else
                            {
                                continue;
                            }
                        }

                        Vector3 clumpPos = new Vector3(wx, wy, wz);

                        if (req.SkipObstacles && IsBlockedByObstacle(clumpPos, req.ObstacleCheckHeight, req.ObstacleClearance, floorCol, previewRoot, keepGo))
                            continue;

                        float baseYaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                        for (int b = 0; b < req.BladesPerClump; b++)
                        {
                            float angle = baseYaw + (b * Mathf.PI * 2f / req.BladesPerClump) + (float)((rng.NextDouble() - 0.5) * 0.65);
                            float dist = req.BladesPerClump == 1 ? 0f : (float)(rng.NextDouble() * req.ClumpRadius);
                            Vector3 bladeRoot = clumpPos + new Vector3(Mathf.Cos(angle) * dist, -0.01f, Mathf.Sin(angle) * dist);
                            Vector3 localRoot = bladeRoot - pivotWorld;

                            float bladeH = Mathf.Lerp(req.BladeHeightMin, req.BladeHeightMax, (float)rng.NextDouble());
                            float bladeW = req.BladeWidth * Mathf.Lerp(0.82f, 1.22f, (float)rng.NextDouble());
                            float lean = bladeH * Mathf.Lerp(0.08f, 0.28f, (float)rng.NextDouble());
                            float seed = (float)rng.NextDouble();

                            AddBladeGeometry(verts, norms, uv0s, uv1s, tris, localRoot, surfaceNormal, angle, bladeH, bladeW, lean, seed, req.Segments);
                        }

                        placedClumps++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (verts.Count == 0)
            {
                return new GrassFieldBuildResult
                {
                    GrassObject = null,
                    Mesh = null,
                    Material = null,
                    PlacedClumps = 0,
                    TriangleCount = 0
                };
            }

            string meshPath = $"{GrassOutputFolder}/M_{SingletonGrassName}.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool isNewMesh = mesh == null;
            if (isNewMesh) mesh = new Mesh();

            mesh.Clear();
            mesh.name = $"M_{SingletonGrassName}";
            mesh.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uv0s);
            mesh.SetUVs(1, uv1s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            Bounds mb = mesh.bounds;
            mb.Expand(new Vector3(1.5f, 1.5f, 1.5f));
            mesh.bounds = mb;

            if (isNewMesh)
                AssetDatabase.CreateAsset(mesh, meshPath);
            else
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }

            Material mat = ResolveGrassMaterial(SingletonGrassName, req.CustomMaterial, windState, targetSurface);

            if (windState.FlowDirTex != null)
                WindFieldBakeService.PushWindGlobals(windState.FlowDirTex, windState.GetActiveWindBounds(targetSurface), windState.BakedBaseDir);

            GameObject go = keepGo != null ? keepGo : new GameObject(SingletonGrassName);
            if (keepGo == null)
                Undo.RegisterCreatedObjectUndo(go, "Create Low-Poly Grass");

            go.name = SingletonGrassName;
            go.transform.SetPositionAndRotation(pivotWorld, Quaternion.identity);
            go.transform.localScale = Vector3.one;

            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();

            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();

            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = req.CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;

            Selection.activeGameObject = go;
            SceneView.RepaintAll();

            return new GrassFieldBuildResult
            {
                GrassObject = go,
                Mesh = mesh,
                Material = mat,
                PlacedClumps = placedClumps,
                TriangleCount = tris.Count / 3
            };
        }

        private static bool IsBlockedByObstacle(
            Vector3 pos,
            float checkHeight,
            float clearance,
            Collider floorCol,
            GameObject previewRoot,
            GameObject grassGo)
        {
            Vector3 probe = pos + Vector3.up * checkHeight;
            Collider[] hits = Physics.OverlapSphere(probe, clearance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider h = hits[i];
                if (h == null || h == floorCol) continue;
                if (previewRoot != null && h.transform.IsChildOf(previewRoot.transform)) continue;
                if (grassGo != null && h.transform.IsChildOf(grassGo.transform)) continue;
                return true;
            }
            return false;
        }

        private static void AddBladeGeometry(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uv0s,
            List<Vector2> uv1s,
            List<int> tris,
            Vector3 root,
            Vector3 upDir,
            float yaw,
            float height,
            float width,
            float lean,
            float seed,
            GrassBladeSegments segs)
        {
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 fwd = new Vector3(-right.z, 0f, right.x);
            Vector3 up = upDir.sqrMagnitude > 1e-4f ? upDir.normalized : Vector3.up;
            Vector3 normal = Vector3.Lerp(fwd, up, 0.72f).normalized;

            int vBase = verts.Count;
            float hw = width * 0.5f;

            if (segs == GrassBladeSegments.OneSeg_1Tri)
            {
                verts.Add(root - right * hw);
                verts.Add(root + right * hw);
                verts.Add(root + up * height + fwd * lean);

                norms.Add(normal);
                norms.Add(normal);
                norms.Add(normal);

                uv0s.Add(new Vector2(0f, 0f));
                uv0s.Add(new Vector2(1f, 0f));
                uv0s.Add(new Vector2(0.5f, 1f));

                uv1s.Add(new Vector2(seed, height));
                uv1s.Add(new Vector2(seed, height));
                uv1s.Add(new Vector2(seed, height));

                tris.Add(vBase);
                tris.Add(vBase + 2);
                tris.Add(vBase + 1);
            }
            else
            {
                float midH = height * 0.52f;
                float midHw = hw * 0.62f;
                Vector3 midCenter = root + up * midH + fwd * (lean * 0.32f);

                verts.Add(root - right * hw);
                verts.Add(root + right * hw);
                verts.Add(midCenter - right * midHw);
                verts.Add(midCenter + right * midHw);
                verts.Add(root + up * height + fwd * lean);

                norms.Add(normal);
                norms.Add(normal);
                norms.Add(normal);
                norms.Add(normal);
                norms.Add(normal);

                uv0s.Add(new Vector2(0f, 0f));
                uv0s.Add(new Vector2(1f, 0f));
                uv0s.Add(new Vector2(0f, 0.52f));
                uv0s.Add(new Vector2(1f, 0.52f));
                uv0s.Add(new Vector2(0.5f, 1f));

                for (int i = 0; i < 5; i++)
                    uv1s.Add(new Vector2(seed, height));

                tris.Add(vBase + 0); tris.Add(vBase + 2); tris.Add(vBase + 1);
                tris.Add(vBase + 1); tris.Add(vBase + 2); tris.Add(vBase + 3);
                tris.Add(vBase + 2); tris.Add(vBase + 4); tris.Add(vBase + 3);
            }
        }

        private static Material ResolveGrassMaterial(
            string safeName,
            Material customMaterial,
            GrassWindLinkState windState,
            Renderer targetSurface)
        {
            if (customMaterial != null)
            {
                ApplyWindPropsToMaterial(customMaterial, windState, targetSurface);
                EditorUtility.SetDirty(customMaterial);
                AssetDatabase.SaveAssetIfDirty(customMaterial);
                return customMaterial;
            }

            string matPath = $"{GrassOutputFolder}/Mat_{safeName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find(GrassShaderName);
                if (shader == null)
                {
                    Debug.LogError($"[udonAtmos] Shader '{GrassShaderName}' not found. Make sure udonAtmos_LowPolyGrass.shader is in the project.");
                    shader = Shader.Find("Standard");
                }
                mat = new Material(shader) { name = $"Mat_{safeName}" };
                ApplyWindPropsToMaterial(mat, windState, targetSurface);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                ApplyWindPropsToMaterial(mat, windState, targetSurface);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }
            return mat;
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