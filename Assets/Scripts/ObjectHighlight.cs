using UnityEngine;

namespace Floret
{
    /// <summary>
    /// The scan presentation of one object the wearer is looking at, as in the reference clip: a thin white traced outline,
    /// "SCAN LEVEL n" counter, "VISUAL: MODEL n NAME" under the outline, an ANALYSIS table beside it and "ASSESS: SUITABLE".
    /// Text types in on the schedule of ObjectScan, with a click per character.
    /// </summary>
    class ObjectHighlight
    {
        readonly GameObject root;
        readonly Transform outlineQuad;
        readonly Material outline;
        readonly ShadowText scanLevel, label, analysis, assess;
        string lastLabel, lastTable, lastLevel;
        int labelShown, tableShown;
        bool assessShown;
        int boundId = -1;
        string fullLabel, fullTable;

        public ObjectHighlight(Transform parent, Material outlineTemplate)
        {
            root = new GameObject("ObjectHighlight");
            root.transform.SetParent(parent, false);
            outline = new Material(outlineTemplate);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "Outline";
            q.transform.SetParent(root.transform, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = outline;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            outlineQuad = q.transform;
            scanLevel = new ShadowText(root.transform, "ScanLevel", 0.0042f, TextAnchor.LowerLeft);
            label = new ShadowText(root.transform, "Visual", 0.0042f, TextAnchor.UpperLeft);
            analysis = new ShadowText(root.transform, "Analysis", 0.0036f, TextAnchor.UpperLeft);
            assess = new ShadowText(root.transform, "Assess", 0.0036f, TextAnchor.UpperLeft);
        }

        public void Hide() => root.SetActive(false);

        public void Destroy()
        {
            if (outline != null) Object.Destroy(outline);
            Object.Destroy(root);
        }

        /// <summary>
        /// Corners in head space on the feed plane. `view` is the box in image viewport coordinates (the camera crop for the
        /// outline); `scanTime` runs from the start of the scan and drives draw-on and typing; `alpha` fades it in and out.
        /// </summary>
        public void Set(Vector3 lowerLeft, Vector3 upperRight, int id, int classId, Texture texture, Rect view, float scanTime, float alpha)
        {
            if (texture == null || view.width <= 0f || view.height <= 0f || alpha <= 0f) { root.SetActive(false); return; }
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
            outlineQuad.localPosition = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, z - 0.002f);
            outlineQuad.localScale = new Vector3(x1 - x0, y1 - y0, 1f);
            outline.SetTexture("_MainTex", texture);
            outline.SetVector("_Rect", new Vector4(view.x, view.y, view.width, view.height));
            outline.SetFloat("_Progress", Mathf.Clamp01(scanTime / 0.4f));
            outline.SetFloat("_Alpha", alpha);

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
