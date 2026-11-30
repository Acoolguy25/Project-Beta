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
        [Tooltip("Badge behind the rank, shown and hidden with it. Optional: without one the label alone is toggled.")]
        public GameObject rankBadge;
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
        public Color mutedText = new(0.49f, 0.53f, 0.59f);
        [Tooltip("The word beside the tick on an equipped item's button (empty: the tick alone).")]
        public string wornLabel = string.Empty;
        [Tooltip("Label and icon colour on the gold buy button.")]
        public Color onGoldText = new(0.14f, 0.1f, 0.02f);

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
            glyph.color = item.GlyphTint ?? (Luminance(item.Tint) > 0.55f ? new Color(0.1f, 0.1f, 0.14f) : Color.white);
            // A card that prints its description needs no tooltip repeating it.
            if (hover != null) hover.SetText(descriptionLabel != null ? null : item.description);
            if (descriptionLabel != null) {
                descriptionLabel.text = item.description ?? string.Empty;
                descriptionLabel.gameObject.SetActive(!string.IsNullOrEmpty(item.description));
            }

            (rankBadge != null ? rankBadge : rankLabel.gameObject).SetActive(item.Ranked && rank > 0);
            if (item.Ranked) rankLabel.text = $"{rank}/{item.MaxRank}";

            int price = item.NextPrice(rank);
            bool locked = level < item.MinLevel;
            bool affordable = gold >= (ulong)Mathf.Max(0, price);
            buyButton.gameObject.SetActive(price >= 0);
            // Three looks: buyable (gold), level-locked (lock + level) and short of gold (lock + what is missing),
            // so a price the player cannot pay never looks like one they can.
            buyButton.interactable = !locked && affordable;
            buyBackground.color = buyButton.interactable ? affordableColor : brokeColor;
            buyIcon.sprite = buyButton.interactable ? goldIcon : lockIcon;
            buyIcon.color = buyButton.interactable ? onGoldText : mutedText;
            buyLabel.text = locked ? $"Lv {item.MinLevel}"
                : affordable ? price.ToString("N0")
                : $"Need {(ulong)price - gold:N0}";
            buyLabel.color = buyButton.interactable ? onGoldText : mutedText;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => buy(item));

            equipButton.gameObject.SetActive(rank > 0);
            equipButton.interactable = !equipped;
            equipBackground.color = equipped ? wornColor : equipColor;
            equipIcon.sprite = equipped ? checkIcon : null;
            equipIcon.enabled = equipped;
            equipLabel.text = equipped ? wornLabel : "Equip";
            equipButton.onClick.RemoveAllListeners();
            equipButton.onClick.AddListener(() => equip(item));
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
