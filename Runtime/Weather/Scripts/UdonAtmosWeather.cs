using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace neunOrchid.udonAtmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosWeather : UdonSharpBehaviour
    {
        [Header("天气调度")]
        [Tooltip("0=晴天, 1=多云, 2=雨天, 3=雷暴, 4=雪天")]
        public int targetWeatherIndex = 0;
        [Tooltip("天气平滑过渡速度")]
        public float transitionSpeed = 0.25f;

        [Header("当前天气状态（只读调试 / Dashboard 读取）")]
        [Range(0f, 1f)] public float currentRain;
        [Range(0f, 1f)] public float currentSnow;
        [Range(0f, 1f)] public float currentClouds;
        [Range(0f, 1f)] public float currentThunder;
        [Range(0f, 1f)] public float currentWetness;

        // 预设表：(x=降雨, y=降雪, z=云量, w=雷电权重)
        private readonly Vector4[] _weatherPresets = new Vector4[]
        {
            new Vector4(0.00f, 0.00f, 0.10f, 0.0f), // 0: 晴天
            new Vector4(0.00f, 0.00f, 0.65f, 0.0f), // 1: 多云
            new Vector4(0.75f, 0.00f, 0.85f, 0.0f), // 2: 雨天
            new Vector4(1.00f, 0.00f, 0.95f, 1.0f), // 3: 雷暴
            new Vector4(0.00f, 0.80f, 0.75f, 0.0f), // 4: 雪天
        };

        private int _idWeatherState;
        private int _idSurfaceState;
        private Vector4 _currentPreset;

        private void Start()
        {
            _idWeatherState = VRCShader.PropertyToID("_UdonAtmo_WeatherState");
            _idSurfaceState = VRCShader.PropertyToID("_UdonAtmo_SurfaceState");
            int idx = Mathf.Clamp(targetWeatherIndex, 0, _weatherPresets.Length - 1);
            _currentPreset = _weatherPresets[idx];
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // 1. 查表并平滑插值
            int idx = Mathf.Clamp(targetWeatherIndex, 0, _weatherPresets.Length - 1);
            _currentPreset = Vector4.Lerp(_currentPreset, _weatherPresets[idx], dt * transitionSpeed);

            currentRain = _currentPreset.x;
            currentSnow = _currentPreset.y;
            currentClouds = _currentPreset.z;
            currentThunder = _currentPreset.w;

            // 2. 地表湿润度随降雨缓慢上升、停雨缓慢变干
            float targetWetness = currentRain > 0.05f ? 1f : 0f;
            currentWetness = Mathf.MoveTowards(currentWetness, targetWetness, dt * (currentRain > 0.05f ? 0.15f : 0.04f));

            // 3. 广播到全局查表协议
            VRCShader.SetGlobalVector(_idWeatherState, _currentPreset);
            VRCShader.SetGlobalVector(_idSurfaceState, new Vector4(currentWetness, currentWetness * 0.6f, currentSnow, 0f));
        }

        // 方便 Dashboard 按钮直接绑定调用
        public void SetWeatherPreset(int index)
        {
            targetWeatherIndex = Mathf.Clamp(index, 0, _weatherPresets.Length - 1);
        }
    }
}