using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Floret
{
    /// <summary>
    /// Reads the flat tuning file ({"fillGain": 0.9, "rampLift": 0.65}) that is pushed to the headset while tuning the
    /// look on device. Only numeric values are read; anything else is ignored. Pure logic, no engine types.
    /// </summary>
    public static class TuningParser
    {
        // A quoted key, a colon, then a number (verbatim string: "" is a quote, backslashes are regex escapes).
        static readonly Regex Pair = new Regex(@"""([A-Za-z0-9_]+)""\s*:\s*(-?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)");

        public static Dictionary<string, float> Parse(string json)
        {
            var values = new Dictionary<string, float>();
            if (string.IsNullOrEmpty(json)) return values;
            foreach (Match m in Pair.Matches(json))
                if (float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    values[m.Groups[1].Value] = v;
            return values;
        }
    }
}
