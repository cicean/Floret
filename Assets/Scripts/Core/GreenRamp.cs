using System;

namespace Floret
{
    /// <summary>
    /// The Matrix colour ramp: luminance 0..1 to green monochrome (black, deep green, saturated green, yellow-green
    /// highlights, as in the reference thumbnail). Used to build the system passthrough colour map; tone shaping
    /// (exposure, lift, contrast) is RedRamp.Tone, shared by all ramps. Pure logic, no engine types.
    /// </summary>
    public static class GreenRamp
    {
        static readonly float[] Stops = { 0f, 0.25f, 0.55f, 0.8f, 1f };
        static readonly float[][] Colors =
        {
            new[] { 0.00f, 0.00f, 0.00f },
            new[] { 0.00f, 0.10f, 0.02f },
            new[] { 0.04f, 0.52f, 0.12f },
            new[] { 0.30f, 0.95f, 0.28f },
            new[] { 0.85f, 1.00f, 0.60f },
        };

        public static void Evaluate(float t, out float r, out float g, out float b)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            var i = 0;
            while (i < Stops.Length - 2 && t > Stops[i + 1]) i++;
            var f = (t - Stops[i]) / (Stops[i + 1] - Stops[i]);
            r = Colors[i][0] + (Colors[i + 1][0] - Colors[i][0]) * f;
            g = Colors[i][1] + (Colors[i + 1][1] - Colors[i][1]) * f;
            b = Colors[i][2] + (Colors[i + 1][2] - Colors[i][2]) * f;
        }
    }
}
