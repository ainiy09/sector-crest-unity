Shader "SectorCrest/CinematicAcidDrop"
{
    Properties { _CrestTint("Liquid tint",Color)=(.4,.62,.06,1) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent"}
        Pass
        {
            Name "Wet volumetric bead"
            Tags {"LightMode"="SRPDefaultUnlit"}
            Cull Back ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CrestTint;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;};
            V vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.world=TransformObjectToWorld(i.positionOS.xyz);o.n=TransformObjectToWorldNormal(i.normalOS);return o;}
            half4 frag(V i):SV_Target
            {
                half3 n=normalize(i.n);half3 eye=SafeNormalize(GetWorldSpaceViewDir(i.world));
                Light light=GetMainLight();half3 l=SafeNormalize(light.direction+half3(.09h,.15h,.03h));
                half ndl=saturate(dot(n,l));half f=1-saturate(dot(n,eye));
                half spec=pow(saturate(dot(n,SafeNormalize(l+eye))),36.0h);
                half3 diffuse=_CrestTint.rgb*(.43h+.47h*ndl+.10h*f*f);
                half3 sheen=half3(.93h,.98h,.70h)*(.18h*spec+.045h*f*f*f);
                return half4(diffuse+sheen,_CrestTint.a);
            }
            ENDHLSL
        }
    }
}
