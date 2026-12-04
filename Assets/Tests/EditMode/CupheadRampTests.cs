using NUnit.Framework;
using System.Collections.Generic;

namespace Floret.Tests
{
    public class CupheadRampTests
    {
        [Test]
        public void Ramp_IsFlatInsideABand()
        {
            CupheadRamp.Evaluate(0.02f, out var r0, out var g0, out var b0);
            CupheadRamp.Evaluate(0.07f, out var r1, out var g1, out var b1);
            Assert.AreEqual(r0, r1, 1e-5f);
            Assert.AreEqual(g0, g1, 1e-5f);
            Assert.AreEqual(b0, b1, 1e-5f);
        }

        [Test]
        public void Ramp_HasFiveFlatTones_AndOnlyGetsBrighter()
        {
            var tones = new HashSet<float>();
            var last = -1f;
            for (var i = 0; i <= 255; i++)
            {
                CupheadRamp.Evaluate(i / 255f, out var r, out var g, out var b);
                var sum = r + g + b;
                Assert.GreaterOrEqual(sum, last - 1e-5f);
                last = sum;
                if (i % 255 == 0 || (i * 5) % 255 < 5) continue;
                if (((i / 255f) * 5f) % 1f < 0.45f) tones.Add(System.MathF.Round(sum, 3));
            }
            Assert.AreEqual(CupheadRamp.Bands, tones.Count);
        }

        [Test]
        public void Ramp_StaysWarm_AndNotBlack()
        {
            CupheadRamp.Evaluate(0f, out var r0, out var g0, out var b0);
            Assert.Greater(r0 + g0 + b0, 0.2f);          // darkest tone is brown, not black (black is for the ink)
            for (var i = 0; i <= 20; i++)
            {
                CupheadRamp.Evaluate(i / 20f, out var r, out _, out var b);
                Assert.Greater(r, b);                    // never cool or neon
            }
        }
    }
}
