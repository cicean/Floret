using System.Linq;
using NUnit.Framework;

namespace Floret.Tests
{
    public class SearchModeTests
    {
        static void Run(SearchMode s, float seconds, bool scanning, (float x, float y)[] centres = null, (float x, float y)? target = null)
        {
            for (var t = 0f; t < seconds - 1e-4f; t += 0.02f) s.Update(0.02f, scanning, centres, target);
        }

        [Test]
        public void Search_StartsAfterOneSecondIdle()
        {
            var s = new SearchMode();
            Run(s, 0.9f, false);
            Assert.IsFalse(s.Active);
            Run(s, 0.3f, false);
            Assert.IsTrue(s.Active);
            Assert.AreEqual("TARGET NOT ACQUIRED", s.Caption);
        }

        [Test]
        public void Search_NeverStartsWhileScanning()
        {
            var s = new SearchMode();
            Run(s, 5f, true);
            Assert.IsFalse(s.Active);
        }

        [Test]
        public void Grid_GrowsFromAPatchToFullInAboutAThirdOfASecond()
        {
            var s = new SearchMode();
            Run(s, SearchMode.IdleSeconds + 0.02f, false);
            Assert.Less(s.GridGrow, 0.2f);
            Run(s, 0.35f, false);
            Assert.AreEqual(1f, s.GridGrow, 1e-4f);
        }

        [Test]
        public void ScanLines_JumpEveryTenthOfASecond_AndStayInsideTheGrid()
        {
            var s = new SearchMode();
            Run(s, SearchMode.IdleSeconds + 0.5f, false);
            var seen = new System.Collections.Generic.HashSet<(int, int)>();
            var changes = 0;
            var last = s.ScanLines;
            for (var t = 0f; t < 2f; t += 0.02f)
            {
                s.Update(0.02f, false, null, null);
                var l = s.ScanLines;
                Assert.GreaterOrEqual(l.col, 0); Assert.LessOrEqual(l.col, SearchMode.GridCols);
                Assert.GreaterOrEqual(l.row, 0); Assert.LessOrEqual(l.row, SearchMode.GridRows);
                if (l != last) { changes++; last = l; }
                seen.Add(l);
            }
            Assert.GreaterOrEqual(changes, 12);          // at least 8 a second, with a few jumps landing on the same cell
            Assert.Greater(seen.Count, 8);
        }

        [Test]
        public void Reticle_HopsEveryQuarterSecond_AmongTargetsWhenThereAreSome()
        {
            var s = new SearchMode();
            var centres = new[] { (0.2f, 0.3f), (0.7f, 0.6f), (0.5f, 0.5f), (0.3f, 0.7f), (0.8f, 0.3f), (0.6f, 0.8f), (0.15f, 0.55f), (0.9f, 0.5f) };
            Run(s, SearchMode.IdleSeconds + 0.05f, false, centres);
            var places = new System.Collections.Generic.HashSet<(float, float)>();
            for (var t = 0f; t < 3f; t += 0.02f) { s.Update(0.02f, false, centres, null); places.Add(s.Reticle); }
            Assert.GreaterOrEqual(places.Count, 6);      // about 12 hops in 3 s
            foreach (var p in places) Assert.IsTrue(centres.Contains(p), "the disc sits on a target centre");
        }

        [Test]
        public void Reticle_WithoutTargets_StaysInTheCentralPartOfTheView()
        {
            var s = new SearchMode(3);
            Run(s, SearchMode.IdleSeconds + 0.05f, false);
            for (var t = 0f; t < 5f; t += 0.02f)
            {
                s.Update(0.02f, false, null, null);
                var p = s.Reticle;
                Assert.GreaterOrEqual(p.x, 0.15f); Assert.LessOrEqual(p.x, 0.85f);
                Assert.GreaterOrEqual(p.y, 0.15f); Assert.LessOrEqual(p.y, 0.85f);
            }
        }

        [Test]
        public void Acquire_SnapsOntoTheTarget_ThenEnds()
        {
            var s = new SearchMode();
            Run(s, 2f, false);
            Assert.IsTrue(s.Active);
            var target = (0.8f, 0.7f);
            Run(s, 0.04f, true, null, target);           // a scan starts
            Assert.IsTrue(s.Acquired);
            Assert.AreEqual("TARGET ACQUIRED", s.Caption);
            Run(s, 0.35f, true, null, target);
            Assert.AreEqual(0.8f, s.Reticle.x, 0.01f);   // within 0.3 s on the target
            Assert.AreEqual(0.7f, s.Reticle.y, 0.01f);
            Run(s, 1.2f, true, null, target);
            Assert.IsFalse(s.Active);                     // the hand-over is over, the scan's own presentation goes on
        }

        [Test]
        public void Numbers_Refresh_AndAreFiveRows()
        {
            var s = new SearchMode();
            Assert.AreEqual(5, s.ScanModeNumbers(1f).Split('\n').Length);
            Assert.AreNotEqual(s.ScanModeNumbers(1f), s.ScanModeNumbers(2f));
            StringAssert.StartsWith("SCAN MODE", s.ScanModeNumbers(1f));
        }
    }
}
