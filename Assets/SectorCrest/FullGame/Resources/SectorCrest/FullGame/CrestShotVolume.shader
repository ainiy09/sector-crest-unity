Shader "SectorCrest/CrestShotVolume"
{
    Properties { _CrestTint ("Tint and opacity", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Volume"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _CrestTint;
            CBUFFER_END
            struct V { float4 positionOS : POSITION; float4 color : COLOR; float3 normalOS : NORMAL; };
            struct F { float4 positionCS : SV_POSITION; half alpha : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            F vert(V a)
            {
                F o;
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.alpha = a.color.a;
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                return o;
            }
            half4 frag(F i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS + half3(0,0.001h,0));
                half lit = 0.60h + 0.40h * saturate(0.5h + dot(normalWS, half3(-0.49h,0.75h,0.45h)) * 0.5h);
                half hot = saturate(max(_CrestTint.r,max(_CrestTint.g,_CrestTint.b))-0.57h);
                return half4(_CrestTint.rgb * lerp(lit,1,hot), _CrestTint.a * i.alpha);
            }
            ENDHLSL
        }
    }
}
