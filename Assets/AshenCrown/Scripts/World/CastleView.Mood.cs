using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// Light with a mood to it in the underground areas: cold daylight falling through cracks in the crypt
    /// ceilings in a soft shaft, with dust turning in it and a pale patch on the floor.
    /// </summary>
    public partial class CastleView
    {
        void CeilingCrack(Room r, Transform root)
        {
            if (outdoor || r.type == RoomType.Boss) return;
            bool crypt = biome.look == Area.Catacombs;
            if (!crypt) return;
            var rng = new System.Random(castle.seed * 17 + r.index * 389 + 11);
            bool under = biome.id == Area.Undercroft;
            if (rng.NextDouble() > (under ? 0.5 : 0.38)) return;
            var c = r.Center;
            Vector3 at = c;
            for (int tries = 0; tries < 12; tries++)
            {
                at = c + new Vector3(((float)rng.NextDouble() - 0.5f) * r.rect.width * 0.6f, 0, ((float)rng.NextDouble() - 0.5f) * r.rect.height * 0.6f);
                if (!r.Solid(at, 1.5f)) break;
            }
            float h = r.height;
            var col = under ? new Color(0.62f, 0.8f, 0.85f) : new Color(0.72f, 0.8f, 1f);
            // the crack: a ragged bright gash in the ceiling
            var crack = new GameObject("Ceiling crack").transform; crack.SetParent(root, false); crack.position = at + Vector3.up * (h - 0.02f);
            var glow = Art.Glow(col, 1.6f);
            for (int i = 0; i < 4; i++)
            {
                var g = Prim(PrimitiveType.Cube, crack, new Vector3(((float)rng.NextDouble() - 0.5f) * 0.6f, 0, ((float)rng.NextDouble() - 0.5f) * 0.6f),
                             new Vector3(0.12f + (float)rng.NextDouble() * 0.25f, 0.03f, 0.6f + (float)rng.NextDouble() * 0.7f), glow);
                g.localRotation = Quaternion.Euler(0, rng.Next(180), 0);
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // the shaft
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "Crack shaft"; beam.transform.SetParent(root, false);
            beam.transform.position = at + Vector3.up * (h / 2f);
            beam.transform.localScale = new Vector3(1.9f, h / 2f, 1.9f);
            var bm = Art.Additive(new Color(col.r, col.g, col.b, 0.026f)); bm.mainTexture = Fx.Soft;
            var br = beam.GetComponent<Renderer>(); br.sharedMaterial = bm; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // the pale patch where it lands
            var spot = new GameObject("Crack light").AddComponent<Light>();
            spot.transform.SetParent(root, false);
            spot.transform.position = at + Vector3.up * (h - 0.1f); spot.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            spot.type = LightType.Spot; spot.color = col; spot.intensity = 2.6f; spot.range = h + 3f; spot.spotAngle = 34f;
            spot.shadows = LightShadows.None;
            // dust turning in the light
            var go = new GameObject("Crack motes"); go.transform.SetParent(root, false); go.transform.position = at + Vector3.up * (h * 0.5f);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f); main.startSpeed = 0.02f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f); main.startColor = new Color(col.r, col.g, col.b, 0.7f);
            main.maxParticles = 50; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.002f;
            var em = ps.emission; em.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.1f, h * 0.9f, 1.1f);
            var n = ps.noise; n.enabled = true; n.strength = 0.12f; n.frequency = 0.3f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white);
            ps.Play();
            // a few loose stones fallen from the crack
            for (int i = 0; i < 3; i++)
                Art.Prop("stone_01", 0.12f + (float)rng.NextDouble() * 0.12f, root, at + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.4f, 0.03f, ((float)rng.NextDouble() - 0.5f) * 1.4f), rng.Next(360), false);
        }
    }
}
