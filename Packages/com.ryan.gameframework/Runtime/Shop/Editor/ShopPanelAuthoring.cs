using System.Collections.Generic;
using System.Linq;
using RyanAssets.Shop.Client;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.GameHud;
using RyanAssets.UI.Hover;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static RyanAssets.UI.Editor.UIKit;

// Client-only, like the retention authoring: RyanAssets.UI.Editor does not exist in the server Editor.
namespace RyanAssets.Shop.Editor {
    /// <summary>
    /// Generates <c>Generated/ShopPanel.prefab</c> (open button, window, tabs, item card template) from the
    /// shared <see cref="UITheme"/>. Edit this script, not the prefab, then run Ryan &gt; Shop &gt; Rebuild
    /// Panel. A game nests it in its HUD with <see cref="AddTo"/>, which also loads the icons its catalog
    /// names, and binds its catalog at runtime with <see cref="ShopPanel.Bind"/>.
    /// </summary>
    public static class ShopPanelAuthoring {
        public const string Root = "Packages/com.ryan.gameframework/Runtime/Shop";
        public const string PrefabPath = Root + "/Generated/ShopPanel.prefab";
        /// <summary>Above the retention HUD (30), below the shared top bar (50).</summary>
        public const int SortingOrder = 35;

        const float CardWidth = 190f;
        const int GridColumns = 4;
        const float GridSpacing = 14f, GridSidePadding = 2f, WindowSidePadding = 20f;
        // As wide as the grid, so the tab row and the cards share one left and right edge.
        const float WindowWidth = GridColumns * CardWidth + (GridColumns - 1) * GridSpacing + 2f * (GridSidePadding + WindowSidePadding);
        const float WindowHeight = 650f;
        // Two full rows of cards fit the window's grid without scrolling (the third row scrolls in).
        const float CardHeight = 256f;
        // The item's picture or glyph tile: large enough that a brick or trail picture fills the top of the card.
        const float SwatchSize = 104f;
        const float ButtonHeight = 34f;
        const string OpenIcon = "coins";
        const string GoldIcon = "paid";
        const string CloseIcon = "cancel";
        const string LockIcon = "lock";
        const string CheckIcon = "check_circle";

        /// <summary>The icons every panel needs besides the ones a catalog names.</summary>
        static readonly string[] CommonIcons = { GoldIcon, LockIcon, CheckIcon, CloseIcon, OpenIcon, "star" };

        [MenuItem("Ryan/Shop/Rebuild Panel")]
        public static void BuildMenu() => EditorGUIUtility.PingObject(Build());

        /// <summary>Batch entry point (-executeMethod); throws on failure.</summary>
        public static void BuildBatch() {
            Build();
            Debug.Log($"[Shop] Built {PrefabPath}.");
        }

