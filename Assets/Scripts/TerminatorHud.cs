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

        public static readonly Color TextColor = new Color(0.86f, 1f, 0.94f, 1f);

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
        int shownPage = -1;
        readonly string[] lastText = new string[MaxTexts];

        struct TextPair { public TextMesh Main, Shadow; }

        void Awake()
        {
            model = new TerminatorHudModel(seed);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lineMaterial = new Material(Shader.Find("Sprites/Default")) { color = TextColor };
            compassMaterial = new Material(Shader.Find("Sprites/Default")) { color = TextColor };

            for (var i = 0; i < MaxTexts; i++) texts.Add(MakeText("Text" + i));
            compass = BuildCompass();
            star = BuildStar();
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

            dim = Mathf.MoveTowards(dim, Focused ? 0f : (TargetsVisible || ObjectScanned) ? DimmedAlpha : 1f, Time.unscaledDeltaTime * 3f);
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
