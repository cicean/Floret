using System.Collections.Generic;
using NUnit.Framework;

namespace Floret.Tests
{
    public class ObjectScanTests
    {
        // Runs the queue for `seconds` and returns the ids scanned, in order of first appearance.
        static List<int> Run(ScanQueue q, float seconds, List<int> order, params (int id, float x, float y, float seconds)[] objs)
        {
            var list = new List<(int id, float x, float y, float seconds)>(objs);
            for (var t = 0f; t < seconds - 1e-4f; t += 0.05f)
            {
                q.Update(0.05f, list);
                if (q.Current != 0 && (order.Count == 0 || order[order.Count - 1] != q.Current)) order.Add(q.Current);
            }
            return order;
        }

        [Test]
        public void Queue_StartsWithNearestToViewCentre_ThenSweeps()
        {
            var order = Run(new ScanQueue(), 8f, new List<int>(),
                (1, 0.5f, 0f, 0f), (2, -0.1f, 0f, 0f), (3, -0.4f, 0f, 0f));
            CollectionAssert.AreEqual(new[] { 2, 3, 1 }, order);   // 2 is nearest the centre, 3 is nearest to 2, then 1
        }

        [Test]
        public void Queue_IsCentreOutward_NotNearestNeighbour()
        {
            // A is nearest the centre; after A a nearest-neighbour hop would pick B (0.4 away), centre-outward picks C.
            var order = Run(new ScanQueue(), 8f, new List<int>(), (1, 0.1f, 0f, 0f), (2, 0.5f, 0f, 0f), (3, -0.45f, 0f, 0f));
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, order);
        }

        [Test]
        public void Queue_UsesTheScanDurationOfEachTarget()
        {
            var q = new ScanQueue();
            var list = new List<(int id, float x, float y, float seconds)> { (1, 0f, 0f, 6f), (2, 1f, 0f, 2f) };
            q.Update(0.05f, list);
            Assert.AreEqual(1, q.Current);
            Assert.AreEqual(6f, q.Duration);
            for (var t = 0f; t < 5.8f; t += 0.05f) q.Update(0.05f, list);
            Assert.AreEqual(1, q.Current);                       // a living-thing scan runs its 6 s
            for (var t = 0f; t < 0.4f; t += 0.05f) q.Update(0.05f, list);
            Assert.AreEqual(2, q.Current);
            Assert.AreEqual(2f, q.Duration);
        }

        [Test]
        public void Queue_OneAtATime_AboutTwoSecondsEach()
        {
            var q = new ScanQueue();
            var list = new List<(int id, float x, float y, float seconds)> { (1, 0f, 0f, 0f), (2, 1f, 0f, 0f) };
            q.Update(0.05f, list);
            Assert.AreEqual(1, q.Current);
            for (var t = 0f; t < 2.3f; t += 0.05f) q.Update(0.05f, list);
            Assert.AreEqual(1, q.Current);
            for (var t = 0f; t < 0.3f; t += 0.05f) q.Update(0.05f, list);
            Assert.AreEqual(2, q.Current);
        }

        [Test]
        public void Queue_Cooldown_NoRescanStraightAway_NewObjectScannedAtOnce()
        {
            var q = new ScanQueue();
            var order = Run(q, 5.5f, new List<int>(), (1, 0f, 0f, 0f), (2, 1f, 0f, 0f));
            CollectionAssert.AreEqual(new[] { 1, 2 }, order);
            Assert.AreEqual(0, q.Current);                      // both cooling down: idle
            Run(q, 0.5f, order, (1, 0f, 0f, 0f), (2, 1f, 0f, 0f), (3, 2f, 0f, 0f));
            Assert.AreEqual(3, q.Current);                      // the new object goes straight in
            var after = Run(q, 8f, new List<int>(), (1, 0f, 0f, 0f), (2, 1f, 0f, 0f), (3, 2f, 0f, 0f));
            Assert.Contains(1, after);                          // cooled-down objects are scanned again
        }

        [Test]
        public void Queue_Locked_IsNotDroppedWhenTheTargetIsLost()
        {
            var q = new ScanQueue();
            var one = new List<(int id, float x, float y, float seconds)> { (1, 0f, 0f, 7f) };
            q.Update(0.05f, one);
            q.Lock = true;
            var none = new List<(int id, float x, float y, float seconds)>();
            for (var t = 0f; t < 5f; t += 0.05f) q.Update(0.05f, none);
            Assert.AreEqual(1, q.Current);                       // the head analysis runs on a frozen capture
            q.Lock = false;
            for (var t = 0f; t < 1f; t += 0.05f) q.Update(0.05f, none);
            Assert.AreEqual(0, q.Current);                       // unlocked, the lost target ends the scan
        }

