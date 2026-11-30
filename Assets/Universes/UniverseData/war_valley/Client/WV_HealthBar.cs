using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// One small overhead health bar, with a name line that only appears when the commander hovers
    /// or selects what it belongs to. Authored as a template inside the HUD prefab and pooled by
    /// <see cref="WV_HealthBarLayer"/>, which positions it over its soldier every frame.
    /// </summary>
    public sealed class WV_HealthBar : MonoBehaviour {
        [Tooltip("The filled image showing remaining health (Image.Type Filled, horizontal).")]
        [SerializeField] Image fill;
        [Tooltip("The name line above the bar. Hidden unless the soldier is hovered or selected.")]
        [SerializeField] TextMeshProUGUI nameLabel;

        [Tooltip("Rounded dark backing behind a plated name; sized to the name.")]
        [SerializeField] RectTransform plate;
        [Tooltip("Space either side of a plated name, and above and below it.")]
        [SerializeField] Vector2 platePadding = new(8f, 3f);

        /// <summary>An emphasised name (a boss's) is half again the normal size, so it reads at the commander's height.</summary>
        const int EmphasisedSizePercent = 150;
        bool shownPlated;
        bool shownEmphasised;
        [Tooltip("Fades the whole bar with distance.")]
        [SerializeField] CanvasGroup group;

        RectTransform rect;
        string shownName;
        // The authored height of an unplated name, read the first time a name is set.
        float bareNameY = float.NaN;

        public RectTransform Rect => rect != null ? rect : rect = (RectTransform)transform;

        /// <summary>Sets the fill to <paramref name="fraction"/> of the bar, in <paramref name="color"/>.</summary>
        public void SetHealth(float fraction, Color color) {
            if (fill == null)
                return;
            fill.fillAmount = Mathf.Clamp01(fraction);
            fill.color = color;
        }

        /// <summary>
        /// Shows <paramref name="displayName"/> over the bar, or hides the name when null. A plated name sits
        /// on a dark band; an emphasised one (a boss) is also drawn half as large again.
        /// </summary>
        public void SetName(string displayName, Color color, bool plated = false, bool emphasised = false) {
            if (nameLabel == null)
                return;
            bool show = !string.IsNullOrEmpty(displayName);
            if (nameLabel.gameObject.activeSelf != show)
                nameLabel.gameObject.SetActive(show);
            bool showPlate = show && plated && plate != null;
            if (plate != null && plate.gameObject.activeSelf != showPlate)
                plate.gameObject.SetActive(showPlate);
            if (!show)
                return;
            // Names change rarely; skipping the assignment avoids a mesh rebuild every frame.
            if (!ReferenceEquals(shownName, displayName) || shownPlated != plated || shownEmphasised != emphasised) {
                if (float.IsNaN(bareNameY))
                    bareNameY = nameLabel.rectTransform.anchoredPosition.y;
                shownName = displayName;
                shownPlated = plated;
                shownEmphasised = emphasised;
                nameLabel.text = emphasised ? $"<size={EmphasisedSizePercent}%>{displayName}</size>" : displayName;
                if (showPlate)
                    FitPlate();
                else
                    SeatName(bareNameY);
            }
            nameLabel.color = color;
        }

        /// <summary>Wraps the plate round the name, and seats the name in the plate's middle.</summary>
        void FitPlate() {
            Vector2 size = nameLabel.GetPreferredValues(nameLabel.text);
            plate.sizeDelta = new Vector2(size.x + platePadding.x * 2f, size.y + platePadding.y * 2f);
            SeatName(plate.anchoredPosition.y + platePadding.y);
        }

        void SeatName(float y) {
            RectTransform label = nameLabel.rectTransform;
            label.anchoredPosition = new Vector2(label.anchoredPosition.x, y);
        }

        /// <summary>Places the bar at a canvas position, scaled and faded for distance.</summary>
        public void Place(Vector2 canvasPosition, float scale, float alpha) {
            RectTransform target = Rect;
            target.anchoredPosition = canvasPosition;
            target.localScale = new Vector3(scale, scale, 1f);
            if (group != null)
                group.alpha = alpha;
        }

        public void SetVisible(bool visible) {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }
    }
}
