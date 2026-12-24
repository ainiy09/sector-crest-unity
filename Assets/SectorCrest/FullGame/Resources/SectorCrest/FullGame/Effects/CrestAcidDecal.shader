Shader "SectorCrest/CinematicAcidDecal"
{
    Properties { _BaseMap("Original RGBA puddle", 2D)="white" {} _CrestTint("Opacity",Color)=(1,1,1,1) }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent"}
        Pass
        {
            Name "Flat translucent floor decal"
            Tags {"LightMode"="SRPDefaultUnlit"}
            Cull Off ZWrite Off ZTest LEqual Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _CrestTint;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);return o;}
            half4 frag(V i):SV_Target
            {
                half4 splat=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                // No geometry height, rim, glow, or second green tint. The supplied art already contains foam/colour.
                return half4(splat.rgb,splat.a*_CrestTint.a);
            }
            ENDHLSL
        }
    }
}
