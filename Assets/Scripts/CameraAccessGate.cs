using System;
using Meta.XR;
using UnityEngine;
using UnityEngine.Android;

namespace Floret
{
    public enum CameraAccessState
    {
        Unknown,
        Requesting,
        Granted,
        Streaming,
        Denied,
        Unsupported,
    }

    /// <summary>
    /// Owns the headset camera permission. Nothing may read passthrough camera frames until
    /// <see cref="State"/> is Granted (spec: passthrough-camera-access, "Camera permission request").
    /// </summary>
    public class CameraAccessGate : MonoBehaviour
    {
        const string Tag = "[Floret] ";
        static readonly string Permission_ = OVRPermissionsRequester.PassthroughCameraAccessPermission;

        public static CameraAccessState State { get; private set; } = CameraAccessState.Unknown;
        public static event Action<CameraAccessState> StateChanged;

        void Start() => Evaluate();

        void OnApplicationFocus(bool focus)
        {
            // The system permission dialog takes focus; re-check when the user comes back.
            if (focus && State == CameraAccessState.Requesting) Evaluate(requestIfNeeded: false);
        }

        void Evaluate(bool requestIfNeeded = true)
        {
#if UNITY_EDITOR
            // Editor over Link has no Android permission system.
            Set(PassthroughCameraAccess.IsSupported ? CameraAccessState.Granted : CameraAccessState.Unsupported);
            return;
#else
            if (!PassthroughCameraAccess.IsSupported)
            {
                Set(CameraAccessState.Unsupported);
                return;
            }

            if (Permission.HasUserAuthorizedPermission(Permission_))
            {
                Set(CameraAccessState.Granted);
                return;
            }

            if (!requestIfNeeded) return;

            Set(CameraAccessState.Requesting);
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Set(CameraAccessState.Granted);
            callbacks.PermissionDenied += _ => Set(CameraAccessState.Denied);
            callbacks.PermissionDeniedAndDontAskAgain += _ => Set(CameraAccessState.Denied);
            Permission.RequestUserPermission(Permission_, callbacks);
#endif
        }

        /// <summary>Called by the frame display once the first camera frame has arrived.</summary>
        public static void ReportStreaming()
        {
            if (State == CameraAccessState.Granted) Set(CameraAccessState.Streaming);
        }

        static void Set(CameraAccessState state)
        {
            if (State == state) return;
            State = state;
            Debug.Log(Tag + "camera access state: " + state);
            StateChanged?.Invoke(state);
        }
    }
}
