using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Small head-locked text showing the camera access state. When camera frames cannot be used the
    /// view stays on the system passthrough layer (fallback) and this label says so (spec: passthrough-camera-access,
    /// "Fallback when frames are unavailable"). Folded into the debug readout later.
    /// </summary>
    public class StatusLabel : MonoBehaviour
    {
        [SerializeField] TextMesh text;

        void OnEnable() => CameraAccessGate.StateChanged += Refresh;
        void OnDisable() => CameraAccessGate.StateChanged -= Refresh;
        void Start() => Refresh(CameraAccessGate.State);

        public static string Describe(CameraAccessState state)
        {
            switch (state)
            {
                case CameraAccessState.Denied:
                    return "Frame access unavailable (permission denied)\nshowing system passthrough";
                case CameraAccessState.Unsupported:
                    return "Frame access unavailable (device or OS not supported)\nshowing system passthrough";
                case CameraAccessState.Requesting:
                    return "Waiting for camera permission...";
                default:
                    return ""; // normal operation: the debug readout shows the state
            }
        }

        public static bool IsFallback(CameraAccessState state) =>
            state == CameraAccessState.Denied || state == CameraAccessState.Unsupported;

        void Refresh(CameraAccessState state)
        {
            if (text == null) return;
            text.text = Describe(state);
            text.color = IsFallback(state) ? new Color(1f, 0.35f, 0.3f) : Color.white;
        }
    }
}
