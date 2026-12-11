using System;
using System.Collections.Generic;

namespace Floret
{
    /// <summary>
    /// Scans the detected targets (objects, people, animals) one after another, like the reference clip: the target
    /// nearest the screen centre first, then the nearest unscanned one, so the scan spreads outward from the centre. A
    /// target gets its own scan duration, then sits out a cooldown; after MaxPerPass targets in a row the scan rests for
    /// one cooldown. A target that is gone for LostSeconds is dropped and the scan moves on. Pure logic, so it can be
    /// unit tested.
    /// </summary>
    public sealed class ScanQueue
    {
        public const float ScanSeconds = 2.4f;     // default duration of an object scan
        public const float CooldownSeconds = 6f;
        public const float LostSeconds = 0.5f;
        public const int MaxPerPass = 8;

        readonly Dictionary<int, float> cooldown = new Dictionary<int, float>();
        readonly List<int> expired = new List<int>();
        float lost, rest;
        int passCount;

        /// <summary>Id of the target being scanned now, 0 when idle.</summary>
        public int Current { get; private set; }
        /// <summary>Seconds since the current scan started.</summary>
        public float ScanTime { get; private set; }
        /// <summary>How long the current scan lasts.</summary>
        public float Duration { get; private set; } = ScanSeconds;
        /// <summary>While set, the current scan is never dropped when its target is lost (the head analysis runs on a frozen picture).</summary>
        public bool Lock { get; set; }
        /// <summary>Optional: higher numbers are scanned first (people and animals, then big objects); ties go to the one nearest the centre.</summary>
        public Func<int, int> PriorityOf { get; set; }

        /// <summary>
        /// `targets` holds (id, x, y, seconds): each live target's centre relative to the screen centre in any consistent
        /// unit, and how long its scan lasts. Ids must be unique across kinds of target.
        /// </summary>
        public void Update(float dt, IList<(int id, float x, float y, float seconds)> targets)
        {
            expired.Clear();
            foreach (var k in cooldown.Keys) expired.Add(k);
            foreach (var k in expired)
            {
                var left = cooldown[k] - dt;
                if (left <= 0f) cooldown.Remove(k); else cooldown[k] = left;
            }
            if (rest > 0f) rest -= dt;

            if (Current != 0)
            {
                var found = false;
                for (var i = 0; i < targets.Count; i++)
                    if (targets[i].id == Current) { found = true; break; }
                lost = found || Lock ? 0f : lost + dt;
                ScanTime += dt;
                if (lost >= LostSeconds) Finish(false);
                else if (ScanTime >= Duration) Finish(true);
            }

            if (Current == 0 && rest <= 0f) Start(targets);
        }

        void Finish(bool completed)
        {
            if (completed)
            {
                cooldown[Current] = CooldownSeconds;
                if (++passCount >= MaxPerPass) { rest = CooldownSeconds; passCount = 0; }
            }
            Current = 0;
            ScanTime = 0f;
            lost = 0f;
        }

        void Start(IList<(int id, float x, float y, float seconds)> targets)
        {
            var best = -1;
            var bestD = float.MaxValue;
            var bestP = int.MinValue;
            for (var i = 0; i < targets.Count; i++)
            {
                if (cooldown.ContainsKey(targets[i].id)) continue;
                var p = PriorityOf != null ? PriorityOf(targets[i].id) : 0;          // people and animals first, then big things
                var d = targets[i].x * targets[i].x + targets[i].y * targets[i].y;   // distance from the screen centre
                if (p > bestP || (p == bestP && d < bestD)) { bestP = p; bestD = d; best = i; }
            }
            if (best < 0) { passCount = 0; return; }   // nothing left: the next pass starts from the centre again
            Current = targets[best].id;
            Duration = targets[best].seconds > 0f ? targets[best].seconds : ScanSeconds;
            ScanTime = 0f;
            lost = 0f;
        }
    }

    /// <summary>
    /// Names and numbers for the scan of an object (see the reference clip: "VISUAL: MODEL 956 HARLEY-DAVIDSON",
    /// ANALYSIS table, "ASSESS: SUITABLE") and the order in which they appear. The same id always gives the same text.
    /// </summary>
    public static class ObjectScan
    {
        // Seconds into the scan at which each part starts.
        public const float CounterAt = 0f, LabelAt = 0.1f, TableAt = 1.0f, AssessAt = 1.7f;
        public const float LabelSeconds = 0.9f, TableSeconds = 0.6f;
        // The outline is traced like a pen drawing it (visible, 0.8 s), held briefly, then fades; the clip shows it for well under a second.
        public const float OutlineAt = 0.2f, DrawSeconds = 0.8f, HoldSeconds = 0.35f, OutlineFadeSeconds = 0.25f;

        /// <summary>0..1 how much of the outline is drawn (reveal angle), 0 before the flash.</summary>
        public static float OutlineProgress(float scanTime) => Math.Max(0f, Math.Min(1f, (scanTime - OutlineAt) / DrawSeconds));

