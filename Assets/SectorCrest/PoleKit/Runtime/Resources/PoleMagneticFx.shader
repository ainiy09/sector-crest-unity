Shader "SectorCrest/PoleMagneticFx"
{
    Properties { [HDR] _Tint ("Tint", Color) = (0.25,0.65,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Tint;
            struct V { float4 vertex : POSITION; half4 color : COLOR; };
            struct F { float4 vertex : SV_POSITION; half4 color : COLOR; };
            F vert(V v) { F o; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color; return o; }
            half4 frag(F i) : SV_Target { return _Tint * i.color; }
            ENDCG
        }
    }
    Fallback Off
}
