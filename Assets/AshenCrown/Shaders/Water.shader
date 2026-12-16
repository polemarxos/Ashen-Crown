// Ashen Crown water: dark, glossy, gently rippling surface that mirrors the sky and nearby fires, with rain
// rings when it rains (_GlobalRain). _Puddle > 0 fades the edges of a disc into the ground.
Shader "AshenCrown/Water"
{
    Properties
    {
        _Color ("Colour", Color) = (0.02,0.035,0.03,1)
        _Smooth ("Smoothness", Range(0,1)) = 0.94
        _Ripple ("Ripple strength", Range(0,1)) = 0.35
        _Puddle ("Puddle (soft round edge)", Float) = 0
        _Seed ("Seed", Float) = 0
        _MainTex ("Unused (UVs)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        LOD 200
        ZWrite Off
        Offset -1, -1
        CGPROGRAM
        #pragma surface surf Standard alpha:fade
        #pragma target 3.0
        fixed4 _Color; half _Smooth, _Ripple, _Puddle, _Seed;
        float _GlobalRain;
        struct Input { float3 worldPos; float2 uv_MainTex; };
        sampler2D _MainTex;

        float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float vnoise (float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
        }
        // height of the surface: slow swell plus rain rings
        float H (float2 p)
        {
            float t = _Time.y;
            float h = (vnoise(p * 1.3 + t * 0.12) + vnoise(p * 2.7 - t * 0.17) * 0.5) * 0.08;
            if (_GlobalRain > 0.01)
            {
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * 2.2 + k * 17.3;
                    float2 cell = floor(q), f = frac(q) - 0.5;
                    float rnd = hash(cell + k);
                    float age = frac(t * 0.9 + rnd);
                    float2 off = float2(hash(cell + 3.1), hash(cell + 7.7)) - 0.5;
                    float d = length(f - off * 0.6);
                    float r = age * 0.45;
                    h += exp(-pow((d - r) * 40, 2)) * (1 - age) * 0.05 * _GlobalRain;
                }
            }
            return h;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.worldPos.xz + _Seed;
            float e = 0.04;
            float h0 = H(p), hx = H(p + float2(e, 0)), hz = H(p + float2(0, e));
            float3 n = normalize(float3(-(hx - h0) / e * _Ripple, 1, -(hz - h0) / e * _Ripple));
            o.Normal = normalize(float3(n.x, n.z, n.y));   // tangent space of a flat, upward surface
            o.Albedo = _Color.rgb;
            o.Metallic = 0;
            o.Smoothness = _Smooth;
            float a = _Color.a;
            if (_Puddle > 0)
            {
                float2 uv = IN.uv_MainTex * 2 - 1;
                float edge = length(uv) + (vnoise(p * 1.7) - 0.5) * 0.45;
                a *= saturate((1 - edge) * 4);
            }
            o.Alpha = a;
        }
        ENDCG
    }
    FallBack "Transparent/Diffuse"
}