        public static GameObject Build() {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop play mode before rebuilding the shop panel.");
            UIThemeAssets.Ensure();
            EnsureFolder();

            RectTransform root = Canvas("ShopPanel", SortingOrder);
            Stretch(root);
            root.gameObject.AddComponent<CanvasGroup>();
            var panel = root.gameObject.AddComponent<ShopPanel>();
            var icons = root.gameObject.AddComponent<ShopIcons>();
            FillIcons(icons, CommonIcons);

            // Open button: round icon button with its key on the bottom edge. Placement is applied at runtime.
            Button open = IconButton(root, "OpenButton", OpenIcon, 52f, UIColorRole.SurfaceRaised, 26f, out Image openBg, out Image openGlyph);
            Paint(openGlyph, UIColorRole.Currency);
            RectTransform openRect = (RectTransform)open.transform;
            openRect.anchorMin = openRect.anchorMax = openRect.pivot = Vector2.zero;
            openRect.anchoredPosition = new Vector2(16f, 124f);
            RectTransform keyHint = KeyHint(openRect, "B", UIColorRole.TextPrimary);
            // Over the game world (not a panel) the kit's faint keycap read as a grey smudge: an opaque raised cap instead.
            Paint(keyHint.GetComponent<Image>(), UIColorRole.SurfaceRaised);
            keyHint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            // Out of the button's layout, nothing sizes the cap: it kept a new RectTransform's 100x100 and
            // covered the HUD beside the button as a blank grey square. Fit it to its key instead.
            var fit = keyHint.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // Centred on the button's bottom edge: a corner cap stuck out sideways and was cut off when a
            // game put the button against the screen's right edge.
            keyHint.anchorMin = keyHint.anchorMax = new Vector2(0.5f, 0f);
            keyHint.pivot = new Vector2(0.5f, 0.5f);
            keyHint.anchoredPosition = new Vector2(0f, 2f);

            // Window: scrim + card.
            RectTransform windowRect = Fill(root, "Window");
            windowRect.gameObject.AddComponent<CanvasGroup>();
            HudPopup popup = windowRect.gameObject.AddComponent<HudPopup>();
            popup.fadeDuration = Theme.fadeDuration;
            RectTransform scrim = Fill(windowRect, "Scrim");
            Rounded(scrim, UIColorRole.Scrim, 0.5f);
            Button scrimButton = scrim.gameObject.AddComponent<Button>();
            scrimButton.transition = Selectable.Transition.None;
            NoNavigation(scrimButton);

            RectTransform card = HudKit.Card(windowRect, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(WindowWidth, WindowHeight), popup: false);
            Column(card.gameObject, 12f, Pad((int)WindowSidePadding, 18), TextAnchor.UpperLeft);

            // Header: tabs on the left, gold and close on the right.
            RectTransform header = Node(card, "Header");
            Size(header, -1f, 48f, 1f);
            Row(header.gameObject, 10f, Pad(0), TextAnchor.MiddleLeft, true, true, false);
            RectTransform tabRoot = Node(header, "Tabs");
            Size(tabRoot, -1f, 44f, 1f);
            Row(tabRoot.gameObject, 8f, Pad(0), TextAnchor.MiddleLeft, true, true, false);
            Button tabTemplate = Tab(tabRoot);
            HudChip goldChip = HudKit.Chip(header, "Gold", GoldIcon, "0", Theme.currency, 44f);
            Button close = IconButton(header, "Close", CloseIcon, 44f, UIColorRole.SurfaceInset, 22f, out Image _, out Image _);

            // Grid inside a vertical scroll.
            RectTransform area = Node(card, "Grid");
            Size(area, -1f, -1f, 1f).flexibleHeight = 1f;
            ScrollRect scroll = ScrollList(area, 0f, Pad(0), true);
            RectTransform content = scroll.content;
            DestroyImmediate(content.GetComponent<VerticalLayoutGroup>());
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(GridSpacing, GridSpacing);
            grid.padding = new RectOffset((int)GridSidePadding, (int)GridSidePadding, 4, 12);
            // Centred: left-aligned cards left a wide gutter on the right only.
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;

            // Templates stay inactive under the root; the panel copies them.
            RectTransform templates = Node(root, "Templates");
            templates.gameObject.SetActive(false);
            ShopItemCard cardTemplate = ItemCard(templates);

            SerializedFields.Set(panel, "window", popup);
            SerializedFields.Set(panel, "scrimButton", scrimButton);
            SerializedFields.Set(panel, "closeButton", close);
            SerializedFields.Set(panel, "openButton", open);
            SerializedFields.Set(panel, "keyLabel", keyHint.GetComponentInChildren<TMP_Text>());
            SerializedFields.Set(panel, "goldLabel", goldChip.label);
            SerializedFields.Set(panel, "goldIcon", goldChip.icon);
            SerializedFields.Set(panel, "tabRoot", tabRoot);
            SerializedFields.Set(panel, "tabTemplate", tabTemplate);
            SerializedFields.Set(panel, "gridRoot", content);
            SerializedFields.Set(panel, "cardTemplate", cardTemplate);
            SerializedFields.Set(panel, "scroll", scroll);
            SerializedFields.Set(panel, "icons", icons);
            SetColor(panel, "tabOn", Theme.accent);
            SetColor(panel, "tabOff", Theme.surfaceHover);

            windowRect.gameObject.SetActive(false);
            root.localScale = Vector3.one;
            GameObject prefab = SavePrefab(root.gameObject, PrefabPath);
            if (prefab.transform.localScale != Vector3.one) {
                GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try {
                    contents.transform.localScale = Vector3.one;
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                } finally {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            return prefab;
        }

        /// <summary>
        /// Nests the shop panel under <paramref name="parent"/> (a game's HUD canvas) and loads the icons
        /// <paramref name="catalog"/> names. The game binds the catalog at runtime with
        /// <see cref="ShopPanel.Bind"/> and may move the open button with <see cref="ShopPanel.SetOpenButtonPlacement"/>.
        /// </summary>
        /// <param name="pictures">The game's own pictures by icon name (items with <see cref="ShopItem.IconIsPicture"/>); null or a null result falls back to the theme icon.</param>
        public static ShopPanel AddTo(Transform parent, ShopCatalog catalog, System.Func<string, Sprite> pictures = null) {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = Build();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Stretch((RectTransform)instance.transform);
            instance.transform.localScale = Vector3.one;
            var icons = instance.GetComponent<ShopIcons>();
            FillIcons(icons, CommonIcons.Concat(catalog.Slots.Select(s => s.icon)).Concat(catalog.Items.Select(i => i.icon)), pictures);
            PrefabUtility.RecordPrefabInstancePropertyModifications(icons);
            return instance.GetComponent<ShopPanel>();
        }

        // ---------------------------------------------------------------- parts

        static Button Tab(Transform parent) {
            RectTransform rect = Node(parent, "TabTemplate");
            Size(rect, -1f, 40f, 0f);
            Image bg = Rounded(rect, UIColorRole.SurfaceHover, 12f);
            Free(bg);
            Row(rect.gameObject, 8f, Pad(14, 0), TextAnchor.MiddleCenter);
            FitContent(rect.gameObject, true, false);
            Icon(rect, "star", 20f, UIColorRole.TextPrimary);
            Text(rect, "Label", "Tab", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
            rect.gameObject.SetActive(false);
            return Clickable(rect, 12f);
        }

        static ShopItemCard ItemCard(Transform parent) {
            RectTransform rect = Node(parent, "ItemCard");
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);
            Rounded(rect, UIColorRole.SurfaceInset, 14f);
            Column(rect.gameObject, 6f, Pad(12, 12), TextAnchor.UpperCenter);
            var card = rect.gameObject.AddComponent<ShopItemCard>();
            HoverItem hover = rect.gameObject.AddComponent<HoverItem>();

            RectTransform swatch = Node(rect, "Swatch");
            Size(swatch, SwatchSize, SwatchSize, 0f);
            Image swatchImage = Rounded(swatch, UIColorRole.Accent, 18f, raycast: false);
            Free(swatchImage);
            Image glyph = Icon(swatch, "star", 46f, UIColorRole.TextPrimary);
            Free(glyph);
            Center(glyph.rectTransform);

            TextMeshProUGUI title = Text(rect, "Title", "Item", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            Size(title, -1f, 24f, 1f);
            TextMeshProUGUI rank = Text(rect, "Rank", "Rank 1 of 3", UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            Size(rank, -1f, 18f, 1f);
            TextMeshProUGUI description = Text(rect, "Description", "What it does", UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Top);
            Size(description, -1f, 30f, 1f);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform spacer = Node(rect, "Spacer");
            Size(spacer, 1f, 1f, 0f).flexibleHeight = 1f;

            Button buy = ActionButton(rect, "Buy", out Image buyBg, out Image buyIcon, out TextMeshProUGUI buyLabel);
            Button equip = ActionButton(rect, "Equip", out Image equipBg, out Image equipIcon, out TextMeshProUGUI equipLabel);

            SerializedFields.Set(card, "swatch", swatchImage);
            SerializedFields.Set(card, "glyph", glyph);
            SerializedFields.Set(card, "title", title);
            SerializedFields.Set(card, "rankLabel", rank);
            SerializedFields.Set(card, "buyButton", buy);
            SerializedFields.Set(card, "buyBackground", buyBg);
            SerializedFields.Set(card, "buyIcon", buyIcon);
            SerializedFields.Set(card, "buyLabel", buyLabel);
            SerializedFields.Set(card, "equipButton", equip);
            SerializedFields.Set(card, "equipBackground", equipBg);
            SerializedFields.Set(card, "equipIcon", equipIcon);
            SerializedFields.Set(card, "equipLabel", equipLabel);
            SerializedFields.Set(card, "hover", hover);
            SerializedFields.Set(card, "descriptionLabel", description);
            SetColor(card, "affordableColor", Theme.currency);
            SetColor(card, "brokeColor", Theme.surfaceHover);
            SetColor(card, "equipColor", Theme.accent);
            SetColor(card, "wornColor", Theme.success);
            // Primary text on the grey "can't afford yet" button: secondary text there fell to about 2:1.
            SetColor(card, "mutedText", Theme.textPrimary);
            return card;
        }

        static Button ActionButton(Transform parent, string name, out Image background, out Image icon, out TextMeshProUGUI label) {
            RectTransform rect = Node(parent, name);
            Size(rect, -1f, ButtonHeight, 1f);
            background = Rounded(rect, UIColorRole.Accent, 10f);
            Free(background);
            Row(rect.gameObject, 6f, Pad(10, 0), TextAnchor.MiddleCenter);
            icon = Icon(rect, GoldIcon, 20f, UIColorRole.TextPrimary);
            Free(icon);
            label = Text(rect, "Label", "0", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            Free(label);
            return Clickable(rect, 10f);
        }

        /// <summary>Takes a graphic off the theme so its colour can be set by code.</summary>
        static void Free(Graphic graphic) {
            if (graphic.TryGetComponent(out UIThemeColor themeColor)) DestroyImmediate(themeColor);
        }

        static void FillIcons(ShopIcons icons, IEnumerable<string> names, System.Func<string, Sprite> pictures = null) {
            string[] distinct = names.Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(n => n, System.StringComparer.Ordinal).ToArray();
            icons.Set(distinct, distinct.Select(n => (pictures != null ? pictures(n) : null) ?? HudKit.Icon(n)).ToArray(), HudKit.Icon("star"));
            EditorUtility.SetDirty(icons);
        }

        static void SetColor(Object target, string field, Color value) {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).colorValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder() {
            if (!AssetDatabase.IsValidFolder(Root + "/Generated")) AssetDatabase.CreateFolder(Root, "Generated");
        }

        static void DestroyImmediate(Object target) => Object.DestroyImmediate(target);
    }
}
