// Ashen Crown post-processing for the built-in pipeline: ambient occlusion, sun shafts, soft-threshold bloom,
// light colour grade and vignette.
Shader "Hidden/AshenCrown/Post"
{
    Properties { _MainTex ("", 2D) = "white" {} _Bloom ("", 2D) = "black" {} _AO ("", 2D) = "white" {} _Shafts ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize; sampler2D _Bloom;
    float _Threshold, _Knee, _Intensity, _Vignette, _Exposure, _Saturation, _Contrast;
    float4 _Tint, _GradeLo, _GradeHi;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    sampler2D_float _CameraDepthTexture;
    sampler2D _AO, _Shafts;
    float _AORadius, _AOStrength, _AOOn, _ShaftsOn;
    float4 _SunPos, _ShaftColor;
    float4x4 _CamToWorld;
    float4 _HFog;        // x density, y falloff per metre, z base height, w on
    float4 _HFogColor, _HFogSunDir, _HFogSunColor, _CamPos;   // _CamPos from C#: _WorldSpaceCameraPos is not reliable inside a blit

    // a single broken pixel (NaN or infinity, e.g. from a degenerate normal) would spread through blur and bloom
    // and black out the whole screen: every read of the frame drops such values (comparisons with NaN are false)
    float4 SafeTex (sampler2D t, float2 uv)
    {
        float4 c = tex2D(t, uv);
        bool ok = c.r >= 0 && c.g >= 0 && c.b >= 0 && c.r < 60000 && c.g < 60000 && c.b < 60000;
        return ok ? c : float4(0, 0, 0, 1);
    }

    float EyeDepth (float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv)); }
    float3 ViewPos (float2 uv, float d)
    {
        float2 p = uv * 2 - 1;
        return float3(p.x / unity_CameraProjection._m00 * d, p.y / unity_CameraProjection._m11 * d, d);
    }
    // ambient occlusion from the depth buffer (normal-oriented hemisphere samples in screen space)
    half4 fragAO (v2f i) : SV_Target
    {
        float d = EyeDepth(i.uv);
        if (d > 70) return 1;
        float3 P = ViewPos(i.uv, d);
        float3 N = normalize(cross(ddy(P), ddx(P)));
        if (N.z > 0) N = -N;
        float jitter = frac(sin(dot(i.uv * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453);
        float rad = _AORadius * unity_CameraProjection._m11 * 0.5 / d;
        float occ = 0;
        const int K = 12;
        for (int k = 0; k < K; k++)
        {
            float a = (k + jitter) * 2.3999;
            float rr = rad * (k + 1.0 + jitter) / K;
            float2 o = float2(cos(a), sin(a)) * rr;
            o.x *= _ScreenParams.y / _ScreenParams.x;
            float2 suv = i.uv + o;
            float3 S = ViewPos(suv, EyeDepth(suv));
            float3 v = S - P;
            float len = length(v);
            occ += max(0, dot(v / max(len, 1e-4), N) - 0.12) * saturate(1 - len / (_AORadius * 1.6));
        }
        occ /= K;
        float ao = saturate(1 - occ * _AOStrength);
        ao = lerp(ao, 1, saturate((d - 40) / 30));
        return half4(ao, ao, ao, 1);
    }
    half4 fragAOBlur (v2f i) : SV_Target
    {
        float d0 = EyeDepth(i.uv);
        float sum = 0, wsum = 0;
        for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
            {
                float2 uv = i.uv + float2(x, y) * _MainTex_TexelSize.xy;
                float w = 1 / (1 + abs(EyeDepth(uv) - d0) * 4);
                sum += SafeTex(_MainTex, uv).r * w; wsum += w;
            }
        float ao = sum / wsum;
        return half4(ao, ao, ao, 1);
    }
    // sun shafts: bright sky behind the scene, smeared toward the sun
    half4 fragShaftMask (v2f i) : SV_Target
    {
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
        float sky = Linear01Depth(raw) > 0.995 ? 1 : 0;
        half3 c = SafeTex(_MainTex, i.uv).rgb;
        float2 d = (i.uv - _SunPos.xy); d.x *= _ScreenParams.x / _ScreenParams.y;
        float near = saturate(1 - length(d) * 1.4);
        return half4(c * sky * (0.35 + near * near * 1.5), 1);
    }
    half4 fragShaftBlur (v2f i) : SV_Target
    {
        float2 delta = (_SunPos.xy - i.uv) / 24.0 * 0.9;
        float2 uv = i.uv;
        half3 acc = 0; float wgt = 1;
        for (int k = 0; k < 24; k++) { acc += SafeTex(_MainTex, uv).rgb * wgt; wgt *= 0.93; uv += delta; }
        return half4(acc / 10.0, 1);
    }
    half3 Box (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        half3 s = SafeTex(_MainTex, uv + o.xy).rgb + SafeTex(_MainTex, uv + o.zy).rgb + SafeTex(_MainTex, uv + o.xw).rgb + SafeTex(_MainTex, uv + o.zw).rgb;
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
        half4 c = SafeTex(_MainTex, i.uv);
        half ao = lerp(1, tex2D(_AO, i.uv).r, _AOOn);

        half3 col = c.rgb * ao;
        // height fog: thick near the ground, thinning with height; lit toward the sun
        if (_HFog.w > 0.5)
        {
            float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
            float d = min(LinearEyeDepth(raw), 90);
            float3 vp = ViewPos(i.uv, d);
            float3 wp = mul(_CamToWorld, float4(vp.xy, -vp.z, 1)).xyz;
            float3 cp = _CamPos.xyz;
            float3 ray = wp - cp; float dist = length(ray);
            float hA = cp.y - _HFog.z, hB = wp.y - _HFog.z, b = _HFog.y;
            float dh = hB - hA;
            // integral of exp(-b*h) along the ray, divided by its length
            float avg = abs(dh) > 0.01 ? (exp(-b * max(hA, -2)) - exp(-b * max(hB, -2))) / (b * dh) : exp(-b * max(hA, -2));
            float f = 1 - exp(-_HFog.x * dist * avg);
            float sunAmt = pow(saturate(dot(ray / max(dist, 1e-3), -_HFogSunDir.xyz)), 6);
            half3 fc = _HFogColor.rgb + _HFogSunColor.rgb * sunAmt;
            col = lerp(col, fc, saturate(f) * 0.85);
        }
        col = col * _Exposure + tex2D(_Bloom, i.uv).rgb * _Intensity;
        col += tex2D(_Shafts, i.uv).rgb * _ShaftColor.rgb * _ShaftsOn;
        half l = dot(col, half3(0.2126, 0.7152, 0.0722));
        col = lerp(l.xxx, col, _Saturation);
        col = lerp(0.18, col, _Contrast) * _Tint.rgb;
        col *= lerp(_GradeLo.rgb, _GradeHi.rgb, smoothstep(0.03, 0.55, l));   // per-area split tone
        float2 d = i.uv - 0.5;
        col *= saturate(1 - dot(d, d) * _Vignette);
        return half4(max(col, 0), c.a);
    }
    // camera motion blur: where was this pixel last frame (from depth + last frame's view-projection)?
    float4x4 _PrevVP, _CurVP;
    float _MBStrength, _DofOn, _DofFocus, _DofRange, _DofMax;
    float3 WorldAt (float2 uv)
    {
        float d = min(LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv)), 400);
        float3 vp = ViewPos(uv, d);
        return mul(_CamToWorld, float4(vp.xy, -vp.z, 1)).xyz;
    }
    half4 fragMotion (v2f i) : SV_Target
    {
        float3 wp = WorldAt(i.uv);
        float4 pc = mul(_PrevVP, float4(wp, 1)); float4 cc = mul(_CurVP, float4(wp, 1));
        float2 v = (cc.xy / cc.w - pc.xy / pc.w) * 0.5 * _MBStrength;
        float len = length(v);
        if (len < 0.0008) return SafeTex(_MainTex, i.uv);
        v *= min(1, 0.02 / len);                     // never smear more than 2% of the screen
        half4 acc = 0;
        for (int k = 0; k < 8; k++) acc += SafeTex(_MainTex, i.uv - v * (k / 7.0 - 0.5));
        return acc / 8;
    }
    // depth of field: blur grows with distance from the focus plane (boss intros, photo mode, menus)
    half4 fragDof (v2f i) : SV_Target
    {
        half4 c = SafeTex(_MainTex, i.uv);
        float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
        float coc = saturate(abs(d - _DofFocus) / _DofRange) * _DofOn;
        if (coc < 0.02) return c;
        float2 r = _MainTex_TexelSize.xy * _DofMax * coc;
        half4 acc = c; float wsum = 1;
        for (int k = 0; k < 12; k++)
        {
            float a = k * 2.39996; float rr = sqrt((k + 0.5) / 12.0);
            float2 o = float2(cos(a), sin(a)) * rr * r;
            float2 uv = i.uv + o;
            float dd = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            // sharp foreground must not bleed into a blurred background
            float w = dd < _DofFocus - _DofRange * 0.3 && d > dd ? 0.2 : 1;
            acc += SafeTex(_MainTex, uv) * w; wsum += w;
        }
        return acc / wsum;
    }

    // FXAA (lite): blur only along detected edges
    half Luma (half3 c) { return dot(c, half3(0.299, 0.587, 0.114)); }
    half4 fragFXAA (v2f i) : SV_Target
    {
        float2 t = _MainTex_TexelSize.xy;
        half4 cM = SafeTex(_MainTex, i.uv);
        half lNW = Luma(SafeTex(_MainTex, i.uv + float2(-1, -1) * t).rgb);
        half lNE = Luma(SafeTex(_MainTex, i.uv + float2(1, -1) * t).rgb);
        half lSW = Luma(SafeTex(_MainTex, i.uv + float2(-1, 1) * t).rgb);
        half lSE = Luma(SafeTex(_MainTex, i.uv + float2(1, 1) * t).rgb);
        half lM = Luma(cM.rgb);
        half lMin = min(lM, min(min(lNW, lNE), min(lSW, lSE)));
        half lMax = max(lM, max(max(lNW, lNE), max(lSW, lSE)));
        if (lMax - lMin < max(0.04, lMax * 0.12)) return cM;
        float2 dir = float2(-((lNW + lNE) - (lSW + lSE)), (lNW + lSW) - (lNE + lSE));
        float red = max((lNW + lNE + lSW + lSE) * 0.03125, 1.0 / 128.0);
        float rcpMin = 1.0 / (min(abs(dir.x), abs(dir.y)) + red);
        dir = clamp(dir * rcpMin, -8, 8) * t;
        half3 a = 0.5 * (SafeTex(_MainTex, i.uv + dir * (1.0 / 3.0 - 0.5)).rgb + SafeTex(_MainTex, i.uv + dir * (2.0 / 3.0 - 0.5)).rgb);
        half3 b = a * 0.5 + 0.25 * (SafeTex(_MainTex, i.uv - dir * 0.5).rgb + SafeTex(_MainTex, i.uv + dir * 0.5).rgb);
        half lB = Luma(b);
        return half4((lB < lMin || lB > lMax) ? a : b, cM.a);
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
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragAO
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragAOBlur
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragShaftMask
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragShaftBlur
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragFXAA
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragMotion
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragDof
               #pragma target 3.0
               ENDCG }
    }
}
