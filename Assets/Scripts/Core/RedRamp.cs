using System;

namespace Floret
{
    /// <summary>
    /// The Terminator-vision colour ramp: luminance 0..1 to red monochrome (black, dark red, saturated red,
    /// pink-white highlights). One source of truth: the periphery colour map is built from it, and the shader
    /// (FloretRamp.cginc) uses the same key colours. Pure logic, no engine types.
    /// </summary>
    public static class RedRamp
    {
        // Keep in sync with Assets/Shaders/FloretRamp.cginc.
        static readonly float[] Stops = { 0f, 0.25f, 0.55f, 0.8f, 1f };
        static readonly float[][] Colors =
        {
            new[] { 0.00f, 0.00f, 0.00f },
            new[] { 0.32f, 0.034f, 0.031f },
            new[] { 0.80f, 0.105f, 0.093f },
            new[] { 1.00f, 0.250f, 0.220f },
            new[] { 1.00f, 0.900f, 0.860f },
        };

        /// <summary>Exposure gain, shadow lift (gamma), then contrast around mid-grey and brightness offset, same order as the shader.</summary>
        public static float Tone(float luminance, float contrast, float brightness, float lift = 1f, float exposure = 1f)
        {
            // exposure scales the scene first (auto exposure); lift < 1 raises shadows so dim rooms keep detail.
            var e = Math.Max(0f, Math.Min(1f, luminance * exposure));
            var l = (float)Math.Pow(e, lift);
            var g = (l - 0.5f) * (1f + contrast) + 0.5f + brightness;
            return Math.Max(0f, Math.Min(1f, g));
        }

        /// <summary>Gain that brings a scene with mean luminance `mean` (0..1) to `target`, limited to [min, max].</summary>
        public static float ExposureGain(float mean, float target, float min, float max)
        {
            return Math.Max(min, Math.Min(max, target / Math.Max(mean, 0.01f)));
        }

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
