Shader "neunOrchid/udonAtmos/LowPolyGrass"
{
    Properties
    {
        [Header(Colors)]
        _BaseColor ("Root Color", Color) = (0.10, 0.22, 0.09, 1.0)
        _TipColor ("Tip Color", Color) = (0.46, 0.72, 0.24, 1.0)
        _DryColor ("Dry / Patch Tint", Color) = (0.58, 0.54, 0.24, 1.0)
        _GustColor ("Gust Sheen Tint", Color) = (0.52, 0.42, 0.08, 1.0)
        _ColorVariation ("Blade Color Variation", Range(0.0, 0.6)) = 0.28
        _PatchScale ("Macro Patch Scale", Range(0.02, 0.5)) = 0.11
        _PatchContrast ("Macro Patch Contrast", Range(0.0, 1.0)) = 0.55
        _DryAmount ("Dry Patch Amount", Range(0.0, 0.8)) = 0.22
        _WindColorShift ("Wind Strength Tint", Range(0.0, 0.5)) = 0.22

        [Header(Wind Source Mode)]
        [Enum(Baked Flow Only,0,Baked with Global Fallback,1,Global Wind Only,2,Manual Direction,3)] _WindMode ("Wind Source Mode", Float) = 0
        _ManualWindAngle ("Manual Wind Angle (deg)", Range(0.0, 360.0)) = 45.0
        _ManualWindStrength ("Manual Wind Strength", Range(0.0, 1.0)) = 0.75
        _GlobalWindStrength ("Global Wind Strength", Range(0.0, 1.0)) = 0.75
        _AutoSyncGlobal ("Auto Sync Global Flow Map", Range(0.0, 1.0)) = 1.0
        _FlowDirTex ("Baked Flow Dir (RG=Dir, B=Strength, A=Mask)", 2D) = "gray" {}
        _WindBounds ("Wind Bounds (XY=MinXZ, ZW=SizeXZ)", Vector) = (-25, -25, 50, 50)
        _BakedBaseDir ("Baked Wave Base Dir (XY)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _UseGlobalSpeed ("Multiply by Global Wind Speed", Range(0.0, 1.0)) = 1.0

        [Header(Directional Gust Motion)]
        _StrengthContrast ("Regional Strength Contrast", Range(0.5, 3.5)) = 1.0
        _Force5Speed ("Force 5 Reference Speed", Range(0.5, 6.0)) = 2.0
        _WindDamping ("Stop / Gust Damping", Range(0.5, 12.0)) = 3.5
        _BaseBend ("Steady Breeze Lean", Range(0.0, 8.0)) = 1.20
        _GustBend ("Gust Flatten Force", Range(0.0, 12.0)) = 2.40
        _GustSharpness ("Gust Burst Sharpness", Range(1.0, 5.0)) = 1.8
        _MaxBendAngle ("Max Flatten Angle (deg)", Range(15.0, 86.0)) = 86.0
        _GustSpeed ("Gust Travel Speed", Range(0.1, 6.0)) = 1.85
        _GustScale ("Gust Wave Scale", Range(0.05, 1.5)) = 0.28
        _FlutterAmp ("Calm Breeze Flutter (m)", Range(0.0, 0.2)) = 0.01

        [Header(Directional Shading and Debug)]
        _NormalUpBias ("Rest Upward Normal Bias", Range(0.0, 1.0)) = 0.78
        _BendNormalFollow ("Bend Normal Tilt", Range(0.0, 1.0)) = 0.45
        [Enum(Normal Grass,0,Wind Dir,1,Wind Strength,2)] _DebugView ("Debug View", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _FlowDirTex;
        sampler2D _UdonAtmo_FlowDirTex;
        float _WindMode;
        float _ManualWindAngle;
        float _ManualWindStrength;
        float _GlobalWindStrength;
        float _AutoSyncGlobal;
        float _UdonAtmo_HasFlowMap;
        float4 _WindBounds;
        float4 _UdonAtmo_WindBounds;
        float4 _BakedBaseDir;
        float4 _UdonAtmo_BakedWindDir;
        float _UseGlobalSpeed;

        float _StrengthContrast;
        float _Force5Speed;
        float _WindDamping;
        float _BaseBend;
        float _GustBend;
        float _GustSharpness;
        float _MaxBendAngle;
        float _GustSpeed;
        float _GustScale;
        float _FlutterAmp;

        float4 _UdonAtmo_WindDir;
        float4 _UdonAtmo_WindParams;

        float Hash21(float2 p)
        {
            p = frac(p * float2(127.1, 311.7));
            p += dot(p, p + 34.23);
            return frac(p.x * p.y);
        }

        float ValueNoise2D(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(
                lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                f.y
            );
        }

        float3 ComputeWindOffset(
            float3 worldPos,
            float h,
            float seed,
            float bladeH,
            out float outGust,
            out float outEffStr,
            out float2 outDirXZ,
            out float outStatus,
            out float outBendAngle)
        {
            float2 globalDirRaw = _UdonAtmo_WindDir.xz;
            float gLen = length(globalDirRaw);
            float2 globalDir = (gLen > 0.001) ? (globalDirRaw / gLen) : float2(1.0, 0.0);

            float2 dirXZ = float2(0.0, 1.0);
            float2 waveDir = dirXZ;
            float rawStr = 0.0;
            outStatus = 0.0;

            if (_WindMode > 2.5)
            {
                float mRad = radians(_ManualWindAngle);
                dirXZ = float2(cos(mRad), sin(mRad));
                waveDir = dirXZ;
                rawStr = saturate(_ManualWindStrength);
                outStatus = 4.0;
            }
            else if (_WindMode > 1.5)
            {
                dirXZ = globalDir;
                waveDir = globalDir;
                rawStr = saturate(_GlobalWindStrength);
                outStatus = 4.0;
            }
            else
            {
                bool allowFallback = (_WindMode > 0.5);

                float hasGlobalBounds = step(0.01, _UdonAtmo_WindBounds.z) * step(0.01, _UdonAtmo_WindBounds.w);
                float pickGlobal = step(0.5, _AutoSyncGlobal) * step(0.5, _UdonAtmo_HasFlowMap) * hasGlobalBounds;
                float4 activeBounds = (pickGlobal > 0.5) ? _UdonAtmo_WindBounds : _WindBounds;

                float2 windUV = (worldPos.xz - activeBounds.xy) / max(activeBounds.zw, float2(0.001, 0.001));
                bool inBounds = (windUV.x >= 0.0 && windUV.x <= 1.0 && windUV.y >= 0.0 && windUV.y <= 1.0);

                bool validBaked = false;
                float failStatus = 1.0;

                if (inBounds)
                {
                    float4 flowSample;
                    float2 waveDirRaw;
                    if (pickGlobal > 0.5)
                    {
                        flowSample = tex2Dlod(_UdonAtmo_FlowDirTex, float4(windUV, 0.0, 0.0));
                        waveDirRaw = _UdonAtmo_BakedWindDir.xy;
                    }
                    else
                    {
                        flowSample = tex2Dlod(_FlowDirTex, float4(windUV, 0.0, 0.0));
                        waveDirRaw = _BakedBaseDir.xy;
                    }

                    if (flowSample.a < 0.05)
                    {
                        failStatus = 3.0;
                    }
                    else
                    {
                        float2 decoded = flowSample.rg * 2.0 - 1.0;
                        float dLen = length(decoded);
                        if (dLen < 0.05)
                        {
                            failStatus = 2.0;
                        }
                        else
                        {
                            dirXZ = decoded / dLen;
                            rawStr = saturate(flowSample.b);
                            float wLen = length(waveDirRaw);
                            waveDir = (wLen > 0.05) ? (waveDirRaw / wLen) : dirXZ;
                            validBaked = true;
                            outStatus = 0.0;
                        }
                    }
                }

                if (!validBaked)
                {
                    if (allowFallback && failStatus < 2.5)
                    {
                        dirXZ = globalDir;
                        waveDir = globalDir;
                        rawStr = saturate(_GlobalWindStrength);
                        outStatus = 4.0;
                    }
                    else
                    {
                        outGust = 0.0;
                        outEffStr = 0.0;
                        outDirXZ = float2(0.0, 1.0);
                        outStatus = failStatus;
                        outBendAngle = 0.0;
                        return float3(0.0, 0.0, 0.0);
                    }
                }
            }

            float effStr = pow(max(rawStr, 1e-4), _StrengthContrast);

            float windTime = (_UdonAtmo_WindParams.w > 0.0001) ? _UdonAtmo_WindParams.w : _Time.y;
            float liveSpd = max(_UdonAtmo_WindDir.w, 0.0);
            float globalSpd = (_WindMode > 1.5 && _WindMode < 2.5) ? liveSpd : lerp(1.0, liveSpd, _UseGlobalSpeed);

            // 停风阻尼：不再在 globalSpd <= 0.0001 时硬断，利用 _WindParams.x 做余波衰减
            float paramSpd = max(_UdonAtmo_WindParams.x, 0.0);
            float dampRate = max(_WindDamping, 0.5);
            float tailFactor = saturate(paramSpd / max(_Force5Speed * 0.5, 0.25)) * exp(-dampRate * 0.12);
            float dampGate = smoothstep(0.0, 0.12, globalSpd + tailFactor * 0.15);
            float effectiveSpd = max(globalSpd, tailFactor * 0.08) * dampGate;

            if (effectiveSpd <= 0.0005)
            {
                outGust = 0.0;
                outEffStr = 0.0;
                outDirXZ = dirXZ;
                outBendAngle = 0.0;
                return float3(0.0, 0.0, 0.0);
            }

            float alignDot = saturate(dot(dirXZ, waveDir) * 0.5 + 0.5);
            float2 flowWaveDir = normalize(lerp(waveDir, dirXZ, lerp(0.55, 0.92, alignDot)));
            float2 flowCrossDir = float2(-flowWaveDir.y, flowWaveDir.x);

            float advect = (_UdonAtmo_WindParams.w > 0.0001)
                ? (_UdonAtmo_WindParams.w * _GustSpeed * 0.24)
                : (_Time.y * _GustSpeed * 0.24 * effectiveSpd);

            float2 advPosMain = worldPos.xz - flowWaveDir * (advect * 8.5);
            float2 advPosSub  = worldPos.xz - flowWaveDir * (advect * 13.5);

            float2 pMain = float2(
                dot(advPosMain, flowWaveDir)  * _GustScale * 0.18,
                dot(advPosMain, flowCrossDir) * _GustScale * 0.55
            );
            float2 pSub = float2(
                dot(advPosSub, flowWaveDir)  * _GustScale * 0.42 + 19.3,
                dot(advPosSub, flowCrossDir) * _GustScale * 0.95 + 7.1
            );

            float warpX = ValueNoise2D(pMain * 0.8 + float2(3.7, 11.2)) - 0.5;
            float warpY = ValueNoise2D(pMain * 0.8 + float2(23.1, 5.4)) - 0.5;
            pMain += float2(warpX, warpY) * 0.65;

            float nMain = ValueNoise2D(pMain);
            float nSub  = ValueNoise2D(pSub);
            float rawGust = nMain * 0.72 + nSub * 0.28;

            float sharpT = saturate((_GustSharpness - 1.0) / 4.0);
            float edgeLow  = lerp(0.28, 0.52, sharpT);
            float edgeHigh = lerp(0.88, 0.78, sharpT);
            float gustPacket = smoothstep(edgeLow, edgeHigh, rawGust);
            gustPacket = pow(gustPacket, lerp(1.0, 1.8, sharpT));

            // 将原 1x 风速的弯曲曲率平移对齐到 5 级风（_Force5Speed）
            float f5Spd = max(_Force5Speed, 0.01);
            float speedScale = saturate(effectiveSpd / f5Spd);
            float overScale = max(1.0, effectiveSpd / f5Spd);
            float mappedSpd = lerp(0.25, 1.05, pow(speedScale, 1.15)) * overScale * dampGate;

            float highZone = smoothstep(0.35, 0.90, saturate(effStr));
            float zoneBoost = 1.0 + highZone * 0.45;

            float baseLean = _BaseBend * (0.28 + 0.72 * effStr) * zoneBoost;
            float gustForce = gustPacket * _GustBend * (0.30 + 0.70 * effStr) * (1.0 + highZone * 0.35);
            float bladeStiff = lerp(0.90, 1.10, seed);
            float totalForce = (baseLean + gustForce) * mappedSpd * bladeStiff;

            float maxRad = radians(clamp(_MaxBendAngle, 15.0, 86.0));
            float theta = maxRad * (1.0 - exp(-totalForce * 0.62));
            float gustNorm = saturate(theta / max(maxRad, 1e-4));

            float bendExp = lerp(1.32, 1.08, saturate(gustNorm * 0.75));
            float bendCurve = pow(saturate(h), bendExp);

            float sweepMult = lerp(1.0, 1.18, gustNorm);
            float dLean = bendCurve * sin(theta) * sweepMult;

            float flattenY = lerp(0.90, 0.95, gustNorm);
            float yLean = h - bendCurve * (1.0 - cos(theta)) * flattenY;

            float calmMask = saturate(1.0 - gustNorm * 1.65);
            calmMask *= calmMask;
            float2 perpXZ = float2(-dirXZ.y, dirXZ.x);
            float flutter = sin(windTime * 2.1 + seed * 19.31 + dot(worldPos.xz, perpXZ) * 1.1)
                          * _FlutterAmp * calmMask * saturate(rawStr * 1.2) * saturate(effectiveSpd * 2.0);

            float safeBladeH = max(bladeH, 0.05);
            float2 horiz = dirXZ * (safeBladeH * dLean) + perpXZ * (flutter * h * h);
            float deltaY = safeBladeH * (yLean - h);

            outGust = gustPacket * saturate(effectiveSpd * 2.0) * dampGate;
            outEffStr = effStr * dampGate;
            outDirXZ = dirXZ;
            outBendAngle = theta;
            return float3(horiz.x, deltaY, horiz.y);
        }
        ENDCG

        Pass
        {
            Name "ForwardBase"
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog

            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _BaseColor;
            fixed4 _TipColor;
            fixed4 _DryColor;
            fixed4 _GustColor;
            float _ColorVariation;
            float _PatchScale;
            float _PatchContrast;
            float _DryAmount;
            float _WindColorShift;
            float _NormalUpBias;
            float _BendNormalFollow;
            float _DebugView;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                float2 uv1    : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos         : SV_POSITION;
                float4 data        : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos    : TEXCOORD2;
                float4 flowDebug   : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                SHADOW_COORDS(5)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 baseWorldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float gust, effStr, status, bendAngle;
                float2 dirXZ;
                float3 dispWorld = ComputeWindOffset(
                    baseWorldPos, v.uv.y, v.uv1.x, v.uv1.y,
                    gust, effStr, dirXZ, status, bendAngle);
                float3 finalWorldPos = baseWorldPos + dispWorld;

                o.pos = UnityWorldToClipPos(finalWorldPos);
                o.worldPos = finalWorldPos;

                float bendAtV = bendAngle * v.uv.y * 0.7;
                float3 bentNormal = normalize(float3(
                    -dirXZ.x * sin(bendAtV),
                     cos(bendAtV),
                    -dirXZ.y * sin(bendAtV)
                ));
                float3 restNormal = normalize(lerp(UnityObjectToWorldNormal(v.normal), float3(0.0, 1.0, 0.0), _NormalUpBias));
                o.worldNormal = normalize(lerp(restNormal, bentNormal, _BendNormalFollow * v.uv.y * 0.6));

                o.data = float4(v.uv.y, v.uv1.x, gust, effStr);
                o.flowDebug = float4(dirXZ.x, dirXZ.y, status, bendAngle);

                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float h = i.data.x;
                float seed = i.data.y;
                float gust = i.data.z;
                float effStr = i.data.w;

                float2 dirXZ = i.flowDebug.xy;
                float dLen = length(dirXZ);
                dirXZ = (dLen > 1e-4) ? (dirXZ / dLen) : float2(0.0, 1.0);
                float status = i.flowDebug.z;

                if (_DebugView > 0.5)
                {
                    if (status > 0.5 && status < 3.5)
                    {
                        if (status > 2.5) return fixed4(0.18, 0.18, 0.18, 1.0);
                        if (status > 1.5) return fixed4(1.00, 0.00, 1.00, 1.0);
                        return fixed4(1.00, 0.12, 0.12, 1.0);
                    }

                    if (_DebugView > 1.5)
                    {
                        float3 cLow = float3(0.10, 0.25, 0.65);
                        float3 cMid = float3(0.18, 0.78, 0.62);
                        float3 cHigh = float3(0.98, 0.80, 0.20);
                        float3 strCol = (effStr < 0.5)
                            ? lerp(cLow, cMid, effStr * 2.0)
                            : lerp(cMid, cHigh, (effStr - 0.5) * 2.0);
                        return fixed4(strCol, 1.0);
                    }
                    else
                    {
                        return fixed4(dirXZ.x * 0.5 + 0.5, dirXZ.y * 0.5 + 0.5, 0.25 + effStr * 0.75, 1.0);
                    }
                }

                float2 patchUV = i.worldPos.xz * _PatchScale;
                float macroNoise = ValueNoise2D(patchUV) * 0.65 + ValueNoise2D(patchUV * 2.13 + 17.3) * 0.35;
                float dryNoise = ValueNoise2D(i.worldPos.xz * (_PatchScale * 0.72) + 43.9);

                float3 bladeCol = lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(0.05, 0.95, h));
                float varShift = (seed - 0.5) * 2.0 * _ColorVariation;
                bladeCol *= saturate(1.0 + varShift);

                float hueShift = (seed - 0.5) * 0.14 + (macroNoise - 0.5) * 0.12;
                bladeCol.r *= 1.0 + hueShift;
                bladeCol.b *= 1.0 - hueShift * 0.65;

                float patchFactor = lerp(1.0, lerp(0.62, 1.28, macroNoise), _PatchContrast);
                float dryMask = smoothstep(0.58, 0.92, dryNoise) * _DryAmount * smoothstep(0.15, 1.0, h);
                float3 albedo = lerp(bladeCol * patchFactor, _DryColor.rgb, dryMask);

                // 全程连续过渡：不用窄阈值做“开关”，微风阶段几乎不跳色，随倒伏角缓慢晕开
                float maxRad = radians(max(_MaxBendAngle, 15.0));
                float bendNorm = saturate(i.flowDebug.w / max(maxRad, 1e-4));
                float windPresence = bendNorm * bendNorm * (3.0 - 2.0 * bendNorm);

                float windTintTarget = lerp(1.0 - _WindColorShift * 0.25, 1.0 + _WindColorShift * 0.55, saturate(effStr));
                albedo *= lerp(1.0, windTintTarget, windPresence);

                // 多段色相过渡：低风绿 -> 中风暖黄绿 -> 高风深金黄，拉宽过渡带避免跳变
                float zoneT = saturate((effStr * 0.55 + 0.45) * bendNorm + (macroNoise - 0.5) * 0.16 * windPresence);
                float midMask  = smoothstep(0.05, 0.65, zoneT);
                float highMask = smoothstep(0.42, 0.98, zoneT);
                float heightGrad = smoothstep(0.08, 0.95, h);

                float3 midWarmCol  = float3(0.58, 0.70, 0.22);
                float3 highGoldCol = float3(0.78, 0.64, 0.15);
                float3 windTargetCol = lerp(midWarmCol, highGoldCol, highMask);

                float colorBlend = saturate(midMask * heightGrad * windPresence * _WindColorShift * 2.0);
                albedo = lerp(albedo, windTargetCol, colorBlend);

                float3 n = normalize(i.worldNormal);
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-4, 0.0));
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos + float3(0.0, 1e-4, 0.0));

                float bendFactor = saturate(i.flowDebug.w / 1.1);
                float sheen = gust * effStr * windPresence * lerp(0.75, 1.35, macroNoise) * smoothstep(0.18, 1.0, h) * 0.68;
                float silky = pow(saturate(dot(n, viewDir) * 0.5 + 0.5), 2.5) * bendFactor * h * 0.18;
                float3 gustTintTarget = lerp(albedo * 0.48, _GustColor.rgb, 0.65);
                albedo = lerp(albedo, gustTintTarget, saturate(sheen + silky));

                float ndl = saturate(dot(n, lightDir) * 0.5 + 0.5);

                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float3 direct = _LightColor0.rgb * lerp(0.42, 1.0, ndl) * lerp(0.45, 1.0, atten);
                float3 ambient = ShadeSH9(half4(n, 1.0));

                float rootAO = lerp(0.52, 1.0, smoothstep(0.0, 0.65, h));
                float3 col = albedo * (ambient + direct) * rootAO;

                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1.0);
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_shadow
            #pragma fragment frag_shadow
            #pragma multi_compile_shadowcaster

            struct appdata_shadow
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                float2 uv1    : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f_shadow
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f_shadow vert_shadow(appdata_shadow v)
            {
                v2f_shadow o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f_shadow, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 baseWorldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float gust, effStr, status, bendAngle;
                float2 dirXZ;
                float3 dispWorld = ComputeWindOffset(
                    baseWorldPos, v.uv.y, v.uv1.x, v.uv1.y,
                    gust, effStr, dirXZ, status, bendAngle);
                v.vertex.xyz += mul((float3x3)unity_WorldToObject, dispWorld);

                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o);
                return o;
            }

            float4 frag_shadow(v2f_shadow i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i);
            }
            ENDCG
        }
    }
    Fallback Off
}