Shader "SectorCrest/ZoneOverlay" {
 SubShader {
  Tags { "Queue"="Transparent+70" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Off ZTest LEqual ZWrite On
   Offset -1, -2
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float3 pos:POSITION; half4 col:COLOR; };
   struct Output { float4 pos:SV_POSITION; half4 col:COLOR; };
   Output vert(Input v){Output o;o.pos=TransformObjectToHClip(v.pos);o.col=v.col;return o;}
   half4 frag(Output i):SV_Target{return i.col;}
   ENDHLSL
  }
 }
}
