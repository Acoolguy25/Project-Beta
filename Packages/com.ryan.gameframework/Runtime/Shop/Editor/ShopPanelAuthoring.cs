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

        const int GridColumns = 4;
        // Four cards and their gaps fill the window's inner width, so the tabs line up with the first card and the
        // close button with the last.
        const float CardWidth = 203f;
        /// <summary>Extra room for the window title over its measured width (a scoped font can run wider).</summary>
        const float TitleWidthSlack = 1.25f;
        // Swatch, title, two-line description and the action row (Buy and Equip side by side), with
        // no dead band: the rank is a badge on the swatch.
        const float CardHeight = 248f;
        const float DescriptionHeight = 34f;
        // The item's picture or glyph tile: large enough that a game's own picture (a brick, a trail) fills the card's top.
        const float SwatchSize = 96f;
        const float CardGap = 14f;
        const int GridSidePad = 2, GridTopPad = 4, GridBottomPad = 12;
        const int WindowSidePad = 20, WindowEndPad = 18;
        const float HeaderHeight = 48f;
        const float SectionGap = 12f;
        static RectOffset WindowPadding => Pad(WindowSidePad, WindowEndPad);
        // The window is exactly as wide as the grid; its height follows the open tab at runtime (ShopPanel.FitWindow),
        // from this tallest size: two rows and a slice of a third.
        const float WindowWidth = GridColumns * CardWidth + (GridColumns - 1) * CardGap + 2 * GridSidePad + 2 * WindowSidePad;
        const float WindowChrome = 2 * WindowEndPad + HeaderHeight + SectionGap;
        const float WindowHeight = WindowChrome + GridTopPad + GridBottomPad + 2.4f * CardHeight + 2 * CardGap;
        const float ButtonHeight = 34f;
        /// <summary>Letter size on the open button's small key chip.</summary>
        const float OpenKeyFontSize = 14f;
        // A bag, not coins: games use coin glyphs for their own pickups, and the open button must not read as a counter.
        const string OpenIcon = "shopping_bag";
        const string FadeSprite = "Packages/com.ryan.ui/Runtime/UI/Theme/Sprites/ui_fade.png";
        const float BottomFadeHeight = 64f;
        const string GoldIcon = "paid";
        const string WindowTitle = "Shop";
        const string CloseIcon = "close";
        const string LockIcon = "lock";
        const string CheckIcon = "check_circle";

        /// <summary>The icons every panel needs besides the ones a catalog names.</summary>
        static readonly string[] CommonIcons = { GoldIcon, LockIcon, CheckIcon, CloseIcon, OpenIcon, "star", ShopItemCard.UpgradeIcon };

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
            RectTransform keyHint = KeyHint(openRect, "P", UIColorRole.TextPrimary);
            keyHint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            // Out of the button's layout nothing sizes the cap, and a fitted cap stretched into a wide
            // translucent bar over bright terrain. A fixed, opaque chip reads as a key at any backdrop.
            // It is centred on the bottom edge: a corner cap was cut off when a game put the button
            // against the screen's right edge.
            Paint(keyHint.GetComponent<Image>(), UIColorRole.Surface);
            // The cap's own row padding would squeeze the letter out of so small a chip: the letter
            // fills it, centred.
            Object.DestroyImmediate(keyHint.GetComponent<HorizontalLayoutGroup>());
            TMP_Text keyLetter = keyHint.GetComponentInChildren<TMP_Text>();
            Stretch((RectTransform)keyLetter.transform);
            // Sized for this chip, not the kit's larger key hints: a taller letter than the chip was clipped to nothing.
            keyLetter.fontSize = OpenKeyFontSize;
            keyLetter.overflowMode = TextOverflowModes.Overflow;
            keyLetter.margin = Vector4.zero;
            keyHint.anchorMin = keyHint.anchorMax = new Vector2(0.5f, 0f);
            keyHint.pivot = new Vector2(0.5f, 0.5f);
            keyHint.sizeDelta = new Vector2(22f, 18f);
            keyHint.anchoredPosition = new Vector2(0f, 3f);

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
            // Pinned by its top edge, so the header stays put when the height follows a tab's rows.
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, WindowHeight * 0.5f);
            Column(card.gameObject, SectionGap, WindowPadding, TextAnchor.UpperLeft);

            // Header: the window's name and tabs on the left, gold and close on the right.
            RectTransform header = Node(card, "Header");
            Size(header, -1f, HeaderHeight, 1f);
            Row(header.gameObject, 10f, Pad(0), TextAnchor.MiddleLeft, true, true, false);
            TextMeshProUGUI windowTitle = Text(header, "Title", WindowTitle, UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
            Size(windowTitle, -1f, 44f);
            windowTitle.margin = new Vector4(0f, 0f, 8f, 0f);
            // A wide tab row must never squeeze the window's name ("Sho"): it keeps its full width.
            windowTitle.overflowMode = TextOverflowModes.Overflow;
            windowTitle.textWrappingMode = TextWrappingModes.NoWrap;
            if (!windowTitle.TryGetComponent(out LayoutElement titleLayout))
                titleLayout = windowTitle.gameObject.AddComponent<LayoutElement>();
            // Measured with the baked font; a game's scoped theme may swap in a wider face, hence the slack.
            titleLayout.minWidth = Mathf.Ceil(windowTitle.GetPreferredValues(WindowTitle).x * TitleWidthSlack + windowTitle.margin.x + windowTitle.margin.z);
            titleLayout.flexibleWidth = 0f;
            RectTransform tabRoot = Node(header, "Tabs");
            Size(tabRoot, -1f, 44f, 1f);
            Row(tabRoot.gameObject, 8f, Pad(0), TextAnchor.MiddleLeft, true, true, false);
            Button tabTemplate = Tab(tabRoot);
            HudChip goldChip = HudKit.Chip(header, "Gold", GoldIcon, "0", Theme.currency, 44f);
            // The same rounded-square close button as the game menu, so every window closes the same way.
            Button close = IconButton(header, "Close", CloseIcon, 36f, UIColorRole.SurfaceInset, 10f, out Image _, out Image _);

            // Grid inside a vertical scroll.
            RectTransform area = Node(card, "Grid");
            Size(area, -1f, -1f, 1f).flexibleHeight = 1f;
            ScrollRect scroll = ScrollList(area, 0f, Pad(0), true);
            RectTransform content = scroll.content;
            DestroyImmediate(content.GetComponent<VerticalLayoutGroup>());
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(CardGap, CardGap);
            grid.padding = new RectOffset(GridSidePad, GridSidePad, GridTopPad, GridBottomPad);
            // Centred, so a short row (or a tab with few items) sits in the middle rather than against the left edge.
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;

            // A fade over the bottom edge of the grid, shown when the open tab has more rows than fit: the row cut by the
            // window's edge then reads as "scroll for more", not as a clipping bug.
            RectTransform fade = Node(area, "BottomFade");
            fade.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            fade.anchorMin = Vector2.zero;
            fade.anchorMax = new Vector2(1f, 0f);
            fade.pivot = new Vector2(0.5f, 0f);
            fade.offsetMin = new Vector2(0f, -1f);
            fade.offsetMax = new Vector2(0f, BottomFadeHeight);
            var fadeImage = fade.gameObject.AddComponent<Image>();
            fadeImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FadeSprite);
            fadeImage.raycastTarget = false;
            Paint(fadeImage, UIColorRole.SurfaceRaised);
            fade.gameObject.SetActive(false);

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
            SetColor(panel, "tabTextOn", Theme.onAccent);
            SetColor(panel, "tabTextOff", Theme.textPrimary);
            SerializedFields.Set(panel, "windowCard", card);
            SerializedFields.Set(panel, "bottomFade", fade.gameObject);
            SerializedFields.Set(panel, "windowChrome", WindowChrome);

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
        /// <summary>
        /// Adds the panel restyled for one game with <paramref name="style"/> (its
        /// accent instead of the shared blue and green, say; the changes are overrides on this game's instance only)
        /// and showing the game's own <paramref name="pictures"/> by icon name for items with
        /// <see cref="ShopItem.IconIsPicture"/> (null, or a null result, falls back to the theme icon).
        /// </summary>
        public static ShopPanel AddTo(Transform parent, ShopCatalog catalog, ShopStyle style = null, System.Func<string, Sprite> pictures = null) {
            ShopPanel panel = AddToUnstyled(parent, catalog, pictures);
            if (style != null) Restyle(panel, style);
            return panel;
        }

        static ShopPanel AddToUnstyled(Transform parent, ShopCatalog catalog, System.Func<string, Sprite> pictures) {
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

        /// <summary>
        /// Reloads the icons of a shop panel already on a game's HUD after its <paramref name="catalog"/> grew (new items or
        /// pictures), so a game can add items without rebuilding its HUD. The cards themselves come from the catalog at runtime.
        /// </summary>
        public static void RefreshIcons(ShopPanel panel, ShopCatalog catalog, System.Func<string, Sprite> pictures = null) {
            var icons = panel.GetComponent<ShopIcons>();
            FillIcons(icons, CommonIcons.Concat(catalog.Slots.Select(s => s.icon)).Concat(catalog.Items.Select(i => i.icon)), pictures);
            PrefabUtility.RecordPrefabInstancePropertyModifications(icons);
        }

        static void Restyle(ShopPanel panel, ShopStyle style) {
            if (style.tabOn.HasValue) SetColor(panel, "tabOn", style.tabOn.Value);
            if (style.tabOff.HasValue) SetColor(panel, "tabOff", style.tabOff.Value);
            var serialized = new SerializedObject(panel);
            var card = (ShopItemCard)serialized.FindProperty("cardTemplate").objectReferenceValue;
            var grid = ((RectTransform)serialized.FindProperty("gridRoot").objectReferenceValue).GetComponent<GridLayoutGroup>();
            if (card != null) {
                if (style.equip.HasValue) SetColor(card, "equipColor", style.equip.Value);
                if (style.worn.HasValue) SetColor(card, "wornColor", style.worn.Value);
                if (style.wornLabel != null) {
                    var cardSerialized = new SerializedObject(card);
                    cardSerialized.FindProperty("wornLabel").stringValue = style.wornLabel;
                    cardSerialized.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(card);
            }
            if (grid != null && style.centreGrid) {
                grid.childAlignment = TextAnchor.UpperCenter;
                PrefabUtility.RecordPrefabInstancePropertyModifications(grid);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
        }

        // ---------------------------------------------------------------- parts

        static Button Tab(Transform parent) {
            RectTransform rect = Node(parent, "TabTemplate");
            Size(rect, -1f, 40f, 0f);
            Image bg = Rounded(rect, UIColorRole.SurfaceHover, 12f);
            Free(bg);
            Row(rect.gameObject, 8f, Pad(14, 0), TextAnchor.MiddleCenter);
            FitContent(rect.gameObject, true, false);
            // The panel colours the label and icon by selection (on the accent or not), so both come off the theme.
            Free(Icon(rect, "star", 20f, UIColorRole.TextPrimary));
            TextMeshProUGUI label = Text(rect, "Label", "Tab", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            Free(label);
            rect.gameObject.SetActive(false);
            return Clickable(rect, 12f);
        }

        static ShopItemCard ItemCard(Transform parent) {
            RectTransform rect = Node(parent, "ItemCard");
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);
            Rounded(rect, UIColorRole.SurfaceInset, 14f);
            Column(rect.gameObject, 6f, Pad(12, 12), TextAnchor.UpperCenter);
            var card = rect.gameObject.AddComponent<ShopItemCard>();
            // Lets the panel lift a part-filled last row out of the grid to centre it (ShopPanel.CentreLastRow).
            rect.gameObject.AddComponent<LayoutElement>();
            HoverItem hover = rect.gameObject.AddComponent<HoverItem>();

            RectTransform swatch = Node(rect, "Swatch");
            Size(swatch, SwatchSize, SwatchSize, 0f);
            Image swatchImage = Rounded(swatch, UIColorRole.Accent, 18f, raycast: false);
            Free(swatchImage);
            // Most of the swatch: a long gun's silhouette is thin, and at 46 it read as a tiny mark on a big tile.
            Image glyph = Icon(swatch, "star", 62f, UIColorRole.TextPrimary);
            Free(glyph);
            Center(glyph.rectTransform);

            TextMeshProUGUI title = Text(rect, "Title", "Item", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            Size(title, -1f, 24f, 1f);
            // The owned rank is a badge on the swatch's corner, so owning an item never moves the
            // description or the price line of its card out of line with its neighbours.
            RectTransform rankBadge = Node(swatch, "RankBadge");
            rankBadge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rankBadge.anchorMin = rankBadge.anchorMax = rankBadge.pivot = new Vector2(1f, 1f);
            // Big enough to read at a glance on a 1080p screen scaled down to a laptop's window.
            rankBadge.sizeDelta = new Vector2(40f, 24f);
            rankBadge.anchoredPosition = new Vector2(8f, 8f);
            Rounded(rankBadge, UIColorRole.Surface, 12f, raycast: false);
            TextMeshProUGUI rank = Text(rankBadge, "Rank", "1/3", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            rank.fontSize = 16f;
            Stretch(rank.rectTransform);
            rank.overflowMode = TextOverflowModes.Overflow;
            TextMeshProUGUI description = Text(rect, "Description", "What it does", UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Top);
            // Two full lines of Small text (31.5 units): at 30 the second line was cut off.
            Size(description, -1f, DescriptionHeight, 1f);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform spacer = Node(rect, "Spacer");
            Size(spacer, 1f, 1f, 0f).flexibleHeight = 1f;

            // Price and Equip share one row at the card's foot, so every price sits on the same line
            // whether or not the item is owned.
            RectTransform actions = Node(rect, "Actions");
            Size(actions, -1f, ButtonHeight, 1f);
            Row(actions.gameObject, 6f, Pad(0), TextAnchor.MiddleCenter, true, true, false);
            Button buy = ActionButton(actions, "Buy", out Image buyBg, out Image buyIcon, out TextMeshProUGUI buyLabel);
            Button equip = ActionButton(actions, "Equip", out Image equipBg, out Image equipIcon, out TextMeshProUGUI equipLabel);

            SerializedFields.Set(card, "swatch", swatchImage);
            SerializedFields.Set(card, "glyph", glyph);
            SerializedFields.Set(card, "title", title);
            SerializedFields.Set(card, "rankLabel", rank);
            SerializedFields.Set(card, "rankBadge", rankBadge.gameObject);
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
            SetColor(card, "brokeColor", Theme.surface);
            SetColor(card, "equipColor", Theme.accent);
            SetColor(card, "equipTextColor", Theme.onAccent);
            SetColor(card, "wornColor", Theme.success);
            // Primary text on the grey "can't afford yet" button (the lock and grey fill already say it): muted fell to
            // about 2:1 there and secondary to about 3.5:1.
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
            Button button = Clickable(rect, 10f);
            // The press / disabled shade goes behind the price, not over it: over it, a button the player cannot
            // afford dimmed its own "Need N" until it could not be read.
            rect.Find("StateLayer").SetSiblingIndex(0);
            return button;
        }

        /// <summary>Takes a graphic off the theme so its colour can be set by code.</summary>
        static void Free(Graphic graphic) {
            if (graphic.TryGetComponent(out UIThemeColor themeColor)) DestroyImmediate(themeColor);
        }

        /// <summary>
        /// Refills a nested panel's icon table from <paramref name="catalog"/> (and the kit's own icons) without
        /// rebuilding the HUD around it: run it after adding items with new icons to a game's catalog.
        /// </summary>
        public static void RefreshIcons(ShopIcons icons, ShopCatalog catalog, System.Func<string, Sprite> pictures = null) {
            FillIcons(icons, CommonIcons.Concat(catalog.Slots.Select(s => s.icon)).Concat(catalog.Items.Select(i => i.icon)), pictures);
            if (PrefabUtility.IsPartOfPrefabInstance(icons)) PrefabUtility.RecordPrefabInstancePropertyModifications(icons);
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
