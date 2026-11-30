using System.Linq;
using RyanAssets.Client.ClientUI.Command;
using RyanAssets.Client.ClientUI.Command.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Universes.UniverseData.war_valley.Client;
using Universes.UniverseData.war_valley.Shared;
using static RyanAssets.Client.ClientUI.Command.Editor.UIAuthoringKit;

namespace Universes.UniverseData.war_valley.Editor.Client {
    /// <summary>
    /// Authors the commander HUD prefab and drops its controller into the start scene.
    /// <para>
    /// The HUD is generated as a prefab asset rather than assembled at runtime, so the canvas, its
    /// panels, and every label exist as authored, inspectable objects that <c>WV_HUD</c> only writes
    /// into. The building panel and the build/research menu are the shared command UI from
    /// RyanAssets, nested as connected prefab instances.
    /// </para>
    /// <para>
    /// The look is deliberately quiet: dark glass panels without outlines, one accent colour for
    /// the order waiting for a click, red only for selling, and an icon on every control with its
    /// shortcut printed in the corner, so the bar teaches its own keys without paragraphs of help.
    /// </para>
    /// <para>
    /// This half lives in its own client-only Editor assembly because it references the war_valley
    /// Client assembly, which does not exist in the dedicated-server Editor.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class WV_AuthoringHUD {
        const string Root = "Assets/Universes/UniverseData/war_valley";
        const string HudPath = Root + "/Client/WV_HUD.prefab";
        const string StartScenePath = Root + "/war_valley_start.unity";
        /// <summary>Per-troop icons baked by Rebake Icons (robot rig, troop proportions, class tint).</summary>
        const string TroopIconFolder = Root + "/Presentation/Icons";
        /// <summary>Stand-in when a troop's own icon has not been baked yet.</summary>
        const string TroopIconPath = TroopIconFolder + "/Infantry.png";
        const string AutoRebuildSessionKey = "WV_AuthoringHUD.AutoRebuildAttempted";

        static readonly Color BoxFill = new(0.35f, 1f, 0.55f, 0.12f);
        static readonly Color BoxEdge = new(0.35f, 1f, 0.55f, 0.8f);
        /// <summary>The theme's glass, a little more opaque: these panels hold numbers read mid-battle.</summary>
        static Color Glass => new(UIKit.Theme.surface.r, UIKit.Theme.surface.g, UIKit.Theme.surface.b, 0.86f);
        const float PanelRadius = 14f;
        static readonly Color ButtonFill = new(1f, 1f, 1f, 0.06f);
        static readonly Color Divider = new(1f, 1f, 1f, 0.08f);
        static readonly Color SellFill = new(0.42f, 0.13f, 0.12f, 1f);
        static readonly Color SellConfirmFill = new(0.72f, 0.3f, 0.1f, 1f);
        static readonly Color HealthFill = new(0.36f, 0.85f, 0.5f, 1f);
        static readonly Color FreezeIcon = new(0.6f, 0.85f, 1f, 1f);
        static readonly Color HealthBarTrack = new(0.02f, 0.03f, 0.04f, 0.72f);
        static readonly Color WaveArrowColor = new(1f, 0.72f, 0.3f, 1f);
        static readonly Color FlagArrowColor = new(1f, 0.32f, 0.26f, 1f);
        static readonly Color WaveAccent = new(1f, 0.72f, 0.3f, 1f);
        static readonly Color AlarmFill = new(0.86f, 0.16f, 0.12f, 0.96f);

        const float Margin = 16f;
        const float CardWidth = 300f;
        const float EconomyCardHeight = 124f;
        const float SelectionPanelHeight = 124f;
        const float BarHeight = 68f;
        const float ButtonSize = 52f;
        const float GroupWidth = 46f;
        /// <summary>The "+" in a group tile's corner that saves the current selection into it.</summary>
        const float SetChipSize = 16f;
        const float Gap = 6f;
        const float Pad = 10f;
        const float SectionGap = 17f;
        const float HealthBarWidth = 44f;
        const float HealthBarHeight = 6f;
        const float ArrowSize = 64f;
        const float ArrowCaptionSize = 18f;
        const float BannerWidth = 440f;
        const float BannerEmblemSize = 34f;
        const float BannerStarSize = 28f;
        /// <summary>The wave card's title size: a heading, not a poster, so the field stays the subject.</summary>
        const float BannerTitleSize = 30f;
        /// <summary>The banner hangs this far below the top edge, under the shared top bar's message pill.</summary>
        const float BannerTopOffset = 58f;
        /// <summary>Backing of a plated name over the world: near-black, mostly opaque.</summary>
        static readonly Color NamePlateFill = new(0.043f, 0.051f, 0.071f, 0.86f);
        const float NamePlateHeight = 20f;
        /// <summary>Space between the health bar's top and the name plate's bottom.</summary>
        const float NamePlateGap = 2f;
        const float AlarmTopOffset = 64f;
        const float HealthFigureSize = 14f;
        const float KeyBadgeSize = 12f;
        const float AlarmWidth = 200f;
        const float AlarmHeight = 46f;
        /// <summary>Space above the funds card: its research line, then the retention level chip.</summary>
        const float AboveEconomyGap = 28f;
        const float HintPillHeight = 36f;
        const float StackGap = 10f;
        /// <summary>Bottom of the level chip, stacked on the funds card and its research line.</summary>
        const float LevelChipBottom = Margin + EconomyCardHeight + AboveEconomyGap;
        /// <summary>Bottom of the selection summary, stacked on the level chip.</summary>
        const float SelectionPanelBottom = LevelChipBottom + WV_AuthoringCampaignHUD.LevelChipHeight + StackGap;
        /// <summary>Bottom of the hint pill, above the command bar.</summary>
        const float HintBottom = Margin + BarHeight + 30f;

