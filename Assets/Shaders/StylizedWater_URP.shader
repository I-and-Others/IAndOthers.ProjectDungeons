Shader "ProjectDungeons/StylizedWater_URP"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.64, 0.86, 0.92)
        _DeepColor    ("Deep Color", Color)    = (0.04, 0.24, 0.48, 0.96)
        _FoamColor    ("Foam / Crest Color", Color) = (0.82, 0.95, 1.0, 1.0)
        _WaveSpeed    ("Wave Speed", Float)    = 0.85
        _WaveScale    ("Wave Scale", Float)    = 0.75
        _WaveHeight   ("Vertex Wave Height", Float) = 0.035
        _FoamThreshold("Foam Threshold", Range(0.5, 0.98)) = 0.82
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 2.8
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

            float WavePattern(float2 p, float t)
            {
                float w1 = sin(p.x * 1.35 + t * 1.2) * cos(p.y * 1.15 - t * 0.9);
                float w2 = sin((p.x + p.y) * 2.1 - t * 1.6) * 0.5;
                float w3 = cos((p.x * 0.7 - p.y * 1.8) + t * 0.8) * 0.35;
                return (w1 + w2 + w3) * 0.55 + 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                if (IN.normalOS.y > 0.4)
                {
                    float offset = sin(worldPos.x * 1.7 + t) * cos(worldPos.z * 1.4 - t * 0.8) * _WaveHeight;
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
                float2 uvB = IN.worldPos.xz * (_WaveScale * 1.9) + float2(3.7, -2.1);

                float rippleA = WavePattern(uvA, t);
                float rippleB = WavePattern(uvB, -t * 0.85);
                float combined = saturate(rippleA * 0.6 + rippleB * 0.4);

                // Perturbed water normal for specular & Fresnel highlights
                float3 n = normalize(IN.worldNormal + float3((rippleA - 0.5) * 0.25, 0.0, (rippleB - 0.5) * 0.25));
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), _FresnelPower);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, halfVec)), 48.0) * 0.65;

                half4 baseCol = lerp(_DeepColor, _ShallowColor, saturate(combined * 0.85 + fresnel * 0.35));
                float foam = smoothstep(_FoamThreshold, _FoamThreshold + 0.08, combined);

                half3 finalRgb = baseCol.rgb + _FoamColor.rgb * (foam * 0.45 + spec) + fresnel * half3(0.20, 0.38, 0.52);
                finalRgb = MixFog(finalRgb, IN.fogCoord);

                return half4(finalRgb, baseCol.a);
            }
            ENDHLSL
        }
    }
}
