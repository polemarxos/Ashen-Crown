// Ashen Crown portal surface: a swirling vortex of light that bends what is behind it, drawn on a quad.
// The quad's UV (0..1) is the opening; the vortex is an ellipse filling it with a ragged, glowing rim.
Shader "AshenCrown/Portal"
{
    Properties
    {
        _Color ("Glow", Color) = (1, 0.45, 0.15, 1)
        _Deep ("Deep", Color) = (0.12, 0.02, 0.01, 1)
        _Speed ("Spin speed", Float) = 0.6
        _Twist ("Twist", Float) = 5
        _Refract ("Refraction", Float) = 0.035
        _Bright ("Brightness", Float) = 2.2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        GrabPass { "_PortalGrab" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _PortalGrab;
            fixed4 _Color, _Deep;
            float _Speed, _Twist, _Refract, _Bright;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 grab : TEXCOORD1; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.grab = ComputeGrabScreenPos(o.pos);
                return o;
            }

            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm (float2 p)
            {
                float s = 0, a = 0.5;
                for (int i = 0; i < 4; i++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 c = (i.uv - 0.5) * 2;                       // -1..1 across the opening
                float r = length(c);
                float ang = atan2(c.y, c.x);
                // ragged rim: the opening's edge wavers
                float edgeN = fbm(float2(ang * 2.5, t * 0.7));
                float rim = 0.86 + 0.1 * edgeN;
                float inside = saturate((rim - r) * 14);
                if (inside <= 0.001) discard;
                // the vortex: arms wound tighter toward the centre, turning, drifting inward
                float swirlA = ang + t * _Speed + _Twist * (1 - r);
                float2 sp = float2(cos(swirlA), sin(swirlA)) * (r * 3 + 0.5);
                float n1 = fbm(sp * 1.6 + float2(0, -t * 0.9));
                float n2 = fbm(sp * 3.7 + float2(t * 0.4, 0));
                float arms = saturate(0.5 + 0.5 * sin(swirlA * 3 + n1 * 5 - r * 6));
                float energy = saturate(n1 * 0.8 + n2 * 0.5) * (0.35 + 0.65 * arms);
                // what lies behind bends round the vortex
                float2 g = i.grab.xy / i.grab.w;
                float2 bend = float2(cos(swirlA), sin(swirlA)) * _Refract * (1 - r) * (0.5 + n1);
                fixed3 behind = tex2D(_PortalGrab, g + bend).rgb;
                // deep at the heart, bright arms, a hot band just inside the rim
                float core = saturate(1 - r * 1.3);
                float band = saturate(1 - abs(r - rim + 0.06) * 12);
                fixed3 col = lerp(_Deep.rgb, _Color.rgb, energy) * (0.6 + energy * _Bright);
                col += _Color.rgb * band * (1.2 + edgeN) * _Bright * 0.6;
                col = lerp(col, _Deep.rgb * 0.6, core * 0.55 * (1 - energy));
                float a = inside * saturate(0.55 + energy * 0.6 + band);
                col = lerp(behind, col, saturate(a + 0.15));
                return fixed4(col, inside);
            }
            ENDCG
        }
    }
    FallBack Off
}
