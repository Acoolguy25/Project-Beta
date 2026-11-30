using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Keeps the kill feed straight under the flag toasts' last line, so the right-hand feeds read as one
    /// column with even spacing (round-4 review: the two fixed anchors left a 60 to 95 px hole between them
    /// whenever the flag feed was not full). With no flag toasts up, the kill feed rises to the flag feed's top.
    /// </summary>
    public sealed class CTF_FeedStack : MonoBehaviour {
        [Tooltip("The upper feed; its active rows decide where the lower one starts.")]
        public RectTransform upper;
        public RectTransform lower;
        [Tooltip("Gap between the upper feed's last row and the lower feed, in canvas units (the feeds' own row spacing).")]
        [Min(0f)] public float gap = 6f;

        readonly Vector3[] corners = new Vector3[4];
        Vector2 home;
        bool hasHome;

        void LateUpdate() {
            if (upper == null || lower == null || lower.parent == null) return;
            if (!hasHome) {
                home = lower.anchoredPosition;
                hasHome = true;
            }
            var parent = (RectTransform)lower.parent;
            upper.GetWorldCorners(corners);
            float bottom = parent.InverseTransformPoint(corners[1]).y; // the upper feed's top until a row is found
            bool any = false;
            for (int i = 0; i < upper.childCount; i++) {
                var row = upper.GetChild(i) as RectTransform;
                if (row == null || !row.gameObject.activeInHierarchy) continue;
                row.GetWorldCorners(corners);
                float rowBottom = parent.InverseTransformPoint(corners[0]).y;
                bottom = any ? Mathf.Min(bottom, rowBottom) : rowBottom;
                any = true;
            }
            float top = any ? bottom - gap : bottom;
            float anchorY = Mathf.Lerp(parent.rect.yMin, parent.rect.yMax, lower.anchorMin.y);
            var target = new Vector2(home.x, top - anchorY - (1f - lower.pivot.y) * lower.rect.height);
            if ((lower.anchoredPosition - target).sqrMagnitude > 0.25f) lower.anchoredPosition = target;
        }
    }
}
