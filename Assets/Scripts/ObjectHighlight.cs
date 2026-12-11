using UnityEngine;

namespace Floret
{
    /// <summary>
    /// The scan presentation of the object being scanned, as in the reference clip: a thin white outline that flashes (dashed where occluded),
    /// "SCAN LEVEL n" counter, "VISUAL: MODEL n NAME" under the outline, an ANALYSIS table beside it and "ASSESS: SUITABLE".
    /// Text types in on the schedule of ObjectScan, with a click per character.
    /// </summary>
    class ObjectHighlight
    {
        readonly GameObject root;

        readonly ContourOutline contour;
        readonly ShadowText scanLevel, label, analysis, assess;
        string lastLabel, lastTable, lastLevel;
        int labelShown, tableShown;
        bool assessShown;
        int boundId = -1;
        string fullLabel, fullTable;

        public ObjectHighlight(Transform parent)
        {
            root = new GameObject("ObjectHighlight");
            root.transform.SetParent(parent, false);
            contour = new ContourOutline(root.transform);
            scanLevel = new ShadowText(root.transform, "ScanLevel", 0.0042f, TextAnchor.LowerLeft);
            label = new ShadowText(root.transform, "Visual", 0.0042f, TextAnchor.UpperLeft);
            analysis = new ShadowText(root.transform, "Analysis", 0.0036f, TextAnchor.UpperLeft);
            assess = new ShadowText(root.transform, "Assess", 0.0036f, TextAnchor.UpperLeft);
        }

        public void Hide() => root.SetActive(false);

        public void Destroy()
        {
            contour.Destroy();
            Object.Destroy(root);
        }

        /// <summary>
        /// Corners in head space on the feed plane. `outline` is the target's steady contour (box-relative; the line is drawn in the
        /// outline); `scanTime` runs from the start of the scan and drives the outline and typing; `hidden` marks the contour points behind a nearer target.
        /// </summary>
        /// <summary>
        /// The object as a low-poly solid: its silhouette simplified to a few corners, an inner copy pulled towards the middle, and the
        /// edges that join them, so the outline reads as the faceted shell of the object's shape.
        /// </summary>
        void BuildFacets(float[] pts)
        {
            cuboid.Clear();
            var n = pts.Length / 2;
            var loop = new System.Collections.Generic.List<(float x, float y)>(n);
            for (var i = 0; i < n; i++) loop.Add((pts[i * 2], pts[i * 2 + 1]));
            var poly = Floret.ContourTracer.FitPolygon(loop, 0.025f, 28, false);
            if (poly == null)
            {
                poly = new System.Collections.Generic.List<(float x, float y)>();
                for (var i = 0; i < n; i += 4) poly.Add(loop[i]);
            }
            var m = poly.Count;
            if (m < 3) return;
            float cx = 0f, cy = 0f;
            foreach (var v in poly) { cx += v.x; cy += v.y; }
            cx /= m; cy /= m;
            var inner = new Vector2[m];
            for (var i = 0; i < m; i++) inner[i] = new Vector2(cx + (poly[i].x - cx) * 0.55f, cy + (poly[i].y - cy) * 0.55f);
            for (var i = 0; i < m; i++)                                   // the shell
            {
                var a = poly[i]; var b = poly[(i + 1) % m];
                cuboid.Add(new Vector4(a.x, a.y, b.x, b.y));
            }
            for (var i = 0; i < m; i++)                                   // the facets between shell and core: a spoke and a diagonal each
            {
                var a = poly[i];
                cuboid.Add(new Vector4(a.x, a.y, inner[i].x, inner[i].y));
                cuboid.Add(new Vector4(a.x, a.y, inner[(i + 1) % m].x, inner[(i + 1) % m].y));
            }
            for (var i = 0; i < m; i++)                                   // the core
                cuboid.Add(new Vector4(inner[i].x, inner[i].y, inner[(i + 1) % m].x, inner[(i + 1) % m].y));
        }

        readonly System.Collections.Generic.List<Vector4> cuboid = new System.Collections.Generic.List<Vector4>();