        static WV_AuthoringHUD() {
            // Deferred: asset operations are not allowed while the domain is still loading.
            EditorApplication.delayCall += RebuildIfStale;
        }

        [MenuItem("Ryan/War Valley/Rebuild HUD")]
        public static void RebuildHud() {
            // The HUD nests the shared command panels, so stale copies of those are rebuilt first.
            if (!CommandUIAuthoring.PrefabsCurrent())
                CommandUIAuthoring.RebuildAll();
            BuildHud();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("War Valley: rebuilt the commander HUD prefab.");
        }

        /// <summary>
        /// Rebuilds the HUD once per Editor session when the prefab predates the code that binds it.
        /// Skipped in batch mode and play mode, where assets must not change underneath a build or a
        /// running game, and never retried in a session that already tried.
        /// </summary>
        static void RebuildIfStale() {
            if (Application.isBatchMode
                || EditorApplication.isPlayingOrWillChangePlaymode
                || SessionState.GetBool(AutoRebuildSessionKey, false))
                return;

            var hud = AssetDatabase.LoadAssetAtPath<WV_HUD>(HudPath);
            if (hud != null && IsCurrent(hud) && CommandUIAuthoring.PrefabsCurrent())
                return;

            SessionState.SetBool(AutoRebuildSessionKey, true);
            Debug.Log("War Valley: the commander HUD prefab predates the current HUD code; rebuilding it.");
            RebuildHud();
        }

        /// <summary>True when every panel the current <see cref="WV_HUD"/> binds is present in the prefab.</summary>
        static bool IsCurrent(WV_HUD hud) {
            if (!HasReferences(hud, "structurePanel", "optionMenu", "commandMenu", "researchLabel",
                    "selectionHealthFill", "donateButton", "donatePanel", "researchButton", "sellButton",
                    "sellLabel", "troopRangeIndicator", "hintPanel", "healthBars", "waveDrama",
                    "doctrinePanel", "campaignCard", "retentionHud", "retentionSummary"))
                return false;
            SerializedProperty forces = new SerializedObject(hud).FindProperty("forceCounts");
            return forces != null && forces.arraySize == 4;
        }

