using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RyanAssets.UI.Hover;

namespace RyanAssets.Shop.Client {
    /// <summary>
    /// One item of the shop grid: a swatch with the item's icon, its name, its rank, a buy button
    /// (price, lock or sold out) and an equip button. Copied from an authored template by
    /// <see cref="ShopPanel"/>, which fills it from the catalog and the player's inventory.
    /// </summary>
    public sealed class ShopItemCard : MonoBehaviour {
        [Header("Parts")]
        public Image swatch;
        public Image glyph;
        public TMP_Text title;
        public TMP_Text rankLabel;
        public Button buyButton;
        public Image buyBackground;
        public Image buyIcon;
        public TMP_Text buyLabel;
        public Button equipButton;
        public Image equipBackground;
        public Image equipIcon;
        public TMP_Text equipLabel;
        public HoverItem hover;
        [Tooltip("The item's one-line description under its name (hidden when the item has none).")]
        public TMP_Text descriptionLabel;

        [Header("Look")]
        public Color affordableColor = new(0.96f, 0.72f, 0.18f);
        public Color brokeColor = new(0.28f, 0.3f, 0.36f);
        public Color equipColor = new(0.25f, 0.5f, 0.95f);
        public Color wornColor = new(0.2f, 0.65f, 0.4f);
        public Color mutedText = new(0.72f, 0.74f, 0.8f);
        [Tooltip("Side of a picture icon (ShopItem.IconIsPicture), as a share of the swatch.")]
        [Range(0.3f, 1f)] public float pictureShare = 0.9f;
        [Tooltip("The equip button's text on the item being worn.")]
        public string equippedText = "Equipped";

        Vector2 glyphSize;

        public string ItemId { get; private set; }
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Fills the card; the callbacks run when a button is pressed.</summary>
        public void Bind(ShopItem item, ShopIcons icons, int rank, bool equipped, ulong gold, int level, Sprite goldIcon, Sprite lockIcon, Sprite checkIcon,
            Action<ShopItem> buy, Action<ShopItem> equip) {
            ItemId = item.id;
            title.text = item.title;
            swatch.color = item.Tint;
            glyph.sprite = icons.Get(item.icon);
            glyph.enabled = glyph.sprite != null && !string.IsNullOrEmpty(item.icon);
            if (glyphSize == Vector2.zero) glyphSize = glyph.rectTransform.sizeDelta;
            if (item.IconIsPicture) {
                // The swatch's authored size: a card copied this frame has not been laid out yet.
                float width = swatch.TryGetComponent(out LayoutElement size) && size.preferredWidth > 0f ? size.preferredWidth : swatch.rectTransform.rect.width;
                float side = width * pictureShare;
                glyph.rectTransform.sizeDelta = side > 0f ? new Vector2(side, side) : glyphSize;
                glyph.color = Color.white;
            } else {
                glyph.rectTransform.sizeDelta = glyphSize;
                glyph.color = Luminance(item.Tint) > 0.55f ? new Color(0.1f, 0.1f, 0.14f) : Color.white;
            }
            int price = item.NextPrice(rank);
            // An owned item that can still rank up shows both its buy and equip buttons; the card has room for only one
            // more row, so its description moves into the hover tooltip instead of pushing the buttons out of the card.
            bool equippable = rank > 0 && !item.AlwaysActive;
            bool twoButtons = price >= 0 && equippable;
            bool printDescription = descriptionLabel != null && !twoButtons && !string.IsNullOrEmpty(item.description);
            if (descriptionLabel != null) {
                descriptionLabel.text = item.description ?? string.Empty;
                descriptionLabel.gameObject.SetActive(printDescription);
            }
            // A card that prints its description needs no tooltip repeating it.
            if (hover != null) hover.SetText(printDescription ? null : item.description);

            // The rank line always takes its row (empty for a one-off item), so every card's buttons line up.
            rankLabel.text = !item.Ranked ? "" : rank > 0 ? $"Rank {rank} of {item.MaxRank}" : $"{item.MaxRank} ranks";

            bool locked = level < item.MinLevel;
            buyButton.gameObject.SetActive(price >= 0);
            buyButton.interactable = !locked && gold >= (ulong)Mathf.Max(0, price);
            buyBackground.color = buyButton.interactable ? affordableColor : brokeColor;
            buyIcon.sprite = locked ? lockIcon : goldIcon;
            // An owned item's next purchase is a rank-up, not a second copy: the button says so.
            buyLabel.text = locked ? $"Lv {item.MinLevel}" : rank > 0 ? $"Upgrade  {price}" : price.ToString();
            buyLabel.color = buyButton.interactable || locked ? new Color(0.14f, 0.1f, 0.02f) : mutedText;
            if (locked) buyLabel.color = mutedText;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => buy(item));

            equipButton.gameObject.SetActive(equippable);
            equipButton.interactable = !equipped;
            equipBackground.color = equipped ? wornColor : equipColor;
            equipIcon.sprite = equipped ? checkIcon : null;
            equipIcon.enabled = equipped;
            equipLabel.text = equipped ? equippedText : "Equip";
            equipButton.onClick.RemoveAllListeners();
            equipButton.onClick.AddListener(() => equip(item));
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
