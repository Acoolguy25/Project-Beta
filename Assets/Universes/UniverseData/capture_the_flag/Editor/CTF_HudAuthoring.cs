using UnityEditor;
using UnityEngine;
#if !UNITY_SERVER
using RyanAssets.Cameras;
using RyanAssets.Retention.Client;
using RyanAssets.Retention.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine.UI;
using Universes.UniverseData.capture_the_flag.Client;
#endif

namespace Universes.UniverseData.capture_the_flag.Editor {
    /// <summary>
    /// Generates FlagWarsHUD from the shared HudKit: scoreboard and flag chips, team card, objective
    /// pill, flag toasts and banners, edge-of-screen waypoints, hit marker, kill feed and respawn card,
    /// the loadout card (G/H), the medal popup, the tactical minimap (CTF_MinimapAuthoring), and the shared retention HUD (level chip, challenges,
    /// toasts, match summary) nested and placed for this layout. The prefab carries
    /// <see cref="CTF_ClientController"/>, <see cref="CTF_CombatFeedback"/>, <see cref="CTF_GunFeel"/>,
    /// <see cref="CTF_LoadoutHud"/> and <see cref="CTF_MedalFeed"/>. Client Editor only; the server clone
    /// keeps the existing prefab.
    /// </summary>
    internal static class CTF_HudAuthoring {
        /// <summary>
        /// Top of the scoreboard: under the shared top bar's status pill and the health pill it shows
        /// below that while you are hurt (60 to 92 px from the top).
        /// </summary>
        const float BoardTop = -100f;
        const float BoardHeight = 64f, ChipGap = 6f;
        /// <summary>Crosshair, in pixels: tick length and thickness, gap from the centre, cooldown ring size.</summary>
        const float TickLength = 9f, TickWidth = 2f, TickGap = 6f, DotSize = 3f, RingSize = 34f, OverchargeRingSize = 52f;
        const string RingTexture = "CrosshairRing";
        /// <summary>The respawn card: just the count, the killer and two short lines.</summary>
        const float RespawnCardWidth = 300f;
        /// <summary>The results shot: degrees per second it circles the stand (0 holds still), and metres above the stand it looks at.</summary>
        const float ResultsShotOrbitSpeed = 0f, ResultsShotLookHeight = 8.5f;
        /// <summary>
        /// The in-play capture banner hangs this far (pixels) below the flag chips under the score bar, so they read as
        /// separate blocks; it is a compact card (small emblem, tight padding, a smaller white title).
        /// </summary>
        const float CaptureBannerGap = 16f, CaptureBannerWidth = 340f, CaptureBannerEmblem = 30f, CaptureBannerTitleSize = 30f;
        static readonly RectOffset CaptureBannerPadding = new(28, 28, 14, 16);
        /// <summary>Pixels between the capture banner's emblem, title and subtitle.</summary>
        const float CaptureBannerSpacing = 2f;
        /// <summary>The banners' authored accent (Show recolours it per message).</summary>
        static readonly Color BannerGold = new(1f, 0.79f, 0.24f);
        /// <summary>Starting height of the respawn card; it fits its lines from there.</summary>
        const float RespawnCardHeight = 120f;
        /// <summary>Share of the theme scrim drawn over the world at the result.</summary>
        const float ResultsScrimOpacity = 1f;
        /// <summary>
        /// Lower third, in the objective pill's place (the pill hides while you are dead): the death camera keeps
        /// your body in the middle, so the card stays clear of it.
        /// </summary>
        static readonly Vector2 RespawnCardAnchor = new(0.5f, 0.13f);
        internal const string PrefabPath = CTF_Authoring.Root + "/Prefabs/FlagWarsHUD.prefab";
        const string KitBeamPath = "Packages/com.ryan.gameframework/Runtime/GameFeel/Generated/Prefabs/FxBeaconBeam.prefab";
        /// <summary>How far the beam's motes may lean out of the column while they rise.</summary>
        const float MoteSpreadDegrees = 6f;
        /// <summary>
        /// Bottom-left stack, in pixels from the bottom: one team-and-loadout card (shield, G gun, H perk),
        /// the level chip above it. Kept low so the match summary card, which hangs below the chat lines,
        /// ends above the level chip. The shield shares the loadout card: three stacked pills read as clutter.
        /// </summary>
        const float StackLeft = 20f, TeamCardBottom = 90f, CardHeight = 64f, StackGap = 12f;
        const float LevelChipBottom = TeamCardBottom + CardHeight + StackGap;
        /// <summary>Room under the top bar for the chat's two resting lines, above the match summary card.</summary>
        const float ChatLinesClearance = 64f;
        /// <summary>The retention kit's level chip height (RetentionHudAuthoring.ChipHeight) plus a gap, for the challenges panel and the summary card above it.</summary>
        const float LevelChipClearance = 58f;

#if !UNITY_SERVER
        /// <summary>
        /// The capture banner: top-anchored just under the score bar, with a white title so "FLAG LOST" in the scoring
        /// team's colour does not read as good news; the stripe and emblem carry the team colour.
        /// </summary>
        static HudBanner BuildCaptureBanner(RectTransform root) {
            // Below the flag chips' row ("Bolt has it"), so a flag taken while it shows does not slide under it.
            float top = BoardTop - BoardHeight - ChipGap - FlagChipHeight - CaptureBannerGap;
            HudBanner banner = HudKit.Banner(root, "CaptureBanner", new Vector2(0.5f, 1f), new Vector2(0f, top), CaptureBannerWidth, "flying_flag",
                BannerGold, CaptureBannerEmblem);
            banner.titleAccent = 0f;
            banner.title.fontSize = CaptureBannerTitleSize;
            var column = banner.GetComponent<VerticalLayoutGroup>();
            column.padding = CaptureBannerPadding;
            column.spacing = CaptureBannerSpacing;
            return banner;
        }
#endif

