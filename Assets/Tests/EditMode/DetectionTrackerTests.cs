using System.Collections.Generic;
using NUnit.Framework;

namespace Floret.Tests
{
    public class DetectionTrackerTests
    {
        static List<(float x, float y, float w, float h, float score)> Dets(params (float, float, float, float)[] boxes)
        {
            var l = new List<(float, float, float, float, float)>();
            foreach (var b in boxes) l.Add((b.Item1, b.Item2, b.Item3, b.Item4, 0.9f));
            return l;
        }

        [Test]
        public void NewBoxes_GetSequentialIds()
        {
            var t = new DetectionTracker();
            var r = t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f), (0.6f, 0.1f, 0.2f, 0.4f)));
            Assert.AreEqual(1, r[0].Id);
            Assert.AreEqual(2, r[1].Id);
        }

        [Test]
        public void MovedBox_KeepsId_NewBoxGetsNext()
        {
            var t = new DetectionTracker();
            t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f)));
            var r = t.Update(Dets((0.12f, 0.1f, 0.2f, 0.4f), (0.7f, 0.5f, 0.1f, 0.3f)));
            Assert.AreEqual(1, r[0].Id);
            Assert.AreEqual(2, r[1].Id);
        }

        [Test]
        public void BoxMissedForOneUpdate_KeepsItsId()
        {
            var t = new DetectionTracker();
            t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f)));
            t.Update(Dets());
            var r = t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f)));
            Assert.AreEqual(1, r[0].Id);
        }

        [Test]
        public void BoxGoneForLong_GetsNewId()
        {
            var t = new DetectionTracker(0.3f, 2);
            t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f)));
            t.Update(Dets());
            t.Update(Dets());
            t.Update(Dets());
            var r = t.Update(Dets((0.1f, 0.1f, 0.2f, 0.4f)));
            Assert.AreEqual(2, r[0].Id);
        }

        [Test]
        public void Overlap_IsZeroForSeparateBoxes()
        {
            Assert.AreEqual(0f, DetectionTracker.Overlap(0, 0, 0.1f, 0.1f, 0.5f, 0.5f, 0.1f, 0.1f));
            Assert.AreEqual(1f, DetectionTracker.Overlap(0, 0, 0.1f, 0.1f, 0, 0, 0.1f, 0.1f), 1e-5f);
        }
    }
}
