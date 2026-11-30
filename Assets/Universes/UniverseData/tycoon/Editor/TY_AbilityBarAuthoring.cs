#if !UNITY_SERVER
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Universes.UniverseData.tycoon.Client;

namespace Universes.UniverseData.tycoon.Editor {
    /// <summary>
    /// Builds the ability bar (Dash on Q, Overdrive on E) on the tycoon HUD: bottom-left, beside the wallet card. A full
    /// HUD rebuild (<see cref="TY_HudAuthoring.Build"/>) calls <see cref="AddTo"/>; the menu entry adds or rebuilds it in
    /// the existing prefab in place, because a full rebuild rewrites thousands of lines.
    /// </summary>
    public static class TY_AbilityBarAuthoring {
        const string BarName = "AbilityBar";
        // The gap leaves room for the name pills over the tiles ("Brick Dash", "Overdrive") to sit side by side.
        const float SlotSize = 64f, SlotGap = 26f, Radius = 16f;
        /// <summary>Size of the level badge on the tile's bottom edge.</summary>
        static readonly Vector2 BadgeSize = new(40f, 20f);
        /// <summary>Height of the level badge's centre over the tile's bottom edge: it straddles the edge, below the icon.</summary>
        const float BadgeLift = 2f;
        /// <summary>Side of the key cap on the tile's top-left corner.</summary>
        const float KeyCapSize = 24f;
        /// <summary>Height of the name pill above each tile, and its gap to the tile.</summary>
        const float NamePillHeight = 22f, NamePillGap = 6f;
        /// <summary>Gap between the wallet card's right edge and the bar.</summary>
        const float GapFromStack = 14f;

        static readonly (TY_AbilityId id, string key)[] Slots = { (TY_AbilityId.Dash, "Q"), (TY_AbilityId.Overdrive, "E") };

        /// <param name="margin">The HUD's screen margin.</param>
        /// <param name="stackWidth">Width of the bottom-left wallet stack the bar sits beside.</param>
        public static TY_AbilityBar AddTo(RectTransform root, TY_Hud hud, float margin, float stackWidth) {
            float width = Slots.Length * SlotSize + (Slots.Length - 1) * SlotGap;
            RectTransform bar = UIKit.Pinned(root, BarName, Vector2.zero, new Vector2(margin + stackWidth + GapFromStack, margin), new Vector2(width, SlotSize));
            var view = bar.gameObject.AddComponent<TY_AbilityBar>();
            var slots = new TY_AbilitySlotView[Slots.Length];
            for (int i = 0; i < Slots.Length; i++) slots[i] = BuildSlot(bar, Slots[i].id, Slots[i].key, new Vector2(i * (SlotSize + SlotGap), 0f));
            var so = new SerializedObject(view);
            SerializedProperty list = so.FindProperty("slots");
            list.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            hud.abilityBar = view;
            return view;
        }

