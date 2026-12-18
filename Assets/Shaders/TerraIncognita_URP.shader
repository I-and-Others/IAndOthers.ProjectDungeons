Shader "ProjectDungeons/TerraIncognita_URP"
{
    Properties
    {
        _BaseColor       ("Uncharted Fill", Color) = (0.58, 0.61, 0.66, 1.0)
        _EdgeColor       ("Hex Grid Line", Color) = (0.76, 0.78, 0.82, 1.0)
        _InnerTint       ("Rim Warm Parchment", Color) = (0.72, 0.69, 0.63, 1.0)
        _InnerRadius     ("Playable Inner Radius", Float) = 24.0
        _FadeRadius      ("Horizon Fade Radius", Float) = 58.0
        _HexScale        ("Hex Grid Size", Float) = 1.1547
        _LineWidth       ("Grid Line Width", Range(0.005, 0.08)) = 0.024
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Back
        ZWrite On

        Pass
        {
            Name "TerraIncognita"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float  fogCoord    : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _InnerTint;
                float _InnerRadius;
                float _FadeRadius;
                float _HexScale;
                float _LineWidth;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            // Distance to nearest pointy-top hex border matching axial layout (width = 2.0 when hexScale = 1.1547)
            float HexEdgeFactor(float2 wp, float hexScale)
            {
                float q = (0.57735027 * wp.x - 0.33333333 * wp.y) / hexScale;
                float r = (0.66666667 * wp.y) / hexScale;
                float s = -q - r;

                float rq = round(q);
                float rr = round(r);
                float rs = round(s);

                float dq = abs(rq - q);
                float dr = abs(rr - r);
                float ds = abs(rs - s);

                if (dq > dr && dq > ds) rq = -rr - rs;
                else if (dr > ds) rr = -rq - rs;

                float2 center;
                center.x = hexScale * 1.7320508 * (rq + rr * 0.5);
                center.y = hexScale * 1.5 * rr;

                float2 p = abs(wp - center);
                float apothem = hexScale * 0.8660254;
                // Pointy-top hex SDF in 2D
                float d = max(p.x, dot(p, float2(0.5, 0.8660254)));
                return abs(apothem - d) / apothem;
            }

            // Subtle parchment/compass motif for distant unexplored macro-sectors (echoing felixturner/hex-map-wfc)
            float MacroHexLine(float2 wp)
            {
                float edge = HexEdgeFactor(wp, _HexScale * 7.0);
                return 1.0 - smoothstep(0.0, 0.012, edge);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.worldPos = wp;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = IN.worldPos.xz;
                float dist = length(wp);

                float n1 = Noise(wp * 0.08 + 13.7);
                float n2 = Noise(wp * 0.24 - 4.2);
                float parchmentVar = (n1 * 0.65 + n2 * 0.35 - 0.5) * 0.09;

                float rimT = 1.0 - smoothstep(_InnerRadius - 1.5, _InnerRadius + 10.0, dist);
                half3 fill = lerp(_BaseColor.rgb, _InnerTint.rgb, rimT * 0.45) + parchmentVar;

                // Crisp fine hex grid lines near the playable board, fading gracefully outward
                float cellEdge = HexEdgeFactor(wp, _HexScale);
                float fineLine = (1.0 - smoothstep(0.0, _LineWidth, cellEdge)) * (1.0 - smoothstep(_InnerRadius + 2.0, _FadeRadius - 6.0, dist));

                // Larger subtle cartographic sector borders (Civ/EU4 Terra Incognita feel)
                float macroLine = MacroHexLine(wp) * smoothstep(_InnerRadius - 2.0, _InnerRadius + 4.0, dist) * 0.42;

                // Soft drifting cloud-mist shadow bands over uncharted lands
                float mist = Noise(wp * 0.055 + float2(_Time.y * 0.025, -_Time.y * 0.015));
                float mistMask = smoothstep(0.48, 0.86, mist) * smoothstep(_InnerRadius - 1.0, _InnerRadius + 8.0, dist);

                // Soft recessed ambient occlusion shadow right against the playable hex diorama edge
                float aoRim = smoothstep(_InnerRadius - 1.0, _InnerRadius + 2.6, dist);
                fill *= lerp(0.72, 1.0, aoRim);

                half3 col = lerp(fill, _EdgeColor.rgb, saturate(fineLine * 0.32 + macroLine));
                col = lerp(col, half3(0.88, 0.90, 0.94), mistMask * 0.22);

                float fadeOut = smoothstep(_FadeRadius - 14.0, _FadeRadius + 14.0, dist);
                col = lerp(col, unity_FogColor.rgb, fadeOut);
                col = MixFog(col, IN.fogCoord);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
