#ifndef UDON_ATMOS_CLOUDS_INCLUDED
#define UDON_ATMOS_CLOUDS_INCLUDED

// 由 udonAtmos_Sky.shader Properties 传入的塑形、风格与丁达尔光参数
float _CloudWarp;
float _CloudErosion;
float _CloudStretch;
float _CloudToonStyle;
float _GodRayStrength;
float _GodRaySpread;

// =========================================================
// 1. 基础 2D / 3D 平滑噪声（无硬边、无剪纸断层）
// =========================================================
float ua_Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.23);
    return frac(p.x * p.y);
}

float ua_Noise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = ua_Hash21(i);
    float b = ua_Hash21(i + float2(1.0, 0.0));
    float c = ua_Hash21(i + float2(0.0, 1.0));
    float d = ua_Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float ua_Hash31(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float ua_Noise3D(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = ua_Hash31(i + float3(0, 0, 0));
    float n100 = ua_Hash31(i + float3(1, 0, 0));
    float n010 = ua_Hash31(i + float3(0, 1, 0));
    float n110 = ua_Hash31(i + float3(1, 1, 0));
    float n001 = ua_Hash31(i + float3(0, 0, 1));
    float n101 = ua_Hash31(i + float3(1, 0, 1));
    float n011 = ua_Hash31(i + float3(0, 1, 1));
    float n111 = ua_Hash31(i + float3(1, 1, 1));

    float nx00 = lerp(n000, n100, f.x);
    float nx10 = lerp(n010, n110, f.x);
    float nx01 = lerp(n001, n101, f.x);
    float nx11 = lerp(n011, n111, f.x);

    return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
}

// 4 层平滑 3D FBM
float ua_SoftFBM3D(float3 p)
{
    float v = 0.0;
    float a = 0.52;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        v += a * ua_Noise3D(p);
        p = p * 2.02 + float3(17.1, 31.7, 11.3);
        a *= 0.48;
    }
    return v;
}

float ua_IntersectSphere(float3 ro, float3 rd, float radius)
{
    float b = dot(ro, rd);
    float c = dot(ro, ro) - radius * radius;
    float d = b * b - c;
    if (d < 0.0) return -1.0;
    return -b + sqrt(d);
}

// =========================================================
// 2. 高低错落的体积云密度场（域扭曲 + 横向拉伸 + 边缘侵蚀）
// =========================================================
float ua_SampleSkyStyleDensity(
    float3 worldPos,
    float earthRadius,
    float globalBottom,
    float globalTop,
    float scale,
    float coverage,
    float softness,
    float3 windOffset)
{
    float3 relPos = worldPos - float3(0.0, earthRadius, 0.0);
    float r = length(worldPos);
    float alt = r - earthRadius;

    float2 macroUV = relPos.xz * (scale * 0.42) - windOffset.xz * 0.6;
    float heightVar = ua_Noise2D(macroUV);
    float heightVar2 = ua_Noise2D(macroUV * 1.9 + float2(7.3, 4.1));

    float span = globalTop - globalBottom;
    float localBottom = globalBottom + span * (heightVar * 0.35);
    float localTop    = localBottom + span * lerp(0.32, 0.92, heightVar * 0.6 + heightVar2 * 0.4);

    float h = saturate((alt - localBottom) / max(localTop - localBottom, 1.0));
    if (h <= 0.0 || h >= 1.0) return 0.0;

    float heightGrad = smoothstep(0.0, 0.18, h) * (1.0 - smoothstep(0.50, 1.0, h));

    float stretch = (_CloudStretch > 0.001) ? _CloudStretch : 0.85;
    float3 sp = relPos * float3(scale * stretch, scale * 1.15, scale * stretch) - windOffset;

    if (_CloudWarp > 0.001)
    {
        float3 warp = float3(
            ua_Noise3D(sp * 0.55 + float3(3.1, 1.7, 5.2)),
            ua_Noise3D(sp * 0.55 + float3(8.4, 2.3, 1.9)),
            ua_Noise3D(sp * 0.55 + float3(2.7, 6.1, 4.8))
        ) - 0.5;
        sp += warp * _CloudWarp;
    }

    float baseNoise = ua_SoftFBM3D(sp);
    float shape = baseNoise * heightGrad;

    float toon = saturate(_CloudToonStyle);
    float thresh = lerp(0.62, 0.08, saturate(coverage));
    float softScale = lerp(0.85, 0.42, toon);
    float softWidth = max(softness * softScale, 0.06);
    float d = smoothstep(thresh, thresh + softWidth, shape);
    if (d <= 0.001) return 0.0;

    if (_CloudErosion > 0.001)
    {
        float detail = ua_Noise3D(sp * 2.8 + windOffset * 0.5);
        float edgeMask = 1.0 - d;
        d = saturate(d - edgeMask * (1.0 - detail) * _CloudErosion);
    }

    return d;
}

