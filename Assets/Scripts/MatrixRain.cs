
using Meta.XR;
using Meta.XR.EnvironmentDepth;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;

namespace Floret
{
    /// <summary>
    /// Falling-code overlay for the Matrix filter. Builds an inside-out sphere (2 m radius) around the head that
    /// follows the head's position but not its rotation, so the rain stays fixed to the room's directions: turning
    /// the head sweeps across it. Columns start raining one after another over `revealSeconds` when the filter is
    /// selected (the entering effect).
    ///
    /// Scene interaction, all done in the Floret/MatrixRain shader (no person-specific drawing: every object gets the effect):
    ///  - the left camera image is passed in with the pose it was taken at, so the shader can look up how bright the
    ///    world is in the direction of each glyph cell (bright windows and lights make bolder code);
    ///  - the same lookup draws the whole picture as code (people and objects alike): a glyph mosaic whose density and
    ///    brightness follow the scene, with 0/1 digits along edges.
    ///
    /// Surface look (openspec change matrix-surface-rain): while the headset's environment depth is available, the shader
    /// lays the code on the real surfaces (normals and roughness from depth, code fixed to the room), draws depth edges and
    /// creases as lines. Without depth
    /// (permission, unsupported, not ready) it draws nothing and says why with a notice. People and animals get no special treatment.
    /// Offline: depth runs on the headset. Only the Matrix filter uses any of this.
    /// Privacy: the camera image only goes to the GPU shader; nothing is stored or sent.
    /// </summary>
    public class MatrixRain : MonoBehaviour
    {
        [Tooltip("Material with shader Floret/MatrixRain; instanced so each filter keeps its own settings.")]
        [SerializeField] Material template;
        [SerializeField] float radius = 2f;
        [SerializeField] float revealSeconds = 2.5f;
        [Tooltip("Size of the face ellipse relative to the estimate from the body box (tune.json: faceSize).")]
        [SerializeField, Range(0.5f, 2f)] float faceScale = 1.3f;
        [Tooltip("Size of the whole-body (or animal) lift area relative to the detected box (tune.json: bodySize).")]
        [SerializeField, Range(0.6f, 1.6f)] float bodyScale = 1.1f;


        Material material;
        float started;
        CameraFrameDisplay display;
        Matrix4x4 camRotation = Matrix4x4.identity;
        bool haveRotation, haveIntrinsics;
        int tuningVersion = -1;

        const int MaxFaces = 3;
        PersonDetector detector;
        readonly Vector4[] faces = new Vector4[MaxFaces];
        readonly Vector4[] bodies = new Vector4[MaxFaces];
        readonly List<(Vector3 lowerLeft, Vector3 upperRight)> targets = new List<(Vector3, Vector3)>();

        // Depth (the same on-device Meta depth the other depth filter uses; this filter turns it on while it is active).
        static readonly int DepthTextureId = Shader.PropertyToID("_EnvironmentDepthTexture");
        EnvironmentDepthManager depth;
        FilterToast toast;
        float bornAt, nextNotice;


