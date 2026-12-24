Shader "SectorCrest/CinematicWavePressure"
{
    Properties
    {
        _WaveTint ("Tint", Color) = (0.6,0.8,1,1)
        _WaveAlpha ("Opacity", Range(0,1)) = 1
        _WavePhase ("Phase", Float) = 0
        _WaveMode ("Geometry mode", Float) = 0
        _WaveAngle ("Cone half angle (rad)", Float) = 0.523599
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CinematicPressure"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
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
                float4 _WaveTint;
                float _WaveAlpha, _WavePhase, _WaveMode, _WaveAngle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 local : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float hash(float2 p)
            {
                return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
            }
            float noise2(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.positionOS.xyz;
                if (_WaveMode > 2.5 && _WaveMode < 3.5)
                {
                    float r=length(p.xy), a=r*_WaveAngle;
                    p=float3(p.xy/max(r,0.0001)*sin(a),cos(a));
                }
                else if (_WaveMode < 0.5)
                {
                    // Crest perturbation is vertical only: the radial front never overshoots.
                    p.y *= 0.83 + 0.17*sin(v.uv.x*62.83185 + _WavePhase*7);
                }
                o.positionWS=TransformObjectToWorld(p);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;
                o.local=p;
                o.fogFactor=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float gauss(float x) { return exp(-x*x); }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float alpha=0, shade=1;
                float u=i.uv.x,v=i.uv.y;
                float2 periodic=float2(cos(u*6.2831853),sin(u*6.2831853));
                float n=noise2(periodic*float2(17,17)+float2(v*4,_WavePhase*3));
                float n2=noise2(periodic*float2(43,43)+float2(v*8,-_WavePhase*5));
                if (_WaveMode < 0.5)
                {
                    // Transparent irregular pressure sheet with a narrow pale roll on top.
                    float edge=saturate(sin(v*3.14159265));
                    float roll=gauss((v-.67+(n-.5)*.09)*15);
                    alpha=edge*(.25+.75*n)*(.46+.54*n2)*.74 + roll*.33;
                    shade=.55 + n*.34 + roll*.56;
                }
                else if (_WaveMode < 1.5)
                {
                    float crest=gauss((v-.72+(n-.5)*.16)*6.5);
                    alpha=crest*(.35+.65*n2)*(.6+.4*n);
                    shade=.72+.56*crest;
                }
                else if (_WaveMode < 2.5)
                {
                    alpha=saturate(sin(v*3.14159265))* (.64+.28*n);
                    shade=.68+.25*n;
                }
                else if (_WaveMode < 3.5)
                {
                    // Curved radial compression arcs with gaps and a bright torn rim.
                    float rim=gauss((v-.87+(n-.5)*.075)*16);
                    float filaments=pow(saturate(.5+.5*sin(u*81.6814+v*34+n*7-_WavePhase*6)),8);
                    float band=gauss((v-.55+(n-.5)*.13)*10);
                    alpha=(.10+.17*n2)*saturate(sin(v*3.14159265)) +
                        rim*(.36+.5*n2) + band*filaments*.23;
                    alpha *= 1-smoothstep(.97,1,v);
                    shade=.82+.48*rim+.20*band;
                }
                else
                {
                    float3 N=normalize(i.normalWS);
                    float face=abs(dot(N,GetWorldSpaceNormalizeViewDir(i.positionWS)));
                    if (_WaveMode < 4.5)
                    {
                        // True small dust volumes, soft silhouettes, no camera-facing cards.
                        alpha=pow(saturate(face),1.6)*(.35+.65*n)*(.45+.55*n2);
                        shade=.78+.38*n;
                    }
                    else
                    {
                        alpha=.94;
                        shade=.48+.50*abs(dot(N,normalize(float3(.3,1,.4))))+.12*n;
                    }
                }
                half3 col=MixFog(_WaveTint.rgb*shade,i.fogFactor);
                return half4(col,saturate(alpha*_WaveAlpha*_WaveTint.a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
