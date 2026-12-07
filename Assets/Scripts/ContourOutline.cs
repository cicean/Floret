using System.Collections.Generic;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// A thin white outline of a silhouette: a quad over the target's box whose shader (Floret/ObjectOutline) draws the
    /// contour of the target's segmentation mask, traced like a pen and dashed where a nearer object covers it. Used for
    /// objects and for the near living-thing body scan.
    /// </summary>
    class ContourOutline
    {
        static readonly int[] OccluderIds = { Shader.PropertyToID("_Occ0"), Shader.PropertyToID("_Occ1"), Shader.PropertyToID("_Occ2"), Shader.PropertyToID("_Occ3") };
        readonly Transform quad;
        readonly Material material;

        public ContourOutline(Transform parent, Material template)
        {
            material = new Material(template);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "Outline";
            q.transform.SetParent(parent, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            quad = q.transform;
        }

        public void SetActive(bool on) => quad.gameObject.SetActive(on);

        /// <summary>Corners in head space on the feed plane; `view` is the box in image viewport coordinates, `pad` the letterbox bar.</summary>
        public void Set(Vector3 lowerLeft, Vector3 upperRight, Texture mask, Rect view, float pad, float progress, float alpha, IList<Vector4> occluders)
        {
            var z = (lowerLeft.z + upperRight.z) * 0.5f;
            quad.gameObject.SetActive(true);
            quad.localPosition = new Vector3((lowerLeft.x + upperRight.x) / 2, (lowerLeft.y + upperRight.y) / 2, z - 0.002f);
            quad.localScale = new Vector3(upperRight.x - lowerLeft.x, upperRight.y - lowerLeft.y, 1f);
            material.SetTexture("_MaskTex", mask);
            material.SetVector("_Rect", new Vector4(view.x, view.y, view.width, view.height));
            material.SetVector("_MaskParams", new Vector4(1f - 2f * pad, pad, 0f, 0f));
            material.SetFloat("_Progress", progress);
            material.SetFloat("_Alpha", alpha);
            for (var k = 0; k < 4; k++)
                material.SetVector(OccluderIds[k], occluders != null && k < occluders.Count ? occluders[k] : Vector4.zero);
        }

        public void Destroy()
        {
            if (material != null) Object.Destroy(material);
            if (quad != null) Object.Destroy(quad.gameObject);
        }
    }
}
