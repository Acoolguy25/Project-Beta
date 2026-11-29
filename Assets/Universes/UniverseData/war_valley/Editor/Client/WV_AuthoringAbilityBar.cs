using RyanAssets.Shop.Client;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Universes.UniverseData.war_valley.Client;
using Universes.UniverseData.war_valley.Shared;
using static RyanAssets.UI.Editor.UIKit;

namespace Universes.UniverseData.war_valley.Editor.Client {
    /// <summary>
    /// Authors the commander ability keys (<see cref="WV_AbilityBar"/>): one square slot per equipped
    /// ability with its icon, key and cooldown sweep. The slots start hidden; the bar shows what the
    /// player has equipped in the shop.
    /// </summary>
    public static class WV_AuthoringAbilityBar {
        /// <summary>The height of the economy card's neighbour, the toolbar, so the bottom row lines up.</summary>
        const float SlotSize = 68f;
        const float Gap = 8f;
        const float IconSize = 38f;
        const float KeyCapSize = 20f;

        /// <summary>Builds the bar under <paramref name="root"/>, pinned at <paramref name="anchor"/>.</summary>
        public static WV_AbilityBar Build(Transform root, ShopIcons icons, Vector2 anchor, Vector2 offset) {
            int count = WV_ShopCatalog.AbilitySlots;
            RectTransform bar = Pinned(root, "AbilityBar", anchor, offset, new Vector2(SlotSize * count + Gap * (count - 1), SlotSize));
            var component = bar.gameObject.AddComponent<WV_AbilityBar>();

            var slots = new WV_AbilityBar.Slot[WV_ShopCatalog.AbilitySlots];
            for (int i = 0; i < slots.Length; i++) slots[i] = Slot(bar, i, count);

            var serialized = new UnityEditor.SerializedObject(component);
            UnityEditor.SerializedProperty list = serialized.FindProperty("slots");
            list.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++) {
                UnityEditor.SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("root").objectReferenceValue = slots[i].root;
                entry.FindPropertyRelative("button").objectReferenceValue = slots[i].button;
                entry.FindPropertyRelative("background").objectReferenceValue = slots[i].background;
                entry.FindPropertyRelative("icon").objectReferenceValue = slots[i].icon;
                entry.FindPropertyRelative("cooldownFill").objectReferenceValue = slots[i].cooldownFill;
                entry.FindPropertyRelative("cooldownLabel").objectReferenceValue = slots[i].cooldownLabel;
                entry.FindPropertyRelative("keyLabel").objectReferenceValue = slots[i].keyLabel;
            }
            serialized.FindProperty("icons").objectReferenceValue = icons;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        static WV_AbilityBar.Slot Slot(Transform parent, int index, int count) {
            RectTransform rect = Node(parent, $"Slot{index + 1}");
            // Placed by hand, left to right, so no layout group can stretch or move the keys.
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            rect.anchoredPosition = new Vector2((index - (count - 1) * 0.5f) * (SlotSize + Gap), 0f);
            // The toolbar's dark key colour, baked in: the bar tints it at runtime (ready, armed), so it
            // cannot keep the theme binding that would repaint it.
            Image background = Rounded(rect, UIColorRole.SurfaceRaised, 12f);
            Free(background);
            background.color = Theme.Get(UIColorRole.SurfaceRaised);

            Image icon = RyanAssets.UI.Editor.UIKit.Icon(rect, "star", IconSize);
            Free(icon);
            Center(icon.rectTransform);
            icon.rectTransform.sizeDelta = new Vector2(IconSize, IconSize);
            icon.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            // The cooldown sweep: a dark layer that drains from the top as the ability recharges.
            RectTransform fillRect = Fill(rect, "Cooldown");
            fillRect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = Theme.roundedSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Top;
            fill.color = new Color(0f, 0f, 0f, 0.6f);
            fill.raycastTarget = false;
            fill.enabled = false;

            TextMeshProUGUI seconds = Text(rect, "Seconds", string.Empty, UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            Stretch(seconds.rectTransform);
            seconds.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            seconds.overflowMode = TextOverflowModes.Overflow;

            RectTransform key = KeyHint(rect, index == 0 ? "Q" : "E", UIColorRole.TextPrimary);
            key.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            // Outside a layout nothing sizes the cap, so it would keep a new rect's 100x100 and spill
            // over the next slot as a grey square. The keys are single letters: a square cap fits them.
            // The cap's own row layout would squeeze the letter out of so small a square, so the letter
            // simply fills it, centred.
            key.sizeDelta = new Vector2(KeyCapSize, KeyCapSize);
            Object.DestroyImmediate(key.GetComponent<HorizontalLayoutGroup>());
            Stretch((RectTransform)key.GetComponentInChildren<TMP_Text>().transform);
            key.anchorMin = key.anchorMax = new Vector2(0f, 1f);
            key.pivot = new Vector2(0f, 1f);
            key.anchoredPosition = new Vector2(3f, -3f);

            Button button = Clickable(rect, 12f);
            return new WV_AbilityBar.Slot {
                root = rect.gameObject, button = button, background = background, icon = icon, cooldownFill = fill,
                cooldownLabel = seconds, keyLabel = key.GetComponentInChildren<TMP_Text>(),
            };
        }

        static void Free(Graphic graphic) {
            if (graphic.TryGetComponent(out UIThemeColor themeColor)) Object.DestroyImmediate(themeColor);
        }
    }
}
