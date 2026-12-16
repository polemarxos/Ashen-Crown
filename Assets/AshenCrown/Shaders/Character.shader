// Ashen Crown characters and armour: Standard lighting plus a soft rim light (so figures read against dark
// scenes) and a global wetness that darkens cloth and makes metal glossy in rain.
Shader "AshenCrown/Character"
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
        _Rim ("Rim light", Range(0,1)) = 0.35
        _RimColor ("Rim colour", Color) = (0.55,0.6,0.7,1)
        _LegWet ("Wet legs (wading)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap;
        fixed4 _Color, _RimColor;
        half _BumpScale, _GlossMapScale, _HasMS, _Metallic, _Glossiness, _Rim;
        float _GlobalWet; half _LegWet;
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 ms = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            float metal = lerp(_Metallic, ms.r, _HasMS);
            float smooth = lerp(_Glossiness, ms.a * _GlossMapScale, _HasMS);
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex)); n.xy *= _BumpScale; n = normalize(n);
            float wet = saturate(max(_GlobalWet, _LegWet * saturate((0.6 - IN.worldPos.y) * 6)));
            o.Albedo = c.rgb * (1 - wet * (0.3 - 0.25 * metal));
            o.Normal = n;
            o.Metallic = metal;
            o.Smoothness = lerp(smooth, max(smooth, 0.78), wet * 0.8);
            float rim = pow(1 - saturate(dot(normalize(IN.viewDir), n)), 3) * _Rim;
            o.Emission = rim * _RimColor.rgb * (unity_AmbientSky.rgb * 1.5 + 0.06);
        }
        ENDCG
    }
    FallBack "Standard"
}