// =========================================================
// 3. 体积云主入口（VRChat SPS-I 安全优化版）
// =========================================================
float4 UdonAtmos_SampleClouds(
    float3 dir,
    float3 sunDir,
    float dayFactor,
    float clouds,
    float overcastFactor,
    float3 overcastCol,
    float sunsetWeight,
    float3 sunsetHorizonCol,
    float3 sunColor,
    float2 windDirXZ,
    float windTime,
    float cloudScale,
    float cloudSoftness,
    float cloudLightStrength)
{
    // 若未收到有效云量（例如刚进图 Udon 尚未推送），默认给 0.45 避免云层完全隐身
    float effClouds = (clouds > 0.001) ? clouds : 0.45;
    if (dir.y <= 0.001 || effClouds <= 0.001) return float4(0, 0, 0, 0);

    const float earthRadius  = 900.0;
    const float globalBottom = 14.0;
    const float globalTop    = 78.0;
    const int   STEPS        = 28;

    float3 ro = float3(0.0, earthRadius, 0.0);
    float tStart = ua_IntersectSphere(ro, dir, earthRadius + globalBottom);
    float tEnd   = ua_IntersectSphere(ro, dir, earthRadius + globalTop);
    if (tStart < 0.0 || tEnd <= tStart) return float4(0, 0, 0, 0);

    float maxDist = min(tEnd - tStart, 320.0);
    float dt = maxDist / STEPS;

    float jitter = frac(sin(dot(dir.xz * 123.4, float2(12.9898, 78.233))) * 43758.5453);
    float t = tStart + dt * (0.39 + jitter * 0.22);

    float scale = max(cloudScale, 0.1) * 0.018;
    float2 safeWindDir = (dot(windDirXZ, windDirXZ) > 1e-4) ? normalize(windDirXZ) : normalize(float2(0.7, 0.7));
    float safeWindTime = (windTime > 0.0001) ? windTime : _Time.y;
    float3 windOffset = (abs(_UdonAtmo_WindParams.y) + abs(_UdonAtmo_WindParams.z) > 1e-5)
        ? float3(_UdonAtmo_WindParams.y, 0.0, _UdonAtmo_WindParams.z)
        : float3(safeWindDir.x, 0.0, safeWindDir.y) * (safeWindTime * 0.04);

    float3 lightDir = normalize(lerp(-sunDir, sunDir, saturate(dayFactor * 1.4 - 0.1)) + float3(0.0, 1e-4, 0.0));
    float cosTheta = saturate(dot(dir, lightDir));
    float forwardGlow = pow(cosTheta, 6.0) * 0.55;

    float3 nightShadow = float3(0.02, 0.03, 0.07);
    float3 nightLit    = float3(0.11, 0.16, 0.28);

    float3 twilightShadow = float3(0.24, 0.28, 0.46);
    float3 twilightLit    = lerp(sunsetHorizonCol * 1.35, float3(1.05, 0.86, 0.68), 0.35);

    float3 dayShadow = lerp(float3(0.56, 0.66, 0.80), twilightShadow, sunsetWeight * 0.85);
    dayShadow = lerp(dayShadow, overcastCol * 0.68, overcastFactor);

    float3 dayLit = lerp(float3(1.02, 1.00, 0.96), twilightLit, sunsetWeight * 0.85);
    dayLit = lerp(dayLit, overcastCol * 1.12, overcastFactor);

    float3 shadowCol = lerp(nightShadow, dayShadow, dayFactor);
    float3 litCol    = lerp(nightLit, dayLit, dayFactor);
    float3 glowCol   = lerp(float3(0.42, 0.58, 0.85), sunColor, dayFactor);

    float toon = saturate(_CloudToonStyle);
    float transmittance = 1.0;
    float3 accumLight = 0.0;

    [loop]
    for (int i = 0; i < STEPS; i++)
    {
        float3 p = ro + dir * t;
        float d = ua_SampleSkyStyleDensity(p, earthRadius, globalBottom, globalTop, scale, effClouds, cloudSoftness, windOffset);

        if (d > 0.004 && transmittance > 0.02)
        {
            float shadowD = ua_SampleSkyStyleDensity(p + lightDir * 9.0, earthRadius, globalBottom, globalTop, scale, effClouds, cloudSoftness, windOffset);
            shadowD += ua_SampleSkyStyleDensity(p + lightDir * 19.0, earthRadius, globalBottom, globalTop, scale, effClouds, cloudSoftness, windOffset);

            float lightEnergy = exp(-shadowD * 1.15 * max(cloudLightStrength, 0.2));

            float toonStep1 = smoothstep(0.28, 0.38, lightEnergy);
            float toonStep2 = smoothstep(0.68, 0.78, lightEnergy);
            float toonLight = toonStep1 * 0.45 + toonStep2 * 0.55;
            lightEnergy = lerp(lightEnergy, toonLight, toon);

            float hNorm = saturate((length(p) - (earthRadius + globalBottom)) / (globalTop - globalBottom));

            float ambientH = lerp(0.58, 1.0, smoothstep(0.0, 0.75, hNorm));
            float groundBounce = (1.0 - smoothstep(0.0, 0.35, hNorm)) * 0.14 * dayFactor;

            float3 bottomShadow = shadowCol * lerp(0.82, 1.0, hNorm);
            float3 sampleColor = lerp(bottomShadow * ambientH, litCol, lightEnergy);
            sampleColor += lerp(float3(0.45, 0.56, 0.72), float3(0.75, 0.78, 0.80), 0.35) * groundBounce * (1.0 - overcastFactor * 0.5);
            sampleColor += glowCol * (forwardGlow * lightEnergy * 0.35 * lerp(0.18, 1.0, dayFactor));

            if (toon > 0.001 && transmittance > 0.45)
            {
                float occlusionMask = smoothstep(0.45, 0.90, transmittance);
                float rimMask = smoothstep(0.08, 0.28, d) * (1.0 - smoothstep(0.42, 0.72, d));
                float rimDir = saturate(lightEnergy * 1.15 + forwardGlow * 0.85) * lerp(0.35, 1.0, hNorm);
                float3 rimCol = lerp(float3(0.55, 0.70, 0.95), lerp(float3(1.18, 1.15, 1.08), sunColor * 1.35, sunsetWeight * 0.75), dayFactor);
                rimCol *= (1.0 - overcastFactor * 0.75);
                sampleColor += rimCol * (rimMask * rimDir * occlusionMask * toon * 0.90);
            }

            float stepAlpha = 1.0 - exp(-d * dt * 0.14);
            accumLight += transmittance * sampleColor * stepAlpha;
            transmittance *= (1.0 - stepAlpha);
        }
        t += dt;
    }

    float finalAlpha = saturate(1.0 - transmittance);
    float3 cloudColor = accumLight / max(finalAlpha, 1e-3);

    float horizonFade = smoothstep(0.00, 0.18, dir.y);
    finalAlpha *= horizonFade;

    float aerialFog = 1.0 - smoothstep(0.02, 0.26, dir.y);
    float3 horizonTarget = lerp(
        float3(0.07, 0.10, 0.20),
        lerp(float3(0.62, 0.80, 0.96), sunsetHorizonCol, sunsetWeight * 0.8),
        dayFactor);
    cloudColor = lerp(cloudColor, horizonTarget, aerialFog * lerp(0.50, 0.22, sunsetWeight));

    return float4(cloudColor, finalAlpha);
}

