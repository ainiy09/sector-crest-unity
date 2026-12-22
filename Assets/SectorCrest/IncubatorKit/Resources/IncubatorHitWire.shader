Shader "Hidden/SectorCrest/IncubatorHitWire"
{
 Properties { _Color("Color", Color)=(1,1,1,1) }
 SubShader
 {
  Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A { float4 positionOS : POSITION; };
   struct V { float4 positionCS : SV_POSITION; };
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;
   CBUFFER_END
   V Vert(A x) { V o; o.positionCS=TransformObjectToHClip(x.positionOS.xyz); return o; }
   half4 Frag(V x) : SV_Target { return _Color; }
   ENDHLSL
  }
 }
}
