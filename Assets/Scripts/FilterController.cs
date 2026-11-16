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

        [Tooltip("Person detector, switched on for filters that ask for it.")]
        [SerializeField] PersonDetector detector;

        FilterSelection selection;
        GameObject overlay;

        void Start()
        {
            selection = new FilterSelection(filters != null ? filters.Length : 0);
            Apply();
        }

        void Update()
        {
            if (selection == null) return;

            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch)) { selection.Next(); Apply(); }
            if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch)) { selection.ToggleRaw(); Apply(); }
        }

        public string DetectorStatus => detector != null ? detector.Status : "-";

        public string CurrentName =>
            selection == null || selection.Raw || selection.Count == 0 ? "Raw view" : filters[selection.Index].displayName;

        void Apply()
        {
            var useFilter = !selection.Raw && selection.Count > 0;
            var filter = useFilter ? filters[selection.Index] : null;

            var material = filter != null && filter.feedMaterial != null ? filter.feedMaterial : rawMaterial;
            if (display != null && material != null) display.SetFeedMaterial(material);

            // Periphery: the system passthrough outside the camera feed gets the same look (or none for raw view).
            if (passthroughLayer != null)
            {
                if (filter != null && filter.stylePeriphery)
                    passthroughLayer.SetBrightnessContrastSaturation(
                        filter.peripheryBrightness, filter.peripheryContrast, filter.peripherySaturation);
                else
                    passthroughLayer.DisableColorMap();
            }

            if (detector != null) detector.Active = filter != null && filter.detectPeople;

            if (overlay != null) Destroy(overlay);
            overlay = null;
            if (filter != null && filter.overlayPrefab != null && overlayParent != null)
                overlay = Instantiate(filter.overlayPrefab, overlayParent, false);

            if (toast != null) toast.Show(CurrentName);
            Debug.Log("[Floret] filter: " + CurrentName);
        }
    }
}