        // tune.json keys and the shader property each one drives (see LiveTuning).
        static readonly (string key, string property)[] Tunables =
        {
            ("fillGain", "_FillGain"), ("rainGain", "_Gain"), ("density", "_Density"), ("gamma", "_Gamma"),
            ("darkCut", "_DarkCut"), ("levelHi", "_LevelHi"), ("fillScale", "_FillScale"), ("fillGamma", "_FillGamma"), ("levelMax", "_LevelMax"),
            ("lineGain", "_LineGain"), ("lineLo", "_LineLo"), ("lineHi", "_LineHi"), ("lineWidth", "_LineWidth"),
            ("rainDark", "_RainDark"), ("rainBright", "_RainBright"), ("columns", "_Columns"), ("speed", "_Speed"),
            ("faceGain", "_FaceGain"), ("faceDark", "_FaceDark"), ("faceHi", "_FaceHi"), ("faceGamma", "_FaceGamma"),
            ("faceMax", "_FaceMax"), ("faceLine", "_FaceLine"), ("faceRain", "_FaceRain"), ("bodyGain", "_BodyGain"),
            // Surface look.
            ("far", "_FarDist"), ("cellSize", "_CellSize"), ("surfaceGain", "_SurfaceGain"), ("codeCap", "_CodeCap"), ("cover", "_Cover"),
            ("surfGamma", "_SurfGamma"), ("surfDark", "_SurfDark"), ("surfBright", "_SurfBright"), ("weakCut", "_WeakCut"),
            ("depthParallax", "_Parallax"), ("facingShade", "_FacingShade"), ("headSpeed", "_HeadSpeed"), ("shimmerRate", "_ShimmerRate"),
            ("lineDepth", "_LineDepth"), ("lineCrease", "_LineCrease"), ("edgeStep", "_EdgeStep"), ("thermal", "_Thermal"), ("stippleGain", "_StippleGain"), ("specks", "_Specks"),
            ("peopleGain", "_PeopleGain"),
        };
        readonly float[] defaults = new float[Tunables.Length];

        void Awake()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = "RainSphere";
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * (radius * 2f);

            material = new Material(template) { name = template.name + " (instance)" };
            var r = sphere.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            display = FindAnyObjectByType<CameraFrameDisplay>();
            detector = FindAnyObjectByType<PersonDetector>();
            toast = FindAnyObjectByType<FilterToast>();
            bornAt = Time.unscaledTime;

            // Real geometry: the headset's environment depth (needs the scene permission, asked once). Which headsets can
            // do this is decided in MatrixDeviceProfile, the place to plug in other hardware later.
            mode = MatrixDeviceProfile.Resolve();
            if (mode == MatrixSurfaceMode.DepthSurface)
            {
                depth = FindAnyObjectByType<EnvironmentDepthManager>(FindObjectsInactive.Include);
                if (!Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
                    Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission);
                if (depth != null) depth.enabled = true;
                else Debug.LogWarning("[Floret] Matrix: no EnvironmentDepthManager in the scene; nothing can be drawn.");
            }
            material.SetFloat("_DepthOn", 0f);
            material.SetFloat("_SilCount", 0f);

            for (var i = 0; i < Tunables.Length; i++) defaults[i] = material.GetFloat(Tunables[i].property);
            started = Time.unscaledTime;
            material.SetFloat("_Reveal", 0f);
            material.SetFloat("_SceneOn", 0f);
            material.SetFloat("_FaceCount", 0f);
        }

        void LateUpdate()
        {
            // Follow the head position (the parent is the centre eye anchor) but keep world orientation.
            var head = transform.parent;
            if (head != null)
            {
                transform.position = head.position;
                transform.rotation = Quaternion.identity;
            }

            var t = Mathf.Clamp01((Time.unscaledTime - started) / Mathf.Max(0.01f, revealSeconds));
            material.SetFloat("_Reveal", Mathf.SmoothStep(0f, 1f, t));

            if (tuningVersion != LiveTuning.Version)
            {
                tuningVersion = LiveTuning.Version;
                for (var i = 0; i < Tunables.Length; i++)
                    material.SetFloat(Tunables[i].property, LiveTuning.Get(Tunables[i].key, defaults[i]));
            }

            UpdateDepth();
            UpdateScene();
            UpdateFaces();
        }