        public static GameObject Build() {
#if UNITY_SERVER
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            RectTransform root = HudKit.Canvas("FlagWarsHUD", 30);
            var hud = root.gameObject.AddComponent<CTF_ClientController>();
            hud.flagIcon = HudKit.Icon("flying_flag");
            hud.homeIcon = HudKit.Icon("home");
            hud.carriedIcon = HudKit.Icon("run");
            hud.droppedIcon = HudKit.Icon("place");
            hud.defendIcon = HudKit.Icon("templar_shield");
            hud.victoryIcon = HudKit.Icon("laurels_trophy");
            hud.defeatIcon = HudKit.Icon("tombstone");
            hud.speedIcon = HudKit.Icon("bolt");
            hud.radarIcon = HudKit.Icon(CTF_Authoring.PowerUpIcon(CTF_PowerUpKind.Radar));
            hud.healthIcon = HudKit.Icon(CTF_Authoring.PowerUpIcon(CTF_PowerUpKind.Health));
            hud.overchargeIcon = HudKit.Icon(CTF_Authoring.PowerUpIcon(CTF_PowerUpKind.Overcharge));
            hud.beacons.beamPrefab = BuildFlagBeam();

            // Waypoints first so every card draws over them.
            hud.waypoints = BuildWaypoints(root);
            // At the result the world dims behind the banner, board and XP card (the cards
            // floated over whatever prop the camera happened to face).
            RectTransform scrim = UIKit.Fill(root, "ResultsScrim");
            UIKit.Rounded(scrim, UIColorRole.Scrim, 0f, ResultsScrimOpacity, raycast: false);
            hud.resultsScrim = HudKit.Popup(scrim, false);
            // The shot over the winners' base behind the result cards: held still and looking low enough that the
            // stand's ring stays in frame under the cards (a slow orbit swung walls in and cut the ring off).
            hud.resultsShot = hud.GetComponent<ShowcaseCamera>();
            if (hud.resultsShot == null) hud.resultsShot = hud.gameObject.AddComponent<ShowcaseCamera>();
            SerializedFields.Set(hud.resultsShot, "orbitSpeed", ResultsShotOrbitSpeed);
            SerializedFields.Set(hud.resultsShot, "lookHeight", ResultsShotLookHeight);
            BuildScoreboard(root, hud);
            BuildObjective(root, hud);

            // Flag toasts on the right, below the kit's toasts (top right, under the player list).
            hud.toasts = HudKit.ToastFeed(root, "Feed", new Vector2(1f, FlagFeedHeight), new Vector2(-20f, 0f), 420f, solidRows: true);
            hud.toasts.maxVisible = FlagFeedRows;
            // The big banner is for the result (and its MVP line); a capture during play gets the compact one under
            // the score bar.
            hud.banner = HudKit.Banner(root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0f, ResultBannerY), RosterWidth, "flying_flag", BannerGold, 84f);
            hud.captureBanner = BuildCaptureBanner(root);

            var gunFeel = root.gameObject.AddComponent<CTF_GunFeel>();
            // Each gun's held model, sound, tracer and flash, and its name on the hotbar (every gun was the pistol).
            gunFeel.looks = CTF_GunAuthoring.AddTo(root.gameObject);
            var combat = BuildCombat(root, gunFeel);
            BuildLoadoutCard(root, hud);
            // A gun or perk picked while dead says so on the card ("Next life"), not over the respawn count.
            root.GetComponent<CTF_LoadoutHud>().quietWhileShown = combat.respawnCard;
            BuildMedals(root, hud.toasts);
            hud.rosterBoard = BuildRosterBoard(root);
            // At the result the board hangs under the banner, one centred column of the same width.
            hud.rosterBoard.stackUnder = (RectTransform)hud.banner.transform;
            BuildCareerCard(root);
            // The tactical map shares the left column with the challenges panel (J), and steps aside for it.
            hud.minimap = CTF_MinimapAuthoring.Build(root, hud, new Vector2(StackLeft, LevelChipBottom + LevelChipClearance));
            combat.hud = hud;
            combat.waypoints = hud.waypoints;
            // Edge markers never sit on the right-hand feeds (a flag marker hid a kill feed line).
            hud.waypoints.keepClear = new[] { (RectTransform)combat.killFeed.transform, (RectTransform)hud.toasts.transform };
            // Never draw the inside of a robot the camera ends up in.
            root.gameObject.AddComponent<CTF_NearCameraHider>();
            // One right-hand column: the kill feed follows the flag toasts' last line.
            var feeds = root.gameObject.AddComponent<CTF_FeedStack>();
            feeds.upper = (RectTransform)hud.toasts.transform;
            feeds.lower = (RectTransform)combat.killFeed.transform;
            hud.waypoints.topMargin = WaypointTopMargin;
            NestRetention(root);
            // At the result the XP summary's top lines up with the banner's (one row, not two heights).
            root.gameObject.AddComponent<CTF_ResultRow>().banner = (RectTransform)hud.banner.transform;
            hud.shop = RyanAssets.Shop.Editor.ShopPanelAuthoring.AddTo(root, CTF_ShopCatalog.Catalog);
            // The kit's bottom-left default sat on the loadout card; bottom right, over the ammo card, is free.
            hud.shop.SetOpenButtonPlacement(ShopButtonAnchor, ShopButtonOffset);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hud.shop);
            return CTF_Authoring.Kit.Save(root.gameObject, "", "FlagWarsHUD");
#endif
        }