// =========================================================
// 4. 丁达尔光（真实云缝遮挡驱动，无假条纹）
// =========================================================
float3 UdonAtmos_SampleGodRays(
    float3 dir,
    float3 sunDir,
    float dayFactor,
    float clouds,
    float overcastFactor,
    float sunsetWeight,
    float3 sunColor,
    float2 windDirXZ,
    float windTime,
    float cloudScale,
    float cloudSoftness)
{
    float effClouds = (clouds > 0.001) ? clouds : 0.45;
    if (_GodRayStrength <= 0.001 || dir.y <= -0.02 || effClouds <= 0.02)
        return float3(0, 0, 0);

    float sunVis = smoothstep(-0.08, 0.16, sunDir.y) * saturate(dayFactor * 1.2 + 0.1);
    if (sunVis <= 0.001) return float3(0, 0, 0);

    float boostMode = smoothstep(0.95, 1.10, _GodRayStrength);

    float cosTheta = dot(dir, sunDir);
    float baseSpread = clamp(_GodRaySpread, 0.15, 1.0);
    float coneRange = lerp(0.20, 0.48, baseSpread) * lerp(1.0, 1.25, boostMode);
    float coneMask = smoothstep(1.0 - coneRange, 0.992, cosTheta);
    if (coneMask <= 0.001) return float3(0, 0, 0);

    float centerFade = smoothstep(0.998, 0.972, cosTheta);
    coneMask *= lerp(0.45, 1.0, centerFade);

    const float earthRadius  = 900.0;
    const float globalBottom = 14.0;
    const float globalTop    = 78.0;
    const int   RAY_STEPS    = 16;

    float scale = max(cloudScale, 0.1) * 0.018;
    float2 safeWindDir = (dot(windDirXZ, windDirXZ) > 1e-4) ? normalize(windDirXZ) : normalize(float2(0.7, 0.7));
    float safeWindTime = (windTime > 0.0001) ? windTime : _Time.y;
    float3 windOffset = (abs(_UdonAtmo_WindParams.y) + abs(_UdonAtmo_WindParams.z) > 1e-5)
        ? float3(_UdonAtmo_WindParams.y, 0.0, _UdonAtmo_WindParams.z)
        : float3(safeWindDir.x, 0.0, safeWindDir.y) * (safeWindTime * 0.04);

    float3 ro = float3(0.0, earthRadius, 0.0);

    float tHere = ua_IntersectSphere(ro, dir, earthRadius + lerp(globalBottom, globalTop, 0.42));
    float dHere = (dir.y > 0.01)
        ? ua_SampleSkyStyleDensity(ro + dir * max(tHere, 0.0), earthRadius, globalBottom, globalTop, scale, effClouds, cloudSoftness, windOffset)
        : 0.0;
    float selfClear = 1.0 - smoothstep(0.10, 0.45, dHere);
    if (selfClear <= 0.01) return float3(0, 0, 0);

    float rayLight = 1.0;
    [loop]
    for (int i = 1; i <= RAY_STEPS; i++)
    {
        float fracStep = (float)i / RAY_STEPS;
        float3 sDir = normalize(lerp(dir, sunDir, fracStep * 0.92));
        if (sDir.y <= 0.01) continue;

        float tMid = ua_IntersectSphere(ro, sDir, earthRadius + lerp(globalBottom, globalTop, 0.42));
        float3 p = ro + sDir * max(tMid, 0.0);

        float d = ua_SampleSkyStyleDensity(p, earthRadius, globalBottom, globalTop, scale, effClouds, cloudSoftness, windOffset);
        float occPower = lerp(0.62, 0.90, boostMode);
        rayLight *= (1.0 - smoothstep(0.05, 0.50, d) * occPower);
        if (rayLight < 0.02) break;
    }

    float shafts = smoothstep(0.24, lerp(0.78, 0.56, boostMode), rayLight) * selfClear;

    float horizonFade = smoothstep(-0.02, 0.14, dir.y);
    float3 colNormal = lerp(sunColor, float3(1.06, 0.86, 0.62), sunsetWeight * 0.65);
    float3 colBoost  = lerp(sunColor * 1.15, float3(1.18, 0.92, 0.64), sunsetWeight * 0.72);
    float3 rayCol = lerp(colNormal, colBoost, boostMode);

    float rainAtten = 1.0 - overcastFactor * 0.65;
    float strengthGain = lerp(0.24, 0.42, boostMode) * min(_GodRayStrength, 1.65);
    return rayCol * (shafts * coneMask * horizonFade * sunVis * rainAtten * strengthGain);
}

#endif