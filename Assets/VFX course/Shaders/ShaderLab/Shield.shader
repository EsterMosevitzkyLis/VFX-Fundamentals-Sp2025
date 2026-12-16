Shader "Shield Blockout/Shell"
{
    Properties
    {
        _MainTex ("Body / facets", 2D) = "white" {}
        _Rim ("Upper rim", 2D) = "black" {}
        [Toggle(_FACETS)] _Facets ("Faceted layer", Float) = 0
        _Light ("Brightness", Range(0, 3)) = 1
        [HideInInspector] _Pose ("Radius, visibility, angle, charge", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _FACETS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Rim); SAMPLER(sampler_Rim);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pose;
                float _Light;
            CBUFFER_END
            struct Input { float3 pos: POSITION; float3 normal: NORMAL; float4 color: COLOR; };
            struct Varyings
            {
                float4 clip: SV_POSITION;
                float3 normal: TEXCOORD0;
                float3 eye: TEXCOORD1;
                float weight: TEXCOORD2;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                float s, c;
                sincos(_Pose.z, s, c);
                float2x2 turn = float2x2(c,s,-s,c);
                v.pos.xz = mul(turn, v.pos.xz);
                v.normal.xz = mul(turn, v.normal.xz);
                float3 world = TransformObjectToWorld(v.pos * _Pose.x);
                o.clip = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.eye = GetWorldSpaceViewDir(world);
                o.weight = v.color.r;
                return o;
            }
            half4 frag(Varyings i): SV_Target
            {
                float3 n = normalize(i.normal);
                float facing = saturate(dot(n, normalize(i.eye)));
                float glow = _Pose.y * _Light;
                #if defined(_FACETS)
                    float value = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.5,.5)).r;
                    float edge = pow(1.0 - facing, 2.3);
                    float lit = saturate(dot(n, normalize(float3(-.6,.55,-.4))));
                    float facets = .044 + .69 * edge + _Pose.w * (.21 + .84 * lit);
                    return half4((value * glow * i.weight * facets).xxx, 0);
                #else
                    // Map the supplied rings onto the sphere in view space.
                    float r = sqrt(saturate(1.0 - facing * facing));
                    float up = mul((float3x3)UNITY_MATRIX_V, n).y;
                    float2 centre = float2(.487,.513);
                    float body = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,centre + float2(.392*r,0)).r;
                    float rim = SAMPLE_TEXTURE2D(_Rim,sampler_Rim,float2(.5+.466*r,.5)).r;
                    float cap = smoothstep(-.4,.98,up);
                    float light = .013 + .43 * body + 2.3 * rim * cap * cap;
                    return half4((light * glow).xxx, .60 * saturate(_Pose.y));
                #endif
            }
            ENDHLSL
        }
    }
}
