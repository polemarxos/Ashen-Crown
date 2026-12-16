using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Ambient occlusion, sun shafts (outdoor areas), bloom (fire, embers, magic glow), a warm grade and a vignette.
    /// Settings: Bloom turns the bloom and grade off; Ambient occlusion turns the AO off.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFx : MonoBehaviour
    {
        Material m;
        readonly RenderTexture[] chain = new RenderTexture[6];
        public static bool enabledByUser = true;
        public static bool aoByUser = true;
        public static bool fxaa = true;
        public static bool motionBlur = true;
        Matrix4x4 prevVP; bool havePrev; Vector3 prevCamPos, prevCamFwd;
        float dofOn;
        Camera cam;

        void Start()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            var src = Resources.Load<Material>("Mats/Post");
            if (src && src.shader && src.shader.isSupported) m = new Material(src);
            else Debug.LogWarning("[PostFx] post shader missing or unsupported");
        }

        /// <summary>Grade and combine, then FXAA on top when it's on.</summary>
        void FinalBlit(RenderTexture src, RenderTexture dst)
        {
            if (!fxaa || Quality.preset == 0) { Graphics.Blit(src, dst, m, 3); return; }
            var tmp = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
            Graphics.Blit(src, tmp, m, 3);
            Graphics.Blit(tmp, dst, m, 8);
            RenderTexture.ReleaseTemporary(tmp);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!m || (!enabledByUser && !aoByUser)) { Graphics.Blit(src, dst); return; }
            RenderTexture mbTex = null, dofTex = null;
            m.SetMatrix("_CamToWorld", cam.cameraToWorldMatrix);
            var curVP = GL.GetGPUProjectionMatrix(cam.projectionMatrix, true) * cam.worldToCameraMatrix;
            // camera motion blur (not on a cut: a jump of more than 3 m in one frame)
            bool jump = (cam.transform.position - prevCamPos).magnitude > 1.2f || Vector3.Angle(cam.transform.forward, prevCamFwd) > 20f;   // a cut, not a pan
            if (enabledByUser && motionBlur && Quality.preset >= 1 && havePrev && !jump && Time.deltaTime > 0 && !Game.I.hud.photo && Game.I.state == GameState.Play && !Game.I.cam.Cinematic)
            {
                m.SetMatrix("_PrevVP", prevVP); m.SetMatrix("_CurVP", curVP);
                m.SetFloat("_MBStrength", Mathf.Clamp(0.0167f / Time.unscaledDeltaTime, 0.15f, 1f) * 0.35f);
                mbTex = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Graphics.Blit(src, mbTex, m, 9);
                src = mbTex;
            }
            prevVP = curVP; havePrev = true; prevCamPos = cam.transform.position; prevCamFwd = cam.transform.forward;
            // depth of field in boss intros, photo mode and the menus
            float focus = Game.I.cam.DofFocus;
            dofOn = Mathf.MoveTowards(dofOn, enabledByUser && focus > 0 ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            if (dofOn > 0.01f)
            {
                if (focus > 0) lastFocus = focus;
                m.SetFloat("_DofOn", dofOn); m.SetFloat("_DofFocus", lastFocus); m.SetFloat("_DofRange", Mathf.Max(1.5f, lastFocus * 0.45f));
                m.SetFloat("_DofMax", 7f * src.height / 720f);
                dofTex = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Graphics.Blit(src, dofTex, m, 10);
                src = dofTex;
            }
            try { Render(src, dst); }
            finally
            {
                if (mbTex) RenderTexture.ReleaseTemporary(mbTex);
                if (dofTex) RenderTexture.ReleaseTemporary(dofTex);
            }
        }
        float lastFocus = 5f;

        void Render(RenderTexture src, RenderTexture dst)
        {
            RenderTexture ao = null, shafts = null;
            // ambient occlusion at half resolution, then a depth-aware blur
            m.SetFloat("_AOOn", aoByUser ? 1f : 0f);
            if (aoByUser)
            {
                m.SetFloat("_AORadius", 0.9f);
                m.SetFloat("_AOStrength", 1.6f);
                var a0 = RenderTexture.GetTemporary(src.width / 2, src.height / 2, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
                ao = RenderTexture.GetTemporary(src.width / 2, src.height / 2, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
                Graphics.Blit(src, a0, m, 4);
                Graphics.Blit(a0, ao, m, 5);
                RenderTexture.ReleaseTemporary(a0);
                m.SetTexture("_AO", ao);
            }
            // sun shafts when the sun is in front of the camera
            float sunOn = 0f;
            var sun = Sky.sun;
            if (enabledByUser && Quality.Shafts && sun && sun.isActiveAndEnabled)
            {
                var sp = cam.WorldToViewportPoint(cam.transform.position - sun.transform.forward * 500f);
                if (sp.z > 0)
                {
                    float off = Mathf.Max(0, Mathf.Max(Mathf.Abs(sp.x - 0.5f), Mathf.Abs(sp.y - 0.5f)) - 0.5f);
                    sunOn = Mathf.Clamp01(1f - off * 1.5f);
                }
                if (sunOn > 0.01f)
                {
                    m.SetVector("_SunPos", new Vector4(sp.x, sp.y, 0, 0));
                    m.SetColor("_ShaftColor", sun.color * (0.45f * sunOn));
                    int qw = src.width / 4, qh = src.height / 4;
                    var s0 = RenderTexture.GetTemporary(qw, qh, 0, src.format);
                    shafts = RenderTexture.GetTemporary(qw, qh, 0, src.format);
                    Graphics.Blit(src, s0, m, 6);
                    Graphics.Blit(s0, shafts, m, 7);
                    Graphics.Blit(shafts, s0, m, 7);
                    Graphics.Blit(s0, shafts);
                    RenderTexture.ReleaseTemporary(s0);
                    m.SetTexture("_Shafts", shafts);
                }
            }
            m.SetFloat("_ShaftsOn", sunOn > 0.01f ? 1f : 0f);
            // low height fog, by area
            var bi = Sky.current;
            bool hf = enabledByUser && Quality.Volumetrics && bi != null && bi.heightFog > 0f;
            if (hf)
            {
                m.SetMatrix("_CamToWorld", cam.cameraToWorldMatrix);
                m.SetVector("_CamPos", cam.transform.position);
                m.SetVector("_HFog", new Vector4(bi.heightFog, 0.55f, 0f, 1f));
                var fc = bi.outdoor ? Color.Lerp(bi.fog, bi.ambient, 0.35f) : Color.Lerp(bi.fog, bi.ambient, 0.6f) * 0.8f;
                m.SetColor("_HFogColor", fc);
                if (sun && sun.isActiveAndEnabled)
                {
                    m.SetVector("_HFogSunDir", sun.transform.forward);
                    m.SetColor("_HFogSunColor", sun.color * (0.25f * sun.intensity));
                }
                else m.SetColor("_HFogSunColor", Color.black);
            }
            m.SetVector("_HFog", hf ? new Vector4(bi.heightFog, 0.55f, 0f, 1f) : Vector4.zero);
            if (!enabledByUser)
            {
                m.SetFloat("_Intensity", 0f); m.SetFloat("_Exposure", 1f); m.SetFloat("_Saturation", 1f); m.SetFloat("_Contrast", 1f);
                m.SetColor("_Tint", Color.white); m.SetFloat("_Vignette", 0f);
                m.SetTexture("_Bloom", Texture2D.blackTexture);
                m.SetColor("_GradeLo", Color.white); m.SetColor("_GradeHi", Color.white);
                FinalBlit(src, dst);
                if (ao) RenderTexture.ReleaseTemporary(ao);
                return;
            }
            var gb = Sky.current;
            m.SetColor("_GradeLo", gb != null ? gb.gradeLo : Color.white);
            m.SetColor("_GradeHi", gb != null ? gb.gradeHi : Color.white);
            m.SetFloat("_Threshold", 1.0f);
            m.SetFloat("_Knee", 0.5f);
            m.SetFloat("_Intensity", 0.55f);
            m.SetFloat("_Exposure", 1.05f);
            m.SetFloat("_Saturation", 1.08f * (gb != null ? gb.gradeSat : 1f));
            m.SetFloat("_Contrast", 1.08f);
            m.SetColor("_Tint", new Color(1.03f, 0.99f, 0.94f));
            m.SetFloat("_Vignette", 1.1f);
            var fmt = src.format;
            int w = src.width / 2, h = src.height / 2, n = 0;
            var cur = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, cur, m, 0);
            chain[n++] = cur;
            while (n < chain.Length)
            {
                w /= 2; h /= 2;
                if (w < 8 || h < 8) break;
                var r = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(cur, r, m, 1);
                chain[n++] = r; cur = r;
            }
            for (int i = n - 2; i >= 0; i--) { Graphics.Blit(cur, chain[i], m, 2); cur = chain[i]; }
            m.SetTexture("_Bloom", cur);
            FinalBlit(src, dst);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
            if (ao) RenderTexture.ReleaseTemporary(ao);
            if (shafts) RenderTexture.ReleaseTemporary(shafts);
        }
    }
}
