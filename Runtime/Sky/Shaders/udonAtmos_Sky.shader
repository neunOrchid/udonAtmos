Shader "neunOrchid/udonAtmos/Sky"
{
    Properties
    {
        [Header(Sky Colors)]
        _DayZenith ("Day Zenith", Color) = (0.16, 0.44, 0.88, 1)
        _DayHorizon ("Day Horizon", Color) = (0.62, 0.82, 0.98, 1)
        _SunsetHorizon ("Sunset Horizon", Color) = (1.0, 0.46, 0.20, 1)
        _NightZenith ("Night Zenith", Color) = (0.02, 0.03, 0.08, 1)
        _NightHorizon ("Night Horizon", Color) = (0.07, 0.10, 0.20, 1)
        _OvercastColor ("Overcast / Rain Tint", Color) = (0.38, 0.42, 0.48, 1)
        _GroundTint ("Ground Tint", Color) = (0.18, 0.20, 0.24, 1)

        [Header(Sun and Moon)]
        _SunColor ("Sun Color", Color) = (1.0, 0.93, 0.78, 1)
        _MoonColor ("Moon Color", Color) = (0.78, 0.87, 1.0, 1)
        _SunSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.022

        [Header(Clouds)]
        _CloudScale ("Cloud Scale", Range(0.5, 5.0)) = 1.6
        _CloudSoftness ("Cloud Edge Softness", Range(0.05, 0.5)) = 0.22
        _CloudLightStrength ("Cloud Sun Light", Range(0.0, 2.0)) = 0.9

        [Header(Cloud Sculpt and Style)]
        _CloudWarp ("Cloud Warp", Range(0.0, 2.5)) = 1.35
        _CloudErosion ("Cloud Erosion", Range(0.0, 0.8)) = 0.38
        _CloudStretch ("Cloud Stretch", Range(0.4, 1.8)) = 0.85
        _CloudToonStyle ("Toon / Anime Style", Range(0.0, 1.0)) = 0.0

        [Header(God Rays and Tyndall)]
        _GodRayStrength ("God Ray Strength", Range(0.0, 2.0)) = 0.0
        _GodRaySpread ("God Ray Spread", Range(0.1, 1.0)) = 0.55
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Core/Shaders/udonAtmos_Core.cginc"
            #include "../../Clouds/Shaders/udonAtmos_Clouds.cginc"

            fixed4 _DayZenith;
            fixed4 _DayHorizon;
            fixed4 _SunsetHorizon;
            fixed4 _NightZenith;
            fixed4 _NightHorizon;
            fixed4 _OvercastColor;
            fixed4 _GroundTint;
            fixed4 _SunColor;
            fixed4 _MoonColor;
            float _SunSize;
            float _CloudScale;
            float _CloudSoftness;
            float _CloudLightStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);

                // 判断是否已收到运行时全局协议，未收到时默认回退到晴朗白天，避免进图纯黑
                bool hasGlobalSun = length(_UdonAtmo_SunDir.xyz) > 0.01;
                float3 sunDir = hasGlobalSun ? normalize(_UdonAtmo_SunDir.xyz) : normalize(float3(0.4, 0.5, 0.3));
                float3 moonDir = length(_UdonAtmo_MoonDir.xyz) > 0.01 ? normalize(_UdonAtmo_MoonDir.xyz) : -sunDir;
                float dayFactor = (hasGlobalSun || _UdonAtmo_Time.z > 0.001) ? _UdonAtmo_Time.z : 1.0;

                float rain = _UdonAtmo_WeatherState.x;
                float clouds = _UdonAtmo_WeatherState.z;
                float windTime = (_UdonAtmo_WindParams.w > 0.0001) ? _UdonAtmo_WindParams.w : _Time.y;
                float2 windDir = _UdonAtmo_WindDir.xz;

                // 1. 昼夜天空渐变
                float sunsetWeight = saturate(1.0 - abs(sunDir.y) * 4.2) * saturate(dayFactor + 0.35);
                float3 zenithCol = lerp(_NightZenith.rgb, _DayZenith.rgb, dayFactor);
                float3 horizonCol = lerp(_NightHorizon.rgb, _DayHorizon.rgb, dayFactor);
                horizonCol = lerp(horizonCol, _SunsetHorizon.rgb, sunsetWeight * 0.85);

                float3 skyCol = lerp(horizonCol, zenithCol, pow(up, 0.52));

                // 2. 地平线遮挡权重
                float horizonVis = smoothstep(-0.04, 0.03, dir.y);

                // 3. 太阳与月亮圆盘 + 光晕
                float sunDot = saturate(dot(dir, sunDir));
                float sunDisc = smoothstep(1.0 - _SunSize * 0.018, 1.0 - _SunSize * 0.008, sunDot);
                float sunGlow = pow(sunDot, 20.0) * 0.42 * saturate(sunDir.y + 0.25);
                skyCol += _SunColor.rgb * (sunDisc * 1.5 + sunGlow) * (1.0 - clouds * 0.7) * horizonVis;

                float moonDot = saturate(dot(dir, moonDir));
                float moonDisc = smoothstep(0.9992, 0.9996, moonDot);
                skyCol += _MoonColor.rgb * moonDisc * (1.0 - dayFactor) * (1.0 - clouds * 0.8) * horizonVis;

                // 4. 阴雨/多云压暗
                float overcastFactor = saturate(clouds * 0.55 + rain * 0.35);
                float3 overcastCol = _OvercastColor.rgb * lerp(0.16, 1.0, dayFactor);
                skyCol = lerp(skyCol, overcastCol, overcastFactor * 0.72);

                // 5. 调用独立云层模块（含受光阴影、银边散射、塑形参数与风格切换）
                float4 cloudLayer = UdonAtmos_SampleClouds(
                    dir,
                    sunDir,
                    dayFactor,
                    clouds,
                    overcastFactor,
                    overcastCol,
                    sunsetWeight,
                    _SunsetHorizon.rgb,
                    _SunColor.rgb,
                    windDir,
                    windTime,
                    _CloudScale,
                    _CloudSoftness,
                    _CloudLightStrength
                );
                skyCol = lerp(skyCol, cloudLayer.rgb, cloudLayer.a);

                // 5.5 叠加新海诚风丁达尔光（云缝圣光）
                skyCol += UdonAtmos_SampleGodRays(
                    dir,
                    sunDir,
                    dayFactor,
                    clouds,
                    overcastFactor,
                    sunsetWeight,
                    _SunColor.rgb,
                    windDir,
                    windTime,
                    _CloudScale,
                    _CloudSoftness
                );

                // 6. 地平线以下柔和过渡
                float groundBlend = smoothstep(0.03, -0.18, dir.y);
                float3 groundTarget = lerp(horizonCol * 0.65, _GroundTint.rgb * lerp(0.25, 1.0, dayFactor), saturate(-dir.y * 2.5));
                skyCol = lerp(skyCol, groundTarget, groundBlend);

                return fixed4(skyCol, 1.0);
            }
            ENDCG
        }
    }
}