using NUnit.Framework;

namespace Floret.Tests
{
    public class BoilClockTests
    {
        [Test]
        public void Step_IsConstantWithinOneDrawing()
        {
            Assert.AreEqual(BoilClock.Step(1.00f, 12f), BoilClock.Step(1.08f, 12f));
        }

        [Test]
        public void Step_AdvancesTwelveTimesPerSecond()
        {
            Assert.AreEqual(12, BoilClock.Step(1f, 12f) - BoilClock.Step(0f, 12f));
            Assert.AreEqual(24, BoilClock.Step(3f, 12f) - BoilClock.Step(1f, 12f));
        }

        [Test]
        public void Step_ZeroOrNegativeRate_StaysAtZero()
        {
            Assert.AreEqual(0, BoilClock.Step(5f, 0f));
            Assert.AreEqual(0, BoilClock.Step(5f, -3f));
        }

        [Test]
        public void Seed_StaysBelowPeriod()
        {
            for (var t = 0f; t < 600f; t += 7.3f)
                Assert.Less(BoilClock.Seed(t, 12f), 997f);
        }
    }
}
