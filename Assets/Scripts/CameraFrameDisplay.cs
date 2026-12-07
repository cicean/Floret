using Meta.XR;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Shows live stereo passthrough camera frames. Each eye has its own quad, placed where its camera's
    /// field of view lands at a fixed distance, using the camera intrinsics and lens offset (the same
    /// geometry the Meta API uses for rays), so the picture lines up with the real world.
    /// Camera components stay disabled until permission is granted, so no frame is read before the user
    /// accepts. While no frame has arrived the quads are hidden, so the system passthrough layer stays
    /// visible (fallback path).
    /// </summary>
    public class CameraFrameDisplay : MonoBehaviour
    {
        [SerializeField] PassthroughCameraAccess leftCamera;
        [SerializeField] PassthroughCameraAccess rightCamera;
        [SerializeField] MeshFilter leftQuad;
        [SerializeField] MeshFilter rightQuad;
        [Tooltip("Distance from the camera, along its optical axis, at which the image is placed.")]
        [SerializeField] float distance = 1.0f;

        public float Distance => distance;
        public PassthroughCameraAccess LeftCamera => leftCamera;

        bool built, feedHidden;
        Material leftMaterial, rightMaterial;

        /// <summary>Use the template (shader with _MainTex and _Eye) for both eyes. It is instanced per eye.</summary>
        public void SetFeedMaterial(Material template)
        {
            if (leftMaterial != null) Destroy(leftMaterial);
            if (rightMaterial != null) Destroy(rightMaterial);
            leftMaterial = new Material(template) { name = template.name + " (left)" };
            rightMaterial = new Material(template) { name = template.name + " (right)" };
            leftMaterial.SetFloat("_Eye", 0f);
            rightMaterial.SetFloat("_Eye", 1f);
            leftQuad.GetComponent<Renderer>().sharedMaterial = leftMaterial;
            rightQuad.GetComponent<Renderer>().sharedMaterial = rightMaterial;
            leftCamera.TargetMaterial = leftMaterial;
            rightCamera.TargetMaterial = rightMaterial;
        }

        void Awake()
        {
            SetVisible(false);
        }

        void OnEnable() => CameraAccessGate.StateChanged += OnState;
        void OnDisable() => CameraAccessGate.StateChanged -= OnState;

        void Start() => OnState(CameraAccessGate.State);

        void OnState(CameraAccessState state)
        {
            if (state != CameraAccessState.Granted) return;
            if (leftCamera != null && !leftCamera.enabled) leftCamera.enabled = true;
            if (rightCamera != null && !rightCamera.enabled) rightCamera.enabled = true;
        }

        // ---- freeze: while a head analysis runs the picture we draw stands still ---------------------------------------
        RenderTexture leftFrozen, rightFrozen;

        /// <summary>True while the camera picture is held (see Freeze).</summary>
        public bool Frozen { get; private set; }

        /// <summary>
        /// Holds the picture we draw (the filtered camera feed) on the last frame, as the film does while it analyses a
        /// captured head, and lets it run again afterwards. The system's own passthrough at the edge of the view is not ours
        /// and keeps running. Detection keeps getting live frames.
        /// </summary>
        public void Freeze(bool on)
        {
            if (on == Frozen || !built) return;
            if (on)
            {
                leftFrozen = Snapshot(leftCamera, leftFrozen);
                rightFrozen = Snapshot(rightCamera, rightFrozen);
                if (leftFrozen == null || rightFrozen == null) return;
                leftCamera.TargetMaterial = null;       // the camera API stops writing frames into the feed material
                rightCamera.TargetMaterial = null;
                leftMaterial.SetTexture("_MainTex", leftFrozen);
                rightMaterial.SetTexture("_MainTex", rightFrozen);
                Frozen = true;
            }
            else
            {
                leftCamera.TargetMaterial = leftMaterial;
                rightCamera.TargetMaterial = rightMaterial;
                Frozen = false;
            }
        }

        static RenderTexture Snapshot(PassthroughCameraAccess cam, RenderTexture rt)
        {
            var tex = cam != null ? cam.GetTexture() : null;
            if (tex == null) return null;
            if (rt == null || rt.width != tex.width || rt.height != tex.height)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(tex.width, tex.height, 0, RenderTextureFormat.ARGB32) { name = "FrozenFeed" };
            }
            Graphics.Blit(tex, rt);
            return rt;
        }

        static bool Playing(PassthroughCameraAccess c) => c != null && c.enabled && c.IsPlaying;

        /// <summary>Hide the camera-image quads (cameras keep running for detection, zoom and exposure metering).</summary>
        public void SetFeedHidden(bool hidden)
        {
            feedHidden = hidden;
            if (hidden) SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            if (leftQuad != null) leftQuad.GetComponent<Renderer>().enabled = visible;
            if (rightQuad != null) rightQuad.GetComponent<Renderer>().enabled = visible;
        }

        void Update()
        {
            // Show the quads only when both eyes have an image; otherwise keep the system passthrough.
            var playing = Playing(leftCamera) && Playing(rightCamera);
            if (playing && !built) Build();
            if (playing && built && !Frozen)
            {
                // Each quad stays where the head was when its frame was taken. Between frames it is fixed in
                // the room instead of riding along with the head, so turning does not make the picture swim.
                PlaceAtCapturePose(leftQuad, leftCamera);
                PlaceAtCapturePose(rightQuad, rightCamera);
            }
            SetVisible(playing && built && !feedHidden);
            if (playing && built) CameraAccessGate.ReportStreaming();
        }

        void PlaceAtCapturePose(MeshFilter quad, PassthroughCameraAccess cam)
        {
            if (!cam.IsUpdatedThisFrame) return;
            var camPose = cam.GetCameraPose();
            if (camPose.rotation == default) return;
            var lens = cam.Intrinsics.LensOffset;
            var headRotation = camPose.rotation * Quaternion.Inverse(lens.rotation);
            var headPosition = camPose.position - headRotation * lens.position;
            quad.transform.SetPositionAndRotation(headPosition, headRotation);
        }

        void Build()
        {
            // The quads follow capture poses in room space, so they must not be children of the head.
            leftQuad.transform.SetParent(null, true);
            rightQuad.transform.SetParent(null, true);
            leftQuad.sharedMesh = MakeQuad(leftCamera);
            rightQuad.sharedMesh = MakeQuad(rightCamera);
            built = true;
            Debug.Log($"[Floret] camera feed placed at {distance} m (L {leftCamera.CurrentResolution}, R {rightCamera.CurrentResolution}, " +
                      $"sensor {leftCamera.Intrinsics.SensorResolution}, f {leftCamera.Intrinsics.FocalLength}, pp {leftCamera.Intrinsics.PrincipalPoint})");
        }

        /// <summary>The camera image's point (vx, vy in 0..1, y up) as a position in head space at `dist` metres along the optical axis.</summary>
        public Vector3 HeadPoint(PassthroughCameraAccess cam, float vx, float vy, float dist)
        {
            var k = cam.Intrinsics;
            var sensor = (Vector2)k.SensorResolution;
            var cur = (Vector2)cam.CurrentResolution;

            // The delivered image is a centred crop of the sensor (same rule as the API's CalcSensorCropRegion).
            var scale = cur / sensor;
            scale /= Mathf.Max(scale.x, scale.y);
            var crop = new Rect(sensor.x * (1f - scale.x) * 0.5f, sensor.y * (1f - scale.y) * 0.5f,
                sensor.x * scale.x, sensor.y * scale.y);

            // The API mirrors the principal point's Y into bottom-up viewport orientation.
            var pp = new Vector2(k.PrincipalPoint.x, sensor.y - k.PrincipalPoint.y);

            var dir = new Vector3(
                (crop.x + crop.width * vx - pp.x) / k.FocalLength.x,
                (crop.y + crop.height * vy - pp.y) / k.FocalLength.y,
                1f);
            return k.LensOffset.position + k.LensOffset.rotation * (dir * dist);
        }

        // Corner positions in head space: where the camera's view of the image corners lands at `distance`.
        // Same maths as PassthroughCameraAccess.ViewportPointToRay, but in head space (the quad is a child of
        // the centre eye), so the placement does not depend on where the head is.
        Mesh MakeQuad(PassthroughCameraAccess cam)
        {
            Vector3 Corner(float vx, float vy) => HeadPoint(cam, vx, vy, distance);

            var mesh = new Mesh { name = "CameraFeedQuad" };
            mesh.vertices = new[] { Corner(0, 0), Corner(1, 0), Corner(0, 1), Corner(1, 1) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
