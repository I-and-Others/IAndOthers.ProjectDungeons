Shader "ProjectDungeons/StylizedCharacter_URP"
{
    Properties
    {
        _BaseMap         ("Albedo Texture", 2D) = "white" {}
        _BaseColor       ("Base Tint", Color) = (1, 1, 1, 1)
        _ShadowTint      ("Cool Shadow Tint", Color) = (0.34, 0.38, 0.50, 1)
        _RimColor        ("Fresnel Rim Color", Color) = (0.72, 0.86, 1.0, 1)
        _RimPower        ("Rim Power", Range(1.5, 8.0)) = 3.8
        _RimStrength     ("Rim Strength", Range(0.0, 1.0)) = 0.28
        _SpecStrength    ("Stylized Specular", Range(0.0, 0.5)) = 0.08
        _SpecShininess   ("Specular Tightness", Range(8.0, 128.0)) = 32.0
        _StylizePosterize("Color Harmony Blend", Range(0.0, 1.0)) = 0.0
        _EmissionColor   ("Emission Color", Color) = (0, 0, 0, 1)
        _HitFlash        ("Hit Flash", Range(0.0, 1.0)) = 0.0
        _HitFlashColor   ("Hit Flash Color", Color) = (1.0, 0.88, 0.65, 1.0)
        _FadeAlpha       ("Fade Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _SpecStrength;
                float _SpecShininess;
                float _StylizePosterize;
                half4 _EmissionColor;
                float _HitFlash;
                half4 _HitFlashColor;
                float _FadeAlpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normalize(normInputs.normalWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Screen-door dither fade when dying (keeps crisp depth sorting without transparent artifacts)
                if (_FadeAlpha < 0.99)
                {
                    float2 sp = floor(IN.positionHCS.xy);
                    float dither = frac(sin(dot(sp, float2(12.9898, 78.233))) * 43758.5453);
                    clip(_FadeAlpha - dither);
                }

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                // Optional subtle painterly quantization (unifies detailed animal textures like DireBear with KayKit)
                if (_StylizePosterize > 0.01)
                {
                    half3 quantized = floor(albedo * 6.5 + 0.5) / 6.5;
                    albedo = lerp(albedo, quantized, _StylizePosterize);
                }

                float3 N = normalize(IN.worldNormal);
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.worldPos);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(N, mainLight.direction);

                // Soft painterly Half-Lambert + stepped shadow ramp
                float halfLambert = saturate(NdotL * 0.55 + 0.45);
                float litRamp = smoothstep(0.24, 0.62, halfLambert) * lerp(0.42, 1.0, mainLight.shadowAttenuation);

                half3 ambient = SampleSH(N) * 0.65;
                half3 directLit = lerp(_ShadowTint.rgb, mainLight.color, litRamp);

                // Subtle controlled specular (matte clay/painted metal, zero cheap plastic shine)
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), _SpecShininess) * _SpecStrength * litRamp;

                // Sky-tinted top-biased Fresnel rim light for clean miniature readability against grass
                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float upMask = saturate(N.y * 0.5 + 0.65);
                half3 rim = _RimColor.rgb * (fresnel * _RimStrength * upMask);

                half3 color = albedo * (directLit + ambient) + mainLight.color * spec + rim + _EmissionColor.rgb;

                // Crisp impact hit-flash
                color = lerp(color, _HitFlashColor.rgb * 1.45, saturate(_HitFlash));
                color = MixFog(color, IN.fogCoord);

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_TARGET { return 0; }
            ENDHLSL
        }
    }
}
