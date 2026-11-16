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

        public void Show(string message)
        {
            if (text == null) return;
            text.text = message;
            hideAt = Time.unscaledTime + seconds;
        }

        void Update()
        {
            if (text != null && text.text.Length > 0 && Time.unscaledTime >= hideAt) text.text = "";
        }
    }
}
