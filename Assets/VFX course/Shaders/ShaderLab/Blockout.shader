Shader "Shield Blockout/Unlit"
{
    Properties
    {
        _MainTex ("Blockout texture", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 1
        _Light ("Brightness", Float) = 1
        [HideInInspector] _Gain ("Animated brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One [_DstBlend]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Light;
                float _Gain;
            CBUFFER_END
            struct Input { float3 pos: POSITION; float2 uv: TEXCOORD0; float4 color: COLOR; };
            struct Varyings { float4 clip: SV_POSITION; float2 uv: TEXCOORD0; float light: TEXCOORD1; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.light = v.color.r * v.color.a * _Light * _Gain;
                return o;
            }
            half4 frag(Varyings i): SV_Target
            {
                half intensity = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).r * i.light;
                return half4(intensity.xxx,0);
            }
            ENDHLSL
        }
    }
}
