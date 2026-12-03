using System.Collections.Generic;
using Meta.XR;
using Unity.InferenceEngine;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Finds people in the camera image with a small on-device model (YOLO11n) a few times per second and
    /// draws a cream target box, zoom box and measurement table for each one in head space.
    ///
    /// Privacy: the camera frame only goes GPU texture -> model input -> boxes. Nothing is written to disk
    /// and nothing is sent anywhere; only box coordinates leave the model.
    /// </summary>
    public class PersonDetector : MonoBehaviour
    {
        [SerializeField] ModelAsset model;
        [SerializeField] Material letterboxMaterial;
        [SerializeField] Material boxMaterial;
        [Tooltip("Template for the zoom box inside each target (shader Floret/ZoomCrop).")]
        [SerializeField] Material zoomMaterial;
        [Tooltip("Template for the white object outline (shader Floret/ObjectOutline).")]
        [SerializeField] Material outlineMaterial;
        [SerializeField, Range(0f, 1f)] float objectScoreThreshold = 0.35f;
        [SerializeField] PassthroughCameraAccess camera_;
        [SerializeField] CameraFrameDisplay display;
        [SerializeField] Transform boxParent;
        [Tooltip("Model runs this many times per second, not every frame.")]
        [SerializeField] float detectionsPerSecond = 10f;
        [SerializeField, Range(0f, 1f)] float scoreThreshold = 0.4f;
        [SerializeField, Range(0f, 1f)] float iouThreshold = 0.5f;
        [Tooltip("A box stays this long after its person was last seen, so it does not flicker.")]
        [SerializeField] float holdSeconds = 0.5f;
        [Tooltip("How fast a box slides to its newest position (higher = snappier).")]
        [SerializeField] float followSpeed = 14f;
        [Tooltip("Seconds the box is pushed ahead along the person's measured velocity, to make up for the detection delay.")]
        [SerializeField] float predictSeconds = 0.18f;
        [Tooltip("Model layers run per frame. Spreads the work over several frames so the frame rate holds.")]
        [SerializeField] int layersPerFrame = 40;

        const int Size = 320;       // model input; the model file is the 640 YOLO11n re-cut for 320 (about a quarter of the work)
        const float Pad = 0.125f; // 4:3 image centred in a square: (1 - 3/4) / 2

        Worker worker;
        RenderTexture input;
        readonly DetectionTracker tracker = new DetectionTracker(0.2f, 4);
        readonly Dictionary<int, Target> targets = new Dictionary<int, Target>();
        readonly List<TargetBox> freeBoxes = new List<TargetBox>();
        readonly List<int> expired = new List<int>();

        // One person: where the box should be (target) and where it is drawn now (shown), both in room space.
        class Target
        {
            public TargetBox Box;
            public Vector3 TargetLL, TargetUR, ShownLL, ShownUR;
            public Vector3 VelLL, VelUR;        // room-space velocity of the corners, from the last two detections
            public float LastUpdate;
            public float Born, LastSeen, Score;
            public Rect View;
            public int Id;
        }
        // Non-person objects: tracked the same way, shown only for the one the wearer looks at (GazeScan).
        readonly DetectionTracker objectTracker = new DetectionTracker(0.2f, 4);
        readonly Dictionary<int, ObjectTarget> objects = new Dictionary<int, ObjectTarget>();
        readonly GazeScan gaze = new GazeScan();
        readonly List<(int id, float area)> gazeCandidates = new List<(int, float)>();
        ObjectHighlight highlight;
        readonly List<int> expiredObjects = new List<int>();

        class ObjectTarget
        {
            public Vector3 TargetLL, TargetUR, ShownLL, ShownUR;
            public Vector3 VelLL, VelUR;
            public float LastUpdate, LastSeen;
            public Rect View;
            public int Id, ClassId;
        }
        bool active, busy;
        float nextRun, lastSeen, lastLogTime;
        int lastLoggedCount = -1, frameCount;
        float frameTime;

        public bool Active
        {
            get => active;
            set
            {
                if (active == value) return;
                active = value;
                if (!active) HideAll();
            }
        }
        /// <summary>False when another overlay (the Matrix rain) uses the detections and the target boxes must not be drawn.</summary>
        public bool ShowBoxes { get; set; } = true;

        /// <summary>Current people as room-space box corners (lower-left, upper-right); the Matrix rain finds faces from them.</summary>
        public int CopyTargets(List<(Vector3 lowerLeft, Vector3 upperRight)> into)
        {
            into.Clear();
            foreach (var t in targets.Values)
                if (Time.unscaledTime - t.LastSeen <= holdSeconds) into.Add((t.ShownLL, t.ShownUR));
            return into.Count;
        }

        public struct Detection
        {
            public int Id, ClassId;           // ClassId is the COCO class (0 = person); Id is unique across people and objects
            public Vector3 LowerLeft, UpperRight;
        }

        /// <summary>Everything currently tracked (people and objects) as room-space box corners with the COCO class.</summary>
        public int CopyDetections(List<Detection> into)
        {
            into.Clear();
            foreach (var t in targets.Values)
                if (Time.unscaledTime - t.LastSeen <= holdSeconds)
                    into.Add(new Detection { Id = t.Id, ClassId = 0, LowerLeft = t.ShownLL, UpperRight = t.ShownUR });
            foreach (var o in objects.Values)
                if (Time.unscaledTime - o.LastSeen <= holdSeconds)
                    into.Add(new Detection { Id = 100000 + o.Id, ClassId = o.ClassId, LowerLeft = o.ShownLL, UpperRight = o.ShownUR });
            return into.Count;
        }

        public string Status { get; private set; } = "off";

        void Start()
        {
            if (model == null) { Status = "no model"; return; }
            var source = ModelLoader.Load(model);
            var graph = new FunctionalGraph();
            var inputs = graph.AddInputs(source);
            var output = Functional.Forward(source, inputs)[0];            // (1, 84, 8400): 4 box values, 80 class scores
            var coords = output[0, 0..4, ..].Transpose(0, 1);              // (8400, 4): centre x, centre y, w, h
            // Person (class 0) and common animals (COCO 15 cat, 16 dog, 17 horse, 18 sheep, 19 cow, 21 bear): the best score
            // of any of them, so the Matrix filter can lift people and animals out of the scene alike.
            var person = output[0, 4, ..];                                 // (8400)
            foreach (var animal in new[] { 15, 16, 17, 18, 19, 21 })
                person = Functional.Max(person, output[0, 4 + animal, ..]);
            var cornerMatrix = new Tensor<float>(new TensorShape(4, 4), new float[]
            {
                1, 0, 1, 0,
                0, 1, 0, 1,
                -0.5f, 0, 0.5f, 0,
                0, -0.5f, 0, 0.5f
            });
            var corners = Functional.MatMul(coords, Functional.Constant(cornerMatrix));
            var keep = Functional.NMS(corners, person, iouThreshold, scoreThreshold);
            var keptCoords = Functional.IndexSelect(coords, 0, keep);      // (N, 4)
            var keptScores = Functional.IndexSelect(person, 0, keep);      // (N)

            // Everything else (COCO classes other than person and the animals above): best class per candidate, own NMS.
            var objectMask = new float[80];
            for (var c = 0; c < objectMask.Length; c++) objectMask[c] = 1f;
            foreach (var c in new[] { 0, 15, 16, 17, 18, 19, 21 }) objectMask[c] = 0f;
            var classScores = output[0, 4..84, ..] * Functional.Constant(new Tensor<float>(new TensorShape(80, 1), objectMask));   // (80, 8400)
            var objectScore = Functional.ReduceMax(classScores, 0, false);                                                           // (8400)
            var objectClass = Functional.ArgMax(classScores, 0, false).Float();                                                      // (8400)
            var keepObjects = Functional.NMS(corners, objectScore, iouThreshold, objectScoreThreshold);
            var objCoords = Functional.IndexSelect(coords, 0, keepObjects);
            var objScores = Functional.IndexSelect(objectScore, 0, keepObjects);
            var objClasses = Functional.IndexSelect(objectClass, 0, keepObjects);
            worker = new Worker(graph.Compile(keptCoords, keptScores, objCoords, objScores, objClasses), BackendType.GPUCompute);
            input = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32);
            Status = "ready";
        }

        void Update()
        {
            frameCount++;
            frameTime += Time.unscaledDeltaTime;
            if (active) UpdateBoxes();

            if (!active || busy || worker == null || Time.unscaledTime < nextRun) return;
            if (camera_ == null || !camera_.enabled || !camera_.IsPlaying) return;
            var texture = camera_.GetTexture();
            if (texture == null) return;

            nextRun = Time.unscaledTime + 1f / Mathf.Max(0.5f, LiveTuning.Get("detectRate", detectionsPerSecond));
            Run(texture);
        }

        async void Run(Texture texture)
        {
            busy = true;
            var started = Time.realtimeSinceStartup;
            var headAtStart = boxParent.rotation;
            try
            {
                var pose = camera_.GetCameraPose();
                letterboxMaterial.SetFloat("_Pad", Pad);
                Graphics.Blit(texture, input, letterboxMaterial);

                using var tensor = new Tensor<float>(new TensorShape(1, 3, Size, Size));
                TextureConverter.ToTensor(input, tensor, default);
                // Run the model a few layers per frame instead of all at once, so rendering never stalls.
                var steps = worker.ScheduleIterable(tensor);
                var layer = 0;
                while (steps.MoveNext())
                    if (++layer % Mathf.Max(1, (int)LiveTuning.Get("detectLayers", layersPerFrame)) == 0) await Awaitable.NextFrameAsync();

                using var coords = await (worker.PeekOutput(0) as Tensor<float>).ReadbackAndCloneAsync();
                using var scores = await (worker.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();

                using var objCoords = await (worker.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
                using var objScores = await (worker.PeekOutput(3) as Tensor<float>).ReadbackAndCloneAsync();
                using var objClasses = await (worker.PeekOutput(4) as Tensor<float>).ReadbackAndCloneAsync();

                var found = ToImageBoxes(coords, scores, null, out _);
                var foundObjects = ToImageBoxes(objCoords, objScores, objClasses, out var objectClassIds);

                if (active && pose.rotation != default)
                {
                    ShowObjectTracks(foundObjects, objectClassIds, pose);
                    // Match people between updates in room angles (yaw/pitch seen from the camera), not in image
                    // coordinates: when the head turns, everyone shifts in the image, but not in the room.
                    var corners = new List<(Vector3 lowerLeft, Vector3 upperRight)>();
                    var angular = new List<(float x, float y, float w, float h, float score)>();
                    var views = new List<Rect>();
                    foreach (var f in found)
                    {
                        var ll = RoomPoint(f.x, f.y, pose);
                        var ur = RoomPoint(f.x + f.w, f.y + f.h, pose);
                        corners.Add((ll, ur));
                        views.Add(new Rect(f.x, f.y, f.w, f.h));
                        Vector2 a = Angles(ll - pose.position), b = Angles(ur - pose.position);
                        angular.Add((Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), f.score));
                    }
                    Show(tracker.Update(angular), corners, views);
                }

                // While the head is turning, say how far it turned during the run (how stale the result is) and which ids were seen.
                var turned = Quaternion.Angle(headAtStart, boxParent.rotation);
                if (turned > 4f)
                {
                    var ids = "";
                    foreach (var t in tracker.Tracks) ids += " " + t.Id;
                    Debug.Log($"[Floret] detect: head turned {turned:F1} deg during a {(Time.realtimeSinceStartup - started) * 1000f:F0} ms run, {found.Count} person, ids{ids}");
                }

                // Log when the count changes and every few seconds, with how long one detection took.
                var ms = (Time.realtimeSinceStartup - started) * 1000f;
                if (found.Count != lastLoggedCount || Time.unscaledTime - lastLogTime > 3f)
                {
                    lastLoggedCount = found.Count;
                    lastLogTime = Time.unscaledTime;
                    var best = 0f;
                    foreach (var f in found) best = Mathf.Max(best, f.score);
                    var fps = frameTime > 0f ? frameCount / frameTime : 0f;
                    frameCount = 0;
                    frameTime = 0f;
                    Debug.Log($"[Floret] detect: {found.Count} person (best {best:F2}), {ms:F0} ms per run, {fps:F0} fps");
                }
            }
            catch (System.Exception e)
            {
                Status = "error";
                Debug.LogWarning("[Floret] person detection failed: " + e);
                worker = null;
            }
            finally { busy = false; }
        }

        static List<(float x, float y, float w, float h, float score)> ToImageBoxes(Tensor<float> coords, Tensor<float> scores, Tensor<float> classes, out List<int> classIds)
        {
            var found = new List<(float x, float y, float w, float h, float score)>();
            classIds = new List<int>();
            var scale = 1f / (1f - 2f * Pad);
            for (var n = 0; n < coords.shape[0] && n < 16; n++)
            {
                // Model space: pixels in the 640 square, y down. Image space: 0..1, y up, bars removed.
                float cx = coords[n, 0], cy = coords[n, 1], w = coords[n, 2], h = coords[n, 3];
                var x0 = Mathf.Clamp01((cx - w / 2) / Size);
                var x1 = Mathf.Clamp01((cx + w / 2) / Size);
                var yTop = Mathf.Clamp01((1f - (cy - h / 2) / Size - Pad) * scale);
                var yBottom = Mathf.Clamp01((1f - (cy + h / 2) / Size - Pad) * scale);
                found.Add((x0, yBottom, x1 - x0, yTop - yBottom, scores[n]));
                classIds.Add(classes != null ? Mathf.RoundToInt(classes[n]) : 0);
            }
            return found;
        }

        // New object detections: matched between updates in room angles like people, positions kept in room space.
        void ShowObjectTracks(List<(float x, float y, float w, float h, float score)> found, List<int> classIds, Pose pose)
        {
            var corners = new List<(Vector3 lowerLeft, Vector3 upperRight)>();
            var angular = new List<(float x, float y, float w, float h, float score)>();
            foreach (var f in found)
            {
                var ll = RoomPoint(f.x, f.y, pose);
                var ur = RoomPoint(f.x + f.w, f.y + f.h, pose);
                corners.Add((ll, ur));
                Vector2 a = Angles(ll - pose.position), b = Angles(ur - pose.position);
                angular.Add((Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), f.score));
            }
            var tracks = objectTracker.Update(angular);
            for (var i = 0; i < tracks.Count; i++)
            {
                var t = tracks[i];
                var ll = corners[i].lowerLeft;
                var ur = corners[i].upperRight;
                if (!objects.TryGetValue(t.Id, out var o))
                {
                    o = new ObjectTarget { Id = t.Id, ShownLL = ll, ShownUR = ur };
                    objects[t.Id] = o;
                }
                if (o.LastUpdate > 0f)
                {
                    var dt = Mathf.Max(0.05f, Time.unscaledTime - o.LastUpdate);
                    o.VelLL = Vector3.Lerp(o.VelLL, ClampSpeed((ll - o.TargetLL) / dt), 0.6f);
                    o.VelUR = Vector3.Lerp(o.VelUR, ClampSpeed((ur - o.TargetUR) / dt), 0.6f);
                }
                o.LastUpdate = Time.unscaledTime;
                o.TargetLL = ll;
                o.TargetUR = ur;
                o.View = new Rect(found[i].x, found[i].y, found[i].w, found[i].h);
                o.ClassId = classIds[i];
                o.LastSeen = Time.unscaledTime;
            }
        }

        // Every frame: slide objects towards their targets, find the one the view centre is on, and draw its highlight.
        void UpdateObjects(float follow, float predict, float d, Texture texture)
        {
            expiredObjects.Clear();
            gazeCandidates.Clear();
            foreach (var kv in objects)
            {
                var o = kv.Value;
                if (Time.unscaledTime - o.LastSeen > holdSeconds) { expiredObjects.Add(kv.Key); continue; }
                var lead = Mathf.Min(Time.unscaledTime - o.LastUpdate, 0.5f) + predict;
                o.ShownLL = Vector3.Lerp(o.ShownLL, o.TargetLL + o.VelLL * lead, follow);
                o.ShownUR = Vector3.Lerp(o.ShownUR, o.TargetUR + o.VelUR * lead, follow);
                if (!ShowBoxes) continue;
                if (HeadBox(o, d, out var ll, out var ur) && ll.x <= 0f && ur.x >= 0f && ll.y <= 0f && ur.y >= 0f)
                    gazeCandidates.Add((o.Id, (ur.x - ll.x) * (ur.y - ll.y)));
            }
            foreach (var id in expiredObjects) objects.Remove(id);

            gaze.Update(Time.unscaledDeltaTime, gazeCandidates);
            var sll = Vector3.zero;
            var sur = Vector3.zero;
            ObjectTarget shown = null;
            var show = ShowBoxes && texture != null && gaze.Shown != 0 && objects.TryGetValue(gaze.Shown, out shown)
                && HeadBox(shown, d, out sll, out sur);
            if (!show)
            {
                highlight?.Hide();
                TerminatorHud.ObjectScanned = false;
                return;
            }
            if (highlight == null && outlineMaterial != null) highlight = new ObjectHighlight(boxParent, outlineMaterial);
            if (highlight == null) return;
            var obj = shown;
            highlight.Set(sll, sur, obj.Id, obj.ClassId, texture, obj.View, gaze.ScanTime, gaze.Alpha);
            TerminatorHud.ObjectScanned = true;
        }

        // The object's shown box in head space, projected onto the plane where the feed is drawn.
        bool HeadBox(ObjectTarget o, float d, out Vector3 ll, out Vector3 ur)
        {
            ll = boxParent.InverseTransformPoint(o.ShownLL);
            ur = boxParent.InverseTransformPoint(o.ShownUR);
            if (ll.z < 0.1f || ur.z < 0.1f) return false;
            ll *= d / ll.z;
            ur *= d / ur.z;
            var minX = Mathf.Min(ll.x, ur.x); var maxX = Mathf.Max(ll.x, ur.x);
            var minY = Mathf.Min(ll.y, ur.y); var maxY = Mathf.Max(ll.y, ur.y);
            ll = new Vector3(minX, minY, ll.z);
            ur = new Vector3(maxX, maxY, ur.z);
            return true;
        }

        Vector3 RoomPoint(float vx, float vy, Pose pose)
        {
            var ray = camera_.ViewportPointToRay(new Vector2(vx, vy), pose);
            // Same distance as the camera feed is drawn at, so a box sits exactly on the pixels it was found in.
            return ray.origin + ray.direction.normalized * display.Distance;
        }

        // New detection results: set each person's target position in the room.
        // The camera pose is the one from when the frame was taken, so the box lands on the person even
        // though the head has moved since.
        static Vector2 Angles(Vector3 direction)
        {
            var horizontal = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
            return new Vector2(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg,
                Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg);
        }

        void Show(IReadOnlyList<TrackedBox> tracks, List<(Vector3 lowerLeft, Vector3 upperRight)> corners, List<Rect> views)
        {
            if (tracks.Count > 0) lastSeen = Time.unscaledTime;
            Status = tracks.Count + " person";
            for (var i = 0; i < tracks.Count; i++)
            {
                var t = tracks[i];
                var ll = corners[i].lowerLeft;
                var ur = corners[i].upperRight;
                if (!targets.TryGetValue(t.Id, out var target))
                {
                    var box = freeBoxes.Count > 0 ? freeBoxes[freeBoxes.Count - 1] : new TargetBox(boxParent, boxMaterial, zoomMaterial);
                    if (freeBoxes.Count > 0) freeBoxes.RemoveAt(freeBoxes.Count - 1);
                    target = new Target { Box = box, Id = t.Id, Born = Time.unscaledTime, ShownLL = ll, ShownUR = ur };
                    targets[t.Id] = target;
                }
                // Velocity from the last two detections, so the box can be pushed ahead by the detection delay.
                if (target.LastUpdate > 0f)
                {
                    var dt = Mathf.Max(0.05f, Time.unscaledTime - target.LastUpdate);
                    target.VelLL = Vector3.Lerp(target.VelLL, ClampSpeed((ll - target.TargetLL) / dt), 0.6f);
                    target.VelUR = Vector3.Lerp(target.VelUR, ClampSpeed((ur - target.TargetUR) / dt), 0.6f);
                }
                target.LastUpdate = Time.unscaledTime;
                target.TargetLL = ll;
                target.TargetUR = ur;
                target.Score = t.Score;
                target.View = views[i];   // image viewport coordinates (the tracker itself works in room angles)
                target.LastSeen = Time.unscaledTime;
            }
        }

        // Every frame: slide each box towards its target, convert from room space to what the head sees now
        // (so turning the head does not drag the box), and play a short lock-on zoom when a box first appears.
        void UpdateBoxes()
        {
            var follow = 1f - Mathf.Exp(-LiveTuning.Get("follow", followSpeed) * Time.unscaledDeltaTime);
            var predict = LiveTuning.Get("predict", predictSeconds);
            var d = display.Distance;
            var texture = camera_ != null ? camera_.GetTexture() : null;
            expired.Clear();
            foreach (var kv in targets)
            {
                var t = kv.Value;
                if (Time.unscaledTime - t.LastSeen > holdSeconds) { expired.Add(kv.Key); continue; }

                // Aim a little ahead of the last detection: the time since it, plus the delay the detection itself took.
                var lead = Mathf.Min(Time.unscaledTime - t.LastUpdate, 0.5f) + predict;
                t.ShownLL = Vector3.Lerp(t.ShownLL, t.TargetLL + t.VelLL * lead, follow);
                t.ShownUR = Vector3.Lerp(t.ShownUR, t.TargetUR + t.VelUR * lead, follow);
                if (!ShowBoxes) { t.Box.Hide(); continue; }

                var ll = boxParent.InverseTransformPoint(t.ShownLL);
                var ur = boxParent.InverseTransformPoint(t.ShownUR);
                if (ll.z < 0.1f || ur.z < 0.1f) { t.Box.Hide(); continue; }
                // Project onto the plane where the camera feed is drawn.
                ll *= d / ll.z;
                ur *= d / ur.z;

                // Lock-on: starts 60% larger and closes onto the person in about a fifth of a second.
                var grow = 1f + 0.6f * Mathf.Exp(-(Time.unscaledTime - t.Born) * 14f);
                var centre = (ll + ur) * 0.5f;
                ll = centre + (ll - centre) * grow;
                ur = centre + (ur - centre) * grow;
                t.Box.Set(ll, ur, t.Id, t.Score, texture, t.View);
            }
            foreach (var id in expired)
            {
                targets[id].Box.Hide();
                freeBoxes.Add(targets[id].Box);
                targets.Remove(id);
            }
            TerminatorHud.TargetsVisible = targets.Count > 0;
            UpdateObjects(follow, predict, d, texture);
        }

        // A detection that jumps (a new person taking over an id, a bad box) must not fling the prediction around.
        static Vector3 ClampSpeed(Vector3 velocity)
        {
            const float MaxSpeed = 3f;      // metres per second
            return Vector3.ClampMagnitude(velocity, MaxSpeed);
        }

        void HideAll()
        {
            foreach (var t in targets.Values)
            {
                t.Box.Hide();
                freeBoxes.Add(t.Box);
            }
            targets.Clear();
            objects.Clear();
            highlight?.Hide();
            TerminatorHud.TargetsVisible = false;
            TerminatorHud.ObjectScanned = false;
        }

        void OnDestroy()
        {
            worker?.Dispose();
            highlight?.Destroy();
            if (input != null) input.Release();
        }
    }

    /// <summary>
    /// One person's target presentation, as in the reference clip: a cream frame with corner marks, a "TARGET 001 /
    /// PERSON 87%" label, a zoom box with a magnified crop of the head area, and a body-measurement table.
    /// </summary>
    class TargetBox
    {
        readonly GameObject root;
        readonly Transform[] bars = new Transform[8];
        readonly ShadowText title, detail, criteria;
        readonly Transform zoomBorder, zoomQuad;
        readonly Material zoomMaterial;
        int criteriaId = -1;

        public TargetBox(Transform parent, Material cream, Material zoomTemplate)
        {
            root = new GameObject("TargetBox");
            root.transform.SetParent(parent, false);
            for (var i = 0; i < bars.Length; i++) bars[i] = MakeQuad("Bar", cream);
            zoomBorder = MakeQuad("ZoomBorder", cream);
            zoomMaterial = zoomTemplate != null ? new Material(zoomTemplate) : null;
            zoomQuad = MakeQuad("ZoomQuad", zoomMaterial != null ? zoomMaterial : cream);
            title = new ShadowText(root.transform, "Title", 0.0060f, TextAnchor.LowerLeft);
            detail = new ShadowText(root.transform, "Detail", 0.0042f, TextAnchor.LowerLeft);
            criteria = new ShadowText(root.transform, "Criteria", 0.0031f, TextAnchor.UpperLeft);
        }

        Transform MakeQuad(string name, Material material)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(root.transform, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        public void Hide() => root.SetActive(false);

        /// <summary>
        /// Corners are in head space on the same plane; the box is drawn axis-aligned in that plane.
        /// `texture` is the live camera image and `view` the person's box in image viewport coordinates (0..1, y up);
        /// together they give the zoom box its crop. Without a texture the zoom box stays hidden.
        /// </summary>
        public void Set(Vector3 lowerLeft, Vector3 upperRight, int id, float score, Texture texture, Rect view)
        {
            root.SetActive(true);
            var z = (lowerLeft.z + upperRight.z) * 0.5f;
            float x0 = lowerLeft.x, y0 = lowerLeft.y, x1 = upperRight.x, y1 = upperRight.y;
            var w = x1 - x0;
            var h = y1 - y0;
            const float t = 0.0035f;                  // thin frame
            var c = Mathf.Min(w, h) * 0.22f;          // corner mark length

            // 0-3: thin frame sides. 4-7: heavier corner marks at the top-left and bottom-right.
            Place(bars[0], (x0 + x1) / 2, y1, z, w, t);
            Place(bars[1], (x0 + x1) / 2, y0, z, w, t);
            Place(bars[2], x0, (y0 + y1) / 2, z, t, h);
            Place(bars[3], x1, (y0 + y1) / 2, z, t, h);
            Place(bars[4], x0 + c / 2, y1, z, c, t * 3);
            Place(bars[5], x0, y1 - c / 2, z, t * 3, c);
            Place(bars[6], x1 - c / 2, y0, z, c, t * 3);
            Place(bars[7], x1, y0 + c / 2, z, t * 3, c);

            title.Set("TARGET " + id.ToString("000"), new Vector3(x0, y1 + 0.040f, z));
            detail.Set("PERSON  " + Mathf.RoundToInt(score * 100f) + "%", new Vector3(x0, y1 + 0.010f, z));

            // Measurement table to the right of the box; values are fixed per person id.
            if (criteriaId != id)
            {
                criteriaId = id;
                criteria.SetText("CRITERIA:\n" + string.Join("\n", TerminatorHudModel.Criteria(id)));
            }
            criteria.SetPosition(new Vector3(x1 + 0.015f, y1, z));

            // Zoom box over the head area (top of the box), magnified about 1.9x.
            var zoom = texture != null && zoomMaterial != null && view.width > 0f && view.height > 0f && h > 0.05f;
            zoomBorder.gameObject.SetActive(zoom);
            zoomQuad.gameObject.SetActive(zoom);
            if (!zoom) return;

            // The zoom box is about 0.64 of the person's width (never wider than 0.32 m, so a person standing close
            // does not get a window the size of the view) and shows the head area magnified 1.6x.
            const float mag = 1.6f, aspect = 0.55f, maxWidth = 0.32f;
            var zw = Mathf.Min(w * 0.64f, maxWidth);
            var zh = zw * aspect;
            var cx = (x0 + x1) / 2;
            var cy = y1 - Mathf.Min(h * 0.12f, 0.10f);
            Place(zoomBorder, cx, cy, z - 0.001f, zw + 0.008f, zh + 0.008f);
            Place(zoomQuad, cx, cy, z - 0.002f, zw, zh);

            // Crop size in image viewport units: the metres it should cover (zoom box / mag) per metre-per-viewport-unit.
            var cvw = (zw / mag) * view.width / w;
            var cvh = (zh / mag) * view.height / h;
            var vx = Mathf.Clamp(view.x + view.width / 2 - cvw / 2, 0f, 1f - cvw);
            var headFraction = (y1 - cy) / h;            // where the zoom box centre sits below the top of the person box
            var vy = Mathf.Clamp(view.y + view.height * (1f - headFraction) - cvh / 2, 0f, 1f - cvh);
            zoomMaterial.SetTexture("_MainTex", texture);
            zoomMaterial.SetVector("_Rect", new Vector4(vx, vy, cvw, cvh));
        }

        static void Place(Transform bar, float x, float y, float z, float w, float h)
        {
            bar.localPosition = new Vector3(x, y, z);
            bar.localScale = new Vector3(w, h, 1f);
        }
    }

    /// <summary>Off-white bold text with a thin dark copy behind it, so it stays readable over bright scenes.</summary>
    class ShadowText
    {
        readonly TextMesh main, shadow;

        public ShadowText(Transform parent, string name, float size, TextAnchor anchor)
        {
            main = Make(parent, name, size, anchor, TerminatorHud.TextColor);
            shadow = Make(parent, name + "Shadow", size, anchor, new Color(0f, 0f, 0f, 0.85f));
        }

        static TextMesh Make(Transform parent, string name, float size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = anchor;
            tm.lineSpacing = 0.95f;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        public void Set(string text, Vector3 position)
        {
            SetText(text);
            SetPosition(position);
        }

        public void SetText(string text)
        {
            if (main.text == text) return;
            main.text = text;
            shadow.text = text;
        }

        public void SetPosition(Vector3 position)
        {
            main.transform.localPosition = position;
            shadow.transform.localPosition = position + new Vector3(0.0014f, -0.0014f, 0.002f);
        }
    }
}
