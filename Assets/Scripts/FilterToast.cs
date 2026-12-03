using UnityEngine;

namespace Floret
{
    /// <summary>Shows a short message (the filter name) head-locked, then hides it.</summary>
    public class FilterToast : MonoBehaviour
    {
        [SerializeField] TextMesh text;
        [SerializeField] float seconds = 1.5f;

        float hideAt;

        void Awake()
        {
            if (text != null) text.text = "";
        }

        /// <summary>Shows the message for `duration` seconds (default: the toast's own time).</summary>
        public void Show(string message, float duration = -1f)
        {
            if (text == null) return;
            text.text = message;
            hideAt = Time.unscaledTime + (duration > 0f ? duration : seconds);
        }

        void Update()
        {
            if (text != null && text.text.Length > 0 && Time.unscaledTime >= hideAt) text.text = "";
        }
    }
}
