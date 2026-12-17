Shader "ProjectDungeons/StylizedHexSurface_URP"
{
    Properties
    {
        _BaseColor      ("Base Color", Color) = (1.0, 0.35, 0.08, 0.85)
        _SecondaryColor ("Secondary Accent", Color) = (0.35, 0.08, 0.02, 0.85)
        _EmissionColor  ("Emission Accent", Color) = (1.1, 0.35, 0.05, 1.0)
        _FlowSpeed      ("Flow Speed", Float) = 1.2
        _NoiseScale     ("Noise Scale", Float) = 3.6
        _PulseSpeed     ("Pulse Speed", Float) = 2.4
        _SurfaceMode    ("Mode (0=Liquid,1=Fire,2=Poison,3=Ice,4=Electric,5=Oil)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0; // uv.x = radial dist 0..1 from hex center, uv.y = angle
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float2 uv          : TEXCOORD1;
                float  fogCoord    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondaryColor;
                half4 _EmissionColor;
                float _FlowSpeed;
                float _NoiseScale;
                float _PulseSpeed;
                float _SurfaceMode;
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

            float Fbm(float2 p)
            {
                float v = 0.0;
                v += Noise(p) * 0.55;
                v += Noise(p * 2.1 + float2(5.3, -2.7)) * 0.30;
                v += Noise(p * 4.3 + float2(-3.1, 7.9)) * 0.15;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.worldPos = wp;
                OUT.uv = IN.uv;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 p = IN.worldPos.xz * _NoiseScale;

                float n1 = Fbm(p + float2(t * 0.45, -t * 0.32));
                float n2 = Fbm(p * 1.45 - float2(t * 0.38, t * 0.52) + float2(n1 * 0.8, -n1 * 0.8));

                // Soft feathered organic hex edge using uv.x (radial 0..1) perturbed by noise
                float radial = IN.uv.x;
                float organicEdge = radial + (n1 - 0.5) * 0.16;
                float edgeMask = 1.0 - smoothstep(0.76, 0.98, organicEdge);
                float rimBand = smoothstep(0.58, 0.82, organicEdge) * edgeMask;

                half3 col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, smoothstep(0.22, 0.78, n2));
                half3 emit = half3(0, 0, 0);
                float pulse = 0.82 + 0.18 * sin(_Time.y * _PulseSpeed + n1 * 6.28);

                if (_SurfaceMode > 0.5 && _SurfaceMode < 1.5)
                {
                    // FIRE: dark charred crust + molten glowing ember veins (never blown-out white)
                    float ember = smoothstep(0.52, 0.82, n2);
                    col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, ember);
                    emit = _EmissionColor.rgb * pow(ember, 1.5) * pulse * 0.95;
                    emit += _EmissionColor.rgb * rimBand * 0.35;
                }
                else if (_SurfaceMode >= 1.5 && _SurfaceMode < 2.5)
                {
                    // POISON: swirling toxic pools + bright acid bubbles
                    float bubble = smoothstep(0.68, 0.86, Noise(p * 2.2 + float2(0.0, t * 0.6)));
                    col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, n2);
                    emit = _EmissionColor.rgb * (bubble * 0.85 + rimBand * 0.25) * pulse;
                }
                else if (_SurfaceMode >= 2.5 && _SurfaceMode < 3.5)
                {
                    // ICE: faceted crystalline frost with sharp veins
                    float facet = abs(n1 - n2) * 2.6;
                    float crystal = smoothstep(0.45, 0.85, 1.0 - facet);
                    col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, crystal);
                    emit = _EmissionColor.rgb * (crystal * 0.45 + rimBand * 0.45);
                }
                else if (_SurfaceMode >= 3.5 && _SurfaceMode < 4.5)
                {
                    // ELECTRIC: dark charged water with sharp animated crackling arcs
                    float arc = 1.0 - abs(Noise(p * 2.8 + float2(t * 2.6, -t * 1.9)) - 0.5) * 9.0;
                    arc = saturate(arc);
                    col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, n1 * 0.7);
                    emit = _EmissionColor.rgb * (arc * 1.25 + rimBand * 0.35);
                }
                else if (_SurfaceMode >= 4.5)
                {
                    // OIL: glossy obsidian black with subtle iridescent rainbow sheen
                    float sheen = smoothstep(0.52, 0.78, n2);
                    half3 irid = half3(0.12, 0.08, 0.20) * sheen + half3(0.05, 0.14, 0.16) * (1.0 - sheen);
                    col = _BaseColor.rgb + irid * 0.75;
                    emit = half3(0.06, 0.05, 0.10) * rimBand;
                }
                else
                {
                    // WATER / BLOOD: rippling translucent pool with crisp caustic line
                    float caustic = smoothstep(0.66, 0.88, 1.0 - abs(n1 - n2) * 3.0);
                    col = lerp(_SecondaryColor.rgb, _BaseColor.rgb, n1);
                    emit = _EmissionColor.rgb * (caustic * 0.55 + rimBand * 0.25);
                }

                half3 finalRgb = col + emit;
                finalRgb = MixFog(finalRgb, IN.fogCoord);
                float finalAlpha = saturate(_BaseColor.a * edgeMask * (0.78 + 0.22 * n1));
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
