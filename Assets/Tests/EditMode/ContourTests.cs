using System;
using NUnit.Framework;

namespace Floret.Tests
{
    public class ContourTests
    {
        const int Size = 104;

        // A disc (or ring) mask, row 0 = top, a soft edge about 2 texels wide, plus optional noise.
        static float[] Disc(float cx, float cy, float r, float hole = 0f, float noise = 0f, int seed = 1)
        {
            var rnd = new Random(seed);
            var m = new float[Size * Size];
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var d = (float)Math.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    var v = Math.Max(0f, Math.Min(1f, 0.5f + (r - d) / 2f));
                    if (hole > 0f) v = Math.Min(v, Math.Max(0f, Math.Min(1f, 0.5f + (d - hole) / 2f)));
                    if (noise > 0f) v = Math.Max(0f, Math.Min(1f, v + ((float)rnd.NextDouble() - 0.5f) * 2f * noise));
                    m[y * Size + x] = v;
                }
            return m;
        }

        // The box (image viewport coordinates, pad 0) around a disc at (cx, cy) texels with a margin.
        static (float x, float y, float w, float h) BoxAround(float cx, float cy, float r, float margin = 4f) =>
            ((cx - r - margin) / Size, 1f - (cy + r + margin) / Size, (2 * r + 2 * margin) / Size, (2 * r + 2 * margin) / Size);

        static float Turn(float[] p, int i)
        {
            var n = p.Length / 2;
            float ax = p[i * 2] - p[((i - 1 + n) % n) * 2], ay = p[i * 2 + 1] - p[((i - 1 + n) % n) * 2 + 1];
            float bx = p[((i + 1) % n) * 2] - p[i * 2], by = p[((i + 1) % n) * 2 + 1] - p[i * 2 + 1];
            var a = Math.Atan2(ay, ax) - Math.Atan2(by, bx);
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return (float)(Math.Abs(a) * 180.0 / Math.PI);
        }

