Shader "SectorCrest/ClassAtmosphere"
{
 Properties
 {
  _Tint("Tint",Color)=(1,1,1,1)
  _Style("Style",Float)=0
  _Strength("Strength",Float)=1
  _Phase("Phase",Float)=0
  [Enum(UnityEngine.Rendering.BlendMode)]_DstBlend("Destination blend",Float)=10
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
  Pass
  {
   Name "ClassAtmosphere"
   Tags {"LightMode"="SRPDefaultUnlit"}
   Blend SrcAlpha [_DstBlend]
   ZWrite Off ZTest LEqual Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Tint;
   float _Style,_Strength,_Phase;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
   struct Varyings {float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 normalWS:TEXCOORD2; half4 color:COLOR;};
   Varyings vert(Attributes i)
   {
    Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
    o.world=TransformObjectToWorld(i.positionOS.xyz); o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.uv=i.uv;o.color=i.color;return o;
   }
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
   half4 frag(Varyings i):SV_Target
   {
    float2 uv=i.uv;float t=_Time.y;float st=_Style;float4 c=_Tint;
    if(st<0.5){return half4(i.color.rgb*c.rgb,saturate(i.color.a*c.a*_Strength));}
    float nearFade=smoothstep(.12,.75,distance(_WorldSpaceCameraPos,i.world));
    if(st<1.5)
    {
     // Multi-scale low-contrast, feathered aerosol / smoke; no hard sprite outline.
     float2 p=(uv-.5)*2;float n=noise(uv*5+float2(t*.06,-t*.04));float fine=noise(uv*13-float2(t*.09,t*.04));
     float a=pow(saturate(1-dot(p,p)),1.6)*smoothstep(.15,.80,n*.72+fine*.28);
     return half4(c.rgb*max(i.color.rgb,.14)*(.65+.35*n),min(.10,saturate(a*c.a*i.color.a*_Strength*.48))*nearFade);
    }
    if(st<2.5)
    {
     // Rising flame tongues: advected turbulent texture and tapering top, core-to-ember ramp.
     float2 p=uv;float x=abs(p.x-.5)*2;float n=noise(float2(p.x*7,p.y*5-t*2.7));float f=noise(float2(p.x*15,p.y*10-t*4.3));
     float w=lerp(.83,.03,pow(saturate(p.y),.82));float body=(1-smoothstep(w-.12,w+.08,x+(n-.5)*.49))*(1-smoothstep(.57,1.0,p.y));
     body*=smoothstep(.07,.55,n*.64+f*.36);float hot=saturate((1-p.y)*1.5+n*.26-x*.55);
     float3 rgb=lerp(float3(.55,.055,.006),float3(2.3,.83,.14),pow(hot,1.8))*c.rgb;
     return half4(rgb,saturate(body*c.a*i.color.a*_Strength)*nearFade);
    }
    if(st<3.5)
    {
     // Very subtle dielectric field. Only a rim and faint irregular refraction-like wisps.
     float3 nv=normalize(i.normalWS);float3 v=normalize(_WorldSpaceCameraPos-i.world);
     float rim=pow(1-saturate(abs(dot(nv,v))),5.4);float n=noise(i.world.xz*.52+float2(t*.07,t*.04));
     float a=(.11*rim*rim+.006*pow(n,5)*rim)*c.a*_Strength;
     return half4(c.rgb,saturate(a)*nearFade);
    }
    if(st<4.5)
    {
     // Ghost is real avatar geometry, but low-alpha irregular scan fragments;
     // deliberately avoids a solid colored skin or wrapping halo.
     float3 v=normalize(_WorldSpaceCameraPos-i.world);
     float rim=pow(1-saturate(abs(dot(normalize(i.normalWS),v))),4);
     float scan=pow(.5+.5*sin(i.world.y*215+t*19),12);
     float broken=smoothstep(.25,.78,noise(i.world.xz*21+float2(i.world.y*4,t*.08)));
     return half4(c.rgb*(.65+.35*rim),saturate((.008+.105*rim+.31*scan*broken)*c.a*_Strength)*nearFade);
    }
    // Soft sub-pixel ember/particle silhouette, avoid luminous flat squares.
    float2 p=(uv-.5)*2;float a=pow(saturate(1-dot(p,p)),1.9);
    return half4(c.rgb*i.color.rgb,saturate(a*c.a*i.color.a*_Strength)*nearFade);
   }
   ENDHLSL
  }
 }
}
