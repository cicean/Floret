using System.Linq;
using NUnit.Framework;

namespace Floret.Tests
{
    public class LivingScanTests
    {
        static LivingState Confirmed(float height)
        {
            var s = new LivingState();
            s.OnDetection(0.8f, height);
            s.OnDetection(0.8f, height);
            return s;
        }

        [Test]
        public void Living_ConfirmedStaysConfirmedThroughWeakDetections()
        {
            var s = Confirmed(0.3f);
            Assert.IsTrue(s.Confirmed);
            s.OnDetection(0.42f, 0.3f);                          // a far person scores 0.4-0.8: a weak detection must not cancel the scan
            s.OnDetection(0.45f, 0.3f);
            Assert.IsTrue(s.Confirmed);
            Assert.AreEqual(LivingMode.Head, s.Mode);
        }

        [Test]
        public void Living_NeedsTwoGoodDetections()
        {
            var s = new LivingState();
            s.OnDetection(0.9f, 0.6f);
            Assert.AreEqual(LivingMode.None, s.Mode);            // one detection is not enough
            s.OnDetection(0.4f, 0.6f);                           // a weak one resets the streak while still unconfirmed
            s.OnDetection(0.9f, 0.6f);
            Assert.AreEqual(LivingMode.None, s.Mode);
            s.OnDetection(0.9f, 0.6f);
            Assert.AreEqual(LivingMode.Body, s.Mode);
        }

        [Test]
        public void Living_NearHasHysteresis()
        {
            var s = Confirmed(0.6f);
            Assert.IsTrue(s.Near);
            s.OnDetection(0.9f, 0.45f);                          // between 0.40 and 0.55: stays near
            Assert.IsTrue(s.Near);
            s.OnDetection(0.9f, 0.35f);
            Assert.IsFalse(s.Near);
            s.OnDetection(0.9f, 0.45f);                          // and does not come back until 0.55
            Assert.IsFalse(s.Near);
            s.OnDetection(0.9f, 0.56f);
            Assert.IsTrue(s.Near);
        }

        [Test]
        public void Living_FarGetsHeadAnalysis_MovingOrNot()
        {
            var s = Confirmed(0.15f);
            for (var i = 0; i < 20; i++) s.Tick(0.05f, 0.0f);
            Assert.AreEqual(LivingMode.Head, s.Mode);            // far and still: the face cannot be seen well, so magnify it
            for (var i = 0; i < 20; i++) s.Tick(0.05f, 0.4f);
            Assert.AreEqual(LivingMode.Head, s.Mode);            // far and moving: the same
        }


        [Test]
        public void Living_HeadAnalysisNeedsHeadDetail()
        {
            var s = new LivingState();
            s.OnDetection(0.8f, 0.05f, 0.006f);
            s.OnDetection(0.8f, 0.05f, 0.006f);                  // head is 0.6 % of the image height: nothing to magnify
            for (var i = 0; i < 20; i++) s.Tick(0.05f, 0.4f);
            Assert.AreEqual(LivingMode.None, s.Mode);
            s.OnDetection(0.8f, 0.2f, 0.03f);                    // closer: the head is now 3 %
            Assert.AreEqual(LivingMode.Head, s.Mode);
        }

        [Test]
        public void Living_NearWinsOverMoving()
        {
            var s = Confirmed(0.6f);
            for (var i = 0; i < 20; i++) s.Tick(0.05f, 0.5f);
            Assert.AreEqual(LivingMode.Body, s.Mode);
        }

        [Test]
        public void Living_Classes()
        {
            Assert.IsTrue(LivingState.IsLiving(0));
            Assert.IsTrue(LivingState.IsLiving(16));             // dog
            Assert.IsTrue(LivingState.IsAnimal(16));
            Assert.IsFalse(LivingState.IsAnimal(0));
            Assert.IsFalse(LivingState.IsLiving(63));            // laptop
            Assert.AreEqual(LivingPages.BodySeconds, LivingState.Seconds(LivingMode.Body));
            Assert.AreEqual(LivingPages.HeadSeconds, LivingState.Seconds(LivingMode.Head));
            Assert.AreEqual(0f, LivingState.Seconds(LivingMode.None));
        }

        [Test]
        public void Body_Timeline_IsOrderedAndFitsTheScan()
        {
            Assert.Less(LivingPages.BodyLabelAt, LivingPages.BodyMatchAt);
            Assert.Less(LivingPages.BodyBandStart, LivingPages.BodyBandEnd);
            Assert.Less(LivingPages.BodyBandEnd, LivingPages.BodyMeasuredAt);
            Assert.Less(LivingPages.BodyMeasuredAt, LivingPages.BodyDoneAt);
            Assert.Less(LivingPages.SilhouetteFadeAt + LivingPages.SilhouetteFade, LivingPages.BodySeconds + 1e-4f);
            Assert.AreEqual(0f, LivingPages.BandPosition(0.5f));
            Assert.AreEqual(1f, LivingPages.BandPosition(4.5f));
            Assert.Greater(LivingPages.BandPosition(2.5f), 0.4f);
            Assert.Less(LivingPages.BandPosition(2.5f), 0.6f);
        }