        static bool HasReferences(Object target, params string[] fields) {
            var serialized = new SerializedObject(target);
            foreach (string field in fields) {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null || property.objectReferenceValue == null)
                    return false;
            }
            return true;
        }

        /// <summary>Adds the commander HUD controller to the start scene if it is not already there.</summary>
        [MenuItem("Ryan/War Valley/Wire Start Scene")]
        public static void WireStartScene() {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                StartScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try {
                GameObject host = null;
                foreach (GameObject rootObject in scene.GetRootGameObjects()) {
                    if (rootObject.name == "War Valley Command") {
                        host = rootObject;
                        break;
                    }
                }

                if (host == null) {
                    host = new GameObject("War Valley Command");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
                }

                WV_ClientController controller = Ensure<WV_ClientController>(host);
                Wire(controller, ("hudPrefab", AssetDatabase.LoadAssetAtPath<WV_HUD>(HudPath)),
                    ("battleFeedback.ruinScorch", AssetDatabase.LoadAssetAtPath<Material>(RuinScorchPath)),
                    ("battleFeedback.ruinRubble", war_valley.Editor.WV_MapAuthoring.RuinRubblePrefab()));

                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log("War Valley: start scene now hosts the commander HUD controller.");
            } finally {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>The burn mark the battlefield's wrecks sit on, reused under fallen buildings.</summary>
        const string RuinScorchPath = Root + "/Presentation/Materials/Wrecks/WV_Scorch.mat";

        static void BuildHud() => RebuildPrefab(HudPath, "WV_HUD", root => {
            var canvas = Ensure<Canvas>(root);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Below the shared topbar and menus so War Valley never covers chat or settings.
            canvas.sortingOrder = 2;
            var scaler = Ensure<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            Ensure<GraphicRaycaster>(root);
            var hud = Ensure<WV_HUD>(root);

            // First child, so the bars draw under every panel.
            BuildHealthBars(root.transform, hud);
            RectTransform selectionBox = BuildSelectionBox(root.transform);
            BuildEconomy(root.transform, hud);
            BuildSelectionSummary(root.transform, hud);
            BuildCommandBar(root.transform, hud);

            // The building panel docks bottom-right; the build/research menu stacks above it (the
            // HUD keeps the two from overlapping as the panel's height changes with its contents).
            SelectionInfoPanel structurePanel = Nest(
                AssetDatabase.LoadAssetAtPath<SelectionInfoPanel>(CommandUIAuthoring.SelectionPanelPath),
                root.transform, "StructurePanel");
            Anchor(structurePanel, Vector2.right, Vector2.right, Vector2.right, new Vector2(-Margin, Margin),
                new Vector2(CommandUIAuthoring.SelectionPanelWidth, 300f));
            structurePanel.gameObject.SetActive(false);
            EnlargeLabels(structurePanel.transform, "HealthLabel", HealthFigureSize);
            EnlargeLabels(root.transform, "Key", KeyBadgeSize);

            CommandOptionGrid optionMenu = Nest(
                AssetDatabase.LoadAssetAtPath<CommandOptionGrid>(CommandUIAuthoring.OptionPanelPath),
                root.transform, "BuildMenu");
            Anchor(optionMenu, Vector2.right, Vector2.right, Vector2.right, new Vector2(-Margin, Margin),
                new Vector2(CommandUIAuthoring.OptionPanelWidth, CommandUIAuthoring.OptionPanelHeight));
            optionMenu.gameObject.SetActive(false);

            // Donations open beside the funds card they spend from.
            FundsTransferPanel donatePanel = Nest(
                AssetDatabase.LoadAssetAtPath<FundsTransferPanel>(CommandUIAuthoring.TransferPanelPath),
                root.transform, "DonatePanel");
            Anchor(donatePanel, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(Margin + CardWidth + 12f, Margin), CommandUIAuthoring.TransferPanelSize);
            donatePanel.gameObject.SetActive(false);

            // One pill for alerts and notices, just above the order prompt. It sizes to the message,
            // and long messages end in an ellipsis rather than wrapping over the battlefield.
            RectTransform hintPill = UIKit.Pinned(root.transform, "Hint", new Vector2(0.5f, 0f),
                new Vector2(0f, HintBottom), new Vector2(400f, HintPillHeight));
            // Opaque, unlike the see-through HUD cards: an alert is read in a glance over a busy fight.
            UIKit.Rounded(hintPill, UIColorRole.SurfaceRaised, 18f);
            UIKit.Row(hintPill.gameObject, 8f, new RectOffset(12, 16, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(hintPill.gameObject, true, false);
            UIKit.Icon(hintPill, "campaign", 18f, UIColorRole.Warning);
            TextMeshProUGUI hint = UIKit.Text(hintPill, "HintLabel", string.Empty, UIText.Strong);
            hint.richText = true;
            UIKit.Size(hint, -1f, -1f, 0f).maxWidth = 1100f;
            hintPill.gameObject.SetActive(false);

            BuildWaveDrama(root.transform, hud);
            // Levels, challenges, the round summary, the doctrine hand and the campaign card.
            // The ability keys sit beside the economy card, in the gap before the toolbar.
            WV_AuthoringCampaignHUD.Build(root.transform, hud, Margin,
                doctrineBottom: HintBottom + HintPillHeight + StackGap, levelChipBottom: LevelChipBottom,
                abilityBarPosition: new Vector2(Margin + CardWidth + StackGap, Margin));
            UnifyKeyCaps(root.transform);
            DeepenGlass(root.transform);

            Wire(hud,
                ("donatePanel", donatePanel), ("selectionBox", selectionBox),
                ("structurePanel", structurePanel), ("optionMenu", optionMenu), ("hintLabel", hint),
                ("hintPanel", hintPill.gameObject),
                ("troopRangeIndicator", AssetDatabase.LoadAssetAtPath<WV_RangeIndicator>(
                    Root + "/Presentation/WV_AttackRange.prefab")));
            WireTroopIcons(hud);
            WireArrowOccluders(root.transform);
        });

        static readonly Color KeyCapFill = new(0f, 0f, 0f, 0.55f);
        static readonly Color KeyCapInk = new(1f, 1f, 1f, 0.92f);

        /// <summary>
        /// One shortcut style across the commander HUD: the shared kits each bring their own cap (a
        /// light chip on the level row, a dark corner chip on the toolbar), so every cap is repainted
        /// as the toolbar's dark chip with a white letter.
        /// </summary>
        static void UnifyKeyCaps(Transform root) {
            foreach (Image cap in root.GetComponentsInChildren<Image>(true)) {
                if (cap.name != "KeyCap")
                    continue;
                if (cap.TryGetComponent(out UIThemeColor capTheme))
                    Object.DestroyImmediate(capTheme);
                cap.color = KeyCapFill;
                foreach (TMP_Text letter in cap.GetComponentsInChildren<TMP_Text>(true)) {
                    if (letter.TryGetComponent(out UIThemeColor letterTheme))
                        Object.DestroyImmediate(letterTheme);
                    letter.color = KeyCapInk;
                }
            }
        }

        /// <summary>
        /// The shared kit's see-through backing (45%) lets the battlefield's bright marker rings and
        /// health bars show through the wallet and level cards, which read as markers drawn over the HUD.
        /// The commander HUD sits over a busy top-down field, so its glass uses the denser Surface backing.
        /// </summary>
        static void DeepenGlass(Transform root) {
            foreach (UIThemeColor paint in root.GetComponentsInChildren<UIThemeColor>(true)) {
                if (paint.Role != UIColorRole.Overlay)
                    continue;
                paint.Role = UIColorRole.Surface;
                paint.Apply();
            }
        }

        /// <summary>The panels the wave drama's approach arrows hide under rather than draw across.</summary>
        static readonly string[] ArrowOccluderPaths = {
            "DoctrinePanel/Hand", "DoctrinePanel/Pill", "Hint", "EconomyPanel", "AbilityBar",
            "StructurePanel", "BuildMenu", "CampaignCard"
        };

        /// <summary>
        /// Distance from a screen edge to a pinned approach arrow's centre: half the 64 px arrow plus a
        /// 16 px gap, so the arrow never clips the edge it points past.
        /// </summary>
        const float ArrowEdgeInset = 48f;
        /// <summary>Height of the top bar (menu, wallet, wave pill): top-edge arrows sit below it.</summary>
        const float TopBarHeight = 48f;

        static void WireArrowOccluders(Transform root) {
            var drama = root.GetComponentInChildren<WV_WaveDrama>(true);
            if (drama == null)
                return;
            // The arrows hug the real screen edges: the bottom one rides just above the command bar,
            // and any HUD piece in the way (doctrine pill, alerts, wallet) hides the arrow instead of
            // the arrow being pushed into the middle of the field.
            var margins = new SerializedObject(drama);
            margins.FindProperty("edgeMargin").floatValue = ArrowEdgeInset;
            margins.FindProperty("topMargin").floatValue = TopBarHeight + ArrowEdgeInset;
            margins.FindProperty("bottomMargin").floatValue = Margin + BarHeight + ArrowEdgeInset;
            margins.ApplyModifiedPropertiesWithoutUndo();
            var occluders = new System.Collections.Generic.List<Object>();
            foreach (string path in ArrowOccluderPaths) {
                Transform panel = FindDeep(root, path);
                if (panel != null)
                    occluders.Add(panel);
                else
                    Debug.LogWarning($"WV_AuthoringHUD: arrow occluder '{path}' not found.");
            }
            WireArray(drama, "arrowOccluders", occluders.ToArray());
        }

        /// <summary>Finds <paramref name="path"/> under <paramref name="root"/>, its first part at any depth.</summary>
        static Transform FindDeep(Transform root, string path) {
            string first = path.Split('/')[0];
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) {
                if (child.name != first)
                    continue;
                Transform found = path.Length == first.Length ? child : child.Find(path.Substring(first.Length + 1));
                if (found != null)
                    return found;
            }
            return null;
        }

        static void WireTroopIcons(WV_HUD hud) {
            var fallback = AssetDatabase.LoadAssetAtPath<Sprite>(TroopIconPath);

            var serialized = new SerializedObject(hud);
            SerializedProperty icons = serialized.FindProperty("troopIcons");
            WV_TroopKind[] kinds = WV_TroopCatalog.All.Select(profile => profile.Kind).ToArray();
            icons.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++) {
                SerializedProperty entry = icons.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("kind").intValue = (int)kinds[i];
                string path = $"{TroopIconFolder}/{WV_TroopCatalog.Get(kinds[i]).IconName}.png";
                var icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (icon == null)
                    Debug.LogWarning($"War Valley: no troop icon at {path} (run Rebake Icons); using the infantry icon.");
                entry.FindPropertyRelative("icon").objectReferenceValue = icon != null ? icon : fallback;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- Pieces -----------------------------------------------------------

        /// <summary>
        /// The layer of small overhead health bars, and the one bar it copies: a dark track, a fill
        /// recoloured at runtime by side, and a name line above it that only shows on hover.
        /// </summary>
        static void BuildHealthBars(Transform parent, WV_HUD hud) {
            GameObject layerObject = Node(parent, "HealthBars");
            Stretch(layerObject.transform, 0f);
            WV_HealthBarLayer layer = Ensure<WV_HealthBarLayer>(layerObject);

            GameObject template = Node(layerObject.transform, "HealthBarTemplate");
            var rect = (RectTransform)template.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(HealthBarWidth, HealthBarHeight);
            var group = template.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            Image track = Panel(template.transform, "Track", HealthBarTrack, rounded: false);
            track.raycastTarget = false;
            Stretch(track, 0f);
            Image fill = Fill(track.transform, "Fill", HealthFill);
            Stretch(fill, 1f);

            // The name plate: a solid rounded backing sized to the name at runtime, so a building's or a
            // boss's name reads over roofs, grass and smoke alike. It sits behind the name, above the bar.
            Image plate = Panel(template.transform, "Plate", NamePlateFill);
            plate.raycastTarget = false;
            Anchor(plate, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, NamePlateGap), new Vector2(80f, NamePlateHeight));
            plate.gameObject.SetActive(false);

            TextMeshProUGUI label = Label(template.transform, "Name", string.Empty, 13f, Ink, TextAlignmentOptions.Bottom, bold: true);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSharedMaterial = UIThemeAssets.ShadowMaterial(label.font);
            Anchor(label, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 3f), new Vector2(240f, 18f));
            label.gameObject.SetActive(false);

            WV_HealthBar bar = template.AddComponent<WV_HealthBar>();
            Wire(bar, ("fill", fill), ("nameLabel", label), ("plate", (RectTransform)plate.transform), ("group", group));
            template.SetActive(false);
            Wire(layer, ("template", bar));
            Wire(hud, ("healthBars", layer));
        }

        /// <summary>
        /// The wave staging: a centred banner for wave starts and round results, one arrow per
        /// approach, and an arrow to the flag for when it is under attack off screen.
        /// </summary>
        static void BuildWaveDrama(Transform parent, WV_HUD hud) {
            GameObject layerObject = Node(parent, "WaveDrama");
            Stretch(layerObject.transform, 0f);
            WV_WaveDrama drama = Ensure<WV_WaveDrama>(layerObject);

            var arrows = new Object[WV_WavePlan.ApproachCount];
            for (int i = 0; i < arrows.Length; i++) {
                string side = ((WV_Approach)i).ToString();
                arrows[i] = BuildArrow(layerObject.transform, $"Approach{side}", null, WaveArrowColor);
            }
            RectTransform flagArrow = BuildArrow(layerObject.transform, "FlagArrow", "FLAG", FlagArrowColor);

            // The flag alarm: a solid red pill under the top bar, a siren and the flag's health.
            Image alarm = Panel(layerObject.transform, "FlagAlarm", AlarmFill);
            alarm.raycastTarget = false;
            Anchor(alarm, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -AlarmTopOffset), new Vector2(AlarmWidth, AlarmHeight));
            Image alarmIcon = HudKit.Icon(alarm.transform, "siren", 26f, Color.white);
            alarmIcon.raycastTarget = false;
            PlaceTopLeft(alarmIcon, 14f, (AlarmHeight - 26f) * 0.5f, 26f, 26f);
            TextMeshProUGUI alarmLabel = Label(alarm.transform, "Label", "Flag 100%", 20f, Color.white,
                TextAlignmentOptions.MidlineLeft, bold: true);
            PlaceTopLeft(alarmLabel, 50f, 0f, AlarmWidth - 62f, AlarmHeight);
            alarm.gameObject.SetActive(false);

            // Hung from the top, under the top bar, so the middle of the field - and the flag - stays in
            // view while it shows. WV_WaveDrama keeps the arrows below it.
            // The kicker carries the round ("VETERAN · IRON STORM"); WV_WaveDrama writes and colours it.
            HudBanner banner = HudKit.Banner(layerObject.transform, "WaveBanner", new Vector2(0.5f, 1f),
                new Vector2(0f, -BannerTopOffset), BannerWidth, "crossed_swords", WaveAccent, BannerEmblemSize, kicker: "WAR VALLEY");
            if (banner.kicker != null) {
                banner.kicker.fontSize = 13f;
                banner.kicker.characterSpacing = 3f;
                banner.kicker.fontStyle = FontStyles.Bold;
            }
            // The kit's banner is sized for a full-screen announcement; War Valley's sits over a live
            // battle, so it is a compact card: tighter padding, a heading-sized title, no spacer.
            var bannerColumn = banner.GetComponent<VerticalLayoutGroup>();
            bannerColumn.padding = new RectOffset(20, 20, 12, 14);
            bannerColumn.spacing = 2f;
            banner.title.fontSize = BannerTitleSize;
            banner.subtitle.fontSize = 15f;
            Transform bannerGap = banner.transform.Find("Gap");
            if (bannerGap != null)
                Object.DestroyImmediate(bannerGap.gameObject);
            // The result's stars, as icons under the title that fill one by one.
            RectTransform starRow = UIKit.Node(banner.transform, "Stars");
            UIKit.Row(starRow.gameObject, 10f, new RectOffset(0, 0, 2, 2), TextAnchor.MiddleCenter, controlWidth: false, controlHeight: false);
            UIKit.Size(starRow, -1f, BannerStarSize + 4f);
            var bannerStars = new Object[WV_Campaign.MaxStars];
            for (int i = 0; i < bannerStars.Length; i++) {
                Image star = HudKit.Icon(starRow, "star", BannerStarSize, new Color(1f, 1f, 1f, 0.16f));
                bannerStars[i] = star;
            }
            starRow.SetSiblingIndex(banner.title.transform.GetSiblingIndex() + 1);
            starRow.gameObject.SetActive(false);

            WireArray(drama, "approachArrows", arrows);
            WireArray(drama, "bannerStars", bannerStars);
            Wire(drama, ("starRow", starRow.gameObject));
            Wire(drama, ("flagAlarm", alarm.gameObject), ("flagAlarmLabel", alarmLabel),
                ("flagRingMaterial", LoadRangeOutlineMaterial()));
            Wire(drama, ("banner", banner), ("flagArrow", flagArrow),
                ("waveIcon", HudKit.Icon("crossed_swords")), ("bossIcon", HudKit.Icon("warlord")),
                ("victoryIcon", HudKit.Icon("laurels_trophy")), ("defeatIcon", HudKit.Icon("tombstone")));

            Wire(hud, ("waveDrama", drama));
        }

        /// <summary>
        /// Raises the shared kit's smallest labels to a size that reads at the commander's distance:
        /// the health figure on the building panel and the hotkey badges on the command bar.
        /// </summary>
        static void EnlargeLabels(Transform root, string labelName, float size) {
            foreach (TextMeshProUGUI label in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                if (label.name != labelName)
                    continue;
                label.fontSize = size;
                label.color = new Color(label.color.r, label.color.g, label.color.b, 1f);
            }
        }

        /// <summary>The attack-range outline's line material: unlit and tinted by vertex colour, as the ring needs.</summary>
        static Material LoadRangeOutlineMaterial() {
            var indicator = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Presentation/WV_AttackRange.prefab");
            LineRenderer line = indicator != null ? indicator.GetComponentInChildren<LineRenderer>(true) : null;
            if (line == null)
                Debug.LogWarning("War Valley: no attack-range outline to borrow a material from; the flag alarm ring is off.");
            return line != null ? line.sharedMaterial : null;
        }

        /// <summary>
        /// One edge arrow: a container placed in screen pixels from the bottom-left, whose first child
        /// is the arrow glyph the runtime rotates, with an upright caption under it.
        /// </summary>
        static RectTransform BuildArrow(Transform parent, string name, string caption, Color color) {
            var container = (RectTransform)Node(parent, name).transform;
            container.anchorMin = container.anchorMax = Vector2.zero;
            container.pivot = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(ArrowSize, ArrowSize);

            Image glyph = HudKit.Icon(container, "navigation", ArrowSize, color);
            glyph.name = "Arrow";
            glyph.raycastTarget = false;
            glyph.transform.SetAsFirstSibling();
            Anchor(glyph, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(ArrowSize, ArrowSize));

            // The approach arrows go uncaptioned: the camera is not north-up, so a compass word beside
            // an arrow pointing elsewhere on screen only confused. The arrow itself says where.
            if (!string.IsNullOrEmpty(caption)) {
                TextMeshProUGUI label = Label(container, "Caption", caption, ArrowCaptionSize, color, TextAlignmentOptions.Top, bold: true);
                label.fontSharedMaterial = UIThemeAssets.ShadowMaterial(label.font);
                Anchor(label, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -2f), new Vector2(140f, ArrowCaptionSize + 6f));
            }

            container.gameObject.SetActive(false);
            return container;
        }

        /// <summary>
        /// Anchored to the bottom-left with a bottom-left pivot, so the controller can drive it
        /// straight from screen pixels.
        /// </summary>
        static RectTransform BuildSelectionBox(Transform parent) {
            Image box = Panel(parent, "SelectionBox", BoxFill, rounded: false);
            box.raycastTarget = false;
            RectTransform rect = Rect(box);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            Border(box, BoxEdge, 1.5f);
            box.gameObject.SetActive(false);
            return rect;
        }

        /// <summary>
        /// Funds in the bottom-left corner: the balance beside a coin, income under it, the four force
        /// limits as icon-and-count pairs, and Donate and Research as icon buttons in the corner.
        /// </summary>
        static void BuildEconomy(Transform parent, WV_HUD hud) {
            Image panel = Panel(parent, "EconomyPanel", Glass);
            Anchor(panel, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(Margin, Margin),
                new Vector2(CardWidth, EconomyCardHeight));
            Round(panel, withShadow: true);

            // Funds are green; gold belongs to the persistent coins in the top bar and the shop.
            Image coin = Icon(panel.transform, "Coin", "paid", Funds);
            PlaceTopLeft(coin, 14f, 14f, 26f, 26f);
            TextMeshProUGUI funds = Label(panel.transform, "FundsLabel", "0", 28f, Funds, bold: true);
            PlaceTopLeft(funds, 46f, 10f, 160f, 34f);

            Image trend = Icon(panel.transform, "IncomeIcon", "trending_up", Muted);
            PlaceTopLeft(trend, 16f, 50f, 16f, 16f);
            TextMeshProUGUI income = Label(panel.transform, "IncomeLabel", "0/min", 14f, Muted);
            PlaceTopLeft(income, 38f, 48f, 160f, 20f);

            Button donate = IconButton(panel.transform, "DonateButton", "volunteer_activism", null, null, ButtonFill, out _);
            PlaceTopLeft(donate, CardWidth - 84f, 12f, 34f, 34f);
            Hover(donate, "Donate");
            Button research = IconButton(panel.transform, "ResearchButton", "science", null, null, ButtonFill, out _);
            PlaceTopLeft(research, CardWidth - 46f, 12f, 34f, 34f);
            Hover(research, "Research");

            Image divider = Panel(panel.transform, "Divider", Divider, rounded: false);
            divider.raycastTarget = false;
            PlaceTopLeft(divider, 14f, 76f, CardWidth - 28f, 1f);

            string[] forceIcons = { "person", "local_shipping", "flight", "domain" };
            string[] forceTips = { "Troops", "Vehicles", "Aircraft", "Buildings" };
            var counts = new TextMeshProUGUI[forceIcons.Length];
            float slot = (CardWidth - 28f) / forceIcons.Length;
            for (int i = 0; i < forceIcons.Length; i++) {
                float x = 14f + i * slot;
                Image icon = Icon(panel.transform, $"Force{i}Icon", forceIcons[i], Muted);
                PlaceTopLeft(icon, x, 88f, 16f, 16f);
                counts[i] = Label(panel.transform, $"Force{i}Count", "0/0", 13f, Ink);
                PlaceTopLeft(counts[i], x + 20f, 86f, slot - 22f, 20f);
            }

            // Research in progress sits just above the card, so the card itself never changes size.
            TextMeshProUGUI researchLabel = Label(parent, "ResearchLabel", string.Empty, 13f, Warning);
            Anchor(researchLabel, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(Margin + 4f, Margin + EconomyCardHeight + 4f), new Vector2(CardWidth, 18f));

            Wire(hud, ("fundsLabel", funds), ("incomeLabel", income), ("researchLabel", researchLabel),
                ("donateButton", donate), ("researchButton", research));
            WireArray(hud, "forceCounts", counts);
            for (int i = 0; i < forceTips.Length; i++)
                Hover(counts[i], forceTips[i]);
        }

        /// <summary>
        /// The unit and troop selection summary, stacked above the funds card: what is selected, its
        /// combined health as a bar, and Sell. It only shows while something is selected.
        /// </summary>
        static void BuildSelectionSummary(Transform parent, WV_HUD hud) {
            Image panel = Panel(parent, "SelectionPanel", Glass);
            Anchor(panel, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(Margin, SelectionPanelBottom), new Vector2(CardWidth, SelectionPanelHeight));
            Round(panel, withShadow: false);

            TextMeshProUGUI label = Label(panel.transform, "SelectionLabel", string.Empty, 15f, Ink, TextAlignmentOptions.TopLeft);
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.Normal;
            Stretch(label, 14f, 14f, 12f, 60f);

            Image track = Panel(panel.transform, "HealthTrack", Track, rounded: false);
            track.raycastTarget = false;
            BottomBand(track, 50f, 4f, 14f, 14f);
            Image health = Fill(track.transform, "HealthFill", HealthFill);
            Stretch(health, 0f);

            Button sell = Button(panel.transform, "Sell", "Sell", SellFill, 14f, out TextMeshProUGUI sellLabel);
            BottomBand(sell, 12f, 30f, 14f, 14f);
            Stretch(sellLabel, 30f, 8f, 0f, 0f);
            Image sellIcon = Icon(sell.transform, "Icon", "sell", Ink);
            Anchor(sellIcon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(16f, 16f));
            Hover(sell, "Sell  ·  Del");

            panel.gameObject.SetActive(false);
            Wire(hud, ("selectionLabel", label), ("selectionHealthFill", health), ("selectionPanel", panel.gameObject),
                ("sellButton", sell), ("sellLabel", sellLabel));
            // The HUD repaints Sell from these at runtime, so they must match the authored fill.
            var tints = new SerializedObject(hud);
            tints.FindProperty("sellTint").colorValue = SellFill;
            tints.FindProperty("sellConfirmTint").colorValue = SellConfirmFill;
            tints.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// One bar of icon buttons along the bottom: orders, then whole-army selection, then the four
        /// control groups. Icons and key badges only; the name lives in the hover tooltip, so the bar
        /// carries no words. The order prompt sits just above the bar.
        /// </summary>
        static void BuildCommandBar(Transform parent, WV_HUD hud) {
            (string icon, string key, string tip)[] orders = {
                ("near_me", "V", "Advance"),
                ("gps_fixed", "T", "Attack"),
                ("shield", "H", "Hold"),
                ("block", "X", "Stop"),
                ("ac_unit", "F", "Freeze")
            };
            (string icon, string key, string tip)[] selects = {
                ("groups", "Z", "All units"),
                ("local_shipping", "U", "Vehicles"),
                ("person", "I", "Troops"),
                ("deselect", "C", "Deselect")
            };
            const int groupCount = 4;

            float width = Pad * 2f
                + orders.Length * ButtonSize + (orders.Length - 1) * Gap + SectionGap
                + selects.Length * ButtonSize + (selects.Length - 1) * Gap + SectionGap
                + groupCount * GroupWidth + (groupCount - 1) * Gap;

            Image bar = Panel(parent, "CommandPanel", Glass);
            Anchor(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, Margin), new Vector2(width, BarHeight));
            Round(bar, withShadow: true);

            float x = Pad;
            float y = (BarHeight - ButtonSize) * 0.5f;
            var orderButtons = new Button[orders.Length];
            for (int i = 0; i < orders.Length; i++) {
                orderButtons[i] = IconButton(bar.transform, $"Order{i}", orders[i].icon, null,
                    orders[i].key, ButtonFill, out _, i == 4 ? FreezeIcon : (Color?)null);
                PlaceTopLeft(orderButtons[i], x, y, ButtonSize, ButtonSize);
                Hover(orderButtons[i], orders[i].tip);
                x += ButtonSize + Gap;
            }
            x = SectionDivider(bar.transform, "Divider0", x - Gap);

            var selectButtons = new Button[selects.Length];
            for (int i = 0; i < selects.Length; i++) {
                selectButtons[i] = IconButton(bar.transform, $"Select{i}", selects[i].icon, null,
                    selects[i].key, ButtonFill, out _);
                PlaceTopLeft(selectButtons[i], x, y, ButtonSize, ButtonSize);
                Hover(selectButtons[i], selects[i].tip);
                x += ButtonSize + Gap;
            }
            x = SectionDivider(bar.transform, "Divider1", x - Gap);

            // Each group is a full-height recall tile named by its key, with a small "+" chip in its
            // top-right corner that saves the selection into it (an empty strip under the tile read as
            // a rendering glitch).
            var recalls = new Button[groupCount];
            var sets = new Button[groupCount];
            for (int i = 0; i < groupCount; i++) {
                recalls[i] = Button(bar.transform, $"Group{i + 1}", $"F{i + 1}", ButtonFill, 16f, out _);
                PlaceTopLeft(recalls[i], x, y, GroupWidth, ButtonSize);
                Hover(recalls[i], $"Group {i + 1}");
                // The "+" wears the key-cap chip in the same bottom-right corner as every toolbar key,
                // so it reads as part of the tile's kit rather than a stray glyph.
                sets[i] = Button(bar.transform, $"SetGroup{i + 1}", "+", KeyCapFill, 13f, out TextMeshProUGUI setLabel);
                setLabel.color = KeyCapInk;
                Stretch(setLabel, 0f);
                PlaceTopLeft(sets[i], x + GroupWidth - SetChipSize - 3f, y + ButtonSize - SetChipSize - 3f, SetChipSize, SetChipSize);
                Hover(sets[i], $"Save group {i + 1}  ·  Ctrl+F{i + 1}");
                x += GroupWidth + Gap;
            }

            // What the armed order is waiting for, centred just above the bar.
            TextMeshProUGUI status = Label(parent, "Status", string.Empty, 14f, Muted, TextAlignmentOptions.Bottom);
            Anchor(status, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, Margin + BarHeight + 6f), new Vector2(width, 20f));

            WV_CommandMenu menu = Ensure<WV_CommandMenu>(bar.gameObject);
            Wire(menu,
                ("moveButton", orderButtons[0]), ("attackButton", orderButtons[1]),
                ("holdButton", orderButtons[2]), ("stopButton", orderButtons[3]), ("freezeButton", orderButtons[4]),
                ("selectAllButton", selectButtons[0]), ("selectUnitsButton", selectButtons[1]),
                ("selectTroopsButton", selectButtons[2]), ("clearButton", selectButtons[3]),
                ("statusText", status));
            WireArray(menu, "groupButtons", recalls);
            WireArray(menu, "setGroupButtons", sets);
            Wire(hud, ("commandPanel", bar.gameObject), ("commandMenu", menu));
        }

        /// <summary>A hairline between two groups of buttons; returns where the next group starts.</summary>
        static float SectionDivider(Transform bar, string name, float afterX) {
            Image line = Panel(bar, name, Divider, rounded: false);
            line.raycastTarget = false;
            float lineX = afterX + (SectionGap - 1f) * 0.5f;
            PlaceTopLeft(line, lineX, 16f, 1f, BarHeight - 32f);
            return afterX + SectionGap;
        }

        /// <summary>
        /// Gives a generated panel the theme's corner radius and, for panels that are always on screen,
        /// a soft shadow behind it (a sibling, so it would outlive a panel that hides itself).
        /// </summary>
        static void Round(Image panel, bool withShadow) {
            panel.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / PanelRadius;
            if (withShadow)
                UIKit.Shadow(panel.rectTransform, 24f, 6f, 0.35f);
        }

        /// <summary>Places a child by its top-left corner, in pixels from the parent's top-left.</summary>
        static void PlaceTopLeft(Component target, float x, float y, float width, float height) =>
            Anchor(target, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y),
                new Vector2(width, height));
    }
}
