Shader "SectorCrest/Burst65"
{
    Properties { _Liquid("Liquid",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Liquid;
            CBUFFER_END
            struct V {float4 pos:POSITION; float2 uv:TEXCOORD0; half4 col:COLOR;};
            struct F {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 col:COLOR;};
            F vert(V v){
                F o;
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=v.uv*2-1;
                o.col=v.col;
                return o;
            }
            float hash21(float2 p){
                float3 h=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float cloud(float2 p){
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
                            lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
            }
            half4 frag(F i):SV_Target{
                float2 p=i.uv;
                float r=dot(p,p);clip(1-r);
                if(_Liquid>.5){
                    float shine=saturate(1-length(p-float2(-.26,.21))*3.6);
                    return half4(i.col.rgb*(1.34-.72*r)+shine*.7,i.col.a*(1-smoothstep(.57,1,r)));
                }
                float2 q=p*3+float2(.37,-.92)*_Time.y;
                float n=cloud(q)*.61+cloud(q*2.7)*.27+cloud(q*6)*.12;
                float a=(1-smoothstep(.02,.94,r+.54*(.5-n)))*smoothstep(.13,.64,n);
                return half4(i.col.rgb*(.62+1.35*n),a*i.col.a);
            }
            ENDHLSL
        }
    }
}
