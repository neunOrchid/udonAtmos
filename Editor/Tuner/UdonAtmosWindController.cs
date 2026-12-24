#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public sealed class UdonAtmosWindController
    {
        private static readonly int ID_WindDir      = Shader.PropertyToID("_UdonAtmo_WindDir");
        private static readonly int ID_WindParams   = Shader.PropertyToID("_UdonAtmo_WindParams");
        private static readonly int ID_FlowDirTex   = Shader.PropertyToID("_UdonAtmo_FlowDirTex");
        private static readonly int ID_BakedWindDir = Shader.PropertyToID("_UdonAtmo_BakedWindDir");
        private static readonly int ID_HasFlowMap   = Shader.PropertyToID("_UdonAtmo_HasFlowMap");

        private const float ZeroEps = 0.001f;

        private Texture2D[] _cachedFlowMaps;
        private int _cachedCount;
        private int _lastSyncedBucket = -1;

        private float _activeAngle;
        private float _activeSpeed;

        private float _windTimeAccum;
        private Vector2 _windOffsetXZ;

        public bool IsShifting => false;
        public float ActiveSpeed => _activeSpeed;
        public float ActiveAngle => _activeAngle;

        public void Reset(float initialAngle, float initialSpeed)
        {
            _activeAngle = initialAngle;
            _activeSpeed = Mathf.Max(0f, initialSpeed);
            _lastSyncedBucket = -1;
            RefreshCache();
            SyncFlowMap(_activeAngle, force: true);
            PushShaderGlobals();
        }

        public void RefreshCache()
        {
            string dir = WindFieldBakeService.OutputFolder;

            var list8 = new Texture2D[8];
            int hit8 = 0;
            for (int i = 0; i < 8; i++)
            {
                int deg = i * 45;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_UdonAtmos_WindFlowDir_{deg:000}.png");
                list8[i] = tex;
                if (tex != null) hit8++;
            }
            if (hit8 == 8)
            {
                _cachedFlowMaps = list8;
                _cachedCount = 8;
                return;
            }

            var list4 = new Texture2D[4];
            int hit4 = 0;
            for (int i = 0; i < 4; i++)
            {
                int deg = i * 90;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_UdonAtmos_WindFlowDir_{deg:000}.png");
                list4[i] = tex;
                if (tex != null) hit4++;
            }
            if (hit4 == 4)
            {
                _cachedFlowMaps = list4;
                _cachedCount = 4;
                return;
            }

            _cachedFlowMaps = null;
            _cachedCount = 0;
        }

        public void SetTarget(float angleDeg, float speed)
        {
            _activeAngle = angleDeg;
            _activeSpeed = Mathf.Max(0f, speed);
            SyncFlowMap(_activeAngle);
            PushShaderGlobals();
        }

        public bool Tick(float dt, bool animateWind)
        {
            if (!animateWind)
                return false;

            if (_activeSpeed > ZeroEps)
            {
                float windRad = _activeAngle * Mathf.Deg2Rad;
                Vector2 windDir = new Vector2(Mathf.Cos(windRad), Mathf.Sin(windRad));
                _windTimeAccum += dt * _activeSpeed;
                _windOffsetXZ += windDir * (dt * _activeSpeed * 0.04f);
            }

            PushShaderGlobals();
            return true;
        }

        public void PushShaderGlobals()
        {
            float windRad = _activeAngle * Mathf.Deg2Rad;
            Vector2 windDir = new Vector2(Mathf.Cos(windRad), Mathf.Sin(windRad));
            float outSpeed = _activeSpeed <= ZeroEps ? 0f : _activeSpeed;

            Shader.SetGlobalVector(ID_WindDir, new Vector4(windDir.x, 0f, windDir.y, outSpeed));
            Shader.SetGlobalVector(ID_WindParams, new Vector4(outSpeed, _windOffsetXZ.x, _windOffsetXZ.y, _windTimeAccum));
        }

        public void SyncFlowMap(float angleDeg, bool force = false)
        {
            if (_cachedFlowMaps == null || _cachedCount == 0)
                RefreshCache();
            if (_cachedFlowMaps == null || _cachedCount == 0)
            {
                Shader.SetGlobalFloat(ID_HasFlowMap, 0f);
                return;
            }

            float step = 360f / _cachedCount;
            float norm = ((angleDeg % 360f) + 360f) % 360f;
            int bucket = Mathf.RoundToInt(norm / step) % _cachedCount;

            if (!force && bucket == _lastSyncedBucket) return;
            _lastSyncedBucket = bucket;

            Texture2D tex = _cachedFlowMaps[bucket];
            if (tex == null) return;

            float snappedRad = (bucket * step) * Mathf.Deg2Rad;
            Vector2 bakedDir = new Vector2(Mathf.Cos(snappedRad), Mathf.Sin(snappedRad)).normalized;

            Shader.SetGlobalTexture(ID_FlowDirTex, tex);
            Shader.SetGlobalVector(ID_BakedWindDir, new Vector4(bakedDir.x, bakedDir.y, 0f, 1f));
            Shader.SetGlobalFloat(ID_HasFlowMap, 1f);

            GameObject previewRoot = GameObject.Find(WindFieldBakeService.PreviewRootName);
            if (previewRoot != null)
            {
                Transform plane = previewRoot.transform.Find(WindFieldBakeService.PreviewPlaneName);
                if (plane != null)
                {
                    var mr = plane.GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_FlowDirTex"))
                        mr.sharedMaterial.SetTexture("_FlowDirTex", tex);
                }
            }
        }
    }
}
#endif