        [Test]
        public void Body_PartsAppearAsTheBandPasses()
        {
            Assert.IsFalse(LivingPages.PartReached(0.5f, 0f));   // the band has not started
            Assert.IsTrue(LivingPages.PartReached(1.1f, 0f));    // the head is first
            Assert.IsFalse(LivingPages.PartReached(1.5f, 0.8f)); // the shins are late
            Assert.IsTrue(LivingPages.PartReached(3.9f, 0.8f));
        }

        [Test]
        public void Body_CriteriaFillsOneRowEvery250ms()
        {
            Assert.AreEqual(0, LivingPages.CriteriaRows(0.5f));
            Assert.AreEqual(1, LivingPages.CriteriaRows(LivingPages.BodyPagesAt + 0.01f));
            Assert.AreEqual(5, LivingPages.CriteriaRows(LivingPages.BodyPagesAt + 1.01f));
            Assert.AreEqual(LivingPages.CriteriaLabels.Length, LivingPages.CriteriaRows(LivingPages.BodySeconds));
            CollectionAssert.AreEqual(LivingPages.CriteriaValues(4), LivingPages.CriteriaValues(4));
            Assert.AreNotEqual(LivingPages.CriteriaValues(4)[0], LivingPages.CriteriaValues(5)[0]);
        }

        [Test]
        public void Body_Label_PersonAndAnimal()
        {
            StringAssert.Contains("ENDOMORPH", LivingPages.BodyLabel(1, false, 0));
            StringAssert.Contains("DOG", LivingPages.BodyLabel(1, true, 16));
            Assert.AreEqual(LivingPages.BodyLabel(3, false, 0), LivingPages.BodyLabel(3, false, 0));
        }

        [Test]
        public void Head_Timeline_GrowsThenMeshThenBlack()
        {
            Assert.AreEqual("MOTION SELECT", LivingPages.HeadCaption(0.2f));
            Assert.AreEqual("ANALYSIS", LivingPages.HeadCaption(1.5f));
            Assert.AreEqual(0f, LivingPages.HeadGrow(0.2f));
            Assert.AreEqual(1f, LivingPages.HeadGrow(1.4f), 1e-4f);
            Assert.Greater(LivingPages.HeadGrow(0.8f), 0.5f);    // ease out: most of the growth comes first
            Assert.AreEqual(0f, LivingPages.MeshProgress(1.0f));
            Assert.AreEqual(1f, LivingPages.MeshProgress(3.3f), 1e-4f);
            Assert.AreEqual(1f, LivingPages.LiveCropAlpha(3.0f));
            Assert.AreEqual(0f, LivingPages.LiveCropAlpha(LivingPages.HeadSeconds), 1e-4f);
            Assert.Less(LivingPages.HeadBlackAt + LivingPages.HeadBlackSeconds, LivingPages.HeadSeconds + 1e-4f);
        }

        [Test]
        public void Head_Sequence_IsSevenSecondsAndEndsWithTheMeshAlone()
        {
            Assert.AreEqual(7f, LivingPages.HeadSeconds);
            Assert.AreEqual(0f, LivingPages.LiveCropAlpha(4.5f));                 // black behind the mesh...
            Assert.AreEqual(1f, LivingPages.HeadAlpha(6.0f));                     // ...which stays for a while
            Assert.AreEqual(0f, LivingPages.HeadAlpha(7.0f), 1e-4f);               // then the view goes back
            Assert.AreEqual(LivingPages.HeadCaptureAt, LivingPages.HeadGrowAt);   // captured when the rectangle starts to grow
            Assert.AreEqual("MOTION SELECT", LivingPages.HeadCaptionTyped(0.3f));
            Assert.AreEqual("A", LivingPages.HeadCaptionTyped(LivingPages.HeadAnalysisAt + 0.01f));
            Assert.AreEqual("ANALYSIS", LivingPages.HeadCaptionTyped(2f));
            StringAssert.Contains("VECTOR", LivingPages.Vector(1, 5f));
        }

        [Test]
        public void Head_NumbersChange_AndResolutionComesLast()
        {
            StringAssert.DoesNotContain("RESOLUTION", LivingPages.Processing(1, 2.5f));
            StringAssert.Contains("RESOLUTION", LivingPages.Processing(1, 3.5f));
            Assert.AreNotEqual(LivingPages.Magnification(1, 1.0f), LivingPages.Magnification(1, 1.5f));
        }

