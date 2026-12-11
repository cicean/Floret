using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// The scan presentations of a person or an animal, after the reference clip.
    /// Body (near, 16.4-24 s of the clip): a white silhouette traced from the segmentation mask, a scan band that moves from
    /// the head to the feet, a warped wire grid laid over each body part as the band passes it, body text pages and the
    /// CRITERIA table filling row by row, then ASSESSMENT COMPLETE.
    /// Head (far and moving, 40-46 s): MOTION SELECT, a zoom rectangle that jumps onto the head and grows (magnification),
    /// ANALYSIS, a triangle mesh built over the face region, MAGNIFICATION / PROCESSING / RESOLUTION numbers, and finally
    /// the live crop fades to black behind the mesh. Timing and text live in LivingPages; everything here is drawing.
    /// </summary>
    class LivingView
    {
        const float GridCols = 8, GridRows = 6;
        readonly GameObject root;
        readonly ContourOutline contour;
        readonly LineMesh grids, mesh;
        readonly Transform band, cursor, zoomBorder, zoomQuad, blackQuad;
        readonly Material zoomMaterial, bandMaterial, blackMaterial, cursorMaterial;
        readonly ShadowText label, match, pages, criteria, measured, done, caption, magnification, processing;
        readonly FaceMesh face = new FaceMesh();

        int boundId = -1;
        LivingMode boundMode;
        List<BodyPart> parts = new List<BodyPart>();
        int revealedMask = -1, meshStep = -1;
        int labelShown, matchShown, pagesShown, measuredShown, doneShown, criteriaRows;
        string lastMagnification, lastProcessing;

        public LivingView(Transform parent, Material cream, Material zoomTemplate)
        {
            root = new GameObject("LivingView");
            root.transform.SetParent(parent, false);
            contour = new ContourOutline(root.transform);
            var lineColor = TerminatorHud.LineColor;
            grids = new LineMesh(root.transform, "BodyGrids", lineColor);
            // The zoom crop shader draws in queue 3001; the black backing and the mesh must come after it, or they are hidden behind it.
            mesh = new LineMesh(root.transform, "FaceMesh", TerminatorHud.MeshColor, 3100);
            bandMaterial = new Material(Shader.Find("Sprites/Default")) { color = TerminatorHud.LineColor };
            blackMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(0f, 0f, 0f, 0f), renderQueue = 3050 };
            cursorMaterial = new Material(Shader.Find("Sprites/Default")) { color = TerminatorHud.TextColor };
            zoomMaterial = zoomTemplate != null ? new Material(zoomTemplate) : null;
            if (zoomMaterial != null)
            {
                // The head is small and dark in the camera image: lift the shadows and raise the contrast of the magnified crop.
                zoomMaterial.SetFloat("_Lift", 0.35f);
                zoomMaterial.SetFloat("_Brightness", 0.30f);
                zoomMaterial.SetFloat("_Contrast", 0.35f);
            }
            band = Quad("Band", bandMaterial);
            zoomBorder = Quad("ZoomBorder", cream);
            zoomQuad = Quad("ZoomQuad", zoomMaterial != null ? zoomMaterial : cream);
            blackQuad = Quad("ZoomBlack", blackMaterial);
            cursor = Quad("Cursor", cursorMaterial);
            label = new ShadowText(root.transform, "Label", 0.0042f, TextAnchor.UpperRight);
            match = new ShadowText(root.transform, "Match", 0.0036f, TextAnchor.UpperRight);
            pages = new ShadowText(root.transform, "Pages", 0.0036f, TextAnchor.LowerRight);
            criteria = new ShadowText(root.transform, "Criteria", 0.0031f, TextAnchor.UpperLeft);
            measured = new ShadowText(root.transform, "Measured", 0.0036f, TextAnchor.LowerLeft);
            done = new ShadowText(root.transform, "Done", 0.0036f, TextAnchor.UpperLeft);
            caption = new ShadowText(root.transform, "Caption", 0.0060f, TextAnchor.UpperLeft);
            magnification = new ShadowText(root.transform, "Magnification", 0.0034f, TextAnchor.LowerLeft);
            processing = new ShadowText(root.transform, "Processing", 0.0031f, TextAnchor.UpperLeft);
            root.SetActive(false);
        }

        Transform Quad(string name, Material material)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(root.transform, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        public void Hide() => root.SetActive(false);

        public void Destroy()
        {
            contour.Destroy();
            grids.Destroy();
            mesh.Destroy();
            foreach (var m in new[] { zoomMaterial, bandMaterial, blackMaterial, cursorMaterial }) if (m != null) Object.Destroy(m);
            if (snapshot != null) { snapshot.Release(); Object.Destroy(snapshot); }
            Object.Destroy(root);
        }

        /// <summary>Body parts for the wire grids: from pose keypoints when the detector has them, else by rule. Call before the first Set of a body scan and whenever new keypoints arrive.</summary>
        public void SetParts(List<BodyPart> newParts)
        {
            parts = newParts ?? new List<BodyPart>();
            revealedMask = -1;
        }

        /// <summary>A new scan starts: forget what the previous one typed, captured and drew.</summary>
        public void Restart()
        {
            boundId = -1;
            ResetHead();
        }

        void Bind(int id, LivingMode mode)
        {
            if (id == boundId && mode == boundMode) return;
            boundId = id;
            boundMode = mode;
            revealedMask = -1;
            meshStep = -1;
            labelShown = matchShown = pagesShown = measuredShown = doneShown = 0;
            criteriaRows = 0;
            lastMagnification = lastProcessing = null;
            foreach (var t in new[] { label, match, pages, criteria, measured, done, caption, magnification, processing }) t.SetText("");
            cursor.gameObject.SetActive(false);
        }

        static void Place(Transform t, float cx, float cy, float z, float w, float h)
        {
            t.localPosition = new Vector3(cx, cy, z);
            t.localScale = new Vector3(w, h, 1f);
        }

        // Types `full` into `text` between `start` and `start + seconds`; one click per new character.
        static void Type(ShadowText text, string full, float t, float start, float seconds, ref int shown)
        {
            var count = ObjectScan.Typed(full.Length, t, start, seconds);
            if (count > shown) HudTypeSound.Typed();
            shown = count;
            text.SetText(full.Substring(0, count));
        }

        // A square cursor just after the right end of `text`, blinking at 2 Hz.
        void Cursor(ShadowText text, float z)
        {
            var b = text.WorldBounds;
            if (b.size.x <= 0f) { cursor.gameObject.SetActive(false); return; }
            var right = root.transform.InverseTransformPoint(new Vector3(b.max.x, b.center.y, b.center.z));
            const float size = 0.012f;
            cursor.gameObject.SetActive(Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.6f);
            Place(cursor, right.x + size, right.y, z, size, size);
        }

        /// <summary>
        /// Near living thing: body scan. `ll`/`ur` are the person's box in head space on the feed plane, `view` the box in
        /// image viewport coordinates, `mask` the person's segmentation mask (may be null: then no silhouette).
        /// </summary>
        public void SetBody(int id, int classId, float t, Vector3 ll, Vector3 ur, ContourFilter silhouette, bool[] hidden, bool animal)
        {
            Bind(id, LivingMode.Body);
            root.SetActive(true);
            mesh.SetActive(false);
            zoomBorder.gameObject.SetActive(false); zoomQuad.gameObject.SetActive(false); blackQuad.gameObject.SetActive(false);
            caption.SetText(""); magnification.SetText(""); processing.SetText("");
            float x0 = ll.x, y0 = ll.y, x1 = ur.x, y1 = ur.y, w = x1 - x0, h = y1 - y0, z = (ll.z + ur.z) * 0.5f;

            // Silhouette traced from the mask.
            if (silhouette != null && silhouette.Has) contour.Set(ll, ur, silhouette.Shown, hidden, LivingPages.SilhouetteProgress(t), LivingPages.SilhouetteAlpha(t));
            else contour.SetActive(false);

            // Scan band: from the top of the silhouette down to the feet.
            var bandOn = t >= LivingPages.BodyBandStart && t <= LivingPages.BodyBandEnd + 0.3f;
            band.gameObject.SetActive(bandOn);
            if (bandOn)
            {
                var by = y1 - LivingPages.BandPosition(t) * h;
                Place(band, (x0 + x1) / 2, by, z - 0.003f, w * 1.1f, 0.0024f);
            }

            // Wire grids on the parts the band has reached.
            grids.Transform.localPosition = new Vector3(x0, y0, z - 0.004f);
            grids.Transform.localScale = new Vector3(w, h, 1f);
            var mask01 = 0;
            for (var i = 0; i < parts.Count && i < 30; i++)
                if (LivingPages.PartReached(t, parts[i].Top)) mask01 |= 1 << i;
            if (mask01 != revealedMask)
            {
                revealedMask = mask01;
                grids.Clear();
                for (var i = 0; i < parts.Count && i < 30; i++)
                {
                    if ((mask01 & (1 << i)) == 0) continue;
                    var p = parts[i];
                    foreach (var line in GridLines.Build((p.A.u, p.A.v), (p.B.u, p.B.v), (p.C.u, p.C.v), (p.D.u, p.D.v), (int)GridCols, (int)GridRows, p.Bulge, 4))
                        grids.Add(new Vector3(line.from.x, line.from.y, 0f), new Vector3(line.to.x, line.to.y, 0f));
                }
                grids.Apply();
            }
            grids.SetActive(mask01 != 0);

            // Text pages, left of the body; criteria and result, right of it.
            var left = x0 - 0.015f;
            var right = x1 + 0.015f;
            Type(label, LivingPages.BodyLabel(id, animal, classId), t, LivingPages.BodyLabelAt, 0.9f, ref labelShown);
            label.SetPosition(new Vector3(left, y1 - 0.01f, z));
            Type(match, "MATCH PROBABILITY .99\nPROCEED TO\nLEVEL 480 SCAN", t, LivingPages.BodyMatchAt, 0.7f, ref matchShown);
            match.SetPosition(new Vector3(left, y1 - 0.16f, z));
            Type(pages, string.Join("\n", LivingPages.BodyPageLines), t, LivingPages.BodyPagesAt, LivingPages.BodyBandEnd - LivingPages.BodyPagesAt, ref pagesShown);
            pages.SetPosition(new Vector3(left, y0 + 0.20f, z));

            var rows = LivingPages.CriteriaRows(t);
            if (rows != criteriaRows)
            {
                if (rows > criteriaRows) HudTypeSound.Typed();
                criteriaRows = rows;
                var values = LivingPages.CriteriaValues(id);
                criteria.SetText(rows == 0 ? "" : "CRITERIA:\n" + string.Join("\n", values, 0, rows));
            }
            criteria.SetPosition(new Vector3(right, y1, z));
            Type(measured, "ALL MEASUREMENTS SET\nLEVEL 3343 TOLERANCE", t, LivingPages.BodyMeasuredAt, 0.7f, ref measuredShown);
            measured.SetPosition(new Vector3(right, y0 + 0.05f, z));
            var before = doneShown;
            Type(done, "ASSESSMENT COMPLETE\nFIT PROBABILITY 0.99\nMATCH", t, LivingPages.BodyDoneAt, 0.8f, ref doneShown);
            if (before == 0 && doneShown > 0) HudTypeSound.Done();
            done.SetPosition(new Vector3(right, y0 + 0.14f, z));
            if (doneShown >= 36) Cursor(done, z - 0.003f); else cursor.gameObject.SetActive(false);
        }

        // ---- head analysis: capture, freeze, mesh, return --------------------------------------------------------------
        RenderTexture snapshot;                 // the captured magnified head picture
        bool captured, headCached;
        float startCx, startCy, startW;         // where the small rectangle sits on the head until the picture is captured
        float cachedZ;
        string lastCaption;

        /// <summary>
        /// Far living thing: head analysis, one continuous sequence (see LivingPages): a small rectangle locks on the head
        /// (MOTION SELECT), the magnified head is CAPTURED and frozen, the rectangle grows and stays where it is, ANALYSIS is
        /// typed and a triangle mesh is built over the face on the frozen picture, the picture fades to black behind the
        /// mesh, and then the view goes back. `planeWidth` is the width of the camera image on the feed plane. `faceAt` is
        /// the nose position in box-relative coordinates (x, y) and the face width (z) from the pose model, or zero when it
        /// has not found a face: then the top of the box is used. Before the capture the target is followed; after it, the
        /// target is not needed (ContinueHead).
        /// </summary>
        public void SetHead(int id, float t, Vector3 ll, Vector3 ur, Texture camera, Rect view, bool animal, float planeWidth, Vector3 faceAt)
        {
            Bind(id, LivingMode.Head);
            if (!captured && (camera == null || zoomMaterial == null || view.width <= 0f)) { root.SetActive(false); return; }
            float z = (ll.z + ur.z) * 0.5f, w = ur.x - ll.x, h = ur.y - ll.y;
            cachedZ = z;

            if (!captured)
            {
                // The head region: centred on the nose when the pose model found a face, otherwise the top of the box.
                var headFraction = animal ? 0.30f : 0.15f;
                var hw = Mathf.Min(view.width * (animal ? 0.5f : 0.55f), view.height * headFraction * 1.1f * 0.75f);
                var headView = new Rect(view.center.x - hw / 2, view.yMax - headFraction * view.height, hw, headFraction * view.height);
                if (faceAt.z > 0f)
                {
                    var fwv = faceAt.z * view.width;
                    headView = new Rect(view.x + faceAt.x * view.width - fwv / 2, view.y + faceAt.y * view.height - fwv * 0.8f / 2, fwv, fwv * 0.8f);
                }
                if (!headCached || t < LivingPages.HeadCaptureAt)
                {
                    headCached = true;
                    startCx = ll.x + (headView.center.x - view.x) / view.width * w;
                    startCy = ll.y + (headView.center.y - view.y) / view.height * h;
                    startW = Mathf.Max(0.05f, headView.width / view.width * w * 1.4f);
                }

                // The crop of the camera image: 1.6 times the head width, in the shape of the grown rectangle.
                var cw = Mathf.Clamp(headView.width * 1.3f, 0.04f, 0.9f);
                var ch = Mathf.Clamp(cw * (4f / 3f) / 1.8f, 0.03f, 0.9f);
                var cx = Mathf.Clamp(headView.center.x - cw / 2, 0f, 1f - cw);
                var cy = Mathf.Clamp(headView.center.y - ch / 2, 0f, 1f - ch);
                if (t >= LivingPages.HeadCaptureAt)
                {
                    // Capture: the magnified head picture is copied once and held. From here on it is a still.
                    if (snapshot == null) snapshot = new RenderTexture(640, 400, 0, RenderTextureFormat.ARGB32) { name = "HeadCapture" };
                    Graphics.Blit(camera, snapshot, new Vector2(cw, ch), new Vector2(cx, cy));
                    BuildContentMesh(id);
                    captured = true;
                    zoomMaterial.SetTexture("_MainTex", snapshot);
                    zoomMaterial.SetVector("_Rect", new Vector4(0f, 0f, 1f, 1f));
                }
                else
                {
                    zoomMaterial.SetTexture("_MainTex", camera);
                    zoomMaterial.SetVector("_Rect", new Vector4(cx, cy, cw, ch));
                }
            }
            RenderHead(id, t, planeWidth);
        }

        // The mesh is built from the captured picture itself: brightness of the capture, at 96 x 60, goes to the mesh builder.
        RenderTexture meshProbe;
        Texture2D meshRead;
        void BuildContentMesh(int id)
        {
            const int mw = 96, mh = 60;
            if (meshProbe == null) meshProbe = new RenderTexture(mw, mh, 0, RenderTextureFormat.ARGB32);
            if (meshRead == null) meshRead = new Texture2D(mw, mh, TextureFormat.RGBA32, false);
            Graphics.Blit(snapshot, meshProbe);
            var previous = RenderTexture.active;
            RenderTexture.active = meshProbe;
            meshRead.ReadPixels(new Rect(0, 0, mw, mh), 0, 0, false);
            RenderTexture.active = previous;
            var px = meshRead.GetPixels32();
            var lum = new float[mw * mh];
            for (var i = 0; i < lum.Length; i++) lum[i] = (px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f) / 255f;
            face.BuildFromContent(lum, mw, mh, id * 31 + Time.frameCount);
            meshStep = -1;
        }

        /// <summary>The head analysis goes on without its target (it is on the frozen capture): used when the person is lost.</summary>
        public bool CanContinueHead => captured;

        public void ContinueHead(int id, float t, float planeWidth)
        {
            Bind(id, LivingMode.Head);
            RenderHead(id, t, planeWidth);
        }

        void RenderHead(int id, float t, float planeWidth)
        {
            root.SetActive(true);
            contour.SetActive(false);
            grids.SetActive(false);
            band.gameObject.SetActive(false);
            foreach (var s in new[] { label, match, pages, criteria, measured, done }) s.SetText("");
            var z = cachedZ;

            // The rectangle: small on the head, then it grows to 55 % of the view width and stays there, left of the middle
            // (the film puts it left of centre with the number blocks to its right).
            const float aspect = 1.8f;
            var grow = LivingPages.HeadGrow(t);
            var fw = planeWidth * LivingPages.HeadFinalFraction;
            var fh = fw / aspect;
            var fcx = -planeWidth * 0.08f;
            var fcy = planeWidth * 0.02f;
            var sw = Mathf.Max(startW, 0.05f);
            var rw = Mathf.Lerp(sw, fw, grow);
            var rh = Mathf.Lerp(sw / aspect, fh, grow);
            var rcx = Mathf.Lerp(startCx, fcx, grow);
            var rcy = Mathf.Lerp(startCy, fcy, grow);
            var fade = LivingPages.HeadAlpha(t);

            zoomBorder.gameObject.SetActive(fade > 0f);
            zoomQuad.gameObject.SetActive(fade > 0f);
            Place(zoomBorder, rcx, rcy, z - 0.001f, (rw + 0.012f) * fade, (rh + 0.012f) * fade);
            Place(zoomQuad, rcx, rcy, z - 0.002f, rw * fade, rh * fade);
            var live = LivingPages.LiveCropAlpha(t);
            blackQuad.gameObject.SetActive(live < 1f && fade > 0f);
            blackMaterial.color = new Color(0f, 0f, 0f, 1f - live);
            Place(blackQuad, rcx, rcy, z - 0.0025f, rw * fade, rh * fade);

            // The triangle mesh over the lower face region of the frozen picture, drawn progressively from the chin round.
            var progress = LivingPages.MeshProgress(t);
            var step = Mathf.FloorToInt(progress * 40f);
            mesh.SetActive(progress > 0f && fade > 0f);
            mesh.SetAlpha(fade);
            const float meshScale = 0.80f;     // the face fills about 1 / 1.3 of the crop width
            mesh.Transform.localPosition = new Vector3(rcx - rw * meshScale / 2, rcy - rh * meshScale / 2, z - 0.003f);
            mesh.Transform.localScale = new Vector3(rw * meshScale, rh * meshScale, 1f);
            if (step != meshStep)
            {
                meshStep = step;
                mesh.Clear();
                foreach (var s in face.Segments)
                    if (s.order <= progress) mesh.Add(new Vector3(s.from.x, s.from.y, 0f), new Vector3(s.to.x, s.to.y, 0f));
                mesh.Apply();
            }

            // Captions and numbers around the rectangle; the caption is typed letter by letter.
            var caption1 = LivingPages.HeadCaptionTyped(t);
            if (caption1 != lastCaption)
            {
                if (lastCaption != null && caption1.Length > lastCaption.Length) HudTypeSound.Typed();
                lastCaption = caption1;
                caption.SetText(caption1);
            }
            caption.SetPosition(new Vector3(rcx - rw / 2, rcy - rh / 2 - 0.01f, z));
            Cursor(caption, z - 0.003f);

            if (t >= LivingPages.HeadMagnifyAt && fade > 0f)
            {
                var text = "MAGNIFICATION:\n" + LivingPages.Magnification(id, t);
                if (text != lastMagnification) { lastMagnification = text; magnification.SetText(text); }
                magnification.SetPosition(new Vector3(rcx - rw / 2, rcy + rh / 2 + 0.012f, z));
            }
            if (t >= LivingPages.HeadProcessingAt && fade > 0f)
            {
                // While the mesh stands alone the right-hand blocks keep refreshing (CODE: VECTOR: in the clip).
                var text = t >= LivingPages.HeadBlackAt + LivingPages.HeadBlackSeconds ? LivingPages.Vector(id, t) + "\n\n" + LivingPages.Processing(id, t) : LivingPages.Processing(id, t);
                if (text != lastProcessing) { lastProcessing = text; processing.SetText(text); }
                processing.SetPosition(new Vector3(rcx + rw / 2 + 0.015f, rcy + rh / 2, z));
            }
            if (fade <= 0f) { magnification.SetText(""); processing.SetText(""); caption.SetText(""); cursor.gameObject.SetActive(false); }
        }

        /// <summary>Call when a head analysis ends, so the next one captures afresh.</summary>
        public void ResetHead()
        {
            captured = false;
            headCached = false;
            lastCaption = null;
            meshStep = -1;
            if (zoomMaterial != null) zoomMaterial.SetTexture("_MainTex", null);
        }
    }
}
