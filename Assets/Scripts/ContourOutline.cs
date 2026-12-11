using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// The thin line round a target: the smooth closed contour from ContourTracer / ContourFilter, drawn as a strip of quads
    /// in the target's plane (about 2 px wide at arm's length). The pen follows the line itself, from the topmost point
    /// clockwise, so the line is traced along its length; where the line runs inside a nearer target's silhouette it is
    /// dashed (hidden-line convention). Used for objects and for the near body scan.
    /// </summary>
    class ContourOutline
    {
        const float HalfWidth = 0.0016f;           // metres on the feed plane
        readonly GameObject go;
        readonly Mesh mesh;
        readonly Material material;
        readonly System.Collections.Generic.List<Vector3> vertices = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<int> indices = new System.Collections.Generic.List<int>();
        readonly System.Collections.Generic.List<Color32> colours = new System.Collections.Generic.List<Color32>();

        public ContourOutline(Transform parent)
        {
            go = new GameObject("Outline");
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Outline" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Shader.Find("Sprites/Default")) { color = TerminatorHud.LineColor, renderQueue = 3010 };
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void SetActive(bool on) => go.SetActive(on);

        /// <summary>
        /// `ll` and `ur` are the target's box corners in head space on the feed plane; `pts` the contour, box-relative x, y pairs;
        /// `hidden` (may be null) marks the points that lie behind a nearer target; `progress` 0..1 how much of the line the pen
        /// has drawn; `alpha` the opacity.
        /// </summary>
        public void Set(Vector3 ll, Vector3 ur, float[] pts, bool[] hidden, float progress, float alpha)
        {
            if (pts == null || pts.Length < 6 || alpha <= 0f || progress <= 0f) { go.SetActive(false); return; }
            go.SetActive(true);
            var c = material.color; c.a = alpha; material.color = c;

            var n = pts.Length / 2;
            var z = (ll.z + ur.z) * 0.5f - 0.002f;
            float w = ur.x - ll.x, h = ur.y - ll.y;
            vertices.Clear(); indices.Clear(); colours.Clear();
            var drawn = Mathf.Min(n, Mathf.CeilToInt(progress * n));
            var penFrom = progress < 1f ? Mathf.Max(0, drawn - 6) : n;       // the front of the pen is a little bolder
            for (var i = 0; i < drawn; i++)
            {
                var j = (i + 1) % n;
                if (hidden != null && hidden[i] && hidden[j] && ((i / 3) & 1) == 1) continue;       // dashed behind a nearer target
                Vector2 a = new Vector2(ll.x + pts[i * 2] * w, ll.y + pts[i * 2 + 1] * h);
                Vector2 b = new Vector2(ll.x + pts[j * 2] * w, ll.y + pts[j * 2 + 1] * h);
                var d = b - a;
                if (d.sqrMagnitude < 1e-12f) continue;
                d.Normalize();
                var nrm = new Vector2(-d.y, d.x) * (HalfWidth * (i >= penFrom ? 1.7f : 1f));
                var k = vertices.Count;
                vertices.Add(new Vector3(a.x + nrm.x, a.y + nrm.y, z));
                vertices.Add(new Vector3(a.x - nrm.x, a.y - nrm.y, z));
                vertices.Add(new Vector3(b.x + nrm.x, b.y + nrm.y, z));
                vertices.Add(new Vector3(b.x - nrm.x, b.y - nrm.y, z));
                for (var q = 0; q < 4; q++) colours.Add(new Color32(255, 255, 255, 255));
                indices.Add(k); indices.Add(k + 2); indices.Add(k + 1);
                indices.Add(k + 1); indices.Add(k + 2); indices.Add(k + 3);
            }
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>
        /// Straight segments in box-relative coordinates (x0, y0, x1, y1 each), drawn one after the other as `progress` runs 0..1 (a wire-frame
        /// solid: the pen draws the front face, then the edges that run back).
        /// </summary>
        public void SetSegments(Vector3 ll, Vector3 ur, IList<Vector4> segments, float progress, float alpha)
        {
            if (segments == null || segments.Count == 0 || alpha <= 0f || progress <= 0f) { go.SetActive(false); return; }
            go.SetActive(true);
            var c = material.color; c.a = alpha; material.color = c;
            var z = (ll.z + ur.z) * 0.5f - 0.002f;
            float w = ur.x - ll.x, h = ur.y - ll.y;
            vertices.Clear(); indices.Clear(); colours.Clear();
            var total = progress * segments.Count;
            for (var i = 0; i < segments.Count && i < Mathf.CeilToInt(total); i++)
            {
                var sgm = segments[i];
                var f = Mathf.Min(1f, total - i);
                Vector2 a = new Vector2(ll.x + sgm.x * w, ll.y + sgm.y * h);
                Vector2 b0 = new Vector2(ll.x + sgm.z * w, ll.y + sgm.w * h);
                var b = Vector2.Lerp(a, b0, f);
                var d = b - a;
                if (d.sqrMagnitude < 1e-12f) continue;
                d.Normalize();
                var nrm = new Vector2(-d.y, d.x) * HalfWidth;
                var e = d * HalfWidth;                    // a little overshoot so the corners close
                a -= e; b += e;
                var k = vertices.Count;
                vertices.Add(new Vector3(a.x + nrm.x, a.y + nrm.y, z));
                vertices.Add(new Vector3(a.x - nrm.x, a.y - nrm.y, z));
                vertices.Add(new Vector3(b.x + nrm.x, b.y + nrm.y, z));
                vertices.Add(new Vector3(b.x - nrm.x, b.y - nrm.y, z));
                for (var q = 0; q < 4; q++) colours.Add(new Color32(255, 255, 255, 255));
                indices.Add(k); indices.Add(k + 2); indices.Add(k + 1);
                indices.Add(k + 1); indices.Add(k + 2); indices.Add(k + 3);
            }
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        public void Destroy()
        {
            if (material != null) Object.Destroy(material);
            if (mesh != null) Object.Destroy(mesh);
            if (go != null) Object.Destroy(go);
        }
    }
}
