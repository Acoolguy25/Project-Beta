using RyanAssets.Retention.Client;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// At the result, the shared XP summary card's top lines up with the result banner's, so the two read as one
    /// row instead of the summary floating at the shared kit's default height (round-4 review).
    /// </summary>
    public sealed class CTF_ResultRow : MonoBehaviour {
        [Tooltip("The result banner whose top the summary card lines up with.")]
        public RectTransform banner;

        RetentionHud retention;

        void LateUpdate() {
            if (banner == null || !banner.gameObject.activeInHierarchy) return;
            if (retention == null) retention = GetComponentInChildren<RetentionHud>(true);
            if (retention == null || !retention.SummaryVisible) return;
            RectTransform card = retention.SummaryCardRect;
            if (card == null || card.parent == null) return;
            // Unscaled tops (a pop-in tween scales the cards), in the card's parent space.
            var parent = (RectTransform)card.parent;
            float bannerTop = parent.InverseTransformPoint(banner.TransformPoint(new Vector3(0f, banner.rect.yMax / Mathf.Max(1e-3f, banner.localScale.y)))).y;
            float cardTop = card.localPosition.y + (1f - card.pivot.y) * card.rect.height;
            float shift = bannerTop - cardTop;
            if (Mathf.Abs(shift) > 0.5f) card.localPosition += new Vector3(0f, shift, 0f);
        }
    }
}
