using UnityEngine;

namespace AshenCrown
{
    public enum Elem : byte { Fire, Frost, Poison, Holy, Shadow, Earth, Lightning }
    public enum ImpactKind : byte { Blood, Bone, Spark, Dust, Ichor }

    /// <summary>
    /// Layered effects: explosions (flash, shock ring, fire/ice/poison/light body, sparks, debris, smoke),
    /// element bursts for spells, and hit impacts. Built from a few small particle systems so a blast reads
    /// as a shape with depth instead of one glowing ball.
    /// </summary>
    public static class Vfx
    {
        static Mesh shard;
        static Mesh Shard
        {
            get
            {
                if (shard) return shard;
                // a thin pointed crystal
                shard = new Mesh();
                var v = new[] { new Vector3(0, 1, 0), new Vector3(0.18f, 0, 0), new Vector3(-0.09f, 0, 0.16f), new Vector3(-0.09f, 0, -0.16f), new Vector3(0, -0.35f, 0) };
                shard.vertices = v;
                shard.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 1, 4, 2, 1, 4, 3, 2, 4, 1, 3 };
                shard.RecalculateNormals(); shard.RecalculateBounds();
                return shard;
            }
        }

        public static Color Col(Elem e) => e switch
        {
            Elem.Fire => new Color(1f, 0.5f, 0.15f),
            Elem.Frost => new Color(0.6f, 0.85f, 1f),
            Elem.Poison => new Color(0.45f, 0.9f, 0.2f),
            Elem.Holy => new Color(1f, 0.88f, 0.55f),
            Elem.Shadow => new Color(0.45f, 0.25f, 0.7f),
            Elem.Lightning => new Color(0.65f, 0.8f, 1f),
            _ => new Color(0.55f, 0.47f, 0.38f),
        };

        /// <summary>Guess the element of an old-style colour (enemy bolts, rain attacks).</summary>
        public static Elem FromColor(Color c)
        {
            if (c.r > 0.8f && c.g < 0.75f && c.b < 0.4f) return Elem.Fire;
            if (c.b > 0.8f && c.g > 0.6f && c.r < 0.8f) return Elem.Frost;
            if (c.g > 0.7f && c.r < 0.6f && c.b < 0.6f) return Elem.Poison;
            if (c.r > 0.85f && c.g > 0.75f) return Elem.Holy;
            if (c.b > c.g && c.r < 0.6f && c.g < 0.4f) return Elem.Shadow;
            return Elem.Earth;
        }

