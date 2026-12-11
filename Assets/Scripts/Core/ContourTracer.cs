using System;
using System.Collections.Generic;

namespace Floret
{
    /// <summary>
    /// Turns a segmentation mask into one smooth closed line (the outline of a target) and keeps that line steady over time.
    /// Steps: blur the mask a little, marching squares at level 0.5 (sub-texel precision), keep the loop that holds the centre
    /// of the box (or the biggest), Chaikin smoothing, resample to Count points at equal spacing, start at the topmost point
    /// and go clockwise. Points are in box-relative coordinates (x 0..1 left to right, y 0..1 bottom to top). Pure logic.
    /// </summary>
    public static class ContourTracer
    {
        public const int Count = 96;

        /// <param name="mask">size x size values 0..1; row 0 is the TOP of the model input (y down), as the model gives them.</param>
        /// <param name="pad">Letterbox bar: the camera image occupies mask y from pad to 1 - pad.</param>
        /// <param name="box">The target's box in image viewport coordinates (x, y up, width, height).</param>
        public static float[] Trace(float[] mask, int size, float boxX, float boxY, float boxW, float boxH, float pad, int blurPasses = 2, int smoothing = 3, float level = 0.5f)
        {
            if (mask == null || mask.Length < size * size || boxW <= 0f || boxH <= 0f) return null;
            var scale = 1f - 2f * pad;

            // The box in mask texel coordinates (x right, y DOWN), with a margin.
            float tx0 = boxX * size, tx1 = (boxX + boxW) * size;
            float ty0 = (1f - (pad + (boxY + boxH) * scale)) * size, ty1 = (1f - (pad + boxY * scale)) * size;   // top, bottom
            var m = 3;
            int x0 = Math.Max(0, (int)Math.Floor(tx0) - m), x1 = Math.Min(size - 1, (int)Math.Ceiling(tx1) + m);
            int y0 = Math.Max(0, (int)Math.Floor(ty0) - m), y1 = Math.Min(size - 1, (int)Math.Ceiling(ty1) + m);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (w < 4 || h < 4) return null;

            // Region of the mask with a 3x3 blur (twice: about a Gaussian of sigma 1 texel) so the staircase is gone.
            var a = new float[w * h];
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++) a[j * w + i] = mask[(y0 + j) * size + (x0 + i)];
            for (var bp = 0; bp < blurPasses; bp++) a = Blur(a, w, h);

            var loops = MarchingSquares(a, w, h, level);
            if (loops.Count == 0) return null;

            // The loop that holds the centre of the box, else the biggest one.
            float cx = (tx0 + tx1) * 0.5f - x0 - 0.5f, cy = (ty0 + ty1) * 0.5f - y0 - 0.5f;
            List<(float x, float y)> best = null;
            var bestArea = 0f;
            foreach (var loop in loops)
            {
                var area = Math.Abs(SignedArea(loop));
                if (area < 6f) continue;                       // under 6 texels: noise
                var holds = Contains(loop, cx, cy);
                var score = area * (holds ? 1000f : 1f);
                if (score > bestArea) { bestArea = score; best = loop; }
            }
            if (best == null) return null;

            var poly = FitPolygon(best, PolygonTolerance, MaxPolygonCorners) ?? FitQuad(best);
            if (poly != null) best = SubdividePolygon(poly, Count);    // a fridge, a door, a screen: straight edges and sharp corners, like a wireframe
            else
            {
                best = Chaikin(best, smoothing > 1 ? 2 : 1);
                best = Resample(best, Count);
                best = Laplacian(best, smoothing);                 // a little more smoothing: a noisy mask must not make corners
            }

            // To box-relative coordinates, start at the topmost point, clockwise (y up).
            var pts = new float[Count * 2];
            for (var k = 0; k < Count; k++)
            {
                var px = best[k].x + x0 + 0.5f;                  // texel coordinates of the full mask
                var py = best[k].y + y0 + 0.5f;
                var vx = px / size;
                var vy = ((1f - py / size) - pad) / scale;
                pts[k * 2] = (vx - boxX) / boxW;
                pts[k * 2 + 1] = (vy - boxY) / boxH;
            }
            return StartAtTopClockwise(pts);
        }

