Shader "ProjectDungeons/StylizedWater_URP"
{
    Properties
    {
        _ShallowColor  ("Shallow Color", Color) = (0.09, 0.46, 0.62, 0.92)
        _MidColor      ("Mid Ocean Color", Color) = (0.05, 0.27, 0.46, 0.96)
        _DeepColor     ("Deep Horizon Color", Color) = (0.04, 0.14, 0.28, 1.0)
        _FoamColor     ("Foam / Specular Tint", Color) = (0.82, 0.95, 1.0, 0.55)
        _WaveSpeed     ("Wave Speed", Float) = 0.35
        _WaveScale     ("Wave Scale", Float) = 0.42
        _WaveHeight    ("Vertex Wave Height", Float) = 0.02
        _SparklePower  ("Sun Sparkle Power", Range(16.0, 256.0)) = 128.0
        _FresnelPower  ("Fresnel Power", Range(1.0, 6.0)) = 3.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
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
                half4 _MidColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _SparklePower;
                float _FresnelPower;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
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

            // Crisp 3-octave stylized water ripple (no blobby low-frequency patches)
            float WaterFbm(float2 p, float t)
            {
                float v = 0.0;
                float amp = 0.52;
                float2 shift = float2(t * 0.45, -t * 0.28);
                v += ValueNoise(p + shift) * amp;
                p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 1.95;
                v += ValueNoise(p - shift * 1.35) * (amp * 0.55);
                p = float2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) * 2.05;
                v += ValueNoise(p + shift * 1.75) * (amp * 0.28);
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                if (IN.normalOS.y > 0.4)
                {
                    float w1 = sin(worldPos.x * 0.85 + t * 1.7) * cos(worldPos.z * 0.75 - t * 1.2);
                    float w2 = sin((worldPos.x - worldPos.z) * 1.3 - t * 2.1) * 0.4;
                    worldPos.y += (w1 + w2) * _WaveHeight;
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
                float2 wp = IN.worldPos.xz;
                float dist = length(wp);

                // Dual scrolled ripple normals for crisp stylized wavelets
                float h0 = WaterFbm(wp * _WaveScale, t);
                float hx = WaterFbm((wp + float2(0.18, 0.0)) * _WaveScale, t);
                float hz = WaterFbm((wp + float2(0.0, 0.18)) * _WaveScale, t);
                float h2 = WaterFbm(wp * (_WaveScale * 1.65) + float2(9.2, -5.4), -t * 0.85);

                // Fine delicate caustic web (subtle, never giant blobs)
                float ridge = 1.0 - abs(h0 - h2) * 3.8;
                float nearMask = 1.0 - smoothstep(10.0, 42.0, dist);
                float caustic = smoothstep(0.76, 0.94, ridge) * 0.22 * lerp(0.10, 1.0, nearMask);

                // Gentle island coastal turquoise halo
                float shallowMask = 1.0 - smoothstep(8.0, 26.0, dist);
                half3 waterCol = lerp(_DeepColor.rgb, _MidColor.rgb, 1.0 - smoothstep(14.0, 68.0, dist));
                waterCol = lerp(waterCol, _ShallowColor.rgb, saturate(shallowMask * 0.85 + h0 * 0.18));

                // Subtle ripple normal for sun glints & sky reflection
                float3 rippleN = normalize(IN.worldNormal + float3((h0 - hx) * 1.35, 0.0, (h0 - hz) * 1.35));
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float fresnel = pow(1.0 - saturate(dot(rippleN, viewDir)), _FresnelPower);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(rippleN, halfVec)), _SparklePower) * 0.65;
                float broadSpec = pow(saturate(dot(rippleN, halfVec)), 18.0) * 0.10;

                half3 skyRefl = unity_FogColor.rgb * 1.25;
                half3 finalRgb = waterCol;
                finalRgb = lerp(finalRgb, skyRefl, fresnel * 0.42);
                finalRgb += _FoamColor.rgb * (caustic * _FoamColor.a + broadSpec) + mainLight.color * spec;

                // Seamless blend into fog/horizon color so there is ZERO harsh ocean edge
                float horizonFade = smoothstep(32.0, 108.0, dist);
                finalRgb = lerp(finalRgb, unity_FogColor.rgb, horizonFade);
                finalRgb = MixFog(finalRgb, IN.fogCoord);

                float alpha = lerp(0.95, 1.0, horizonFade);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}
