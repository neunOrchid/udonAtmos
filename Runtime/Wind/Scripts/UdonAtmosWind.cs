using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace neunOrchid.udonAtmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosWind : UdonSharpBehaviour
    {
        [Header("风力调度")]
        [Tooltip("0=无风, 1=微风, 2=和风, 3=大风, 4=狂风")]
        public int targetWindIndex = 1;
        [Tooltip("风力预设与风速切换的线性耗时（秒），0 表示瞬间完成")]
        public float transitionDuration = 2.0f;

        [Header("手动覆盖 / 外部联动")]
        [Range(0f, 360f)]
        public float windAngle = 45f;
        [Tooltip("风向角度线性切换耗时（秒），0 表示瞬间跟手")]
        public float angleTransitionDuration = 0.0f;
        [Tooltip("开启后直接使用下方手动风速，忽略预设表")]
        public bool overrideSpeed = false;
        [Range(0f, 3f)]
        public float manualWindSpeed = 0.6f;

        [Header("当前风力状态（只读调试 / Dashboard 读取）")]
        [Range(0f, 3f)] public float currentWindSpeed;
        [Range(0f, 1f)] public float currentGustStrength;
        public float currentGustFrequency;
        [Range(0f, 360f)] public float currentWindAngle;

        // 预设表：(x=基础风速, y=阵风强度, z=阵风频率, w=启用标志)
        private readonly Vector4[] _windPresets = new Vector4[]
        {
            new Vector4(0.00f, 0.00f, 0.2f, 0f), // 0: 无风
            new Vector4(0.35f, 0.15f, 0.5f, 1f), // 1: 微风
            new Vector4(0.75f, 0.30f, 0.8f, 1f), // 2: 和风
            new Vector4(1.40f, 0.55f, 1.3f, 1f), // 3: 大风
            new Vector4(2.20f, 0.85f, 2.0f, 1f), // 4: 狂风
        };

        private int _idWindDir;
        private int _idWindParams;
        private Vector4 _currentPreset;
        private float _windTime;

        private void Start()
        {
            _idWindDir = VRCShader.PropertyToID("_UdonAtmo_WindDir");
            _idWindParams = VRCShader.PropertyToID("_UdonAtmo_WindParams");
            int idx = Mathf.Clamp(targetWindIndex, 0, _windPresets.Length - 1);
            _currentPreset = _windPresets[idx];
            currentWindSpeed = overrideSpeed ? Mathf.Clamp(manualWindSpeed, 0f, 3f) : _currentPreset.x;
            currentWindAngle = Mathf.Repeat(windAngle, 360f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // 1. 查表并线性匀速切换
            int idx = Mathf.Clamp(targetWindIndex, 0, _windPresets.Length - 1);
            Vector4 targetPreset = _windPresets[idx];
            if (transitionDuration <= 0.001f)
            {
                _currentPreset = targetPreset;
            }
            else
            {
                _currentPreset = Vector4.MoveTowards(_currentPreset, targetPreset, dt / transitionDuration);
            }

            float targetSpeed = overrideSpeed ? Mathf.Clamp(manualWindSpeed, 0f, 3f) : _currentPreset.x;
            if (transitionDuration <= 0.001f)
            {
                currentWindSpeed = targetSpeed;
            }
            else
            {
                currentWindSpeed = Mathf.MoveTowards(currentWindSpeed, targetSpeed, (3f / transitionDuration) * dt);
            }

            float targetAngle = Mathf.Repeat(windAngle, 360f);
            if (angleTransitionDuration <= 0.001f)
            {
                currentWindAngle = targetAngle;
            }
            else
            {
                currentWindAngle = Mathf.Repeat(
                    Mathf.MoveTowardsAngle(currentWindAngle, targetAngle, (360f / angleTransitionDuration) * dt),
                    360f
                );
            }

            currentGustStrength = _currentPreset.y;
            currentGustFrequency = _currentPreset.z;

            // 2. 累加风场时间并计算水平方向
            _windTime += dt * (0.5f + currentWindSpeed);
            float rad = currentWindAngle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)).normalized;

            // 3. 广播到全局查表协议
            VRCShader.SetGlobalVector(_idWindDir, new Vector4(dir.x, 0f, dir.z, currentWindSpeed));
            VRCShader.SetGlobalVector(_idWindParams, new Vector4(currentGustStrength, currentGustFrequency, _currentPreset.w, _windTime));
        }

        // 方便 Dashboard 按钮直接绑定调用
        public void SetWindPreset(int index)
        {
            overrideSpeed = false;
            targetWindIndex = Mathf.Clamp(index, 0, _windPresets.Length - 1);
        }
    }
}