        /// <summary>
        /// Edge snapping: the mask is only 104 x 104, so its outline is a few pixels off the real edge. Each point is moved along its normal
        /// to the strongest luminance edge of the camera image within radius pixels; the moves are smoothed along the line so one noisy
        /// pixel cannot make a spike. lum is size x size, row 0 at the top; pts are box-relative (y up) as Trace returns them.
        /// </summary>
        public static float[] Snap(float[] pts, float boxX, float boxY, float boxW, float boxH, float[] lum, int size, float pad, float radius = 7f, float minEdge = 0.035f)
        {
            if (pts == null || lum == null || lum.Length < size * size) return pts;
            var n = pts.Length / 2;
            var scale = 1f - 2f * pad;
            var px = new float[n]; var py = new float[n];
            for (var i = 0; i < n; i++)
            {
                var vx = boxX + pts[i * 2] * boxW; var vy = boxY + pts[i * 2 + 1] * boxH;
                px[i] = vx * size; py[i] = (1f - (pad + vy * scale)) * size;   // image pixels, y down
            }
            var move = new float[n];
            for (var i = 0; i < n; i++)
            {
                float tx = px[(i + 2) % n] - px[(i + n - 2) % n], ty = py[(i + 2) % n] - py[(i + n - 2) % n];
                var tl = (float)Math.Sqrt(tx * tx + ty * ty); if (tl < 1e-4f) continue;
                float nx = -ty / tl, ny = tx / tl;
                var best = 0f; var bestScore = minEdge;
                for (var o = -radius; o <= radius; o += 0.5f)
                {
                    var x = px[i] + nx * o; var y = py[i] + ny * o;
                    var g = Math.Abs(Lum(lum, size, x + nx, y + ny) - Lum(lum, size, x - nx, y - ny)) * 0.5f;   // derivative along the normal
                    var score = g * (1f - 0.45f * Math.Abs(o) / radius);                                        // the nearer edge wins ties
                    if (score > bestScore) { bestScore = score; best = o; }
                }
                move[i] = best;
            }
            // Smooth the moves along the line: median of 5, then a box of 3.
            var med = new float[n]; var tmp = new float[5];
            for (var i = 0; i < n; i++)
            {
                for (var k = 0; k < 5; k++) tmp[k] = move[(i + k - 2 + n) % n];
                Array.Sort(tmp); med[i] = tmp[2];
            }
            var res = new float[pts.Length];
            for (var i = 0; i < n; i++)
            {
                var d = (med[(i + n - 1) % n] + med[i] + med[(i + 1) % n]) / 3f;
                float tx = px[(i + 2) % n] - px[(i + n - 2) % n], ty = py[(i + 2) % n] - py[(i + n - 2) % n];
                var tl = Math.Max(1e-4f, (float)Math.Sqrt(tx * tx + ty * ty));
                var x = px[i] + -ty / tl * d; var y = py[i] + tx / tl * d;
                var vx = x / size; var vy = ((1f - y / size) - pad) / scale;
                res[i * 2] = (vx - boxX) / boxW; res[i * 2 + 1] = (vy - boxY) / boxH;
            }
            return res;
        }

        static float Lum(float[] l, int size, float x, float y)
        {
            x = Math.Max(0f, Math.Min(size - 1.001f, x)); y = Math.Max(0f, Math.Min(size - 1.001f, y));
            int x0 = (int)x, y0 = (int)y; float fx = x - x0, fy = y - y0;
            var a = l[y0 * size + x0] * (1 - fx) + l[y0 * size + x0 + 1] * fx;
            var b = l[(y0 + 1) * size + x0] * (1 - fx) + l[(y0 + 1) * size + x0 + 1] * fx;
            return a * (1 - fy) + b * fy;
        }