        static ParticleSystem Sys(string name, Vector3 pos, float life)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main; main.loop = false; main.duration = 0.15f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false;
            var em = ps.emission; em.rateOverTime = 0;
            Object.Destroy(go, life + 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static void Burst(ParticleSystem ps, int n) { var em = ps.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Max(1, n)) }); }

        static void FadeOut(ParticleSystem ps, float peak = 0.1f)
        {
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(0, 1) });
            c.color = g;
        }

        static void Shrink(ParticleSystem ps, float from = 1f, float to = 0f) { var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, from, 1, to)); }

        /// <summary>Short bright flash at the centre (a small core, not a ball that fills the screen).</summary>
        static void Flash(Vector3 pos, Color c, float size)
        {
            var ps = Sys("Flash", pos, 0.2f);
            var m = ps.main; m.startLifetime = 0.14f; m.startSpeed = 0; m.startSize = size; m.startColor = new Color(c.r, c.g, c.b, 0.9f);
            Burst(ps, 1); Shrink(ps, 1f, 1.6f);
            var c2 = ps.colorOverLifetime; c2.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); c2.color = g;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white);
            ps.Play();
        }

        /// <summary>Sparks: fast, stretched along their path, falling.</summary>
        public static void Sparks(Vector3 pos, Color c, float speed, int n, float gravity = 1.2f, Vector3? dir = null, float spread = 180f)
        {
            var ps = Sys("Sparks", pos, 0.9f);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f); m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f); m.startColor = new Color(c.r, c.g, c.b, 1); m.gravityModifier = gravity;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = Mathf.Min(89, spread / 2); sh.radius = 0.05f;
            if (dir.HasValue && dir.Value.sqrMagnitude > 0.01f) ps.transform.rotation = Quaternion.LookRotation(dir.Value);
            else { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.1f; }
            Burst(ps, n); Shrink(ps, 1f, 0.2f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.022f; r.lengthScale = 1f;
            r.maxParticleSize = 0.04f;   // never a streak across the screen when it flies past the lens
            r.sharedMaterial = Fx.ParticleMat(Color.white);
            ps.Play();
        }

        /// <summary>Chunks that fly out and bounce off the floor.</summary>
        static void Debris(Vector3 pos, Color c, float radius, int n, bool crystals = false)
        {
            var ps = Sys("Debris", pos, 1.6f);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.5f, radius * 3.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f); m.startColor = c; m.gravityModifier = 2.2f;
            m.startRotation3D = true; m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.2f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.SetPlane(0, null);
            var plane = new GameObject("floor").transform; plane.SetParent(ps.transform, false); plane.position = new Vector3(pos.x, 0.02f, pos.z); col.SetPlane(0, plane);
            col.dampen = 0.5f; col.bounce = 0.3f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            Burst(ps, n);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = crystals ? Shard : Cube; r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = crystals ? Art.Glow(c, 0.6f) : Art.Color(c, 0.2f, 0f);
            ps.Play();
        }

        static Mesh cube;
        static Mesh Cube { get { if (!cube) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); } return cube; } }

        /// <summary>The body of the blast: rolling tongues of the element that rise and thin out.</summary>
        static void Body(Vector3 pos, Elem e, float radius, float power)
        {
            var c = Col(e);
            var ps = Sys("Blast", pos, 1.1f);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.6f, radius * 3.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.25f, radius * 0.45f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            if (e == Elem.Poison) c = new Color(0.28f, 0.55f, 0.12f);
            m.startColor = new Color(c.r, c.g, c.b, e == Elem.Fire ? 0.5f : e == Elem.Earth ? 0.45f : 0.22f);
            m.gravityModifier = e == Elem.Fire || e == Elem.Holy ? -0.35f : e == Elem.Poison ? -0.05f : 0.1f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.25f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.drag = 6f;
            Burst(ps, Mathf.RoundToInt(Mathf.Clamp(10 + radius * 6, 12, 30) * power));
            Shrink(ps, 0.6f, 1.3f); FadeOut(ps, 0.05f);
            var col = ps.colorOverLifetime; var g = new Gradient();
            var end = e == Elem.Fire ? new Color(0.5f, 0.12f, 0.03f) : c * 0.6f;
            g.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.5f), 0), new GradientColorKey(c, 0.35f), new GradientColorKey(end, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.06f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            bool flame = e == Elem.Fire;
            r.sharedMaterial = flame ? Fx.FlameMat(Color.white) : e == Elem.Poison || e == Elem.Earth || e == Elem.Shadow ? Fx.ParticleMat(Color.white, false) : Fx.ParticleMat(Color.white);
            ps.Play();
        }

        /// <summary>A layered explosion. power ~1 for a fireball, 2 for a meteor.</summary>
        public static void Explosion(Vector3 pos, float radius, Elem e, float power = 1f)
        {
            var c = Col(e);
            float lowQ = Quality.preset == 0 ? 0.6f : 1f;
            Flash(pos + Vector3.up * 0.3f, Color.Lerp(c, Color.white, 0.6f), Mathf.Min(radius * 0.9f, 3f) * Mathf.Sqrt(power));
            Fx.Ring(new Vector3(pos.x, 0.03f, pos.z), radius * 0.2f, new Color(c.r, c.g, c.b, 0.7f), 0.45f).AddComponent<Grow>().Init(radius * 1.15f, 0.3f);
            Body(pos, e, radius, power * lowQ);
            switch (e)
            {
                case Elem.Fire:
                    Sparks(pos + Vector3.up * 0.3f, new Color(1f, 0.7f, 0.3f), 7f + radius * 2f, Mathf.RoundToInt(24 * power * lowQ));
                    Debris(pos, new Color(0.16f, 0.13f, 0.11f), radius, Mathf.RoundToInt(8 * power * lowQ));
                    Fx.SmokePuff(pos + Vector3.up * 0.6f, radius);
                    if (pos.y < 2f) Decals.Add(DecalKind.Scorch, pos, radius * 1.6f);
                    break;
                case Elem.Frost:
                    Debris(pos + Vector3.up * 0.2f, new Color(0.7f, 0.9f, 1f), radius, Mathf.RoundToInt(14 * power * lowQ), true);
                    Sparks(pos + Vector3.up * 0.3f, new Color(0.85f, 0.95f, 1f), 5f + radius, Mathf.RoundToInt(20 * power), 0.4f);
                    Mist(pos, new Color(0.8f, 0.9f, 1f, 0.12f), radius, 1.2f);
                    break;
                case Elem.Poison:
                    Mist(pos, new Color(0.22f, 0.4f, 0.1f, 0.2f), radius, 1.8f);
                    Sparks(pos + Vector3.up * 0.2f, new Color(0.6f, 1f, 0.3f), 4f, Mathf.RoundToInt(14 * power), 1.6f);
                    break;
                case Elem.Holy:
                    Beam(pos, c, radius * 0.35f, 0.6f);
                    Sparks(pos + Vector3.up * 0.5f, new Color(1f, 0.95f, 0.7f), 5f, Mathf.RoundToInt(22 * power), -0.3f);
                    break;
                case Elem.Shadow:
                    Mist(pos, new Color(0.08f, 0.05f, 0.12f, 0.45f), radius, 1.2f);
                    Sparks(pos + Vector3.up * 0.4f, new Color(0.6f, 0.4f, 1f), 4f, Mathf.RoundToInt(14 * power), -0.2f);
                    break;
                case Elem.Lightning:
                    Sparks(pos + Vector3.up * 0.4f, new Color(0.8f, 0.9f, 1f), 10f, Mathf.RoundToInt(30 * power), 0.6f);
                    break;
                default:
                    Debris(pos, new Color(0.3f, 0.26f, 0.22f), radius, Mathf.RoundToInt(16 * power * lowQ));
                    Mist(pos, new Color(0.5f, 0.45f, 0.38f, 0.2f), radius, 1.2f);
                    if (pos.y < 2f) Decals.Add(DecalKind.Crack, pos, radius * 1.2f);
                    break;
            }
            Fx.Light(pos + Vector3.up * 1.2f, c, 6f + radius * 3f, 2.5f + power * 1.5f, 0.35f);
        }

        /// <summary>
        /// A meteor: a burning rock streaks down from high in the sky (over the caster's shoulder) onto `aim` in `fall`
        /// seconds, trailing fire, smoke and embers and lighting the ground as it comes; it lands in a fire blast with a
        /// crater, a shockwave and flying rock, and stays half-buried, glowing, as it cools.
        /// </summary>
        public static void Meteor(Vector3 aim, float radius, float fall, Vector3 from)
        {
            var go = new GameObject("Meteor");
            var f = Hero.Flat(from).sqrMagnitude > 0.01f ? Hero.Flat(from).normalized : Vector3.forward;
            go.transform.position = aim + Vector3.up * 42f - f * 24f;
            float size = Mathf.Clamp(radius * 0.3f, 1.0f, 2.2f);
            GameObject rock = null;
            foreach (var model in new[] { "namaqualand_boulder_04", "rock_09" })
                if (!rock && Art.HasModel(model)) rock = Art.Prop(model, size, go.transform, go.transform.position, Random.Range(0f, 360f));
            if (!rock)
            {
                rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(rock.GetComponent<Collider>());
                rock.transform.SetParent(go.transform, false);
                rock.transform.localScale = new Vector3(1f, 0.85f, 0.95f) * size;
            }
            foreach (var c in rock.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // charred rock glowing through its cracks: the boulder's own stone, blackened, with the lava pattern as its glow
            // (all-lava made it a smooth red ball)
            var lava = Art.Lava(1.5f);
            var rr = rock.GetComponentInChildren<Renderer>();
            Material molten;
            if (rr && rr.sharedMaterial && rr.sharedMaterial.HasProperty("_EmissionColor"))
            {
                molten = new Material(rr.sharedMaterial);
                if (molten.HasProperty("_Color")) molten.color = molten.color * 0.3f;
                molten.EnableKeyword("_EMISSION");
                molten.SetTexture("_EmissionMap", lava.mainTexture);
                molten.SetTextureScale("_EmissionMap", new Vector2(1.5f, 1.5f));
            }
            else molten = lava;
            if (molten.HasProperty("_EmissionColor")) molten.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.04f) * (molten == lava ? 1.8f : 0.9f));
            foreach (var r in rock.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = molten; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            rock.transform.localPosition = Vector3.zero;
            go.AddComponent<MeteorFall>().Init(go.transform.position, aim, fall, radius, size, rock, molten);
        }

        /// <summary>Expanding shockwave rings, a crack in the ground and rock thrown up (ground slams, landings).</summary>
        public static void Shockwave(Vector3 pos, float radius, Color c)
        {
            var g = new Vector3(pos.x, 0.04f, pos.z);
            for (int i = 0; i < 3; i++)
            {
                float d = i * 0.09f, r = radius * (1.1f + i * 0.35f);
                var col = new Color(c.r, c.g, c.b, 0.65f - i * 0.15f);
                Game.I.After(d, () => Fx.Ring(g, r * 0.15f, col, 0.5f + 0.1f * i).AddComponent<Grow>().Init(r, 0.35f));
            }
            Debris(pos, new Color(0.3f, 0.26f, 0.22f), radius, Quality.preset == 0 ? 10 : 22);
            Mist(pos, new Color(0.5f, 0.45f, 0.38f, 0.22f), radius * 1.2f, 1.4f);
            if (pos.y < 2f) Decals.Add(DecalKind.Crack, pos, radius * 1.5f);
        }

        /// <summary>A pillar of light rising from the ground (sanctuaries, holy ultimates).</summary>
        public static void Pillar(Vector3 pos, Color c, float radius, float life)
        {
            // softer than before: up close the beam and its light washed the whole screen white
            Beam(pos, new Color(c.r, c.g, c.b, c.a * 0.55f), radius * 0.4f, life);
            Sparks(pos + Vector3.up * 0.3f, Color.Lerp(c, Color.white, 0.5f), 3f, Quality.preset == 0 ? 16 : 36, -0.8f);
            Fx.Light(pos + Vector3.up * 2f, c, radius * 2.5f, 1.8f, Mathf.Min(life, 1.5f));
        }

        /// <summary>A smaller burst of an element (casting, blinking, healing) without the blast.</summary>
        public static void ElementBurst(Vector3 pos, Elem e, float radius)
        {
            var c = Col(e);
            Flash(pos, Color.Lerp(c, Color.white, 0.4f), radius * 0.6f);
            switch (e)
            {
                case Elem.Holy: Sparks(pos, new Color(1f, 0.92f, 0.6f), 3f, 20, -0.5f); Beam(pos - Vector3.up, c, 0.35f, 0.5f); break;
                case Elem.Shadow: Mist(pos - Vector3.up * 0.8f, new Color(0.06f, 0.04f, 0.1f, 0.55f), radius, 1f); Sparks(pos, new Color(0.55f, 0.35f, 0.9f), 3f, 14, -0.2f); break;
                case Elem.Frost: Debris(pos, new Color(0.7f, 0.9f, 1f), radius * 0.6f, 8, true); break;
                case Elem.Poison: Mist(pos - Vector3.up * 0.8f, new Color(0.35f, 0.65f, 0.15f, 0.3f), radius, 1.5f); break;
                case Elem.Fire: Body(pos, e, radius * 0.6f, 0.6f); Sparks(pos, new Color(1f, 0.7f, 0.3f), 5f, 14); break;
                default: Sparks(pos, c, 4f, 16); break;
            }
        }

        /// <summary>Low drifting cloud (poison, frost breath, shadow, dust).</summary>
        static void Mist(Vector3 pos, Color c, float radius, float life)
        {
            var ps = Sys("Mist", pos + Vector3.up * 0.3f, life);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life); m.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.6f, radius * 1.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.5f, radius * 0.9f); m.startColor = c; m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius * 0.3f; sh.rotation = new Vector3(90, 0, 0);
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.drag = 4f;
            Burst(ps, Mathf.RoundToInt(Mathf.Clamp(radius * 4, 6, 16)));
            Shrink(ps, 0.6f, 1.4f); FadeOut(ps, 0.15f);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white, false);
            ps.Play();
        }

        /// <summary>
        /// A shaft of light (holy): a few soft upright light sheets turned to the camera, brightest at the ground and
        /// fading up into the air, slowly widening, with motes drifting up through it. (It was a lit cylinder: a hard-edged
        /// glowing post.)
        /// </summary>
        static void Beam(Vector3 pos, Color c, float width, float life)
        {
            var ps = Sys("Beam", new Vector3(pos.x, pos.y, pos.z), life);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life);
            m.startSpeed = 0f;
            m.startSize3D = true;
            float w = Mathf.Max(0.35f, width * 1.6f);
            m.startSizeX = new ParticleSystem.MinMaxCurve(w * 0.7f, w * 1.1f);
            m.startSizeY = new ParticleSystem.MinMaxCurve(4.2f, 5.2f);
            m.startSizeZ = 1f;
            m.startColor = new Color(c.r, c.g, c.b, 0.33f * Mathf.Clamp01(c.a));
            var sh = ps.shape; sh.enabled = false;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.separateAxes = true;
            sz.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.8f, 1, 1.25f)); sz.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 1.05f)); sz.z = 1f;
            Burst(ps, 3);
            FadeOut(ps, 0.2f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            r.pivot = new Vector3(0, 0.5f, 0);   // the sheet stands on the ground, not centred on it
            var mat = Art.Additive(Color.white); mat.mainTexture = ShaftTex();
            r.sharedMaterial = mat;
            ps.Play();
            // motes rising through the light
            var mo = Sys("BeamMotes", pos + Vector3.up * 0.2f, life + 1f);
            var mm = mo.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); mm.startColor = Color.Lerp(c, Color.white, 0.6f);
            var msh = mo.shape; msh.shapeType = ParticleSystemShapeType.Circle; msh.radius = w * 0.45f; msh.rotation = new Vector3(-90, 0, 0);
            var em = mo.emission; em.rateOverTime = 18f;
            var mmain = mo.main; mmain.duration = Mathf.Max(0.2f, life * 0.8f);
            FadeOut(mo, 0.15f);
            mo.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white, true);
            mo.Play();
        }

        static Texture2D shaft;
        /// <summary>Soft at the sides, bright at the foot, gone at the top.</summary>
        static Texture2D ShaftTex()
        {
            if (shaft) return shaft;
            const int W = 32, H = 128;
            shaft = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H;
                    float side = Mathf.Pow(Mathf.Clamp01(1f - u * u), 1.6f);
                    float up = Mathf.Pow(1f - v, 1.4f) * Mathf.SmoothStep(0f, 1f, v * 12f);   // a soft foot, fading upward
                    float a = side * up;
                    shaft.SetPixel(x, y, new Color(a, a, a, a));
                }
            shaft.Apply();
            return shaft;
        }

        /// <summary>A body crumbling: a grey cloud sinking down, ash motes, a few bones.</summary>
        public static void Ash(Vector3 pos, float scale)
        {
            Mist(pos - Vector3.up * 0.3f, new Color(0.35f, 0.33f, 0.31f, 0.55f), 1.2f * scale, 2.2f);
            Debris(pos, new Color(0.78f, 0.74f, 0.64f), 0.8f * scale, 8);
            var ps = Sys("Ash", pos, 2.5f);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f); m.startColor = new Color(0.4f, 0.38f, 0.36f, 0.9f); m.gravityModifier = -0.04f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f, 1.4f, 0.6f) * scale;
            var n = ps.noise; n.enabled = true; n.strength = 0.4f; n.frequency = 0.5f;
            Burst(ps, 60); FadeOut(ps, 0.05f);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.ParticleMat(Color.white, false);
            ps.Play();
            Decals.Add(DecalKind.Scorch, pos, 1.2f * scale, new Color(0.18f, 0.17f, 0.16f, 0.7f));
        }

        /// <summary>Trail behind a non-fire bolt: frost mist, dripping poison, shadow smoke, holy motes, plain dust.</summary>
        public static ParticleSystem Trail(Transform parent, Elem e, float size, Color col)
        {
            var go = new GameObject("Trail " + e);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0.15f;
            m.startLifetime = e == Elem.Holy ? 0.6f : 0.45f;
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var c = Col(e);
            m.startColor = e == Elem.Shadow ? new Color(0.1f, 0.05f, 0.16f, 0.6f) : e == Elem.Earth ? new Color(col.r, col.g, col.b, 0.4f) : new Color(c.r, c.g, c.b, 0.45f);
            m.gravityModifier = e == Elem.Poison ? 0.6f : e == Elem.Holy ? -0.1f : 0f;
            var em = ps.emission; em.rateOverTime = 45;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = size * 0.3f;
            Shrink(ps, 1f, e == Elem.Frost ? 1.6f : 0.2f); FadeOut(ps, 0.05f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = e == Elem.Shadow || e == Elem.Earth ? Fx.ParticleMat(Color.white, false) : Fx.ParticleMat(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        /// <summary>An ice spike that points along its flight.</summary>
        public static Transform ShardObject(Transform parent, float size, Color col, Vector3 dir)
        {
            var go = new GameObject("Ice");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Shard;
            go.AddComponent<MeshRenderer>().sharedMaterial = Art.Glow(col, 0.9f);
            go.transform.localScale = new Vector3(size * 1.1f, size * 2.6f, size * 1.1f);
            if (dir.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            return go.transform;
        }

        /// <summary>What a hit throws off: blood, bone chips, sparks off armour, dust.</summary>
        public static void Impact(Vector3 pos, Vector3 dir, ImpactKind k, float amount)
        {
            float n = Mathf.Clamp(amount * 0.35f, 4, 16);
            switch (k)
            {
                case ImpactKind.Blood:
                case ImpactKind.Ichor:
                    {
                        var c = k == ImpactKind.Blood ? new Color(0.45f, 0.02f, 0.02f, 0.95f) : new Color(0.12f, 0.11f, 0.05f, 0.95f);
                        var ps = Sys("Spray", pos, 0.8f);
                        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                        m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f); m.startColor = c; m.gravityModifier = 2f;
                        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30; sh.radius = 0.05f;
                        if (dir.sqrMagnitude > 0.01f) ps.transform.rotation = Quaternion.LookRotation(dir.normalized + Vector3.up * 0.3f);
                        Burst(ps, Mathf.RoundToInt(n * 1.5f)); Shrink(ps, 1f, 0.4f);
                        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1.2f;
                        r.sharedMaterial = Fx.ParticleMat(Color.white, false);
                        ps.Play();
                        break;
                    }
                case ImpactKind.Bone:
                    Debris(pos, new Color(0.78f, 0.74f, 0.64f), 0.6f, Mathf.RoundToInt(n * 0.6f));
                    Sparks(pos, new Color(0.9f, 0.88f, 0.8f), 3f, 6, 1.5f, dir, 90);
                    break;
                case ImpactKind.Spark:
                    Sparks(pos, new Color(1f, 0.8f, 0.45f), 6f, Mathf.RoundToInt(n), 1.4f, dir, 110);
                    break;
                default:
                    Mist(pos - Vector3.up * 0.4f, new Color(0.5f, 0.45f, 0.38f, 0.16f), 0.7f, 0.8f);
                    break;
            }
        }
    }

    /// <summary>Moves a meteor down its path and makes its landing (Vfx.Meteor).</summary>
    public class MeteorFall : MonoBehaviour
    {
        Vector3 from, to; float fall, radius, size, t; GameObject rock; Material molten;
        ParticleSystem[] trails; Light glow; Vector3 spin;
        bool landed; float cool;

        public void Init(Vector3 from, Vector3 to, float fall, float radius, float size, GameObject rock, Material molten)
        {
            this.from = from; this.to = to; this.fall = Mathf.Max(0.3f, fall); this.radius = radius; this.size = size; this.rock = rock; this.molten = molten;
            spin = Random.onUnitSphere * 280f;
            var list = new System.Collections.Generic.List<ParticleSystem>
            {
                Fx.Flame(transform, Vector3.zero, size * 1.6f, new Color(1f, 0.55f, 0.18f)),
                Fx.Smoke(transform, Vector3.zero, size * 1.3f),
                Fx.Embers(transform, Vector3.zero, size * 0.8f, new Color(1f, 0.6f, 0.2f)),
                Vfx.Trail(transform, Elem.Fire, size * 1.2f, new Color(1f, 0.5f, 0.15f)),
            };
            list.RemoveAll(x => !x);
            foreach (var ps in list) { var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; }
            trails = list.ToArray();
            glow = new GameObject("MeteorLight").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point; glow.color = new Color(1f, 0.5f, 0.2f); glow.range = 16f; glow.intensity = 0.8f;
            Sfx.Play("fire", to, 1f);
        }

        void Update()
        {
            if (!landed)
            {
                t += Time.deltaTime / fall;
                float k = Mathf.Clamp01(t);
                transform.position = Vector3.LerpUnclamped(from, to, k * k * (0.6f + 0.4f * k));   // speeding up
                rock.transform.Rotate(spin * Time.deltaTime, Space.World);
                if (glow) glow.intensity = Mathf.Lerp(0.8f, 2.4f, k);
                if (k >= 1f) Land();
                return;
            }
            // half-buried, glowing, cooling, then sinking away
            cool += Time.deltaTime;
            if (molten && molten.HasProperty("_EmissionColor"))
                molten.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.04f) * Mathf.Lerp(1.8f, 0.1f, Mathf.Clamp01(cool / 7f)));
            if (glow) glow.intensity = Mathf.Lerp(1.6f, 0f, Mathf.Clamp01(cool / 5f));
            if (cool > 9f) transform.position += Vector3.down * Time.deltaTime * size * 0.6f;
            if (cool > 12f) Destroy(gameObject);
        }

        void Land()
        {
            landed = true;
            transform.position = to + Vector3.down * size * 0.45f;
            rock.transform.rotation = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
            foreach (var ps in trails)
            {
                if (!ps) continue;
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(ps.gameObject, 4f);
            }
            Vfx.Explosion(to, radius, Elem.Fire, 1.7f);
            Vfx.Shockwave(to, radius, new Color(1f, 0.55f, 0.2f));
            Vfx.Sparks(to + Vector3.up * 0.5f, new Color(1f, 0.65f, 0.25f), 14f, Quality.preset == 0 ? 30 : 70, 1.4f);
            Fx.Light(to + Vector3.up * 3f, new Color(1f, 0.6f, 0.3f), radius * 3f, 3f, 0.4f);
            if (to.y < 2f) Decals.Add(DecalKind.Scorch, to, radius * 2.2f);
            // the rock still burns a while where it landed
            Fx.Flame(transform, Vector3.up * size * 0.3f, size * 0.8f, new Color(1f, 0.5f, 0.15f));
            Fx.Smoke(transform, Vector3.up * size * 0.5f, size);
        }
    }
}