        // Depth on or off for the shader, depth texture point-filtered (blending near and far would invent a surface),
        // and a notice naming the reason while the surface look is not available (repeated until it is).
        MatrixSurfaceMode mode;
        float nextLog;
        void UpdateDepth()
        {
            if (mode != MatrixSurfaceMode.DepthSurface)
            {
                material.SetFloat("_DepthOn", 0f);
                if (Time.unscaledTime - bornAt > 2f && Time.unscaledTime >= nextNotice) { toast?.Show(MatrixDeviceProfile.UnsupportedNotice, 5f); nextNotice = Time.unscaledTime + 20f; }
                return;
            }
            // The previous Matrix overlay is destroyed after this one is created when the filter is re-applied, and its
            // OnDestroy turns depth off: switch it back on while this overlay lives.
            if (depth != null && !depth.enabled) depth.enabled = true;
            var ready = depth != null && depth.enabled && depth.IsDepthAvailable;
            material.SetFloat("_DepthOn", ready ? 1f : 0f);
            if (Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 5f;
                Debug.Log("[Floret] matrix depth: ready=" + ready + " mgr=" + (depth != null) + " enabled=" + (depth != null && depth.enabled) + " avail=" + (depth != null && depth.IsDepthAvailable) + " tex=" + (Shader.GetGlobalTexture(DepthTextureId) != null));
            }
            if (ready)
            {
                var depthTexture = Shader.GetGlobalTexture(DepthTextureId);
                if (depthTexture != null && depthTexture.filterMode != FilterMode.Point) depthTexture.filterMode = FilterMode.Point;
                return;
            }
            if (Time.unscaledTime - bornAt > 4f && Time.unscaledTime >= nextNotice)
            {
                var granted = Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission);
                toast?.Show(!EnvironmentDepthManager.IsSupported ? "Matrix: depth is not available on this device"
                    : !granted ? "Matrix: allow the scene (spatial data) permission"
                    : "Matrix: waiting for depth...", 5f);
                nextNotice = Time.unscaledTime + 20f;
            }
        }


        static float Yaw01(Vector3 d) => Mathf.Atan2(d.x, d.z) * 0.15915494f + 0.5f;
        static float TanPitch(Vector3 d) => d.y / Mathf.Max(Mathf.Sqrt(d.x * d.x + d.z * d.z), 0.0001f);

        // Camera image and the pose it was taken at. Directions are mapped with the capture pose (not the current
        // head pose), so the lookup stays glued to the room while the head moves between camera frames.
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

        // Same geometry as CameraFrameDisplay.HeadPoint, inverted: a direction in camera space to a point in the
        // delivered image (the image is a centred crop of the sensor; the API mirrors the principal point's Y).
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

        // Faces: the person detector gives body boxes; the head at the top of each box becomes a soft ellipse in the
        // shader, where the code is brightened and made denser so the face reads clearly.
        void UpdateFaces()
        {
            var n = 0;
            if (detector != null && detector.Active)
            {
                detector.CopyTargets(targets);
                var centre = transform.position;
                var scale = LiveTuning.Get("faceSize", faceScale);
                var bodyScaleNow = LiveTuning.Get("bodySize", bodyScale);
                foreach (var (ll, ur) in targets)
                {
                    if (n >= MaxFaces) break;
                    var a = ll - centre;
                    var b = ur - centre;
                    if (FaceRegion.FromPersonBox(a.x, a.y, a.z, b.x, b.y, b.z, scale,
                            out var cyaw, out var ctan, out var ryaw, out var rtan))
                    {
                        // The whole body (or animal) as a soft area, so the person stands out and not only the face.
                        if (FaceRegion.BodyFromBox(a.x, a.y, a.z, b.x, b.y, b.z, bodyScaleNow, out var byaw, out var btan, out var bryaw, out var brtan))
                            bodies[n] = new Vector4(byaw, btan, bryaw, brtan);
                        else
                            bodies[n] = new Vector4(cyaw, ctan, 0f, 0f);
                        faces[n++] = new Vector4(cyaw, ctan, ryaw, rtan);
                    }
                }
            }
            material.SetVectorArray("_Faces", faces);
            material.SetVectorArray("_Bodies", bodies);
            material.SetFloat("_FaceCount", n);
        }

        void OnDestroy()
        {
            // Depth is switched by FilterController (an overlay that is destroyed after a switch must not turn it off again).
            if (material != null) Destroy(material);
        }
    }
}
