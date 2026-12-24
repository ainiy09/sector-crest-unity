Shader "SectorCrest/BomberVolume"
{
    Properties
    {
        [HDR]_Tint("Tint",Color)=(1,1,1,1)
        _Mode("0 Flame / 1 Smoke / 2 Pressure / 3 Dust / 4 Spark / 5 Blood / 6 Grit",Float)=0
        _Fade("Opacity",Range(0,1))=1
        _Phase("Age",Float)=0
        _Seed("Pattern",Float)=0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "BomberGeometry"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Mode, _Fade, _Phase, _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionOS:TEXCOORD0;
                float3 normalWS:TEXCOORD1;
                float3 positionWS:TEXCOORD2;
                float2 uv:TEXCOORD3;
                half4 color:COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionOS=v.positionOS.xyz;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;o.color=v.color;
                return o;
            }
            // Texture-free, cheap interpolated hash for moving turbulent shells.
            float Hash(float3 p)
            {
                p=frac(p*.1031);p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise(float3 p)
            {
                float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                float a=lerp(Hash(i),Hash(i+float3(1,0,0)),f.x);
                float b=lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x);
                float c=lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x);
                float d=lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x);
                return lerp(lerp(a,b,f.y),lerp(c,d,f.y),f.z);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 N=normalize(i.normalWS+1e-5),V=normalize(_WorldSpaceCameraPos.xyz-i.positionWS);
                float facing=saturate(abs(dot(N,V)));
                float diffuse=.45+.55*saturate(dot(N,normalize(float3(.45,.82,.26))));
                if(_Mode>3.5)
                {
                    float3 c=i.color.rgb*_Tint.rgb;
                    if(_Mode<4.5)c*=2.6; // emissive ember
                    else if(_Mode<5.5)c=c*diffuse+pow(saturate(dot(N,normalize(V+float3(0,1,0)))),12)*.15;
                    else c*=diffuse;
                    return half4(c,saturate(i.color.a*_Fade));
                }

                float3 p=i.positionOS*3.4+float3(_Seed*.19,-_Phase*2.3,_Seed*.12+_Phase*.5);
                float n=Noise(p)*.71+Noise(p*2.1+9.2)*.29;
                if(_Mode<.5)
                {
                    // Heterogeneous hot interior, darker cellular margin. Soft silhouette;
                    // a stack of actual 3-D shells, not a solid ball or camera sprite.
                    float billow=smoothstep(.22,.62,n);
                    float a=pow(facing,.45)*(.24+.76*billow);
                    float hot=smoothstep(.44,.77,n)*(1-saturate(_Phase)*.58);
                    float3 c=lerp(_Tint.rgb*.70,float3(3.2,1.8,.47),hot);
                    return half4(c,saturate(_Fade*a));
                }
                if(_Mode<1.5)
                {
                    float a=pow(facing,.72)*smoothstep(.20,.70,n);
                    float3 c=_Tint.rgb*(.54+.52*diffuse+.30*n);
                    return half4(c,saturate(_Fade*a));
                }
                if(_Mode<2.5)
                {
                    float crest=smoothstep(.13,.41,i.uv.y)*(1-smoothstep(.56,.85,i.uv.y));
                    float waveNoise=.27+.73*smoothstep(.16,.78,n);
                    float a=crest*waveNoise*(.44+.56*facing);
                    return half4(_Tint.rgb*(.87+.28*n),saturate(_Fade*a));
                }
                // Earth dust in a broader, low toroidal shell. Soft turbulent gaps,
                // bounded alpha, no emission or refraction requirement.
                float shape=smoothstep(.04,.31,i.uv.y)*(1-smoothstep(.65,.94,i.uv.y));
                float a=shape*pow(facing,.48)*smoothstep(.25,.68,n);
                return half4(_Tint.rgb*(.68+.46*n),saturate(_Fade*a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
