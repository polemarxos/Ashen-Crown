// Ashen Crown world surfaces (walls, floors, props): Standard lighting, instanced, and see-through near the
// line between camera and hero (Occlude.cginc). Shadows come from the Standard fallback, so a faded wall
// still casts its shadow.
Shader "AshenCrown/Lit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Metal (R) Smooth (A)", 2D) = "black" {}
        _GlossMapScale ("Smoothness scale", Range(0,1)) = 1
        _HasMS ("Has metal/smooth map", Float) = 0
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "Occlude.cginc"
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap;
        fixed4 _Color;
        half _BumpScale, _GlossMapScale, _HasMS, _Metallic, _Glossiness;
        struct Input { float2 uv_MainTex; float3 worldPos; float4 screenPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            clip(OccludeKeep(IN.worldPos, IN.screenPos));
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 ms = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex)); n.xy *= _BumpScale;
            o.Albedo = c.rgb;
            o.Normal = normalize(n);
            o.Metallic = lerp(_Metallic, ms.r, _HasMS);
            o.Smoothness = lerp(_Glossiness, ms.a * _GlossMapScale, _HasMS);
        }
        ENDCG
    }
    FallBack "Standard"
}
