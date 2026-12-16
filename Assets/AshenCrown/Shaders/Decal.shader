// Ashen Crown ground decals: blood, scorch marks and cracks laid flat on the floor, lit like the floor.
Shader "AshenCrown/Decal"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Shape (alpha)", 2D) = "white" {}
        _Smooth ("Smoothness", Range(0,1)) = 0.2
        _Fade ("Fade", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 200
        ZWrite Off
        Offset -2, -2
        CGPROGRAM
        #pragma surface surf Standard alpha:fade
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color; half _Smooth, _Fade;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = _Color.rgb * t.rgb;
            o.Smoothness = _Smooth * t.a;
            o.Metallic = 0;
            o.Alpha = t.a * _Color.a * _Fade;
        }
        ENDCG
    }
    FallBack Off
}
