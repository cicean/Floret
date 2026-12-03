using System.Collections.Generic;
using NUnit.Framework;

namespace Floret.Tests
{
    public class ObjectScanTests
    {
        static readonly List<(int, float)> None = new List<(int, float)>();

        static void Run(GazeScan g, float seconds, params (int id, float area)[] c)
        {
            var list = new List<(int id, float area)>(c);
            for (var t = 0f; t < seconds; t += 0.05f) g.Update(0.05f, list);
        }

        [Test]
        public void Gaze_NeedsDwellBeforeScanning()
        {
            var g = new GazeScan();
            Run(g, 0.3f, (1, 0.2f));
            Assert.AreEqual(0, g.Scanned);
            Run(g, 0.3f, (1, 0.2f));
            Assert.AreEqual(1, g.Scanned);
        }

        [Test]
        public void Gaze_SmallerBoxWins()
        {
            var g = new GazeScan();
            Run(g, 0.7f, (1, 0.5f), (2, 0.1f));
            Assert.AreEqual(2, g.Scanned);
        }

        [Test]
        public void Gaze_ReleasesAfterLookingAway_AndFades()
        {
            var g = new GazeScan();
            Run(g, 0.8f, (1, 0.2f));
            Assert.AreEqual(1f, g.Alpha, 1e-3f);
            Run(g, 0.2f);
            Assert.AreEqual(1, g.Scanned);                // short glance away keeps the scan
            Run(g, 0.3f);
            Assert.AreEqual(0, g.Scanned);
            Run(g, 0.4f);
            Assert.AreEqual(0f, g.Alpha, 1e-3f);
            Assert.AreEqual(0, g.Shown);
        }

        [Test]
        public void Gaze_Flicker_DoesNotScan()
        {
            var g = new GazeScan();
            for (var i = 0; i < 10; i++) { Run(g, 0.2f, (1, 0.2f)); Run(g, 0.5f); }
            Assert.AreEqual(0, g.Scanned);
        }

        [Test]
        public void ObjectScan_SameIdSameText()
        {
            Assert.AreEqual(ObjectScan.Label(7, 3), ObjectScan.Label(7, 3));
            Assert.AreEqual(ObjectScan.Table(7), ObjectScan.Table(7));
            Assert.AreNotEqual(ObjectScan.Table(7)[0], ObjectScan.Table(8)[0]);
            StringAssert.Contains("HARLEY-DAVIDSON", ObjectScan.Label(1, 3));
        }

        [Test]
        public void ObjectScan_SequenceOrder()
        {
            Assert.Less(ObjectScan.CounterAt, ObjectScan.LabelAt);
            Assert.Less(ObjectScan.LabelAt + ObjectScan.LabelSeconds, ObjectScan.TableAt + 1e-4f);
            Assert.Less(ObjectScan.TableAt + ObjectScan.TableSeconds, ObjectScan.AssessAt + 1e-4f);
            Assert.Less(ObjectScan.AssessAt, 2f);
            Assert.IsFalse(ObjectScan.ShowAssess(1.0f));
            Assert.IsTrue(ObjectScan.ShowAssess(1.8f));
            Assert.AreEqual(0, ObjectScan.Typed(10, 0.3f, ObjectScan.LabelAt, ObjectScan.LabelSeconds));
            Assert.AreEqual(10, ObjectScan.Typed(10, 1.2f, ObjectScan.LabelAt, ObjectScan.LabelSeconds));
        }

        [Test]
        public void ClickLimiter_CapsRate()
        {
            var l = new ClickLimiter(30f);
            var n = 0;
            for (var t = 0f; t < 1f; t += 0.005f) if (l.Allow(t)) n++;
            Assert.LessOrEqual(n, 31);
            Assert.GreaterOrEqual(n, 28);
        }
    }
}
