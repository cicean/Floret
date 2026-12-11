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
        [Tooltip("YOLO11n-pose at the same input size; runs only while a near living thing is being scanned, to place the body grids.")]
        [SerializeField] ModelAsset poseModel;
        [Tooltip("FastSAM-s at 416: finds big things of any kind (a dishwasher, a box, a plate) that the COCO model has no name for. Runs every few seconds.")]
        [SerializeField] ModelAsset fastModel;
        [SerializeField] Material letterboxMaterial;
        [SerializeField] Material boxMaterial;
        [Tooltip("Template for the zoom box inside each target (shader Floret/ZoomCrop).")]
        [SerializeField] Material zoomMaterial;
        [Tooltip("Template for the white object outline (shader Floret/ObjectOutline).")]
        [SerializeField] Material outlineMaterial;
        [SerializeField, Range(0f, 1f)] float objectScoreThreshold = 0.08f;   // low: unknown things land on the nearest COCO class, so more of the scene gets scanned
        [SerializeField] PassthroughCameraAccess camera_;
        [SerializeField] CameraFrameDisplay display;
        [SerializeField] Transform boxParent;
        [Tooltip("Model runs this many times per second, not every frame.")]
        [SerializeField] float detectionsPerSecond = 10f;
        [SerializeField, Range(0f, 1f)] float scoreThreshold = 0.25f;   // a far, dark person scores 0.25-0.4: a lower bar so they still get the body scan and the head zoom
        [SerializeField, Range(0f, 1f)] float iouThreshold = 0.5f;
        [Tooltip("A box stays this long after its person was last seen, so it does not flicker.")]
        [SerializeField] float holdSeconds = 0.5f;
        const float MinScanAreaCentral = 0.006f;   // the smallest thing worth a scan
        const float AimDwellSeconds = 0.5f;        // the red dot has to rest on an object this long before it is scanned
        int aimId; float aimTime;
        const float MinScanArea = 0.035f;       // of the view: an object has to be at least this big to be scanned (about 19 % of the width and height)
        const float ObjectHoldSeconds = 1.5f;   // objects flicker in and out (low scores in the dim view); keep them a while so they stay in the scan queue
        [Tooltip("How fast a box slides to its newest position (higher = snappier).")]
        [SerializeField] float followSpeed = 14f;
        [Tooltip("Seconds the box is pushed ahead along the person's measured velocity, to make up for the detection delay.")]
        [SerializeField] float predictSeconds = 0.18f;
        [Tooltip("Model layers run per frame. Spreads the work over several frames so the frame rate holds.")]
        [SerializeField] int layersPerFrame = 40;

        const int Size = 416;       // model input: YOLO11n-seg exported for 416 (320 missed too much in the dim red view)
        const int MaskSize = Size / 4;    // mask prototype resolution: the model input divided by 4
        const float Pad = 0.125f; // 4:3 image centred in a square: (1 - 3/4) / 2

        Worker worker, poseWorker, fastWorker;
        readonly DetectionTracker fastTracker = new DetectionTracker(0.2f, 6);
        float nextFast;
        const int FastIdOffset = 500000, FastClass = 1000;
        RenderTexture input;
        LivingView living;
        bool poseWanted;                 // set while a near living thing is being scanned: the pose model runs after the main one
        int scanCurrentSeen;             // scan-queue id whose presentation mode is cached below
        LivingMode scanMode;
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
            public int Id, ClassId;
            public Texture2D Mask;                       // silhouette (80x80 / 104x104, y up), from the segmentation model
            public byte[] MaskData;
            public readonly ContourFilter Contour = new ContourFilter();
            public readonly LivingState State = new LivingState();
            public List<BodyPart> Parts;                 // from the pose model, once it has answered
            public bool HasFace;                         // nose and eyes found by the pose model
            public Vector3 Face;                         // box-relative nose position (x, y) and face width (z)
        }
        const bool DrawPersonFrames = false;             // the film has no frame, label or table round a person: only the body scan and the head analysis
        const int LivingKey = 1000000;                   // scan-queue ids of living things: LivingKey + track id (objects use their own id)
        // Non-person objects: tracked the same way, scanned one after another (ScanQueue).
        readonly DetectionTracker objectTracker = new DetectionTracker(0.2f, 8);
        readonly Dictionary<int, ObjectTarget> objects = new Dictionary<int, ObjectTarget>();
        readonly ScanQueue scan = new ScanQueue();
        readonly List<(int id, float x, float y, float seconds)> scanCandidates = new List<(int, float, float, float)>();
        ObjectHighlight highlight;
        readonly List<int> expiredObjects = new List<int>();

        class ObjectTarget
        {
            public Vector3 TargetLL, TargetUR, ShownLL, ShownUR;
            public Vector3 VelLL, VelUR;
            public float LastUpdate, LastSeen;
            public Rect View;
            public int Id, ClassId;
            public Texture2D Mask;       // silhouette of this object (80x80, y up), from the segmentation model
            public byte[] MaskData;
            public readonly ContourFilter Contour = new ContourFilter();
            public float RefinedAt = -100f;    // when a run on a zoomed crop last gave this object its outline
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
                if (Time.unscaledTime - o.LastSeen <= ObjectHoldSeconds)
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
            var outputs = Functional.Forward(source, inputs);
            var output = outputs[0];                                        // (1, 116, 2100): 4 box values, 80 class scores, 32 mask coefficients
            var proto = outputs[1];                                         // (1, 32, 80, 80): mask prototypes (segmentation model)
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
            // Silhouettes: each kept object's mask = sigmoid(coefficients . prototypes), 80x80 over the model input.
            var coefs = output[0, 84..116, ..].Transpose(0, 1);                                  // (2100, 32)
            var objCoefs = Functional.IndexSelect(coefs, 0, keepObjects);                        // (N, 32)
            var protoFlat = Functional.Reshape(proto, new[] { 32, MaskSize * MaskSize });       // (32, 6400)
            var objMasks = Functional.Sigmoid(Functional.MatMul(objCoefs, protoFlat));          // (N, 6400)
            // The same for people and animals: which of them it is (for the label) and the silhouette (for the body scan).
            var livingFilter = new float[80];
            foreach (var c in new[] { 0, 15, 16, 17, 18, 19, 21 }) livingFilter[c] = 1f;
            var livingScores = output[0, 4..84, ..] * Functional.Constant(new Tensor<float>(new TensorShape(80, 1), livingFilter));
            var livingClass = Functional.ArgMax(livingScores, 0, false).Float();                // (2100)
            var keptClasses = Functional.IndexSelect(livingClass, 0, keep);
            var keptMasks = Functional.Sigmoid(Functional.MatMul(Functional.IndexSelect(coefs, 0, keep), protoFlat));   // (N, 6400)
            worker = new Worker(graph.Compile(keptCoords, keptScores, objCoords, objScores, objClasses, objMasks, keptClasses, keptMasks), BackendType.GPUCompute);
            input = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32);

            if (poseModel != null)
            {
                // Pose: 17 keypoints per person, to lay the wire grids on the real arms and legs.
                var poseSource = ModelLoader.Load(poseModel);
                var poseGraph = new FunctionalGraph();
                var poseInputs = poseGraph.AddInputs(poseSource);
                var po = Functional.Forward(poseSource, poseInputs)[0];                          // (1, 56, 3549): box, score, 17 x (x, y, confidence)
                var pCoords = po[0, 0..4, ..].Transpose(0, 1);
                var pScores = po[0, 4, ..];
                var pKeypoints = po[0, 5..56, ..].Transpose(0, 1);                               // (3549, 51)
                var pCorners = Functional.MatMul(pCoords, Functional.Constant(cornerMatrix));
                var pKeep = Functional.NMS(pCorners, pScores, 0.5f, 0.35f);
                poseWorker = new Worker(poseGraph.Compile(Functional.IndexSelect(pCoords, 0, pKeep), Functional.IndexSelect(pScores, 0, pKeep),
                    Functional.IndexSelect(pKeypoints, 0, pKeep)), BackendType.GPUCompute);
            }
            if (fastModel != null)
            {
                var fSource = ModelLoader.Load(fastModel);
                var fGraph = new FunctionalGraph();
                var fOut = Functional.Forward(fSource, fGraph.AddInputs(fSource));                // (1, 37, 3549): box, one score, 32 mask coefficients; (1, 32, 104, 104)
                var fo = fOut[0];
                var fCoords = fo[0, 0..4, ..].Transpose(0, 1);
                var fScores = fo[0, 4, ..];
                var fCorners = Functional.MatMul(fCoords, Functional.Constant(cornerMatrix));
                var fKeep = Functional.NMS(fCorners, fScores, 0.6f, 0.3f);
                var fCoefs = Functional.IndexSelect(fo[0, 5..37, ..].Transpose(0, 1), 0, fKeep);
                var fProto = Functional.Reshape(fOut[1], new[] { 32, MaskSize * MaskSize });
                fastWorker = new Worker(fGraph.Compile(Functional.IndexSelect(fCoords, 0, fKeep), Functional.IndexSelect(fScores, 0, fKeep),
                    Functional.Sigmoid(Functional.MatMul(fCoefs, fProto))), BackendType.GPUCompute);
            }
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
            Run(texture, PickRefine());
        }

        // An object outline from the 104 x 104 mask is a few pixels coarse. Before an object is scanned (the queue goes centre-outward, and the
        // one being scanned comes first) the model is run once more on a zoomed crop of just that object, which gives its mask several times
        // the detail. Returns the object's id, or 0 when no refining run is due.
        int PickRefine()
        {
            if (Time.unscaledTime < nextRefine) return 0;
            if (scan.Current != 0 && scan.Current < LivingKey && objects.TryGetValue(scan.Current, out var cur) && Time.unscaledTime - cur.RefinedAt > 2.5f && Time.unscaledTime - cur.LastSeen < 1.5f)
                return cur.Id;
            if (targets.Count > 0) return 0;                       // people first: no spare runs while one is being followed
            var best = 0; var bestD = float.MaxValue;
            foreach (var kv in objects)
            {
                var o = kv.Value;
                if (Time.unscaledTime - o.RefinedAt < 6f || Time.unscaledTime - o.LastSeen > 1.0f || o.View.width < 0.06f || o.View.height < 0.06f) continue;
                var dx = o.View.center.x - 0.5f; var dy = o.View.center.y - 0.5f;
                var d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = kv.Key; }
            }
            return best;
        }
        float nextRefine;


        async void Run(Texture texture, int refineId = 0)
        {
            busy = true;
            var started = Time.realtimeSinceStartup;
            var headAtStart = boxParent.rotation;
            try
            {
                var pose = camera_.GetCameraPose();
                var cropView = new Rect(0f, 0f, 1f, 1f);
                ObjectTarget refineObject = null;
                if (refineId != 0 && objects.TryGetValue(refineId, out refineObject))
                {
                    var rv = refineObject.View;
                    var side = Mathf.Clamp(Mathf.Max(rv.width, rv.height * 0.75f) * 1.35f + 0.04f, 0.2f, 0.75f);
                    var cw = side; var ch = Mathf.Min(1f, side * 4f / 3f);
                    cropView = new Rect(Mathf.Clamp(rv.center.x - cw / 2f, 0f, 1f - cw), Mathf.Clamp(rv.center.y - ch / 2f, 0f, 1f - ch), cw, ch);
                }
                var refining = refineObject != null;
                letterboxMaterial.SetFloat("_Pad", refining ? 0f : Pad);
                letterboxMaterial.SetVector("_Crop", new Vector4(cropView.x, cropView.y, cropView.width, cropView.height));
                Graphics.Blit(texture, input, letterboxMaterial);

                using var tensor = new Tensor<float>(new TensorShape(1, 3, Size, Size));
                TextureConverter.ToTensor(input, tensor, default);
                // Brightness of this very frame, for snapping the outlines to the real edges.
                using (var rgb = await tensor.ReadbackAndCloneAsync())
                {
                    var data = rgb.DownloadToArray();
                    if (frameLuminance == null) frameLuminance = new float[Size * Size];
                    var plane = Size * Size;
                    for (var k = 0; k < plane; k++) frameLuminance[k] = (data[k] + data[plane + k] + data[2 * plane + k]) * (1f / 3f);
                }
                if (refining && refineObject.ClassId >= FastClass && fastWorker != null)
                {
                    // A thing the COCO model has no name for: zoom in with the class-agnostic model itself.
                    var fsteps = fastWorker.ScheduleIterable(tensor);
                    var fl = 0;
                    while (fsteps.MoveNext())
                        if (++fl % Mathf.Max(1, (int)LiveTuning.Get("detectLayers", layersPerFrame)) == 0) await Awaitable.NextFrameAsync();
                    using var rc = await (fastWorker.PeekOutput(0) as Tensor<float>).ReadbackAndCloneAsync();
                    using var rs = await (fastWorker.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();
                    using var rm = await (fastWorker.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
                    var rb = ToImageBoxes(rc, rs, null, out var rcls, 0f);
                    RefineObject(refineObject, cropView, rb, rcls, rm);
                    nextRefine = Time.unscaledTime + 0.8f;
                    return;
                }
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
                using var objMasks = await (worker.PeekOutput(5) as Tensor<float>).ReadbackAndCloneAsync();
                using var livingClasses = await (worker.PeekOutput(6) as Tensor<float>).ReadbackAndCloneAsync();
                using var livingMasks = await (worker.PeekOutput(7) as Tensor<float>).ReadbackAndCloneAsync();

                var found = ToImageBoxes(coords, scores, livingClasses, out var livingClassIds, refining ? 0f : Pad);
                var foundObjects = ToImageBoxes(objCoords, objScores, objClasses, out var objectClassIds, refining ? 0f : Pad);

                if (refining)
                {
                    RefineObject(refineObject, cropView, foundObjects, objectClassIds, objMasks);
                    nextRefine = Time.unscaledTime + 0.8f;
                    return;
                }

                if (active && pose.rotation != default)
                {
                    ShowObjectTracks(foundObjects, objectClassIds, pose, objMasks);
                    if (fastWorker != null && Time.unscaledTime >= nextFast && targets.Count == 0)
                        await RunFast(tensor, pose, found, foundObjects);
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
                    Show(tracker.Update(angular), corners, views, livingClassIds, livingMasks);
                }

                // Near living thing being scanned: find its joints (the pose model runs on the same input, only now and then).
                if (poseWorker != null && poseWanted && active)
                {
                    var poseSteps = poseWorker.ScheduleIterable(tensor);
                    var poseLayer = 0;
                    while (poseSteps.MoveNext())
                        if (++poseLayer % Mathf.Max(1, (int)LiveTuning.Get("detectLayers", layersPerFrame)) == 0) await Awaitable.NextFrameAsync();
                    using var poseCoords = await (poseWorker.PeekOutput(0) as Tensor<float>).ReadbackAndCloneAsync();
                    using var poseScores = await (poseWorker.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();
                    using var poseKeypoints = await (poseWorker.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
                    ApplyPose(poseCoords, poseScores, poseKeypoints);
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
                    var objectList = "";
                    for (var k = 0; k < foundObjects.Count && k < 10; k++)
                        objectList += " " + ObjectScan.Name(objectClassIds[k]) + ":" + foundObjects[k].score.ToString("F2") + "@" + (foundObjects[k].x + foundObjects[k].w / 2).ToString("F2") + "," + (foundObjects[k].y + foundObjects[k].h / 2).ToString("F2");
                    var livingList = "";
                    foreach (var kv in targets) livingList += " #" + kv.Key + ":" + kv.Value.State.Mode + "/h" + kv.Value.View.height.ToString("F2") + (kv.Value.State.Near ? "/near" : "") + (kv.Value.State.Moving ? "/moving" : "") + (kv.Value.State.Confirmed ? "/ok" : "/new") + (kv.Value.State.HeadDetail ? "" : "/nohead");
                    Debug.Log($"[Floret] detect: {found.Count} person (best {best:F2}) living [{livingList} ] scan={scan.Current} mode={scanMode}, {foundObjects.Count} objects [{objectList} ], contours ok={traceSuccesses} failed={traceFailures}, {ms:F0} ms per run, {fps:F0} fps");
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

        static List<(float x, float y, float w, float h, float score)> ToImageBoxes(Tensor<float> coords, Tensor<float> scores, Tensor<float> classes, out List<int> classIds, float pad = Pad)
        {
            var found = new List<(float x, float y, float w, float h, float score)>();
            classIds = new List<int>();
            var scale = 1f / (1f - 2f * pad);
            for (var n = 0; n < coords.shape[0] && n < 16; n++)
            {
                // Model space: pixels in the 640 square, y down. Image space: 0..1, y up, bars removed.
                float cx = coords[n, 0], cy = coords[n, 1], w = coords[n, 2], h = coords[n, 3];
                var x0 = Mathf.Clamp01((cx - w / 2) / Size);
                var x1 = Mathf.Clamp01((cx + w / 2) / Size);
                var yTop = Mathf.Clamp01((1f - (cy - h / 2) / Size - pad) * scale);
                var yBottom = Mathf.Clamp01((1f - (cy + h / 2) / Size - pad) * scale);
                found.Add((x0, yBottom, x1 - x0, yTop - yBottom, scores[n]));
                classIds.Add(classes != null ? Mathf.RoundToInt(classes[n]) : 0);
            }
            return found;
        }

        // New object detections: matched between updates in room angles like people, positions kept in room space.
        void ShowObjectTracks(List<(float x, float y, float w, float h, float score)> found, List<int> classIds, Pose pose, Tensor<float> masks, DetectionTracker tracker_ = null, int idOffset = 0, float[] maskArray = null)
        {
            var fast = idOffset != 0;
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
            var tracks = (tracker_ ?? objectTracker).Update(angular);
            var maskData = maskArray ?? (masks != null ? masks.DownloadToArray() : null);
            for (var i = 0; i < tracks.Count; i++)
            {
                var t = tracks[i];
                var ll = corners[i].lowerLeft;
                var ur = corners[i].upperRight;
                var oid = t.Id + idOffset;
                if (!objects.TryGetValue(oid, out var o))
                {
                    o = new ObjectTarget { Id = oid, ShownLL = ll, ShownUR = ur };
                    objects[oid] = o;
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
                UpdateMask(ref o.Mask, ref o.MaskData, maskData, i);
                if (Time.unscaledTime - o.RefinedAt > (fast ? 10f : 6f) || !o.Contour.Has) TraceContour(o.Contour, maskData, i, o.View);
                o.LastSeen = Time.unscaledTime + (fast ? 4f : 0f);               // the class-agnostic pass only runs every few seconds: keep what it found
            }
        }

        // Furniture-sized or room-shaped: not worth a scan. A box, a plate or a pot is compact and sits inside the view.
        static bool IsEnvironment(ObjectTarget o)
        {
            if (o.ClassId == 57 || o.ClassId == 59 || o.ClassId == 60) return true;      // couch, bed, dining table
            var v = o.View;
            var area = v.width * v.height;
            if (area > 0.4f) return true;
            var aspect = Mathf.Max(v.width / Mathf.Max(0.001f, v.height), v.height / Mathf.Max(0.001f, v.width));
            if (aspect > 4f) return true;                                                // a counter edge, a shelf, a door frame
            if (o.ClassId >= FastClass && (v.width > 0.6f || v.height > 0.7f || v.y < 0.04f || v.yMax > 0.96f || aspect > 3f)) return true;   // class-agnostic finds: only compact ones
            return false;
        }

        // The class-agnostic pass: big things the COCO model has no name for. Only the ones that do not overlap something already found.
        async Awaitable RunFast(Tensor<float> tensor, Pose pose, List<(float x, float y, float w, float h, float score)> people, List<(float x, float y, float w, float h, float score)> known)
        {
            var t0 = Time.realtimeSinceStartup;
            var steps = fastWorker.ScheduleIterable(tensor);
            var layer = 0;
            while (steps.MoveNext())
                if (++layer % Mathf.Max(1, (int)LiveTuning.Get("detectLayers", layersPerFrame)) == 0) await Awaitable.NextFrameAsync();
            using var fc = await (fastWorker.PeekOutput(0) as Tensor<float>).ReadbackAndCloneAsync();
            using var fs = await (fastWorker.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();
            using var fm = await (fastWorker.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
            var boxes = ToImageBoxes(fc, fs, null, out _);
            var all = fm.DownloadToArray();
            var keepBoxes = new List<(float x, float y, float w, float h, float score)>();
            var keepClasses = new List<int>();
            var keepMasks = new List<float>();
            var order = new List<int>();
            for (var i = 0; i < boxes.Count; i++) order.Add(i);
            order.Sort((a, b) => (boxes[b].w * boxes[b].h * boxes[b].score).CompareTo(boxes[a].w * boxes[a].h * boxes[a].score));
            foreach (var i in order)
            {
                var b = boxes[i];
                var area = b.w * b.h;
                if (area < 0.05f || area > 0.8f || b.w > 0.95f && b.h > 0.95f) continue;       // only big ones, and not the whole view
                var covered = false;
                foreach (var k in known) if (Iou(b, k) > 0.35f) { covered = true; break; }
                if (!covered) foreach (var k in people) if (Iou(b, k) > 0.35f) { covered = true; break; }
                if (covered) continue;
                var dup = false;
                foreach (var k in keepBoxes) if (Iou(b, k) > 0.5f) { dup = true; break; }
                if (dup) continue;
                if ((i + 1) * MaskSize * MaskSize > all.Length) continue;
                keepBoxes.Add(b); keepClasses.Add(FastClass);
                for (var m = 0; m < MaskSize * MaskSize; m++) keepMasks.Add(all[i * MaskSize * MaskSize + m]);
                if (keepBoxes.Count >= 4) break;
            }
            ShowObjectTracks(keepBoxes, keepClasses, pose, null, fastTracker, FastIdOffset, keepMasks.ToArray());
            nextFast = Time.unscaledTime + 3f;
            Debug.Log($"[Floret] fast pass: {boxes.Count} regions, {keepBoxes.Count} big ones kept, {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
        }

        static float Iou((float x, float y, float w, float h, float score) a, (float x, float y, float w, float h, float score) b)
        {
            var ix = Mathf.Max(0f, Mathf.Min(a.x + a.w, b.x + b.w) - Mathf.Max(a.x, b.x));
            var iy = Mathf.Max(0f, Mathf.Min(a.y + a.h, b.y + b.h) - Mathf.Max(a.y, b.y));
            var inter = ix * iy;
            return inter / Mathf.Max(1e-6f, a.w * a.h + b.w * b.h - inter);
        }

        // The zoomed run: find the same object in the crop, trace its mask, put the line back in the object's own box coordinates.
        void RefineObject(ObjectTarget o, Rect crop, List<(float x, float y, float w, float h, float score)> found, List<int> classIds, Tensor<float> masks)
        {
            var best = -1; var bestScore = 0.3f;
            for (var k = 0; k < found.Count; k++)
            {
                var f = found[k];
                var full = new Rect(crop.x + f.x * crop.width, crop.y + f.y * crop.height, f.w * crop.width, f.h * crop.height);
                var ix = Mathf.Max(0f, Mathf.Min(full.xMax, o.View.xMax) - Mathf.Max(full.x, o.View.x));
                var iy = Mathf.Max(0f, Mathf.Min(full.yMax, o.View.yMax) - Mathf.Max(full.y, o.View.y));
                var inter = ix * iy;
                var iou = inter / Mathf.Max(1e-6f, full.width * full.height + o.View.width * o.View.height - inter);
                var score = iou + (classIds[k] == o.ClassId ? 0.15f : 0f);
                if (score > bestScore) { bestScore = score; best = k; }
            }
            o.RefinedAt = Time.unscaledTime;           // also when nothing matched: do not retry at once
            if (best < 0 || masks == null) { Debug.Log("[Floret] refine: no match in the zoomed crop for " + ObjectScan.Name(o.ClassId)); return; }
            var data = masks.DownloadToArray();
            if ((best + 1) * MaskSize * MaskSize > data.Length) return;
            var mask = new float[MaskSize * MaskSize];
            System.Array.Copy(data, best * MaskSize * MaskSize, mask, 0, mask.Length);
            var b = found[best];
            var pts = ContourTracer.Trace(mask, MaskSize, b.x, b.y, b.w, b.h, 0f, 1, 1, 0.58f);   // a zoomed mask is fine enough: little blur, little rounding, a slightly tighter level
            pts = ContourTracer.Snap(pts, b.x, b.y, b.w, b.h, frameLuminance, Size, 0f, 5f);
            if (pts == null) { Debug.Log("[Floret] refine: the zoomed mask gave no contour"); return; }
            // crop-box-relative -> full view -> relative to the object's box
            var mapped = new float[pts.Length];
            for (var i = 0; i < pts.Length / 2; i++)
            {
                var vx = crop.x + (b.x + pts[i * 2] * b.w) * crop.width;
                var vy = crop.y + (b.y + pts[i * 2 + 1] * b.h) * crop.height;
                mapped[i * 2] = (vx - o.View.x) / o.View.width;
                mapped[i * 2 + 1] = (vy - o.View.y) / o.View.height;
            }
            o.Contour.Replace(ContourTracer.StartAtTopClockwise(mapped));
            Debug.Log($"[Floret] refine: {ObjectScan.Name(o.ClassId)} outline from a {crop.width:F2}x{crop.height:F2} crop (match {bestScore:F2})");
        }

        // Traces the contour of detection `row` of the mask tensor and hands it to the target's steady contour.
        static int traceSuccesses, traceFailures;
        static float[] frameLuminance;      // the model input as brightness, 416 x 416, row 0 at the top: what the outlines snap to
        static void TraceContour(ContourFilter filter, float[] data, int row, Rect view)
        {
            if (data == null || (row + 1) * MaskSize * MaskSize > data.Length || view.width <= 0f || view.height <= 0f) return;
            var mask = new float[MaskSize * MaskSize];
            System.Array.Copy(data, row * MaskSize * MaskSize, mask, 0, mask.Length);
            var pts = ContourTracer.Trace(mask, MaskSize, view.x, view.y, view.width, view.height, Pad);
            pts = ContourTracer.Snap(pts, view.x, view.y, view.width, view.height, frameLuminance, Size, Pad);   // onto the real edge of the camera image
            if (pts == null) traceFailures++; else traceSuccesses++;
            filter.OnDetection(pts);
        }

        // Which contour points lie inside the silhouette (dilated by a texel) of a nearer target: those are drawn dashed.
        bool[] HiddenPoints(ContourFilter contour, Rect view, int exceptObjectId, int exceptTargetId)
        {
            if (contour == null || !contour.Has) return null;
            var pts = contour.Shown;
            var n = pts.Length / 2;
            bool[] hidden = null;
            var dx = 1f / MaskSize;
            var dy = dx / (1f - 2f * Pad);
            void Test(Rect other, byte[] data)
            {
                if (data == null || !view.Overlaps(other) || other.y >= view.y - 0.03f * view.height) return;     // not nearer
                // A surface that holds the target (a counter under a bottle) is background, not something in front of it.
                var ix = Mathf.Max(0f, Mathf.Min(view.xMax, other.xMax) - Mathf.Max(view.x, other.x));
                var iy = Mathf.Max(0f, Mathf.Min(view.yMax, other.yMax) - Mathf.Max(view.y, other.y));
                if (ix * iy > 0.85f * view.width * view.height) return;
                for (var i = 0; i < n; i++)
                {
                    var vx = view.x + pts[i * 2] * view.width;
                    var vy = view.y + pts[i * 2 + 1] * view.height;
                    if (ContourTracer.SampleMask(data, MaskSize, vx, vy, Pad) > 128 || ContourTracer.SampleMask(data, MaskSize, vx + dx, vy, Pad) > 128
                        || ContourTracer.SampleMask(data, MaskSize, vx - dx, vy, Pad) > 128 || ContourTracer.SampleMask(data, MaskSize, vx, vy + dy, Pad) > 128
                        || ContourTracer.SampleMask(data, MaskSize, vx, vy - dy, Pad) > 128)
                    {
                        hidden ??= new bool[n];
                        hidden[i] = true;
                    }
                }
            }
            foreach (var o in objects.Values) if (o.Id != exceptObjectId) Test(o.View, o.MaskData);
            foreach (var t in targets.Values) if (t.Id != exceptTargetId) Test(t.View, t.MaskData);
            return hidden;
        }

        // Stores row `row` of the mask tensor (80x80, y down, 0..1) in the object's mask texture (y up, 8 bit).
        void UpdateMask(ref Texture2D texture, ref byte[] bytes, float[] data, int row)
        {
            if (data == null || (row + 1) * MaskSize * MaskSize > data.Length) return;
            if (texture == null)
            {
                texture = new Texture2D(MaskSize, MaskSize, TextureFormat.R8, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SilhouetteMask" };
                bytes = new byte[MaskSize * MaskSize];
            }
            var offset = row * MaskSize * MaskSize;
            for (var r = 0; r < MaskSize; r++)
                for (var c = 0; c < MaskSize; c++)
                    bytes[(MaskSize - 1 - r) * MaskSize + c] = (byte)(Mathf.Clamp01(data[offset + r * MaskSize + c]) * 255f);
            texture.SetPixelData(bytes, 0);
            texture.Apply(false);
        }

        // Every frame: slide objects towards their targets, run the scan queue over them, and draw the highlight of the
        // object being scanned (outline flash, dashed where a nearer object covers it).
        void UpdateObjects(float follow, float predict, float d, Texture texture)
        {
            expiredObjects.Clear();
            scanCandidates.Clear();
            foreach (var kv in objects)
            {
                var o = kv.Value;
                if (Time.unscaledTime - o.LastSeen > ObjectHoldSeconds) { expiredObjects.Add(kv.Key); continue; }
                var lead = Mathf.Min(Time.unscaledTime - o.LastUpdate, 0.5f) + predict;
                o.ShownLL = Vector3.Lerp(o.ShownLL, o.TargetLL + o.VelLL * lead, follow);
                o.ShownUR = Vector3.Lerp(o.ShownUR, o.TargetUR + o.VelUR * lead, follow);
                o.Contour.Tick(Time.unscaledDeltaTime);
                if (!ShowBoxes) continue;
                var onPerson = false;
                foreach (var tv in targets.Values) if (tv.View.Contains(o.View.center)) { onPerson = true; break; }
                if (onPerson) continue;                                           // a person's body is not a refrigerator
                if (IsEnvironment(o)) continue;                                  // tables, beds, counters, ceilings and walls are the room, not things in it
                var area = o.View.width * o.View.height;
                if (area < MinScanAreaCentral) continue;                          // small things give a coarse, wobbly line
                if (o.View.x < 0.03f || o.View.xMax > 0.97f || o.View.y < 0.03f || o.View.yMax > 0.97f) continue;   // cut by the edge of the view: the line would run along the border
                if (area < MinScanArea && !(Mathf.Abs(o.View.center.x - 0.5f) < 0.2f && Mathf.Abs(o.View.center.y - 0.5f) < 0.2f)) continue;   // small things only when straight ahead
                if (HeadBox(o, d, out var ll, out var ur) && Mathf.Abs(ll.x + ur.x) < d * 1.6f && Mathf.Abs(ll.y + ur.y) < d * 1.3f)   // roughly within the field of view
                    scanCandidates.Add((o.Id, (ll.x + ur.x) * 0.5f, (ll.y + ur.y) * 0.5f, 0f));
            }
            foreach (var id in expiredObjects)
            {
                if (objects[id].Mask != null) Destroy(objects[id].Mask);
                objects.Remove(id);
            }

            // People and animals join the same queue (ordered by distance from the screen centre) when they are to get a
            // living-thing scan: near (body scan) or far and moving (head analysis).
            foreach (var kv in targets)
            {
                var t = kv.Value;
                var mode = t.State.Mode;
                if (mode == LivingMode.None || !ShowBoxes || Time.unscaledTime - t.LastSeen > holdSeconds) continue;
                if (!HeadRect(t.ShownLL, t.ShownUR, d, out var tll, out var tur)) continue;
                scanCandidates.Add((LivingKey + t.Id, (tll.x + tur.x) * 0.5f, (tll.y + tur.y) * 0.5f, LivingState.Seconds(mode)));
            }

            scan.PriorityOf = id =>
            {
                if (id >= LivingKey) return 2;                                             // people and animals
                return objects.TryGetValue(id, out var po) && po.View.width * po.View.height >= 0.08f ? 1 : 0;   // then big things
            };
            scan.Update(Time.unscaledDeltaTime, scanCandidates);
            // Search mode (the HUD shows TARGET NOT ACQUIRED when nothing is being scanned): tell it where the targets are, in view fractions.
            {
                var planeW = Mathf.Max(0.1f, PlaneWidth(d));
                TerminatorHud.Scanning = scan.Current != 0;
                TerminatorHud.SearchCentres.Clear();
                TerminatorHud.HasScanTarget = false;
                foreach (var c in scanCandidates)
                {
                    var fraction = new Vector2(0.5f + c.x / planeW, 0.5f + c.y / (planeW * 0.75f));
                    TerminatorHud.SearchCentres.Add(fraction);
                    if (c.id == scan.Current) { TerminatorHud.HasScanTarget = true; TerminatorHud.ScanTarget = fraction; }
                }
            }
            if (scan.Current != scanCurrentSeen)
            {
                scanCurrentSeen = scan.Current;
                if (scan.Current != 0 && scan.Current < LivingKey && objects.TryGetValue(scan.Current, out var so))
                    Debug.Log($"[Floret] scan object {ObjectScan.Name(so.ClassId)} box {so.View.width:F2}x{so.View.height:F2} mask={(so.Mask != null)} contour={so.Contour.Has}");
                scanMode = LivingMode.None;
                if (scan.Current >= LivingKey && targets.TryGetValue(scan.Current - LivingKey, out var starting))
                {
                    scanMode = starting.State.Mode;                       // fixed for the whole scan
                    living?.Restart();                                    // a second scan of the same person starts afresh
                    if (living == null) living = new LivingView(boxParent, boxMaterial, zoomMaterial);
                    if (scanMode == LivingMode.Body && living != null)
                        living.SetParts(starting.Parts ?? BodyParts.FromRule(LivingState.IsAnimal(starting.ClassId)));
                }
            }
            poseWanted = scanMode != LivingMode.None;       // joints for the body grids, the face for the head analysis
            TerminatorHud.Analysing = scanMode != LivingMode.None;

            // While a head analysis runs the queue is locked: nothing else is scanned and the person being lost does not end it.
            scan.Lock = scanMode == LivingMode.Head && scan.Current >= LivingKey;
            if (scan.Current >= LivingKey)
            {
                highlight?.Hide();
                var drawn = false;
                if (living != null)
                {
                    Vector3 lll = default, lur = default;
                    var haveTarget = targets.TryGetValue(scan.Current - LivingKey, out var scanned) && texture != null
                        && HeadRect(scanned.ShownLL, scanned.ShownUR, d, out lll, out lur);
                    if (scanMode == LivingMode.Head && living.CanContinueHead)
                    {
                        // The magnified head is a frozen capture: it no longer needs the person.
                        living.ContinueHead(scan.Current - LivingKey, scan.ScanTime, PlaneWidth(d));
                        drawn = true;
                    }
                    else if (haveTarget)
                    {
                        var animal = LivingState.IsAnimal(scanned.ClassId);
                        if (scanMode == LivingMode.Body) living.SetBody(scanned.Id, scanned.ClassId, scan.ScanTime, lll, lur, scanned.Contour, HiddenPoints(scanned.Contour, scanned.View, -1, scanned.Id), animal);
                        else if (scanMode == LivingMode.Head) living.SetHead(scanned.Id, scan.ScanTime, lll, lur, texture, scanned.View, animal, PlaneWidth(d), scanned.HasFace ? scanned.Face : Vector3.zero);
                        drawn = true;
                    }
                }
                if (!drawn) living?.Hide();
                TerminatorHud.ObjectScanned = drawn;
                TerminatorHud.Focused = drawn && scanMode == LivingMode.Head;
                // The picture we draw stands still while the captured head is analysed, and runs again when it is done.
                var wantFrozen = drawn && scanMode == LivingMode.Head && living != null && living.CanContinueHead;
                if (display != null && display.Frozen != wantFrozen) display.Freeze(wantFrozen);
                return;
            }
            TerminatorHud.Focused = false;
            if (display != null && display.Frozen) display.Freeze(false);
            living?.Hide();
            var sll = Vector3.zero;
            var sur = Vector3.zero;
            ObjectTarget shown = null;
            var show = ShowBoxes && texture != null && scan.Current != 0 && objects.TryGetValue(scan.Current, out shown)
                && HeadBox(shown, d, out sll, out sur);
            if (!show)
            {
                highlight?.Hide();
                TerminatorHud.ObjectScanned = false;
                return;
            }
            if (highlight == null) highlight = new ObjectHighlight(boxParent);
            // The contour is dashed where it runs inside the real silhouette of a nearer target (a lower bottom edge), never just because boxes overlap.
            highlight.Set(sll, sur, shown.Id, shown.ClassId, shown.Contour, HiddenPoints(shown.Contour, shown.View, shown.Id, -1), scan.ScanTime, 1f);
            TerminatorHud.ObjectScanned = true;
        }

        bool HeadBox(ObjectTarget o, float d, out Vector3 ll, out Vector3 ur) => HeadRect(o.ShownLL, o.ShownUR, d, out ll, out ur);

        // A box given by two room-space corners, in head space on the plane where the feed is drawn.
        bool HeadRect(Vector3 shownLL, Vector3 shownUR, float d, out Vector3 ll, out Vector3 ur)
        {
            ll = boxParent.InverseTransformPoint(shownLL);
            ur = boxParent.InverseTransformPoint(shownUR);
            if (ll.z < 0.1f || ur.z < 0.1f) return false;
            ll *= d / ll.z;
            ur *= d / ur.z;
            var minX = Mathf.Min(ll.x, ur.x); var maxX = Mathf.Max(ll.x, ur.x);
            var minY = Mathf.Min(ll.y, ur.y); var maxY = Mathf.Max(ll.y, ur.y);
            ll = new Vector3(minX, minY, ll.z);
            ur = new Vector3(maxX, maxY, ur.z);
            return true;
        }

        // Width of the camera image on the feed plane, in metres (for sizing the grown zoom rectangle).
        float PlaneWidth(float d)
        {
            if (display == null || camera_ == null) return 1.2f;
            return Mathf.Abs(display.HeadPoint(camera_, 1f, 0.5f, d).x - display.HeadPoint(camera_, 0f, 0.5f, d).x);
        }

        // Pose results (model space, y down): give the near living thing being scanned its body parts. Matched to the
        // tracked target by overlap of the boxes in image coordinates.
        void ApplyPose(Tensor<float> poseCoords, Tensor<float> poseScores, Tensor<float> poseKeypoints)
        {
            var boxes = ToImageBoxes(poseCoords, poseScores, null, out _);
            if (scan.Current < LivingKey || !targets.TryGetValue(scan.Current - LivingKey, out var target)) return;
            var best = -1;
            var bestOverlap = 0.3f;
            for (var i = 0; i < boxes.Count; i++)
            {
                var o = DetectionTracker.Overlap(boxes[i].x, boxes[i].y, boxes[i].w, boxes[i].h, target.View.x, target.View.y, target.View.width, target.View.height);
                if (o > bestOverlap) { bestOverlap = o; best = i; }
            }
            if (best < 0 || target.View.width <= 0f || target.View.height <= 0f) return;
            var scale = 1f / (1f - 2f * Pad);
            var kp = new (float u, float v)[17];
            var conf = new float[17];
            for (var k = 0; k < 17; k++)
            {
                float kx = poseKeypoints[best, k * 3], ky = poseKeypoints[best, k * 3 + 1];
                conf[k] = poseKeypoints[best, k * 3 + 2];
                var vx = kx / Size;
                var vy = (1f - ky / Size - Pad) * scale;
                kp[k] = ((vx - target.View.x) / target.View.width, (vy - target.View.y) / target.View.height);
            }
            var aspect = target.View.height * 0.75f / target.View.width;   // box height / width in pixels (the image is 4:3)
            // The face, from nose and eyes (or ears): where to centre the magnified crop and the mesh, and how wide the face is.
            target.HasFace = false;
            if (conf[BodyParts.Nose] >= BodyParts.MinKeypointConfidence)
            {
                float eyeSpan = 0f;
                if (conf[BodyParts.LEye] >= BodyParts.MinKeypointConfidence && conf[BodyParts.REye] >= BodyParts.MinKeypointConfidence)
                    eyeSpan = Mathf.Abs(kp[BodyParts.LEye].u - kp[BodyParts.REye].u) * 2.4f;
                else if (conf[BodyParts.LEar] >= BodyParts.MinKeypointConfidence && conf[BodyParts.REar] >= BodyParts.MinKeypointConfidence)
                    eyeSpan = Mathf.Abs(kp[BodyParts.LEar].u - kp[BodyParts.REar].u);
                if (eyeSpan > 0.02f)
                {
                    target.HasFace = true;
                    target.Face = new Vector3(kp[BodyParts.Nose].u, kp[BodyParts.Nose].v, Mathf.Clamp(eyeSpan, 0.06f, 0.9f));
                }
            }
            target.Parts = BodyParts.FromPose(kp, conf, aspect);
            if (target.Parts.Count >= 4 && living != null) living.SetParts(target.Parts);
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

        void Show(IReadOnlyList<TrackedBox> tracks, List<(Vector3 lowerLeft, Vector3 upperRight)> corners, List<Rect> views, List<int> classIds, Tensor<float> masks)
        {
            if (tracks.Count > 0) lastSeen = Time.unscaledTime;
            Status = tracks.Count + " person";
            var maskData = masks != null ? masks.DownloadToArray() : null;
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
                target.ClassId = classIds[i];
                UpdateMask(ref target.Mask, ref target.MaskData, maskData, i);
                TraceContour(target.Contour, maskData, i, target.View);
                target.State.OnDetection(t.Score, views[i].height, (LivingState.IsAnimal(classIds[i]) ? 0.30f : 0.15f) * views[i].height);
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
                // Motion of the box: the faster of its two corners, so a waving arm (the corners move apart) counts as moving.
                t.State.Tick(Time.unscaledDeltaTime, Mathf.Max(t.VelLL.magnitude, t.VelUR.magnitude));
                t.Contour.Tick(Time.unscaledDeltaTime);
                // A living thing that is being scanned gets the scan presentation instead of the plain target box.
                if (scan.Current == LivingKey + t.Id || !DrawPersonFrames) { t.Box.Hide(); continue; }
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
                if (targets[id].Mask != null) Destroy(targets[id].Mask);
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
            if (display != null && display.Frozen) display.Freeze(false);
            foreach (var t in targets.Values)
            {
                t.Box.Hide();
                freeBoxes.Add(t.Box);
            }
            targets.Clear();
            objects.Clear();
            living?.Hide();
            TerminatorHud.Analysing = false;
            highlight?.Hide();
            TerminatorHud.TargetsVisible = false;
            TerminatorHud.ObjectScanned = false;
        }

        void OnDestroy()
        {
            worker?.Dispose();
            poseWorker?.Dispose();
            fastWorker?.Dispose();
            living?.Destroy();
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
            tm.alignment = anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight || anchor == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Left;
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

        public Bounds WorldBounds => main.text.Length == 0 ? new Bounds() : main.GetComponent<MeshRenderer>().bounds;

        public void SetPosition(Vector3 position)
        {
            main.transform.localPosition = position;
            shadow.transform.localPosition = position + new Vector3(0.0014f, -0.0014f, 0.002f);
        }
    }
}
