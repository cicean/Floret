using Meta.XR;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Full-view overlay for the Cuphead filter (1930s hand-drawn cartoon). An inside-out sphere (2 m radius) around the
    /// head follows the head's position but not its rotation, so the room-fixed paper texture does not swim. The left
    /// camera image is passed to the Floret/CupheadToon shader with the pose it was captured at and the intrinsics, so
    /// each pixel can look up the real scene in its direction. The shader redraws it with flat cel fills, ink outlines,
    /// paper texture and old-film effects; this component also drives the stepped "boil" clock (about 12 Hz).
    /// Privacy: the camera image only goes to the GPU shader; nothing is stored or sent.
    /// </summary>
    public class CupheadToon : MonoBehaviour
    {
        [Tooltip("Material with shader Floret/CupheadToon; instanced so each filter keeps its own settings.")]
        [SerializeField] Material template;
        [SerializeField] float radius = 2f;
        [SerializeField] float revealSeconds = 1.5f;
        [Tooltip("Boil: how many times a second outlines, texture and grain are re-drawn (tune.json: boilHz).")]
        [SerializeField] float boilHz = 8f;
        [Tooltip("Only the old-film layer over the whole view; colour and ink then come from the system passthrough (colour LUT and edge rendering).")]
        [SerializeField] bool filmOnly = false;
        [Tooltip("Painted-frame mode: the camera picture goes through the Kuwahara painting and pen-line pass chain once per camera frame, and the overlay draws that result opaque over the whole view with a film-cel vignette. Off = film-only overlay.")]
        [SerializeField] bool painted = true;
        [Tooltip("Material with shader Hidden/Floret/PaintedFrame (the pass chain).")]
        [SerializeField] Material paintMaterial;
        [Tooltip("Width in texels of the painting render textures; the height follows the camera's aspect.")]
        [SerializeField, Range(160, 640)] int paintWidth = 448;
        [Header("Neural cartoon picture (openspec change cuphead-neural-frame)")]
        [Tooltip("Style network (ONNX, RGB 0..255 in and out), run on the headset. Without it the filter shows the painted picture alone.")]
        [SerializeField] Unity.InferenceEngine.ModelAsset neuralModel;
        [Tooltip("Width in pixels of the network's picture (a multiple of 4); the height follows the camera's aspect.")]
        [SerializeField, Range(96, 448)] int neuralWidth = 224;   // the candy model is fixed to 224 x 224
        [Tooltip("How many network layers run per rendered frame (more = faster result, more risk of a slow frame).")]
        [SerializeField, Range(1, 40)] int neuralLayersPerFrame = 6;
        [Tooltip("At most this many network runs per second (tune.json: neuralHz).")]
        [SerializeField] float neuralHz = 8f;

        Material material;
        float started = -1f;          // set when the camera picture is first usable; until then nothing is drawn
        CameraFrameDisplay display;
        Matrix4x4 camRotation = Matrix4x4.identity;
        bool haveRotation, haveIntrinsics;
        int tuningVersion = -1;

        // tune.json keys and the shader property each one drives (see LiveTuning).
        static readonly (string key, string property)[] Tunables =
        {
            ("bands", "_Bands"), ("bandSoft", "_BandSoft"), ("sat", "_Sat"), ("gain", "_Gain"), ("gamma", "_Gamma"),
            ("lineGain", "_LineGain"), ("lineLo", "_LineLo"), ("lineHi", "_LineHi"), ("lineWidth", "_LineWidth"),
            ("chromaEdge", "_ChromaEdge"), ("toneGamma", "_ToneGamma"), ("toneFloor", "_ToneFloor"), ("wobble", "_Wobble"), ("gap", "_Gap"), ("paper", "_Paper"), ("grain", "_Grain"),
            ("scratch", "_Scratch"), ("scan", "_Scan"), ("dust", "_Dust"), ("flicker", "_Flicker"), ("vignette", "_Vignette"),
        };
        readonly float[] defaults = new float[Tunables.Length];

        // tune.json keys and the property of the painting material each one drives.
        static readonly (string key, string property, float value)[] PaintTunables =
        {
            ("paintRadius", "_Radius", 3f), ("paintQ", "_Q", 8f), ("inkWidth", "_InkWidth", 1.2f), ("inkGain", "_InkGain", 14f),
            ("inkLo", "_InkLo", 0.05f), ("inkHi", "_InkHi", 0.16f), ("paintGain", "_Gain", 1.6f), ("paintToneGamma", "_ToneGamma", 0.8f),
            ("paintSoft", "_SoftStart", 0.5f), ("paintHue", "_Hue", 0.6f),
        };

        Vector4 camA;
        NeuralStylizer stylizer;
        float nextNeural, nextNeuralLog;
        RenderTexture rtBase, rtTensorA, rtTensorB, rtPaint, rtOut;
        int paintHeight;
        bool paintedOnce;

        // Allocates the painting render textures for this camera aspect: linear (they hold display values), clamped.
        void EnsurePaintTargets(Texture camTexture)
        {
            var aspect = camTexture.width > 0 && camTexture.height > 0 ? camTexture.height / (float)camTexture.width : 0.75f;
            var h = Mathf.Max(64, Mathf.RoundToInt(paintWidth * aspect));
            if (rtOut != null && paintHeight == h) return;

            Shader.SetGlobalFloat("_FloretPaintOn", 0f);
            ReleasePaintTargets();
            paintHeight = h;
            RenderTexture Make(RenderTextureFormat format, string name)
            {
                var rt = new RenderTexture(paintWidth, h, 0, format, RenderTextureReadWrite.Linear)
                    { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                rt.Create();
                return rt;
            }
            rtBase = Make(RenderTextureFormat.ARGB32, "PaintBase");
            rtTensorA = Make(RenderTextureFormat.ARGBHalf, "PaintTensorA");
            rtTensorB = Make(RenderTextureFormat.ARGBHalf, "PaintTensorB");
            rtPaint = Make(RenderTextureFormat.ARGB32, "PaintKuwahara");
            rtOut = Make(RenderTextureFormat.ARGB32, "PaintOut");
            paintMaterial.SetVector("_Texel", new Vector4(1f / paintWidth, 1f / h, paintWidth, h));
            material.SetTexture("_PaintTex", rtOut);
        }

        // The painted picture and where the camera picture sits in the room, for the cartoon characters (Floret/ToonObject)
        // that are drawn by ToonObjects on top of this overlay.
        void PublishGlobals()
        {
            var on = painted && paintedOnce && rtOut != null;
            Shader.SetGlobalFloat("_FloretPaintOn", on ? 1f : 0f);
            if (!on) return;
            Shader.SetGlobalTexture("_FloretPaintTex", rtOut);
            Shader.SetGlobalMatrix("_FloretCamRot", camRotation);
            Shader.SetGlobalVector("_FloretCamA", camA);
            Shader.SetGlobalVector("_FloretHead", transform.position);
        }

        // Starts a network run on the base picture of this camera frame, at most `neuralHz` times a second and never while a
        // run is still going: the network is slower than the camera, and the overlay shows each result by the rotation it was
        // captured at, so the picture stays put in the room whatever the delay.
        void StartNeural(Texture camTexture)
        {
            if (neuralModel == null) return;
            if (stylizer == null)
            {
                var w = Mathf.Max(96, (neuralWidth / 4) * 4);
                var aspect = camTexture.width > 0 && camTexture.height > 0 ? camTexture.height / (float)camTexture.width : 0.75f;
                // This network is fixed to a square input (224 x 224 in the model file): the 4:3 camera picture is squeezed into it and
                // the result is read back with the same uv, so every point still lands on the same place in the picture.
                var h = w;
                try { stylizer = new NeuralStylizer(neuralModel, w, h, neuralLayersPerFrame); Debug.Log($"[Floret] neural: model loaded, {w}x{h}"); }
                catch (System.Exception e) { Debug.LogWarning("[Floret] neural: could not load the model: " + e.Message); neuralModel = null; return; }
            }
            if (stylizer.Busy || Time.unscaledTime < nextNeural) return;
            nextNeural = Time.unscaledTime + 1f / Mathf.Max(0.5f, LiveTuning.Get("neuralHz", neuralHz));
            stylizer.Run(rtBase, camRotation);
        }

        void PublishNeural()
        {
            var on = stylizer != null && stylizer.HasResult;
            material.SetFloat("_NeuralOn", on ? 1f : 0f);
            material.SetFloat("_NeuralMix", LiveTuning.Get("neuralMix", 1f));
            if (on)
            {
                material.SetTexture("_NeuralTex", stylizer.Result);
                material.SetMatrix("_NeuralRot", stylizer.ResultRotation);
            }
            if (stylizer != null && Time.unscaledTime >= nextNeuralLog)
            {
                nextNeuralLog = Time.unscaledTime + 4f;
                Debug.Log($"[Floret] neural: results={stylizer.Version} lastRun={stylizer.LastSeconds * 1000f:F0} ms busy={stylizer.Busy}");
            }
        }

        void ReleasePaintTargets()
        {
            foreach (var rt in new[] { rtBase, rtTensorA, rtTensorB, rtPaint, rtOut })
                if (rt != null) { rt.Release(); Destroy(rt); }
            rtBase = rtTensorA = rtTensorB = rtPaint = rtOut = null;
        }

        // The painted-frame pass chain: base downsample, structure tensor, blur, anisotropic Kuwahara, pen lines and palette.
        // Run once per new camera frame (about 30 Hz), not per display frame.
        void RunPaintChain(Texture camTexture)
        {
            EnsurePaintTargets(camTexture);
            Graphics.Blit(camTexture, rtBase, paintMaterial, 0);
            Graphics.Blit(rtBase, rtTensorA, paintMaterial, 1);
            Graphics.Blit(rtTensorA, rtTensorB, paintMaterial, 2);
            Graphics.Blit(rtTensorB, rtTensorA, paintMaterial, 3);
            paintMaterial.SetTexture("_TensorTex", rtTensorA);
            Graphics.Blit(rtBase, rtPaint, paintMaterial, 4);
            Graphics.Blit(rtPaint, rtOut, paintMaterial, 5);
            paintedOnce = true;
            StartNeural(camTexture);
        }

        void Awake()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = "ToonSphere";
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * (radius * 2f);

            material = new Material(template) { name = template.name + " (instance)" };
            var r = sphere.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            display = FindAnyObjectByType<CameraFrameDisplay>();
            for (var i = 0; i < Tunables.Length; i++) defaults[i] = material.GetFloat(Tunables[i].property);
            material.SetFloat("_Reveal", 0f);
            material.SetFloat("_FilmOnly", filmOnly ? 1f : 0f);
            material.SetFloat("_PaintOn", 0f);
            if (painted && paintMaterial != null)
            {
                paintMaterial = new Material(paintMaterial) { name = paintMaterial.name + " (instance)" };
                foreach (var p in PaintTunables) paintMaterial.SetFloat(p.property, p.value);
            }
            else painted = false;
            if (filmOnly) started = Time.unscaledTime;
            material.SetFloat("_SceneOn", 0f);
        }

        void LateUpdate()
        {
            var head = transform.parent;
            if (head != null)
            {
                transform.position = head.position;
                transform.rotation = Quaternion.identity;
            }

            if (tuningVersion != LiveTuning.Version)
            {
                tuningVersion = LiveTuning.Version;
                for (var i = 0; i < Tunables.Length; i++)
                    material.SetFloat(Tunables[i].property, LiveTuning.Get(Tunables[i].key, defaults[i]));
            }

            if (painted)
                foreach (var p in PaintTunables) paintMaterial.SetFloat(p.property, LiveTuning.Get(p.key, p.value));

            if (!filmOnly) UpdateScene();
            material.SetFloat("_PaintOn", painted && paintedOnce ? 1f : 0f);
            PublishGlobals();
            PublishNeural();

            material.SetFloat("_BoilStep", BoilClock.Seed(Time.unscaledTime, LiveTuning.Get("boilHz", boilHz)));

            // Nothing is drawn (the styled passthrough shows) until the camera picture is usable; then the ink spreads in.
            if (started < 0f && haveRotation && haveIntrinsics && material.GetFloat("_SceneOn") > 0.5f) started = Time.unscaledTime;
            var t = started < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - started) / Mathf.Max(0.01f, revealSeconds));
            material.SetFloat("_Reveal", t);
        }

        // Camera image and the pose it was taken at; directions are mapped with the capture pose, not the head pose,
        // so the lookup stays glued to the room between camera frames.
        void UpdateScene()
        {
            var cam = display != null ? display.LeftCamera : null;
            if (cam == null || !cam.enabled || !cam.IsPlaying) { material.SetFloat("_SceneOn", 0f); return; }
            var texture = cam.GetTexture();
            if (texture == null) { material.SetFloat("_SceneOn", 0f); return; }

            if (cam.IsUpdatedThisFrame)
            {
                var pose = cam.GetCameraPose();
                if (pose.rotation != default)
                {
                    camRotation = Matrix4x4.Rotate(Quaternion.Inverse(pose.rotation));
                    haveRotation = true;
                }
            }
            if (!haveIntrinsics) haveIntrinsics = SetIntrinsics(cam);

            material.SetTexture("_SceneTex", texture);
            if (painted && (cam.IsUpdatedThisFrame || !paintedOnce)) RunPaintChain(texture);
            material.SetMatrix("_CamRot", camRotation);
            material.SetFloat("_SceneOn", haveRotation && haveIntrinsics ? 1f : 0f);
        }

        // Same geometry as MatrixRain.SetIntrinsics (inverse of CameraFrameDisplay.HeadPoint).
        bool SetIntrinsics(PassthroughCameraAccess cam)
        {
            var k = cam.Intrinsics;
            var sensor = (Vector2)k.SensorResolution;
            var cur = (Vector2)cam.CurrentResolution;
            if (sensor.x <= 0f || sensor.y <= 0f || cur.x <= 0f || cur.y <= 0f) return false;

            var scale = cur / sensor;
            scale /= Mathf.Max(scale.x, scale.y);
            var crop = new Rect(sensor.x * (1f - scale.x) * 0.5f, sensor.y * (1f - scale.y) * 0.5f,
                sensor.x * scale.x, sensor.y * scale.y);
            var pp = new Vector2(k.PrincipalPoint.x, sensor.y - k.PrincipalPoint.y);

            camA = new Vector4(
                (pp.x - crop.x) / crop.width, k.FocalLength.x / crop.width,
                (pp.y - crop.y) / crop.height, k.FocalLength.y / crop.height);
            material.SetVector("_CamA", camA);
            return true;
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat("_FloretPaintOn", 0f);
            stylizer?.Dispose();
            ReleasePaintTargets();
            if (paintMaterial != null && painted) Destroy(paintMaterial);
            if (material != null) Destroy(material);
        }
    }
}
