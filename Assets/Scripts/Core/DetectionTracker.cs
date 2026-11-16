using System.Collections.Generic;

namespace Floret
{
    /// <summary>A detected box in image viewport coordinates (0..1, y up) with a steady id across updates.</summary>
    public readonly struct TrackedBox
    {
        public readonly int Id;
        public readonly float X, Y, W, H;
        public readonly float Score;

        public TrackedBox(int id, float x, float y, float w, float h, float score)
        {
            Id = id; X = x; Y = y; W = w; H = h; Score = score;
        }
    }

    /// <summary>
    /// Keeps the same id on a box between detection updates (greedy match by overlap), so labels like
    /// "TARGET 001" stay with the same person. Pure logic, no engine types, so it can be unit tested.
    /// </summary>
    public class DetectionTracker
    {
        readonly float minOverlap;
        readonly int maxMissed;
        readonly List<TrackedBox> tracks = new List<TrackedBox>();
        // People seen recently but not in the latest update; kept briefly so a one-frame miss keeps the same id.
        readonly List<(TrackedBox box, int missed)> lost = new List<(TrackedBox, int)>();
        int nextId = 1;

        public DetectionTracker(float minOverlap = 0.3f, int maxMissed = 4)
        {
            this.minOverlap = minOverlap;
            this.maxMissed = maxMissed;
        }

        public IReadOnlyList<TrackedBox> Tracks => tracks;

        public static float Overlap(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh)
        {
            var ix = System.Math.Min(ax + aw, bx + bw) - System.Math.Max(ax, bx);
            var iy = System.Math.Min(ay + ah, by + bh) - System.Math.Max(ay, by);
            if (ix <= 0f || iy <= 0f) return 0f;
            var inter = ix * iy;
            var union = aw * ah + bw * bh - inter;
            return union <= 0f ? 0f : inter / union;
        }

        /// <summary>Replaces the tracks with the new detections (x, y, w, h, score), reusing ids where boxes overlap.</summary>
        public IReadOnlyList<TrackedBox> Update(IList<(float x, float y, float w, float h, float score)> detections)
        {
            var old = new List<TrackedBox>(tracks);
            var oldMissed = new List<int>();
            foreach (var _ in old) oldMissed.Add(0);
            foreach (var l in lost) { old.Add(l.box); oldMissed.Add(l.missed); }
            tracks.Clear();
            lost.Clear();

            // All old/new pairs by overlap, best first.
            var pairs = new List<(float overlap, int o, int n)>();
            for (var o = 0; o < old.Count; o++)
                for (var n = 0; n < detections.Count; n++)
                {
                    var d = detections[n];
                    var ov = Overlap(old[o].X, old[o].Y, old[o].W, old[o].H, d.x, d.y, d.w, d.h);
                    if (ov >= minOverlap) pairs.Add((ov, o, n));
                }
            pairs.Sort((a, b) => b.overlap.CompareTo(a.overlap));

            var ids = new int[detections.Count];
            var oldUsed = new bool[old.Count];
            foreach (var p in pairs)
            {
                if (oldUsed[p.o] || ids[p.n] != 0) continue;
                oldUsed[p.o] = true;
                ids[p.n] = old[p.o].Id;
            }

            for (var n = 0; n < detections.Count; n++)
            {
                var d = detections[n];
                var id = ids[n] != 0 ? ids[n] : nextId++;
                tracks.Add(new TrackedBox(id, d.x, d.y, d.w, d.h, d.score));
            }

            for (var o = 0; o < old.Count; o++)
                if (!oldUsed[o] && oldMissed[o] < maxMissed) lost.Add((old[o], oldMissed[o] + 1));
            return tracks;
        }
    }
}
