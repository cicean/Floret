using System;
using NUnit.Framework;

namespace Floret.Tests
{
    public class SoundSynthTests
    {
        static float Peak(float[] b) { var m = 0f; foreach (var s in b) m = Math.Max(m, Math.Abs(s)); return m; }

        static void AssertValid(float[] b, float seconds)
        {
            Assert.AreEqual(seconds * SoundSynth.Rate, b.Length, 2f);
            Assert.Greater(Peak(b), 0.3f, "not silent");
            Assert.LessOrEqual(Peak(b), 1f, "never above full scale");
            Assert.AreEqual(0f, b[0], 1e-4f);
            Assert.AreEqual(0f, b[b.Length - 1], 1e-3f);
            foreach (var s in b) Assert.IsFalse(float.IsNaN(s));
        }

        [Test] public void MatrixEntry_IsValid() => AssertValid(SoundSynth.MatrixEntry(), 2.4f);
        [Test] public void MatrixAmbient_IsValid() => AssertValid(SoundSynth.MatrixAmbient(), 12f);
        [Test] public void MinecraftEntry_IsValid() => AssertValid(SoundSynth.MinecraftEntry(), 1.9f);
        [Test] public void MinecraftAmbient_IsValid() => AssertValid(SoundSynth.MinecraftAmbient(), 40f);
        [Test] public void HudEntry_IsValid() => AssertValid(SoundSynth.HudEntry(), 0.35f);
        [Test] public void CupheadEntry_IsValid() => AssertValid(SoundSynth.CupheadEntry(), 1.6f);
        [Test] public void CupheadMusic_IsValid() => AssertValid(SoundSynth.CupheadMusic(), 16 * 4 * 60f / 144f);

        [Test]
        public void CupheadMusic_IsDeterministic_AndSeedChangesIt()
        {
            CollectionAssert.AreEqual(SoundSynth.CupheadMusic(5), SoundSynth.CupheadMusic(5));
            CollectionAssert.AreNotEqual(SoundSynth.CupheadMusic(5), SoundSynth.CupheadMusic(6));
        }

        [Test]
        public void MatrixMusic_IsValid_BuildsUp_AndLoopsCleanly()
        {
            var b = SoundSynth.MatrixMusic();
            AssertValid(b, 50f);
            float Rms(float a, float c) { double s = 0; var i0 = (int)(a * SoundSynth.Rate); var i1 = (int)(c * SoundSynth.Rate); for (var i = i0; i < i1; i++) s += b[i] * b[i]; return (float)Math.Sqrt(s / (i1 - i0)); }
            Assert.Greater(Rms(30f, 40f), Rms(0f, 8f) * 2f);     // builds up
            Assert.Less(Rms(46f, 50f), Rms(30f, 40f) * 0.7f);    // falls back before the loop point
        }

        [Test]
        public void SameSeed_SameBuffer_DifferentSeed_Differs()
        {
            CollectionAssert.AreEqual(SoundSynth.MatrixAmbient(6f, 5), SoundSynth.MatrixAmbient(6f, 5));
            CollectionAssert.AreNotEqual(SoundSynth.MatrixAmbient(6f, 5), SoundSynth.MatrixAmbient(6f, 6));
        }

        [Test]
        public void MatrixEntry_BuildsUp_ThenHits()
        {
            var b = SoundSynth.MatrixEntry();
            float Rms(float a, float c) { double s = 0; var i0 = (int)(a * SoundSynth.Rate); var i1 = (int)(c * SoundSynth.Rate); for (var i = i0; i < i1; i++) s += b[i] * b[i]; return (float)Math.Sqrt(s / (i1 - i0)); }
            Assert.Greater(Rms(1.5f, 1.9f), Rms(0.1f, 0.5f) * 2f);   // louder near the end of the build-up
            Assert.Greater(Peak(b), 0.85f);                            // the sub hit is the peak
        }
    }
}
