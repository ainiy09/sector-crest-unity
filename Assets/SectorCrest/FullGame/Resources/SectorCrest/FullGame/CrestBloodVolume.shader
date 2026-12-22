Shader "SectorCrest/BloodVolume"
{
    Properties
    {
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Gloss("Wet sheen", Range(0,1)) = .65
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Gloss;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS=p.positionCS;o.positionWS=p.positionWS;
                o.normalWS=TransformObjectToWorldNormal(input.normalOS);
                o.color=input.color*_BaseColor;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 n=SafeNormalize(input.normalWS);
                Light l=GetMainLight();
                half3 v=GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 h=SafeNormalize(v+l.direction);
                half diffuse=.55h+.45h*abs(dot(n,l.direction));
                half3 ambient=max(SampleSH(n),half3(.24h,.24h,.24h));
                half spec=pow(saturate(abs(dot(n,h))),lerp(12.0h,48.0h,_Gloss))*_Gloss*.24h;
                half3 rgb=input.color.rgb*(ambient+diffuse*max(l.color,half3(.12h,.12h,.12h))*.65h)+l.color*spec;
                return half4(rgb,input.color.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings VertDepth(Attributes input)
            {
                Varyings o;o.positionCS=TransformObjectToHClip(input.positionOS.xyz);return o;
            }
            half4 FragDepth(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
