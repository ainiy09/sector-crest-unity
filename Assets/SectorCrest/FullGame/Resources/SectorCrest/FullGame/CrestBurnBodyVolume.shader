Shader "SectorCrest/BurnBodyVolume"
{
    Properties
    {
        _Mode ("Volume type", Float)=0
        _NoiseTex ("Shared tileable turbulence", 3D)="white" {}
    }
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
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE3D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 eye:TEXCOORD1;
                float3 world:TEXCOORD2;
                half3 normal:TEXCOORD3;
                float2 uv:TEXCOORD4;
                float seed:TEXCOORD5;
                half fog:TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local=v.positionOS.xyz;
                // Convert camera in the instanced vertex path; no fragment dependence on instance id.
                o.eye=TransformWorldToObject(GetCameraPositionWS());
                o.world=TransformObjectToWorld(o.local);o.positionCS=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);o.uv=v.uv;
                float3 origin=TransformObjectToWorld(float3(0,0,0));
                o.seed=dot(origin,float3(.137,.317,.231));
                o.fog=ComputeFogFactor(o.positionCS.z);return o;
            }
            float3 Turb(float3 q){return SAMPLE_TEXTURE3D(_NoiseTex,sampler_NoiseTex,q).rgb;}
            float RiseFade(float h){return smoothstep(0,.085,h)*(1-smoothstep(.72,1,h));}
            float4 Fire(float3 p,float seed)
            {
                float h=saturate(p.y);
                // Coarse advecting curl distorts the slender core; a second octave tears gaps
                // into the upper half, so one volume has multiple flickering flame tongues.
                float time=_Time.y;
                float3 q=float3(p.x*.31+seed,h*.74-time*.68,p.z*.31-seed*.77);
                float3 broad=Turb(q);
                float2 curl=(broad.rb-.5)*(.31+h*.65);
                float2 radial=p.xz-curl;
                float width=.23+.45*sin(h*3.14159265)*(1-h*.64);
                width=max(.10,width*(.77+broad.r*.34));
                float coreDist=length(radial)/max(width,.05);
                float3 fine=Turb(float3(p.x*.75-seed*.63,h*1.65-time*1.45,p.z*.75+seed*.33));
                float cut=smoothstep(.38,.73,fine.g*.57+broad.g*.43+(1-h)*.14);
                float edge=1-smoothstep(.18,1.03,coreDist+(fine.r-.5)*(.30+h*.52));
                float dense=RiseFade(h)*cut*edge;
                float heat=saturate((1-h)*.71+(1-smoothstep(.0,.83,coreDist))*.45+(fine.r-.5)*.14);
                // Linear HDR but restrained: soot-red translucent edge --> amber --> gold/white core.
                float3 col=lerp(float3(.29,.021,.005),float3(2.45,.31,.035),smoothstep(.10,.65,heat));
                col=lerp(col,float3(3.8,1.42,.20),smoothstep(.56,.94,heat));
                col=lerp(col,float3(4.0,2.65,.78),smoothstep(.90,1,heat)*edge*.64);
                return float4(col,dense*3.4);
            }
            float4 Smoke(float3 p,float seed)
            {
                float h=saturate(p.y),time=_Time.y;
                float3 q=float3(p.x*.32+seed,h*.62-time*.19,p.z*.32-seed);
                float3 broad=Turb(q),fine=Turb(q*2.25+float3(.37,-time*.18,.21));
                float2 curl=(broad.rb-.5)*(.52+h*.31);
                float width=.24+.39*h+.16*sin(h*3.14159265);
                float dist=length(p.xz-curl)/max(width,.06);
                float edge=1-smoothstep(.15,1.03,dist+(fine.r-.5)*.32);
                float fade=smoothstep(0,.19,h)*(1-smoothstep(.56,1,h));
                float irregular=smoothstep(.19,.73,broad.g*.68+fine.g*.32);
                float3 soot=lerp(float3(.034,.031,.029),float3(.16,.145,.131),broad.r);
                return float4(soot,fade*edge*irregular*.91);
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if(_Mode>1.5)
                {
                    // Tiny incandescent streaks, not glowing balls.
                    float hot=saturate(1-i.uv.y*.75);
                    half3 col=lerp(half3(1.7,.20,.02),half3(3.1,1.55,.32),hot);
                    float alpha=saturate(sin(i.uv.y*3.14159265));
                    return half4(MixFog(col,i.fog)*alpha,alpha);
                }
                float3 d=normalize(i.local-i.eye);
                float3 safeD=d+float3(d.x>=0?1e-5:-1e-5,d.y>=0?1e-5:-1e-5,d.z>=0?1e-5:-1e-5);
                float3 inv=rcp(safeD);
                float3 tA=(float3(-1,0,-1)-i.eye)*inv;
                float3 tB=(float3(1,1,1)-i.eye)*inv;
                float3 nearA=min(tA,tB),farA=max(tA,tB);
                float start=max(0,max(nearA.x,max(nearA.y,nearA.z)));
                float end=min(farA.x,min(farA.y,farA.z));
                float span=end-start;if(span<=0)discard;
                // Bounded 7-sample emission/absorption integration. One draw per visual type.
                // The texture has three independent periodic channels, so no expensive fractal
                // hash loops and no geometry-based ball surface. Premultiplied back-to-front blend.
                const int STEPS=7;
                float stepLen=span/STEPS;
                float trans=1;
                float3 accum=0;
                // Spatially stable per-pixel dither reduces slice banding at the edge.
                float jitter=frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))*.75487766+.5)*.56+.22;
                [unroll] for(int step=0;step<STEPS;step++)
                {
                    float3 p=i.eye+d*(start+(step+jitter)*stepLen);
                    float4 field;
                    if(_Mode<.5)field=Fire(p,i.seed);
                    else field=Smoke(p,i.seed);
                    float alpha=1-exp(-field.a*stepLen);
                    accum+=trans*alpha*field.rgb;trans*=1-alpha;
                }
                float a=1-trans;if(a<.006)discard;
                half3 fogged=MixFog((half3)(accum/max(a,.001)),i.fog);
                return half4(fogged*a,a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
