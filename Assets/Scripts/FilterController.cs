using System;
using Meta.XR.EnvironmentDepth;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Holds the filter list, the current selection and the raw-view toggle, and applies them to the camera feed.
    /// Right controller: A = next filter, B = raw view on/off.
    /// </summary>
    public class FilterController : MonoBehaviour
    {
        [SerializeField] FilterDefinition[] filters;
        [Tooltip("Unfiltered camera feed, used for the raw-view comparison.")]
        [SerializeField] Material rawMaterial;
        [SerializeField] CameraFrameDisplay display;
        [SerializeField] FilterToast toast;
        [SerializeField] Transform overlayParent;
        [Tooltip("System passthrough layer; styled to match the filter so the periphery is filtered too.")]
        [SerializeField] OVRPassthroughLayer passthroughLayer;

        [Tooltip("Measures scene brightness for the red look; used by filters with autoExposure.")]
        [SerializeField] AutoExposure exposure;

        [Tooltip("Person detector, switched on for filters that ask for it.")]
        [SerializeField] PersonDetector detector;

        /// <summary>Raised after every switch; null means the raw view.</summary>
        public event Action<FilterDefinition> FilterChanged;

        FilterSelection selection;
        EnvironmentDepthManager depthManager;
        GameObject overlay;
        FilterDefinition current;
        float appliedGain = 1f, nextMapUpdate;
        int tuningVersion;
        int lastWantedFilter = -1;

        void OnEnable() => OVRManager.BoundaryVisibilityChanged += OnBoundaryChanged;
        void OnDisable() => OVRManager.BoundaryVisibilityChanged -= OnBoundaryChanged;
        static void OnBoundaryChanged(OVRPlugin.BoundaryVisibility v) => Debug.Log("[Floret] boundary visibility: " + v);

        bool boundaryLogged, boundaryState;
        float nextBoundaryLog = 3f;

        void Start()
        {
            selection = new FilterSelection(filters != null ? filters.Length : 0);
            depthManager = FindAnyObjectByType<EnvironmentDepthManager>(FindObjectsInactive.Include);
            Apply();
        }

        // The environment depth runs only while the filter on needs it (Matrix, Minecraft). Applied every frame: an overlay that
        // is being replaced is destroyed at the end of the frame, after the new overlay was created, and used to switch depth
        // off again right after a switch (Minecraft then drew a flat far wall without 3D).
        void UpdateDepth()
        {
            if (depthManager == null || selection == null) return;
            var wanted = DepthPolicy.Wanted(current != null && current.needsDepth, selection.Raw);
            if (depthManager.enabled != wanted) depthManager.enabled = wanted;
        }

        void Update()
        {
            LogBoundary();
            if (selection == null) return;

            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch)) { selection.Next(); Apply(); }
            if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch)) { selection.ToggleRaw(); Apply(); }
            UpdateDepth();

            if (tuningVersion != LiveTuning.Version)
            {
                tuningVersion = LiveTuning.Version;
                // Dev aid: tune.json {"filter": n} jumps to the nth filter without the controller.
                var want = Mathf.RoundToInt(LiveTuning.Get("filter", -1f));
                if (want >= 0 && want != lastWantedFilter && filters != null && filters.Length > 0)
                {
                    lastWantedFilter = want;
                    selection = new FilterSelection(filters.Length, want);
                    Apply();
                }
                if (current != null && current.useRamp && passthroughLayer != null) ApplyRampMap(current);
                // Dev aid: tune.json "edge" (1/0) and "edgeR" "edgeG" "edgeB" "edgeA" try the passthrough ink on the headset.
                if (current != null && current.edgeRendering && passthroughLayer != null)
                {
                    passthroughLayer.edgeRenderingEnabled = LiveTuning.Get("edge", 1f) > 0.5f;
                    var c = current.edgeColor;
                    passthroughLayer.edgeColor = new Color(LiveTuning.Get("edgeR", c.r), LiveTuning.Get("edgeG", c.g),
                        LiveTuning.Get("edgeB", c.b), LiveTuning.Get("edgeA", c.a));
                }
                if (detector != null) detector.Active = PeopleWanted(current);
            }

            // Auto exposure: rebuild the colour map (a few times a second at most) when the gain has moved noticeably.
            if (current != null && current.autoExposure && current.useRamp && exposure != null && Time.unscaledTime >= nextMapUpdate
                && Mathf.Abs(exposure.Gain - appliedGain) > 0.03f * appliedGain)
            {
                nextMapUpdate = Time.unscaledTime + 0.25f;
                ApplyRampMap(current);
            }
        }

        // The Guardian boundary swaps the filtered view for unfiltered passthrough when it is shown; log whether the
        // system accepted the request to suppress it (and any change), so a "filter disappears" report can be checked.
        void LogBoundary()
        {
            if (OVRManager.instance == null || Time.unscaledTime < nextBoundaryLog) return;
            var now = OVRManager.instance.isBoundaryVisibilitySuppressed;
            if (!boundaryLogged || now != boundaryState)
            {
                boundaryLogged = true;
                boundaryState = now;
                Debug.Log("[Floret] boundary suppressed by the system: " + now + " (requested " + OVRManager.instance.shouldBoundaryVisibilityBeSuppressed + ")");
            }
            nextBoundaryLog = Time.unscaledTime + 1f;
        }

        public string DetectorStatus => detector != null ? detector.Status : "-";

        public string CurrentName =>
            selection == null || selection.Raw || selection.Count == 0 ? "Raw view" : filters[selection.Index].displayName;

        // 256-entry colour map for the system passthrough: grey level in, red ramp out (same tone curve as the feed shader).
        static Color[] BuildRampMap(RampKind kind, float contrast, float brightness, float lift, float gain)
        {
            var map = new Color[256];
            for (var i = 0; i < map.Length; i++)
            {
                var tone = RedRamp.Tone(i / 255f, contrast, brightness, lift, gain);
                float r, g, b;
                if (kind == RampKind.Green) GreenRamp.Evaluate(tone, out r, out g, out b);
                else if (kind == RampKind.Cuphead) CupheadRamp.Evaluate(tone, out r, out g, out b);
                else RedRamp.Evaluate(tone, out r, out g, out b);
                map[i] = new Color(r, g, b, 1f);
            }
            return map;
        }

        // People detection: what the filter asks for, or tune.json "people": 1 while experimenting.
        static bool PeopleWanted(FilterDefinition filter) =>
            filter != null && (filter.detectPeople || LiveTuning.Get("people", 0f) > 0.5f);

        // Cuphead: a 3D colour LUT (not the grey ramp), so the system passthrough keeps real hue while posterised into
        // the same five flat tones the overlay uses. Rebuilt with the auto exposure gain, like the ramp map.
        const int LutSize = 32;
        OVRPassthroughColorLut cupheadLut;
        Color[] lutColors;

        void OnDestroy() { cupheadLut?.Dispose(); }

        void ApplyCupheadLut(FilterDefinition filter)
        {
            // Fixed gain unless the filter asks for auto exposure: a gain that follows the scene moves every band edge over the whole view.
            appliedGain = filter.autoExposure && exposure != null ? exposure.Gain : LiveTuning.Get("fixedGain", filter.fixedGain);
            if (lutColors == null) lutColors = new Color[LutSize * LutSize * LutSize];
            CupheadLut.Fill(lutColors, LutSize, appliedGain,
                LiveTuning.Get("rampLift", filter.rampLift), LiveTuning.Get("lutHue", CupheadHue));
            if (cupheadLut == null || !cupheadLut.IsValid)
                cupheadLut = new OVRPassthroughColorLut(lutColors, OVRPassthroughColorLut.ColorChannels.Rgb);
            else
                cupheadLut.UpdateFrom(lutColors);
            passthroughLayer.SetColorLut(cupheadLut, 1f);
        }

        /// <summary>How much of the real hue the Cuphead look keeps (the overlay shader's _Sat must match).</summary>
        public const float CupheadHue = 0.9f;

        void ApplyRampMap(FilterDefinition filter)
        {
            if (filter.rampKind == RampKind.Cuphead) { ApplyCupheadLut(filter); return; }
            appliedGain = filter.autoExposure && exposure != null ? exposure.Gain : 1f;
            // LiveTuning (tune.json) can override the tone while tuning on device.
            passthroughLayer.SetColorMap(BuildRampMap(filter.rampKind,
                LiveTuning.Get("rampContrast", filter.rampContrast),
                LiveTuning.Get("rampBrightness", filter.rampBrightness),
                LiveTuning.Get("rampLift", filter.rampLift), appliedGain));
        }

        void Apply()
        {
            var useFilter = !selection.Raw && selection.Count > 0;
            var filter = useFilter ? filters[selection.Index] : null;
            current = filter;
            appliedGain = 1f;
            if (display != null) display.SetFeedHidden(filter != null && filter.systemPassthroughOnly);
            if (exposure != null)
            {
                exposure.Active = filter != null && filter.autoExposure;
                if (filter != null) { exposure.Target = filter.exposureTarget; exposure.LogAverage = filter.exposureLogAverage; }
            }

            var material = filter != null && filter.feedMaterial != null ? filter.feedMaterial : rawMaterial;
            if (display != null && material != null) display.SetFeedMaterial(material);

            // Periphery: the system passthrough outside the camera feed gets the same look (or none for raw view).
            if (passthroughLayer != null)
            {
                if (filter != null && filter.stylePeriphery && filter.useRamp)
                    ApplyRampMap(filter);
                else if (filter != null && filter.stylePeriphery)
                    passthroughLayer.SetBrightnessContrastSaturation(
                        filter.peripheryBrightness, filter.peripheryContrast, filter.peripherySaturation);
                else
                    passthroughLayer.DisableColorMap();

                // Edges drawn by the system over the whole passthrough view (Cuphead ink); off for every other filter.
                var edges = filter != null && filter.edgeRendering;
                passthroughLayer.edgeRenderingEnabled = edges;
                if (edges) passthroughLayer.edgeColor = filter.edgeColor;
            }

            if (detector != null)
            {
                detector.Active = PeopleWanted(filter);
                detector.ShowBoxes = filter == null || filter.showTargetBoxes;
            }

            if (overlay != null) Destroy(overlay);
            overlay = null;
            if (filter != null && filter.overlayPrefab != null && overlayParent != null)
                overlay = Instantiate(filter.overlayPrefab, overlayParent, false);

            if (toast != null) toast.Show(CurrentName);
            Debug.Log("[Floret] filter: " + CurrentName);
            FilterChanged?.Invoke(filter);
        }
    }
}
