Shader "SectorCrest/IncubatorAmberFx"
{
 Properties { [HDR] _Tint("Tint",Color)=(2,1,.04,.65) }
 SubShader { Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"} Pass { Blend SrcAlpha One ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 positionOS:POSITION;};struct V{float4 positionCS:SV_POSITION;};float4 _Tint;
 V Vert(A x){V o;o.positionCS=TransformObjectToHClip(x.positionOS.xyz);return o;}half4 Frag(V x):SV_Target{return _Tint;}
 ENDHLSL
 } }
}
