using System;
using System.Text;

namespace Floret
{
    public enum HudBlockKind { Text, Numbers, Criteria, Compass, Grid }
    public enum HudAnchor { Left, Right, Center }
    public enum NumberStyle { Triple, Quad, Single }

    /// <summary>One element of a HUD page. X/Y are head-space metres at the HUD distance (y up).</summary>
    public sealed class HudBlock
    {
        public HudBlockKind Kind;
        public HudAnchor Anchor = HudAnchor.Left;
        public float X, Y;
        public string Heading;
        public bool Rule;               // row of asterisks under the heading, as in the reference clip
        public string[] Lines;          // Text blocks
        public int Rows;                // Numbers blocks
        public NumberStyle Style;
        public float Size = 1f;         // text size multiplier
    }

    public sealed class HudPage
    {
        public float Duration;
        public HudBlock[] Blocks;
    }

    /// <summary>
    /// Content and timing of the Terminator HUD: a cycle of pages, each typing in, holding with refreshing number
    /// tables, and fading out. Pure logic (no engine types) so it can be unit tested; TerminatorHud draws it.
    /// </summary>
    public sealed class TerminatorHudModel
    {
        public const float RevealSeconds = 1.0f;
        public const float FadeSeconds = 0.25f;
        public const float RefreshSeconds = 0.08f;

        public static readonly string[] CriteriaLabels =
            { "HGHT", "WGHT", "NECK", "SHLD", "BACK", "INSM", "SLEV", "CHST", "COLR", "BICP", "TRIC", "QUAD" };

        readonly Random rng;
        readonly HudPage[] pages;
        string[][] rows;
        int[] nextRow;
        int index;
        float pageTime, refreshTimer;

        public TerminatorHudModel(int seed)
        {
            rng = new Random(seed);
            pages = BuildPages();
            EnterPage();
        }

        public int PageCount => pages.Length;
        public int PageIndex => index;
        public HudPage Page => pages[index];
        public float PageTime => pageTime;

        /// <summary>0..1 opacity: fades in at the start of a page and out at the end.</summary>
        public float Alpha
        {
            get
            {
                var a = Math.Min(pageTime / FadeSeconds, (Page.Duration - pageTime) / FadeSeconds);
                return Math.Max(0f, Math.Min(1f, a));
            }
        }

        public void Tick(float dt)
        {
            pageTime += dt;
            if (pageTime >= Page.Duration)
            {
                index = (index + 1) % pages.Length;
                EnterPage();
            }
            refreshTimer += dt;
            while (refreshTimer >= RefreshSeconds)
            {
                refreshTimer -= RefreshSeconds;
                RefreshRows();
            }
        }

        void EnterPage()
        {
            pageTime = 0f;
            refreshTimer = 0f;
            var blocks = Page.Blocks;
            rows = new string[blocks.Length][];
            nextRow = new int[blocks.Length];
            for (var b = 0; b < blocks.Length; b++)
            {
                if (blocks[b].Kind != HudBlockKind.Numbers) continue;
                rows[b] = new string[blocks[b].Rows];
                for (var r = 0; r < rows[b].Length; r++) rows[b][r] = NumberRow(rng, blocks[b].Style);
            }
        }

        // One row per table per refresh step, round robin, so every row of a 5-row table changes within 0.4 s.
        void RefreshRows()
        {
            for (var b = 0; b < rows.Length; b++)
            {
                if (rows[b] == null || rows[b].Length == 0) continue;
                rows[b][nextRow[b]] = NumberRow(rng, Page.Blocks[b].Style);
                nextRow[b] = (nextRow[b] + 1) % rows[b].Length;
            }
        }

        /// <summary>The block's full text (heading, rule, body), before the typewriter reveal.</summary>
        public string Compose(int blockIndex)
        {
            var block = Page.Blocks[blockIndex];
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(block.Heading)) sb.Append(block.Heading);
            if (block.Rule)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("*******************");
            }
            void Line(string s) { if (sb.Length > 0) sb.Append('\n'); sb.Append(s); }

