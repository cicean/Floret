using NUnit.Framework;

namespace Floret.Tests
{
    public class ToonTests
    {
        [Test]
        public void Bounce_KeepsVolume_AndStaysWithinAmount()
        {
            for (var t = 0f; t < 5f; t += 0.037f)
            {
                var (sx, sy) = SquashStretch.Bounce(t, 1.3f, 0.08f);
                Assert.AreEqual(1f, sx * sy, 1e-4f);
                Assert.That(sy, Is.InRange(1f - 0.08f - 1e-4f, 1f + 0.08f + 1e-4f));
            }
        }

        [Test]
        public void Bounce_IsStepped_ConstantWithinOneFrame()
        {
            var a = SquashStretch.Bounce(1.0f, 0f);
            var b = SquashStretch.Bounce(1.0f + 0.5f / SquashStretch.StepHz, 0f);
            Assert.AreEqual(a.sy, b.sy, 1e-6f);
        }

        [Test]
        public void Bounce_RepeatsOnTheBeat()
        {
            var period = 1f / SquashStretch.BeatHz;
            var a = SquashStretch.Bounce(2f, 0.4f);
            var b = SquashStretch.Bounce(2f + 3 * period, 0.4f);
            Assert.AreEqual(a.sy, b.sy, 0.03f);
        }

        [Test]
        public void PopIn_StartsAtZero_EndsAtOne_AndOvershoots()
        {
            Assert.AreEqual(0f, SquashStretch.PopIn(0f));
            Assert.AreEqual(1f, SquashStretch.PopIn(1f));
            var max = 0f;
            for (var t = 0f; t <= 1f; t += 0.02f) max = System.Math.Max(max, SquashStretch.PopIn(t));
            Assert.Greater(max, 1.02f);
        }

        [Test]
        public void EveryCocoClass_HasAKit_WithSaneNumbers()
        {
            for (var id = -1; id < 85; id++)
            {
                var k = ToonKit.For(id);
                Assert.That(k.FaceX, Is.InRange(0f, 1f));
                Assert.That(k.FaceY, Is.InRange(0f, 1f));
                Assert.That(k.FaceSize, Is.InRange(0.05f, 0.5f));
            }
        }

        [Test]
        public void Person_HasTheFaceHigherThanAnObject()
        {
            Assert.IsTrue(ToonKit.For(0).Person);
            Assert.Greater(ToonKit.For(0).FaceY, ToonKit.For(41).FaceY);
        }
    }
}
