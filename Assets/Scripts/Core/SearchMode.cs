using System;

namespace Floret
{
    /// <summary>
    /// The searching state of the film (59.4-60.2 s): nothing is acquired, so a translucent grey disc with a cross hops over
    /// the picture, a grid grows at the lower right and a bright horizontal and a bright vertical line jump about inside it,
    /// with `TARGET NOT ACQUIRED / SCAN MODE nnnnn` at the top right and `SEARCH MODE` with a blinking square at the lower
    /// left. It starts when nothing has been scanned for IdleSeconds and ends the moment a scan starts (the disc then
    /// snaps onto the target and the caption reads TARGET ACQUIRED). Positions are in view fractions (x right, y up,
    /// 0..1); everything is deterministic from the seed. Pure logic, so it can be unit tested.
    /// </summary>
    public sealed class SearchMode
    {
        public const float IdleSeconds = 1.0f;          // nothing scanned for this long: search
        public const float ReticleHop = 0.25f;           // the disc jumps this often
        public const float LineHop = 0.10f;              // the scan lines jump this often
        public const float GridGrowSeconds = 0.30f;
        public const int GridCols = 12, GridRows = 11;
        public const float AcquireSeconds = 0.30f;       // the disc snaps onto the target
        public const float AcquiredShown = 1.0f;         // TARGET ACQUIRED stays this long

        readonly int seed;
        float idle, searching, acquired = -1f;
        int hop = -1;
        (float x, float y) reticle = (0.5f, 0.5f), from = (0.5f, 0.5f);
        (float x, float y)? targetCentre;

        public SearchMode(int seed = 11) { this.seed = seed; }

        /// <summary>True while the search display is on (including the short TARGET ACQUIRED hand-over).</summary>
        public bool Active => searching > 0f || acquired >= 0f;
        public bool Acquired => acquired >= 0f;
        public float SearchTime => searching;

        /// <param name="scanning">True while any target is being scanned.</param>
        /// <param name="centres">Centres of the detected targets in view fractions (the disc hops between them when there are any).</param>
        /// <param name="scanTarget">Centre of the target being scanned, if any (the disc snaps onto it).</param>
        public void Update(float dt, bool scanning, (float x, float y)[] centres, (float x, float y)? scanTarget)
        {
            if (scanning)
            {
                if (searching > 0f && acquired < 0f) { acquired = 0f; targetCentre = scanTarget; }
                searching = 0f;
                idle = 0f;
                if (acquired >= 0f)
                {
                    acquired += dt;
                    if (scanTarget.HasValue) targetCentre = scanTarget;
                    if (acquired > AcquiredShown) acquired = -1f;   // the hand-over is over; the scan's own presentation goes on
                }
                return;
            }
            if (acquired >= 0f) { acquired += dt; if (acquired > AcquiredShown) acquired = -1f; return; }
            idle += dt;
            if (idle < IdleSeconds) return;
            searching += dt;
            var h = (int)(searching / ReticleHop);
            if (h != hop)
            {
                hop = h;
                from = reticle;
                var rnd = new Random(seed * 7919 + h * 104729);
                if (centres != null && centres.Length > 0) reticle = centres[rnd.Next(centres.Length)];
                else reticle = ((float)(0.18 + rnd.NextDouble() * 0.64), (float)(0.2 + rnd.NextDouble() * 0.6));     // the central part of the view
            }
        }

        /// <summary>Where the disc is now, in view fractions: it jumps (no tween), but moves onto the target when acquired.</summary>
        public (float x, float y) Reticle
        {
            get
            {
                if (acquired >= 0f && targetCentre.HasValue)
                {
                    var f = Math.Min(1f, acquired / AcquireSeconds);
                    return (reticle.x + (targetCentre.Value.x - reticle.x) * f, reticle.y + (targetCentre.Value.y - reticle.y) * f);
                }
                return reticle;
            }
        }

        /// <summary>0..1 how much of the grid has grown (0.05 of its size at the start).</summary>
        public float GridGrow => Math.Min(1f, 0.05f + searching / GridGrowSeconds);

        /// <summary>Column and row boundary (0..GridCols, 0..GridRows) the bright vertical and horizontal lines are on now.</summary>
        public (int col, int row) ScanLines
        {
            get
            {
                var k = (int)(searching / LineHop);
                var rnd = new Random(seed * 31 + k * 7919);
                return (rnd.Next(GridCols + 1), rnd.Next(GridRows + 1));
            }
        }

        public bool SquareOn => (int)(searching * 2f) % 2 == 0;

        public string Caption => acquired >= 0f ? "TARGET ACQUIRED" : "TARGET NOT ACQUIRED";

        public string ScanModeNumbers(float time)
        {
            var rnd = new Random(seed * 131 + (int)(time * 3f));
            var s = "SCAN MODE " + rnd.Next(10000, 99999);
            for (var i = 0; i < 4; i++) s += "\n" + new string(' ', 10) + rnd.Next(10000, 99999);
            return s;
        }
    }
}
