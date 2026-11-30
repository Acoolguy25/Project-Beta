using System.Linq;
using RyanAssets.Client.ClientUI.Toolbar;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static RyanAssets.UI.Editor.UIKit;

namespace RyanAssets.Client.ClientUI.Editor {
    /// <summary>
    /// Restyles the shared hotbar slot (<c>ToolSlot</c>) from the active <see cref="UITheme"/>: a rounded slot in
    /// the theme's surface, the tool's icon inset in it, a rounded cooldown shade and the slot's key in the
    /// bottom-right corner. Sets the slot colours <see cref="ToolbarUI"/> fades between on
    /// <c>ToolbarCanvas</c>. Menu: Ryan/UI/Rebuild Hotbar Slot.
    /// <para>
    /// Rebuilt <b>in place</b>: <see cref="ToolbarUI"/> reads the slot's children by index (icon, cooldown, key),
    /// so their order is kept and they are only restyled.
    /// </para>
    /// </summary>
    public static class ToolSlotAuthoring {
        const string Folder = "Packages/com.ryan.hud/Runtime/Client/ClientUI/Toolbar";
        public const string SlotPath = Folder + "/ToolSlot.prefab";
        public const string CanvasPath = Folder + "/ToolbarCanvas.prefab";

        const float SlotRadius = 14f;
        /// <summary>Gap between the slot's edge and the tool's icon.</summary>
        const float IconInset = 12f;
        /// <summary>The key label's box in the slot's bottom-right corner.</summary>
        const float KeySize = 18f;
        const float KeyInset = 4f;
        const float KeyFontSize = 13f;
        /// <summary>Slot background opacity: near-opaque so the icon reads over a bright room.</summary>
        const float SlotOpacity = 0.88f;
        /// <summary>The equipped slot is the theme accent, a little see-through like the idle one.</summary>
        const float EquippedOpacity = 0.9f;
        const float CooldownOpacity = 0.6f;

        [MenuItem("Ryan/UI/Rebuild Hotbar Slot")]
        public static void Build() {
            UIThemeAssets.Ensure();
            Edit(SlotPath, RestyleSlot);
            Edit(CanvasPath, SetSlotColors);
            AssetDatabase.SaveAssets();
            Debug.Log("Hotbar slot rebuilt.");
        }

        static void Edit(string path, System.Action<GameObject> restyle) {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try {
                restyle(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void RestyleSlot(GameObject root) {
            Transform Find(string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

            // The background: ToolbarUI fades its colour, so it is not painted from a theme slot.
            Image background = root.GetComponent<Image>();
            RoundedSprite(background, SlotRadius);
            background.color = WithAlpha(Theme.surfaceRaised, SlotOpacity);

            var icon = (RectTransform)Find("IconImage");
            icon.anchorMin = Vector2.zero;
            icon.anchorMax = Vector2.one;
            icon.sizeDelta = new Vector2(-IconInset * 2f, -IconInset * 2f);
            icon.anchoredPosition = Vector2.zero;
            Image iconImage = icon.GetComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.color = Color.white;

            // The cooldown shade covers the whole slot and drains downward (ToolbarUI tweens its anchors).
            var cooldown = (RectTransform)Find("Cooldown");
            cooldown.sizeDelta = Vector2.zero;
            cooldown.anchoredPosition = Vector2.zero;
            Image shade = cooldown.GetComponent<Image>();
            RoundedSprite(shade, SlotRadius);
            shade.color = new Color(0f, 0f, 0f, CooldownOpacity);

            var key = (RectTransform)Find("SlotNumber");
            key.anchorMin = key.anchorMax = key.pivot = new Vector2(1f, 0f);
            key.sizeDelta = new Vector2(KeySize, KeySize);
            key.anchoredPosition = new Vector2(-KeyInset, KeyInset);
            TextMeshProUGUI label = key.GetComponent<TextMeshProUGUI>();
            label.font = Theme.semiBoldFont;
            label.fontSharedMaterial = Theme.semiBoldFont.material;
            label.enableAutoSizing = false;
            label.fontSize = KeyFontSize;
            label.alignment = TextAlignmentOptions.BottomRight;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            Paint(label, UIColorRole.TextSecondary);
        }

        static void SetSlotColors(GameObject root) {
            ToolbarUI toolbar = root.GetComponentInChildren<ToolbarUI>(true);
            var serialized = new SerializedObject(toolbar);
            serialized.FindProperty("equippedSlotColor").colorValue = WithAlpha(Theme.accent, EquippedOpacity);
            serialized.FindProperty("idleSlotColor").colorValue = WithAlpha(Theme.surfaceRaised, SlotOpacity);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RoundedSprite(Image image, float radius) {
            image.sprite = Theme.roundedSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / radius;
            if (image.TryGetComponent(out UIThemeColor themeColor)) Object.DestroyImmediate(themeColor, true);
        }

        static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
    }
}