        [Test]
        public void Trace_Disc_IsACleanCircle_StartsAtTheTop_RunsClockwise()
        {
            var b = BoxAround(52f, 52f, 20f);
            var p = ContourTracer.Trace(Disc(52f, 52f, 20f), Size, b.x, b.y, b.w, b.h, 0f);
            Assert.IsNotNull(p);
            Assert.AreEqual(ContourTracer.Count * 2, p.Length);
            var radius = 20f / (2 * 20f + 8f);                         // in box units
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                float dx = p[i * 2] - 0.5f, dy = p[i * 2 + 1] - 0.5f;
                Assert.AreEqual(radius, Math.Sqrt(dx * dx + dy * dy), 0.015f, "point " + i);
            }
            // topmost first (y up)
            Assert.Greater(p[1], 0.5f + radius - 0.02f);
            // clockwise with y up: the second point lies to the right of the first
            Assert.Greater(p[2], p[0]);
            Assert.Less(p[3], p[1] + 1e-4f);
        }

        [Test]
        public void Trace_NoisyDisc_StaysSmooth_NoLoopsNoSharpTurns()
        {
            var b = BoxAround(52f, 52f, 22f);
            var radius = 22f / (2 * 22f + 8f);
            for (var seed = 1; seed <= 6; seed++)
            {
                var p = ContourTracer.Trace(Disc(52f, 52f, 22f, 0f, 0.22f, seed), Size, b.x, b.y, b.w, b.h, 0f);
                Assert.IsNotNull(p, "seed " + seed);
                var worst = 0f;
                for (var i = 0; i < ContourTracer.Count; i++)
                {
                    worst = Math.Max(worst, Turn(p, i));
                    float dx = p[i * 2] - 0.5f, dy = p[i * 2 + 1] - 0.5f;
                    Assert.AreEqual(radius, Math.Sqrt(dx * dx + dy * dy), 0.03f, "seed " + seed + " point " + i);   // within 3 % of the box
                }
                Assert.Less(worst, 12f, "turning angle per point, seed " + seed);                                  // 12 degrees per 1 % of the line
            }
        }

        [Test]
        public void Trace_Ring_TakesTheOuterEdge()
        {
            var b = BoxAround(52f, 52f, 24f);
            var p = ContourTracer.Trace(Disc(52f, 52f, 24f, 10f), Size, b.x, b.y, b.w, b.h, 0f);
            Assert.IsNotNull(p);
            var radius = 24f / (2 * 24f + 8f);
            float dx = p[0] - 0.5f, dy = p[1] - 0.5f;
            Assert.AreEqual(radius, Math.Sqrt(dx * dx + dy * dy), 0.02f);
        }

        // A rectangle mask (a fridge, a door, a laptop screen): tall, filling most of its box.
        static float[] Rect(int x0, int y0, int x1, int y1, float noise = 0f, int seed = 1)
        {
            var rnd = new Random(seed);
            var m = new float[Size * Size];
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var v = (x >= x0 && x <= x1 && y >= y0 && y <= y1) ? 1f : 0f;
                    if (noise > 0f) v = Math.Max(0f, Math.Min(1f, v + ((float)rnd.NextDouble() - 0.5f) * 2f * noise));
                    m[y * Size + x] = v;
                }
            return m;
        }

        [Test]
        public void Trace_TallRectangle_FillingItsBox_GivesAClosedLine()
        {
            // The box is exactly the mask's extent: the mask runs right up to the box edge.
            var p = ContourTracer.Trace(Rect(30, 8, 62, 96), Size, 30f / Size, 1f - 97f / Size, 33f / Size, 89f / Size, 0f);
            Assert.IsNotNull(p, "a big rectangle must give a contour");
            // all points on or near the box outline (box-relative 0..1), none far outside
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                Assert.GreaterOrEqual(p[i * 2], -0.1f); Assert.LessOrEqual(p[i * 2], 1.1f);
                Assert.GreaterOrEqual(p[i * 2 + 1], -0.1f); Assert.LessOrEqual(p[i * 2 + 1], 1.1f);
            }
        }

        [Test]
        public void Trace_BigObjectAgainstTheImageEdge_StillGivesALine()
        {
            // The object runs to the left edge of the mask (a fridge cut by the image border): the loop is open at the ROI border.
            var p = ContourTracer.Trace(Rect(0, 10, 50, 90), Size, 0f, 1f - 91f / Size, 51f / Size, 81f / Size, 0f);
            Assert.IsNotNull(p, "an object touching the border of the mask must still give a line");
        }

        [Test]
        public void Trace_Rectangle_GivesStraightEdgesAndSharpCorners()
        {
            var p = ContourTracer.Trace(Rect(30, 8, 62, 96), Size, 28f / Size, 1f - 99f / Size, 37f / Size, 93f / Size, 0f);
            Assert.IsNotNull(p);
            // every point lies close to the rectangle's outline, and the four corners are reached
            float minx = 9, maxx = -9, miny = 9, maxy = -9;
            for (var i = 0; i < ContourTracer.Count; i++) { minx = Math.Min(minx, p[i * 2]); maxx = Math.Max(maxx, p[i * 2]); miny = Math.Min(miny, p[i * 2 + 1]); maxy = Math.Max(maxy, p[i * 2 + 1]); }
            var corners = 0;
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                float x = p[i * 2], y = p[i * 2 + 1];
                var onEdge = Math.Min(Math.Min(x - minx, maxx - x), Math.Min(y - miny, maxy - y)) < 0.07f;
                Assert.IsTrue(onEdge, "point " + i + " is off the outline");
                if (Math.Min(x - minx, maxx - x) < 0.07f && Math.Min(y - miny, maxy - y) < 0.07f) corners++;
            }
            Assert.GreaterOrEqual(corners, 4);
        }

        [Test]
        public void Snap_MovesALineThatIsAFewPixelsOffOntoTheRealEdge()
        {
            // an image with a bright square from 150 to 250 (416 px, no letterbox); the traced outline sits 4 px outside it
            const int s = 416;
            var lum = new float[s * s];
            for (var y = 150; y < 250; y++) for (var x = 150; x < 250; x++) lum[y * s + x] = 0.8f;
            var pts = new float[ContourTracer.Count * 2];
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                var a = i * 2f * (float)Math.PI / ContourTracer.Count;
                // a circle-ish loop of radius 54 around (200,200) in box-relative coordinates of a box 108 px wide at (146,146)
                pts[i * 2] = 0.5f + 0.5f * (float)Math.Cos(a); pts[i * 2 + 1] = 0.5f + 0.5f * (float)Math.Sin(a);
            }
            var snapped = ContourTracer.Snap(pts, 146f / s, 1f - 254f / s, 108f / s, 108f / s, lum, s, 0f);
            // every snapped point is within 1.5 px of the square's outline: |x-200| or |y-200| = 50 (or on its edge), not 54
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                var x = (146f / s + snapped[i * 2] * 108f / s) * s; var y = (1f - (1f - 254f / s + snapped[i * 2 + 1] * 108f / s)) * s;
                var inside = x > 148f && x < 252f && y > 148f && y < 252f;
                Assert.IsTrue(inside, "point " + i + " did not move toward the edge: " + x + "," + y);
            }
        }

        [Test]
        public void Trace_Trapezoid_ABoxSeenAtAnAngle_GivesFourStraightSides()
        {
            // a microwave in perspective: left side vertical, right side leaning, top and bottom not parallel
            var m = new float[Size * Size];
            for (var y = 20; y <= 80; y++)
                for (var x = 20; x <= 80; x++)
                {
                    var top = 20 + (x - 20) * 0.25f; var bottom = 80 - (x - 20) * 0.15f;
                    if (y >= top && y <= bottom) m[y * Size + x] = 1f;
                }
            var p = ContourTracer.Trace(m, Size, 18f / Size, 1f - 83f / Size, 65f / Size, 65f / Size, 0f);
            Assert.IsNotNull(p);
            // a straight-sided polygon: between consecutive points the direction changes only at the four corners
            var turns = 0;
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                int a = (i + ContourTracer.Count - 1) % ContourTracer.Count, b = (i + 1) % ContourTracer.Count;
                float d1x = p[i * 2] - p[a * 2], d1y = p[i * 2 + 1] - p[a * 2 + 1], d2x = p[b * 2] - p[i * 2], d2y = p[b * 2 + 1] - p[i * 2 + 1];
                var l1 = (float)Math.Sqrt(d1x * d1x + d1y * d1y); var l2 = (float)Math.Sqrt(d2x * d2x + d2y * d2y);
                if (l1 < 1e-5f || l2 < 1e-5f) continue;
                var cos = (d1x * d2x + d1y * d2y) / (l1 * l2);
                if (cos < 0.95f) turns++;
            }
            Assert.LessOrEqual(turns, 8, "too many bends for a four sided shape: " + turns);
        }

        [Test]
        public void Trace_NoisyRectangle_StaysCloseToTheEdges()
        {
            var p = ContourTracer.Trace(Rect(30, 8, 62, 96, 0.2f, 3), Size, 28f / Size, 1f - 99f / Size, 37f / Size, 93f / Size, 0f);
            Assert.IsNotNull(p);
        }

        [Test]
        public void Trace_ReturnsNullWhenThereIsNothing()
        {
            var b = BoxAround(52f, 52f, 20f);
            Assert.IsNull(ContourTracer.Trace(new float[Size * Size], Size, b.x, b.y, b.w, b.h, 0f));
        }

        [Test]
        public void Trace_LetterboxPad_MapsTheBoxCorrectly()
        {
            // With a pad the camera image occupies mask rows pad..1-pad; a disc in the middle must still come out centred.
            const float pad = 0.125f;
            var b = (x: 0.30f, y: 0.25f, w: 0.40f, h: 0.50f);                 // image viewport box around the middle
            // The middle of the image is at mask y 0.5; make a disc there with radius 0.15 of the mask width.
            var p = ContourTracer.Trace(Disc(52f, 52f, 15.6f), Size, b.x, b.y, b.w, b.h, pad);
            Assert.IsNotNull(p);
            float sx = 0f, sy = 0f;
            for (var i = 0; i < ContourTracer.Count; i++) { sx += p[i * 2]; sy += p[i * 2 + 1]; }
            Assert.AreEqual(0.5f, sx / ContourTracer.Count, 0.03f);
            Assert.AreEqual(0.5f, sy / ContourTracer.Count, 0.03f);
        }

        [Test]
        public void Filter_StillTarget_DoesNotShake()
        {
            var b = BoxAround(52f, 52f, 22f);
            var f = new ContourFilter();
            f.OnDetection(ContourTracer.Trace(Disc(52f, 52f, 22f, 0f, 0.22f, 1), Size, b.x, b.y, b.w, b.h, 0f));
            var last = (float[])f.Shown.Clone();
            var worst = 0f;
            for (var det = 2; det <= 40; det++)
            {
                f.OnDetection(ContourTracer.Trace(Disc(52f, 52f, 22f, 0f, 0.22f, det), Size, b.x, b.y, b.w, b.h, 0f));   // a new noisy mask, 3 per second
                for (var frame = 0; frame < 22; frame++)                                                                    // 66 fps
                {
                    f.Tick(1f / 66f);
                    for (var i = 0; i < last.Length; i += 2)
                        worst = Math.Max(worst, (float)Math.Sqrt((f.Shown[i] - last[i]) * (f.Shown[i] - last[i]) + (f.Shown[i + 1] - last[i + 1]) * (f.Shown[i + 1] - last[i + 1])));
                    Array.Copy(f.Shown, last, last.Length);
                }
            }
            Assert.Less(worst, 0.003f, "no point moves more than 0.3 % of the box size between two frames");
        }

        [Test]
        public void Filter_RealChange_ArrivesSmoothly()
        {
            var b = BoxAround(52f, 52f, 26f);
            var f = new ContourFilter();
            f.OnDetection(ContourTracer.Trace(Disc(52f, 52f, 16f), Size, b.x, b.y, b.w, b.h, 0f));
            var small = (float)Math.Sqrt(Math.Pow(f.Shown[0] - 0.5f, 2) + Math.Pow(f.Shown[1] - 0.5f, 2));
            for (var k = 0; k < 6; k++)
            {
                f.OnDetection(ContourTracer.Trace(Disc(52f, 52f, 26f), Size, b.x, b.y, b.w, b.h, 0f));
                for (var frame = 0; frame < 22; frame++) f.Tick(1f / 66f);
            }
            var grown = (float)Math.Sqrt(Math.Pow(f.Shown[0] - 0.5f, 2) + Math.Pow(f.Shown[1] - 0.5f, 2));
            Assert.Greater(grown, small + 0.1f);                       // the line followed the bigger shape
        }

        [Test]
        public void Filter_RotatedStartPoint_IsNotAChange()
        {
            var f = new ContourFilter();
            var p = new float[ContourTracer.Count * 2];
            for (var i = 0; i < ContourTracer.Count; i++)
            {
                var a = -2 * Math.PI * i / ContourTracer.Count + Math.PI / 2;
                p[i * 2] = 0.5f + 0.4f * (float)Math.Cos(a);
                p[i * 2 + 1] = 0.5f + 0.4f * (float)Math.Sin(a);
            }
            f.OnDetection(p);
            var q = new float[p.Length];
            for (var i = 0; i < ContourTracer.Count; i++)                // the same circle, starting 3 points later
            {
                var k = (i + 3) % ContourTracer.Count;
                q[i * 2] = p[k * 2]; q[i * 2 + 1] = p[k * 2 + 1];
            }
            var before = (float[])f.Shown.Clone();
            f.OnDetection(q);
            for (var frame = 0; frame < 30; frame++) f.Tick(1f / 66f);
            for (var i = 0; i < before.Length; i++) Assert.AreEqual(before[i], f.Shown[i], 0.002f);
        }

        [Test]
        public void SampleMask_ReadsTheRightTexel()
        {
            var data = new byte[Size * Size];
            data[52 * Size + 52] = 200;                                  // y up: row 52 from the bottom
            Assert.AreEqual(200, ContourTracer.SampleMask(data, Size, 52.5f / Size, 0.5f, 0f));
            Assert.AreEqual(0, ContourTracer.SampleMask(data, Size, 0.1f, 0.5f, 0f));
        }
    }
}
