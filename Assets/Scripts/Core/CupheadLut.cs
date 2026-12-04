using System;

namespace Floret
{
    /// <summary>
    /// The Cuphead colour for the system passthrough as a 3D look-up table: every input RGB becomes one of the five
    /// flat vintage tones of <see cref="CupheadRamp"/> chosen by its brightness, tinted with a share of the input's own hue,
    /// so the area outside the camera picture keeps real colour while staying flat and posterised. The Floret/CupheadToon
    /// shader does the same per pixel (keep them in step). Pure logic, no engine types.
    /// </summary>
    public static class CupheadLut
    {
        /// <summary>Colour for one input colour. `gain` is the auto exposure, `lift` the shadow gamma, `hue` how much of the input hue is kept (0..1.5).</summary>
        public static void Evaluate(float r, float g, float b, float gain, float lift, float hue, out float or, out float og, out float ob)
        {
            var lum = 0.299f * r + 0.587f * g + 0.114f * b;
            var tone = RedRamp.Tone(lum, 0f, 0f, lift, gain);
            CupheadRamp.Evaluate(tone, out var pr, out var pg, out var pb);

            // Hue hint: input colour relative to its brightness, limited so noise and saturated spots stay tame.
            var scaled = Math.Max(0.0001f, lum * gain + 0.04f);
            var kr = Lerp(1f, Clamp(r * gain / scaled), hue);
            var kg = Lerp(1f, Clamp(g * gain / scaled), hue);
            var kb = Lerp(1f, Clamp(b * gain / scaled), hue);
            or = Math.Min(1f, pr * kr);
            og = Math.Min(1f, pg * kg);
            ob = Math.Min(1f, pb * kb);
        }

        /// <summary>Fills `colors` (size^3 entries, red varying fastest, then green, then blue) with the LUT.</summary>
        public static void Fill(UnityEngine.Color[] colors, int size, float gain, float lift, float hue)
        {
            var i = 0;
            for (var bi = 0; bi < size; bi++)
                for (var gi = 0; gi < size; gi++)
                    for (var ri = 0; ri < size; ri++)
                    {
                        Evaluate(ri / (size - 1f), gi / (size - 1f), bi / (size - 1f), gain, lift, hue, out var r, out var g, out var b);
                        colors[i++] = new UnityEngine.Color(r, g, b, 1f);
                    }
        }

        // A wider range than before, so blues, greens and reds of the room show up as the muted pastel hues of the reference.
        static float Clamp(float v) => Math.Max(0.45f, Math.Min(1.9f, v));
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
