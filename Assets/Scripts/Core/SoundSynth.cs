using System;

namespace Floret
{
    /// <summary>
    /// Generates the filter sounds as mono float buffers (44.1 kHz): no audio files, no engine types, deterministic by seed.
    /// Matrix: rising low drone + code-build noise + sub hit, then a drone pad with data blips. Minecraft: block pop + soft
    /// piano arpeggio, then sparse piano notes. HUD: a short power-up sweep.
    /// </summary>
    public static class SoundSynth
    {
        public const int Rate = 44100;
        const double Tau = Math.PI * 2.0;

        // ---- building blocks ----------------------------------------------------------------------------------------

        static float[] Buffer(float seconds) => new float[(int)(Rate * seconds)];

        /// <summary>Scales so the loudest sample is `peak`, then fades the first and last `fade` seconds to exactly zero.</summary>
        static float[] Finish(float[] b, float peak, float fade)
        {
            var max = 0f;
            foreach (var s in b) max = Math.Max(max, Math.Abs(s));
            var g = max > 1e-6f ? peak / max : 0f;
            var n = Math.Min((int)(fade * Rate), b.Length / 2);
            for (var i = 0; i < b.Length; i++)
            {
                var e = 1f;
                if (i < n) e = i / (float)n;
                else if (i >= b.Length - n) e = (b.Length - 1 - i) / (float)n;
                b[i] *= g * e;
            }
            return b;
        }

        // One piano-like note mixed into `b` at `start` seconds: soft attack, four partials, exponential decay.
        static void Note(float[] b, float start, double freq, float seconds, float gain)
        {
            var s0 = (int)(start * Rate);
            var n = (int)(seconds * Rate);
            for (var i = 0; i < n && s0 + i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var attack = Math.Min(1.0, t / 0.006);
                var v = 0.0;
                for (var p = 1; p <= 4; p++)
                    v += Math.Sin(Tau * freq * p * t) / p * Math.Exp(-t * (2.2 + p * 1.4));
                b[s0 + i] += (float)(v * attack) * gain;
            }
        }

        // Soft room reverb feel: a few decaying echo taps, so single piano notes bloom like the game's calm music.
        static void Echo(float[] b)
        {
            var taps = new[] { (0.29f, 0.38f), (0.58f, 0.24f), (0.93f, 0.15f), (1.37f, 0.08f) };
            var src = (float[])b.Clone();
            foreach (var (delay, gain) in taps)
            {
                var d = (int)(delay * Rate);
                for (var i = d; i < b.Length; i++) b[i] += src[i - d] * gain;
            }
        }

        // ---- Matrix ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// 2.4 s: from 0 to 2.0 s a drone sweeping 45 -> 110 Hz and growing, with band-passed noise rising 300 -> 3000 Hz (the
        /// code building up); at 2.0 s a 40 Hz sub hit that decays. Matches the 2 s column build-up of the rain.
        /// </summary>
        public static float[] MatrixEntry(int seed = 1)
        {
            var b = Buffer(2.4f);
            var rng = new Random(seed);
            double phase = 0, low = 0, band = 0;
            for (var i = 0; i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var u = Math.Min(1.0, t / 2.0);
                var env = u * u;
                var f = 45.0 + 65.0 * u;
                phase += Tau * f / Rate;
                var saw = (phase / Math.PI) % 2.0 - 1.0;
                var drone = (Math.Sin(phase) * 0.7 + saw * 0.25) * env;

                // State-variable band-pass noise with a rising centre.
                var fc = 300.0 + 2700.0 * u * u;
                var k = 2.0 * Math.Sin(Math.PI * fc / Rate);
                var input = rng.NextDouble() * 2 - 1;
                var high = input - low - 0.35 * band;
                band += k * high;
                low += k * band;
                var noise = band * 0.5 * env * (t < 2.0 ? 1.0 : Math.Exp(-(t - 2.0) * 25));

                var hit = 0.0;
                if (t >= 2.0)
                {
                    var h = t - 2.0;
                    hit = Math.Sin(Tau * 40.0 * h) * Math.Exp(-h * 9.0) * 1.2;
                }
                b[i] = (float)(drone + noise + hit);
            }
            return Finish(b, 0.9f, 0.01f);
        }

