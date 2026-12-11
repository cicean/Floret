using System;
using System.Collections.Generic;

namespace Floret
{
    /// <summary>Which presentation a living thing (person or animal) gets while it is scanned.</summary>
    public enum LivingMode { None, Body, Head }

    /// <summary>
    /// Decides how a person or animal is presented, from what the detector tells us each update: near (box at least 40 %
    /// of the view height, with hysteresis) gets the body scan; far (the face cannot be seen well) gets the head analysis; anything else
    /// keeps the plain target box. A target is only trusted after two consecutive detections with a score of at least
    /// 0.5. Pure logic, so it can be unit tested.
    /// </summary>
    public sealed class LivingState
    {
        public const float NearEnter = 0.55f, NearExit = 0.40f;   // box height / view height (a person 3 m away is about 0.37: far)
        public const float MinScore = 0.5f;
        public const float MinHeadDetail = 0.012f;                 // head height / camera image height: below this there is nothing to magnify
        public const int MinStreak = 2;
        public const float MovingSpeed = 0.12f;                    // metres per second on the feed plane
        public const float MovingOff = 0.07f;                      // hysteresis: below this it counts as still again

        int streak;
        float speed;

        public bool Near { get; private set; }
        public bool Moving { get; private set; }
        public bool Confirmed => streak >= MinStreak;
        public bool HeadDetail { get; private set; } = true;

        /// <summary>Call once per detection update in which the target was found.</summary>
        public void OnDetection(float score, float heightFraction, float headHeightFraction = 1f)
        {
            // Two good detections in a row confirm a target; once confirmed it stays confirmed while the detector still finds it
            // (a person 3 m away scores between 0.4 and 0.8, so one weaker detection must not cancel the scan).
            if (score >= MinScore) streak++;
            else if (streak < MinStreak) streak = 0;
            HeadDetail = headHeightFraction >= MinHeadDetail;
            if (!Near && heightFraction >= NearEnter) Near = true;
            else if (Near && heightFraction < NearExit) Near = false;
        }

        /// <summary>Call every frame with the speed of the box centre on the feed plane, in metres per second.</summary>
        public void Tick(float dt, float metresPerSecond)
        {
            speed += (metresPerSecond - speed) * Math.Min(1f, dt * 4f);
            if (!Moving && speed >= MovingSpeed) Moving = true;
            else if (Moving && speed < MovingOff) Moving = false;
        }

        public LivingMode Mode => !Confirmed ? LivingMode.None : Near ? LivingMode.Body : HeadDetail ? LivingMode.Head : LivingMode.None;

        public static float Seconds(LivingMode mode) => mode == LivingMode.Body ? LivingPages.BodySeconds : mode == LivingMode.Head ? LivingPages.HeadSeconds : 0f;

        /// <summary>COCO classes the detector counts as living: person 0, cat, dog, horse, sheep, cow, bear.</summary>
        public static bool IsLiving(int classId) => classId == 0 || classId == 15 || classId == 16 || classId == 17 || classId == 18 || classId == 19 || classId == 21;
        public static bool IsAnimal(int classId) => classId != 0 && IsLiving(classId);
    }

    /// <summary>
    /// Timeline and text of the two living-thing scans, after the reference clip (16.4-24 s body scan, 40-46 s head
    /// analysis). All times are seconds from the start of the scan.
    /// </summary>
    public static class LivingPages
    {
        public const float BodySeconds = 6.0f;
        public const float HeadSeconds = 7.0f;

        // ---- body scan ----
        public const float BodyLabelAt = 0f, BodyMatchAt = 0.8f, BodyBandStart = 1.0f, BodyBandEnd = 4.0f;
        public const float BodyPagesAt = 1.2f, BodyMeasuredAt = 4.3f, BodyDoneAt = 5.0f;
        public const float SilhouetteAt = 0.2f, SilhouetteDraw = 0.8f, SilhouetteFadeAt = 5.6f, SilhouetteFade = 0.4f;
        public const float CriteriaRow = 0.25f;

