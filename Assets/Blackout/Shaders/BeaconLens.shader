Shader "Blackout/BeaconLens"
{
    Properties
    {
        [HDR] _Tint ("Glow color", Color) = (1,1,1,1)
        _Rate ("Animation rate", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Rate;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float height : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.height = positionOS.y;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half light = 0.80h + 0.20h * sin(_Time.y * _Rate * 6.28318h);
                return half4(MixFog(_Tint.rgb * light, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
