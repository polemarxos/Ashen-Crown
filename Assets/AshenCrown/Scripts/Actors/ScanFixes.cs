using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Small repairs to scanned bodies, made once while the body still stands in its bind pose (T-pose).
    /// </summary>
    public static class ScanFixes
    {
        public static void Apply(CharacterRig rig, string slug)
        {
            if (slug == "UrielAPlotexia") WingMounts(rig);
        }

        /// <summary>
        /// The Gilded champion came with wings that were never part of the download: two dark sockets were left in
        /// his back plate. Two gilded bosses cover them. Spots measured on the FBX (Blender: ±0.10 m across,
        /// 0.21 m above the upper spine bone, 0.19 m behind it, for a spine bone 1.32 m up).
        /// </summary>
        static void WingMounts(CharacterRig rig)
        {
            var spine = rig.Bone("spine_03");
            if (!spine) return;
            var t = rig.transform;
            float k = Mathf.Max(0.1f, (spine.position.y - t.position.y) / 1.324f);
            var mat = Art.Color(new Color(0.72f, 0.53f, 0.22f), 0.62f, 0.85f);
            foreach (float x in new[] { -0.10f, 0.10f })
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "WingMount";
                Object.Destroy(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial = mat;
                g.transform.position = spine.position + t.right * (x * k) + t.up * (0.211f * k) - t.forward * (0.176f * k);
                g.transform.rotation = Quaternion.LookRotation(-t.forward, t.up);
                g.transform.localScale = new Vector3(0.1f, 0.1f, 0.05f) * k;
                g.transform.SetParent(spine, true);
            }
        }
    }
}