        public static readonly string[] BodyPageLines =
        {
            "DEGREE ABSOLUTE", "CHECKSUM 538904", "EXTRAPOLATION", "LEVEL 230 B54",
            "GRID PRECISION", "MODE 45854 223", "Z-BUFFER 52903", "ACCURACY MODE"
        };

        public static readonly string[] CriteriaLabels = { "HGHT", "WGHT", "NECK", "SHLD", "BACK", "INSM", "SLEV", "CHST", "COLR", "BICP", "TRIC", "QUAD", "THGH" };

        /// <summary>0 at the top of the silhouette, 1 at the bottom: where the scan band is.</summary>
        public static float BandPosition(float t) => Clamp01((t - BodyBandStart) / (BodyBandEnd - BodyBandStart));

        /// <summary>A body part is "reached" when the band has passed the top of it (top = 0 at the head, 1 at the feet).</summary>
        public static bool PartReached(float t, float partTop) => BandPosition(t) >= partTop && t >= BodyBandStart;

        public static float SilhouetteProgress(float t) => Clamp01((t - SilhouetteAt) / SilhouetteDraw);

        public static float SilhouetteAlpha(float t) => t < SilhouetteAt ? 0f : Clamp01(1f - (t - SilhouetteFadeAt) / SilhouetteFade);

        public static int CriteriaRows(float t) => Math.Max(0, Math.Min(CriteriaLabels.Length, (int)((t - BodyPagesAt) / CriteriaRow) + 1));

        public static string BodyLabel(int id, bool animal, int classId)
        {
            var r = new Random(id * 4271 + 3);
            if (animal) return "VISUAL:\n" + ObjectScan.Name(classId) + "\nHT " + (100 + r.Next(900)).ToString("0000") + "\nWT " + (10 + r.Next(990)).ToString("0000");
            return "VISUAL:\nMALE HT " + (100 + r.Next(900)).ToString("0000") + "\nWT " + (100 + r.Next(900)).ToString("0000") + "\nENDOMORPH";
        }

        public static string[] CriteriaValues(int id)
        {
            var r = new Random(id * 9173 + 11);
            var rows = new string[CriteriaLabels.Length];
            for (var i = 0; i < rows.Length; i++) rows[i] = CriteriaLabels[i] + " " + (100000 + r.Next(900000)) + " " + (100 + r.Next(900));
            return rows;
        }

        // ---- head analysis ----
        public const float HeadSelectAt = 0f, HeadGrowAt = 0.3f, HeadGrowSeconds = 0.7f, HeadAnalysisAt = 0.6f, HeadAnalysisTyped = 0.6f;
        public const float HeadCaptureAt = 0.3f;     // the magnified picture is captured and frozen when the rectangle starts to grow
        public const float HeadMagnifyAt = 0.9f, HeadMeshAt = 1.5f, HeadMeshSeconds = 1.7f;
        public const float HeadProcessingAt = 2.6f, HeadResolutionAt = 3.4f, HeadBlackAt = 3.6f, HeadBlackSeconds = 0.6f, HeadEndFade = 0.4f;
        public const float HeadFinalFraction = 0.60f;   // width of the grown zoom rectangle as a fraction of the view width

        /// <summary>0 = head-sized rectangle, 1 = grown to HeadFinalFraction of the view width (ease out).</summary>
        public static float HeadGrow(float t)
        {
            var u = Clamp01((t - HeadGrowAt) / HeadGrowSeconds);
            return 1f - (1f - u) * (1f - u);
        }

        public static float MeshProgress(float t) => Clamp01((t - HeadMeshAt) / HeadMeshSeconds);

        /// <summary>1 = live crop shown, 0 = black behind the mesh (end of the analysis, as at 44.6 s of the clip).</summary>
        public static float LiveCropAlpha(float t) => 1f - Clamp01((t - HeadBlackAt) / HeadBlackSeconds);

        public static string HeadCaption(float t) => t < HeadAnalysisAt ? "MOTION SELECT" : "ANALYSIS";

        /// <summary>The caption as typed so far: MOTION SELECT first, then ANALYSIS typed letter by letter (41.0-41.6 s of the clip).</summary>
        public static string HeadCaptionTyped(float t)
        {
            if (t < HeadAnalysisAt) return "MOTION SELECT";
            const string word = "ANALYSIS";
            var n = Math.Max(1, Math.Min(word.Length, (int)Math.Ceiling(word.Length * Clamp01((t - HeadAnalysisAt) / HeadAnalysisTyped))));
            return word.Substring(0, n);
        }

