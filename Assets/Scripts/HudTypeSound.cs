using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Teletype click for every character the HUD types, and a soft two-tone beep when an analysis table completes, as in
    /// the reference clip. The sounds are synthesised at start-up (no audio files), limited to 30 clicks per second and
    /// kept quiet. `Muted` switches everything off.
    /// </summary>
    public class HudTypeSound : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float volume = 0.25f;
        [Tooltip("Optional replacement clicks (for example a sample cut from the reference clip).")]
        [SerializeField] AudioClip[] clickOverride;

        public static bool Muted;
        static HudTypeSound instance;

        const int Rate = 44100;
        AudioClip[] clicks;
        AudioClip beep;
        AudioSource[] sources;
        int nextSource;
        readonly ClickLimiter limiter = new ClickLimiter(30f);

        void Awake()
        {
            instance = this;
            clicks = clickOverride != null && clickOverride.Length > 0 ? clickOverride : new[] { Click(2100f, 0.030f, 1), Click(2500f, 0.026f, 2), Click(1800f, 0.034f, 3) };
            beep = Beep();
            sources = new AudioSource[4];
            for (var i = 0; i < sources.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;      // head-locked HUD: plain stereo is enough
                sources[i] = s;
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }

        /// <summary>One click, if sound is on and the rate limit allows it.</summary>
        public static void Typed()
        {
            if (instance == null || Muted || !instance.limiter.Allow(Time.unscaledTime)) return;
            instance.Play(instance.clicks[Random.Range(0, instance.clicks.Length)], 0.9f + Random.value * 0.2f, 1f);
        }

        /// <summary>The beep for a finished table.</summary>
        public static void Done()
        {
            if (instance == null || Muted) return;
            instance.Play(instance.beep, 1f, 0.7f);
        }

        void Play(AudioClip clip, float pitch, float gain)
        {
            var s = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            s.pitch = pitch;
            s.volume = volume * gain;
            s.clip = clip;
            s.Play();
        }

        // A key click: a short noise burst plus a decaying tick tone.
        static AudioClip Click(float freq, float seconds, int seed)
        {
            var n = (int)(Rate * seconds);
            var data = new float[n];
            var rng = new System.Random(seed);
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)Rate;
                var env = Mathf.Exp(-t * 170f);
                var noise = (float)(rng.NextDouble() * 2 - 1);
                data[i] = (noise * 0.55f + Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f) * env;
            }
            var clip = AudioClip.Create("HudClick" + seed, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Beep()
        {
            var n = (int)(Rate * 0.16f);
            var data = new float[n];
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)Rate;
                var f = t < 0.07f ? 1320f : 1760f;
                var env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 14f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f * env;
            }
            var clip = AudioClip.Create("HudBeep", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
