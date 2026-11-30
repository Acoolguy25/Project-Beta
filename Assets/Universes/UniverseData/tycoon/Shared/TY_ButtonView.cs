using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>How a buy pad looks to the local player.</summary>
    public enum TY_ButtonLook : byte {
        /// <summary>Yours and you can afford it.</summary>
        Affordable,
        /// <summary>Yours but you need more cash.</summary>
        Expensive,
        /// <summary>Yours but another item must be built first.</summary>
        Locked,
        /// <summary>Someone else's plot.</summary>
        Foreign,
    }

    /// <summary>
    /// A lane's buy pad: the pad itself plus a floating sign. From a distance (and on other players'
    /// plots) the sign is a small price tag; when its owner walks up to it, it opens into the full sign
    /// with the next item's picture, name, effect, price and a savings bar. One per lane per plot; the
    /// client points it at the lane's next item.
    /// </summary>
    public sealed class TY_ButtonView : MonoBehaviour {
        [Header("Sign")]
        [Tooltip("The full sign (picture, name, effect, price, savings bar): shown while the owner is near the pad.")]
        public GameObject fullSign;
        [Tooltip("The small price tag shown from further away and on other players' plots.")]
        public GameObject compactSign;
        public TMP_Text compactPrice;
        public TMP_Text title;
        public TMP_Text effect;
        public TMP_Text price;
        public SpriteRenderer picture;
        [Tooltip("Largest side (sign units) of the item's picture: pictures are scaled to fit, so a wide or tall render never covers the text.")]
        [Min(0.1f)] public float pictureBox = 1.2f;
        public Color affordablePrice = new(0.45f, 1f, 0.55f);
        public Color expensivePrice = new(1f, 0.55f, 0.5f);
        public Color mutedPrice = new(0.8f, 0.82f, 0.86f);
        [Tooltip("The price tag's price while the owner is still saving up for the item.")]
        public Color savingTagPrice = new(0.95f, 0.96f, 0.98f);
        [Tooltip("Picture tint while the item is locked or on someone else's plot.")]
        public Color mutedPicture = new(0.55f, 0.55f, 0.6f);
        [Tooltip("Lock badge over the picture while the item is locked (another item must be built first).")]
        public SpriteRenderer lockBadge;
        [Tooltip("Picture tint under the lock badge: faded, so the badge reads first.")]
        public Color lockedPicture = new(0.7f, 0.72f, 0.78f, 0.6f);

        [Header("Savings bar")]
        [Tooltip("Shown while the item is yours but still too expensive.")]
        public GameObject saveBar;
        [Tooltip("Scaled along X from 0 to 1 by cash / price; its origin sits on the bar's left end.")]
        public Transform saveFill;

        [Header("Pad")]
        public Renderer pad;
        public Material affordable, expensive, locked, foreign;
        [Tooltip("Scaled in and out while the pad is affordable, to draw the eye.")]
        public Transform pulse;
        [Tooltip("How much the pad grows at the top of a pulse (0.06 = 6%).")]
        [Min(0f)] public float pulseAmount = 0.06f;
        [Tooltip("Pulse speed in radians per second.")]
        [Min(0f)] public float pulseSpeed = 6f;

        TY_ButtonLook look;
        bool near, nearSet, tagCovered;

        /// <summary>The look of the last <see cref="Show"/>.</summary>
        public TY_ButtonLook Look => look;

        /// <param name="itemPrice">What the item costs its owner (<see cref="TY_Catalog.Price"/>: the rebirth gets dearer).</param>
        /// <param name="effectText">The item's effect line (<see cref="TY_Catalog.Effect"/>).</param>
        /// <param name="saved">Cash / price, 0..1: how far the owner has saved towards this item.</param>
        public void Show(in TY_Item item, long itemPrice, string effectText, Sprite itemPicture, TY_ButtonLook state, string lockedNote, float saved) {
            look = state;
            title.text = item.name;
            effect.text = state == TY_ButtonLook.Locked && !string.IsNullOrEmpty(lockedNote) ? lockedNote : effectText;
            price.text = itemPrice > 0 ? $"${TY_Catalog.Money(itemPrice)}" : "FREE";
            price.color = state switch {
                TY_ButtonLook.Affordable => affordablePrice,
                TY_ButtonLook.Expensive => expensivePrice,
                _ => mutedPrice,
            };
            if (compactPrice != null) {
                // The tag is read from afar: short money, and plain white while saving up (red on black blurs at that size).
                compactPrice.text = itemPrice > 0 ? $"${TY_Catalog.Money(itemPrice)}" : "FREE";
                compactPrice.color = state switch {
                    TY_ButtonLook.Affordable => affordablePrice,
                    TY_ButtonLook.Expensive => savingTagPrice,
                    _ => mutedPrice,
                };
            }
            if (!nearSet) SetNear(false);
            if (picture != null) {
                picture.sprite = itemPicture;
                if (itemPicture != null) {
                    Vector2 size = itemPicture.bounds.size;
                    picture.transform.localScale = Vector3.one * (pictureBox / Mathf.Max(0.01f, Mathf.Max(size.x, size.y)));
                }
                picture.color = state switch {
                TY_ButtonLook.Locked when lockBadge != null => lockedPicture,
                TY_ButtonLook.Locked or TY_ButtonLook.Foreign => mutedPicture,
                _ => Color.white,
            };
            }
            if (lockBadge != null) lockBadge.enabled = state == TY_ButtonLook.Locked;
            pad.sharedMaterial = state switch {
                TY_ButtonLook.Affordable => affordable,
                TY_ButtonLook.Expensive => expensive,
                TY_ButtonLook.Locked => locked,
                _ => foreign,
            };
            bool saving = state == TY_ButtonLook.Expensive;
            if (saveBar != null && saveBar.activeSelf != saving) saveBar.SetActive(saving);
            if (saving && saveFill != null) saveFill.localScale = new Vector3(Mathf.Clamp01(saved), 1f, 1f);
        }

        /// <summary>Opens the full sign (the owner is standing near the pad) or folds it back to the price tag.</summary>
        public void SetNear(bool value) {
            if (nearSet && near == value) return;
            near = value;
            nearSet = true;
            if (fullSign != null) fullSign.SetActive(value);
            RefreshTag();
        }

        /// <summary>
        /// Folds the price tag away while another pad's open sign sits over it on screen, so the two never
        /// overlap; the tag comes back as soon as that sign closes or moves off it.
        /// </summary>
        public void SetTagCovered(bool value) {
            if (tagCovered == value) return;
            tagCovered = value;
            RefreshTag();
        }

        void RefreshTag() {
            if (compactSign != null) compactSign.SetActive(!near && !tagCovered);
        }

        void Update() {
            if (pulse == null) return;
            float s = look == TY_ButtonLook.Affordable ? 1f + pulseAmount * Mathf.Sin(Time.time * pulseSpeed) : 1f;
            pulse.localScale = new Vector3(s, 1f, s);
        }
    }
}