        /// <summary>Right-hand number blocks that keep refreshing while the mesh stands alone (CODE: VECTOR: in the clip).</summary>
        public static string Vector(int id, float t)
        {
            var r = new Random(id * 2749 + (int)(t * 4f));
            return "CODE:   VECTOR:\n" + r.Next(1000, 9999) + " " + r.Next(10, 99) + " " + r.Next(10000, 99999) + "\n" + r.Next(1000, 9999) + " " + r.Next(10, 99) + " " + r.Next(10000, 99999);
        }

        /// <summary>1 while the sequence runs, fading to 0 over the last HeadEndFade seconds.</summary>
        public static float HeadAlpha(float t) => Clamp01((HeadSeconds - t) / HeadEndFade);

        public static string Magnification(int id, float t)
        {
            var r = new Random(id * 3331 + (int)(t * 6f));
            return r.Next(1000, 9999) + " " + r.Next(100, 999) + " " + r.Next(1000, 9999) + " " + r.Next(10000, 99999) + "\n"
                 + r.Next(1000, 9999) + " " + r.Next(100, 999) + " " + r.Next(1000, 9999) + " " + r.Next(10000, 99999);
        }

        public static string Processing(int id, float t)
        {
            var r = new Random(id * 1597 + (int)(t * 5f));
            var s = "PROCESSING\n" + r.Next(100000, 999999) + " " + r.Next(1000, 9999);
            if (t >= HeadResolutionAt) s += "\n" + r.Next(10000, 99999) + " " + r.Next(1000, 9999) + "\nRESOLUTION\n" + r.Next(1000000, 9999999) + "\n" + r.Next(10000, 99999);
            return s;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>
    /// A part of a body as a quad in box-relative coordinates (u 0 = left of the box, 1 = right; v 0 = bottom, 1 = top):
    /// corners are top-left, top-right, bottom-right, bottom-left of the part along its own axis. Top is the part's top
    /// as 0 = head .. 1 = feet, used to time the scan band.
    /// </summary>
    public struct BodyPart
    {
        public string Name;
        public (float u, float v) A, B, C, D;
        public float Top;
        public float Bulge;     // how far the grid lines bow, as a fraction of the part's width
    }

    /// <summary>Places the wire grids on a body: from pose keypoints when there are any, otherwise by rule from the box.</summary>
    public static class BodyParts
    {
        // COCO keypoint indices.
        public const int Nose = 0, LEye = 1, REye = 2, LEar = 3, REar = 4, LShoulder = 5, RShoulder = 6, LElbow = 7, RElbow = 8,
            LWrist = 9, RWrist = 10, LHip = 11, RHip = 12, LKnee = 13, RKnee = 14, LAnkle = 15, RAnkle = 16;
        public const float MinKeypointConfidence = 0.35f;

        static BodyPart Limb(string name, (float u, float v) p, (float u, float v) q, float width, float bulge, float aspect)
        {
            // A quad along p -> q with the given width (box-width units); aspect = box height / box width converts between them.
            float dx = (q.u - p.u) / aspect, dy = q.v - p.v;                  // in units of the box height
            var len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-5f) len = 1e-5f;
            float widthH = width / aspect;
            float nx = -dy / len * widthH, ny = dx / len * widthH;            // perpendicular, in units of the box height
            float ux = nx * aspect, uy = ny;                                  // back to box-relative u, v
            return new BodyPart
            {
                Name = name,
                A = (p.u + ux, p.v + uy), B = (p.u - ux, p.v - uy), C = (q.u - ux, q.v - uy), D = (q.u + ux, q.v + uy),
                Top = 1f - Math.Max(p.v, q.v),
                Bulge = bulge
            };
        }

        /// <summary>`kp` are 17 keypoints in box-relative coordinates, `conf` their confidence; `aspect` = box height / box width.</summary>
        public static List<BodyPart> FromPose((float u, float v)[] kp, float[] conf, float aspect)
        {
            var parts = new List<BodyPart>();
            bool Ok(int i) => i < conf.Length && conf[i] >= MinKeypointConfidence;
            float shoulderW = Ok(LShoulder) && Ok(RShoulder) ? Math.Abs(kp[LShoulder].u - kp[RShoulder].u) : 0.4f;
            var limb = Math.Max(0.05f, shoulderW * 0.22f);

            if (Ok(LShoulder) && Ok(RShoulder) && Ok(LHip) && Ok(RHip))
            {
                var tl = kp[LShoulder]; var tr = kp[RShoulder]; var br = kp[RHip]; var bl = kp[LHip];
                // The left shoulder in the image is on the person's right; order the corners by u so the quad is not twisted.
                if (tl.u > tr.u) { var tmp = tl; tl = tr; tr = tmp; tmp = bl; bl = br; br = tmp; }
                parts.Add(new BodyPart { Name = "torso", A = tl, B = tr, C = br, D = bl, Top = 1f - Math.Max(tl.v, tr.v), Bulge = 0.10f });
            }
            void Add(string name, int a, int b, float width, float bulge)
            {
                if (Ok(a) && Ok(b)) parts.Add(Limb(name, kp[a], kp[b], width, bulge, aspect));
            }
            Add("upperArmL", LShoulder, LElbow, limb, 0.20f); Add("upperArmR", RShoulder, RElbow, limb, 0.20f);
            Add("foreArmL", LElbow, LWrist, limb * 0.85f, 0.20f); Add("foreArmR", RElbow, RWrist, limb * 0.85f, 0.20f);
            Add("thighL", LHip, LKnee, limb * 1.25f, 0.22f); Add("thighR", RHip, RKnee, limb * 1.25f, 0.22f);
            Add("shinL", LKnee, LAnkle, limb, 0.22f); Add("shinR", RKnee, RAnkle, limb, 0.22f);

            if ((Ok(LEar) || Ok(LEye)) && (Ok(REar) || Ok(REye)))
            {
                var l = Ok(LEar) ? kp[LEar] : kp[LEye]; var r = Ok(REar) ? kp[REar] : kp[REye];
                float cu = (l.u + r.u) / 2f, cv = (l.v + r.v) / 2f, hw = Math.Max(0.04f, Math.Abs(l.u - r.u) / 2f);
                float hh = hw * 0.55f / aspect;   // a band over the face, about half as tall as wide
                parts.Add(new BodyPart { Name = "head", A = (cu - hw, cv + hh), B = (cu + hw, cv + hh), C = (cu + hw, cv - hh), D = (cu - hw, cv - hh), Top = 1f - (cv + hh), Bulge = 0.25f });
            }
            return parts;
        }

        /// <summary>No keypoints (animals, or the pose model has not answered): proportions of a standing body in the box.</summary>
        public static List<BodyPart> FromRule(bool animal)
        {
            var p = new List<BodyPart>();
            BodyPart Rect(string name, float u0, float v0, float u1, float v1, float bulge) =>
                new BodyPart { Name = name, A = (u0, v1), B = (u1, v1), C = (u1, v0), D = (u0, v0), Top = 1f - v1, Bulge = bulge };
            if (animal)
            {
                p.Add(Rect("head", 0.05f, 0.45f, 0.40f, 0.95f, 0.25f));
                p.Add(Rect("body", 0.30f, 0.30f, 0.95f, 0.80f, 0.15f));
                p.Add(Rect("legs", 0.30f, 0.02f, 0.95f, 0.32f, 0.20f));
                return p;
            }
            p.Add(Rect("head", 0.32f, 0.86f, 0.68f, 0.99f, 0.25f));
            p.Add(Rect("torso", 0.22f, 0.50f, 0.78f, 0.84f, 0.10f));
            p.Add(Rect("armL", 0.04f, 0.46f, 0.22f, 0.82f, 0.20f));
            p.Add(Rect("armR", 0.78f, 0.46f, 0.96f, 0.82f, 0.20f));
            p.Add(Rect("thighL", 0.22f, 0.26f, 0.50f, 0.50f, 0.22f));
            p.Add(Rect("thighR", 0.50f, 0.26f, 0.78f, 0.50f, 0.22f));
            p.Add(Rect("shinL", 0.24f, 0.02f, 0.48f, 0.26f, 0.22f));
            p.Add(Rect("shinR", 0.52f, 0.02f, 0.76f, 0.26f, 0.22f));
            return p;
        }
    }

