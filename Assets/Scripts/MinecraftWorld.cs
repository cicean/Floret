using Meta.XR;
using Meta.XR.EnvironmentDepth;
using UnityEngine.Android;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Full-view overlay for the Minecraft filter. An inside-out sphere (2 m radius) around the head follows the head's
    /// position but not its rotation, so the cube tiling stays fixed to the room's directions. The left camera image is
    /// passed to the Floret/MinecraftWorld shader together with the pose it was captured at and the intrinsics, so each
    /// cube can take its colour from the picture in its direction. Cubes switch on one after another over `revealSeconds`.
    /// Privacy: the camera image only goes to the GPU shader; nothing is stored or sent.
    /// </summary>
    public class MinecraftWorld : MonoBehaviour
    {
        [Tooltip("Material with shader Floret/MinecraftWorld; instanced so each filter keeps its own settings.")]
        [SerializeField] Material template;
        [SerializeField] float radius = 2f;
        [SerializeField] float revealSeconds = 2f;

        Material material;
        float started = -1f;          // set when the camera picture is first usable; until then nothing is drawn
        CameraFrameDisplay display;
        Matrix4x4 camRotation = Matrix4x4.identity;
        bool haveRotation, haveIntrinsics;
        static readonly int DepthTextureId = Shader.PropertyToID("_EnvironmentDepthTexture");
        EnvironmentDepthManager depth;
        float nextDepthLog;
        FilterToast toast;
        float noticeAt = -1f;
        float bornAt;
        Vector3 camPosition;
        int tuningVersion = -1;

        // tune.json keys and the shader property each one drives (see LiveTuning).
        static readonly (string key, string property)[] Tunables =
        {
            ("voxel", "_Voxel"), ("far", "_FarDist"), ("lightSteps", "_LightSteps"), ("lightFloor", "_LightFloor"), ("keep", "_Keep"),
            ("saturation", "_Saturation"), ("gain", "_Gain"), ("gamma", "_Gamma"), ("edgeDark", "_EdgeDark"), ("edgeWidth", "_EdgeWidth"),
        };
        readonly float[] defaults = new float[Tunables.Length];

        void Awake()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = "CubeSphere";
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * (radius * 2f);

            material = new Material(template) { name = template.name + " (instance)" };
            var r = sphere.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            display = FindAnyObjectByType<CameraFrameDisplay>();
            toast = FindAnyObjectByType<FilterToast>();
            bornAt = Time.unscaledTime;

            // Real geometry: the headset's environment depth (needs the scene permission, asked once).
            depth = FindAnyObjectByType<EnvironmentDepthManager>(FindObjectsInactive.Include);
            if (!Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
                Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission);
            if (depth != null) depth.enabled = true;
            else Debug.LogWarning("[Floret] Minecraft: no EnvironmentDepthManager in the scene; cubes use a flat far wall.");
            material.SetFloat("_DepthOn", 0f);
            for (var i = 0; i < Tunables.Length; i++) defaults[i] = material.GetFloat(Tunables[i].property);
            material.SetFloat("_Reveal", 0f);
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

            material.SetFloat("_DepthOn", depth != null && depth.enabled && depth.IsDepthAvailable ? 1f : 0f);
            // Point filtering keeps the depth map from blending near and far surfaces into a surface that is not there.
            if (depth != null && depth.IsDepthAvailable)
            {
                var depthTexture = Shader.GetGlobalTexture(DepthTextureId);
                if (depthTexture != null && depthTexture.filterMode != FilterMode.Point) depthTexture.filterMode = FilterMode.Point;
            }
            if (Time.unscaledTime >= nextDepthLog)
            {
                nextDepthLog = Time.unscaledTime + 3f;
                // Without depth the cubes sit on a flat far wall; say why, and repeat now and then until it is fixed.
                var granted = Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission);
                var ready = depth != null && depth.IsDepthAvailable;
                if (!ready && Time.unscaledTime - bornAt > 4f && Time.unscaledTime >= noticeAt)
                {
                    toast?.Show(!EnvironmentDepthManager.IsSupported ? "Minecraft: depth is not available on this device (flat view)"
                        : !granted ? "Minecraft: allow the scene (spatial data) permission for real 3D"
                        : "Minecraft: waiting for depth...", 5f);
                    noticeAt = Time.unscaledTime + 20f;
                }
                Debug.Log($"[Floret] depth: manager={(depth != null)} supported={EnvironmentDepthManager.IsSupported} enabled={(depth != null && depth.enabled)} available={(depth != null && depth.IsDepthAvailable)} permission={Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission)} scene={material.GetFloat("_SceneOn")}");
            }
            UpdateScene();

            // Nothing is drawn (the normal passthrough shows) until the camera picture is usable; then the cubes build up.
            if (started < 0f && haveRotation && haveIntrinsics && material.GetFloat("_SceneOn") > 0.5f) started = Time.unscaledTime;
            var t = started < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - started) / Mathf.Max(0.01f, revealSeconds));
            material.SetFloat("_Reveal", Mathf.SmoothStep(0f, 1f, t));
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
                    camPosition = pose.position;
                    haveRotation = true;
                }
            }
            if (!haveIntrinsics) haveIntrinsics = SetIntrinsics(cam);

            material.SetTexture("_SceneTex", texture);
            material.SetMatrix("_CamRot", camRotation);
            material.SetVector("_CamPos", camPosition);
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
            // Depth is switched by FilterController (an overlay that is destroyed after a switch must not turn it off again).
            if (material != null) Destroy(material);
        }
    }
}