        [Test]
        public void Pose_PartsFollowTheKeypoints()
        {
            var kp = new (float u, float v)[17];
            var conf = Enumerable.Repeat(0.9f, 17).ToArray();
            kp[BodyParts.Nose] = (0.5f, 0.95f); kp[BodyParts.LEye] = (0.46f, 0.96f); kp[BodyParts.REye] = (0.54f, 0.96f);
            kp[BodyParts.LEar] = (0.42f, 0.95f); kp[BodyParts.REar] = (0.58f, 0.95f);
            kp[BodyParts.LShoulder] = (0.3f, 0.8f); kp[BodyParts.RShoulder] = (0.7f, 0.8f);
            kp[BodyParts.LElbow] = (0.2f, 0.6f); kp[BodyParts.RElbow] = (0.8f, 0.6f);
            kp[BodyParts.LWrist] = (0.15f, 0.45f); kp[BodyParts.RWrist] = (0.85f, 0.45f);
            kp[BodyParts.LHip] = (0.35f, 0.5f); kp[BodyParts.RHip] = (0.65f, 0.5f);
            kp[BodyParts.LKnee] = (0.35f, 0.28f); kp[BodyParts.RKnee] = (0.65f, 0.28f);
            kp[BodyParts.LAnkle] = (0.35f, 0.05f); kp[BodyParts.RAnkle] = (0.65f, 0.05f);
            var parts = BodyParts.FromPose(kp, conf, 2.5f);
            Assert.AreEqual(10, parts.Count);                    // torso, 2 upper arms, 2 forearms, 2 thighs, 2 shins, head band
        }

        [Test]
        public void Pose_LowConfidenceKeypointsDropTheirParts()
        {
            var kp = new (float u, float v)[17];
            var conf = new float[17];
            for (var i = 0; i < 17; i++) conf[i] = 0.9f;
            conf[BodyParts.LAnkle] = 0.1f; conf[BodyParts.RAnkle] = 0.1f;   // feet out of the picture
            kp[BodyParts.LShoulder] = (0.3f, 0.8f); kp[BodyParts.RShoulder] = (0.7f, 0.8f);
            kp[BodyParts.LHip] = (0.35f, 0.5f); kp[BodyParts.RHip] = (0.65f, 0.5f);
            kp[BodyParts.LKnee] = (0.35f, 0.28f); kp[BodyParts.RKnee] = (0.65f, 0.28f);
            var parts = BodyParts.FromPose(kp, conf, 2.5f);
            Assert.IsFalse(parts.Any(p => p.Name.StartsWith("shin")));
            Assert.IsTrue(parts.Any(p => p.Name == "thighL"));
        }

        [Test]
        public void Rule_PartsExistForPeopleAndAnimals()
        {
            Assert.AreEqual(8, BodyParts.FromRule(false).Count);
            Assert.AreEqual(3, BodyParts.FromRule(true).Count);
            foreach (var p in BodyParts.FromRule(false))
            {
                Assert.GreaterOrEqual(p.Top, 0f);
                Assert.LessOrEqual(p.Top, 1f);
            }
            // The head is reached first, the shins last.
            var parts = BodyParts.FromRule(false);
            Assert.Less(parts.First(p => p.Name == "head").Top, parts.First(p => p.Name == "shinL").Top);
        }

        [Test]
        public void Grid_HasTheRequestedCellsAndStaysInsideTheQuad()
        {
            var lines = GridLines.Build((0, 1), (1, 1), (1, 0), (0, 0), 8, 6, 0.2f);
            Assert.AreEqual((6 + 1) * 6 * 8 + (8 + 1) * 6 * 6, lines.Count);   // (rows+1) x (steps*cols) + (cols+1) x (steps*rows)
            foreach (var l in lines)
            {
                Assert.GreaterOrEqual(l.from.x, -0.2f); Assert.LessOrEqual(l.from.x, 1.2f);
                Assert.GreaterOrEqual(l.from.y, -0.2f); Assert.LessOrEqual(l.from.y, 1.2f);
            }
        }

        [Test]
        public void FaceMesh_HasEnoughTrianglesAndIsOrdered()
        {
            var m = new FaceMesh();
            Assert.GreaterOrEqual(m.Triangles, 140);
            Assert.Greater(m.Segments.Count, 300);
            Assert.IsTrue(m.Segments.All(s => s.order >= 0f && s.order < 1f));
            Assert.IsTrue(m.Segments.All(s => s.from.x >= -0.05f && s.from.x <= 1.05f && s.from.y >= -0.05f && s.from.y <= 1.05f));
            // Same seed, same mesh.
            var again = new FaceMesh();
            Assert.AreEqual(m.Segments[17].from, again.Segments[17].from);
        }
    }
}