    /// <summary>A warped wire grid on a quad, as line segments in the quad's own coordinate frame.</summary>
    public static class GridLines
    {
        /// <summary>
        /// Lines of a `cols` x `rows` grid over the quad A B C D (top-left, top-right, bottom-right, bottom-left). Each
        /// line is split into `steps` pieces so it can bow: cross-lines curve along the part's axis like the cross-section
        /// of a cylinder, which makes the flat grid look wrapped round the limb. Returns pairs of points.
        /// </summary>
        public static List<((float x, float y) from, (float x, float y) to)> Build(
            (float x, float y) a, (float x, float y) b, (float x, float y) c, (float x, float y) d, int cols, int rows, float bulge, int steps = 6)
        {
            var lines = new List<((float, float), (float, float))>();
            (float x, float y) Point(float u, float v)
            {
                // Bilinear position inside the quad, u along A-B, v along A-D.
                float tx = a.x + (b.x - a.x) * u, ty = a.y + (b.y - a.y) * u;
                float bx = d.x + (c.x - d.x) * u, by = d.y + (c.y - d.y) * u;
                float x = tx + (bx - tx) * v, y = ty + (by - ty) * v;
                // Bow along the axis (A -> D direction): strongest at the middle of the width, zero at the sides.
                float ax = ((d.x - a.x) + (c.x - b.x)) * 0.5f, ay = ((d.y - a.y) + (c.y - b.y)) * 0.5f;
                float s = (float)Math.Sin(Math.PI * u) * bulge * 0.5f;
                return (x + ax * s, y + ay * s);
            }
            for (var j = 0; j <= rows; j++)
            {
                var v = j / (float)rows;
                for (var k = 0; k < steps * cols; k++)
                {
                    float u0 = k / (float)(steps * cols), u1 = (k + 1) / (float)(steps * cols);
                    lines.Add((Point(u0, v), Point(u1, v)));
                }
            }
            for (var i = 0; i <= cols; i++)
            {
                var u = i / (float)cols;
                for (var k = 0; k < steps * rows; k++)
                {
                    float v0 = k / (float)(steps * rows), v1 = (k + 1) / (float)(steps * rows);
                    lines.Add((Point(u, v0), Point(u, v1)));
                }
            }
            return lines;
        }
    }

