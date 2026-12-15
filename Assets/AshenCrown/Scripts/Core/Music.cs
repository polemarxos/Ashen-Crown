using UnityEngine;

namespace AshenCrown
{
    /// <summary>Two-source crossfading music: dungeon ambience in the menu and while exploring, battle music for the boss.</summary>
    public class Music : MonoBehaviour
    {
        AudioSource a, b, amb;
        string playing, ambPlaying;
        public static float volume = 0.5f;

        void Awake()
        {
            a = Src(); b = Src(); amb = Src();
        }

        AudioSource Src()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true; s.playOnAwake = false; s.spatialBlend = 0; s.volume = 0;
            return s;
        }

        void Update()
        {
            var g = Game.I;
            var bio = g.castle != null ? g.castle.biome : null;
            bool play = g.state == GameState.Play || g.state == GameState.End;
            bool fighting = false;
            if (play) foreach (var st in g.roomState) if (st == 1) fighting = true;
            // outdoors: quiet drone while exploring, the dungeon theme once a fight starts
            string want = g.state == GameState.Play && g.bossAlive ? "music_boss_1"
                        : !play ? "music_ambient_1"
                        : bio != null && bio.outdoor && !fighting ? "music_ambient_1"
                        : "music_dungeon_1";
            // area ambience: rain, wind, frogs, fire, dripping water
            string wantAmb = play && bio != null ? bio.ambience : null;
            if (wantAmb != ambPlaying)
            {
                ambPlaying = wantAmb;
                var clip = wantAmb != null ? Resources.Load<AudioClip>("Audio/" + wantAmb + "_1") : null;
                amb.Stop(); amb.clip = clip; amb.volume = 0;
                if (clip) amb.Play();
            }
            float ambTarget = ambPlaying != null && bio != null ? Settings.volume * bio.ambienceVolume : 0f;
            amb.volume = Mathf.MoveTowards(amb.volume, ambTarget, Time.deltaTime * 0.3f);
            if (want != playing)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + want);
                if (clip)
                {
                    var t = a; a = b; b = t;           // a = new, b = fading out
                    a.clip = clip; a.volume = 0; a.Play();
                }
                playing = want;
            }
            float target = volume * (playing == "music_boss_1" ? 0.8f : 0.55f);
            a.volume = Mathf.MoveTowards(a.volume, target, Time.deltaTime * 0.35f);
            b.volume = Mathf.MoveTowards(b.volume, 0, Time.deltaTime * 0.35f);
            if (b.volume <= 0 && b.isPlaying) b.Stop();
        }
    }
}
