using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Cartoon characters for recognised things (Cuphead filter, openspec change cartoon-object-redraw). Every person and
    /// object the detector tracks (COCO classes) gets a billboard quad drawn by Floret/ToonObject: the thing's own silhouette
    /// outlined with a thick pen line and filled with its painted colours, a face with pie-cut eyes, rubber-hose arms and
    /// legs with white gloves and round shoes. Pattern of <see cref="MinecraftObjects"/>: quads come and go with the tracks and
    /// slide with the detector's smoothed boxes. The animation is period-style: squash and stretch on the beat of the music
    /// (<see cref="SquashStretch"/>), a pop when a character appears, limbs and eyes re-drawn at the boil rate.
    /// Privacy: only boxes, class numbers and segmentation masks are used; nothing is stored or sent.
    /// </summary>
    public class ToonObjects : MonoBehaviour
    {
        [Tooltip("Material with shader Floret/ToonObject (shared; per-character values go in a property block).")]
        [SerializeField] Material toonMaterial;
        [Tooltip("At most this many characters at once (the largest first).")]
        [SerializeField, Range(1, 8)] int maxCharacters = 6;
        [SerializeField] float followSpeed = 14f;
        [SerializeField] float popSeconds = 0.3f, fadeSeconds = 0.5f;
        [Tooltip("Things smaller than this (metres at the box's distance) get a face but no limbs.")]
        [SerializeField] float limbMinSize = 0.09f;
        [SerializeField] float boilHz = 8f;

        // Where the detector's box sits inside the quad (uv): margins for the limbs. Centred, so the quad shares the box's centre.
        static readonly Vector4 BoxInQuad = new Vector4(0.22f, 0.2f, 0.56f, 0.6f);

        class Toon
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Vector3 Position;
            public Vector2 Size;
            public float Born, Seen, Seed;
            public bool Fresh = true;
        }

        readonly Dictionary<int, Toon> toons = new Dictionary<int, Toon>();
        readonly List<PersonDetector.Detection> detections = new List<PersonDetector.Detection>();
        readonly List<int> finished = new List<int>();
        readonly HashSet<int> shownNow = new HashSet<int>();
        PersonDetector detector;
        Transform head;

        void Start()
        {
            detector = FindAnyObjectByType<PersonDetector>();
            head = transform.parent != null ? transform.parent : transform;
        }

        static float Area(PersonDetector.Detection d)
        {
            var diag = d.UpperRight - d.LowerLeft;
            return Mathf.Abs(diag.y) * new Vector2(diag.x, diag.z).magnitude;
        }

        void LateUpdate()
        {
            if (detector == null || toonMaterial == null || head == null) return;
            detector.CopyDetections(detections);
            detections.Sort((a, b) => Area(b).CompareTo(Area(a)));
            var now = Time.unscaledTime;
            var follow = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
            var boil = BoilClock.Seed(now, LiveTuning.Get("boilHz", boilHz));
            shownNow.Clear();

            foreach (var d in detections)
            {
                if (shownNow.Count >= maxCharacters) break;
                if (!Layout(d, out var centre, out var size)) continue;
                shownNow.Add(d.Id);

                if (!toons.TryGetValue(d.Id, out var t))
                {
                    t = new Toon { Born = now, Seed = Mathf.Repeat(d.Id * 0.6180339f, 1f) };
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "Toon " + d.Id;
                    q.transform.SetParent(transform, false);
                    t.Go = q;
                    t.Renderer = q.GetComponent<MeshRenderer>();
                    t.Renderer.sharedMaterial = toonMaterial;
                    t.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    t.Renderer.receiveShadows = false;
                    toons[d.Id] = t;
                }
                t.Seen = now;
                if (t.Fresh) { t.Position = centre; t.Size = size; t.Fresh = false; }
                else { t.Position = Vector3.Lerp(t.Position, centre, follow); t.Size = Vector2.Lerp(t.Size, size, follow); }

                // Squash and stretch about the bottom edge, pop in with an overshoot.
                var (sx, sy) = SquashStretch.Bounce(now, t.Seed * 6.2831853f);
                var pop = SquashStretch.PopIn((now - t.Born) / Mathf.Max(0.05f, popSeconds));
                var sizeNow = new Vector2(t.Size.x * sx, t.Size.y * sy) * pop;
                var bottom = t.Position.y - t.Size.y * 0.5f * pop;
                var pos = new Vector3(t.Position.x, bottom + sizeNow.y * 0.5f, t.Position.z);

                var away = pos - head.position;
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
                t.Go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(away.normalized));
                t.Go.transform.localScale = new Vector3(Mathf.Max(0.001f, sizeNow.x / BoxInQuad.z), Mathf.Max(0.001f, sizeNow.y / BoxInQuad.w), 1f);
                Apply(t, d, size, boil, 1f);
            }

            // Characters of lost tracks fade out and go.
            finished.Clear();
            foreach (var kv in toons)
            {
                if (shownNow.Contains(kv.Key)) continue;
                var age = now - kv.Value.Seen;
                if (age > fadeSeconds) { finished.Add(kv.Key); continue; }
                kv.Value.Block.SetFloat("_Alpha", 1f - age / Mathf.Max(0.05f, fadeSeconds));
                kv.Value.Block.SetFloat("_BoilStep", boil);
                kv.Value.Renderer.SetPropertyBlock(kv.Value.Block);
            }
            foreach (var id in finished) { Destroy(toons[id].Go); toons.Remove(id); }
        }

        // Per-character shader values.
        void Apply(Toon t, PersonDetector.Detection d, Vector2 size, float boil, float alpha)
        {
            var kit = ToonKit.For(d.ClassId);
            var hasMask = detector.TryGetSilhouette(d.Id, out var mask, out var view);
            var b = t.Block;
            b.SetTexture("_MaskTex", hasMask ? mask : Texture2D.blackTexture);
            b.SetVector("_Rect", hasMask ? new Vector4(view.x, view.y, view.width, view.height) : new Vector4(0, 0, 1, 1));
            b.SetVector("_MaskParams", new Vector4(1f - 2f * PersonDetector.SilhouettePad, PersonDetector.SilhouettePad, 0f, 0f));
            b.SetFloat("_HasMask", hasMask ? 1f : 0f);
            b.SetVector("_Box", BoxInQuad);
            b.SetVector("_BoxWorld", new Vector4(size.x, size.y, 0f, 0f));
            b.SetVector("_Face", new Vector4(kit.FaceX, kit.FaceY, kit.FaceSize, 0f));
            b.SetFloat("_Limbs", size.y >= limbMinSize && size.x >= limbMinSize * 0.4f ? 1f : 0f);
            b.SetFloat("_Person", kit.Person ? 1f : 0f);
            b.SetFloat("_Seed", t.Seed);
            b.SetFloat("_BoilStep", boil);
            b.SetFloat("_Alpha", alpha);
            t.Renderer.SetPropertyBlock(b);
        }

        // Box corners to a centre and a width/height as seen from the head (same as MinecraftObjects).
        bool Layout(PersonDetector.Detection d, out Vector3 centre, out Vector2 size)
        {
            centre = (d.LowerLeft + d.UpperRight) * 0.5f;
            var toBox = centre - head.position;
            toBox.y = 0f;
            size = Vector2.zero;
            if (toBox.sqrMagnitude < 1e-4f) return false;
            var right = Vector3.Cross(Vector3.up, toBox.normalized);
            var diag = d.UpperRight - d.LowerLeft;
            size = new Vector2(Mathf.Abs(Vector3.Dot(diag, right)), Mathf.Abs(diag.y));
            return size.x > 0.02f && size.y > 0.02f;
        }

        void OnDestroy()
        {
            foreach (var kv in toons) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            toons.Clear();
        }
    }
}