        [Test]
        public void Queue_ObjectLost_MovesOn()
        {
            var q = new ScanQueue();
            var both = new List<(int id, float x, float y, float seconds)> { (1, 0f, 0f, 0f), (2, 1f, 0f, 0f) };
            q.Update(0.05f, both);
            Assert.AreEqual(1, q.Current);
            var onlyTwo = new List<(int id, float x, float y, float seconds)> { (2, 1f, 0f, 0f) };
            for (var t = 0f; t < 0.7f; t += 0.05f) q.Update(0.05f, onlyTwo);
            Assert.AreEqual(2, q.Current);
        }

        [Test]
        public void Queue_NothingInView_Idles()
        {
            var q = new ScanQueue();
            for (var i = 0; i < 100; i++) q.Update(0.05f, new List<(int id, float x, float y, float seconds)>());
            Assert.AreEqual(0, q.Current);
        }

        [Test]
        public void Queue_RestsAfterMaxPerPass()
        {
            var q = new ScanQueue();
            var objs = new List<(int id, float x, float y, float seconds)>();
            for (var i = 1; i <= 8; i++) objs.Add((i, i * 0.1f, 0f, 0f));
            var order = Run(q, ScanQueue.ScanSeconds * ScanQueue.MaxPerPass + 1f, new List<int>(), objs.ToArray());
            Assert.AreEqual(ScanQueue.MaxPerPass, order.Count);
            Assert.AreEqual(0, q.Current);                      // resting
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
            Assert.Less(ObjectScan.CounterAt, ObjectScan.LabelAt + 1e-4f);
            Assert.Less(ObjectScan.LabelAt + ObjectScan.LabelSeconds, ObjectScan.TableAt + 1e-4f);
            Assert.Less(ObjectScan.TableAt + ObjectScan.TableSeconds, ObjectScan.AssessAt + 1e-4f);
            Assert.Less(ObjectScan.AssessAt, ScanQueue.ScanSeconds);
            Assert.IsFalse(ObjectScan.ShowAssess(1.0f));
            Assert.IsTrue(ObjectScan.ShowAssess(1.8f));
            Assert.AreEqual(0, ObjectScan.Typed(10, 0.05f, ObjectScan.LabelAt, ObjectScan.LabelSeconds));
            Assert.AreEqual(10, ObjectScan.Typed(10, 1.2f, ObjectScan.LabelAt, ObjectScan.LabelSeconds));
        }

        [Test]
        public void Outline_IsTracedThenFades()
        {
            Assert.AreEqual(0f, ObjectScan.OutlineAlpha(0.1f));                     // not before the label
            Assert.AreEqual(0f, ObjectScan.OutlineProgress(0.2f));
            Assert.AreEqual(1f, ObjectScan.OutlineAlpha(ObjectScan.OutlineAt + 0.1f), 1e-4f);
            Assert.AreEqual(1f, ObjectScan.OutlineProgress(ObjectScan.OutlineAt + ObjectScan.DrawSeconds), 1e-4f);
            Assert.AreEqual(0.5f, ObjectScan.OutlineProgress(ObjectScan.OutlineAt + ObjectScan.DrawSeconds / 2), 1e-4f);    // being traced
            Assert.AreEqual(1f, ObjectScan.OutlineAlpha(ObjectScan.OutlineAt + ObjectScan.DrawSeconds + 0.2f), 1e-4f);        // held
            Assert.AreEqual(0f, ObjectScan.OutlineAlpha(ObjectScan.OutlineAt + ObjectScan.DrawSeconds + ObjectScan.HoldSeconds + ObjectScan.OutlineFadeSeconds + 1e-3f), 1e-4f);
            Assert.AreEqual(0f, ObjectScan.OutlineAlpha(2.0f));
            Assert.Less(ObjectScan.OutlineAt + ObjectScan.DrawSeconds + ObjectScan.HoldSeconds + ObjectScan.OutlineFadeSeconds, ScanQueue.ScanSeconds);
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
