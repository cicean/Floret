using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Minecraft stand-ins for detected objects. Every person and object the detector tracks (COCO classes: laptop, tv,
    /// bowl, cup, bottle, chair, couch, ...) gets a block model drawn over it: a relief of cubes from
    /// <see cref="BlockSprites"/>, sized to the detected box, tilted a little so top and side faces show. Models come
    /// and go with the tracks and slide with the detector's smoothed boxes. Privacy: only boxes and class numbers are used.
    /// </summary>
    public class MinecraftObjects : MonoBehaviour
    {
        [Tooltip("Material with shader Floret/MinecraftBlock.")]
        [SerializeField] Material blockMaterial;
        [Tooltip("Cubes along the longer side of an object.")]
        [SerializeField, Range(6, 16)] int cubesAcross = 12;
        [Tooltip("Tilt (degrees) that lets the top and side faces of the cubes show.")]
        [SerializeField] float yawTilt = 24f, pitchTilt = 16f;
        [SerializeField] float followSpeed = 18f;

        static readonly Color[] Palette = BuildPalette();

        class Model
        {
            public GameObject Go;
            public MeshFilter Filter;
            public int ClassId, Cols, Rows;
            public Vector3 Position, Scale;
            public bool Fresh = true;
            public float Seen;
        }

        readonly Dictionary<int, Model> models = new Dictionary<int, Model>();
        readonly List<PersonDetector.Detection> detections = new List<PersonDetector.Detection>();
        readonly List<int> gone = new List<int>();
        readonly Dictionary<(int, int, int), Mesh> meshes = new Dictionary<(int, int, int), Mesh>();
        PersonDetector detector;
        Transform head;

        static Color[] BuildPalette()
        {
            var p = new Color[BlockSprites.PaletteSize];
            p[BlockSprites.Grass] = new Color(0.50f, 0.70f, 0.22f);
            p[BlockSprites.Leaves] = new Color(0.22f, 0.50f, 0.16f);
            p[BlockSprites.Dirt] = new Color(0.59f, 0.43f, 0.30f);
            p[BlockSprites.Planks] = new Color(0.64f, 0.52f, 0.30f);
            p[BlockSprites.Sand] = new Color(0.86f, 0.80f, 0.58f);
            p[BlockSprites.Stone] = new Color(0.50f, 0.50f, 0.50f);
            p[BlockSprites.Clay] = new Color(0.64f, 0.66f, 0.72f);
            p[BlockSprites.Water] = new Color(0.20f, 0.32f, 0.78f);
            p[BlockSprites.Red] = new Color(0.70f, 0.18f, 0.16f);
            p[BlockSprites.Yellow] = new Color(0.92f, 0.80f, 0.20f);
            p[BlockSprites.Orange] = new Color(0.85f, 0.45f, 0.15f);
            p[BlockSprites.Purple] = new Color(0.50f, 0.25f, 0.70f);
            p[BlockSprites.Cyan] = new Color(0.25f, 0.70f, 0.75f);
            p[BlockSprites.Pink] = new Color(0.90f, 0.55f, 0.65f);
            p[BlockSprites.DarkPlanks] = new Color(0.30f, 0.20f, 0.10f);
            p[BlockSprites.Black] = new Color(0.07f, 0.07f, 0.09f);
            p[BlockSprites.White] = new Color(0.93f, 0.93f, 0.93f);
            p[BlockSprites.DarkStone] = new Color(0.26f, 0.26f, 0.28f);
            p[BlockSprites.Skin] = new Color(0.78f, 0.58f, 0.46f);
            p[BlockSprites.Blue] = new Color(0.22f, 0.25f, 0.55f);
            p[BlockSprites.Gray] = new Color(0.68f, 0.68f, 0.70f);
            p[BlockSprites.Brown] = new Color(0.36f, 0.24f, 0.14f);
            return p;
        }

        void Start()
        {
            detector = FindAnyObjectByType<PersonDetector>();
            head = transform.parent != null ? transform.parent : transform;
        }

        void LateUpdate()
        {
            if (detector == null) return;
            detector.CopyDetections(detections);
            var follow = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);

            foreach (var d in detections)
            {
                if (!Layout(d, out var centre, out var size)) continue;
                if (!models.TryGetValue(d.Id, out var m))
                {
                    m = new Model { Go = new GameObject("Block model " + d.Id), ClassId = d.ClassId };
                    m.Go.transform.SetParent(transform, false);
                    m.Filter = m.Go.AddComponent<MeshFilter>();
                    var r = m.Go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = blockMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    models[d.Id] = m;
                }
                m.Seen = Time.unscaledTime;

                // Grid from the box shape; only change it when the shape moved clearly, so cubes do not flicker.
                var cell = Mathf.Max(size.x, size.y) / cubesAcross;
                var cols = Mathf.Clamp(Mathf.RoundToInt(size.x / cell), 3, 16);
                var rows = Mathf.Clamp(Mathf.RoundToInt(size.y / cell), 3, 16);
                if (m.Fresh || m.ClassId != d.ClassId || Mathf.Abs(cols - m.Cols) >= 2 || Mathf.Abs(rows - m.Rows) >= 2)
                {
                    m.ClassId = d.ClassId; m.Cols = cols; m.Rows = rows;
                    m.Filter.sharedMesh = MeshFor(d.ClassId, cols, rows);
                }

                var scale = new Vector3(size.x, size.y, size.x);
                if (m.Fresh) { m.Position = centre; m.Scale = scale; m.Fresh = false; }
                else { m.Position = Vector3.Lerp(m.Position, centre, follow); m.Scale = Vector3.Lerp(m.Scale, scale, follow); }

                var away = m.Position - head.position;
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
                m.Go.transform.SetPositionAndRotation(m.Position,
                    Quaternion.LookRotation(away.normalized) * Quaternion.Euler(pitchTilt, 0f, 0f) * Quaternion.Euler(0f, yawTilt, 0f));
                m.Go.transform.localScale = m.Scale;
            }

            gone.Clear();
            foreach (var kv in models)
                if (Time.unscaledTime - kv.Value.Seen > 0.2f) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(models[id].Go); models.Remove(id); }
        }

        // Box corners to a centre and a width/height as seen from the head.
        bool Layout(PersonDetector.Detection d, out Vector3 centre, out Vector2 size)
        {
            centre = (d.LowerLeft + d.UpperRight) * 0.5f;
            var toBox = centre - head.position;
            toBox.y = 0f;
            size = Vector2.zero;
            if (toBox.sqrMagnitude < 1e-4f) return false;
            var right = Vector3.Cross(Vector3.up, toBox.normalized);
            var diag = d.UpperRight - d.LowerLeft;
            size = new Vector2(Mathf.Abs(Vector3.Dot(diag, right)), Mathf.Abs(diag.y));
            return size.x > 0.02f && size.y > 0.02f;
        }

        // One mesh per (class, columns, rows): x and y in -0.5..0.5, z from 0 (the front plane) away from the viewer in
        // units of one cell width, so a root scale of (width, height, width) gives cubes.
        Mesh MeshFor(int classId, int cols, int rows)
        {
            var key = (classId, cols, rows);
            if (meshes.TryGetValue(key, out var cached)) return cached;

            var depth = new int[cols, rows];
            var block = new int[cols, rows];
            for (var i = 0; i < cols; i++)
                for (var j = 0; j < rows; j++)
                {
                    var c = BlockSprites.Sample(classId, (i + 0.5f) / cols, (j + 0.5f) / rows);
                    block[i, j] = c.Block;
                    depth[i, j] = c.Solid ? c.Depth : 0;
                }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols32 = new List<Color>();
            var tris = new List<int>();
            var cw = 1f / cols;
            var ch = 1f / rows;

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
            {
                var o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (var k = 0; k < 4; k++) { norms.Add(n); cols32.Add(col); }
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.Add(o); tris.Add(o + 2); tris.Add(o + 1); tris.Add(o); tris.Add(o + 3); tris.Add(o + 2);
            }

            for (var i = 0; i < cols; i++)
                for (var j = 0; j < rows; j++)
                {
                    var dz = depth[i, j];
                    if (dz == 0) continue;
                    var seed = Mathf.Abs(Mathf.Sin(i * 12.9898f + j * 78.233f + classId)) % 1f;
                    var col = Palette[block[i, j]] * (0.94f + 0.12f * seed);
                    col.a = seed;
                    var x0 = i * cw - 0.5f; var x1 = x0 + cw;
                    var y0 = j * ch - 0.5f; var y1 = y0 + ch;
                    var z1 = dz * cw;
                    // Front face (toward the viewer, normal -z; wound so it faces -z).
                    Quad(new Vector3(x0, y0, 0), new Vector3(x0, y1, 0), new Vector3(x1, y1, 0), new Vector3(x1, y0, 0), Vector3.back, col);
                    if (j == rows - 1 || depth[i, j + 1] < dz)
                        Quad(new Vector3(x0, y1, 0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, 0), Vector3.up, col);
                    if (j == 0 || depth[i, j - 1] < dz)
                        Quad(new Vector3(x0, y0, z1), new Vector3(x0, y0, 0), new Vector3(x1, y0, 0), new Vector3(x1, y0, z1), Vector3.down, col);
                    if (i == 0 || depth[i - 1, j] < dz)
                        Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, 0), new Vector3(x0, y0, 0), Vector3.left, col);
                    if (i == cols - 1 || depth[i + 1, j] < dz)
                        Quad(new Vector3(x1, y0, 0), new Vector3(x1, y1, 0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, col);
                }

            var mesh = new Mesh { name = $"Block {classId} {cols}x{rows}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols32);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            meshes[key] = mesh;
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var m in meshes.Values) if (m != null) Destroy(m);
        }
    }
}
