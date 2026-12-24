Shader "neunOrchid/udonAtmos/RainStreaks"
{
    Properties
    {
        _RainColor ("Rain Color", Color) = (0.78, 0.86, 0.96, 0.34)
        _Density ("Streak Density", Range(30, 220)) = 110
        _Speed ("Fall Speed", Range(1, 12)) = 4.2
        _StreakLength ("Streak Length", Range(0.15, 0.95)) = 0.65
        _StreakWidth ("Streak Width", Range(0.004, 0.04)) = 0.012
        _WindTiltStrength ("Wind Tilt Strength", Range(0.0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Core/Shaders/udonAtmos_Core.cginc"

            fixed4 _RainColor;
            float _Density;
            float _Speed;
            float _StreakLength;
            float _StreakWidth;
            float _WindTiltStrength;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            // 极细、拉长的雨丝层（带纵向渐隐，避免生硬切头切尾）
            float RainLayer(float2 uv, float scaleX, float scaleY, float speed, float time, float tilt, float widthScale)
            {
                uv.x += uv.y * tilt;
                float2 gv = float2(uv.x * scaleX, uv.y * scaleY);
                float2 id = floor(gv);
                float2 f = frac(gv);

                float rnd = Hash21(id);
                if (rnd < 0.25) return 0.0;

                float dropY = frac(f.y + time * speed * (0.8 + rnd * 0.4) + rnd * 7.13);
                float xPos = lerp(0.15, 0.85, frac(rnd * 17.3));
                float dx = abs(f.x - xPos);

                float w = _StreakWidth * widthScale;
                float lineMask = smoothstep(w, 0.0, dx);

                float len = saturate(_StreakLength);
                float head = smoothstep(0.0, 0.08, dropY);
                float tail = 1.0 - smoothstep(0.08, len, dropY);
                return lineMask * head * tail * (0.55 + rnd * 0.45);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float rain = _UdonAtmo_WeatherState.x;
                if (rain <= 0.001) discard;

                float dayFactor = _UdonAtmo_Time.z;
                float windSpeed = _UdonAtmo_WindParams.x;

                // 1. 读取全局 3D 风向（XZ 平面归一化）
                float2 windXZ = length(_UdonAtmo_WindDir.xz) > 0.001
                    ? normalize(_UdonAtmo_WindDir.xz)
                    : float2(1.0, 0.0);

                // 2. 视线水平方向与右切线
                float3 dir = normalize(i.worldPos - _WorldSpaceCameraPos);
                float2 viewXZ = length(dir.xz) > 0.001 ? normalize(dir.xz) : float2(0.0, 1.0);
                float2 rightXZ = float2(viewXZ.y, -viewXZ.x);

                // 3. 风向投影到当前像素横向：侧风最斜，正逆/正顺风竖直
                float sideWind = dot(windXZ, rightXZ);
                float tilt = clamp(sideWind * windSpeed * _WindTiltStrength, -0.55, 0.55);

                float angle = atan2(dir.x, dir.z) / (2.0 * 3.14159265) + 0.5;
                float2 cylUV = float2(angle * 4.0, dir.y);

                float t = _Time.y;

                // 近 / 中 / 远三层不同密度、速度、粗细，全部跟随真实 3D 风向倾斜
                float rNear = RainLayer(cylUV, _Density * 0.75, 2.2, _Speed * 1.15, t, tilt * 1.05, 1.15) * 0.85;
                float rMid  = RainLayer(cylUV + float2(0.31, 0.17), _Density * 1.25, 3.6, _Speed * 0.85, t, tilt * 0.90, 0.80) * 0.55;
                float rFar  = RainLayer(cylUV + float2(0.67, 0.43), _Density * 2.10, 5.4, _Speed * 0.55, t, tilt * 0.75, 0.55) * 0.32;

                float streak = saturate(rNear + rMid + rFar);
                float vFade = smoothstep(-0.48, -0.08, dir.y) * smoothstep(0.92, 0.25, dir.y);
                float alpha = streak * rain * _RainColor.a * vFade;

                float3 col = _RainColor.rgb * lerp(0.38, 1.0, dayFactor);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}