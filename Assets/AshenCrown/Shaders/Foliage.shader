// Ashen Crown foliage: alpha-cut leaves and grass, lit on both sides, swaying in the wind, GPU-instanced.
Shader "AshenCrown/Foliage"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _AlphaTex ("Alpha", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Cutoff ("Cutoff", Range(0,1)) = 0.45
        _Wind ("Wind", Float) = 0.05
        _Wet ("Wet", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard vertex:vert alphatest:_Cutoff addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0
        sampler2D _MainTex, _AlphaTex, _BumpMap;
        fixed4 _Color;
        float _Wind, _Wet;
        float4 _Benders[8];
        #include "Occlude.cginc"
        struct Input { float2 uv_MainTex; float facing : VFACE; float3 worldPos; float4 screenPos; };

        void vert (inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float baseY = unity_ObjectToWorld._m13;
            float h = max(0, wp.y - baseY);
            float t = _Time.y;
            float sway = sin(t * 1.6 + wp.x * 0.55 + wp.z * 0.35) + 0.35 * sin(t * 3.7 + wp.x * 1.7);
            float3 off = float3(sway, 0, sway * 0.6) * _Wind * h;
            // pushed aside (and flattened) where someone walks through
            for (int i = 0; i < 8; i++)
            {
                float4 b = _Benders[i];
                float2 dxz = wp.xz - b.xz;
                float dl = length(dxz);
                float k = saturate(1 - dl / max(b.w, 1e-3)) * saturate(h * 2.5);
                off.xz += (dl > 1e-3 ? dxz / dl : float2(0, 0)) * k * 0.45 * min(h, 0.8);
                off.y -= k * h * 0.45;
            }
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, off);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            clip(OccludeKeep(IN.worldPos, IN.screenPos));
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb * (1 - _Wet * 0.25);
            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            n.z *= IN.facing > 0 ? 1 : -1;
            o.Normal = n;
            o.Smoothness = 0.12 + _Wet * 0.4;
            o.Metallic = 0;
            o.Alpha = tex2D(_AlphaTex, IN.uv_MainTex).r;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/VertexLit"
}