        /// <summary>
        /// A box seen at an angle (a microwave, an oven door, a fridge in perspective) is a four to six cornered shape whose sides are not
        /// parallel. Looser fit: few corners and the polygon covers the loop almost exactly (a disc, a person or a chair do not pass).
        /// </summary>
        public static List<(float x, float y)> FitQuad(List<(float x, float y)> loop)
        {
            var area = Math.Abs(SignedArea(loop));
            if (area < 120f) return null;
            var tol = Math.Max(2.2f, 0.045f * (float)Math.Sqrt(area));
            var poly = FitPolygon(loop, tol, 6, false);
            if (poly == null || poly.Count < 4) return null;
            var pa = Math.Abs(SignedArea(poly));
            return pa >= 0.93f * area && pa <= 1.07f * area ? poly : null;
        }

        const float PolygonTolerance = 1.6f;   // mask texels
        const int MaxPolygonCorners = 16;

        /// <summary>Douglas-Peucker on a closed loop; returns the corners when few are enough (a box-like object), else null.</summary>
        public static List<(float x, float y)> FitPolygon(List<(float x, float y)> loop, float tol, int maxCorners, bool requireAligned = true)
        {
            var n = loop.Count;
            if (n < 8) return null;
            // anchor: the point farthest from point 0, then split the loop in two open chains
            var far = 0; var fd = -1f;
            for (var i = 1; i < n; i++)
            {
                var dx = loop[i].x - loop[0].x; var dy = loop[i].y - loop[0].y;
                var d = dx * dx + dy * dy; if (d > fd) { fd = d; far = i; }
            }
            var keep = new bool[n]; keep[0] = true; keep[far] = true;
            Simplify(loop, 0, far, tol, keep);
            Simplify(loop, far, n, tol, keep);
            var res = new List<(float x, float y)>();
            for (var i = 0; i < n; i++) if (keep[i]) res.Add(loop[i]);
            if (res.Count < 3 || res.Count > maxCorners) return null;
            if (!requireAligned) return res;
            // box-like only: nearly all of the length runs parallel or perpendicular to the longest edge (a disc cut into an octagon does not)
            float longest = -1f, ang = 0f, total = 0f;
            for (var i = 0; i < res.Count; i++)
            {
                var a = res[i]; var b = res[(i + 1) % res.Count];
                var l = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)); total += l;
                if (l > longest) { longest = l; ang = (float)Math.Atan2(b.y - a.y, b.x - a.x); }
            }
            var aligned = 0f;
            for (var i = 0; i < res.Count; i++)
            {
                var a = res[i]; var b = res[(i + 1) % res.Count];
                var l = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
                var d = Math.Abs(Math.Atan2(b.y - a.y, b.x - a.x) - ang) % (Math.PI / 2);
                d = Math.Min(d, Math.PI / 2 - d);
                if (d < 12 * Math.PI / 180) aligned += l;
            }
            return aligned >= 0.85f * total ? res : null;
        }

        static void Simplify(List<(float x, float y)> p, int a, int b, float tol, bool[] keep)
        {
            var n = p.Count;
            var pa = p[a % n]; var pb = p[b % n];
            float dx = pb.x - pa.x, dy = pb.y - pa.y;
            var len = (float)Math.Sqrt(dx * dx + dy * dy);
            var worst = -1f; var wi = -1;
            for (var i = a + 1; i < b; i++)
            {
                var q = p[i % n];
                var d = len < 1e-6f ? (float)Math.Sqrt((q.x - pa.x) * (q.x - pa.x) + (q.y - pa.y) * (q.y - pa.y))
                                    : Math.Abs((q.x - pa.x) * dy - (q.y - pa.y) * dx) / len;
                if (d > worst) { worst = d; wi = i; }
            }
            if (wi < 0 || worst <= tol) return;
            keep[wi % n] = true;
            Simplify(p, a, wi, tol, keep);
            Simplify(p, wi, b, tol, keep);
        }

        /// <summary>Spreads exactly count points over the polygon's edges (corners included), by edge length.</summary>
        static List<(float x, float y)> SubdividePolygon(List<(float x, float y)> poly, int count)
        {
            var n = poly.Count;
            var len = new float[n]; var total = 0f;
            for (var i = 0; i < n; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % n];
                len[i] = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)); total += len[i];
            }
            var alloc = new int[n]; var used = 0;
            var frac = new float[n];
            for (var i = 0; i < n; i++)
            {
                var want = len[i] / Math.Max(1e-6f, total) * count;
                alloc[i] = Math.Max(1, (int)want); frac[i] = want - (int)want; used += alloc[i];
            }
            while (used < count) { var k = 0; for (var i = 1; i < n; i++) if (frac[i] > frac[k]) k = i; alloc[k]++; frac[k] = -1f; used++; if (frac.Length > 0 && used < count && Array.TrueForAll(frac, f => f < 0f)) for (var i = 0; i < n; i++) frac[i] = len[i]; }
            while (used > count) { var k = 0; for (var i = 1; i < n; i++) if (alloc[i] > alloc[k]) k = i; if (alloc[k] <= 1) break; alloc[k]--; used--; }
            var res = new List<(float x, float y)>(count);
            for (var i = 0; i < n; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % n];
                for (var j = 0; j < alloc[i]; j++) { var f = j / (float)alloc[i]; res.Add((a.x + (b.x - a.x) * f, a.y + (b.y - a.y) * f)); }
            }
            return res;
        }

        static float[] Blur(float[] src, int w, int h)
        {
            var dst = new float[src.Length];
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                {
                    float s = 0f, n = 0f;
                    for (var dj = -1; dj <= 1; dj++)
                        for (var di = -1; di <= 1; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            if (ii < 0 || jj < 0 || ii >= w || jj >= h) continue;
                            var wt = (di == 0 ? 2f : 1f) * (dj == 0 ? 2f : 1f);
                            s += src[jj * w + ii] * wt; n += wt;
                        }
                    dst[j * w + i] = s / n;
                }
            return dst;
        }

        // ---- marching squares ----------------------------------------------------------------------------------------

        // Crossing points sit on grid edges: horizontal edge (i, j)-(i+1, j) has key 2 * (j * w + i), vertical edge
        // (i, j)-(i, j+1) has key 2 * (j * w + i) + 1. Every crossing joins exactly two segments in a closed loop.
        static List<List<(float x, float y)>> MarchingSquares(float[] a, int w, int h, float level)
        {
            var link = new Dictionary<int, int[]>();
            var pos = new Dictionary<int, (float x, float y)>();

            int HKey(int i, int j) => 2 * (j * w + i);
            int VKey(int i, int j) => 2 * (j * w + i) + 1;
            (float x, float y) HPos(int i, int j) { var t = (level - a[j * w + i]) / (a[j * w + i + 1] - a[j * w + i]); return (i + t, j); }
            (float x, float y) VPos(int i, int j) { var t = (level - a[j * w + i]) / (a[(j + 1) * w + i] - a[j * w + i]); return (i, j + t); }

            void Join(int k1, int k2)
            {
                if (!link.TryGetValue(k1, out var l1)) link[k1] = l1 = new[] { -1, -1 };
                if (!link.TryGetValue(k2, out var l2)) link[k2] = l2 = new[] { -1, -1 };
                if (l1[0] < 0) l1[0] = k2; else l1[1] = k2;
                if (l2[0] < 0) l2[0] = k1; else l2[1] = k1;
            }

            for (var j = 0; j < h - 1; j++)
                for (var i = 0; i < w - 1; i++)
                {
                    float v00 = a[j * w + i], v10 = a[j * w + i + 1], v01 = a[(j + 1) * w + i], v11 = a[(j + 1) * w + i + 1];
                    var c = (v00 >= level ? 1 : 0) | (v10 >= level ? 2 : 0) | (v11 >= level ? 4 : 0) | (v01 >= level ? 8 : 0);
                    if (c == 0 || c == 15) continue;
                    // Edges of the cell: top = H(i, j), bottom = H(i, j+1), left = V(i, j), right = V(i+1, j).
                    int top = HKey(i, j), bottom = HKey(i, j + 1), left = VKey(i, j), right = VKey(i + 1, j);
                    if (!pos.ContainsKey(top) && ((v00 >= level) != (v10 >= level))) pos[top] = HPos(i, j);
                    if (!pos.ContainsKey(bottom) && ((v01 >= level) != (v11 >= level))) pos[bottom] = HPos(i, j + 1);
                    if (!pos.ContainsKey(left) && ((v00 >= level) != (v01 >= level))) pos[left] = VPos(i, j);
                    if (!pos.ContainsKey(right) && ((v10 >= level) != (v11 >= level))) pos[right] = VPos(i + 1, j);
                    switch (c)
                    {
                        case 1: case 14: Join(left, top); break;
                        case 2: case 13: Join(top, right); break;
                        case 3: case 12: Join(left, right); break;
                        case 4: case 11: Join(right, bottom); break;
                        case 6: case 9: Join(top, bottom); break;
                        case 7: case 8: Join(left, bottom); break;
                        case 5: case 10:
                            {
                                var centre = (v00 + v10 + v01 + v11) * 0.25f >= level;
                                if ((c == 5) == centre) { Join(left, top); Join(right, bottom); }
                                else { Join(top, right); Join(left, bottom); }
                                break;
                            }
                    }
                }

            var loops = new List<List<(float x, float y)>>();
            var seen = new HashSet<int>();
            foreach (var start in link.Keys)
            {
                if (seen.Contains(start)) continue;
                var loop = new List<(float x, float y)>();
                int prev = -1, cur = start;
                var guard = 0;
                while (guard++ < 100000)
                {
                    seen.Add(cur);
                    if (pos.TryGetValue(cur, out var p)) loop.Add(p);
                    var nb = link[cur];
                    var next = nb[0] != prev && nb[0] >= 0 ? nb[0] : nb[1];
                    if (nb[0] == nb[1]) next = nb[0];
                    if (next < 0 || next == start) break;
                    if (seen.Contains(next) && next != start) break;
                    prev = cur; cur = next;
                }
                if (loop.Count >= 6) loops.Add(loop);
            }
            return loops;
        }

        // ---- polyline helpers ---------------------------------------------------------------------------------------

        public static float SignedArea(List<(float x, float y)> p)
        {
            var s = 0f;
            for (var i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                s += a.x * b.y - b.x * a.y;
            }
            return s * 0.5f;
        }

        static bool Contains(List<(float x, float y)> p, float x, float y)
        {
            var inside = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            return inside;
        }

        static List<(float x, float y)> Chaikin(List<(float x, float y)> p, int rounds)
        {
            for (var r = 0; r < rounds; r++)
            {
                var q = new List<(float x, float y)>(p.Count * 2);
                for (var i = 0; i < p.Count; i++)
                {
                    var a = p[i]; var b = p[(i + 1) % p.Count];
                    q.Add((0.75f * a.x + 0.25f * b.x, 0.75f * a.y + 0.25f * b.y));
                    q.Add((0.25f * a.x + 0.75f * b.x, 0.25f * a.y + 0.75f * b.y));
                }
                p = q;
            }
            return p;
        }

        static List<(float x, float y)> Laplacian(List<(float x, float y)> p, int passes)
        {
            for (var r = 0; r < passes; r++)
            {
                var q = new List<(float x, float y)>(p.Count);
                for (var i = 0; i < p.Count; i++)
                {
                    var a = p[(i - 1 + p.Count) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count];
                    q.Add(((a.x + 2f * b.x + c.x) * 0.25f, (a.y + 2f * b.y + c.y) * 0.25f));
                }
                p = q;
            }
            return p;
        }

        static List<(float x, float y)> Resample(List<(float x, float y)> p, int count)
        {
            var len = new float[p.Count + 1];
            for (var i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                len[i + 1] = len[i] + (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
            }
            var total = len[p.Count];
            var res = new List<(float x, float y)>(count);
            var seg = 0;
            for (var k = 0; k < count; k++)
            {
                var d = total * k / count;
                while (seg < p.Count - 1 && len[seg + 1] < d) seg++;
                var a = p[seg]; var b = p[(seg + 1) % p.Count];
                var span = Math.Max(1e-6f, len[seg + 1] - len[seg]);
                var f = (d - len[seg]) / span;
                res.Add((a.x + (b.x - a.x) * f, a.y + (b.y - a.y) * f));
            }
            return res;
        }

        /// <summary>Rotates the points so index 0 is the topmost (largest y) and the order runs clockwise with y up.</summary>
        public static float[] StartAtTopClockwise(float[] pts)
        {
            var n = pts.Length / 2;
            var top = 0;
            for (var i = 1; i < n; i++) if (pts[i * 2 + 1] > pts[top * 2 + 1]) top = i;
            var area = 0f;
            for (var i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                area += pts[i * 2] * pts[j * 2 + 1] - pts[j * 2] * pts[i * 2 + 1];
            }
            var clockwise = area < 0f;                              // with y up, a negative signed area is clockwise
            var res = new float[pts.Length];
            for (var k = 0; k < n; k++)
            {
                var src = clockwise ? (top + k) % n : ((top - k) % n + n) % n;
                res[k * 2] = pts[src * 2];
                res[k * 2 + 1] = pts[src * 2 + 1];
            }
            return res;
        }

        /// <summary>The mask value at an image viewport position (vx, vy up) of a mask stored y up as bytes (0..255).</summary>
        public static byte SampleMask(byte[] data, int size, float vx, float vy, float pad)
        {
            var v = pad + vy * (1f - 2f * pad);
            int col = (int)(vx * size), row = (int)(v * size);
            if (col < 0 || row < 0 || col >= size || row >= size) return 0;
            return data[row * size + col];
        }
    }

    /// <summary>
    /// Keeps a target's outline steady: a new detection moves the line only if it differs by more than a dead zone, and then
    /// only half way; every frame the shown line eases towards the target line with a response time. So the noise of a
    /// still object never reaches the screen, and a real change of shape arrives smoothly. Pure logic.
    /// </summary>
    public sealed class ContourFilter
    {
        public const float DeadZone = 0.01f;         // of the box size
        public const float Blend = 0.5f;
        public const float ResponseSeconds = 0.15f;
        const int MaxShift = 8;

        float[] target, shown;

        public bool Has => shown != null;
        public int Count => shown != null ? shown.Length / 2 : 0;
        /// <summary>The line being drawn: x, y pairs, box-relative, topmost point first, clockwise.</summary>
        public float[] Shown => shown;

        public void Clear() { target = shown = null; }

        /// <summary>Takes a finer line at once (no blending with the coarse one).</summary>
        public void Replace(float[] pts)
        {
            if (pts == null || pts.Length != ContourTracer.Count * 2) return;
            target = (float[])pts.Clone();
            shown = (float[])pts.Clone();
        }

        public void OnDetection(float[] pts)
        {
            if (pts == null || pts.Length != ContourTracer.Count * 2) return;
            if (target == null)
            {
                target = (float[])pts.Clone();
                shown = (float[])pts.Clone();
                return;
            }
            // The topmost point can jump between two bumps: find the rotation of the new line that matches the old one best.
            var n = pts.Length / 2;
            var bestShift = 0;
            var bestSum = float.MaxValue;
            for (var s = -MaxShift; s <= MaxShift; s++)
            {
                var sum = 0f;
                for (var i = 0; i < n; i++)
                {
                    var k = ((i + s) % n + n) % n;
                    float dx = pts[k * 2] - target[i * 2], dy = pts[k * 2 + 1] - target[i * 2 + 1];
                    sum += (float)Math.Sqrt(dx * dx + dy * dy);
                }
                if (sum < bestSum) { bestSum = sum; bestShift = s; }
            }
            var mean = bestSum / n;
            if (mean < DeadZone) return;                              // noise: keep the line
            for (var i = 0; i < n; i++)
            {
                var k = ((i + bestShift) % n + n) % n;
                target[i * 2] += (pts[k * 2] - target[i * 2]) * Blend;
                target[i * 2 + 1] += (pts[k * 2 + 1] - target[i * 2 + 1]) * Blend;
            }
        }

        public void Tick(float dt)
        {
            if (shown == null) return;
            var f = 1f - (float)Math.Exp(-dt / ResponseSeconds);
            for (var i = 0; i < shown.Length; i++) shown[i] += (target[i] - shown[i]) * f;
        }
    }
}
