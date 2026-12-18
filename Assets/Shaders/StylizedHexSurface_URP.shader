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
        _SurfaceMode    ("Mode (0=Wet,1=Fire,2=Poison,3=Ice,4=Electric,5=Oil,6=Blood)", Float) = 0
        _WaterClipY     ("Water Clip Height Y", Float) = -0.14
        _UseWaterClip   ("Enable Water Clip", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0; // uv.x = radial dist 0..1 from hex center
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondaryColor;
                half4 _EmissionColor;
                float _FlowSpeed;
                float _NoiseScale;
                float _PulseSpeed;
                float _SurfaceMode;
                float _WaterClipY;
                float _UseWaterClip;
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
                v += Noise(p * 2.15 + float2(5.3, -2.7)) * 0.30;
                v += Noise(p * 4.30 + float2(-3.1, 7.9)) * 0.15;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.worldPos = wp;
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Strictly clip surface VFX above water plane so ocean/riverbed/under-bridge water NEVER burns!
                float waterFade = 1.0;
                if (_UseWaterClip > 0.5)
                {
                    clip(IN.worldPos.y - _WaterClipY);
                    waterFade = smoothstep(_WaterClipY, _WaterClipY + 0.075, IN.worldPos.y);
                }

                float t = _Time.y * _FlowSpeed;
                float2 wp = IN.worldPos.xz;
                float2 p = wp * _NoiseScale;

                float n1 = Fbm(p + float2(t * 0.35, -t * 0.25));
                float n2 = Fbm(p * 1.45 - float2(t * 0.30, t * 0.45) + float2(n1 * 0.75, -n1 * 0.75));
                float nStatic = Fbm(wp * 2.1 + 7.3);

                // Organic hex edge feathering using radial distance perturbed by noise
                float radial = IN.uv.x;
                float organicEdge = radial + (nStatic - 0.5) * 0.22;
                float edgeMask = 1.0 - smoothstep(0.68, 0.98, organicEdge);
                float rimBand = smoothstep(0.45, 0.78, organicEdge) * edgeMask;

                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed + n1 * 6.2831);
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float3 nrm = normalize(IN.worldNormal + float3((n1 - 0.5) * 0.25, 0.0, (n2 - 0.5) * 0.25));
                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(nrm, halfVec)), 48.0);
                float fresnel = pow(1.0 - saturate(dot(nrm, viewDir)), 3.0);

                half3 finalRgb = _BaseColor.rgb;
                float finalAlpha = _BaseColor.a;

                if (_SurfaceMode > 0.5 && _SurfaceMode < 1.5)
                {
                    // FIRE: rich vivid crimson-orange-gold flames (reads hot & punchy under ACES daytime lighting!)
                    float flameCore = smoothstep(0.28, 0.80, n2 + (1.0 - radial) * 0.20);
                    float hotTongue = smoothstep(0.58, 0.90, n1 * 0.62 + n2 * 0.58);
                    float scorchEdge = smoothstep(0.18, 0.50, nStatic) * (1.0 - flameCore);

                    half3 crimson = half3(0.76, 0.09, 0.02);
                    half3 orange  = half3(1.00, 0.28, 0.02);
                    half3 gold    = half3(1.00, 0.66, 0.12);
                    half3 ash     = half3(0.22, 0.06, 0.03);

                    finalRgb = lerp(ash, crimson, saturate(flameCore * 1.35));
                    finalRgb = lerp(finalRgb, orange, smoothstep(0.30, 0.72, flameCore));
                    finalRgb = lerp(finalRgb, gold, hotTongue * pulse * 0.85);
                    finalRgb += half3(0.95, 0.22, 0.02) * (hotTongue * 0.48 + flameCore * 0.24) * pulse;

                    float flameAlpha = saturate(flameCore * 0.88 + scorchEdge * 0.24 + hotTongue * 0.32);
                    finalAlpha = flameAlpha * edgeMask * 0.92;
                }
                else if (_SurfaceMode >= 1.5 && _SurfaceMode < 2.5)
                {
                    // POISON: swirling vibrant emerald acid puddle with popping bubbles
                    float poolMask = smoothstep(0.28, 0.55, nStatic * 0.65 + (1.0 - radial) * 0.55);
                    float bubble = smoothstep(0.68, 0.88, Noise(p * 2.4 + float2(0.0, t * 0.75)));
                    finalRgb = lerp(_SecondaryColor.rgb, _BaseColor.rgb, n2);
                    finalRgb += _EmissionColor.rgb * (bubble * 0.85 + rimBand * 0.25) * pulse;
                    finalRgb += mainLight.color * spec * 0.45;
                    finalAlpha = poolMask * edgeMask * 0.76;
                }
                else if (_SurfaceMode >= 2.5 && _SurfaceMode < 3.5)
                {
                    // ICE: crisp frosted crystalline glaze with specular sparkle
                    float facet = abs(n1 - n2) * 2.8;
                    float crystal = smoothstep(0.42, 0.86, 1.0 - facet);
                    finalRgb = lerp(_SecondaryColor.rgb, _BaseColor.rgb, crystal);
                    finalRgb += _EmissionColor.rgb * (crystal * 0.35 + rimBand * 0.45) + mainLight.color * spec * 0.95;
                    finalAlpha = edgeMask * (0.48 + 0.34 * crystal);
                }
                else if (_SurfaceMode >= 3.5 && _SurfaceMode < 4.5)
                {
                    // ELECTRIFIED WATER: glossy glistening puddles with crackling jagged cyan lightning arcs
                    float poolMask = smoothstep(0.26, 0.54, nStatic * 0.62 + (1.0 - radial) * 0.52);
                    float arcNoise = Noise(p * 2.8 + float2(t * 2.9, -t * 2.2));
                    float arc = saturate(1.0 - abs(arcNoise - 0.5) * 10.5);
                    float arc2 = saturate(1.0 - abs(Noise(p * 4.1 - float2(t * 3.4, t * 1.8)) - 0.5) * 11.5);
                    float totalArc = saturate(arc + arc2 * 0.75);
                    half3 wetTint = lerp(half3(0.06, 0.24, 0.46), half3(0.14, 0.52, 0.84), fresnel * 0.75 + 0.25);
                    finalRgb = wetTint + mainLight.color * spec * 0.9 + half3(0.55, 0.95, 1.45) * totalArc * 1.25;
                    finalAlpha = saturate(poolMask * 0.62 + totalArc * 0.45) * edgeMask;
                }
                else if (_SurfaceMode >= 4.5 && _SurfaceMode < 5.5)
                {
                    // OIL: glossy dark irregular tar puddles with unmistakable iridescent blue-purple-gold sheen
                    float poolMask = smoothstep(0.28, 0.52, nStatic * 0.72 + (1.0 - radial) * 0.52);
                    float sheen = smoothstep(0.42, 0.78, n2);
                    half3 irid = lerp(half3(0.10, 0.34, 0.42), half3(0.36, 0.16, 0.46), sheen);
                    finalRgb = _BaseColor.rgb + irid * (fresnel * 0.90 + 0.55) + mainLight.color * spec * 1.45;
                    finalAlpha = poolMask * edgeMask * 0.82;
                }
                else if (_SurfaceMode >= 5.5)
                {
                    // BLOOD: glossy dark crimson wet puddle
                    float poolMask = smoothstep(0.30, 0.56, nStatic * 0.72 + (1.0 - radial) * 0.50);
                    finalRgb = lerp(_SecondaryColor.rgb, _BaseColor.rgb, n1) + mainLight.color * spec * 0.90;
                    finalAlpha = poolMask * edgeMask * 0.76;
                }
                else
                {
                    // WET / WATER ON LAND: authentic glistening damp sheen + irregular clear puddles + droplet ripples!
                    // NOT a thick opaque blue hex decal — shows real terrain beneath with sparkling moisture!
                    float puddleNoise = Fbm(wp * 1.9 + 3.1);
                    float puddle = smoothstep(0.42, 0.62, puddleNoise + (1.0 - radial) * 0.22);
                    float dampRing = smoothstep(0.26, 0.52, puddleNoise + (1.0 - radial) * 0.26) * (1.0 - puddle);

                    // Animated concentric rain/water ripple ring inside wet puddles
                    float2 cellUv = frac(wp * 0.95) - 0.5;
                    float ripPhase = frac(_Time.y * 0.55 + Hash21(floor(wp * 0.95)) * 3.7);
                    float ripDist = length(cellUv);
                    float ripple = (1.0 - smoothstep(0.0, 0.05, abs(ripDist - ripPhase * 0.42))) * (1.0 - ripPhase) * puddle;

                    half3 skySheen = half3(0.48, 0.78, 0.96);
                    half3 wetDarken = half3(0.04, 0.14, 0.24);
                    half3 puddleCol = lerp(half3(0.10, 0.40, 0.68), skySheen, saturate(fresnel * 0.95 + 0.18));
                    puddleCol += mainLight.color * spec * 1.35 + half3(0.75, 0.94, 1.0) * ripple * 0.85;

                    finalRgb = lerp(wetDarken, puddleCol, puddle);
                    finalAlpha = (dampRing * 0.26 + puddle * (0.44 + fresnel * 0.24 + ripple * 0.35)) * edgeMask;
                }

                finalRgb = MixFog(finalRgb, IN.fogCoord);
                finalAlpha = saturate(finalAlpha * waterFade);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
