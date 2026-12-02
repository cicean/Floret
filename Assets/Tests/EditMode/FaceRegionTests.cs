using NUnit.Framework;

namespace Floret.Tests
{
    public class FaceRegionTests
    {
        // A person 2 m ahead (z forward): 0.5 m wide, 1.7 m tall, feet 1.2 m below head height.
        static bool Standing(float scale, out float cx, out float cy, out float rx, out float ry) =>
            FaceRegion.FromPersonBox(-0.25f, -1.2f, 2f, 0.25f, 0.5f, 2f, scale, out cx, out cy, out rx, out ry);

        [Test]
        public void StandingPerson_FaceIsAtTheTopCentre()
        {
            Assert.IsTrue(Standing(1f, out var cx, out var cy, out var rx, out var ry));
            Assert.AreEqual(0.5f, cx, 1e-3f);                   // straight ahead
            var top = 0.5f / 2f;                                // tan of the top of the box
            Assert.Less(cy, top);                               // below the very top ...
            Assert.Greater(cy, top - 0.2f);                     // ... but near it
            Assert.Greater(rx, 0f);
            Assert.Greater(ry, 0f);
        }

        [Test]
        public void Face_IsTallerThanWide_InTheSameUnits()
        {
            Standing(1f, out _, out _, out var rx, out var ry);
            Assert.Greater(ry, rx * 6.2831853f);                // rx is in yaw units (a full turn is 1), ry in tan units
        }

        [Test]
        public void Scale_GrowsTheEllipse()
        {
            Standing(1f, out _, out _, out var a, out var b);
            Standing(1.5f, out _, out _, out var c, out var d);
            Assert.AreEqual(a * 1.5f, c, 1e-5f);
            Assert.AreEqual(b * 1.5f, d, 1e-5f);
        }

        [Test]
        public void CloseUpHalfBody_FaceIsBoundedByTheBoxHeightLimit()
        {
            // Very wide, short box (someone leaning in): the head may not exceed a quarter of the box height.
            Assert.IsTrue(FaceRegion.FromPersonBox(-0.6f, 0f, 1f, 0.6f, 0.4f, 1f, 1f, out _, out _, out _, out var ry));
            Assert.LessOrEqual(ry * 2f, 0.4f * 0.26f * 1.35f + 1e-4f);
        }

        [Test]
        public void BehindTheHead_IsRejected()
        {
            Assert.IsFalse(FaceRegion.FromPersonBox(-0.1f, -1f, -2f, 0.1f, 0.5f, -2f, 1f, out _, out _, out _, out _));
        }

        [Test]
        public void Body_IsCentredOnTheBox_AndContainsTheFace()
        {
            Assert.IsTrue(FaceRegion.BodyFromBox(-0.25f, -1.2f, 2f, 0.25f, 0.5f, 2f, 1f, out var bx, out var by, out var brx, out var bry));
            Assert.IsTrue(FaceRegion.FromPersonBox(-0.25f, -1.2f, 2f, 0.25f, 0.5f, 2f, 1f, out var fx, out var fy, out var frx, out var fry));
            Assert.AreEqual(bx, fx, 1e-4f);                      // same centre line
            Assert.Less(by, fy);                                 // the body centre is below the head
            Assert.Greater(bry, fry);                            // and the body ellipse is taller
            Assert.Greater(brx, frx);
            Assert.GreaterOrEqual(by + bry, fy + fry);           // the head fits inside the body ellipse's top
        }

        [Test]
        public void Body_ScaleGrows_AndBehindIsRejected()
        {
            FaceRegion.BodyFromBox(-0.25f, -1.2f, 2f, 0.25f, 0.5f, 2f, 1f, out _, out _, out var a, out var b);
            FaceRegion.BodyFromBox(-0.25f, -1.2f, 2f, 0.25f, 0.5f, 2f, 1.2f, out _, out _, out var c, out var d);
            Assert.AreEqual(a * 1.2f, c, 1e-5f);
            Assert.AreEqual(b * 1.2f, d, 1e-5f);
            Assert.IsFalse(FaceRegion.BodyFromBox(-0.1f, -1f, -2f, 0.1f, 0.5f, -2f, 1f, out _, out _, out _, out _));
        }
    }
}