        /// <summary>Loop-safe drone pad: two detuned low sines with a slow tremolo and sparse high blips.</summary>
        public static float[] MatrixAmbient(float seconds = 12f, int seed = 2)
        {
            var b = Buffer(seconds);
            var rng = new Random(seed);
            for (var i = 0; i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var trem = 0.75 + 0.25 * Math.Sin(Tau * 0.15 * t);
                b[i] = (float)((Math.Sin(Tau * 55.0 * t) + 0.8 * Math.Sin(Tau * 55.7 * t) + 0.25 * Math.Sin(Tau * 110.0 * t)) * 0.3 * trem);
            }
            var at = 0.4;
            while (at < seconds - 0.5)
            {
                var freq = 1200.0 + rng.NextDouble() * 1200.0;
                var start = (int)(at * Rate);
                var n = (int)(0.012 * Rate);
                for (var i = 0; i < n && start + i < b.Length; i++)
                    b[start + i] += (float)(Math.Sin(Tau * freq * i / Rate) * Math.Exp(-i / (0.003 * Rate)) * 0.35);
                at += 0.4 + rng.NextDouble() * 1.1;
            }
            return Finish(b, 0.8f, 0.05f);
        }

        static double Ramp(double x, double a, double b) { var u = Math.Max(0.0, Math.Min(1.0, (x - a) / (b - a))); return u * u * (3 - 2 * u); }

        /// <summary>
        /// About 50 s of original Matrix-style music in A minor at 96 BPM, loop-safe: a low drone with a pad, rising noise, a sub
        /// kick, 16th hats and a plucked digital arpeggio that build over 12 bars (the reference clip's quiet-to-heavy curve),
        /// then fall back to the bare drone so the loop seam is clean. Heavy to compute: call it off the main thread.
        /// </summary>
        public static float[] MatrixMusic(int seed = 7)
        {
            const double Bpm = 96.0;
            var beat = 60.0 / Bpm;
            var bar = beat * 4;
            var bars = 20;
            var b = Buffer((float)(bar * bars));
            var rng = new Random(seed);
            var arp = new float[b.Length];
            var chords = new[] { new[] { 110.0, 130.81, 164.81 }, new[] { 110.0, 130.81, 164.81 }, new[] { 87.31, 130.81, 174.61 }, new[] { 98.0, 123.47, 146.83 } };

            double lp = 0, ph = 0;
            for (var i = 0; i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var bi = t / bar;   // position in bars

                // Drone: A1, never fully silent so the loop seam is continuous.
                var dg = 0.35 + 0.65 * Ramp(bi, 0, 12) * (1 - Ramp(bi, 16, 20));
                // A2 + a fifth (110 Hz is well clear of the 50/60 Hz mains-hum pitch); pure sines, no saw buzz.
                ph += Tau * 110.0 / Rate;
                var v = (Math.Sin(ph) * 0.75 + Math.Sin(ph * 1.5) * 0.2 * Ramp(bi, 6, 12)) * dg * 0.4;

                // Pad: the bar's chord, three soft notes with a slow swell.
                var pg = Ramp(bi, 4, 8) * (1 - Ramp(bi, 16, 19)) * 0.16;
                if (pg > 0)
                {
                    var chord = chords[(int)bi % 4];
                    var swell = 0.7 + 0.3 * Math.Sin(Tau * 0.12 * t);
                    foreach (var f in chord)
                        v += (Math.Sin(Tau * f * t) + 0.35 * Math.Sin(Tau * f * 2.003 * t)) * pg * swell * 0.5;
                }

                // Riser: noise through a one-pole low-pass whose cut-off climbs, in bars 4-8 and 10-12.
                var rg = Math.Max(Ramp(bi, 4, 8) * (1 - Ramp(bi, 8, 8.3)), Ramp(bi, 10, 12) * (1 - Ramp(bi, 12, 12.2))) * 0.35;
                if (rg > 0)
                {
                    var local = bi < 9 ? (bi - 4) / 4.0 : (bi - 10) / 2.0;
                    // A rising sine sweep, not noise: clean, no hiss.
                    lp += Tau * (220.0 + 1100.0 * local * local) / Rate;
                    v += Math.Sin(lp) * rg * (0.15 + 0.25 * local);
                }
                b[i] = (float)v;
            }

            // Events: sparse high pings in the intro, kick, hats, arpeggio.
            var pings = new[] { 880.0, 1318.5, 1760.0 };
            for (var p = 0.0; p < bar * 5; p += beat * (1.5 + rng.NextDouble() * 2.5))
                AddPluck(b, p, pings[rng.Next(pings.Length)], 0.9, 0.12 * (1 - Ramp(p / bar, 4, 5)), 3);

            var scale = new[] { 220.0, 261.63, 329.63, 392.0, 440.0, 329.63, 261.63, 392.0 };
            for (var step = 0; step < bars * 16; step++)
            {
                var t = step * beat / 4;
                var bi = t / bar;
                var eighth = step % 2 == 0;

                if (step % 4 == 0)   // kick on every beat
                {
                    var kg = Ramp(bi, 8, 10) * (1 - Ramp(bi, 17, 19));
                    if (kg > 0) AddKick(b, t, kg * 0.9);
                }
                var hg = Ramp(bi, 12, 13) * (1 - Ramp(bi, 17, 18)) * 0.12;
                if (hg > 0 && (step % 4 != 0 || rng.Next(2) == 0)) AddHat(b, t, hg, rng);
                var ag = Ramp(bi, 6, 10) * (1 - Ramp(bi, 17, 19)) * 0.3;
                if (ag > 0 && eighth) AddPluck(arp, t, scale[(step / 2) % scale.Length] * ((step / 16) % 2 == 1 ? 2 : 1), 0.35, ag, 2);
            }
            Echo(arp);
            for (var i = 0; i < b.Length; i++) b[i] += arp[i] * 0.8f;
            return Finish(b, 0.85f, 0.05f);
        }

