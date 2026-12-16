// Ashen Crown outdoor ground: three texture layers (play floor, path, hills) blended by vertex colour
// (r = hill, g = path), world-space UVs, height-aware blending and optional wetness.
Shader "AshenCrown/Ground"
{
    Properties
    {
        _ATex ("Floor", 2D) = "white" {}  _ANor ("Floor normal", 2D) = "bump" {}  _AMs ("Floor metal/smooth", 2D) = "black" {}
        _BTex ("Hills", 2D) = "white" {}  _BNor ("Hills normal", 2D) = "bump" {}  _BMs ("Hills metal/smooth", 2D) = "black" {}
        _CTex ("Path", 2D) = "white" {}   _CNor ("Path normal", 2D) = "bump" {}   _CMs ("Path metal/smooth", 2D) = "black" {}
        _Scale ("Metres per tile (floor, hills, path)", Vector) = (3, 4, 3, 0)
        _Wet ("Wet", Range(0,1)) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        sampler2D _ATex, _ANor, _AMs, _BTex, _BNor, _BMs, _CTex, _CNor, _CMs;
        float4 _Scale; float _Wet; fixed4 _Tint;
        struct Input { float3 worldPos; float4 col; float3 wn; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.col = v.color;
            o.wn = UnityObjectToWorldNormal(v.normal);
        }

        // hills: triplanar on slopes (no stretching), plus a second, larger scale to hide tiling
        fixed4 Hill (float3 p, float3 n)
        {
            float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
            float s = _Scale.y;
            fixed4 c = tex2D(_BTex, p.zy / s) * w.x + tex2D(_BTex, p.xz / s) * w.y + tex2D(_BTex, p.xy / s) * w.z;
            fixed4 big = tex2D(_BTex, p.xz / (s * 3.7) + 0.31);
            return lerp(c, c * (0.75 + big * 0.5), 0.5);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 w = IN.worldPos.xz;
            float2 ua = w / _Scale.x, ub = w / _Scale.y, uc = w / _Scale.z;
            float3 wn = normalize(IN.wn);
            fixed4 a = tex2D(_ATex, ua), b = Hill(IN.worldPos, wn), c = tex2D(_CTex, uc);
            // height-ish blend: darker crevices of a layer give way first
            float hill = saturate(IN.col.r), path = saturate(IN.col.g) * (1 - hill);
            float ha = dot(a.rgb, 0.33), hb = dot(b.rgb, 0.33), hc = dot(c.rgb, 0.33);
            hill = saturate((hill - 0.5) * 3 + (hb - ha) * 1.5 + 0.5) * step(0.001, IN.col.r);
            path = saturate((path - 0.5) * 3 + (hc - ha) * 1.5 + 0.5) * step(0.001, IN.col.g) * (1 - hill);
            float base = 1 - hill - path;
            fixed3 alb = a.rgb * base + b.rgb * hill + c.rgb * path;
            float flat = saturate((wn.y - 0.55) * 3);   // the top-down normal map only fits gentle ground
            float3 nb = lerp(float3(0, 0, 1), UnpackNormal(tex2D(_BNor, ub)), flat);
            float3 n = UnpackNormal(tex2D(_ANor, ua)) * base + nb * hill + UnpackNormal(tex2D(_CNor, uc)) * path;
            float sm = tex2D(_AMs, ua).a * base + tex2D(_BMs, ub).a * hill + tex2D(_CMs, uc).a * path;
            // wet ground: darker, glossier, flatter in the hollows
            float wet = _Wet * saturate(1.2 - (ha * base + hb * hill + hc * path) * 1.5);
            o.Albedo = alb * _Tint.rgb * (1 - wet * 0.35);
            o.Normal = normalize(lerp(n, float3(0, 0, 1), wet * 0.5));
            o.Smoothness = lerp(sm, 0.62, wet);
            o.Metallic = 0;
            o.Occlusion = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
