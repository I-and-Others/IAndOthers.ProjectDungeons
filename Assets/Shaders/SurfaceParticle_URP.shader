Shader "ProjectDungeons/SurfaceParticle_URP"
{
    Properties
    {
        _ShapeMode ("Shape (0=Soft,1=Flame,2=Spark,3=Ripple)", Float) = 0
        _Intensity ("Brightness", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+6"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SurfaceParticle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                float _ShapeMode;
                float _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0;
                float alpha = 0.0;
                half3 rgb = IN.color.rgb * _Intensity;

                if (_ShapeMode > 0.5 && _ShapeMode < 1.5)
                {
                    // Stylized teardrop flame tongue with brighter warm core
                    float y = IN.uv.y; // 0=base, 1=tip
                    float taper = lerp(0.85, 0.05, pow(saturate(y), 0.72));
                    float wobble = sin(y * 8.0 + _Time.y * 12.0) * 0.14 * y;
                    float dx = abs(p.x + wobble) / max(0.08, taper);
                    float mask = (1.0 - smoothstep(0.35, 1.0, dx)) * smoothstep(0.0, 0.20, y) * (1.0 - smoothstep(0.72, 1.0, y));
                    float core = (1.0 - smoothstep(0.0, 0.55, dx)) * (1.0 - smoothstep(0.15, 0.72, y));
                    rgb = lerp(rgb, half3(1.0, 0.92, 0.55) * _Intensity, core * 0.75);
                    alpha = mask;
                }
                else if (_ShapeMode >= 1.5 && _ShapeMode < 2.5)
                {
                    // Sharp glowing spark / ember diamond
                    float r = length(p);
                    alpha = pow(saturate(1.0 - r), 2.2);
                    rgb *= 1.35;
                }
                else if (_ShapeMode >= 2.5)
                {
                    // Crisp thin expanding water droplet ripple ring
                    float r = length(p);
                    float ring = 1.0 - smoothstep(0.0, 0.14, abs(r - 0.78));
                    alpha = ring;
                }
                else
                {
                    // Soft puff (smoke, steam, mist, poison cloud)
                    float r = length(p);
                    float s = saturate(1.0 - r);
                    alpha = s * s * (3.0 - 2.0 * s);
                }

                return half4(rgb, saturate(alpha * IN.color.a));
            }
            ENDHLSL
        }
    }
}