        static void AddPluck(float[] b, double start, double freq, double seconds, double gain, int partials)
        {
            var s0 = (int)(start * Rate);
            var n = (int)(seconds * Rate);
            for (var i = 0; i < n && s0 + i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var v = 0.0;
                for (var p = 1; p <= partials; p++) v += Math.Sin(Tau * freq * p * t) / p * Math.Exp(-t * (7.0 + 5 * p) / Math.Max(0.2, seconds * 2));
                b[s0 + i] += (float)(v * Math.Min(1.0, t / 0.003) * gain);
            }
        }

        static void AddKick(float[] b, double start, double gain)
        {
            var s0 = (int)(start * Rate);
            var n = (int)(0.28 * Rate);
            for (var i = 0; i < n && s0 + i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var f = 38.0 + 90.0 * Math.Exp(-t * 28.0);
                b[s0 + i] += (float)(Math.Sin(Tau * f * t) * Math.Exp(-t * 11.0) * gain);
            }
        }

        static void AddHat(float[] b, double start, double gain, Random rng)
        {
            // A short tonal tick rather than white noise (noise hats read as a constant hiss once echoed).
            AddPluck(b, start, rng.Next(2) == 0 ? 2637.0 : 3136.0, 0.07, gain * 1.6, 1);
        }

        // ---- Minecraft ------------------------------------------------------------------------------------------------

        /// <summary>1.9 s: a block-place pop (pitch-dropping thump + noise tick), then a soft C-E-G arpeggio.</summary>
        public static float[] MinecraftEntry(int seed = 3)
        {
            var b = Buffer(1.9f);
            var rng = new Random(seed);
            for (var i = 0; i < (int)(0.09 * Rate); i++)
            {
                var t = i / (double)Rate;
                var f = 220.0 * Math.Exp(-t * 18.0) + 70.0;
                b[i] += (float)(Math.Sin(Tau * f * t) * Math.Exp(-t * 40.0) * 0.9 + (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 120.0) * 0.5);
            }
            Note(b, 0.18f, 261.63, 1.2f, 0.55f);
            Note(b, 0.32f, 329.63, 1.2f, 0.5f);
            Note(b, 0.46f, 392.00, 1.4f, 0.55f);
            Echo(b);
            return Finish(b, 0.85f, 0.005f);
        }

