namespace Floret
{
    /// <summary>
    /// Stepped clock for the "boil" of hand-drawn animation: outlines, texture and grain are re-drawn a fixed number of
    /// times a second (default 12), not continuously. Pure logic so it can be tested in edit mode.
    /// </summary>
    public static class BoilClock
    {
        public const float DefaultRate = 12f;

        /// <summary>Index of the drawing that is showing at `seconds`. Constant within one step, +1 at each step boundary.</summary>
        public static int Step(float seconds, float rate)
        {
            if (rate <= 0f || seconds < 0f) return 0;
            return (int)System.Math.Floor((double)seconds * rate);
        }

        /// <summary>The step index folded into 0..period-1, small enough for a float hash in a shader.</summary>
        public static float Seed(float seconds, float rate, int period = 997)
        {
            return Step(seconds, rate) % period;
        }
    }
}
