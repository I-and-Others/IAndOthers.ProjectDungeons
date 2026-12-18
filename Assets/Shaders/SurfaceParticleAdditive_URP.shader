Shader "ProjectDungeons/SurfaceParticleAdditive_URP"
{
    Properties
    {
        _ShapeMode ("Shape (0=Soft,1=Flame,2=Spark,3=Ripple)", Float) = 1
        _Intensity ("Brightness", Float) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+7"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SurfaceParticleAdditive"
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
                    // Stylized teardrop flame tongue with hot white-gold core
                    float y = IN.uv.y;
                    float taper = lerp(0.82, 0.06, pow(saturate(y), 0.75));
                    float wobble = sin(y * 9.0 + _Time.y * 13.0) * 0.13 * y;
                    float dx = abs(p.x + wobble) / max(0.08, taper);
                    float mask = (1.0 - smoothstep(0.32, 1.0, dx)) * smoothstep(0.0, 0.18, y) * (1.0 - smoothstep(0.70, 1.0, y));
                    float core = (1.0 - smoothstep(0.0, 0.50, dx)) * (1.0 - smoothstep(0.12, 0.68, y));
                    rgb = lerp(rgb, half3(1.0, 0.94, 0.56) * _Intensity, core * 0.72);
                    alpha = mask;
                }
                else if (_ShapeMode >= 1.5 && _ShapeMode < 2.5)
                {
                    float r = length(p);
                    alpha = pow(saturate(1.0 - r), 2.1);
                }
                else if (_ShapeMode >= 2.5)
                {
                    float r = length(p);
                    alpha = 1.0 - smoothstep(0.0, 0.14, abs(r - 0.78));
                }
                else
                {
                    float r = length(p);
                    float s = saturate(1.0 - r);
                    alpha = s * s;
                }

                return half4(rgb, saturate(alpha * IN.color.a));
            }
            ENDHLSL
        }
    }
}
