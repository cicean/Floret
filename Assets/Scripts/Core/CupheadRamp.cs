using System;

namespace Floret
{
    /// <summary>
    /// The Cuphead colour ramp for the system passthrough colour map: luminance 0..1 to five flat, faded vintage tones
    /// (dark brown, plum-brown, terracotta, tan, cream), with a narrow soft step between them. It gives the part of the
    /// view outside the camera picture the same flat cel bands as the shader overlay, while keeping real shapes and detail.
    /// Pure logic, no engine types.
    /// </summary>
    public static class CupheadRamp
    {
        public const int Bands = 5;

        /// <summary>Position inside a band where the step to the next tone begins (0.5 = the upper half blends).</summary>
        public const float SoftStart = 0.5f;

        static readonly float[][] Colors =
        {
            new[] { 0.17f, 0.10f, 0.15f },     // dark plum
            new[] { 0.38f, 0.24f, 0.28f },     // mauve brown
            new[] { 0.66f, 0.44f, 0.34f },     // terracotta
            new[] { 0.88f, 0.70f, 0.50f },     // tan
            new[] { 1.00f, 0.95f, 0.80f },     // cream
        };

        public static void Evaluate(float t, out float r, out float g, out float b)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            var q = t * Bands;
            var band = Math.Min(Bands - 1, (int)Math.Floor(q));
            var f = q - band;
            // Soft step over the upper part of each band into the next. A wide step keeps passthrough sensor noise from flipping
            // pixels between two flat tones on gradients (that read as flicker); only a small colour wobble is left.
            var s = f <= SoftStart ? 0f : (f - SoftStart) / (1f - SoftStart);
            s = s * s * (3f - 2f * s);
            var a = Colors[band];
            var n = Colors[Math.Min(Bands - 1, band + 1)];
            r = a[0] + (n[0] - a[0]) * s;
            g = a[1] + (n[1] - a[1]) * s;
            b = a[2] + (n[2] - a[2]) * s;
        }
    }
}
