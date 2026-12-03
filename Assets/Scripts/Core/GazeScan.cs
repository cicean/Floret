using System;
using System.Collections.Generic;

namespace Floret
{
    /// <summary>
    /// Decides which detected object the wearer is "looking at": the smallest box that holds the view centre, held for
    /// DwellSeconds before it counts, released after ReleaseSeconds without it. Pure logic, so it can be unit tested.
    /// </summary>
    public sealed class GazeScan
    {
        public const float DwellSeconds = 0.5f;
        public const float ReleaseSeconds = 0.4f;
        public const float FadeSeconds = 0.25f;

        int candidate, held0;
        float held, lost;

        /// <summary>Id of the object being scanned now, 0 when none.</summary>
        public int Scanned { get; private set; }
        /// <summary>Id of the object last scanned; stays set while its highlight fades out.</summary>
        public int Shown { get; private set; }
        /// <summary>Seconds since the current scan started.</summary>
        public float ScanTime { get; private set; }
        /// <summary>0..1 opacity of the highlight of Shown.</summary>
        public float Alpha { get; private set; }

        /// <summary>`candidates` holds (id, box area) of every object whose box contains the view centre.</summary>
        public void Update(float dt, IList<(int id, float area)> candidates)
        {
            var best = 0;
            var bestArea = float.MaxValue;
            for (var i = 0; i < candidates.Count; i++)
                if (candidates[i].area < bestArea) { bestArea = candidates[i].area; best = candidates[i].id; }

            if (best != 0)
            {
                lost = 0f;
                if (best != candidate) { candidate = best; held = 0f; }
                held += dt;
                if (held >= DwellSeconds && Scanned != candidate)
                {
                    Scanned = candidate;
                    Shown = candidate;
                    ScanTime = 0f;
                }
            }
            else
            {
                lost += dt;
                if (lost >= ReleaseSeconds) { candidate = 0; held = 0f; Scanned = 0; }
            }

            if (Scanned != 0) ScanTime += dt;
            var target = Scanned != 0 ? 1f : 0f;
            Alpha = Math.Max(0f, Math.Min(1f, Alpha + Math.Sign(target - Alpha) * dt / FadeSeconds));
            if (Scanned == 0 && Alpha <= 0f) Shown = 0;
        }
    }

    /// <summary>
    /// Names and numbers for the scan of an object (see the reference clip: "VISUAL: MODEL 956 HARLEY-DAVIDSON",
    /// ANALYSIS table, "ASSESS: SUITABLE") and the order in which they appear. The same id always gives the same text.
    /// </summary>
    public static class ObjectScan
    {
        // Seconds into the scan at which each part starts.
        public const float CounterAt = 0f, LabelAt = 0.4f, TableAt = 1.0f, AssessAt = 1.7f;
        public const float LabelSeconds = 0.6f, TableSeconds = 0.6f;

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
