// See-through: anything inside a soft cylinder between the camera and the hero is dithered away, so walls,
// pillars, trees and big leaves never hide the hero. Globals are set every frame by CamRig.
#ifndef ASHEN_OCCLUDE
#define ASHEN_OCCLUDE
float4 _OccHero;   // xyz hero chest, w = on
float4 _OccCam;    // xyz camera position

float OccludeKeep (float3 wp, float4 screenPos)
{
    if (_OccHero.w < 0.5 || wp.y < 0.25) return 1;
    float3 a = _OccCam.xyz, b = _OccHero.xyz;
    float3 ab = b - a; float len2 = max(dot(ab, ab), 1e-4);
    float t = dot(wp - a, ab) / len2;
    if (t <= 0 || t >= 0.92) return 1;
    float d = length(wp - (a + ab * t));
    float r = 1.05 * saturate(t * 4);          // thin near the lens, full width toward the hero
    float fade = saturate((d - r * 0.55) / max(r * 0.45, 1e-3));
    // 4x4 ordered dither
    float2 p = floor(fmod(screenPos.xy / max(screenPos.w, 1e-4) * _ScreenParams.xy, 4));
    float4x4 m = float4x4(0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
    float bayer = (m[(int)p.y][(int)p.x] + 0.5) / 16.0;
    return fade - bayer;   // < 0 → clip
}
#endif
