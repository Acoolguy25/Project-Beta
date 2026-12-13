using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RyanAssets.UI;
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
        [Tooltip("Text on the Equip button.")]
        public Color equipTextColor = Color.white;
        public Color wornColor = new(0.2f, 0.65f, 0.4f);
        public Color mutedText = new(0.49f, 0.53f, 0.59f);
        [Tooltip("The word beside the tick on an equipped item's button (empty: the tick alone).")]
        public string wornLabel = string.Empty;
        [Tooltip("Label and icon colour on the gold buy button.")]
        public Color onGoldText = new(0.14f, 0.1f, 0.02f);
        [Tooltip("Side of a picture icon (ShopItem.IconIsPicture), as a share of the swatch.")]
        [Range(0.3f, 1f)] public float pictureShare = 0.9f;
        [Tooltip("How much bigger (canvas units) a picture card's swatch grows when the card prints no description (the room the description would take).")]
        [Min(0f)] public float roomyPictureGrowth = 44f;

        Vector2 glyphSize;
        float swatchSize;

        public string ItemId { get; private set; }

        // The button labels are coloured by code (no UIThemeColor), so they follow the theme's font here.
        ThemedFont buyFont, equipFont;

        /// <summary>The Equip button's fill and text, for a game's own accent.</summary>
        public void SetEquipColours(Color fill, Color text) {
            equipColor = fill;
            equipTextColor = text;
        }
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Icon on an owned item's rank-up button, when the panel's <see cref="ShopIcons"/> has it.</summary>
        public const string UpgradeIcon = "keyboard_arrow_up";

        /// <summary>Fills the card; the callbacks run when a button is pressed.</summary>
        public void Bind(ShopItem item, ShopIcons icons, int rank, bool equipped, ulong gold, int level, Sprite goldIcon, Sprite lockIcon, Sprite checkIcon,
            Action<ShopItem> buy, Action<ShopItem> equip) {
            ItemId = item.id;
            (buyFont ??= new ThemedFont(buyLabel)).Apply();
            (equipFont ??= new ThemedFont(equipLabel)).Apply();
            title.text = item.title;
            swatch.color = item.Tint;
            glyph.sprite = icons.Get(item.icon);
            glyph.enabled = glyph.sprite != null && !string.IsNullOrEmpty(item.icon);
            int price = item.NextPrice(rank);
            // An owned item that can still rank up shows both its buy and equip buttons. They share the one action row
            // at the card's foot, so a glyph card keeps its description above them: hiding it there left a blank gap where
            // the owner most wants to read what the next rank buys. A picture card gives that room to its picture instead.
            bool equippable = rank > 0 && !item.AlwaysActive;
            bool twoButtons = price >= 0 && equippable;
            bool printDescription = descriptionLabel != null && !string.IsNullOrEmpty(item.description)
                && !(twoButtons && item.IconIsPicture);
            if (descriptionLabel != null) {
                descriptionLabel.text = item.description ?? string.Empty;
                descriptionLabel.gameObject.SetActive(printDescription);
            }
            SizeSwatch(item, printDescription);
            // A card that prints its description needs no tooltip repeating it.
            if (hover != null) hover.SetText(printDescription ? null : item.description);

            (rankBadge != null ? rankBadge : rankLabel.gameObject).SetActive(item.Ranked && rank > 0);
            if (item.Ranked) rankLabel.text = $"{rank}/{item.MaxRank}";

            bool locked = item.IsLockedFor(rank, level);
            bool affordable = gold >= (ulong)Mathf.Max(0, price);
            buyButton.gameObject.SetActive(price >= 0);
            // Three looks: buyable (gold), level-locked (lock + level) and short of gold (the coin and price, muted),
            // so a price the player cannot pay never looks like one they can, and every price says it is in coins.
            buyButton.interactable = !locked && affordable;
            // A game's scoped theme (UITheme.SetScoped) also repaints the buttons it cannot buy: a dark well and muted text.
            bool scoped = UITheme.Active != UITheme.Shared;
            Color muted = scoped ? UITheme.Active.textMuted : mutedText;
            buyBackground.color = buyButton.interactable ? affordableColor : scoped ? UITheme.Active.surfaceRaised : brokeColor;
            // An owned item's next purchase is a rank-up, not a second copy: the button says so (with its price,
            // affordable or not, so an owned skill never looks like one still to buy). Beside the Equip button there is
            // no room for the word, so an upgrade arrow says it there when the panel's icon table has one.
            bool upgradeArrow = twoButtons && !locked && icons.Has(UpgradeIcon);
            buyIcon.sprite = locked ? lockIcon : upgradeArrow ? icons.Get(UpgradeIcon) : goldIcon;
            buyIcon.color = buyButton.interactable ? onGoldText : muted;
            buyLabel.text = locked ? (item.IsEarned && rank <= 0 ? item.EarnedBy : $"Lv {item.MinLevel}")
                : upgradeArrow ? price.ToString("N0")
                : rank > 0 && !twoButtons ? $"Upgrade · {price:N0}"
                : price.ToString("N0");
            buyLabel.color = buyButton.interactable ? onGoldText : muted;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => buy(item));

            equipButton.gameObject.SetActive(equippable);
            equipButton.interactable = !equipped;
            equipBackground.color = equipped ? wornColor : equipColor;
            equipIcon.sprite = equipped ? checkIcon : null;
            equipIcon.enabled = equipped;
            equipIcon.color = Color.white;
            // Half a card wide, the worn button is the tick alone.
            equipLabel.text = equipped ? (twoButtons ? string.Empty : wornLabel) : "Equip";
            equipLabel.color = equipped ? Color.white : equipTextColor;
            equipButton.onClick.RemoveAllListeners();
            equipButton.onClick.AddListener(() => equip(item));
        }

        /// <summary>
        /// Sizes the swatch and its picture or glyph. A picture card that prints no description gives the freed room to its
        /// picture (<see cref="roomyPictureGrowth"/>): with only a name under it, a small picture left half the card empty.
        /// </summary>
        void SizeSwatch(ShopItem item, bool printDescription) {
            if (glyphSize == Vector2.zero) glyphSize = glyph.rectTransform.sizeDelta;
            swatch.TryGetComponent(out LayoutElement layout);
            if (swatchSize == 0f) swatchSize = layout != null && layout.preferredWidth > 0f ? layout.preferredWidth : swatch.rectTransform.rect.width;
            float side = swatchSize + (item.IconIsPicture && !printDescription ? roomyPictureGrowth : 0f);
            // The kit pins a fixed size as min, preferred and max alike: all three move together.
            if (layout != null)
                layout.minWidth = layout.preferredWidth = layout.maxWidth = layout.minHeight = layout.preferredHeight = layout.maxHeight = side;
            // The layout has not run for a card copied this frame: size the rect too, so it never shows a frame at the old size.
            swatch.rectTransform.sizeDelta = new Vector2(side, side);
            if (item.IconIsPicture) {
                float picture = side * pictureShare;
                glyph.rectTransform.sizeDelta = picture > 0f ? new Vector2(picture, picture) : glyphSize;
                glyph.color = Color.white;
            } else {
                glyph.rectTransform.sizeDelta = glyphSize;
                glyph.color = item.GlyphTint ?? (Luminance(item.Tint) > 0.55f ? new Color(0.1f, 0.1f, 0.14f) : Color.white);
            }
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
