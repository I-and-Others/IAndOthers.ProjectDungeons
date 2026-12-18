Shader "ProjectDungeons/StylizedWater_URP"
{
    Properties
    {
        _ShallowColor   ("Shallow Turquoise", Color) = (0.14, 0.64, 0.76, 0.88)
        _MidColor       ("Mid Ocean Blue", Color) = (0.06, 0.32, 0.54, 0.94)
        _DeepColor      ("Deep Sapphire", Color) = (0.04, 0.16, 0.34, 0.98)
        _FoamColor      ("Shoreline Foam Color", Color) = (0.94, 0.98, 1.0, 0.92)
        _WaveSpeed      ("Wave Speed", Float) = 0.42
        _WaveScale      ("Wave Scale", Float) = 0.48
        _WaveHeight     ("Vertex Wave Height", Float) = 0.014
        _FoamDepth      ("Shore Foam Distance", Range(0.1, 3.0)) = 0.95
        _ShallowDepth   ("Shallow Blend Depth", Range(0.5, 6.0)) = 2.4
        _SparklePower   ("Sun Sparkle Power", Range(16.0, 256.0)) = 128.0
        _FresnelPower   ("Fresnel Power", Range(1.0, 6.0)) = 3.4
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
        ZWrite Off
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                float4 screenPos   : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _MidColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _FoamDepth;
                float _ShallowDepth;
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

            float WaterFbm(float2 p, float t)
            {
                float v = 0.0;
                float2 shift = float2(t * 0.45, -t * 0.28);
                v += ValueNoise(p + shift) * 0.54;
                p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 1.95;
                v += ValueNoise(p - shift * 1.35) * 0.30;
                p = float2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) * 2.05;
                v += ValueNoise(p + shift * 1.75) * 0.16;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                if (IN.normalOS.y > 0.4)
                {
                    float w1 = sin(worldPos.x * 0.9 + t * 1.7) * cos(worldPos.z * 0.8 - t * 1.2);
                    worldPos.y += w1 * _WaveHeight;
                }

                OUT.worldPos = worldPos;
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(worldPos);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 wp = IN.worldPos.xz;
                float dist = length(wp);

                // Scene depth vs water surface depth for real shoreline & riverbank foam waves!
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = LinearEyeDepth(IN.positionHCS.z, _ZBufferParams);
                float depthDiff = max(0.0, sceneEyeDepth - waterEyeDepth);

                float h0 = WaterFbm(wp * _WaveScale, t);
                float hx = WaterFbm((wp + float2(0.16, 0.0)) * _WaveScale, t);
                float hz = WaterFbm((wp + float2(0.0, 0.16)) * _WaveScale, t);
                float h2 = WaterFbm(wp * (_WaveScale * 1.7) + float2(8.3, -4.7), -t * 0.85);

                // Shallow turquoise near coasts/riverbeds -> mid blue -> deep ocean
                float depthT = saturate(depthDiff / max(0.05, _ShallowDepth));
                half3 waterCol = lerp(_ShallowColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.65, depthT));
                waterCol = lerp(waterCol, _DeepColor.rgb, smoothstep(0.45, 1.0, depthT) * smoothstep(10.0, 48.0, dist));

                // Animated crashing shoreline wave foam bands (clean stylized diorama look!)
                float foamNoise = (h0 - 0.5) * 0.18;
                float shoreMask = 1.0 - smoothstep(0.0, _FoamDepth * 1.25, depthDiff + foamNoise);
                // Crisp immediate white edge right where water meets sand/rock/riverbank
                float contactFoam = 1.0 - smoothstep(0.02, 0.20, depthDiff + foamNoise * 0.45);
                // Two gentle concentric ripple crests moving smoothly toward shore
                float wavePhase = sin(depthDiff * 12.5 - _Time.y * 2.4 + h0 * 2.8);
                float rippleCrest = smoothstep(0.58, 0.90, wavePhase) * shoreMask * (1.0 - contactFoam * 0.45);
                float totalFoam = saturate(contactFoam * 0.96 + rippleCrest * 0.62);

                // Subtle calm surface shimmer away from shore (keeps deep ocean clean so shoreline foam pops)
                float ridge = 1.0 - abs(h0 - h2) * 4.2;
                float nearMask = 1.0 - smoothstep(10.0, 42.0, dist);
                float caustic = smoothstep(0.84, 0.97, ridge) * 0.055 * lerp(0.10, 1.0, nearMask);

                // Ripple normal + Fresnel + Sun Sparkle
                float3 rippleN = normalize(IN.worldNormal + float3((h0 - hx) * 1.25, 0.0, (h0 - hz) * 1.25));
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float fresnel = pow(1.0 - saturate(dot(rippleN, viewDir)), _FresnelPower);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(rippleN, halfVec)), _SparklePower) * 0.55;

                half3 skyRefl = unity_FogColor.rgb * 1.2;
                half3 finalRgb = lerp(waterCol, skyRefl, fresnel * 0.36);
                finalRgb += _FoamColor.rgb * caustic + mainLight.color * spec;
                finalRgb = lerp(finalRgb, _FoamColor.rgb, totalFoam * _FoamColor.a);

                // Seamless blend into horizon fog
                float horizonFade = smoothstep(32.0, 108.0, dist);
                finalRgb = lerp(finalRgb, unity_FogColor.rgb, horizonFade);
                finalRgb = MixFog(finalRgb, IN.fogCoord);

                float alpha = saturate(lerp(_ShallowColor.a, 0.98, depthT) + totalFoam * 0.35);
                alpha = lerp(alpha, 1.0, horizonFade);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}
