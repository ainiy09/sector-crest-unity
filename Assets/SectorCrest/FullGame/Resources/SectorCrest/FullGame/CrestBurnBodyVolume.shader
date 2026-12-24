Shader "SectorCrest/BurnBodyVolume"
{
    Properties { _Mode ("Volume type", Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "BurnBodyVolume"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 normal:TEXCOORD2; half fog:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            float hash21(float2 v){return frac(sin(dot(v,float2(127.1,311.7)))*43758.5453);}
            float noise2(float2 v){float2 p=floor(v),f=frac(v);f=f*f*(3-2*f);return lerp(lerp(hash21(p),hash21(p+float2(1,0)),f.x),lerp(hash21(p+float2(0,1)),hash21(p+float2(1,1)),f.x),f.y);}
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=v.positionOS.xyz;
                if(_Mode<.5)
                {
                    float t=_Time.y*8;float high=p.y*p.y;
                    p.x+=sin(t+p.y*7+v.uv.x*6.283185)*.20*high;
                    p.z+=cos(t*.8+p.y*6+v.uv.x*6.283185)*.16*high;
                }
                o.world=TransformObjectToWorld(p);o.positionCS=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);o.uv=v.uv;o.fog=ComputeFogFactor(o.positionCS.z);return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float a=i.uv.x*6.2831853,h=i.uv.y;
                float2 ring=float2(cos(a),sin(a));
                float2 q=ring*3.1+float2(h*3.7,_Time.y*-2.3)+i.world.xz*.19;
                float n=noise2(q),fine=noise2(q*2.7+float2(0,-_Time.y*1.6));
                float view=saturate(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                float edge=smoothstep(.03,.44,view),fade=smoothstep(0,.12,h)*(1-smoothstep(.64,1,h));
                half3 col; float alpha;
                if(_Mode<.5)
                {
                    // Bright hot core near clothing/armor, irregular translucent red/orange edges.
                    float detail=smoothstep(.22,.78,n*.68+fine*.32);
                    float heat=saturate(1-h*1.40+detail*.22);
                    half3 warm=lerp(half3(1.7,.15,.025),half3(3.1,1.35,.17),heat);
                    col=lerp(warm,half3(3.3,2.1,.65),pow(heat,5)*detail);
                    alpha=fade*edge*(.23+.72*detail)*.83;
                }
                else if(_Mode<1.5)
                {
                    float puff=sin(h*3.14159265);float shade=.55+.65*n;
                    col=half3(.24,.205,.175)*shade;
                    alpha=puff*pow(edge,1.6)*(.35+.65*n)*(.4+.6*fine)*.38;
                }
                else
                {
                    col=lerp(half3(1.5,.20,.025),half3(3.0,1.7,.35),view);
                    alpha=saturate(sin(h*3.14159265))*(.45+.53*edge);
                }
                return half4(MixFog(col,i.fog),saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
