using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>A set of thin lines drawn as one mesh (1 px lines): wire grids, the face mesh, small marks.</summary>
    class LineMesh
    {
        readonly GameObject go;
        readonly Mesh mesh;
        readonly Material material;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> indices = new List<int>();

        public Transform Transform => go.transform;

        public LineMesh(Transform parent, string name, Color color, int renderQueue = 3000)
        {
            go = new GameObject(name);
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Shader.Find("Sprites/Default")) { color = color, renderQueue = renderQueue };
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void SetActive(bool on) => go.SetActive(on);

        public void SetAlpha(float alpha)
        {
            var c = material.color;
            c.a = alpha;
            material.color = c;
        }

        public void Clear()
        {
            vertices.Clear();
            indices.Clear();
        }

        public void Add(Vector3 a, Vector3 b)
        {
            indices.Add(vertices.Count);
            vertices.Add(a);
            indices.Add(vertices.Count);
            vertices.Add(b);
        }

        /// <summary>Uploads what was added since Clear.</summary>
        public void Apply()
        {
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(2f, 2f, 1f));   // boxes are in unit coordinates, scaled by the transform
        }

        public void Destroy()
        {
            if (material != null) Object.Destroy(material);
            if (mesh != null) Object.Destroy(mesh);
            if (go != null) Object.Destroy(go);
        }
    }
}