    /// <summary>
    /// A stylised triangle mesh over the lower face (jaw, cheeks, lips with a hole for the mouth), in a unit square
    /// (x right, y up), like the mesh built up over the mouth at 42-44 s of the clip. It is a fixed template with
    /// seeded jitter; no face landmarks are used. Every segment carries `Order`, 0..1 by where it lies round the face
    /// starting at the chin, so the mesh can be drawn progressively.
    /// </summary>
    public sealed class FaceMesh
    {
        public const int Around = 40, Rings = 4;

        public readonly List<((float x, float y) from, (float x, float y) to, float order)> Segments = new List<((float, float), (float, float), float)>();
        public int Triangles => Around * Rings * 2;

        public FaceMesh(int seed = 5)
        {
            var rnd = new Random(seed);
            var pts = new (float x, float y)[Rings + 1, Around];
            for (var k = 0; k < Around; k++)
            {
                // phi = 0 at the chin and grows round the face; the outer contour is flatter at the top (under the nose).
                var phi = (float)(2.0 * Math.PI * k / Around);
                float sx = (float)Math.Sin(phi), cy = -(float)Math.Cos(phi);            // chin first: cy = -1 at phi = 0
                // A smile-shaped band like the film's: the jaw narrows to the chin, the cheeks rise to a peak on each side,
                // and the upper edge dips in the middle above the lips. The mouth is the hole.
                float outerX, outerY;
                if (cy < 0f)
                {
                    var down = (float)Math.Pow(-cy, 1.5);                              // 0 at the cheeks, 1 at the chin
                    outerX = 0.5f + sx * (0.48f - 0.20f * down);
                    outerY = 0.50f + 0.50f * cy;
                }
                else
                {
                    var side = 0.35f + 0.65f * Math.Abs(sx);                            // 0.35 in the middle (the dip), 1 at the cheeks
                    outerX = 0.5f + sx * 0.48f;
                    outerY = 0.50f + 0.32f * (float)Math.Pow(cy, 0.6) * side;
                }
                var outer = (x: outerX, y: outerY);
                var inner = (x: 0.5f + 0.19f * sx, y: 0.45f + 0.07f * cy);
                for (var m = 0; m <= Rings; m++)
                {
                    var f = m / (float)Rings;
                    var jx = m == 0 || m == Rings ? 0f : (float)(rnd.NextDouble() - 0.5) * 0.04f;
                    var jy = m == 0 || m == Rings ? 0f : (float)(rnd.NextDouble() - 0.5) * 0.04f;
                    pts[m, k] = (outer.x + (inner.x - outer.x) * f + jx, outer.y + (inner.y - outer.y) * f + jy);
                }
            }
            for (var m = 0; m <= Rings; m++)
                for (var k = 0; k < Around; k++)
                {
                    var k1 = (k + 1) % Around;
                    var o = k / (float)Around;
                    Segments.Add((pts[m, k], pts[m, k1], o));                       // round the face
                    if (m < Rings)
                    {
                        Segments.Add((pts[m, k], pts[m + 1, k], o));                 // spoke
                        Segments.Add((pts[m, k], pts[m + 1, k1], o));                // diagonal: makes the triangles
                    }
                }
        }

