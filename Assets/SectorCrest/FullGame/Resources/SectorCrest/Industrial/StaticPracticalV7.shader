Shader "SectorCrest/StaticPracticalV7"
{
    // Static authored/generated floor irradiance overlay. Multiply-ish RGB
    // blending keeps the original albedo, normals and flashlight shading.
    // No additional-light variant or shadow pass.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            Name "StaticFloor"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend DstColor One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 energy : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.energy = v.color.rgb;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Fade the multiplier to zero through the same map fog.
                return half4(MixFogColor(i.energy, half3(0,0,0), i.fogFactor), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
