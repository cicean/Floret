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
        [Tooltip("Only the old-film layer (grain, scratches, dust, vignette) over the whole view; colour bands and ink come from the system passthrough (colour LUT + edge rendering), so there is no camera picture and no frame.")]
        [SerializeField] bool filmOnly = true;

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

            if (!filmOnly) UpdateScene();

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

            material.SetVector("_CamA", new Vector4(
                (pp.x - crop.x) / crop.width, k.FocalLength.x / crop.width,
                (pp.y - crop.y) / crop.height, k.FocalLength.y / crop.height));
            return true;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
