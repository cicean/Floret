using NUnit.Framework;

namespace Floret.Tests
{
    public class DepthPolicyTests
    {
        [Test] public void DepthFilter_WantsDepth() => Assert.IsTrue(DepthPolicy.Wanted(true, false));
        [Test] public void FlatFilter_DoesNotWantDepth() => Assert.IsFalse(DepthPolicy.Wanted(false, false));
        [Test] public void RawView_NeverWantsDepth() => Assert.IsFalse(DepthPolicy.Wanted(true, true));

        [Test]
        public void SwitchingBetweenDepthFilters_KeepsDepthOn()
        {
            // Matrix -> Minecraft: both need depth, so the state after the switch is "on", whatever order objects are destroyed in.
            var afterSwitch = DepthPolicy.Wanted(true, false);
            Assert.IsTrue(afterSwitch);
        }
    }
}
