// Ashen Crown post-processing for the built-in pipeline: soft-threshold bloom, light colour grade and vignette.
Shader "Hidden/AshenCrown/Post"
{
    Properties { _MainTex ("", 2D) = "white" {} _Bloom ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize; sampler2D _Bloom;
    float _Threshold, _Knee, _Intensity, _Vignette, _Exposure, _Saturation, _Contrast;
    float4 _Tint;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    half3 Box (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }
    half4 fragPre (v2f i) : SV_Target
    {
        half3 c = min(Box(i.uv, 1), 20);
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold + _Knee, 0, 2 * _Knee);
        soft = soft * soft / (4 * _Knee + 1e-4);
        half contrib = max(soft, br - _Threshold) / max(br, 1e-4);
        return half4(c * contrib, 1);
    }
    half4 fragDown (v2f i) : SV_Target { return half4(Box(i.uv, 1), 1); }
    half4 fragUp (v2f i) : SV_Target { return half4(Box(i.uv, 0.5), 1); }
    half4 fragFinal (v2f i) : SV_Target
    {
        half4 c = tex2D(_MainTex, i.uv);
        half3 col = c.rgb * _Exposure + tex2D(_Bloom, i.uv).rgb * _Intensity;
        half l = dot(col, half3(0.2126, 0.7152, 0.0722));
        col = lerp(l.xxx, col, _Saturation);
        col = lerp(0.18, col, _Contrast) * _Tint.rgb;
        float2 d = i.uv - 0.5;
        col *= saturate(1 - dot(d, d) * _Vignette);
        return half4(max(col, 0), c.a);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragPre
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragDown
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragUp
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragFinal
               ENDCG }
    }
}
