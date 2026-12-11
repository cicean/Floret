using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Draws the Terminator-vision HUD (see TerminatorHudModel for the content and timing): off-white text blocks that
    /// type in, number tables that keep refreshing, a compass rose that stays at the left and a grid reticle that
    /// appears on some pages. Head-locked: it lives under the centre eye, at `distance` metres.
    /// No frame, no panels; every text has a thin dark shadow so it stays readable over bright scenes.
    /// </summary>
    public class TerminatorHud : MonoBehaviour
    {
        [SerializeField] float distance = 0.9f;
        [SerializeField] int seed = 7;
        [SerializeField] float bodySize = 0.0042f;

        /// <summary>Main text and tables: pale cyan-grey, measured on the film (168 198 193).</summary>
        public static readonly Color TextColor = new Color(0.66f, 0.78f, 0.76f, 1f);
        /// <summary>Outlines, frames, compass and thin grids: warm white, measured on the film (240 232 228).</summary>
        public static readonly Color LineColor = new Color(0.94f, 0.91f, 0.89f, 1f);
        /// <summary>Mesh and grids drawn on black: light cyan, measured on the film (160 185 191).</summary>
        public static readonly Color MeshColor = new Color(0.68f, 0.80f, 0.83f, 1f);

        /// <summary>Set by PersonDetector while people are targeted: page text fades back so the target tables stay readable.</summary>
        public static bool TargetsVisible;
        /// <summary>Set by PersonDetector while an object is being scanned (white outline + analysis table): page text dims the same way.</summary>
        public static bool ObjectScanned;
        /// <summary>Set by PersonDetector while a living-thing scan (body scan or head analysis) runs: shows the star marker.</summary>
        public static bool Analysing;
        /// <summary>Set while a head analysis runs: the standing text pages are hidden, as the film shows only the analysis.</summary>
        public static bool Focused;
        const float DimmedAlpha = 0.3f;
        float dim = 1f;
        const int MaxTexts = 6;

        TerminatorHudModel model;
        Material lineMaterial, compassMaterial;
        Font font;
        readonly List<TextPair> texts = new List<TextPair>();
        Transform compass, compassCross, grid, star;
        readonly List<Transform> starRays = new List<Transform>();
        float starNext;
        int starFrame;
        // ---- search mode (film 59.4-60.2 s): TARGET NOT ACQUIRED, a growing grid with two scanning lines, a hopping reticle ----
        /// <summary>Set by PersonDetector every frame: any target is being scanned, where the detected targets are (view fractions), and where the scanned one is.</summary>
        public static bool Scanning;
        public static readonly System.Collections.Generic.List<Vector2> SearchCentres = new System.Collections.Generic.List<Vector2>();
        public static bool HasScanTarget;
        public static Vector2 ScanTarget;
        const float HudWidth = 1.40f, HudHeight = 0.92f;   // the HUD plane, as the compass and the grid use it
        readonly SearchMode search = new SearchMode();
        Transform searchRoot, searchGrid, searchReticle, searchSquare, searchVLine, searchHLine;
        TextPair searchTop, searchBottom;
        Material discMaterial, scanLineMaterial;
        Texture2D discTexture;
        float searchTyped, sceneGridAge;
        int searchShownTop, searchShownBottom;
        string searchTopFull = "";
        const float GridCell = 0.032f;
        int shownPage = -1;
        readonly string[] lastText = new string[MaxTexts];

        struct TextPair { public TextMesh Main, Shadow; }

        void Awake()
        {
            model = new TerminatorHudModel(seed);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lineMaterial = new Material(Shader.Find("Sprites/Default")) { color = LineColor };
            compassMaterial = new Material(Shader.Find("Sprites/Default")) { color = LineColor };

            for (var i = 0; i < MaxTexts; i++) texts.Add(MakeText("Text" + i));
            compass = BuildCompass();
            star = BuildStar();
            BuildSearch();
            grid = BuildGrid();
        }

        void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
            if (compassMaterial != null) Destroy(compassMaterial);
        }

        void Update()
        {
            model.Tick(Time.unscaledDeltaTime);
            if (model.PageIndex != shownPage) BindPage();

            dim = Mathf.MoveTowards(dim, (Focused || ObjectScanned || search.Active) ? 0f : TargetsVisible ? DimmedAlpha : 1f, Time.unscaledDeltaTime * 3f);
            var alpha = model.Alpha * dim;
            var blocks = model.Page.Blocks;
            for (var i = 0; i < blocks.Length; i++)
            {
                if (blocks[i].Kind == HudBlockKind.Grid) continue;
                var pair = texts[i];
                var full = model.Compose(i);
                var typed = full.Substring(0, TerminatorHudModel.Reveal(full.Length, model.PageTime));
                if (lastText[i] != typed)
                {
                    if (typed.Length > (lastText[i]?.Length ?? 0) && model.PageTime < TerminatorHudModel.RevealSeconds) HudTypeSound.Typed();
                    lastText[i] = typed;
                    pair.Main.text = typed;
                    pair.Shadow.text = typed;
                }
                SetAlpha(pair, alpha);
            }

            if (compassCross != null) compassCross.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 30f);
            UpdateStar();
            UpdateSearch();

            var c = lineMaterial.color;
            c.a = alpha;
            lineMaterial.color = c;
        }

        void SetAlpha(TextPair pair, float alpha)
        {
            var c = TextColor; c.a = alpha;
            pair.Main.color = c;
            pair.Shadow.color = new Color(0f, 0f, 0f, alpha * 0.85f);
        }

        void BindPage()
        {
            shownPage = model.PageIndex;
            var blocks = model.Page.Blocks;
            var showGrid = false;
            for (var i = 0; i < MaxTexts; i++)
            {
                lastText[i] = null;
                var active = i < blocks.Length && blocks[i].Kind != HudBlockKind.Grid;
                texts[i].Main.gameObject.SetActive(active);
                texts[i].Shadow.gameObject.SetActive(active);
                if (i >= blocks.Length) continue;

                var b = blocks[i];
                if (b.Kind == HudBlockKind.Grid)
                {
                    showGrid = true;
                    grid.localPosition = new Vector3(b.X, b.Y, distance);
                    continue;
                }
                Place(texts[i], b);
            }
            grid.gameObject.SetActive(showGrid);
        }

        void Place(TextPair pair, HudBlock b)
        {
            var anchor = b.Anchor == HudAnchor.Right ? TextAnchor.UpperRight
                : b.Anchor == HudAnchor.Center ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            foreach (var tm in new[] { pair.Main, pair.Shadow })
            {
                tm.anchor = anchor;
                tm.alignment = b.Anchor == HudAnchor.Right ? TextAlignment.Right
                    : b.Anchor == HudAnchor.Center ? TextAlignment.Center : TextAlignment.Left;
                tm.characterSize = bodySize * b.Size;
            }
            pair.Main.transform.localPosition = new Vector3(b.X, b.Y, distance);
            pair.Shadow.transform.localPosition = new Vector3(b.X + 0.0016f, b.Y - 0.0016f, distance + 0.002f);
        }

        TextPair MakeText(string name)
        {
            TextMesh Make(string n, Color color)
            {
                var go = new GameObject(n);
                go.transform.SetParent(transform, false);
                var tm = go.AddComponent<TextMesh>();
                tm.font = font;
                tm.fontSize = 64;
                tm.fontStyle = FontStyle.Bold;
                tm.color = color;
                tm.lineSpacing = 0.95f;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                return tm;
            }
            var main = Make(name, TextColor);
            var shadow = Make(name + "Shadow", Color.black);
            return new TextPair { Main = main, Shadow = shadow };
        }

        // ---- instruments ---------------------------------------------------------------------------------------

        Transform Bar(Transform parent, Material mat, float cx, float cy, float w, float h, float angle = 0f)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(cx, cy, 0f);
            q.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            q.transform.localScale = new Vector3(w, h, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        // Compass rose at the left (8 spokes, centre dot, 8 direction labels), as in the clip.
        Transform BuildCompass()
        {
            var root = new GameObject("Compass").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3((0.12f - 0.5f) * 1.40f, (0.5f - 0.62f) * 0.92f, distance);
            const float r = 0.075f, t = 0.0022f;
            // 4 lines through the centre = 8 spokes. Angles measured from "up".
            // The cross turns slowly (one turn per 12 s), as the compass cross does in the clip; the labels and a needle at N stay.
            var cross = new GameObject("Cross").transform;
            cross.SetParent(root, false);
            compassCross = cross;
            for (var i = 0; i < 4; i++) Bar(cross, compassMaterial, 0f, 0f, t, r * 2f, i * 45f);
            Bar(root, compassMaterial, 0f, r + 0.010f, 0.0045f, 0.016f);
            Bar(cross, compassMaterial, 0f, 0f, 0.008f, 0.008f, 45f);
            var names = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * (r + 0.022f);
                var pair = MakeText("Dir" + names[i]);
                foreach (var tm in new[] { pair.Main, pair.Shadow })
                {
                    tm.transform.SetParent(root, false);
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.characterSize = 0.0026f;
                    tm.text = names[i];
                }
                pair.Main.transform.localPosition = p;
                pair.Shadow.transform.localPosition = p + new Vector3(0.0012f, -0.0012f, 0.002f);
            }
            return root;
        }

        // The star marker at the lower-left edge (the clip shows it during zoom and analysis): eight rays with end ticks whose
        // shape changes in steps while an analysis runs.
        Transform BuildStar()
        {
            var root = new GameObject("Star").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3((0.07f - 0.5f) * 1.40f, (0.5f - 0.82f) * 0.92f, distance);
            const float r = 0.034f, t = 0.0020f;
            for (var i = 0; i < 4; i++) starRays.Add(Bar(root, compassMaterial, 0f, 0f, t, r * 2f, i * 45f));
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f * Mathf.Deg2Rad;
                Bar(root, compassMaterial, Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0.0055f, t * 1.6f, -i * 45f + 90f);
            }
            root.gameObject.SetActive(false);
            return root;
        }

        void UpdateStar()
        {
            if (star == null) return;
            if (star.gameObject.activeSelf != Analysing) star.gameObject.SetActive(Analysing);
            if (!Analysing || Time.unscaledTime < starNext) return;
            starNext = Time.unscaledTime + 0.15f;
            starFrame++;
            star.localRotation = Quaternion.Euler(0f, 0f, (starFrame % 2) * 22.5f);
            for (var i = 0; i < starRays.Count; i++)
            {
                var s = starRays[i].localScale;
                s.y = 0.068f * (0.55f + 0.45f * ((starFrame + i * 3) % 4) / 3f);
                starRays[i].localScale = s;
            }
        }

        // ---- search mode ----------------------------------------------------------------------------------------------

        static Vector3 HudPoint(float fx, float fy, float z) => new Vector3((fx - 0.5f) * HudWidth, (fy - 0.5f) * HudHeight, z);

        // The red dot at the centre of the view: whatever it rests on is scanned.
        void BuildAimDot()
        {
            const int tex = 32;
            var t = new Texture2D(tex, tex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (var y = 0; y < tex; y++)
                for (var x = 0; x < tex; x++)
                {
                    var r = Mathf.Sqrt((x - tex / 2f + 0.5f) * (x - tex / 2f + 0.5f) + (y - tex / 2f + 0.5f) * (y - tex / 2f + 0.5f)) / (tex / 2f);
                    t.SetPixel(x, y, new Color(1f, 0.12f, 0.08f, Mathf.Clamp01((1f - r) * 6f)));
                }
            t.Apply(false);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "AimDot";
            q.transform.SetParent(transform, false);
            q.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = t, renderQueue = 3030 };
            q.transform.localPosition = HudPoint(0.5f, 0.5f, distance - 0.002f);
            q.transform.localScale = new Vector3(0.016f, 0.016f, 1f);
        }

        void BuildSearch()
        {
            searchRoot = new GameObject("Search").transform;
            searchRoot.SetParent(transform, false);

            // The reticle: a translucent grey disc with a thin ring and a thin dark cross.
            const int tex = 96;
            discTexture = new Texture2D(tex, tex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (var y = 0; y < tex; y++)
                for (var x = 0; x < tex; x++)
                {
                    var r = Mathf.Sqrt((x - tex / 2f + 0.5f) * (x - tex / 2f + 0.5f) + (y - tex / 2f + 0.5f) * (y - tex / 2f + 0.5f)) / (tex / 2f);
                    var a = r < 0.96f ? 0.5f : 0f;
                    var ring = Mathf.Abs(r - 0.68f) < 0.018f;
                    discTexture.SetPixel(x, y, ring ? new Color(0.25f, 0.25f, 0.27f, 0.75f) : new Color(0.80f, 0.82f, 0.84f, a));
                }
            discTexture.Apply(false);
            discMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = discTexture, renderQueue = 3020 };
            var dark = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.12f, 0.12f, 0.13f, 0.8f), renderQueue = 3021 };
            scanLineMaterial = new Material(Shader.Find("Sprites/Default")) { color = Color.white, renderQueue = 3022 };

            var reticle = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(reticle.GetComponent<Collider>());
            reticle.name = "Reticle";
            reticle.transform.SetParent(searchRoot, false);
            reticle.GetComponent<MeshRenderer>().sharedMaterial = discMaterial;
            const float disc = 0.17f;                                              // 12 % of the HUD width
            reticle.transform.localScale = new Vector3(disc, disc, 1f);
            searchReticle = reticle.transform;
            Bar(searchReticle, dark, 0f, 0f, 0.62f, 0.012f);                       // in the disc's own units (the disc is 1 x 1 here)
            Bar(searchReticle, dark, 0f, 0f, 0.012f, 0.62f);

            // The grid at the lower right: 12 x 11 cells; it grows from its top-left corner.
            searchGrid = new GameObject("SearchGrid").transform;
            searchGrid.SetParent(searchRoot, false);
            var gridLine = new Material(Shader.Find("Sprites/Default")) { color = LineColor, renderQueue = 3015 };
            float gw = SearchMode.GridCols * GridCell, gh = SearchMode.GridRows * GridCell;
            for (var i = 0; i <= SearchMode.GridCols; i++) Bar(searchGrid, gridLine, i * GridCell, -gh / 2f, 0.0014f, gh);
            for (var j = 0; j <= SearchMode.GridRows; j++) Bar(searchGrid, gridLine, gw / 2f, -j * GridCell, gw, 0.0014f);
            searchVLine = Bar(searchGrid, scanLineMaterial, 0f, -gh / 2f, 0.0030f, gh);   // the bright scanning cross
            searchHLine = Bar(searchGrid, scanLineMaterial, gw / 2f, 0f, gw, 0.0030f);
            searchGrid.localPosition = HudPoint(0.64f, 0.46f, distance);

            searchTop = MakeText("SearchTop");
            searchBottom = MakeText("SearchBottom");
            foreach (var tm in new[] { searchTop.Main, searchTop.Shadow })
            {
                tm.transform.SetParent(searchRoot, false);
                tm.anchor = TextAnchor.UpperRight; tm.alignment = TextAlignment.Right; tm.characterSize = bodySize * 1.05f;
            }
            foreach (var tm in new[] { searchBottom.Main, searchBottom.Shadow })
            {
                tm.transform.SetParent(searchRoot, false);
                tm.anchor = TextAnchor.LowerLeft; tm.alignment = TextAlignment.Left; tm.characterSize = bodySize * 1.9f;
            }
            searchTop.Main.transform.localPosition = HudPoint(0.97f, 0.88f, distance);
            searchTop.Shadow.transform.localPosition = searchTop.Main.transform.localPosition + new Vector3(0.0016f, -0.0016f, 0.002f);
            searchBottom.Main.transform.localPosition = HudPoint(0.06f, 0.10f, distance);
            searchBottom.Shadow.transform.localPosition = searchBottom.Main.transform.localPosition + new Vector3(0.0016f, -0.0016f, 0.002f);

            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sq.GetComponent<Collider>());
            sq.name = "SearchSquare";
            sq.transform.SetParent(searchRoot, false);
            sq.GetComponent<MeshRenderer>().sharedMaterial = scanLineMaterial;
            sq.transform.localScale = new Vector3(0.034f, 0.034f, 1f);
            searchSquare = sq.transform;
            searchRoot.gameObject.SetActive(false);
        }

        void UpdateSearch()
        {
            if (searchRoot == null) return;
            var centres = new (float x, float y)[SearchCentres.Count];
            for (var i = 0; i < centres.Length; i++) centres[i] = (SearchCentres[i].x, SearchCentres[i].y);
            search.Update(Time.unscaledDeltaTime, Scanning, centres, HasScanTarget ? ((float, float)?)(ScanTarget.x, ScanTarget.y) : null);
            var on = search.Active;
            // The film also shows the grid with its two jumping lines in the upper right for the first seconds of a scan (0.25-2.75 s, 32 s, 40 s), then drops it.
            sceneGridAge = Scanning ? sceneGridAge + Time.unscaledDeltaTime : 0f;
            var sceneGrid = !on && Scanning && sceneGridAge < 2.8f;
            var show = on || sceneGrid;
            if (searchRoot.gameObject.activeSelf != show) { searchRoot.gameObject.SetActive(show); if (on) { searchTyped = 0f; searchShownTop = searchShownBottom = 0; } }
            if (!show) return;
            foreach (var t in new[] { searchTop.Main.transform, searchTop.Shadow.transform, searchBottom.Main.transform, searchBottom.Shadow.transform })
                t.gameObject.SetActive(on);
            if (sceneGrid)
            {
                searchGrid.gameObject.SetActive(true);
                searchGrid.localPosition = HudPoint(0.60f, 0.93f, distance);
                searchGrid.localScale = Vector3.one * Mathf.Min(1f, 0.05f + sceneGridAge / 0.5f);
                var rk = new System.Random(5 + (int)(sceneGridAge / SearchMode.LineHop) * 7919); var sl = (col: rk.Next(SearchMode.GridCols + 1), row: rk.Next(SearchMode.GridRows + 1));
                searchVLine.localPosition = new Vector3(sl.col * GridCell, -SearchMode.GridRows * GridCell / 2f, 0f);
                searchHLine.localPosition = new Vector3(SearchMode.GridCols * GridCell / 2f, -sl.row * GridCell, 0f);
                searchSquare.gameObject.SetActive(false);
                return;
            }
            searchGrid.localPosition = HudPoint(0.64f, 0.46f, distance);

            searchTyped += Time.unscaledDeltaTime;
            var reticle = search.Reticle;
            searchReticle.gameObject.SetActive(false);        // the grey crosshair disc is left out on request
            searchReticle.localPosition = HudPoint(reticle.x, reticle.y, distance - 0.001f);

            // The grid grows from its top-left corner; the two bright lines jump about inside it.
            searchGrid.gameObject.SetActive(!search.Acquired);
            searchGrid.localScale = Vector3.one * search.GridGrow;
            var lines = search.ScanLines;
            float gw = SearchMode.GridCols * GridCell, gh = SearchMode.GridRows * GridCell;
            searchVLine.localPosition = new Vector3(lines.col * GridCell, -gh / 2f, 0f);
            searchHLine.localPosition = new Vector3(gw / 2f, -lines.row * GridCell, 0f);

            // Texts: typed in over 0.6 s, with typing clicks; the numbers keep refreshing.
            var top = search.Caption + "\n" + search.ScanModeNumbers(searchTyped);
            var topShown = Mathf.Min(top.Length, Mathf.CeilToInt(top.Length * Mathf.Clamp01(searchTyped / 0.6f)));
            if (topShown > searchShownTop) HudTypeSound.Typed();
            searchShownTop = topShown;
            var topText = top.Substring(0, topShown);
            const string bottom = "SEARCH MODE";
            var bottomShown = Mathf.Min(bottom.Length, Mathf.CeilToInt(bottom.Length * Mathf.Clamp01(searchTyped / 0.5f)));
            if (bottomShown > searchShownBottom) HudTypeSound.Typed();
            searchShownBottom = bottomShown;
            if (searchTop.Main.text != topText) { searchTop.Main.text = topText; searchTop.Shadow.text = topText; }
            var bText = bottom.Substring(0, bottomShown);
            if (searchBottom.Main.text != bText) { searchBottom.Main.text = bText; searchBottom.Shadow.text = bText; }
            SetAlpha(searchTop, 1f); SetAlpha(searchBottom, 1f);

            // The blinking square after SEARCH MODE.
            var b = searchBottom.Main.GetComponent<MeshRenderer>().bounds;
            var local = searchRoot.InverseTransformPoint(new Vector3(b.max.x, b.center.y, b.center.z));
            searchSquare.localPosition = new Vector3(local.x + 0.05f, local.y, distance - 0.001f);
            searchSquare.gameObject.SetActive(bottomShown >= bottom.Length && search.SquareOn);
        }

        // Thin grid reticle (8 x 6 cells), anchored by its top-left corner.
        Transform BuildGrid()
        {
            var root = new GameObject("Grid").transform;
            root.SetParent(transform, false);
            const int cols = 8, rows = 6;
            const float cell = 0.021f, t = 0.0014f;
            float w = cols * cell, h = rows * cell;
            for (var i = 0; i <= cols; i++) Bar(root, lineMaterial, i * cell, -h / 2f, t, h);
            for (var j = 0; j <= rows; j++) Bar(root, lineMaterial, w / 2f, -j * cell, w, t);
            root.gameObject.SetActive(false);
            return root;
        }
    }
}
