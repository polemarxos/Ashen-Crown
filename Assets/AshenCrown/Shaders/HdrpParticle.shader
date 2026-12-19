// HDRP branch: effects (sparks, flames, smoke, trails, rings) — unlit, coloured by the particle's vertex colour and
// _TintColor, additive or alpha-blended (_SrcBlend/_DstBlend). Drawn in HDRP's transparent forward pass. The camera's
// exposure is fixed at EV 0 (HdrpBridge), so colours need no exposure scaling.
Shader "AshenCrown/HdrpParticle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1,1,1,1)
        _Color ("Color", Color) = (1,1,1,1)
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _TintColor; float4 _Color; float _SrcBlend; float _DstBlend;
            CBUFFER_END

            struct A { float3 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };

            V vert (A a)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(a);
                float3 w = TransformObjectToWorld(a.pos);
                o.pos = TransformWorldToHClip(w);
                o.col = a.col * _TintColor * _Color;
                o.uv = a.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }

            float4 frag (V i) : SV_Target
            {
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.col;
                c.rgb *= GetCurrentExposureMultiplier();
                return c;
            }
            ENDHLSL
        }
    }
}
