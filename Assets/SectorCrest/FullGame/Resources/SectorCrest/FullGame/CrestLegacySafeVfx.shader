Shader "SectorCrest/LegacySafeVfx"
{
 Properties
 {
  [MainColor]_Color("Tint",Color)=(1,1,1,1)
  [MainTexture]_MainTex("Texture",2D)="white"{}
  _Style("Style",Float)=0
  [Enum(UnityEngine.Rendering.BlendMode)]_DstBlend("Destination blend",Float)=10
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Blend SrcAlpha [_DstBlend]
   ZWrite Off ZTest LEqual Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;float4 _MainTex_ST;float _Style;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
   struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD1;float3 normalWS:TEXCOORD2;float2 uv:TEXCOORD0;half4 color:COLOR;};
   Varyings vert(Attributes i)
   {
    Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
    o.world=TransformObjectToWorld(i.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.uv=TRANSFORM_TEX(i.uv,_MainTex);o.color=i.color;return o;
   }
   half4 frag(Varyings i):SV_Target
   {
    if(_Style<.5) { float edge=saturate(1-abs(i.uv.y*2-1));return half4(i.color.rgb*_Color.rgb,i.color.a*_Color.a*edge); }
    if(_Style<1.5)
    {
     float4 t=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
     float2 q=(i.uv-.5)*2;
     float feather=1-smoothstep(.72,1.0,dot(q,q));
     return half4(t.rgb*_Color.rgb,saturate(t.a*_Color.a*feather));
    }
    // Never draw an opaque volume, including when a camera is inside the mesh.
    float3 v=normalize(_WorldSpaceCameraPos-i.world);
    float rim=pow(1-saturate(abs(dot(normalize(i.normalWS),v))),4);
    return half4(_Color.rgb,saturate(_Color.a*.18*rim));
   }
   ENDHLSL
  }
 }
}
