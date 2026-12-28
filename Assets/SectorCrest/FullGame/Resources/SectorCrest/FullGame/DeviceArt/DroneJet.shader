Shader "SectorCrest/DeviceArt/DroneJet"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Name "Hover plume cosmetic"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float y=saturate(i.uv.y);
                // Mild visual modulation along the tapered plume; the tail disappears.
                float ripple=0.77+0.23*sin(y*31.0-_Time.y*18.0+sin(i.uv.x*6.283)*1.8);
                float fade=pow(saturate(1-y),1.85)*smoothstep(0,.045,y)*ripple;
                half3 col=lerp(half3(.60,.88,1.0),half3(.12,.33,.92),smoothstep(.06,.68,y))*1.6;
                return half4(col,fade*.62);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
