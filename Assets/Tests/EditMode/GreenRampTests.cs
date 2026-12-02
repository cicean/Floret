using NUnit.Framework;

namespace Floret.Tests
{
    public class GreenRampTests
    {
        [Test]
        public void GreenRamp_BlackAtZero_YellowGreenAtOne()
        {
            GreenRamp.Evaluate(0f, out var r0, out var g0, out var b0);
            Assert.AreEqual(0f, r0 + g0 + b0, 1e-5f);
            GreenRamp.Evaluate(1f, out var r1, out var g1, out var b1);
            Assert.AreEqual(1f, g1, 1e-5f);
            Assert.Greater(r1, 0.7f);      // highlights go yellow-green
            Assert.Less(b1, g1);
        }

        [Test]
        public void GreenRamp_GreenIsAlwaysStrongest_AndGetsBrighter()
        {
            var last = -1f;
            for (var i = 0; i <= 20; i++)
            {
                GreenRamp.Evaluate(i / 20f, out var r, out var g, out var b);
                Assert.GreaterOrEqual(g, r - 1e-5f);
                Assert.GreaterOrEqual(g, b - 1e-5f);
                Assert.GreaterOrEqual(r + g + b, last - 1e-5f);
                last = r + g + b;
            }
            GreenRamp.Evaluate(0.55f, out var mr, out var mg, out _);
            Assert.Greater(mg, 0.45f);
            Assert.Less(mr, 0.15f);
        }
    }
}
