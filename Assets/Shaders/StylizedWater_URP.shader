Shader "ProjectDungeons/StylizedWater_URP"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.10, 0.56, 0.78, 0.90)
        _DeepColor    ("Deep Color", Color)    = (0.04, 0.20, 0.42, 0.96)
        _FoamColor    ("Foam / Crest Color", Color) = (0.76, 0.93, 1.0, 0.65)
        _WaveSpeed    ("Wave Speed", Float)    = 0.45
        _WaveScale    ("Wave Scale", Float)    = 0.16
        _WaveHeight   ("Vertex Wave Height", Float) = 0.025
        _FoamThreshold("Foam Threshold", Range(0.5, 0.98)) = 0.80
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float  fogCoord    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _FoamThreshold;
                float _FresnelPower;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FbmWave(float2 p, float t)
            {
                float2 shift = float2(t * 0.42, -t * 0.31);
                float n1 = ValueNoise(p + shift);
                // Rotate second octave by ~37 degrees to eliminate any grid alignment
                float2 rotP = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 1.85;
                float n2 = ValueNoise(rotP - shift * 1.25);
                return n1 * 0.62 + n2 * 0.38;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                if (IN.normalOS.y > 0.4)
                {
                    float offset = sin(worldPos.x * 0.75 + t * 1.8) * cos(worldPos.z * 0.65 - t * 1.3) * _WaveHeight;
                    worldPos.y += offset;
                }

                OUT.worldPos = worldPos;
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(worldPos);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 uvA = IN.worldPos.xz * _WaveScale;
                float2 uvB = IN.worldPos.xz * (_WaveScale * 1.45) + float2(11.3, -7.7);

                float nA = FbmWave(uvA, t);
                float nB = FbmWave(uvB, -t * 0.8);
                float combined = saturate(nA * 0.55 + nB * 0.45);

                // Lacy caustic / shimmer ridge instead of grid dots
                float ridge = 1.0 - abs(nA - nB) * 2.2;
                float caustic = smoothstep(_FoamThreshold - 0.08, _FoamThreshold + 0.06, ridge) * 0.32;

                // Subtle distance damping so far ocean stays serene instead of noisy
                float dist = length(IN.worldPos.xz);
                float nearMask = 1.0 - smoothstep(18.0, 95.0, dist);
                caustic *= lerp(0.18, 1.0, nearMask);

                float3 n = normalize(IN.worldNormal + float3((nA - 0.5) * 0.14, 0.0, (nB - 0.5) * 0.14));
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), _FresnelPower);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, halfVec)), 72.0) * 0.42;

                half4 baseCol = lerp(_DeepColor, _ShallowColor, saturate(combined * 0.72 + nearMask * 0.18));
                half3 finalRgb = baseCol.rgb + _FoamColor.rgb * (caustic * _FoamColor.a + spec) + fresnel * half3(0.14, 0.30, 0.46);

                // Smooth fade toward horizon atmospheric haze on far ocean edges
                float horizonFade = smoothstep(55.0, 145.0, dist);
                finalRgb = lerp(finalRgb, half3(0.16, 0.32, 0.48), horizonFade * 0.65);
                finalRgb = MixFog(finalRgb, IN.fogCoord);

                float alpha = lerp(baseCol.a, 0.0, smoothstep(115.0, 165.0, dist));
                return half4(finalRgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
