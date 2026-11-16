using System;
using Meta.XR;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Debug readout: frame rate, camera frame age (a measure of latency), camera state and a low-frame-rate flag.
    /// Hidden by default. Left controller X toggles it.
    /// </summary>
    public class DebugReadout : MonoBehaviour
    {
        [SerializeField] TextMesh text;
        [SerializeField] PassthroughCameraAccess camera_;
        [SerializeField] FilterController filters;

        const float RefreshSeconds = 0.5f;
        const float LowFpsSeconds = 5f;
        const float LogSeconds = 4f;
        float lastLog;

        bool visible;
        float timer;
        int frames;
        float fps;
        float lowSince = -1f;

        void Awake() => Apply();

        void Update()
        {
            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.LTouch))
            {
                visible = !visible;
                Apply();
            }

            frames++;
            timer += Time.unscaledDeltaTime;
            if (timer < RefreshSeconds) return;

            fps = frames / timer;
            frames = 0;
            timer = 0f;

            var target = TargetFrameRate();
            // Spec: flag a frame rate below target that lasts more than five seconds.
            var low = fps < target * 0.9f;
            if (!low) lowSince = -1f;
            else if (lowSince < 0f) lowSince = Time.unscaledTime;
            var lowFlag = lowSince >= 0f && Time.unscaledTime - lowSince > LowFpsSeconds;

            var age = "n/a";
            if (camera_ != null && camera_.enabled && camera_.IsPlaying)
                age = Mathf.Max(0f, (float)(DateTime.UtcNow - camera_.Timestamp).TotalMilliseconds).ToString("F0") + " ms";

            // Also written to the device log every few seconds, so measurements can be collected without
            // wearing the headset (adb logcat).
            if (Time.unscaledTime - lastLog > LogSeconds)
            {
                lastLog = Time.unscaledTime;
                Debug.Log($"[Floret] perf: fps {fps:F0}/{target:F0}{(lowFlag ? " LOW" : "")}, frame age {age}, " +
                          $"camera {CameraAccessGate.State}, filter {(filters != null ? filters.CurrentName : "-")}");
            }

            if (!visible || text == null) return;

            text.text =
                $"FPS {fps:F0} / {target:F0}{(lowFlag ? "  LOW FPS" : "")}\n" +
                $"Frame age {age}\n" +
                $"Camera: {CameraAccessGate.State}\n" +
                $"Filter: {(filters != null ? filters.CurrentName : "-")}\n" +
                $"Detect: {(filters != null ? filters.DetectorStatus : "-")}";
            text.color = lowFlag ? new Color(1f, 0.35f, 0.3f) : Color.white;
        }

        static float TargetFrameRate()
        {
            var f = OVRManager.display != null ? OVRManager.display.displayFrequency : 0f;
            return f > 1f ? f : 72f;
        }

        void Apply()
        {
            // Hide the text renderer only. This script lives on the same object, so the object must stay active
            // or it would stop listening for the toggle button.
            if (text == null) return;
            text.GetComponent<MeshRenderer>().enabled = visible;
        }
    }
}
