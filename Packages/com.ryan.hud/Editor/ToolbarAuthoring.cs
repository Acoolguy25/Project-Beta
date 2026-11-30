using System.Linq;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static RyanAssets.UI.Editor.UIKit;

namespace RyanAssets.Client.ClientUI.Editor {
    /// <summary>
    /// Restyles the tool bar's ammo card from the active <see cref="UITheme"/>: a glass card at the bottom
    /// right, in the same style as the game HUD cards, with a bullets icon, the count in bold and
    /// "/ size" after it, all on one baseline. Menu: Ryan/UI/Rebuild Ammo Card.
    /// <para>
    /// Rebuilt <b>in place</b>: the card and its five text parts keep their objects (ToolbarUI finds the
    /// parts by name and holds the card's fader), so the rest of ToolbarCanvas.prefab does not change.
    /// The card used to be a hand-made translucent black box with one thin grey numeral, which looked
    /// like a placeholder.
    /// </para>
    /// </summary>
    public static class ToolbarAuthoring {
        public const string PrefabPath = "Packages/com.ryan.hud/Runtime/Client/ClientUI/Toolbar/ToolbarCanvas.prefab";
        const string CardName = "WeaponAmmo";
        const string IconName = "Icon";
        const string AmmoIcon = "bullets";

        const float CardHeight = 60f;
        const float Radius = 16f;
        /// <summary>From the screen's bottom-right corner, matching the 16 px gutter of the other HUD edges.</summary>
        static readonly Vector2 Offset = new(-16f, 22f);
        const float CountSize = 34f, SizeSize = 20f, IconSize = 24f;
        /// <summary>
        /// Every text is the card's full height with its baseline on the card's middle once this top margin is
        /// taken off, which puts the count's capitals in the card's centre and the "/ 14" on the same baseline.
        /// </summary>
        const float BaselineMargin = 24f;

        [MenuItem("Ryan/UI/Rebuild Ammo Card")]
        public static void Build() {
            UIThemeAssets.Ensure();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try {
                Restyle(root.GetComponentsInChildren<Transform>(true).First(t => t.name == CardName));
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Ammo card rebuilt.");
        }

        static void Restyle(Transform card) {
            var rect = (RectTransform)card;
            // The old backing (and a ScrollRect that did nothing) go; a previous run's icon and layout too.
            foreach (var old in card.GetComponents<ScrollRect>()) Object.DestroyImmediate(old);
            foreach (var old in card.GetComponents<UIThemeColor>()) Object.DestroyImmediate(old);
            foreach (var old in card.GetComponents<Image>()) Object.DestroyImmediate(old);
            foreach (var old in card.GetComponents<HorizontalLayoutGroup>()) Object.DestroyImmediate(old);
            foreach (var old in card.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(old);
            Transform oldIcon = card.Find(IconName);
            if (oldIcon != null) Object.DestroyImmediate(oldIcon.gameObject);

            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = Offset;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, CardHeight);
            HudKit.Glass(rect, Radius);
            Row(rect.gameObject, 6f, new RectOffset(16, 18, 0, 0), TextAnchor.MiddleLeft, controlWidth: true, controlHeight: false);
            FitContent(rect.gameObject, true, false);

            Image icon = Icon(card, AmmoIcon, IconSize, UIColorRole.TextSecondary);
            icon.transform.SetSiblingIndex(0);
            UITheme theme = Theme;
            Style(card, Client.ClientUI.Toolbar.ToolbarUI.TitleName, theme.semiBoldFont, SizeSize, UIColorRole.TextSecondary, 1);
            Style(card, Client.ClientUI.Toolbar.ToolbarUI.CurrentAmmoName, theme.boldFont, CountSize, UIColorRole.TextPrimary, 2);
            Style(card, Client.ClientUI.Toolbar.ToolbarUI.SlashName, theme.semiBoldFont, SizeSize, UIColorRole.TextMuted, 3);
            Style(card, Client.ClientUI.Toolbar.ToolbarUI.MaxAmmoFiniteName, theme.semiBoldFont, SizeSize, UIColorRole.TextSecondary, 4);
            Style(card, Client.ClientUI.Toolbar.ToolbarUI.MaxAmmoInfiniteName, theme.semiBoldFont, SizeSize, UIColorRole.TextSecondary, 5);
        }

        static void Style(Transform card, string name, TMP_FontAsset font, float size, UIColorRole role, int order) {
            Transform part = card.Find(name);
            part.SetSiblingIndex(order);
            var label = part.GetComponent<TextMeshProUGUI>();
            if (label == null) return; // the endless-reserve sign may be an image; it stays hidden
            var rect = (RectTransform)part;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, CardHeight);
            label.font = font;
            label.fontSize = size;
            label.enableAutoSizing = false;
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.BaselineLeft;
            label.margin = new Vector4(0f, BaselineMargin, 0f, 0f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            if (part.name == Client.ClientUI.Toolbar.ToolbarUI.SlashName) label.text = "/";
            foreach (var fitter in part.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(fitter);
            foreach (var element in part.GetComponents<LayoutElement>()) Object.DestroyImmediate(element);
            Paint(label, role);
        }
    }
}