        /// <summary>Quiet loop of sparse soft piano notes from a C major pentatonic set, with wide gaps.</summary>
        public static float[] MinecraftAmbient(float seconds = 40f, int seed = 4)
        {
            var b = Buffer(seconds);
            var rng = new Random(seed);
            var scale = new[] { 261.63, 293.66, 329.63, 392.00, 440.00, 523.25 };
            var at = 1.0;
            while (at < seconds - 4.0)
            {
                var notes = rng.Next(1, 4);
                for (var k = 0; k < notes; k++)
                    Note(b, (float)(at + k * (0.25 + rng.NextDouble() * 0.35)), scale[rng.Next(scale.Length)] * (rng.Next(4) == 0 ? 0.5 : 1.0), 3.0f, 0.4f);
                at += 5.0 + rng.NextDouble() * 5.0;
            }
            Echo(b);
            return Finish(b, 0.7f, 0.1f);
        }

        // ---- Cuphead --------------------------------------------------------------------------------------------------

        // One "tack piano" note: two slightly detuned strings, five partials, fast decay (the rinky-tink of 1930s rag).
        static void HonkyNote(float[] b, double start, double freq, double seconds, double gain)
        {
            var s0 = (int)(start * Rate);
            var n = (int)(seconds * Rate);
            for (var i = 0; i < n && s0 + i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var v = 0.0;
                for (var p = 1; p <= 5; p++)
                {
                    var decay = Math.Exp(-t * (3.0 + p * 2.2) / Math.Max(0.15, seconds));
                    v += (Math.Sin(Tau * freq * p * t) + Math.Sin(Tau * freq * 1.006 * p * t)) * 0.5 / p * decay;
                }
                b[s0 + i] += (float)(v * Math.Min(1.0, t / 0.002) * gain);
            }
        }

        // Sparse record-crackle pops over the whole buffer, so the music sounds like an old shellac disc.
        static void Crackle(float[] b, Random rng, double density, double gain)
        {
            for (var i = 0; i < b.Length - 1; i++)
            {
                if (rng.NextDouble() >= density) continue;
                var a = (rng.NextDouble() - 0.5) * 2.0 * gain * (0.3 + rng.NextDouble());
                b[i] += (float)a;
                b[i + 1] -= (float)(a * 0.6);
            }
        }

