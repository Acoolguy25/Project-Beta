using UnityEngine;
using UnityEngine.UI;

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
        VerticalLayoutGroup upperLayout;
        bool searchedLayout;
        Vector2 home;
        bool hasHome;

        /// <summary>
        /// Height of the upper feed's active rows as its layout stacks them, from the top padding down to the
        /// last row (the bottom padding is not between it and the lower feed); 0 with none showing. Without a
        /// layout group the rows are taken as stacked with <see cref="gap"/> between them.
        /// </summary>
        float StackedHeight() {
            if (!searchedLayout) {
                upperLayout = upper.GetComponent<VerticalLayoutGroup>();
                searchedLayout = true;
            }
            float height = 0f;
            int count = 0;
            for (int i = 0; i < upper.childCount; i++) {
                var row = upper.GetChild(i) as RectTransform;
                if (row == null || !row.gameObject.activeInHierarchy) continue;
                height += row.rect.height;
                count++;
            }
            if (count == 0) return 0f;
            float spacing = upperLayout != null ? upperLayout.spacing : gap;
            float top = upperLayout != null ? upperLayout.padding.top : 0f;
            return top + height + spacing * (count - 1);
        }
        void LateUpdate() {
            if (upper == null || lower == null || lower.parent == null) return;
            if (!hasHome) {
                home = lower.anchoredPosition;
                hasHome = true;
            }
            var parent = (RectTransform)lower.parent;
            upper.GetWorldCorners(corners);
            float top = parent.InverseTransformPoint(corners[1]).y;
            // Measured from the layout's numbers, not the rows' drawn corners: a row popping in is scaled
            // down and a new row is not laid out until the canvas rebuilds, and both let the kill feed ride
            // up over the flag toasts' last line (try-3 review).
            float stacked = StackedHeight();
            if (stacked > 0f) top -= stacked + gap;
            float anchorY = Mathf.Lerp(parent.rect.yMin, parent.rect.yMax, lower.anchorMin.y);
            var target = new Vector2(home.x, top - anchorY - (1f - lower.pivot.y) * lower.rect.height);
            if ((lower.anchoredPosition - target).sqrMagnitude > 0.25f) lower.anchoredPosition = target;
        }
    }
}