        /// <summary>0..1 opacity of the outline: 0 before and after the flash.</summary>
        public static float OutlineAlpha(float scanTime)
        {
            var t = scanTime - OutlineAt;
            if (t < 0f) return 0f;
            var end = DrawSeconds + HoldSeconds;
            if (t <= end) return 1f;
            return Math.Max(0f, 1f - (t - end) / OutlineFadeSeconds);
        }

        public static readonly string[] TableLabels = { "VEHI", "SIZE", "TSPD", "HPWR", "CODE", "RNGE" };

        static readonly string[] Coco =
        {
            "PERSON", "BICYCLE", "CAR", "MOTORCYCLE", "AIRPLANE", "BUS", "TRAIN", "TRUCK", "BOAT", "TRAFFIC LIGHT",
            "FIRE HYDRANT", "STOP SIGN", "PARKING METER", "BENCH", "BIRD", "CAT", "DOG", "HORSE", "SHEEP", "COW",
            "ELEPHANT", "BEAR", "ZEBRA", "GIRAFFE", "BACKPACK", "UMBRELLA", "HANDBAG", "TIE", "SUITCASE", "FRISBEE",
            "SKIS", "SNOWBOARD", "SPORTS BALL", "KITE", "BASEBALL BAT", "BASEBALL GLOVE", "SKATEBOARD", "SURFBOARD",
            "TENNIS RACKET", "BOTTLE", "WINE GLASS", "CUP", "FORK", "KNIFE", "SPOON", "BOWL", "BANANA", "APPLE",
            "SANDWICH", "ORANGE", "BROCCOLI", "CARROT", "HOT DOG", "PIZZA", "DONUT", "CAKE", "CHAIR", "COUCH",
            "POTTED PLANT", "BED", "DINING TABLE", "TOILET", "TV", "LAPTOP", "MOUSE", "REMOTE", "KEYBOARD",
            "CELL PHONE", "MICROWAVE", "OVEN", "TOASTER", "SINK", "REFRIGERATOR", "BOOK", "CLOCK", "VASE",
            "SCISSORS", "TEDDY BEAR", "HAIR DRIER", "TOOTHBRUSH"
        };

        /// <summary>Clip-style name for a COCO class id: a few vehicles get the clip's make and model, the rest their class name.</summary>
        public static string Name(int classId)
        {
            switch (classId)
            {
                case 3: return "HARLEY-DAVIDSON";
                case 2: return "PLYMOUTH SEDAN";
                case 1: return "BMX FREESTYLE";
                case 5: case 7: return "FREIGHT VEHICLE";
            }
            if (classId >= 1000) return "UNIDENTIFIED OBJECT";      // found by the class-agnostic model
            return classId >= 0 && classId < Coco.Length ? Coco[classId] : "UNKNOWN";
        }

        public static int ModelNumber(int id) => 100 + new Random(id * 6151 + 5).Next(900);

        public static string Label(int id, int classId) => "VISUAL:\nMODEL " + ModelNumber(id) + "\n" + Name(classId);

        /// <summary>ANALYSIS table rows, e.g. "359 VEHI   65378"; stable per id.</summary>
        public static string[] Table(int id)
        {
            var r = new Random(id * 7919 + 41);
            var rows = new string[TableLabels.Length];
            for (var i = 0; i < rows.Length; i++)
                rows[i] = (100 + r.Next(900)) + " " + TableLabels[i] + "  " + (10000 + r.Next(90000));
            return rows;
        }

        /// <summary>The counter next to SCAN LEVEL: climbs while the scan runs, ends on a value fixed per id.</summary>
        public static int ScanLevel(int id, float scanTime)
        {
            var end = 200 + new Random(id * 31 + 7).Next(700);
            var f = Math.Max(0f, Math.Min(1f, scanTime / AssessAt));
            return (int)(end * f);
        }

        public static bool ShowCounter(float scanTime) => scanTime >= CounterAt;
        public static bool ShowAssess(float scanTime) => scanTime >= AssessAt;

        /// <summary>Characters typed of `total` for a part that starts at `start` and types for `seconds`.</summary>
        public static int Typed(int total, float scanTime, float start, float seconds)
        {
            var f = Math.Max(0f, Math.Min(1f, (scanTime - start) / seconds));
            return (int)Math.Ceiling(total * f);
        }
    }

    /// <summary>Limits typing clicks to a maximum rate, so a full table does not turn into a buzz.</summary>
    public sealed class ClickLimiter
    {
        readonly float interval;
        float last = float.NegativeInfinity;

        public ClickLimiter(float maxPerSecond) { interval = 1f / maxPerSecond; }

        public bool Allow(float now)
        {
            if (now - last < interval) return false;
            last = now;
            return true;
        }
    }
}
