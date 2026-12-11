using System;
using System.Linq;
using NUnit.Framework;

namespace Floret.Tests
{
    public class ContentMeshTests
    {
        const int W = 96, H = 60;

        static float[] Picture(int seed)
        {
            var rnd = new Random(seed);
            var lum = new float[W * H];
            // a few bright and dark blobs at seed-dependent places: "features"
            for (var k = 0; k < 6; k++)
            {
                int cx = 20 + rnd.Next(56), cy = 12 + rnd.Next(36), r = 3 + rnd.Next(5);
                var v = (float)rnd.NextDouble();
                for (var y = 0; y < H; y++)
                    for (var x = 0; x < W; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r) lum[y * W + x] = v;
            }
            return lum;
        }

        [Test]
        public void BuildFromContent_GivesAMeshInsideTheWindow()
        {
            var m = new FaceMesh();
            m.BuildFromContent(Picture(1), W, H, 1);
            Assert.GreaterOrEqual(m.Segments.Count, 60);
            foreach (var s in m.Segments)
            {
                Assert.GreaterOrEqual(s.from.x, -0.01f); Assert.LessOrEqual(s.from.x, 1.01f);
                Assert.GreaterOrEqual(s.from.y, -0.01f); Assert.LessOrEqual(s.from.y, 1.01f);
                Assert.GreaterOrEqual(s.order, 0f); Assert.LessOrEqual(s.order, 1f);
            }
        }

        [Test]
        public void BuildFromContent_DifferentPicturesGiveDifferentMeshes()
        {
            var a = new FaceMesh(); a.BuildFromContent(Picture(1), W, H, 1);
            var b = new FaceMesh(); b.BuildFromContent(Picture(2), W, H, 1);
            var sa = a.Segments.Select(s => (Math.Round(s.from.x, 3), Math.Round(s.from.y, 3), Math.Round(s.to.x, 3), Math.Round(s.to.y, 3))).ToHashSet();
            var sb = b.Segments.Select(s => (Math.Round(s.from.x, 3), Math.Round(s.from.y, 3), Math.Round(s.to.x, 3), Math.Round(s.to.y, 3))).ToHashSet();
            var common = sa.Intersect(sb).Count();
            Assert.Less(common, Math.Min(sa.Count, sb.Count) / 2, "two different pictures must not give the same mesh");
        }

        [Test]
        public void BuildFromContent_RebuildReplacesTheOldMesh()
        {
            var m = new FaceMesh();
            m.BuildFromContent(Picture(3), W, H, 1);
            var first = m.Segments.Count;
            m.BuildFromContent(Picture(3), W, H, 1);
            Assert.AreEqual(first, m.Segments.Count);
        }
    }
}
