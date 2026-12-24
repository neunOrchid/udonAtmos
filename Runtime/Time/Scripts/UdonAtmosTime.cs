using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace neunOrchid.udonAtmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosTime : UdonSharpBehaviour
    {
        [Header("时间调度")]
        [Range(0f, 1f)]
        [Tooltip("0=午夜, 0.25=日出, 0.5=正午, 0.75=日落")]
        public float timeOfDay = 0.3f;
        [Tooltip("一天总秒数，设为 0 则暂停时间")]
        public float dayLengthSeconds = 120f;
        public float sunTiltAngle = 25f;
        public Light sunLight;

        [Header("当前时段状态（自动计算，只读调试）")]
        public int currentPhaseIndex; // 0=午夜, 1=日出, 2=白天, 3=黄昏
        [Range(0f, 1f)] public float dayFactor;

        // 预设表：(x=最小昼夜权重, y=目标光照强度, z=色温暖度0冷~1暖, w=保留)
        private readonly Vector4[] _phasePresets = new Vector4[]
        {
            new Vector4(0.0f, 0.15f, 0.0f, 0f), // 0: 午夜 (21:00 - 04:30)
            new Vector4(0.5f, 0.75f, 1.0f, 0f), // 1: 日出 (04:30 - 07:30)
            new Vector4(1.0f, 1.25f, 0.2f, 0f), // 2: 白天 (07:30 - 16:30)
            new Vector4(0.4f, 0.65f, 1.0f, 0f), // 3: 黄昏 (16:30 - 21:00)
        };

        private int _idTime;
        private int _idSunDir;
        private int _idMoonDir;
        private Vector4 _currentPhase;

        private void Start()
        {
            _idTime = VRCShader.PropertyToID("_UdonAtmo_Time");
            _idSunDir = VRCShader.PropertyToID("_UdonAtmo_SunDir");
            _idMoonDir = VRCShader.PropertyToID("_UdonAtmo_MoonDir");
            currentPhaseIndex = GetPhaseIndex(timeOfDay);
            _currentPhase = _phasePresets[currentPhaseIndex];
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dayLengthSeconds > 0.001f)
            {
                timeOfDay = Mathf.Repeat(timeOfDay + dt / dayLengthSeconds, 1f);
            }

            // 1. 查表匹配当前时段并平滑插值
            currentPhaseIndex = GetPhaseIndex(timeOfDay);
            _currentPhase = Vector4.Lerp(_currentPhase, _phasePresets[currentPhaseIndex], dt * 0.5f);
            dayFactor = _currentPhase.x;

            // 2. 计算太阳与月亮方向
            float sunRad = (timeOfDay - 0.25f) * Mathf.PI * 2f;
            float tiltRad = sunTiltAngle * Mathf.Deg2Rad;
            Vector3 sunDir = new Vector3(
                Mathf.Cos(sunRad),
                Mathf.Sin(sunRad) * Mathf.Cos(tiltRad),
                Mathf.Sin(sunRad) * Mathf.Sin(tiltRad)
            ).normalized;
            Vector3 moonDir = -sunDir;

            // 3. 驱动可选场景主光源
            if (sunLight != null)
            {
                bool isDay = sunDir.y > -0.05f;
                sunLight.transform.rotation = Quaternion.LookRotation(isDay ? -sunDir : -moonDir);
                sunLight.intensity = _currentPhase.y;
                sunLight.color = Color.Lerp(
                    new Color(0.65f, 0.78f, 1.0f),
                    new Color(1.0f, 0.62f, 0.35f),
                    _currentPhase.z
                );
            }

            // 4. 广播全局变量
            VRCShader.SetGlobalVector(_idTime, new Vector4(timeOfDay, Time.time, dayFactor, currentPhaseIndex));
            VRCShader.SetGlobalVector(_idSunDir, new Vector4(sunDir.x, sunDir.y, sunDir.z, Mathf.Clamp01(sunDir.y + 0.15f)));
            VRCShader.SetGlobalVector(_idMoonDir, new Vector4(moonDir.x, moonDir.y, moonDir.z, Mathf.Clamp01(moonDir.y + 0.15f)));
        }

        private int GetPhaseIndex(float t)
        {
            if (t < 0.1875f || t >= 0.875f) return 0; // 午夜
            if (t < 0.3125f) return 1;                // 日出
            if (t < 0.6875f) return 2;                // 白天
            return 3;                                 // 黄昏
        }
    }
}