        /// <summary>
        /// Builds the mesh from the captured picture itself: points are put where the picture has structure (edges, eyes, brows, the mouth,
        /// the hair line), inside an oval, joined by a Delaunay triangulation. Every capture gives its own mesh. `lum` is w x h brightness
        /// (row 0 at the bottom); the mesh covers the middle 80 % of the picture and is returned in 0..1 of that window, y up.
        /// Edges are ordered from the chin upwards so they can be drawn progressively.
        /// </summary>
        public void BuildFromContent(float[] lum, int w, int h, int seed = 1)
        {
            Segments.Clear();
            seen.Clear();
            if (lum == null || w < 8 || h < 8 || lum.Length < w * h) return;
            var rnd = new Random(seed);
            // gradient strength over the middle window, weighted towards the centre
            var grad = new float[w * h];
            for (var y = 1; y < h - 1; y++)
                for (var x = 1; x < w - 1; x++)
                {
                    var gx = lum[y * w + x + 1] - lum[y * w + x - 1];
                    var gy = lum[(y + 1) * w + x] - lum[(y - 1) * w + x];
                    grad[y * w + x] = (float)Math.Sqrt(gx * gx + gy * gy);
                }
            var pts = new List<(float x, float y)>();
            // the oval outline
            const int outline = 20;
            for (var i = 0; i < outline; i++)
            {
                var a = 2.0 * Math.PI * i / outline;
                pts.Add((0.5f + 0.5f * (float)Math.Cos(a), 0.5f + 0.5f * (float)Math.Sin(a)));
            }
            // feature points: the strongest remaining gradient, with a minimum spacing
            const float spacing = 0.085f;
            const int features = 60;
            var taken = new bool[w * h];
            for (var n = 0; n < features; n++)
            {
                var best = -1f; var bx = -1; var by = -1;
                for (var y = (int)(h * 0.1f); y < (int)(h * 0.9f); y++)
                    for (var x = (int)(w * 0.1f); x < (int)(w * 0.9f); x++)
                    {
                        if (taken[y * w + x]) continue;
                        float u = (x / (float)w - 0.1f) / 0.8f, v = (y / (float)h - 0.1f) / 0.8f;
                        float ex = (u - 0.5f) / 0.46f, ey = (v - 0.5f) / 0.46f;
                        if (ex * ex + ey * ey > 1f) continue;                                  // inside the oval
                        var weight = 1f - 0.5f * (ex * ex + ey * ey);
                        var g = grad[y * w + x] * weight;
                        if (g > best) { best = g; bx = x; by = y; }
                    }
                if (bx < 0) break;
                float pu = (bx / (float)w - 0.1f) / 0.8f, pv = (by / (float)h - 0.1f) / 0.8f;
                pts.Add((pu, pv));
                // suppress the neighbourhood
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        float u = (x / (float)w - 0.1f) / 0.8f - pu, v = (y / (float)h - 0.1f) / 0.8f - pv;
                        if (u * u + v * v < spacing * spacing) taken[y * w + x] = true;
                    }
            }
            // a few random fillers so flat areas are not empty
            for (var i = 0; i < 10; i++)
            {
                float u = 0.15f + 0.7f * (float)rnd.NextDouble(), v = 0.15f + 0.7f * (float)rnd.NextDouble();
                var ex = (u - 0.5f) / 0.42f; var ey = (v - 0.5f) / 0.42f;
                if (ex * ex + ey * ey < 1f) pts.Add((u, v));
            }
            foreach (var tri in Delaunay(pts))
            {
                AddEdge(pts[tri.a], pts[tri.b]); AddEdge(pts[tri.b], pts[tri.c]); AddEdge(pts[tri.c], pts[tri.a]);
            }
        }

