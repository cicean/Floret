using UnityEngine;

namespace Floret
{
    /// <summary>One selectable filter: how to draw the camera feed, the matching look for the periphery, and an optional overlay.</summary>
    public enum RampKind { Red, Green, Cuphead }

    public enum SoundProfile { None, Hud, Matrix, Minecraft, Cuphead }

    [CreateAssetMenu(menuName = "Floret/Filter", fileName = "Filter")]
    public class FilterDefinition : ScriptableObject
    {
        public string displayName = "Filter";

        [Tooltip("Template material for the camera feed (shader needs _MainTex and _Eye). Instanced per eye.")]
        public Material feedMaterial;

        [Header("Periphery (system passthrough around the camera feed)")]
        [Tooltip("Give the system passthrough layer the same look so the whole field of view is filtered.")]
        public bool stylePeriphery = true;
        [Range(-1f, 1f)] public float peripheryBrightness = 0f;
        [Range(-1f, 1f)] public float peripheryContrast = 0.4f;
        [Range(-1f, 1f)] public float peripherySaturation = -1f;

        [Header("Colour ramp (Terminator red / Matrix green)")]
        [Tooltip("Colour the system passthrough with the ramp (Floret.RedRamp or Floret.GreenRamp) instead of brightness/contrast/saturation, so it matches the feed shader.")]
        public bool useRamp;
        public RampKind rampKind;
        [Range(-1f, 1f)] public float rampContrast = 0.25f;
        [Range(-1f, 1f)] public float rampBrightness = 0.08f;
        [Tooltip("Shadow lift (gamma). Below 1 brightens shadows so dim rooms keep detail.")]
        [Range(0.3f, 1.5f)] public float rampLift = 0.55f;

        [Header("Depth")]
        [Tooltip("The filter draws from the headset environment depth (Matrix, Minecraft). Flat 2D filters (HUD, Terminator, Cuphead) leave it off. FilterController owns the depth switch.")]
        public bool needsDepth;

        [Header("Passthrough edges (Cuphead ink)")]
        [Tooltip("Let the system passthrough layer draw edges over the whole view (full field of view, real detail, no dependence on the camera picture).")]
        public bool edgeRendering;
        public Color edgeColor = new Color(0.06f, 0.04f, 0.05f, 1f);
        [Tooltip("Fixed exposure gain for the Cuphead colour LUT when auto exposure is off (a moving gain would shift the flat bands and read as flicker).")]
        [Range(0.5f, 4f)] public float fixedGain = 1.6f;

        [Header("Full-field mode")]
        [Tooltip("Hide the camera-image quads and colour the whole view through the system passthrough layer only: uniform, always on, no window edge. Camera frames are still used for detection and the zoom box.")]
        public bool systemPassthroughOnly;
        [Tooltip("Steer the red look to the scene brightness (AutoExposure).")]
        public bool autoExposure;
        [Tooltip("Mean luminance (0..1) the auto exposure steers the scene to.")]
        [Range(0.05f, 0.6f)] public float exposureTarget = 0.28f;
        [Tooltip("Log-average metering (dim rooms with a bright lamp).")]
        public bool exposureLogAverage;

        [Tooltip("Draw red target boxes on people while this filter is active (on-device detection).")]
        public bool detectPeople;
        [Tooltip("Draw the target boxes (Terminator HUD). Off when another overlay uses the detections itself.")]
        public bool showTargetBoxes = true;

        [Tooltip("Optional overlay (e.g. HUD) shown while this filter is active. Created under the centre eye.")]
        public GameObject overlayPrefab;

        [Header("Sound (FilterAudio)")]
        [Tooltip("Generated entry and ambient sounds for this filter.")]
        public SoundProfile soundProfile;
        [Tooltip("Optional replacement for the generated entry sound (played once on switching in).")]
        public AudioClip entryClip;
        [Tooltip("Optional replacement for the generated ambient loop.")]
        public AudioClip ambientClip;
        [Tooltip("The ambient clip is real music: play it from the start of the switch, instead of the generated entry sound and the delayed quiet bed.")]
        public bool ambientIsMusic;
    }
}
