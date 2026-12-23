Shader "PulseArena/AlloySurface"
{
    Properties
    {
        _MainTex ("Alloy lookup", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Tint;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = UnityObjectToClipPos(positionOS);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return tex2D(_MainTex,i.uv) * _Tint; }
            ENDCG
        }
    }
    FallBack Off
}
