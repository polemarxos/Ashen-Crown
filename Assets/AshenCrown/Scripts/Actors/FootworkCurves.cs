using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Travel of the hero's captured starts and stops (right, forward metres at 1.8 m over 17 samples). Run_Stop and
    /// Walk_Start carry the hips (Tools/Assets/rootcurves.py); Run_Start and Walk_Stop were downloaded in place, so their
    /// travel is the planted foot sliding back under the hips (Tools/Assets/stancecurves.py). While one plays, the hero
    /// moves exactly this far, at this pace, so the feet stay where they land (Hero.Footwork).
    /// </summary>
    public static class FootworkCurves
    {
        public static readonly Dictionary<string, Vector2[]> Curves = new Dictionary<string, Vector2[]>
        {
            ["MX_RunStop"] = new[] { new Vector2(0.0f, -0.0f), new Vector2(0.026f, 0.135f), new Vector2(0.051f, 0.269f), new Vector2(0.077f, 0.403f), new Vector2(0.103f, 0.529f), new Vector2(0.127f, 0.644f), new Vector2(0.15f, 0.725f), new Vector2(0.166f, 0.786f), new Vector2(0.174f, 0.821f), new Vector2(0.179f, 0.844f), new Vector2(0.18f, 0.849f), new Vector2(0.175f, 0.829f), new Vector2(0.169f, 0.799f), new Vector2(0.162f, 0.769f), new Vector2(0.159f, 0.733f), new Vector2(0.157f, 0.702f), new Vector2(0.156f, 0.687f) },
            ["MX_WalkStart"] = new[] { new Vector2(0.0f, -0.0f), new Vector2(0.003f, 0.003f), new Vector2(0.011f, 0.013f), new Vector2(0.031f, 0.047f), new Vector2(0.041f, 0.087f), new Vector2(0.042f, 0.178f), new Vector2(0.028f, 0.291f), new Vector2(-0.008f, 0.459f), new Vector2(-0.034f, 0.642f), new Vector2(-0.052f, 0.843f), new Vector2(-0.048f, 1.019f), new Vector2(-0.023f, 1.251f), new Vector2(-0.006f, 1.445f), new Vector2(0.011f, 1.648f), new Vector2(0.01f, 1.852f), new Vector2(-0.011f, 2.066f), new Vector2(-0.019f, 2.282f) },
            ["MX_RunStart"] = new[] { new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(-0.003f, 0.027f), new Vector2(-0.011f, 0.1f), new Vector2(-0.019f, 0.167f), new Vector2(-0.025f, 0.252f), new Vector2(-0.018f, 0.361f), new Vector2(0.014f, 0.455f), new Vector2(0.009f, 0.488f), new Vector2(0.005f, 0.616f), new Vector2(0.013f, 0.753f), new Vector2(0.025f, 0.902f) },
            ["MX_WalkStop"] = new[] { new Vector2(0.0f, 0.0f), new Vector2(0.001f, 0.06f), new Vector2(0.003f, 0.103f), new Vector2(0.019f, 0.22f), new Vector2(0.022f, 0.293f), new Vector2(0.015f, 0.381f), new Vector2(0.015f, 0.381f), new Vector2(0.004f, 0.431f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f), new Vector2(0.004f, 0.468f) },
        };

        /// <summary>Forward speed (m/s at 1.8 m, clip played at rate 1) at u of the way through a clip this long.</summary>
        public static float Speed(Vector2[] c, float u, float length)
        {
            const float du = 1f / 16f;
            float a = Mathf.Clamp01(u - du * 0.5f), b = Mathf.Clamp01(u + du * 0.5f);
            return (MixamoRoot.At(c, b).y - MixamoRoot.At(c, a).y) / Mathf.Max(1e-3f, (b - a) * length);
        }
    }
}