#if !UNITY_SERVER
        static readonly Vector2 ShopButtonAnchor = new(1f, 0f), ShopButtonOffset = new(-16f, 124f);

        /// <summary>Waypoints stay below the scoreboard, its flag chips and the bots chip (share of the screen height).</summary>
        const float WaypointTopMargin = 0.3f;
        /// <summary>
        /// The right column's feeds, as anchors (share of the screen height from the bottom): the flag toasts
        /// start below a full stack of the kit's toasts (four, as when several unlocks reveal at once; at 0.58
        /// the fourth covered a flag toast), and the kill feed starts below four flag toasts.
        /// </summary>
        const float FlagFeedHeight = 0.5f, KillFeedHeight = 0.31f;
        /// <summary>Rows each right-hand feed shows at once: five in all, so the column never runs down the screen.</summary>
        const int FlagFeedRows = 2, KillFeedRows = 3;

        // ---------------------------------------------------------------- retention kit
        /// <summary>
        /// The shared retention HUD, nested and placed: the level chip tops the bottom-left stack (team
        /// card, loadout card, level), the challenges panel (J) grows up from just above it, and the match
        /// summary card hangs from under the top bar. The toasts keep the kit's place
        /// (top right, under the top bar), clear of the flag toasts and kill feed lower on the right.
        /// </summary>
        static void NestRetention(RectTransform root) {
            RetentionHud kit = RetentionHudAuthoring.AddTo(root);
            kit.SetPlacement(RetentionHudPart.LevelChip, new RetentionPlacement(Vector2.zero, new Vector2(StackLeft, LevelChipBottom)));
            var aboveStack = new RetentionPlacement(Vector2.zero, new Vector2(StackLeft, LevelChipBottom + LevelChipClearance));
            kit.SetPlacement(RetentionHudPart.ChallengesPanel, aboveStack);
            // The card hangs from under the top bar and the chat's resting lines (it grows down), so a long card
            // never covers the bar's buttons (grown up from the stack, a full card reached the
            // menu and gold) and the kit's "account level" chat line stays readable above it.
            kit.SetPlacement(RetentionHudPart.SummaryCard, new RetentionPlacement(new Vector2(0f, 1f),
                new Vector2(StackLeft, -(UIKit.Theme.screenMargin + UIKit.Theme.topbarHeight + ChatLinesClearance))));
        }

        // ---------------------------------------------------------------- roster board
        /// <summary>
        /// The full board (Tab, and at the result): both teams side by side with every player and bot,
        /// under the result banner and above the hotbar. It hangs from its top edge and fits its rows, so a
        /// short roster leaves no empty card below it.
        /// </summary>
        /// <summary>Board top below the screen centre when Tab opens it in play; at the result it hangs under the banner (CTF_RosterBoard.stackUnder).</summary>
        const float RosterBoardTop = -121f;

        /// <summary>The roster board's width (two columns, the gap and padding), which the result banner above it shares.</summary>
        const float RosterWidth = 2f * 296f + 24f + 40f;
        /// <summary>The result banner's centre above the screen centre; the board hangs under it at the result.</summary>
        const float ResultBannerY = 170f;

        /// <summary>Roster columns, in canvas units: one team's width, its row height and the stat columns' widths.</summary>
        const float RosterColumnWidth = 296f, RosterRowHeight = 30f, RosterFlagsWidth = 52f, RosterStatWidth = 40f;
        /// <summary>Row slots per team: a full 8-a-side match with no fold.</summary>
        const int RosterSlots = 8;

        static CTF_RosterBoard BuildRosterBoard(RectTransform root) {
            var view = root.gameObject.AddComponent<CTF_RosterBoard>();
            RectTransform card = HudKit.Card(root, "RosterBoard", new Vector2(0.5f, 0.5f), new Vector2(0f, RosterBoardTop), new Vector2(RosterWidth, 228f));
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, RosterBoardTop);
            UIKit.Row(card.gameObject, 24f, new RectOffset(20, 20, 16, 18), TextAnchor.UpperCenter);
            UIKit.FitContent(card.gameObject, false, true);
            RosterColumn(card, CTF_Team.Red, out view.redHeader, out view.redRows, out view.redMore);
            RosterColumn(card, CTF_Team.Blue, out view.blueHeader, out view.blueRows, out view.blueMore);
            view.board = card.GetComponent<HudPopup>();
            UITheme theme = UIKit.Theme;
            view.look = new CTF_RosterBoard.Look {
                text = theme.textPrimary, highlight = new Color(1f, 0.85f, 0.3f),
                ownRow = new Color(1f, 0.85f, 0.3f, 0.14f), stripe = new Color(1f, 1f, 1f, 0.045f),
            };
            return view;
        }

        /// <summary>One team: "RED" and the score, the column captions, then a slot per player (rows, not one text block).</summary>
        static void RosterColumn(RectTransform card, CTF_Team team, out TMP_Text score, out CTF_BoardRow[] rows, out TMP_Text more) {
            RectTransform column = UIKit.Node(card, CTF_Rules.Name(team));
            UIKit.Size(column, RosterColumnWidth);
            UIKit.Column(column.gameObject, 2f, null, TextAnchor.UpperLeft);

            RectTransform header = UIKit.Node(column, "Header");
            UIKit.Size(header, RosterColumnWidth, 34f);
            UIKit.Row(header.gameObject, 8f, new RectOffset(10, 10, 0, 0), TextAnchor.MiddleLeft);
            HudKit.Icon(header, "flying_flag", 20f, CTF_Rules.Color(team));
            TMP_Text name = UIKit.Text(header, "Team", CTF_Rules.Name(team), UIText.Title);
            name.color = CTF_Rules.Color(team);
            Object.DestroyImmediate(name.GetComponent<UIThemeColor>());
            UIKit.Size(name, -1f, -1f, 1f);
            score = UIKit.Text(header, "Score", "0", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
            score.fontSize = 22f;

            RectTransform captions = RosterLine(column, "Captions", 22f, out _);
            RosterCell(captions, "Player", "Player", -1f, UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineLeft);
            RosterCell(captions, "Flags", "Flags", RosterFlagsWidth, UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);
            RosterCell(captions, "Kills", "K", RosterStatWidth, UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);
            RosterCell(captions, "Deaths", "D", RosterStatWidth, UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);

            rows = new CTF_BoardRow[RosterSlots];
            for (int i = 0; i < RosterSlots; i++) {
                RectTransform line = RosterLine(column, "Row" + (i + 1), RosterRowHeight, out Image background);
                var row = line.gameObject.AddComponent<CTF_BoardRow>();
                row.background = background;
                row.nameLabel = RosterCell(line, "Name", "Player", -1f, UIText.Body, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
                row.flags = RosterCell(line, "Flags", "0", RosterFlagsWidth, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
                row.kills = RosterCell(line, "Kills", "0", RosterStatWidth, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
                row.deaths = RosterCell(line, "Deaths", "0", RosterStatWidth, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
                rows[i] = row;
                line.gameObject.SetActive(false);
            }
            more = UIKit.Text(column, "More", "+1 more", UIText.Small, UIColorRole.TextMuted);
            more.margin = new Vector4(10f, 4f, 0f, 0f);
            more.gameObject.SetActive(false);
        }

        /// <summary>A roster line: fixed height, the columns' horizontal padding, and a rounded backing the row colours itself.</summary>
        static RectTransform RosterLine(RectTransform column, string name, float height, out Image background) {
            RectTransform line = UIKit.Node(column, name);
            UIKit.Size(line, RosterColumnWidth, height);
            background = UIKit.Rounded(line, UIColorRole.SurfaceInset, 6f, raycast: false);
            Object.DestroyImmediate(background.GetComponent<UIThemeColor>());
            background.color = Color.clear;
            UIKit.Row(line.gameObject, 0f, new RectOffset(10, 10, 0, 0), TextAnchor.MiddleLeft);
            return line;
        }

        /// <summary>A cell: fixed width (right-aligned numbers line up down the column), or the flexible name column (width -1).</summary>
        static TMP_Text RosterCell(RectTransform line, string name, string text, float width, UIText style, UIColorRole role, TextAlignmentOptions align) {
            TMP_Text cell = UIKit.Text(line, name, text, style, role, align);
            if (width > 0f) UIKit.Size(cell, width);
            else UIKit.Size(cell, -1f, -1f, 1f);
            if (style == UIText.Caption) cell.characterSpacing = 1f;
            return cell;
        }

        // ---------------------------------------------------------------- career card
        /// <summary>The kit's challenges panel width (RetentionHudAuthoring.PanelWidth): the career card sits just right of it.</summary>
        const float ChallengesPanelWidth = 420f, CareerGap = 12f, CareerWidth = 360f;
        /// <summary>Goal rows: the label takes what is left after the bar and the count ("Machine Pistol mastery" fits whole).</summary>
        const float GoalRowHeight = 26f, GoalBarWidth = 56f, GoalBarHeight = 6f, GoalValueWidth = 60f;

        /// <summary>
        /// Standing goals beside the challenges panel (J), its top level with the panel's (CTF_CareerCard lines
        /// it up at runtime) and in the panel's colours, so the two read as one pair: one row per goal with a
        /// slim bar and its count in a right-aligned column.
        /// </summary>
        static void BuildCareerCard(RectTransform root) {
            var view = root.gameObject.AddComponent<CTF_CareerCard>();
            RectTransform card = HudKit.Card(root, "CareerCard", Vector2.zero,
                new Vector2(StackLeft + ChallengesPanelWidth + CareerGap, LevelChipBottom + LevelChipClearance), new Vector2(CareerWidth, 200f));
            card.pivot = new Vector2(0f, 1f);
            UIKit.Column(card.gameObject, 4f, new RectOffset(20, 20, 18, 18), TextAnchor.UpperLeft);
            UIKit.FitContent(card.gameObject, false, true);
            UITheme theme = UIKit.Theme;
            view.barColor = theme.success;
            view.textColor = theme.textPrimary;
            HudKit.AccentStripe(card, theme.success);
            RectTransform title = UIKit.Node(card, "Header");
            UIKit.Row(title.gameObject, 8f, null, TextAnchor.MiddleLeft);
            HudKit.Icon(title, "military_tech", 24f, theme.success);
            UIKit.Text(title, "Title", "Career goals", UIText.Title);
            view.header = UIKit.Text(card, "Summary", "", UIText.Small, UIColorRole.TextSecondary);
            view.header.margin = new Vector4(0f, 0f, 0f, 6f);
            UIKit.Size(view.header, CareerWidth - 40f);
            int slots = 4 + CTF_Loadouts.Weapons.Length; // the four ladders, then one row per gun (open or mastered)
            view.rows = new CTF_GoalRow[slots];
            for (int i = 0; i < slots; i++) view.rows[i] = GoalRow(card, i, theme.success);
            view.card = card.GetComponent<HudPopup>();
        }

        static CTF_GoalRow GoalRow(RectTransform card, int index, Color barColor) {
            RectTransform line = UIKit.Node(card, "Goal" + (index + 1));
            UIKit.Size(line, CareerWidth - 40f, GoalRowHeight);
            UIKit.Row(line.gameObject, 10f, null, TextAnchor.MiddleLeft);
            var row = line.gameObject.AddComponent<CTF_GoalRow>();
            row.label = UIKit.Text(line, "Label", "Goal", UIText.Body, UIColorRole.TextPrimary);
            row.label.fontSize = 15f;
            UIKit.Size(row.label, -1f, -1f, 1f);
            Object.DestroyImmediate(row.label.GetComponent<UIThemeColor>());
            row.bar = HudKit.Bar(line, "Bar", GoalBarHeight, barColor);
            UIKit.Size(row.bar, GoalBarWidth, GoalBarHeight, 0f);
            row.value = UIKit.Text(line, "Value", "0 / 0", UIText.Strong, UIColorRole.TextSecondary, TextAlignmentOptions.MidlineRight);
            row.value.fontSize = 14f;
            UIKit.Size(row.value, GoalValueWidth);
            Object.DestroyImmediate(row.value.GetComponent<UIThemeColor>());
            line.gameObject.SetActive(false);
            return row;
        }

        // ---------------------------------------------------------------- loadout and medals
        /// <summary>
        /// Bottom-left: your team as a shield in its colour (the colour says which), then the gun (G) and
        /// the perk (H) for the next life, all in one card. The team and loadout popups are the same card.
        /// </summary>
        static void BuildLoadoutCard(RectTransform root, CTF_ClientController hud) {
            RectTransform card = UIKit.Pinned(root, "LoadoutCard", Vector2.zero, new Vector2(StackLeft, TeamCardBottom), new Vector2(360f, CardHeight));
            HudKit.Glass(card, 16f);
            UIKit.Row(card.gameObject, 12f, new RectOffset(9, 16, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(card.gameObject, true, false);
            var view = root.gameObject.AddComponent<CTF_LoadoutHud>();
            HudKit.Emblem(card, "Team", "templar_shield", 46f, CTF_Rules.Color(CTF_Team.Red), out hud.teamDisc, out _);
            Divider(card);
            LoadoutSlot(card, "Gun", "G", "pistol", "Sidearm", out view.gunIcon, out view.gunName, out view.gunNote);
            Divider(card);
            LoadoutSlot(card, "Perk", "H", "star", "No perk", out view.perkIcon, out view.perkName, out view.perkNote);
            Divider(card);
            GadgetSlot(root, card, hud);
            view.nextLife = HudKit.Chip(card, "NextLife", "replay", "Next life", BannerGold, 26f, UIText.Small);
            view.nextLife.SetVisible(false);
            view.weaponIcons = Icons(CTF_Loadouts.Weapons.Length, i => CTF_Loadouts.Weapons[i].icon);
            view.perkIcons = Icons(CTF_Loadouts.Perks.Length, i => CTF_Loadouts.Perks[i].icon);
            view.card = HudKit.Popup(card, false);
            hud.teamCard = view.card;
        }

        /// <summary>Gadget slot size: the ring around the icon, and the icon inside it.</summary>
        const float GadgetRingSize = 40f, GadgetIconSize = 24f;

        /// <summary>
        /// Q and the gadget on it, inside a ring that refills while it recharges (the seconds left sit over the
        /// dimmed icon). Same key-then-icon order as the gun and perk slots.
        /// </summary>
        static void GadgetSlot(RectTransform root, RectTransform card, CTF_ClientController hud) {
            RectTransform slot = UIKit.Node(card, "Gadget");
            UIKit.Row(slot.gameObject, 6f, null, TextAnchor.MiddleLeft);
            HudKit.KeyCap(slot, "Q");
            RectTransform holder = UIKit.Node(slot, "Ring");
            HudKit.Fixed(holder, GadgetRingSize, GadgetRingSize);
            var view = root.gameObject.AddComponent<CTF_GadgetHud>();
            view.hud = hud;
            view.punchTarget = holder;
            // A faint full track under the fill, so an empty ring still reads as a slot.
            Image track = DrainRing(holder, "Track", RingSprite(), GadgetRingSize, new Color(1f, 1f, 1f, 0.14f));
            track.fillAmount = 1f;
            view.ring = DrainRing(holder, "Fill", track.sprite, GadgetRingSize, CTF_Gadgets.Get(CTF_Gadget.Dash).color);
            view.ring.fillClockwise = true;
            view.icon = HudKit.Icon(holder, CTF_Gadgets.Get(CTF_Gadget.Dash).icon, GadgetIconSize, Color.white);
            UIKit.Center(view.icon.rectTransform);
            view.icon.GetComponent<LayoutElement>().ignoreLayout = true;
            view.seconds = UIKit.Text(holder, "Seconds", "9", UIText.Strong);
            view.seconds.fontSize = 17f;
            view.seconds.alignment = TextAlignmentOptions.Center;
            UIKit.Center(view.seconds.rectTransform);
            view.seconds.rectTransform.sizeDelta = new Vector2(GadgetRingSize, GadgetRingSize);
            view.seconds.enabled = false;
            view.icons = Icons(CTF_Gadgets.Definitions.Length, i => CTF_Gadgets.Definitions[i].icon);
        }

        static void Divider(RectTransform card) {
            RectTransform divider = UIKit.Node(card, "Divider");
            UIKit.Size(divider, 1f, 36f);
            UIKit.Paint(divider.gameObject.AddComponent<Image>(), UIColorRole.Stroke).raycastTarget = false;
        }

        static void LoadoutSlot(RectTransform card, string name, string key, string icon, string title, out Image iconImage, out TMP_Text label, out TMP_Text note) {
            RectTransform slot = UIKit.Node(card, name);
            UIKit.Row(slot.gameObject, 6f, null, TextAnchor.MiddleLeft);
            HudKit.KeyCap(slot, key);
            iconImage = HudKit.Icon(slot, icon, 28f, Color.white);
            RectTransform text = UIKit.Node(slot, "Text");
            UIKit.Column(text.gameObject, -2f, null, TextAnchor.MiddleLeft);
            // Icon and key only: the name shows in the centre notice when you press the key.
            label = UIKit.Text(text, "Name", title, UIText.Strong);
            label.fontSize = 17f;
            label.gameObject.SetActive(false);
            // Only a loaned gun shows a note ("Loan"); hidden otherwise.
            note = UIKit.Text(text, "Note", "", UIText.Caption, UIColorRole.TextMuted);
            note.gameObject.SetActive(false);
        }

        /// <summary>Your medals pop up under the crosshair; others' major ones go to the flag toasts.</summary>
        static void BuildMedals(RectTransform root, HudToastFeed toasts) {
            RectTransform popup = UIKit.Pinned(root, "MedalPopup", new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(300f, 60f));
            HudKit.Glass(popup, 30f);
            UIKit.Row(popup.gameObject, 12f, new RectOffset(8, 20, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(popup.gameObject, true, false);
            var feed = root.gameObject.AddComponent<CTF_MedalFeed>();
            HudKit.Emblem(popup, "Emblem", "star_medal", 46f, new Color(0.98f, 0.8f, 0.3f), out feed.disc, out feed.icon);
            RectTransform text = UIKit.Node(popup, "Text");
            UIKit.Column(text.gameObject, -2f, null, TextAnchor.MiddleLeft);
            feed.title = UIKit.Text(text, "Title", "Double Kill", UIText.Title);
            feed.title.fontSize = 22f;
            feed.xp = UIKit.Text(text, "Xp", "+25 XP", UIText.Strong, UIColorRole.TextSecondary);
            feed.medalIcons = Icons(CTF_MedalTracker.Definitions.Length, i => CTF_MedalTracker.Get((CTF_Medal)i).icon);
            feed.toasts = toasts;
            feed.popup = HudKit.Popup(popup, false);
        }

        static Sprite[] Icons(int count, System.Func<int, string> name) {
            var icons = new Sprite[count];
            for (int i = 0; i < count; i++) icons[i] = HudKit.Icon(name(i));
            return icons;
        }

        // ---------------------------------------------------------------- flag beam
        /// <summary>
        /// The kit's beacon beam with its motes sent up the column. The kit emits them from a flat
        /// circle, so they slid outward along the floor and left team-coloured blobs across both bases.
        /// </summary>
        static ParticleSystem BuildFlagBeam() {
            var source = AssetDatabase.LoadAssetAtPath<ParticleSystem>(KitBeamPath);
            if (source == null) throw new System.InvalidOperationException($"Kit beacon missing at {KitBeamPath}: run Ryan > Game Feel > Rebuild.");
            var beam = Object.Instantiate(source);
            beam.name = "FlagBeam";
            foreach (var system in beam.GetComponentsInChildren<ParticleSystem>(true)) {
                var shape = system.shape;
                if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.Circle) continue;
                // A narrow upward cone from the same ring: the shape's (-90, 0, 0) turn points its +z up.
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = MoteSpreadDegrees;
            }
            return CTF_Authoring.Kit.Save(beam.gameObject, "", "FlagBeam").GetComponent<ParticleSystem>();
        }

        // ---------------------------------------------------------------- scoreboard
        /// <summary>
        /// Top centre, under the shared top bar: both scores on their team colour, the clock between
        /// them, and where each flag is right now.
        /// </summary>
        static void BuildScoreboard(RectTransform root, CTF_ClientController hud) {
            RectTransform board = UIKit.Pinned(root, "Scoreboard", new Vector2(0.5f, 1f), new Vector2(0f, BoardTop), new Vector2(420f, BoardHeight));
            hud.scoreboard = board.gameObject.AddComponent<CanvasGroup>();
            HudKit.Glass(board, 18f);
            UIKit.Row(board.gameObject, 0f, new RectOffset(6, 6, 6, 6), TextAnchor.MiddleCenter);

            hud.redScoreLabel = TeamScore(board, CTF_Team.Red);
            RectTransform clock = UIKit.Node(board, "Clock");
            UIKit.Size(clock, 156f, 52f);
            UIKit.Column(clock.gameObject, -2f, null, TextAnchor.MiddleCenter);
            hud.timerLabel = UIKit.Text(clock, "Time", "5:00", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.timerLabel.fontSize = 26f;
            hud.blueScoreLabel = TeamScore(board, CTF_Team.Blue);

            // Where each flag is: one chip centred under each team's score.
            hud.redFlagStatus = FlagChip(root, CTF_Team.Red, -138f);
            hud.blueFlagStatus = FlagChip(root, CTF_Team.Blue, 138f);

            // Right under the clock: "4v4 · Regular" while bots play. It is up during the countdown only, when
            // both flags are home and their chips hidden, so it takes the flag chips' row rather than a gap under it.
            hud.botsChip = HudKit.Chip(root, "BotsChip", "groups", "4v4 · Regular", UIKit.Theme.textSecondary, 26f, UIText.Small);
            RectTransform bots = (RectTransform)hud.botsChip.transform;
            bots.anchorMin = bots.anchorMax = new Vector2(0.5f, 1f);
            bots.pivot = new Vector2(0.5f, 1f);
            bots.anchoredPosition = new Vector2(0f, BoardTop - BoardHeight - ChipGap);
            hud.botsChip.SetVisible(false);

            // Under that: today's twist ("Flag Frenzy · 2x flag XP").
            hud.twistChip = HudKit.Chip(root, "TwistChip", "bolt", "Flag Frenzy · 2x flag XP", hud.twistColor, 26f, UIText.Small);
            RectTransform twist = (RectTransform)hud.twistChip.transform;
            twist.anchorMin = twist.anchorMax = new Vector2(0.5f, 1f);
            twist.pivot = new Vector2(0.5f, 1f);
            twist.anchoredPosition = bots.anchoredPosition - new Vector2(0f, 26f + ChipGap);
            hud.twistChip.SetVisible(false);
        }

        const float FlagChipHeight = 28f;

        static HudChip FlagChip(RectTransform root, CTF_Team team, float x) {
            // Hidden while the flag is home; away, an icon plus the carrier's name or the return % (set by the controller).
            var chip = HudKit.Chip(root, CTF_Rules.Name(team) + "Flag", "home", "", CTF_Rules.Color(team), FlagChipHeight, UIText.Small);
            chip.label.gameObject.SetActive(false);
            // Even padding, so the icon sits centred while the chip has no words.
            var row = chip.GetComponent<HorizontalLayoutGroup>();
            row.padding.right = row.padding.left;
            RectTransform rect = (RectTransform)chip.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, BoardTop - BoardHeight - ChipGap);
            return chip;
        }

        static TMP_Text TeamScore(RectTransform board, CTF_Team team) {
            RectTransform block = UIKit.Node(board, CTF_Rules.Name(team) + "Score");
            UIKit.Size(block, 120f, 52f);
            Image fill = UIKit.Rounded(block, UIColorRole.Accent, 13f, raycast: false);
            Object.DestroyImmediate(fill.GetComponent<UIThemeColor>());
            fill.color = CTF_Rules.Color(team) * new Color(1f, 1f, 1f, 0.92f);
            bool red = team == CTF_Team.Red;
            UIKit.Row(block.gameObject, 8f, new RectOffset(14, 14, 0, 0), red ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            Image flag = HudKit.Icon(block, "flying_flag", 26f, Color.white);
            TMP_Text score = UIKit.Text(block, "Score", "0", UIText.Display, UIColorRole.OnAccent, red ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
            score.fontSize = 34f;
            UIKit.Size(score, -1f, -1f, 1f);
            if (!red) {
                score.transform.SetAsFirstSibling();
                flag.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
            return score;
        }

        // ---------------------------------------------------------------- team and objective
        /// <summary>Objective, lower centre: what to do right now and how far away it is.</summary>
        static void BuildObjective(RectTransform root, CTF_ClientController hud) {
            RectTransform objective = UIKit.Pinned(root, "Objective", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(520f, 48f));
            HudKit.Glass(objective, 24f);
            UIKit.Row(objective.gameObject, 10f, new RectOffset(10, 20, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(objective.gameObject, true, false);
            HudKit.Emblem(objective, "Emblem", "flying_flag", 36f, CTF_Rules.Color(CTF_Team.Red), out hud.objectiveDisc, out hud.objectiveIcon);
            hud.objectiveLabel = UIKit.Text(objective, "Text", "Grab BLUE", UIText.Strong);
            hud.objectiveLabel.richText = true;
            hud.objectiveLabel.fontSize = 18f;
            hud.objective = HudKit.Popup(objective, false);
        }

        // ---------------------------------------------------------------- waypoints
        static CTF_Waypoints BuildWaypoints(RectTransform root) {
            RectTransform area = UIKit.Fill(root, "Waypoints");
            var waypoints = area.gameObject.AddComponent<CTF_Waypoints>();
            waypoints.area = area;
            waypoints.flagMarkers = new[] {
                Marker(area, "RedFlagMarker", "flying_flag", CTF_Rules.Color(CTF_Team.Red)),
                Marker(area, "BlueFlagMarker", "flying_flag", CTF_Rules.Color(CTF_Team.Blue)),
            };
            waypoints.homeMarker = Marker(area, "HomeMarker", "home", Color.white);
            waypoints.killerMarker = Marker(area, "KillerMarker", "skull", CTF_Rules.Color(CTF_Team.Blue));
            return waypoints;
        }

        /// <summary>The waypoint distance pill: its height, backing opacity and how many points larger than a caption its text is.</summary>
        const float MarkerLabelHeight = 18f, MarkerLabelOpacity = 0.8f, MarkerLabelFontBoost = 1f;

        /// <summary>A disc with an icon, the distance under it, and an arrow ring that points off screen.</summary>
        static CTF_WaypointMarker Marker(RectTransform area, string name, string icon, Color color) {
            const float disc = 40f;
            RectTransform rect = UIKit.Node(area, name);
            UIKit.Center(rect);
            rect.sizeDelta = new Vector2(disc, disc);
            var marker = rect.gameObject.AddComponent<CTF_WaypointMarker>();
            marker.group = rect.gameObject.AddComponent<CanvasGroup>();
            marker.group.blocksRaycasts = marker.group.interactable = false;

            RectTransform arrow = UIKit.Node(rect, "Arrow");
            UIKit.Center(arrow);
            arrow.sizeDelta = Vector2.one * disc;
            RectTransform tip = UIKit.Node(arrow, "Tip");
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 1f);
            tip.pivot = new Vector2(0.5f, 0f);
            tip.anchoredPosition = new Vector2(0f, 2f);
            tip.sizeDelta = new Vector2(22f, 22f);
            Image tipImage = tip.gameObject.AddComponent<Image>();
            tipImage.sprite = HudKit.Icon("navigation");
            tipImage.preserveAspect = true;
            tipImage.raycastTarget = false;
            tipImage.color = Color.white;
            marker.arrow = arrow;

            UIKit.Center(HudKit.Emblem(rect, "Emblem", icon, disc, color, out marker.disc, out marker.icon));
            RectTransform label = UIKit.Node(rect, "Distance");
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f);
            label.pivot = new Vector2(0.5f, 1f);
            label.anchoredPosition = new Vector2(0f, -2f);
            label.sizeDelta = new Vector2(48f, MarkerLabelHeight);
            // A dark pill fitted to the text: bare white digits vanished on light ground and sky.
            UIKit.Rounded(label, UIColorRole.SurfaceRaised, MarkerLabelHeight * 0.5f, MarkerLabelOpacity, raycast: false);
            UIKit.Row(label.gameObject, 0f, new RectOffset(7, 7, 0, 0), TextAnchor.MiddleCenter);
            UIKit.FitContent(label.gameObject, true, false);
            marker.distancePill = label.gameObject;
            marker.distance = UIKit.Text(label, "Text", "0 m", UIText.Caption, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            marker.distance.characterSpacing = 0f;
            marker.distance.fontStyle = FontStyles.Bold;
            marker.distance.fontSize += MarkerLabelFontBoost;
            return marker;
        }

        // ---------------------------------------------------------------- combat
        static CTF_CombatFeedback BuildCombat(RectTransform root, CTF_GunFeel gunFeel) {
            var combat = root.gameObject.AddComponent<CTF_CombatFeedback>();
            combat.pistolIcon = HudKit.Icon("pistol");
            combat.daggerIcon = HudKit.Icon("dagger");
            combat.fallIcon = HudKit.Icon("mountains");
            combat.skullIcon = HudKit.Icon("skull");
            combat.weaponIcons = Icons(CTF_Loadouts.Weapons.Length, i => CTF_Loadouts.Weapons[i].icon);

            BuildCrosshair(root, gunFeel);

            // Hit marker: an X around the crosshair (built after it, so it draws on top).
            RectTransform marker = UIKit.Pinned(root, "HitMarker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            combat.hitMarkerIcon = UIKit.Icon(marker, "close", 44f);
            Object.DestroyImmediate(combat.hitMarkerIcon.GetComponent<UIThemeColor>());
            combat.hitMarkerIcon.color = Color.white;
            UIKit.Center(combat.hitMarkerIcon.rectTransform);
            combat.hitMarker = HudKit.Popup(marker, false);
            combat.hitMarker.fadeDuration = 0.06f;
            combat.hitMarker.popFrom = 1.2f;

            // Kill feed: right side, under the flag toasts.
            combat.killFeed = HudKit.ToastFeed(root, "KillFeed", new Vector2(1f, KillFeedHeight), new Vector2(-20f, 0f), 380f, 34f, solidRows: true);
            combat.killFeed.maxVisible = KillFeedRows;

            // Respawn card: centre, below the banner.
            RectTransform card = HudKit.Card(root, "RespawnCard", RespawnCardAnchor, Vector2.zero, new Vector2(RespawnCardWidth, RespawnCardHeight));
            UIKit.Column(card.gameObject, 2f, new RectOffset(24, 24, 18, 20), TextAnchor.UpperCenter);
            UIKit.FitContent(card.gameObject, false, true);
            HudKit.AccentStripe(card, new Color(1f, 0.3f, 0.25f));
            // Three lines: what the number is, the number, and who did it (with the Payback nudge after the name).
            TMP_Text caption = UIKit.Text(card, "Caption", "RESPAWN IN", UIText.Caption, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            caption.characterSpacing = 6f;
            combat.respawnCount = UIKit.Text(card, "Count", "4", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            combat.respawnCount.fontSize = 56f;
            combat.respawnBy = UIKit.Text(card, "By", "", UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            combat.respawnBy.richText = true;
            UIKit.Size(combat.respawnBy, RespawnCardWidth - 48f);
            combat.respawnCard = card.GetComponent<HudPopup>();
            return combat;
        }

        /// <summary>Four ticks and a dot at the screen centre, with a cooldown ring around them.</summary>
        static void BuildCrosshair(RectTransform root, CTF_GunFeel gunFeel) {
            RectTransform aim = UIKit.Pinned(root, "Crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(RingSize, RingSize));
            var crosshair = root.gameObject.AddComponent<CTF_Crosshair>();
            Sprite ringSprite = RingSprite();
            crosshair.cooldownRing = DrainRing(aim, "CooldownRing", ringSprite, RingSize, new Color(1f, 1f, 1f, 0.75f));
            crosshair.overchargeRing = DrainRing(aim, "OverchargeRing", ringSprite, OverchargeRingSize, CTF_Authoring.PowerUpColor(CTF_PowerUpKind.Overcharge));

            Tick(aim, "Dot", Vector2.zero, new Vector2(DotSize, DotSize));
            float offset = TickGap + TickLength * 0.5f;
            crosshair.ticks = new[] {
                Tick(aim, "Up", new Vector2(0f, offset), new Vector2(TickWidth, TickLength)),
                Tick(aim, "Down", new Vector2(0f, -offset), new Vector2(TickWidth, TickLength)),
                Tick(aim, "Left", new Vector2(-offset, 0f), new Vector2(TickLength, TickWidth)),
                Tick(aim, "Right", new Vector2(offset, 0f), new Vector2(TickLength, TickWidth)),
            };
            // The ticks open with the gun's spread from this gap (a perfectly accurate gun).
            crosshair.baseGap = offset;
            crosshair.gunFeel = gunFeel;
            crosshair.hud = root.GetComponent<CTF_ClientController>();
            crosshair.crosshair = HudKit.Popup(aim, false);
        }

        /// <summary>A radial-filled ring around the crosshair, empty until something fills it.</summary>
        static Image DrainRing(RectTransform aim, string name, Sprite sprite, float size, Color color) {
            RectTransform rect = UIKit.Node(aim, name);
            UIKit.Center(rect);
            rect.sizeDelta = new Vector2(size, size);
            var ring = rect.gameObject.AddComponent<Image>();
            ring.sprite = sprite;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = false;
            ring.fillAmount = 0f;
            ring.color = color;
            ring.raycastTarget = false;
            return ring;
        }

        /// <summary>A white tick with a dark outline, readable on sky and on bright walls alike.</summary>
        static RectTransform Tick(RectTransform parent, string name, Vector2 position, Vector2 size) {
            RectTransform rect = UIKit.Node(parent, name);
            UIKit.Center(rect);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.65f);
            outline.effectDistance = new Vector2(1f, -1f);
            return rect;
        }

        /// <summary>A thin anti-aliased ring, saved as a sprite in this game's Textures folder.</summary>
        static Sprite RingSprite() {
            const float outer = 0.48f, width = 0.07f, feather = 0.02f;
            CTF_Authoring.Kit.SaveTexture(RingTexture, (u, v) => {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                float edge = Mathf.Min(outer - d, d - (outer - width));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(edge / feather + 0.5f));
            }, 128);
            string path = $"{CTF_Authoring.Root}/Textures/{RingTexture}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
#endif
    }
}
