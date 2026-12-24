Shader "SectorCrest/CrestShotSpray"
{
    Properties { _MainTex ("Spray", 2D)="black" {} _CrestTint ("Tint/Opacity",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Spray"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _CrestTint;
            CBUFFER_END
            struct V { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half alpha:TEXCOORD1; };
            F vert(V a) { F o; o.positionCS=TransformObjectToHClip(a.positionOS.xyz); o.uv=a.uv; o.alpha=a.color.a; return o; }
            half4 frag(F i):SV_Target { half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv); return half4(c.rgb*_CrestTint.rgb,c.a*i.alpha*_CrestTint.a); }
            ENDHLSL
        }
    }
}
