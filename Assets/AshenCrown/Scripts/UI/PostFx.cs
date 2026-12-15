using UnityEngine;

namespace AshenCrown
{
    /// <summary>Bloom (fire, embers, magic glow), a warm grade and a vignette. Settings → Bloom turns it off.</summary>
    [RequireComponent(typeof(Camera))]
    public class PostFx : MonoBehaviour
    {
        Material m;
        readonly RenderTexture[] chain = new RenderTexture[6];
        public static bool enabledByUser = true;

        void Start()
        {
            var src = Resources.Load<Material>("Mats/Post");
            if (src && src.shader && src.shader.isSupported) m = new Material(src);
            else Debug.LogWarning("[PostFx] post shader missing or unsupported");
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!m || !enabledByUser) { Graphics.Blit(src, dst); return; }
            m.SetFloat("_Threshold", 1.0f);
            m.SetFloat("_Knee", 0.5f);
            m.SetFloat("_Intensity", 0.55f);
            m.SetFloat("_Exposure", 1.05f);
            m.SetFloat("_Saturation", 1.08f);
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
            Graphics.Blit(src, dst, m, 3);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
        }
    }
}