        /// <summary>Front face and the three edges that run back to the rear face (the hidden ones are left out), in box-relative coordinates.</summary>
        void BuildCuboid(float w, float h)
        {
            cuboid.Clear();
            if (w <= 0f || h <= 0f) return;
            var depth = 0.16f * Mathf.Min(w, h);
            float kx = depth / w, ky = depth / h;              // the rear face is shifted up and to the right by this much
            float fx = 1f - kx, fy = 1f - ky;                  // the front face
            // front face
            cuboid.Add(new Vector4(0f, 0f, fx, 0f)); cuboid.Add(new Vector4(fx, 0f, fx, fy));
            cuboid.Add(new Vector4(fx, fy, 0f, fy)); cuboid.Add(new Vector4(0f, fy, 0f, 0f));
            // edges back: top-left, top-right, bottom-right
            cuboid.Add(new Vector4(0f, fy, kx, 1f)); cuboid.Add(new Vector4(fx, fy, 1f, 1f)); cuboid.Add(new Vector4(fx, 0f, 1f, ky));
            // rear face: top and right edges
            cuboid.Add(new Vector4(kx, 1f, 1f, 1f)); cuboid.Add(new Vector4(1f, 1f, 1f, ky));
        }

        public void Set(Vector3 lowerLeft, Vector3 upperRight, int id, int classId, ContourFilter outline, bool[] hidden, float scanTime, float alpha)
        {
            if (alpha <= 0f) { root.SetActive(false); return; }
            root.SetActive(true);
            if (id != boundId)
            {
                boundId = id;
                fullLabel = ObjectScan.Label(id, classId);
                fullTable = "ANALYSIS:   MATCH:\n" + string.Join("\n", ObjectScan.Table(id));
                lastLabel = lastTable = lastLevel = null;
                labelShown = tableShown = 0;
                assessShown = false;
            }

            var z = (lowerLeft.z + upperRight.z) * 0.5f;
            float x0 = lowerLeft.x, y0 = lowerLeft.y, x1 = upperRight.x, y1 = upperRight.y;
            // The outline is the silhouette from the segmentation mask; the shader maps the quad onto the mask.
            // As in the film: one thin white line along the object's own silhouette (the car roof, the motorbike's handlebars), flashed once.
            contour.Set(lowerLeft, upperRight, outline != null && outline.Has ? outline.Shown : null, hidden, ObjectScan.OutlineProgress(scanTime), alpha * ObjectScan.OutlineAlpha(scanTime));

            // Scan level counter above the top-left corner.
            var lvl = ObjectScan.ShowCounter(scanTime) ? "SCAN LEVEL  " + ObjectScan.ScanLevel(id, scanTime) : "";
            if (lvl != lastLevel) { lastLevel = lvl; scanLevel.SetText(lvl); }
            scanLevel.SetPosition(new Vector3(x0, y1 + 0.012f, z));

            // Visual label under the box, typed in.
            Type(label, fullLabel, scanTime, ObjectScan.LabelAt, ObjectScan.LabelSeconds, ref labelShown, ref lastLabel);
            label.SetPosition(new Vector3(x0, y0 - 0.010f, z));

            // Analysis table to the right of the box.
            Type(analysis, fullTable, scanTime, ObjectScan.TableAt, ObjectScan.TableSeconds, ref tableShown, ref lastTable);
            analysis.SetPosition(new Vector3(x1 + 0.015f, y1, z));

            var showAssess = ObjectScan.ShowAssess(scanTime);
            if (showAssess && !assessShown) HudTypeSound.Done();
            assessShown = showAssess;
            assess.SetText(showAssess ? "ASSESS: SUITABLE" : "");
            assess.SetPosition(new Vector3(x1 + 0.015f, y1 - 0.145f, z));
        }

        static void Type(ShadowText text, string full, float scanTime, float start, float seconds, ref int shown, ref string last)
        {
            var count = ObjectScan.Typed(full.Length, scanTime, start, seconds);
            if (count > shown) HudTypeSound.Typed();
            shown = count;
            var s = full.Substring(0, count);
            if (s == last) return;
            last = s;
            text.SetText(s);
        }
    }
}
