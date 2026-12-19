Shader "PulseArena/Prism"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Input { float3 point : POSITION; half4 color : COLOR; };
            struct Output { float4 clip : SV_POSITION; half4 color : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                o.clip = TransformObjectToHClip(v.point);
                o.color = v.color * _Tint;
                return o;
            }
            half4 Frag(Output i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