            switch (block.Kind)
            {
                case HudBlockKind.Text:
                    foreach (var l in block.Lines) Line(l);
                    break;
                case HudBlockKind.Numbers:
                    foreach (var r in rows[blockIndex]) Line(r);
                    break;
                case HudBlockKind.Criteria:
                    foreach (var l in Criteria(0)) Line(l);
                    break;
            }
            return sb.ToString();
        }

        /// <summary>How many of `total` characters are typed in `pageTime` seconds into the page.</summary>
        public static int Reveal(int total, float pageTime)
        {
            var f = Math.Max(0f, Math.Min(1f, pageTime / RevealSeconds));
            return (int)Math.Ceiling(total * f);
        }

        public static string NumberRow(Random rng, NumberStyle style)
        {
            string D(int n)
            {
                var sb = new StringBuilder(n);
                sb.Append((char)('1' + rng.Next(9)));     // no leading zero, like the clip
                for (var i = 1; i < n; i++) sb.Append((char)('0' + rng.Next(10)));
                return sb.ToString();
            }
            switch (style)
            {
                case NumberStyle.Quad: return D(4) + " " + D(3) + " " + D(4) + " " + D(5);
                case NumberStyle.Single: return D(6);
                default: return D(6) + " " + D(3) + " " + D(2);
            }
        }

        /// <summary>Body measurements of a tracked person; the same id always gives the same lines.</summary>
        public static string[] Criteria(int id)
        {
            var r = new Random(id * 7919 + 13);
            var lines = new string[CriteriaLabels.Length];
            for (var i = 0; i < lines.Length; i++)
                lines[i] = CriteriaLabels[i] + "  " + NumberRow(r, NumberStyle.Triple).Substring(0, 10);
            return lines;
        }

        // Normalised screen position (0..1 from the top-left) to head space at the HUD distance.
        static void At(float nx, float ny, out float x, out float y)
        {
            x = (nx - 0.5f) * 1.40f;
            y = (0.5f - ny) * 0.92f;
        }

        static HudBlock Text(float nx, float ny, HudAnchor anchor, float size, params string[] lines)
        {
            At(nx, ny, out var x, out var y);
            return new HudBlock { Kind = HudBlockKind.Text, X = x, Y = y, Anchor = anchor, Size = size, Lines = lines };
        }

        static HudBlock Numbers(float nx, float ny, HudAnchor anchor, string heading, bool rule, int rows, NumberStyle style)
        {
            At(nx, ny, out var x, out var y);
            return new HudBlock { Kind = HudBlockKind.Numbers, X = x, Y = y, Anchor = anchor, Heading = heading, Rule = rule, Rows = rows, Style = style };
        }

        static HudBlock Fixed(HudBlockKind kind, float nx, float ny, HudAnchor anchor, string heading = null, bool rule = false)
        {
            At(nx, ny, out var x, out var y);
            return new HudBlock { Kind = kind, X = x, Y = y, Anchor = anchor, Heading = heading, Rule = rule };
        }

        // Pages taken from the reference clip (T2 vision shots). Positions are where the blocks sit in the clip frames.
        static HudPage[] BuildPages()
        {
            const float Big = 1.9f;
            return new[]
            {
                new HudPage { Duration = 5.0f, Blocks = new[]
                {
                    Text(0.08f, 0.26f, HudAnchor.Left, 1f, "SCAN LEVEL"),
                    Numbers(0.08f, 0.34f, HudAnchor.Left, null, true, 4, NumberStyle.Triple),
                    Numbers(0.70f, 0.56f, HudAnchor.Left, "ANALYSIS:", true, 5, NumberStyle.Triple),
                    Text(0.70f, 0.84f, HudAnchor.Left, 1f, "INITIAL MATCH SUITABLE"),
                }},
                new HudPage { Duration = 4.5f, Blocks = new[]
                {
                    Text(0.08f, 0.22f, HudAnchor.Left, 1f, "PROBABILITY .87", "SCAN FOR ALTERNATIVE", "LEVEL 563"),
                    Text(0.66f, 0.22f, HudAnchor.Left, 1f, "SCAN MODE 43884", "SIZE ASSESSMENT"),
                    Fixed(HudBlockKind.Grid, 0.74f, 0.64f, HudAnchor.Left),
                }},
                new HudPage { Duration = 5.0f, Blocks = new[]
                {
                    Numbers(0.07f, 0.20f, HudAnchor.Left, "IMAGE LEVEL", false, 6, NumberStyle.Single),
                    Numbers(0.68f, 0.18f, HudAnchor.Left, "ZOOM PARAMETERS", true, 5, NumberStyle.Triple),
                    Text(0.5f, 0.88f, HudAnchor.Center, Big, "IMAGE  ENHANCE"),
                }},
                new HudPage { Duration = 5.5f, Blocks = new[]
                {
                    Text(0.07f, 0.82f, HudAnchor.Left, 1f, "AUTO SET LINE", "MODE 5892 TCB"),
                    new HudBlock { Kind = HudBlockKind.Criteria, Heading = "CRITERIA:", Rule = true, X = (0.70f - 0.5f) * 1.40f, Y = (0.5f - 0.18f) * 0.92f },
                    Text(0.42f, 0.78f, HudAnchor.Left, 1f, "LEVEL 586 SCAN"),
                }},
                new HudPage { Duration = 4.5f, Blocks = new[]
                {
                    Text(0.62f, 0.14f, HudAnchor.Left, 1f, "5349 MODE COMPLETE", "ASSESSING PROBABILITY", "CAMOUFLAGE COVER", "ACQUIRE WITHIN", "STRUCTURE"),
                    Numbers(0.08f, 0.30f, HudAnchor.Left, null, true, 5, NumberStyle.Triple),
                    Fixed(HudBlockKind.Grid, 0.74f, 0.64f, HudAnchor.Left),
                }},
                new HudPage { Duration = 4.5f, Blocks = new[]
                {
                    Numbers(0.07f, 0.20f, HudAnchor.Left, null, false, 4, NumberStyle.Quad),
                    Numbers(0.76f, 0.18f, HudAnchor.Left, "CODE:", true, 5, NumberStyle.Single),
                }},
            };
        }
    }
}
