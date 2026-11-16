using UnityEngine;

namespace Floret
{
    /// <summary>One selectable filter: how to draw the camera feed, the matching look for the periphery, and an optional overlay.</summary>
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

        [Tooltip("Draw red target boxes on people while this filter is active (on-device detection).")]
        public bool detectPeople;

        [Tooltip("Optional overlay (e.g. HUD) shown while this filter is active. Created under the centre eye.")]
        public GameObject overlayPrefab;
    }
}
