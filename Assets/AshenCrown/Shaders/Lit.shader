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
        _AntiTile ("Break up tiling (world surfaces)", Float) = 0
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
        half _BumpScale, _GlossMapScale, _HasMS, _Metallic, _Glossiness, _AntiTile;

        // smooth value noise for the anti-tiling blend and the broad light/dark patches
        float Hash21 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float VNoise (float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
        }
        struct Input { float2 uv_MainTex; float3 worldPos; float4 screenPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            clip(OccludeKeep(IN.worldPos, IN.screenPos));
            float2 uv = IN.uv_MainTex;
            fixed4 c = tex2D(_MainTex, uv);
            fixed4 ms = tex2D(_MetallicGlossMap, uv);
            float3 n = UnpackNormal(tex2D(_BumpMap, uv));
            if (_AntiTile > 0.5)
            {
                // a second, rotated and shifted copy of the texture blended in by a slow noise over the world,
                // and broad light/dark patches, so big floors and walls stop showing the same tile in rows
                float2 wp = IN.worldPos.xz + IN.worldPos.y * float2(0.73, 1.31);
                float w = smoothstep(0.38, 0.62, VNoise(wp * 0.16));
                const float cs = 0.4536, sn = 0.8912;   // cos/sin 63 degrees
                float2 uv2 = float2(uv.x * cs - uv.y * sn, uv.x * sn + uv.y * cs) * 0.87 + float2(0.37, 0.61);
                fixed4 c2 = tex2D(_MainTex, uv2);
                fixed4 ms2 = tex2D(_MetallicGlossMap, uv2);
                float3 n2 = UnpackNormal(tex2D(_BumpMap, uv2));
                n2.xy = float2(n2.x * cs + n2.y * sn, -n2.x * sn + n2.y * cs);   // back into the first copy's tangent frame
                c = lerp(c, c2, w); ms = lerp(ms, ms2, w); n = normalize(lerp(n, n2, w));
                float patch = VNoise(wp * 0.045 + 11.3) * 0.7 + VNoise(wp * 0.21 + 3.1) * 0.3;
                c.rgb *= lerp(0.82, 1.1, patch);
            }
            c *= _Color;
            n.xy *= _BumpScale;
            o.Albedo = c.rgb;
            o.Normal = normalize(n);
            o.Metallic = lerp(_Metallic, ms.r, _HasMS);
            o.Smoothness = lerp(_Glossiness, ms.a * _GlossMapScale, _HasMS);
        }
        ENDCG
    }
    FallBack "Standard"
}
