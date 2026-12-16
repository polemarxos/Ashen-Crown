using UnityEngine;

namespace AshenCrown
{
    /// <summary>The blacksmith at work: a clang and a shower of sparks off the anvil with each blow.</summary>
    public class SmithSparks : MonoBehaviour
    {
        Vector3 at; float next;
        public void Init(Vector3 anvil) { at = anvil; next = Time.time + 1f; }
        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(1.1f, 1.6f);
            Vfx.Sparks(at, new Color(1f, 0.7f, 0.3f), 3.5f, 14, 1.2f, Vector3.up, 70);
            Fx.Light(at, new Color(1f, 0.6f, 0.25f), 3f, 3f, 0.12f);
            var me = Game.I && Game.I.me != null ? Game.I.me.hero : null;
            if (me && (me.Pos - at).magnitude < 18f) Sfx.Play("metal", at, 0.35f);
        }
    }
}