        readonly HashSet<long> seen = new HashSet<long>();

        void AddEdge((float x, float y) p, (float x, float y) q)
        {
            long key(float x, float y) => (long)Math.Round(x * 4000) * 100000L + (long)Math.Round(y * 4000);
            var k1 = key(p.x, p.y); var k2 = key(q.x, q.y);
            var k = k1 < k2 ? k1 * 7919L + k2 : k2 * 7919L + k1;
            if (!seen.Add(k)) return;
            var order = Math.Max(0f, Math.Min(1f, ((p.y + q.y) * 0.5f)));                  // from the chin (bottom) upwards
            Segments.Add((p, q, order));
        }

        static List<(int a, int b, int c)> Delaunay(List<(float x, float y)> pts)
        {
            // Bowyer-Watson with a super triangle; small point counts, so the plain version is fine.
            var n = pts.Count;
            var all = new List<(float x, float y)>(pts) { (-10f, -10f), (10f, -10f), (0f, 10f) };
            var tris = new List<(int a, int b, int c)> { (n, n + 1, n + 2) };
            for (var i = 0; i < n; i++)
            {
                var bad = new List<(int a, int b, int c)>();
                foreach (var t in tris) if (InCircle(all[t.a], all[t.b], all[t.c], all[i])) bad.Add(t);
                var edges = new List<(int a, int b)>();
                foreach (var t in bad)
                {
                    foreach (var e in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) })
                    {
                        var shared = false;
                        foreach (var o in bad)
                        {
                            if (o.Equals(t)) continue;
                            if (HasEdge(o, e.Item1, e.Item2)) { shared = true; break; }
                        }
                        if (!shared) edges.Add((e.Item1, e.Item2));
                    }
                }
                tris.RemoveAll(t => bad.Contains(t));
                foreach (var e in edges) tris.Add((e.a, e.b, i));
            }
            tris.RemoveAll(t => t.a >= n || t.b >= n || t.c >= n);
            return tris;
        }

        static bool HasEdge((int a, int b, int c) t, int u, int v) =>
            (t.a == u && t.b == v) || (t.b == u && t.c == v) || (t.c == u && t.a == v) ||
            (t.a == v && t.b == u) || (t.b == v && t.c == u) || (t.c == v && t.a == u);

        static bool InCircle((float x, float y) a, (float x, float y) b, (float x, float y) c, (float x, float y) p)
        {
            double ax = a.x - p.x, ay = a.y - p.y, bx = b.x - p.x, by = b.y - p.y, cx = c.x - p.x, cy = c.y - p.y;
            var det = (ax * ax + ay * ay) * (bx * cy - cx * by) - (bx * bx + by * by) * (ax * cy - cx * ay) + (cx * cx + cy * cy) * (ax * by - bx * ay);
            var orient = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            return orient > 0 ? det > 1e-12 : det < -1e-12;
        }
    }
}
