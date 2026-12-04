using NUnit.Framework;

namespace Floret.Tests
{
    public class CupheadLutTests
    {
        [Test]
        public void NoHue_GrayInputGivesTheRampTone()
        {
            CupheadLut.Evaluate(0.5f, 0.5f, 0.5f, 1f, 0.8f, 0f, out var r, out var g, out var b);
            var tone = RedRamp.Tone(0.5f, 0f, 0f, 0.8f, 1f);
            CupheadRamp.Evaluate(tone, out var er, out var eg, out var eb);
            Assert.AreEqual(er, r, 1e-4f);
            Assert.AreEqual(eg, g, 1e-4f);
            Assert.AreEqual(eb, b, 1e-4f);
        }

        [Test]
        public void Hue_KeepsABlueInputBluerThanAnOrangeOne()
        {
            CupheadLut.Evaluate(0.2f, 0.4f, 0.8f, 1f, 0.8f, 0.6f, out var r1, out _, out var b1);
            CupheadLut.Evaluate(0.8f, 0.5f, 0.2f, 1f, 0.8f, 0.6f, out var r2, out _, out var b2);
            Assert.Greater(b1 / r1, b2 / r2);
        }

        [Test]
        public void Output_StaysInRange_AndDarkestIsNotBlack()
        {
            CupheadLut.Evaluate(0f, 0f, 0f, 1f, 0.8f, 0.6f, out var r0, out var g0, out var b0);
            Assert.Greater(r0 + g0 + b0, 0.2f);
            for (var i = 0; i <= 10; i++)
            {
                CupheadLut.Evaluate(i / 10f, 1f - i / 10f, 0.5f, 2f, 0.8f, 1.5f, out var r, out var g, out var b);
                Assert.That(r, Is.InRange(0f, 1f)); Assert.That(g, Is.InRange(0f, 1f)); Assert.That(b, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Fill_ProducesSizeCubedEntries_RedFastest()
        {
            var size = 4;
            var colors = new UnityEngine.Color[size * size * size];
            CupheadLut.Fill(colors, size, 1f, 0.8f, 0f);
            CupheadLut.Evaluate(1f, 0f, 0f, 1f, 0.8f, 0f, out var r, out var g, out var b);   // red input, index 3
            Assert.AreEqual(r, colors[3].r, 1e-4f);
            CupheadLut.Evaluate(0f, 1f, 0f, 1f, 0.8f, 0f, out r, out g, out b);               // green input, index (size-1)*size
            Assert.AreEqual(g, colors[(size - 1) * size].g, 1e-4f);
        }
    }
}
