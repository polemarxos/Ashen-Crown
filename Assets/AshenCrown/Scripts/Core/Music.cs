using UnityEngine;

namespace AshenCrown
{
    /// <summary>Two-source crossfading music: dungeon ambience in the menu and while exploring, battle music for the boss.</summary>
    public class Music : MonoBehaviour
    {
        AudioSource a, b;
        string playing;
        public static float volume = 0.5f;

        void Awake()
        {
            a = Src(); b = Src();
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
            string want = g.state == GameState.Play && g.bossAlive ? "music_boss_1"
                        : g.state == GameState.Menu || g.state == GameState.Lobby ? "music_ambient_1"
                        : "music_dungeon_1";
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
