Shader "ProjectDungeons/StylizedSky_URP"
{
    Properties
    {
        _ZenithColor   ("Zenith Color", Color) = (0.10, 0.20, 0.38, 1.0)
        _MidSkyColor   ("Mid Sky Color", Color) = (0.24, 0.42, 0.62, 1.0)
        _HorizonColor  ("Horizon Mist Color", Color) = (0.58, 0.72, 0.84, 1.0)
        _GroundColor   ("Lower Horizon Color", Color) = (0.16, 0.28, 0.42, 1.0)
        _SunGlowColor  ("Sun Glow Color", Color) = (1.0, 0.86, 0.62, 1.0)
        _SunGlowSize   ("Sun Glow Tightness", Range(2.0, 64.0)) = 18.0
        _CloudTint     ("Soft Cloud Tint", Color) = (0.85, 0.90, 0.96, 0.35)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 viewDir     : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunGlowColor;
                float _SunGlowSize;
                half4 _CloudTint;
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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDir);
                float y = dir.y;

                half3 col;
                if (y >= 0.0)
                {
                    float t1 = smoothstep(0.0, 0.24, y);
                    float t2 = smoothstep(0.18, 0.78, y);
                    col = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, t1);
                    col = lerp(col, _ZenithColor.rgb, t2);

                    // Soft painted high-altitude cloud wisps
                    float2 cloudUV = dir.xz / (y + 0.22) * 1.4 + float2(_Time.y * 0.008, -_Time.y * 0.005);
                    float c = Noise(cloudUV) * 0.65 + Noise(cloudUV * 2.3 + 4.1) * 0.35;
                    float cloudMask = smoothstep(0.56, 0.80, c) * smoothstep(0.03, 0.22, y) * (1.0 - smoothstep(0.55, 0.92, y));
                    col = lerp(col, _CloudTint.rgb, cloudMask * _CloudTint.a);
                }
                else
                {
                    col = lerp(_HorizonColor.rgb, _GroundColor.rgb, smoothstep(0.0, -0.35, y));
                }

                // Warm sun atmospheric halo
                Light mainLight = GetMainLight();
                float sunDot = saturate(dot(dir, mainLight.direction));
                float sunHalo = pow(sunDot, _SunGlowSize) * 0.45 + pow(sunDot, 160.0) * 0.85;
                col += _SunGlowColor.rgb * sunHalo;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
