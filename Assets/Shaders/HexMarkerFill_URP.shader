Shader "ProjectDungeons/HexMarkerFill_URP"
{
    Properties
    {
        _BaseColor ("Fill Color", Color) = (1.0, 0.55, 0.12, 0.24)
        _EdgeColor ("Edge Glow Color", Color) = (1.0, 0.72, 0.22, 0.52)
        _PulseSpeed ("Pulse Speed", Float) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "HexMarkerFill"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                float _PulseSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);
                float rim = smoothstep(0.60, 0.96, IN.uv.x);
                half3 rgb = lerp(_BaseColor.rgb, _EdgeColor.rgb, rim);
                float alpha = lerp(_BaseColor.a, _EdgeColor.a, rim) * pulse;
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
