Shader "PulseArena/PrismMobile"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        // Keep this pass independent of URP includes and pipeline initialization.
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Tint;
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR0; };
            Varyings vert(float4 positionOS : POSITION, half4 color : COLOR0)
            {
                Varyings o;
                o.positionCS = UnityObjectToClipPos(positionOS);
                o.color = color * _Tint;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.color; }
            ENDCG
        }
    }
    FallBack Off
}
