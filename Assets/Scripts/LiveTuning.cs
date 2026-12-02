using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Development aid: reads tune.json from the app's files folder twice a second and exposes the numbers, so the look
    /// can be tuned on the headset without rebuilding. Push a new file with adb, look at the headset, repeat.
    /// Consumers call Get(key, default) and re-apply when Version changes. Without the file everything uses the defaults.
    /// </summary>
    public class LiveTuning : MonoBehaviour
    {
        static Dictionary<string, float> values = new Dictionary<string, float>();

        public static int Version { get; private set; }

        public static float Get(string key, float fallback) =>
            values.TryGetValue(key, out var v) ? v : fallback;

        string path;
        DateTime lastWrite;
        float next;

        void Awake()
        {
            path = Path.Combine(Application.persistentDataPath, "tune.json");
            Debug.Log("[Floret] tuning file: " + path);
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try
            {
                if (!File.Exists(path))
                {
                    if (values.Count > 0) { values = new Dictionary<string, float>(); Version++; Debug.Log("[Floret] tuning cleared"); }
                    return;
                }
                var written = File.GetLastWriteTimeUtc(path);
                if (written == lastWrite) return;
                lastWrite = written;
                values = TuningParser.Parse(File.ReadAllText(path));
                Version++;
                Debug.Log("[Floret] tuning: " + string.Join(", ", values));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Floret] tuning read failed: " + e.Message);
            }
        }
    }
}
