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
        [Tooltip("Smallest misalignment (canvas units) worth a move; below it the card is left alone.")]
        [Min(0f)] public float tolerance = 0.5f;

        /// <summary>Guards the unscale against a banner tweened to zero.</summary>
        const float MinScale = 1e-3f;

        RetentionHud retention;
        bool searched;

        void LateUpdate() {
            if (banner == null || !banner.gameObject.activeInHierarchy) {
                // A new result may bring the summary in later: look once more next time.
                if (retention == null) searched = false;
                return;
            }
            // The summary only exists at a result, so the lookup runs once per result, not every frame of play.
            if (retention == null && !searched) {
                retention = GetComponentInChildren<RetentionHud>(true);
                searched = true;
            }
            if (retention == null || !retention.SummaryVisible) return;
            RectTransform card = retention.SummaryCardRect;
            if (card == null || card.parent == null) return;
            // Unscaled tops (a pop-in tween scales the cards), in the card's parent space.
            var parent = (RectTransform)card.parent;
            float bannerScale = Mathf.Max(MinScale, banner.localScale.y);
            float bannerTop = parent.InverseTransformPoint(banner.TransformPoint(new Vector3(0f, banner.rect.yMax / bannerScale))).y;
            float cardTop = card.localPosition.y + (1f - card.pivot.y) * card.rect.height;
            float shift = bannerTop - cardTop;
            if (Mathf.Abs(shift) > tolerance) card.localPosition += new Vector3(0f, shift, 0f);
        }
    }
}