        static TY_AbilitySlotView BuildSlot(RectTransform bar, TY_AbilityId id, string key, Vector2 offset) {
            TY_Ability ability = TY_Abilities.Get(id);
            RectTransform slot = UIKit.Pinned(bar, ability.name.Replace(" ", ""), Vector2.zero, offset, new Vector2(SlotSize, SlotSize));
            var view = slot.gameObject.AddComponent<TY_AbilitySlotView>();

            // The face: an opaque raised tile (the tycoon's floor is near white), the icon, the sweeps and the seconds.
            RectTransform face = UIKit.Pinned(slot, "Face", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(SlotSize, SlotSize));
            UIKit.Shadow(face, 16f, 4f, 0.35f);
            UIKit.Rounded(face, UIColorRole.SurfaceRaised, Radius, 1f, raycast: false);
            Image icon = Icon(face, ability.icon, 34f);
            Image cooldown = Radial(face, "Cooldown", UIColorRole.Scrim, 0.75f);
            cooldown.fillAmount = 0f;
            Image active = Radial(face, "Active", UIColorRole.Success, 0.4f);
            active.gameObject.SetActive(false);
            TextMeshProUGUI timer = Label(UIKit.Fill(face, "Timer"), "", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center, 24f);

            // The key cap and the level badge sit on the tile's corner and bottom edge, half outside it, so neither
            // covers the icon (inside the tile, the level badge hid half the bolt and the flame).
            RectTransform cap = UIKit.Pinned(face, "Key", new Vector2(0f, 1f), new Vector2(-KeyCapSize * 0.3f, KeyCapSize * 0.3f), new Vector2(KeyCapSize, KeyCapSize));
            UIKit.Rounded(cap, UIColorRole.Accent, 6f, 1f, raycast: false);
            TextMeshProUGUI keyLabel = Label(UIKit.Fill(cap, "Label"), key, UIText.Strong, UIColorRole.OnAccent, TextAlignmentOptions.Center, 15f);

            RectTransform badge = UIKit.Pinned(face, "Level", new Vector2(0.5f, 0f), new Vector2(0f, BadgeLift), BadgeSize);
            badge.pivot = new Vector2(0.5f, 0.5f);
            UIKit.Rounded(badge, UIColorRole.SurfaceRaised, BadgeSize.y * 0.5f, 1f, raycast: false);
            TextMeshProUGUI level = Label(UIKit.Fill(badge, "Label"), "Lv 1", UIText.Small, UIColorRole.TextPrimary, TextAlignmentOptions.Center, 13f);
            level.font = UIKit.Theme.semiBoldFont;

            // What the key does, on an opaque pill over the tile: an icon alone never said "Dash" or "Overdrive".
            RectTransform name = UIKit.Pinned(slot, "Name", new Vector2(0.5f, 1f), new Vector2(0f, NamePillGap + NamePillHeight * 0.5f), new Vector2(0f, NamePillHeight));
            name.pivot = new Vector2(0.5f, 0.5f);
            UIKit.Rounded(name, UIColorRole.SurfaceRaised, NamePillHeight * 0.5f, 1f, raycast: false);
            UIKit.Row(name.gameObject, 0f, UIKit.Pad(10, 0), TextAnchor.MiddleCenter);
            UIKit.FitContent(name.gameObject, true, false);
            TextMeshProUGUI nameLabel = UIKit.Text(name, "Label", ability.name, UIText.Small, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            nameLabel.font = UIKit.Theme.semiBoldFont;
            nameLabel.fontSize = 13f;
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.raycastTarget = false;

            SerializedFields.Set(view, "icon", icon);
            SerializedFields.Set(view, "cooldownFill", cooldown);
            SerializedFields.Set(view, "activeRing", active);
            SerializedFields.Set(view, "keyLabel", keyLabel);
            SerializedFields.Set(view, "levelLabel", level);
            SerializedFields.Set(view, "timerLabel", timer);
            SerializedFields.Set(view, "punchTarget", face);
            return view;
        }

        static Image Icon(RectTransform parent, string name, float size) {
            RectTransform rect = UIKit.Pinned(parent, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = TY_HudAuthoring.IconSprite(name);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return UIKit.Paint(image, UIColorRole.TextPrimary);
        }

        /// <summary>A full-size radial overlay (clockwise from the top) on the rounded face.</summary>
        static Image Radial(RectTransform face, string name, UIColorRole role, float opacity) {
            Image image = UIKit.Rounded(UIKit.Fill(face, name), role, Radius, opacity, raycast: false);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
            image.fillAmount = 1f;
            return image;
        }

        static TextMeshProUGUI Label(RectTransform rect, string text, UIText style, UIColorRole role, TextAlignmentOptions align, float size) {
            TextMeshProUGUI label = UIKit.Text(rect, "Text", text, style, role, align);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Adds the bar to the existing TycoonHUD prefab, replacing an older one (idempotent).</summary>
        [MenuItem("Ryan/Tycoon/Add Ability Bar To HUD")]
        public static void AddToExistingHud() {
            GameObject root = PrefabUtility.LoadPrefabContents(TY_HudAuthoring.PrefabPath);
            try {
                var hud = root.GetComponent<TY_Hud>();
                Transform old = root.transform.Find(BarName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                Transform oldShadow = root.transform.Find(BarName + "Shadow");
                if (oldShadow != null) Object.DestroyImmediate(oldShadow.gameObject);
                RectTransform stack = (RectTransform)root.transform.Find("LeftStack");
                float margin = stack != null ? stack.anchoredPosition.x : UIKit.Theme.screenMargin + 4f;
                float width = stack != null ? stack.sizeDelta.x : 380f;
                AddTo((RectTransform)root.transform, hud, margin, width);
                PrefabUtility.SaveAsPrefabAsset(root, TY_HudAuthoring.PrefabPath);
                Debug.Log("[Tycoon] Ability bar added to the HUD.");
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
#endif
