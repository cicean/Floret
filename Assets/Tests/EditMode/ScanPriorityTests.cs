using NUnit.Framework;

namespace Floret.Tests
{
    public class ScanPriorityTests
    {
        [Test]
        public void PeopleAreScannedBeforeNearerObjects()
        {
            var q = new ScanQueue { PriorityOf = id => id >= 1000000 ? 2 : 0 };
            var targets = new[] { (5, 0.0f, 0.0f, 0f), (1000001, 0.6f, 0.4f, 0f) };
            q.Update(0.01f, targets);
            Assert.AreEqual(1000001, q.Current, "the person, though farther from the centre, comes first");
        }

        [Test]
        public void BigObjectsComeBeforeSmallOnes_NearestFirstWithinAClass()
        {
            var q = new ScanQueue { PriorityOf = id => id == 7 || id == 8 ? 1 : 0 };
            var targets = new[] { (3, 0.0f, 0.0f, 0f), (7, 0.5f, 0.5f, 0f), (8, 0.2f, 0.1f, 0f) };
            q.Update(0.01f, targets);
            Assert.AreEqual(8, q.Current);
        }
    }
}
