using System;

namespace Floret
{
    /// <summary>
    /// The bounce of the cartoon characters, as in 1930s animation: squash and stretch that keeps the volume (width times
    /// height stays 1), on the beat of the Cuphead music (144 BPM), and stepped ("on twos": the clock is quantised), so the
    /// motion is drawn frame by frame and never smoothly morphs. Pure logic, no engine types.
    /// </summary>
    public static class SquashStretch
    {
        /// <summary>144 BPM.</summary>
        public const float BeatHz = 2.4f;
        /// <summary>Animation frames per second the motion is quantised to.</summary>
        public const float StepHz = 12f;

        /// <summary>Scale (x, y) at `seconds`; `phase` (radians) offsets one character from another; `amount` is the largest stretch (0.08 = 8%).</summary>
        public static (float sx, float sy) Bounce(float seconds, float phase, float amount = 0.08f)
        {
            var t = (float)Math.Floor(seconds * StepHz) / StepHz;
            var s = (float)Math.Sin(2.0 * Math.PI * BeatHz * t + phase);
            var sy = 1f + amount * s;
            return (1f / sy, sy);
        }

        /// <summary>Pop-in over `t` 0..1: 0 at the start, a small overshoot, exactly 1 at the end (ease out back).</summary>
        public static float PopIn(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c1 = 1.70158f, c3 = c1 + 1f;
            var u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