        /// <summary>
        /// About 26.7 s of original 1930s ragtime in C at 144 BPM, loop-safe: stride piano (bass on beats 1 and 3, chord on 2 and 4)
        /// under a syncopated swung right-hand melody over a 16-bar turnaround (C, A7, D7, G7, C, A7, Dm, G7, twice), with a short
        /// slap echo and record crackle. Deterministic by seed.
        /// </summary>
        public static float[] CupheadMusic(int seed = 11)
        {
            const double Bpm = 144.0;
            const int Bars = 16;
            var beat = 60.0 / Bpm;
            var bar = beat * 4;
            var b = Buffer((float)(bar * Bars));
            var rng = new Random(seed);

            // Per chord of the 8-bar form: bass root and fifth, the chord shell, and the melody pool (an octave up).
            var roots = new[] { 65.41, 55.00, 73.42, 49.00, 65.41, 55.00, 73.42, 49.00 };
            var fifths = new[] { 98.00, 82.41, 110.00, 73.42, 98.00, 82.41, 110.00, 73.42 };
            var shells = new[]
            {
                new[] { 261.63, 329.63, 392.00 }, new[] { 277.18, 329.63, 392.00 },
                new[] { 261.63, 293.66, 369.99 }, new[] { 246.94, 293.66, 349.23 },
                new[] { 261.63, 329.63, 392.00 }, new[] { 277.18, 329.63, 392.00 },
                new[] { 261.63, 293.66, 349.23 }, new[] { 246.94, 293.66, 349.23 },
            };
            var pools = new[]
            {
                new[] { 523.25, 587.33, 659.25, 783.99, 880.00 },
                new[] { 493.88, 554.37, 659.25, 783.99, 880.00 },
                new[] { 523.25, 587.33, 739.99, 880.00, 987.77 },
                new[] { 493.88, 587.33, 698.46, 783.99, 987.77 },
                new[] { 523.25, 587.33, 659.25, 783.99, 880.00 },
                new[] { 493.88, 554.37, 659.25, 783.99, 880.00 },
                new[] { 523.25, 587.33, 698.46, 880.00, 1046.50 },
                new[] { 493.88, 587.33, 698.46, 783.99, 987.77 },
            };
            // Syncopated eighth-note patterns (slots 0..7 of a bar); the melody picks one per bar.
            var rhythms = new[]
            {
                new[] { 0, 2, 3, 5, 6 }, new[] { 0, 1, 3, 4, 6 }, new[] { 0, 3, 4, 6, 7 }, new[] { 1, 2, 4, 5, 7 },
            };

            var pos = 2;    // position in the melody pool, random walk
            for (var bi = 0; bi < Bars; bi++)
            {
                var c = bi % 8;
                var t0 = bi * bar;
                // Stride left hand.
                HonkyNote(b, t0, roots[c], 0.55, 0.55);
                HonkyNote(b, t0 + 2 * beat, fifths[c], 0.5, 0.5);
                foreach (var beatIndex in new[] { 1, 3 })
                    foreach (var f in shells[c])
                        HonkyNote(b, t0 + beatIndex * beat, f, 0.28, 0.2);

                // Swung syncopated right hand.
                var pattern = rhythms[rng.Next(rhythms.Length)];
                var pool = pools[c];
                foreach (var slot in pattern)
                {
                    pos = Math.Max(0, Math.Min(pool.Length - 1, pos + rng.Next(-2, 3)));
                    var swing = slot % 2 == 1 ? beat * 0.12 : 0.0;
                    HonkyNote(b, t0 + slot * beat / 2 + swing, pool[pos], 0.3, 0.45);
                }
            }

            // Short slap echo, then the crackle.
            var dry = (float[])b.Clone();
            var d = (int)(0.11 * Rate);
            for (var i = d; i < b.Length; i++) b[i] += dry[i - d] * 0.2f;
            Crackle(b, rng, 0.00018, 0.05);
            return Finish(b, 0.8f, 0.05f);
        }

        /// <summary>1.6 s: a needle dropping on a record (crackle), then a quick rising piano flourish ending on a C major chord.</summary>
        public static float[] CupheadEntry(int seed = 12)
        {
            var b = Buffer(1.6f);
            var rng = new Random(seed);
            var notes = new[] { 261.63, 329.63, 392.00, 523.25, 659.25, 783.99, 1046.50 };
            for (var k = 0; k < notes.Length; k++) HonkyNote(b, 0.35 + k * 0.07, notes[k], 0.35, 0.4);
            foreach (var f in new[] { 261.63, 329.63, 392.00, 523.25 }) HonkyNote(b, 0.95, f, 0.6, 0.35);
            Crackle(b, rng, 0.0009, 0.18);
            return Finish(b, 0.8f, 0.01f);
        }

        // ---- HUD ------------------------------------------------------------------------------------------------------

        /// <summary>0.35 s rising sweep 400 -> 1400 Hz with a short click at the start.</summary>
        public static float[] HudEntry()
        {
            var b = Buffer(0.35f);
            double phase = 0;
            for (var i = 0; i < b.Length; i++)
            {
                var t = i / (double)Rate;
                var u = t / 0.35;
                phase += Tau * (400.0 + 1000.0 * u * u) / Rate;
                var env = Math.Min(1.0, t / 0.01) * (1.0 - u);
                b[i] = (float)(Math.Sin(phase) * 0.6 * env + (i < 120 ? Math.Sin(Tau * 2200.0 * t) * 0.5 : 0.0));
            }
            return Finish(b, 0.8f, 0.004f);
        }
    }
}
