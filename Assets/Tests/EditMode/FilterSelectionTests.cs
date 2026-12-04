using NUnit.Framework;

namespace Floret.Tests
{
    public class FilterSelectionTests
    {
        [Test]
        public void Next_WrapsAroundAfterLast()
        {
            var s = new FilterSelection(3);
            Assert.AreEqual(0, s.Index);
            s.Next(); Assert.AreEqual(1, s.Index);
            s.Next(); Assert.AreEqual(2, s.Index);
            s.Next(); Assert.AreEqual(0, s.Index);
        }

        [Test]
        public void ToggleRaw_KeepsFilter_AndRestoresIt()
        {
            var s = new FilterSelection(3);
            s.Next();                       // filter 1
            s.ToggleRaw();
            Assert.IsTrue(s.Raw);
            Assert.AreEqual(1, s.Index);    // selection untouched while raw
            s.ToggleRaw();
            Assert.IsFalse(s.Raw);
            Assert.AreEqual(1, s.Index);    // previous filter is back
        }

        [Test]
        public void Next_WhileRaw_LeavesRawAndAdvances()
        {
            var s = new FilterSelection(3);
            s.ToggleRaw();
            s.Next();
            Assert.IsFalse(s.Raw);
            Assert.AreEqual(1, s.Index);
        }

        [Test]
        public void SingleFilter_NextStaysOnIt()
        {
            var s = new FilterSelection(1);
            s.Next();
            Assert.AreEqual(0, s.Index);
        }

        [Test]
        public void FourFilters_CycleHudMatrixMinecraftCupheadThenWrap()
        {
            var s = new FilterSelection(4);
            for (var expected = 1; expected <= 3; expected++) { s.Next(); Assert.AreEqual(expected, s.Index); }
            s.Next();
            Assert.AreEqual(0, s.Index);
        }

        [Test]
        public void NoFilters_DoesNotThrow()
        {
            var s = new FilterSelection(0);
            Assert.DoesNotThrow(() => { s.Next(); s.ToggleRaw(); s.ToggleRaw(); });
            Assert.AreEqual(0, s.Index);
        }
    }
}
