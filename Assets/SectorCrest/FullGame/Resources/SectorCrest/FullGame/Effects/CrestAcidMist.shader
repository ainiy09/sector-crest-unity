Shader "SectorCrest/CinematicAcidMist"
{
    Properties { _CrestTint("Vapour tint",Color)=(.5,.65,.23,.14) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
        Pass
        {
            Name "Soft atmospheric mesh puff"
            Tags {"LightMode"="SRPDefaultUnlit"}
            Cull Back ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CrestTint;
            CBUFFER_END
            struct A { float4 positionOS:POSITION;float3 normalOS:NORMAL; };
            struct V { float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1; };
            V vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.world=TransformObjectToWorld(i.positionOS.xyz);o.n=TransformObjectToWorldNormal(i.normalOS);return o;}
            half4 frag(V i):SV_Target
            {
                half3 n=normalize(i.n);half3 eye=SafeNormalize(GetWorldSpaceViewDir(i.world));
                half center=pow(saturate(dot(n,eye)),1.9h);
                float wave=sin(dot(i.world,float3(8.7,3.8,6.6))-_Time.y*1.6)*sin(dot(i.world,float3(4.5,6.9,-4.0))+_Time.y*.7);
                half alpha=_CrestTint.a*center*(.66h+.34h*wave);
                return half4(_CrestTint.rgb,alpha);
            }
            ENDHLSL
        }
    }
}
