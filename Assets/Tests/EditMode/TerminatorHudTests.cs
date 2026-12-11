using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Floret.Tests
{
    public class TerminatorHudTests
    {
        [Test]
        public void RedRamp_BlackAtZero_PinkWhiteAtOne()
        {
            RedRamp.Evaluate(0f, out var r0, out var g0, out var b0);
            Assert.AreEqual(0f, r0 + g0 + b0, 1e-5f);
            RedRamp.Evaluate(1f, out var r1, out var g1, out var b1);
            Assert.AreEqual(1f, r1, 1e-5f);
            Assert.Greater(g1, 0.8f);    // highlights go pink-white, not pure red
        }

        [Test]
        public void RedRamp_MidTonesAreRed_AndGetBrighter()
        {
            var last = -1f;
            for (var i = 0; i <= 20; i++)
            {
                RedRamp.Evaluate(i / 20f, out var r, out var g, out var b);
                Assert.GreaterOrEqual(r, g - 1e-5f);                 // red is always the strongest channel
                Assert.GreaterOrEqual(r + g + b, last - 1e-5f);      // monotonic
                last = r + g + b;
            }
            RedRamp.Evaluate(0.55f, out var mr, out var mg, out var mb);
            Assert.Greater(mr, 0.7f);
            Assert.Less(mg, 0.2f);
        }

        [Test]
        public void RedRamp_IsTheFilmsRed_GreenAboutEqualToBlue_NotMagenta()
        {
            // Measured on the film: mid-tone mean about (130, 37, 35), hue 0 to +8 degrees. The earlier ramp had green a third of blue (hue -10).
            for (var t = 0.25f; t <= 0.8f; t += 0.05f)
            {
                RedRamp.Evaluate(t, out var r, out var g, out var b);
                Assert.GreaterOrEqual(g, b - 1e-5f, "warm side: green at least blue at t=" + t);
                Assert.LessOrEqual(g - b, 0.18f * r + 1e-5f, "not orange at t=" + t);
            }
            // Linear green and blue relative to red over the mid-tones: the display gamma lifts them to the film's about 0.27 (130 37 35 displayed).
            float sum = 0f; var count = 0;
            for (var u = 0.3f; u <= 0.8f; u += 0.05f) { RedRamp.Evaluate(u, out var rr, out var gg, out var bb); sum += (gg + bb) * 0.5f / rr; count++; }
            Assert.AreEqual(0.12f, sum / count, 0.06f);
        }

        [Test]
        public void Tone_LiftBrightensShadows_AndKeepsEnds()
        {
            Assert.Greater(RedRamp.Tone(0.1f, 0f, 0f, 0.55f), 0.25f);   // dim room: a 10 % grey becomes clearly visible
            Assert.AreEqual(0f, RedRamp.Tone(0f, 0f, 0f, 0.55f), 1e-5f);
            Assert.AreEqual(1f, RedRamp.Tone(1f, 0f, 0f, 0.55f), 1e-5f);
            Assert.AreEqual(RedRamp.Tone(0.3f, 0.2f, 0.1f), RedRamp.Tone(0.3f, 0.2f, 0.1f, 1f), 1e-6f);   // lift 1 = unchanged
        }

        [Test]
        public void Exposure_BrightensDimScene_AndDimsBrightOne()
        {
            Assert.AreEqual(3f, RedRamp.ExposureGain(0.05f, 0.28f, 0.5f, 3f), 1e-5f);     // very dim: capped
            Assert.AreEqual(1f, RedRamp.ExposureGain(0.28f, 0.28f, 0.5f, 3f), 1e-5f);
            Assert.AreEqual(0.5f, RedRamp.ExposureGain(0.9f, 0.28f, 0.5f, 3f), 1e-5f);    // very bright: floor
            Assert.Greater(RedRamp.Tone(0.1f, 0f, 0f, 1f, 2f), RedRamp.Tone(0.1f, 0f, 0f, 1f, 1f));
        }

        [Test]
        public void Tone_ClampsAndCentres()
        {
            Assert.AreEqual(0.5f, RedRamp.Tone(0.5f, 0.35f, 0f), 1e-5f);
            Assert.AreEqual(1f, RedRamp.Tone(0.95f, 0.8f, 0.3f), 1e-5f);
            Assert.AreEqual(0f, RedRamp.Tone(0.05f, 0.8f, -0.3f), 1e-5f);
        }

        [Test]
        public void NumberRow_HasSixThreeTwoDigitGroups()
        {
            var rng = new System.Random(1);
            for (var i = 0; i < 50; i++)
                StringAssert.IsMatch(@"^\d{6} \d{3} \d{2}$", TerminatorHudModel.NumberRow(rng, NumberStyle.Triple));
        }

        [Test]
        public void Criteria_SameIdSameLines_DifferentIdDiffers()
        {
            var a = TerminatorHudModel.Criteria(3);
            var b = TerminatorHudModel.Criteria(3);
            CollectionAssert.AreEqual(a, b);
            CollectionAssert.AreNotEqual(a, TerminatorHudModel.Criteria(4));
            Assert.AreEqual(12, a.Length);
            StringAssert.StartsWith("HGHT", a[0]);
            StringAssert.StartsWith("QUAD", a[11]);
        }

        [Test]
        public void Pages_CycleAndChange_Within20Seconds()
        {
            var m = new TerminatorHudModel(7);
            var seen = new System.Collections.Generic.HashSet<int>();
            for (var t = 0f; t < 20f; t += 0.05f) { m.Tick(0.05f); seen.Add(m.PageIndex); }
            Assert.GreaterOrEqual(seen.Count, 3);
        }

        [Test]
        public void NumberTable_ChangesAtLeastFiveRowsInOneSecond()
        {
            var m = new TerminatorHudModel(7);
            // Page 0 block 1 is the 4-row table; use the first Numbers block with at least 5 rows instead.
            var page = m.Page;
            var idx = -1;
            for (var i = 0; i < page.Blocks.Length; i++)
                if (page.Blocks[i].Kind == HudBlockKind.Numbers && page.Blocks[i].Rows >= 5) { idx = i; break; }
            Assert.GreaterOrEqual(idx, 0);
            var before = m.Compose(idx).Split('\n');
            for (var t = 0f; t < 1f; t += 0.02f) m.Tick(0.02f);
            Assert.AreEqual(page, m.Page, "page should still be the same");
            var after = m.Compose(idx).Split('\n');
            var changed = 0;
            for (var i = 0; i < before.Length; i++) if (before[i] != after[i]) changed++;
            Assert.GreaterOrEqual(changed, 5);
        }

        [Test]
        public void Reveal_TypesInOverAboutOneSecond()
        {
            Assert.AreEqual(0, TerminatorHudModel.Reveal(40, 0f));
            Assert.AreEqual(20, TerminatorHudModel.Reveal(40, 0.5f));
            Assert.AreEqual(40, TerminatorHudModel.Reveal(40, 1f));
            Assert.AreEqual(40, TerminatorHudModel.Reveal(40, 3f));
        }

        [Test]
        public void Alpha_FadesInAndOut()
        {
            var m = new TerminatorHudModel(7);
            Assert.AreEqual(0f, m.Alpha, 1e-5f);
            m.Tick(1f);
            Assert.AreEqual(1f, m.Alpha, 1e-5f);
            m.Tick(m.Page.Duration - 1f - 0.1f);
            Assert.Less(m.Alpha, 0.5f);
        }

        [Test]
        public void ComposedText_UsesHeadingRuleAndRows()
        {
            var m = new TerminatorHudModel(7);
            var page = m.Page;
            for (var i = 0; i < page.Blocks.Length; i++)
            {
                if (page.Blocks[i].Kind != HudBlockKind.Numbers || !page.Blocks[i].Rule || page.Blocks[i].Heading == null) continue;
                var lines = m.Compose(i).Split('\n');
                Assert.AreEqual(page.Blocks[i].Heading, lines[0]);
                StringAssert.StartsWith("***", lines[1]);
                Assert.AreEqual(2 + page.Blocks[i].Rows, lines.Length);
                return;
            }
            Assert.Fail("page 0 has no ruled, headed number table");
        }
    }
}
