using Meta.XR;
using UnityEngine;
using UnityEngine.Rendering;

namespace Floret
{
    /// <summary>
    /// Measures how bright the scene is and turns it into an exposure gain for the red look, so a dim room and a lit
    /// room both end up with visible shadow detail and strong contrast. Four times a second the camera frame is
    /// shrunk to 16x16 on the GPU and read back; only that tiny average is used. Nothing is stored or sent.
    /// </summary>
    public class AutoExposure : MonoBehaviour
    {
        [SerializeField] PassthroughCameraAccess camera_;
        [SerializeField] float interval = 0.25f;
        [SerializeField] float minGain = 0.5f;
        [SerializeField] float maxGain = 3f;
        [Tooltip("How fast the gain follows (per second); about 2 means a lights-on/off change settles in ~2 s.")]
        [SerializeField] float followSpeed = 2f;

        RenderTexture small;
        bool pending;
        float next;

        bool active;

        /// <summary>
        /// Turning it off puts the global exposure back to 1, so a filter without auto exposure (Cuphead) does not inherit the
        /// last gain of the previous filter.
        /// </summary>
        public bool Active
        {
            get => active;
            set
            {
                if (active && !value) { Gain = 1f; Shader.SetGlobalFloat("_FloretExposure", 1f); }
                active = value;
            }
        }

        /// <summary>Set per filter by FilterController (tune.json can still override while tuning).</summary>
        public float Target { get; set; } = 0.28f;
        /// <summary>Log-average metering: one bright lamp in a dark room does not darken the whole view.</summary>
        public bool LogAverage { get; set; }
        public float Gain { get; private set; } = 1f;
        public float Mean { get; private set; } = -1f;

        void Awake() => Shader.SetGlobalFloat("_FloretExposure", 1f);

        void Update()
        {
            if (!Active || pending || Time.unscaledTime < next) return;
            if (camera_ == null || !camera_.enabled || !camera_.IsPlaying) return;
            var texture = camera_.GetTexture();
            if (texture == null) return;

            if (small == null) small = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32) { name = "ExposureProbe" };
            Graphics.Blit(texture, small);
            pending = true;
            next = Time.unscaledTime + interval;
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, OnReadback);
        }

        void OnReadback(AsyncGPUReadbackRequest request)
        {
            pending = false;
            if (request.hasError || this == null) return;
            var pixels = request.GetData<Color32>();
            if (pixels.Length == 0) return;

            var sum = 0f;
            for (var i = 0; i < pixels.Length; i++)
                sum += (0.299f * pixels[i].r + 0.587f * pixels[i].g + 0.114f * pixels[i].b) / 255f;
            Mean = sum / pixels.Length;

            // Optional (tune.json "exposureLog" = 1): log-average metering, so one bright lamp does not darken the whole view.
            if (LogAverage || LiveTuning.Get("exposureLog", 0f) > 0.5f)
            {
                var logSum = 0f;
                for (var i = 0; i < pixels.Length; i++)
                {
                    var l = (0.299f * pixels[i].r + 0.587f * pixels[i].g + 0.114f * pixels[i].b) / 255f;
                    logSum += Mathf.Log(Mathf.Max(l, 0.01f));
                }
                Mean = Mathf.Exp(logSum / pixels.Length);
            }

            var wanted = RedRamp.ExposureGain(Mean, LiveTuning.Get("exposureTarget", Target), LiveTuning.Get("minGain", minGain), LiveTuning.Get("maxGain", maxGain));
            Gain = Mathf.Lerp(Gain, wanted, 1f - Mathf.Exp(-followSpeed * interval));
            Shader.SetGlobalFloat("_FloretExposure", Gain);
        }

        void OnDestroy()
        {
            if (small != null) small.Release();
        }
    }
}
