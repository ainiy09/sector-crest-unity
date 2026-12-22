Shader "SectorCrest/EchoGhost" {
 Properties { [HDR] _Tint("Tint",Color)=(.7,.2,1.8,.4) }
 SubShader {
 Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
 Pass {
 Tags { "LightMode"="SRPDefaultUnlit" }
 Blend SrcAlpha One
 ZWrite Off Cull Back
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct A {float4 vertex:POSITION;float3 normal:NORMAL;};
 struct V {float4 pos:SV_POSITION;float3 norm:TEXCOORD0;float3 view:TEXCOORD1;};
 half4 _Tint;
 V vert(A v){V o;o.pos=UnityObjectToClipPos(v.vertex);o.norm=UnityObjectToWorldNormal(v.normal);float3 wp=mul(unity_ObjectToWorld,v.vertex).xyz;o.view=_WorldSpaceCameraPos-wp;return o;}
 half4 frag(V i):SV_Target {float rim=pow(1-saturate(dot(normalize(i.norm),normalize(i.view))),2);return half4(_Tint.rgb*(.25+rim),_Tint.a*(.22+.78*rim));}
 ENDCG
 }
 }
}
