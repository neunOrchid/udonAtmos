using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace neunOrchid.udonAtmos.Runtime
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosDramaRunner : UdonSharpBehaviour
    {
        [Header("Timeline Config")]
        public bool loop = true;
        public bool autoPlay = true;
        public bool syncToServerTime = false;
        public float[] dayDurations = new float[] { 120f };

        [Header("Flattened Keyframes (Global Hours = dayIndex * 24 + hour)")]
        public float[] keyGlobalHours = new float[0];
        public float[] keySunAzimuth = new float[0];
        public float[] keyClouds = new float[0];
        public float[] keyRain = new float[0];
        public float[] keyWetness = new float[0];
        public float[] keyWindAngle = new float[0];
        public float[] keyWindSpeed = new float[0];
        public float[] keyCloudScale = new float[0];
        public float[] keyCloudSoftness = new float[0];
        public float[] keyCloudLightStrength = new float[0];

        [Header("Optional Target Materials")]
        public Material skyMaterial;

        private static readonly int ID_WindDir = Shader.PropertyToID("_UdonAtmo_WindDir");
        private static readonly int ID_WindParams = Shader.PropertyToID("_UdonAtmo_WindParams");
        private static readonly int ID_SunAzimuth = Shader.PropertyToID("_UdonAtmo_SunAzimuth");
        private static readonly int ID_Clouds = Shader.PropertyToID("_UdonAtmo_Clouds");
        private static readonly int ID_Rain = Shader.PropertyToID("_UdonAtmo_Rain");
        private static readonly int ID_Wetness = Shader.PropertyToID("_UdonAtmo_Wetness");
        private static readonly int ID_Hour = Shader.PropertyToID("_UdonAtmo_Hour");

        private static readonly int ID_CloudScale = Shader.PropertyToID("_CloudScale");
        private static readonly int ID_CloudSoftness = Shader.PropertyToID("_CloudSoftness");
        private static readonly int ID_CloudLightStrength = Shader.PropertyToID("_CloudLightStrength");

        private int _dayIndex = 0;
        private float _hour = 12f;
        private float _windTimeAccum = 0f;
        private Vector2 _windOffsetXZ = Vector2.zero;
        private bool _playing = false;

        private void Start()
        {
            _playing = autoPlay;
            EvaluateAt(0, _hour);
        }

        private void Update()
        {
            if (!_playing) return;

            int dayCount = (dayDurations != null && dayDurations.Length > 0) ? dayDurations.Length : 1;
            float dt = Time.deltaTime;

            if (syncToServerTime && Networking.IsMaster)
            {
                double serverSec = Networking.GetServerTimeInSeconds();
                ComputeDayAndHourFromElapsed(serverSec, dayCount, out _dayIndex, out _hour);
            }
            else
            {
                float dur = Mathf.Max(1f, dayDurations[Mathf.Clamp(_dayIndex, 0, dayCount - 1)]);
                _hour += dt * (24f / dur);

                if (_hour >= 24f)
                {
                    if (_dayIndex + 1 < dayCount)
                    {
                        _hour -= 24f;
                        _dayIndex++;
                    }
                    else if (loop)
                    {
                        _hour -= 24f;
                        _dayIndex = 0;
                    }
                    else
                    {
                        _hour = 24f;
                        _playing = false;
                    }
                }
            }

            EvaluateAt(_dayIndex, _hour);
        }

        private void ComputeDayAndHourFromElapsed(double elapsedSec, int dayCount, out int outDay, out float outHour)
        {
            double totalCycleSec = 0.0;
            for (int i = 0; i < dayCount; i++)
                totalCycleSec += Mathf.Max(1f, dayDurations[i]);

            if (totalCycleSec <= 0.001)
            {
                outDay = 0;
                outHour = 12f;
                return;
            }

            double t = elapsedSec % totalCycleSec;
            if (t < 0.0) t += totalCycleSec;

            for (int i = 0; i < dayCount; i++)
            {
                double dSec = Mathf.Max(1f, dayDurations[i]);
                if (t < dSec || i == dayCount - 1)
                {
                    outDay = i;
                    outHour = (float)((t / dSec) * 24.0);
                    return;
                }
                t -= dSec;
            }

            outDay = 0;
            outHour = 0f;
        }

        private void EvaluateAt(int dayIdx, float hour)
        {
            int count = (keyGlobalHours != null) ? keyGlobalHours.Length : 0;
            int dayCount = (dayDurations != null && dayDurations.Length > 0) ? dayDurations.Length : 1;

            float curWindAngle = 45f;
            float curWindSpeed = 1f;
            float curSunAz = 35f;
            float curClouds = 0.48f;
            float curRain = 0f;
            float curWet = 0f;
            float curCloudScale = 1.6f;
            float curCloudSoft = 0.22f;
            float curCloudLight = 0.9f;

            if (count == 1)
            {
                curSunAz = keySunAzimuth[0];
                curClouds = keyClouds[0];
                curRain = keyRain[0];
                curWet = keyWetness[0];
                curWindAngle = keyWindAngle[0];
                curWindSpeed = keyWindSpeed[0];
                curCloudScale = keyCloudScale[0];
                curCloudSoft = keyCloudSoftness[0];
                curCloudLight = keyCloudLightStrength[0];
            }
            else if (count > 1)
            {
                float totalHours = dayCount * 24f;
                float curGH = dayIdx * 24f + Mathf.Clamp(hour, 0f, 24f);

                int prevIdx = -1;
                float prevH = 0f;
                int nextIdx = -1;
                float nextH = 0f;

                int firstIdx = 0;
                float firstH = keyGlobalHours[0];
                int lastIdx = 0;
                float lastH = keyGlobalHours[0];

                for (int i = 0; i < count; i++)
                {
                    float gh = keyGlobalHours[i];
                    if (gh < firstH) { firstH = gh; firstIdx = i; }
                    if (gh > lastH) { lastH = gh; lastIdx = i; }

                    if (gh <= curGH && (prevIdx < 0 || gh >= prevH))
                    {
                        prevIdx = i;
                        prevH = gh;
                    }
                    if (gh > curGH && (nextIdx < 0 || gh < nextH))
                    {
                        nextIdx = i;
                        nextH = gh;
                    }
                }

                if (prevIdx < 0)
                {
                    if (loop) { prevIdx = lastIdx; prevH = lastH - totalHours; }
                    else { prevIdx = firstIdx; nextIdx = firstIdx; prevH = 0f; nextH = 1f; }
                }

                if (nextIdx < 0)
                {
                    if (loop) { nextIdx = firstIdx; nextH = firstH + totalHours; }
                    else { prevIdx = lastIdx; nextIdx = lastIdx; prevH = 0f; nextH = 1f; }
                }

                float t = (prevIdx == nextIdx) ? 0f : Mathf.Clamp01((curGH - prevH) / Mathf.Max(0.0001f, nextH - prevH));

                curSunAz = Mathf.LerpAngle(keySunAzimuth[prevIdx], keySunAzimuth[nextIdx], t);
                curClouds = Mathf.Lerp(keyClouds[prevIdx], keyClouds[nextIdx], t);
                curRain = Mathf.Lerp(keyRain[prevIdx], keyRain[nextIdx], t);
                curWet = Mathf.Lerp(keyWetness[prevIdx], keyWetness[nextIdx], t);
                curWindAngle = Mathf.LerpAngle(keyWindAngle[prevIdx], keyWindAngle[nextIdx], t);
                curWindSpeed = Mathf.Lerp(keyWindSpeed[prevIdx], keyWindSpeed[nextIdx], t);
                curCloudScale = Mathf.Lerp(keyCloudScale[prevIdx], keyCloudScale[nextIdx], t);
                curCloudSoft = Mathf.Lerp(keyCloudSoftness[prevIdx], keyCloudSoftness[nextIdx], t);
                curCloudLight = Mathf.Lerp(keyCloudLightStrength[prevIdx], keyCloudLightStrength[nextIdx], t);
            }

            float dt = Time.deltaTime;
            float rad = curWindAngle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            if (curWindSpeed > 0.001f && _playing)
            {
                _windTimeAccum += dt * curWindSpeed;
                _windOffsetXZ += dir * (dt * curWindSpeed * 0.04f);
            }

            VRCShader.SetGlobalVector(ID_WindDir, new Vector4(dir.x, 0f, dir.y, curWindSpeed));
            VRCShader.SetGlobalVector(ID_WindParams, new Vector4(curWindSpeed, _windOffsetXZ.x, _windOffsetXZ.y, _windTimeAccum));
            VRCShader.SetGlobalFloat(ID_SunAzimuth, curSunAz);
            VRCShader.SetGlobalFloat(ID_Clouds, curClouds);
            VRCShader.SetGlobalFloat(ID_Rain, curRain);
            VRCShader.SetGlobalFloat(ID_Wetness, curWet);
            VRCShader.SetGlobalFloat(ID_Hour, hour);

            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty(ID_CloudScale)) skyMaterial.SetFloat(ID_CloudScale, curCloudScale);
                if (skyMaterial.HasProperty(ID_CloudSoftness)) skyMaterial.SetFloat(ID_CloudSoftness, curCloudSoft);
                if (skyMaterial.HasProperty(ID_CloudLightStrength)) skyMaterial.SetFloat(ID_CloudLightStrength, curCloudLight);
            }
        }
    }
}