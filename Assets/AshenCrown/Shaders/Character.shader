// Ashen Crown characters and armour: Standard lighting plus a soft rim light (so figures read against dark
// scenes) and a global wetness that darkens cloth and makes metal glossy in rain. Skin (found by its colour, never
// on metal) lets light wrap round and scatter red at the shadow edge; hair cards let light through the same way.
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
        _Wound ("Wounds (blood, scratches)", Range(0,1)) = 0
        _Cutoff ("Alpha cut-out (0 = solid)", Range(0,1)) = 0
        _EmissionMap ("Glow", 2D) = "black" {}
        _EmissionColor ("Glow colour", Color) = (0,0,0,1)
        _GearTint ("Armour gear colour (a = its metalness)", Color) = (1,1,1,0)
        _GearAmount ("Armour gear strength", Range(0,1)) = 0
        _GearAll ("Gear on non-metal parts", Range(0,1)) = 0
        _GearGlow ("Gear glow", Range(0,2)) = 0
        _SkinScatter ("Skin light scatter", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Skin fullforwardshadows addshadow
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"
        half _SkinScatter;
        struct SurfaceOutputSkin
        {
            fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
            half Skin;   // 0 cloth/metal .. 1 skin (or hair): how much light wraps round and scatters
        };
        inline SurfaceOutputStandard ToStd (SurfaceOutputSkin s)
        {
            SurfaceOutputStandard o;
            o.Albedo = s.Albedo; o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic;
            o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha;
            return o;
        }
        inline half4 LightingSkin (SurfaceOutputSkin s, float3 viewDir, UnityGI gi)
        {
            half4 c = LightingStandard(ToStd(s), viewDir, gi);
            half ndl = dot(s.Normal, gi.light.dir);
            // light that went in where it was bright comes out a little past the shadow line, reddened
            half wrapped = saturate((ndl + 0.55) / 1.55) - saturate(ndl);
            c.rgb += s.Skin * _SkinScatter * max(0, wrapped) * gi.light.color * s.Albedo * half3(1.0, 0.38, 0.24) * 1.1;
            return c;
        }
        inline void LightingSkin_GI (SurfaceOutputSkin s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(ToStd(s), data, gi);
        }
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _EmissionMap;
        fixed4 _Color, _RimColor, _EmissionColor, _GearTint;
        half _BumpScale, _GlossMapScale, _HasMS, _Metallic, _Glossiness, _Rim, _Cutoff, _GearAmount, _GearAll, _GearGlow;
        float _GlobalWet; half _LegWet, _Wound;
        float hash3 (float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
        float vnoise3 (float3 p)
        {
            float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            float a = lerp(lerp(hash3(i), hash3(i + float3(1,0,0)), f.x), lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y);
            float b = lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x), lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y);
            return lerp(a, b, f.z);
        }
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; };

        void surf (Input IN, inout SurfaceOutputSkin o)
        {
            o.Occlusion = 1; o.Alpha = 1;
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            if (_Cutoff > 0) clip(c.a - _Cutoff);   // hair cards, lashes, torn cloth
            fixed4 ms = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            float metal = lerp(_Metallic, ms.r, _HasMS);
            float smooth = lerp(_Glossiness, ms.a * _GlossMapScale, _HasMS);
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex)); n.xy *= _BumpScale; n = normalize(n);
            // equipped armour on scanned bodies: the metal parts (and some of the rest on leather kits) take its finish
            float gear = 0;
            if (_GearAmount > 0.01)
            {
                gear = saturate(max(saturate((metal - 0.08) * 4), _GearAll)) * _GearAmount;
                float lum = dot(c.rgb, float3(0.3, 0.59, 0.11));
                c.rgb = lerp(c.rgb, _GearTint.rgb * (0.35 + lum * 1.3), gear);
                metal = lerp(metal, _GearTint.a, gear);
                smooth = lerp(smooth, max(smooth, 0.45 + _GearTint.a * 0.3), gear);
            }
            float wet = saturate(max(_GlobalWet, _LegWet * saturate((0.6 - IN.worldPos.y) * 6)));
            o.Albedo = c.rgb * (1 - wet * (0.3 - 0.25 * metal));
            // wounds: blood blotches (on cloth and skin) and scratches (on metal) spread as health drops
            if (_Wound > 0.01)
            {
                float3 lp = mul(unity_WorldToObject, float4(IN.worldPos, 1)).xyz * 9;
                float n = vnoise3(lp) * 0.65 + vnoise3(lp * 2.7) * 0.35;
                float blood = saturate((n - (1 - _Wound * 0.75)) * 8);
                float scratch = saturate((abs(frac(lp.y * 3 + n * 4) - 0.5) - 0.47) * 40) * _Wound * metal;
                o.Albedo = lerp(o.Albedo, float3(0.22, 0.015, 0.01), blood * (1 - metal * 0.5));
                o.Albedo += scratch * 0.35;
                smooth = lerp(smooth, 0.55, blood * 0.5);
            }
            // skin by colour: warm, red above green above blue, not too dark or pale, never metal; hair cards count too
            float3 a = c.rgb;
            float warm = saturate((a.r - a.b) * 4 - 0.25) * saturate(1.6 - (a.r - a.b) * 3) * step(a.b, a.g + 0.02) * step(a.g, a.r);
            float skin = warm * saturate((a.r - 0.18) * 5) * saturate((0.97 - a.r) * 8) * saturate(1 - metal * 5);
            o.Skin = max(skin * (1 - gear), _Cutoff > 0 ? 0.6 : 0);
            smooth = lerp(smooth, max(smooth, 0.38), o.Skin * 0.5);   // a faint sheen on skin and hair
            o.Normal = n;
            o.Metallic = metal;
            o.Smoothness = lerp(smooth, max(smooth, 0.78), wet * 0.8);
            float rim = pow(1 - saturate(dot(normalize(IN.viewDir), n)), 3) * _Rim;
            o.Emission = rim * _RimColor.rgb * (unity_AmbientSky.rgb * 1.5 + 0.06)
                       + tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb
                       + _GearTint.rgb * gear * _GearGlow * (0.6 + 0.4 * sin(_Time.y * 2.2 + IN.worldPos.y * 3));
        }
        ENDCG
    }
    FallBack "Standard"
}
