Shader "neunOrchid/udonAtmos/WindHeatmap"
{
    Properties
    {
        [Header(Flow Map Input)]
        _FlowDirTex ("Flow Map (RG=Dir, B=Strength, A=Mask)", 2D) = "gray" {}
        _WindBounds ("Fallback Bounds (XY=MinXZ, ZW=SizeXZ)", Vector) = (-15, -15, 30, 30)
        _AutoSyncGlobal ("Auto Sync Global Flow Map", Range(0, 1)) = 1
        _UseGlobalSpeed ("Multiply by Global Wind Speed", Range(0, 1)) = 1

        [Header(Arrow Speed Visuals)]
        _LowColor ("Low Wind Arrow Color", Color) = (0.30, 0.65, 1.00, 0.85)
        _MidColor ("Mid Wind Arrow Color", Color) = (0.35, 0.95, 0.75, 0.95)
        _HighColor ("High Wind Arrow Color", Color) = (1.00, 0.82, 0.25, 1.00)
        _MinArrowScale ("Min Arrow Length Scale", Range(0.2, 1.0)) = 0.35
        _StrengthContrast ("Strength Contrast", Range(0.25, 3.0)) = 1.0

        [Header(Grid and Opacity)]
        _ArrowDensity ("Arrow Grid Density", Range(2, 64)) = 18
        _ArrowStrength ("Arrow Opacity", Range(0, 1)) = 0.95
        _Opacity ("Master Opacity", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }
        LOD 100
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _FlowDirTex;
            float4 _FlowDirTex_ST;
            sampler2D _UdonAtmo_FlowDirTex;

            float4 _WindBounds;
            float4 _UdonAtmo_WindBounds;

            float _AutoSyncGlobal;
            float _UseGlobalSpeed;
            float _UdonAtmo_HasFlowMap;

            float4 _UdonAtmo_WindDir;

            fixed4 _LowColor;
            fixed4 _MidColor;
            fixed4 _HighColor;
            float _MinArrowScale;
            float _StrengthContrast;

            float _ArrowDensity;
            float _ArrowStrength;
            float _Opacity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float2 uv       : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _FlowDirTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float EvalArrowMask(float2 cellUV, float2 dirXZ, float lenScale)
            {
                float2 p = cellUV * 2.0 - 1.0;
                float2 fwd = normalize(dirXZ + float2(1e-5, 0.0));
                float2 right = float2(-fwd.y, fwd.x);

                // 按风速缩放箭头长度（保留箭头宽度避免变糊）
                float2 local = float2(dot(p, fwd) / max(lenScale, 0.2), dot(p, right));

                // 箭杆
                float shaft = step(abs(local.y), 0.09) * step(-0.65, local.x) * step(local.x, 0.15);
                // 锐利三角形箭头
                float head = step(abs(local.y), (0.75 - local.x) * 0.72) * step(0.05, local.x) * step(local.x, 0.75);

                return saturate(max(shaft, head));
            }

            float2 DecodeFlowDir(float4 texSample)
            {
                float2 dirRaw = texSample.rg * 2.0 - 1.0;
                float dirLen = length(dirRaw);
                if (dirLen > 0.05)
                    return dirRaw / dirLen;

                return (length(_UdonAtmo_WindDir.xz) > 0.001)
                    ? normalize(_UdonAtmo_WindDir.xz)
                    : float2(1.0, 0.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float hasGlobalBounds = step(0.01, _UdonAtmo_WindBounds.z) * step(0.01, _UdonAtmo_WindBounds.w);
                float useGlobal = step(0.5, _AutoSyncGlobal) * step(0.5, _UdonAtmo_HasFlowMap) * hasGlobalBounds;

                float4 bounds = (useGlobal > 0.5) ? _UdonAtmo_WindBounds : _WindBounds;
                float2 safeSize = max(bounds.zw, float2(0.001, 0.001));
                float2 boundsUV = (i.worldPos.xz - bounds.xy) / safeSize;

                if (boundsUV.x < 0.0 || boundsUV.x > 1.0 || boundsUV.y < 0.0 || boundsUV.y > 1.0)
                    discard;

                // 等比正方形网格 + 格子中心统一采样方向与风强
                float cellWorldSize = max(safeSize.x, safeSize.y) / max(_ArrowDensity, 1.0);
                float2 localXZ = i.worldPos.xz - bounds.xy;
                float2 cellCoord = localXZ / max(cellWorldSize, 0.001);
                float2 cellUV = frac(cellCoord);
                float2 cellCenterXZ = (floor(cellCoord) + 0.5) * cellWorldSize;
                float2 cellCenterUV = saturate(cellCenterXZ / safeSize);

                float4 centerSample = (useGlobal > 0.5)
                    ? tex2D(_UdonAtmo_FlowDirTex, cellCenterUV)
                    : tex2D(_FlowDirTex, cellCenterUV);

                if (centerSample.a < 0.05)
                    discard;

                float2 arrowDirXZ = DecodeFlowDir(centerSample);

                // 综合风强 = 烘焙局部风强(B通道) * 全局风速倍率
                float liveSpd = max(_UdonAtmo_WindDir.w, 0.0);
                float spdFactor = lerp(1.0, liveSpd, _UseGlobalSpeed);
                float rawStr = saturate(centerSample.b);
                float effStr = saturate(pow(max(rawStr, 1e-4), _StrengthContrast) * saturate(spdFactor));

                float lenScale = lerp(_MinArrowScale, 1.0, effStr);
                float arrowMask = EvalArrowMask(cellUV, arrowDirXZ, lenScale);
                if (arrowMask < 0.01)
                    discard;

                fixed4 arrowCol = (effStr < 0.5)
                    ? lerp(_LowColor, _MidColor, effStr * 2.0)
                    : lerp(_MidColor, _HighColor, (effStr - 0.5) * 2.0);

                float alpha = saturate(arrowMask * arrowCol.a * _ArrowStrength * lerp(0.45, 1.0, effStr) * _Opacity);
                return fixed4(arrowCol.rgb, alpha);
            }
            ENDCG
        }
    }
}