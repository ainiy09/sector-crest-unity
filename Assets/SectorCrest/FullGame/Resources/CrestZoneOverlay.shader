Shader "SectorCrest/ZoneOverlay" {
 SubShader {
  Tags { "Queue"="Transparent+70" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Off ZTest LEqual ZWrite Off
   Offset -2, -4
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float3 pos:POSITION; half4 col:COLOR; };
   struct Output { float4 pos:SV_POSITION; half4 col:COLOR; };
   Output vert(Input v){
    Output o;float3 world=TransformObjectToWorld(v.pos);
    // Offset only in depth along the view ray: avoid z-fighting without widening the silhouette.
    float3 delta=GetCameraPositionWS()-world;
    world+=delta*(0.0015/max(length(delta),0.0001));
    o.pos=TransformWorldToHClip(world);o.col=v.col;return o;
   }
   half4 frag(Output i):SV_Target{return i.col;}
   ENDHLSL
  }
 }
}
