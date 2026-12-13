using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
#if !UNITY_SERVER
using RyanAssets.GameFeel;
using RyanAssets.Retention.Client;
using RyanAssets.Retention.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using static RyanAssets.UI.Editor.UIKit;
using Universes.UniverseData.tower_defense.Client;
#endif

namespace Universes.UniverseData.tower_defense.Editor {
    /// <summary>
    /// Generates TowerDefenseHUD.prefab on the shared <see cref="UITheme"/> (UIKit): status bar (cash,
    /// mode and wave, base), mode vote, next-wave preview, fast-forward pill, boss bar, tower shop (with
    /// locked cards), ability pills, focus card, prompt, toasts, wave banner and result (with its star
    /// rating), the nested shared retention HUD (level chip, daily challenges, match summary); plus the
    /// client controller's sounds and effect tuning.
    /// Edit this script, not the prefab, then run Ryan > Tower Defense > Build Client Assets.
    /// </summary>
    static class TD_HudAuthoring {
        const string PrefabPath = TD_Authoring.Root + "/Prefabs/TowerDefenseHUD.prefab";
        const string PortraitFolder = TD_Authoring.Root + "/UI/Portraits";
        const int SortingOrder = 20;
        const float Gap = 12f;
        const float CardRadius = 14f;
        /// <summary>Shop card size: six cards fit between the level chip (bottom left) and the tower card (bottom right) at 1920 wide.</summary>
        /// <summary>A hotbar card. Nine of them (with gaps) must clear the level chip at the bottom left on a 16:9 screen.</summary>
        static readonly Vector2 CardSize = new(150f, 172f);
        static readonly Vector2 ModeCardSize = new(264f, 292f);
        /// <summary>Height of a map's picture on its vote card (16:9 across the card's content width).</summary>
        const float MapPictureHeight = 126f;
        /// <summary>Top of the retention toasts (canvas units from the top): below the leaderboard with four rows.</summary>
        const float ToastsTop = 260f;
        /// <summary>One ability pill. Five owned ones stack above the tower card and must stay under four player-list rows.</summary>
        static readonly Vector2 AbilityPillSize = new(244f, 46f);
        const float AbilityPillGap = 6f;
        const float InfoHeight = 334f;
        /// <summary>The tower card's bottom edge: above the hotbar (its 18 px margin, card height and padding) plus a gap, so it never covers the last card.</summary>
        static float InfoBottom => 18f + CardSize.y + 14f + Gap;
        const float StatusTop = -60f;
        /// <summary>Status bar backdrop opacity (times SurfaceRaised's own 0.97).</summary>
        const float StatusBarOpacity = 1f;
        /// <summary>Top of the pill row under the status bar (next wave, fast forward, boss).</summary>
        const float PillRowTop = StatusTop - 112f;
        const string KitAudio = "Packages/com.ryan.gameframework/Runtime/GameFeel/Audio/";

        // ---------------------------------------------------------------- assets
        /// <summary>Imports every icon in UI/Icons as a UI sprite.</summary>
        public static void ImportIcons() {
            foreach (string file in Directory.GetFiles(TD_Authoring.IconFolder, "*.png").Concat(Directory.Exists(PortraitFolder) ? Directory.GetFiles(PortraitFolder, "*.png") : new string[0]))
                ImportSprite(file.Replace('\\', '/'));
        }

        static void ImportSprite(string path) {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null || (importer.textureType == TextureImporterType.Sprite && importer.alphaIsTransparency)) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Shared theme icons for pictures Tower Defense has no own icon for (UI/Icons holds the
        /// game-icons.net set of the original towers and enemies); see the theme's CREDITS.md.
        /// </summary>
        static readonly Dictionary<string, string> ThemeIcons = new() {
            ["tower_tesla"] = "bolt", ["tower_mortar"] = "my_location", ["tower_missile"] = "campaign", ["tower_laser"] = "radio", ["tower_depot"] = "barracks",
            ["enemy_raider"] = "speed", ["enemy_juggernaut"] = "templar_shield", ["enemy_gunship"] = "jet_fighter", ["enemy_skyfortress"] = "crosshair", ["enemy_jammer"] = "radar_sweep",
            ["enemy_shield"] = "shield", ["enemy_medic"] = "favorite", ["enemy_carrier"] = "meeple_army", ["enemy_drone"] = "navigation",
            ["mode_normal"] = "flag", ["mode_hard"] = "local_fire_department", ["mode_endless"] = "hourglass_bottom",
            ["ability_airstrike"] = "jet_fighter", ["ability_emp"] = "power", ["ability_overclock"] = "speed", ["ability_repair"] = "shield", ["ability_napalm"] = "local_fire_department", ["level"] = "military_tech",
            ["lock"] = "lock", ["chain"] = "hub",
        };

        /// <summary>Tower Defense's own icon <paramref name="name"/>, else its shared theme icon (<see cref="ThemeIcons"/>).</summary>
        public static Sprite IconSprite(string name) {
            var own = AssetDatabase.LoadAssetAtPath<Sprite>($"{TD_Authoring.IconFolder}/{name}.png");
#if !UNITY_SERVER
            if (own == null && ThemeIcons.TryGetValue(name, out string theme)) return UIThemeAssets.Icon(theme);
#endif
            return own;
        }
        public static Texture2D IconTexture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TD_Authoring.IconFolder}/{name}.png");
        public static string PortraitPath(string name) => $"{PortraitFolder}/{name}.png";
        static Sprite Portrait(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath(name));

        public static GameObject Build() {
#if UNITY_SERVER
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            ImportIcons();
            RectTransform root = Canvas("TowerDefenseHUD", SortingOrder);
            var hud = root.gameObject.AddComponent<TD_Hud>();
            var client = root.gameObject.AddComponent<TD_ClientController>();
            hud.towerPortraits = Enumerable.Range(0, TD_Rules.Towers.Length)
                .Select(i => Portrait("tower_" + ((TD_TowerKind)i).ToString().ToLowerInvariant()) ?? IconSprite(TD_Palette.TowerIcon((TD_TowerKind)i))).ToArray();
            hud.enemyPortraits = Enumerable.Range(0, TD_Rules.Enemies.Length)
                .Select(i => Portrait("enemy_" + ((TD_EnemyKind)i).ToString().ToLowerInvariant()) ?? IconSprite(TD_Palette.EnemyIcon((TD_EnemyKind)i))).ToArray();
            hud.timerIcon = IconSprite("timer");
            hud.enemiesIcon = IconSprite("skull");
            hud.coinIcon = IconSprite("coins");
            hud.baseIcon = IconSprite("base");
            hud.readyIcon = IconSprite("ready");
            hud.waveIcon = IconSprite("wave");
            hud.trophyIcon = IconSprite("trophy");
            hud.defeatIcon = IconSprite("defeat");
            hud.upgradeIcon = IconSprite("upgrade");

            StatusBar(root, hud);
            NextWave(root, hud);
            SpeedPill(root, hud);
            BossBar(root, hud);
            Shop(root, hud);
            Info(root, hud);
            Abilities(root, hud);
            PromptPill(root, hud);
            ToastPill(root, hud);
            WaveBanner(root, hud);
            EnemyIntro(root, hud);
            ModeVote(root, hud);
            Result(root, hud);

            client.tuning = Tuning();
            client.shopPanel = RyanAssets.Shop.Editor.ShopPanelAuthoring.AddTo(root, TD_Shop.Catalog);
            // The shared retention HUD (level chip bottom left, challenges on J, toasts top right, the
            // match summary at the left edge beside the result card). Its level gates the shop and abilities.
            client.retentionHud = RetentionHudAuthoring.AddTo(root);
            // The kit prefab's root is a root canvas saved at scale 0 (Unity drives a root canvas's scale);
            // nested here it is a sub-canvas, so it needs a real scale or none of it is drawn.
            client.retentionHud.transform.localScale = Vector3.one;
            // Its toasts sit under the shared top bar by default, which is where this game's leaderboard
            // (Kills / Built) is: move them below room for four player rows, above the ability pills.
            client.retentionHud.SetPlacement(RetentionHudPart.Toasts, new RetentionPlacement(new Vector2(1f, 1f), new Vector2(-Theme.screenMargin, -ToastsTop)));
            // The challenges panel (J) opens above the level chip, where its right edge ran 10 units into the
            // shop's first card: open it above the shop row instead.
            client.retentionHud.SetPlacement(RetentionHudPart.ChallengesPanel, new RetentionPlacement(Vector2.zero, new Vector2(16f, 18f + CardSize.y + 14f + Gap)));
            client.retentionHud.ApplyPlacement();
            // World popups (kill cash, SHIELD DOWN, BLOCKED) are kept off these panels and the kit's toasts (TD_ScreenGuard).
            hud.keepClear = new[] { "StatusBar", "NextWave", "FastForward", "Boss", "Toast", "WaveBanner" }
                .Select(name => root.Find(name) as RectTransform).Where(rect => rect != null).ToArray();
            Debug.Assert(hud.keepClear.Length == 6, "[TowerDefense] A top-band panel was renamed; TD_Hud.keepClear misses it.");
            return SavePrefab(root.gameObject, PrefabPath);
#endif
        }

#if !UNITY_SERVER
        // ---------------------------------------------------------------- feel
        /// <summary>A sound from asset paths; missing clips are reported, not silently dropped.</summary>
        static SfxSound Sound(float volume, float pitch, float pitchJitterSemitones, float minInterval, params string[] paths) {
            var clips = paths.Select(path => (path, clip: AssetDatabase.LoadAssetAtPath<AudioClip>(path))).ToArray();
            foreach (var missing in clips.Where(c => c.clip == null)) Debug.LogWarning("[TowerDefense] Missing sound " + missing.path);
            return new SfxSound {
                clips = clips.Where(c => c.clip != null).Select(c => c.clip).ToArray(),
                volume = volume, pitch = pitch, pitchJitterSemitones = pitchJitterSemitones, minInterval = minInterval,
            };
        }

        static string[] Numbered(string folder, string stem, int count) => Enumerable.Range(1, count).Select(i => $"{folder}{stem}_{i}.ogg").ToArray();

        /// <summary>Shot sounds per tower (index-aligned with TD_TowerKind) and death blasts per enemy (TD_EnemyKind).</summary>
        static TD_FxTuning Tuning() {
            string game = TD_Authoring.AudioFolder + "/";
            var tuning = new TD_FxTuning {
                towers = new[] {
                    // Gunner: quick light pops; several towers fire 5 times a second, so it stays quiet.
                    new TD_FxTuning.TowerFx { fire = Sound(0.22f, 1.2f, 1f, 0.06f, TD_Authoring.FireClip), impact = new SfxSound(), muzzleSparks = 0.22f },
                    // Cannon: heavy metal thump out, small blast where the shell lands.
                    new TD_FxTuning.TowerFx { fire = Sound(0.6f, 0.85f, 1f, 0.08f, Numbered(game, "cannon", 3)), impact = Sound(0.45f, 1.1f, 1.5f, 0.1f, Numbered(KitAudio, "explosion", 5)), muzzleSparks = 0.45f },
                    // Frost: a soft laser zap.
                    new TD_FxTuning.TowerFx { fire = Sound(0.28f, 1.3f, 1f, 0.1f, Numbered(game, "frost", 3)), impact = new SfxSound(), muzzleSparks = 0.3f },
                    // Sniper: a deep crack and a solid hit.
                    new TD_FxTuning.TowerFx { fire = Sound(0.6f, 0.7f, 0.5f, 0.12f, TD_Authoring.FireClip), impact = Sound(0.5f, 1f, 1f, 0.1f, Numbered(KitAudio, "hit", 5)), muzzleSparks = 0.6f },
                    // Tesla: the frost zap pitched up into a crackle, a bright tick on every enemy it jumps to.
                    new TD_FxTuning.TowerFx { fire = Sound(0.32f, 1.7f, 2f, 0.08f, Numbered(game, "frost", 3)), impact = Sound(0.22f, 1.6f, 2f, 0.06f, Numbered(KitAudio, "hit", 5)), muzzleSparks = 0.5f },
                    // Mortar: a deep, slow cannon thump out, a heavy blast where the round lands.
                    new TD_FxTuning.TowerFx { fire = Sound(0.65f, 0.6f, 1f, 0.15f, Numbered(game, "cannon", 3)), impact = Sound(0.55f, 0.85f, 1.5f, 0.1f, Numbered(KitAudio, "explosion_large", 2)), muzzleSparks = 0.8f },
                    // Missiles: the cannon thump pitched up, a sharp blast on landing.
                    new TD_FxTuning.TowerFx { fire = Sound(0.5f, 1.1f, 1f, 0.1f, Numbered(game, "cannon", 3)), impact = Sound(0.45f, 1.2f, 1.5f, 0.1f, Numbered(KitAudio, "explosion", 5)), muzzleSparks = 0.6f },
                    // Laser: the frost zap, low and long.
                    new TD_FxTuning.TowerFx { fire = Sound(0.22f, 0.9f, 1.5f, 0.1f, Numbered(game, "frost", 3)), impact = new SfxSound(), muzzleSparks = 0.3f },
                    // Supply Depot: never fires (its payout has its own coin sound).
                    new TD_FxTuning.TowerFx { fire = new SfxSound(), impact = new SfxSound(), muzzleSparks = 0f },
                },
                enemies = new[] {
                    // Blasts are sized to the vehicles (3.6-8.5 m), so a kill reads from the top-down camera.
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 1.5f, shake = 0.12f, debrisScale = 1f },   // Scout
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 2f, shake = 0.2f, debrisScale = 1.4f },    // APC
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 1.5f, shake = 0.4f, debrisScale = 2f },     // Tank
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 2.2f, shake = 0.3f, debrisScale = 1.6f },  // Chopper
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 2.6f, shake = 0.9f, debrisScale = 3f },     // Heavy Tank (boss)
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 1.6f, shake = 0.4f, debrisScale = 2f },     // Shield Tank
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 2f, shake = 0.22f, debrisScale = 1.4f },   // Medic
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 2.1f, shake = 0.5f, debrisScale = 2.4f },   // Carrier (its drones fly out of the blast)
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 0.9f, shake = 0.04f, debrisScale = 0.5f }, // Drone (swarms: small and quiet)
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 1.6f, shake = 0.12f, debrisScale = 1f },   // Raider
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 2.2f, shake = 0.7f, debrisScale = 2.6f },    // Juggernaut
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 2.2f, shake = 0.4f, debrisScale = 2f },      // Gunship
                    new TD_FxTuning.EnemyFx { largeExplosion = true, explosionScale = 3.2f, shake = 1f, debrisScale = 2f },      // Sky Fortress (the final boss)
                    new TD_FxTuning.EnemyFx { largeExplosion = false, explosionScale = 2.1f, shake = 0.3f, debrisScale = 1.6f },  // Jammer (the towers it held wake up)
                },
                shieldBreakSound = Sound(0.6f, 1.45f, 1f, 0.08f, Numbered(KitAudio, "hit", 5)),
                // A bounce off a shield: the hit sound pitched way up and quiet, a thin "tink" (rate-limited: many Gunners fire 5 times a second).
                ricochetSound = Sound(0.22f, 2.1f, 1.5f, 0.15f, Numbered(KitAudio, "hit", 5)),
                jetSound = Sound(0.9f, 0.75f, 0.5f, 0.3f, Numbered(KitAudio, "whoosh", 2)),
                empSound = Sound(0.8f, 0.55f, 0.5f, 0.3f, Numbered(KitAudio, "whoosh", 2)),
                // A fortress's hatch: a low, short thud-whoosh, quieter and lower than the Airstrike jet.
                launchSound = Sound(0.55f, 0.6f, 1f, 0.15f, Numbered(KitAudio, "whoosh", 2)),
            };
            Debug.Assert(tuning.towers.Length == TD_Rules.Towers.Length && tuning.enemies.Length == TD_Rules.Enemies.Length, "[TowerDefense] Fx tuning arrays must match the tower and enemy kinds.");
            return tuning;
        }

        // ---------------------------------------------------------------- pieces
        static Image TdIcon(Transform parent, string icon, float size, Color color) {
            RectTransform rect = Node(parent, "Icon");
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = IconSprite(icon);
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = color;
            Size(image, size, size);
            return image;
        }

        /// <summary>Letter colour on a <see cref="KeyChip"/>: the theme's dark surface, made opaque.</summary>
        static Color KeyInk => new(Theme.surface.r, Theme.surface.g, Theme.surface.b, 1f);

        /// <summary>
        /// A solid light keycap with a dark letter: reads on dark pills, tinted card art and the green action
        /// button alike (UIKit's see-through KeyHint is grey on grey there). The letter is the child TMP text.
        /// </summary>
        /// <summary>A <see cref="KeyChip"/> whose letter the HUD sets from the controller's bindings.</summary>
        static TD_KeyCap KeyCap(Transform parent, string key, float height = 22f) {
            RectTransform cap = KeyChip(parent, key, height);
            return new TD_KeyCap { root = cap.gameObject, letter = cap.GetComponentInChildren<TextMeshProUGUI>() };
        }

        static RectTransform KeyChip(Transform parent, string key, float height = 22f) {
            RectTransform cap = Node(parent, "KeyChip");
            Image face = Rounded(cap, UIColorRole.TextPrimary, 5f, raycast: false);
            Object.DestroyImmediate(face.GetComponent<UIThemeColor>());
            face.color = Theme.textPrimary;
            TextMeshProUGUI letter = Text(cap, "Key", key, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            Object.DestroyImmediate(letter.GetComponent<UIThemeColor>());
            letter.color = KeyInk;
            letter.characterSpacing = 0f;
            letter.fontSize = Mathf.Round(height * 0.62f);
            letter.overflowMode = TextOverflowModes.Overflow;
            Stretch(letter.rectTransform);
            var size = new Vector2(Mathf.Max(height, letter.preferredWidth + 12f), height);
            Size(cap, size.x, size.y);
            cap.sizeDelta = size; // for chips pinned by anchors rather than placed by a layout group
            return cap;
        }

        static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, UIColorRole role = UIColorRole.Surface, float radius = CardRadius, float opacity = 1f) {
            RectTransform rect = Pinned(parent, name, anchor, position, size);
            Shadow(rect, 22f, 6f, 0.35f);
            Rounded(rect, role, radius, opacity, raycast: false);
            return rect;
        }

        /// <summary>A rounded track with a fill sized by its right anchor (see TD_Hud.Bar).</summary>
        static Image Track(Transform parent, string name, float height, Color fillColor) {
            RectTransform track = Node(parent, name);
            Size(track, -1f, height, 1f);
            Rounded(track, UIColorRole.SurfaceInset, height * 0.5f, raycast: false);
            RectTransform fill = Fill(track, "Fill");
            fill.anchorMax = new Vector2(1f, 1f);
            var image = fill.gameObject.AddComponent<Image>();
            image.sprite = Theme.roundedSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / Mathf.Max(0.5f, height * 0.5f);
            image.raycastTarget = false;
            image.color = fillColor;
            return image;
        }

        static RectTransform Group(Transform parent, string name, bool vertical, float spacing, TextAnchor align, float width = -1f) {
            RectTransform rect = Node(parent, name);
            if (vertical) Column(rect.gameObject, spacing, null, align); else Row(rect.gameObject, spacing, null, align);
            if (width >= 0f) Size(rect, width, -1f);
            return rect;
        }

        /// <summary>
        /// UIKit text that never truncates: these labels sit in tight layout rows, and TMP's ellipsis
        /// (missing from the Inter atlas) falls back to Truncate, which hides a line that is a pixel too tall.
        /// </summary>
        static TextMeshProUGUI Label(Transform parent, string name, string text, UIText style, UIColorRole role = UIColorRole.TextPrimary, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft) {
            var label = Text(parent, name, text, style, role, align);
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        static TextMeshProUGUI Overlay(TextMeshProUGUI text) {
            text.fontSharedMaterial = UIThemeAssets.ShadowMaterial(text.font);
            return text;
        }

        // ---------------------------------------------------------------- status bar
        static void StatusBar(RectTransform root, TD_Hud hud) {
            RectTransform bar = Panel(root, "StatusBar", new Vector2(0.5f, 1f), new Vector2(0f, StatusTop), new Vector2(780f, 100f),
                // Near-opaque: towers and houses behind the top of the screen must not show through the small mode line.
                UIColorRole.SurfaceRaised, opacity: StatusBarOpacity);
            Row(bar.gameObject, 18f, Pad(20, 12), TextAnchor.MiddleCenter);

            // Cash
            RectTransform cash = Group(bar, "Cash", false, 12f, TextAnchor.MiddleLeft, 200f);
            Image coin = TdIcon(cash, "coins", 40f, Theme.currency);
            RectTransform cashText = Group(cash, "Text", true, 0f, TextAnchor.MiddleLeft);
            hud.cashLabel = Label(cashText, "Value", "$0", UIText.Title, UIColorRole.Currency);
            hud.cashLabel.fontSize = 28f;
            hud.cashPunch = coin.rectTransform;
            Separator(bar);

            // Wave
            RectTransform wave = Group(bar, "Wave", true, 2f, TextAnchor.MiddleCenter, 260f);
            hud.modeLabel = Label(wave, "Mode", "", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.Center);
            Object.DestroyImmediate(hud.modeLabel.GetComponent<UIThemeColor>()); // the mode's colour, set at runtime
            hud.modeLabel.fontSize = 14f;
            hud.modeLabel.fontStyle = FontStyles.Bold;
            hud.modeLabel.characterSpacing = 2f;
            hud.waveTitle = Label(wave, "Title", "TOWER DEFENSE", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.waveTitle.fontSize = 26f;
            RectTransform status = Group(wave, "Status", false, 6f, TextAnchor.MiddleCenter);
            // No caption: the icon (timer, skull) says what the number is, so both are large.
            hud.waveStatusIcon = TdIcon(status, "timer", 20f, Theme.textPrimary);
            hud.waveStatus = Label(status, "Text", "", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.waveStatus.fontSize = 17f;
            hud.waveProgress = Track(wave, "Progress", 6f, Theme.accent);
            Separator(bar);

            // Base
            RectTransform castle = Group(bar, "Base", false, 12f, TextAnchor.MiddleLeft, 200f);
            Image icon = TdIcon(castle, "base", 40f, Theme.textPrimary);
            hud.basePunch = icon.rectTransform;
            hud.baseIconImage = icon;
            RectTransform baseText = Group(castle, "Text", true, 4f, TextAnchor.MiddleLeft);
            Size(baseText, 148f, -1f);
            RectTransform head = Group(baseText, "Head", false, 6f, TextAnchor.MiddleLeft);
            hud.baseLabel = Label(head, "Value", "100", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
            Size(hud.baseLabel, -1f, -1f, 1f);
            hud.baseFill = Track(baseText, "Health", 10f, TD_Palette.HealthHigh);
        }

        static void Separator(Transform parent) {
            RectTransform rect = Node(parent, "Separator");
            Size(rect, 1f, 48f);
            Paint(rect.gameObject.AddComponent<Image>(), UIColorRole.Stroke).raycastTarget = false;
        }

        // ---------------------------------------------------------------- next wave
        static void NextWave(RectTransform root, TD_Hud hud) {
            RectTransform panel = Pinned(root, "NextWave", new Vector2(0.5f, 1f), new Vector2(0f, PillRowTop), new Vector2(0f, 48f));
            Rounded(panel, UIColorRole.SurfaceRaised, 24f, StatusBarOpacity, raycast: false);
            Row(panel.gameObject, 10f, Pad(16, 6), TextAnchor.MiddleCenter);
            FitContent(panel.gameObject, true, false);
            panel.gameObject.AddComponent<CanvasGroup>();
            hud.nextWave = panel.gameObject.AddComponent<TD_Fader>();

            TdIcon(panel, "wave", 18f, Theme.textSecondary);
            hud.enemyChips = new TD_EnemyChip[TD_Rules.Enemies.Length];
            for (int i = 0; i < hud.enemyChips.Length; i++) {
                var kind = (TD_EnemyKind)i;
                RectTransform chip = Node(panel, TD_Rules.Enemy(kind).name);
                // One light neutral backing for the whole army: the rust hulls stand out on it and the portraits tell kinds apart
                // (per-kind colours read as a rainbow; a rust backing swallowed the rust hulls).
                Image chipBack = Rounded(chip, UIColorRole.SurfaceInset, 16f, raycast: false);
                Object.DestroyImmediate(chip.GetComponent<UIThemeColor>());
                Color chipTint = Color.Lerp(Theme.surfaceRaised, Color.white, 0.12f);
                chipTint.a = 1f; // opaque: the ground behind must not shift the colour
                chipBack.color = chipTint;
                Row(chip.gameObject, 4f, new RectOffset(6, 8, 2, 2), TextAnchor.MiddleLeft);
                Size(chip, -1f, 36f, 0f);
                var portrait = Portrait("enemy_" + kind.ToString().ToLowerInvariant());
                Image image = TdIcon(chip, TD_Palette.EnemyIcon(kind), 32f, portrait != null ? Color.white : TD_Palette.Enemy(kind));
                if (portrait != null) image.sprite = portrait;
                var count = Label(chip, "Count", "×0", UIText.Strong, UIColorRole.TextPrimary);
                // "NEW  Shielded": only on the wave that introduces the kind (TD_Hud.ShowNextWave).
                RectTransform tag = Node(chip, "NewTag");
                Rounded(tag, UIColorRole.Warning, 6f, raycast: false);
                Row(tag.gameObject, 0f, Pad(6, 1), TextAnchor.MiddleCenter);
                FitContent(tag.gameObject, true, false);
                Size(tag, -1f, 20f, 0f);
                var trait = Label(tag, "Trait", "NEW", UIText.Caption, UIColorRole.TextPrimary);
                Object.DestroyImmediate(trait.GetComponent<UIThemeColor>());
                trait.color = new Color(0.1f, 0.11f, 0.14f);
                trait.fontSize = 12f;
                trait.fontStyle = FontStyles.Bold;
                tag.gameObject.SetActive(false);
                hud.enemyChips[i] = new TD_EnemyChip { root = chip.gameObject, icon = image, count = count, trait = trait, tag = tag.gameObject };
            }
            RectTransform ready = Node(panel, "Ready");
            hud.readyBack = Rounded(ready, UIColorRole.SurfaceHover, 16f, raycast: false);
            Object.DestroyImmediate(ready.GetComponent<UIThemeColor>()); // coloured by state at runtime
            Row(ready.gameObject, 6f, Pad(12, 2), TextAnchor.MiddleCenter);
            Size(ready, -1f, 36f, 0f);
            hud.readyCheck = TdIcon(ready, "ready", 16f, Color.white).gameObject; // only once ready: the key cap asks, the tick confirms
            hud.readyKeyCap = KeyCap(ready, "R");
            hud.readyLabel = Label(ready, "Label", "Start", UIText.Strong, UIColorRole.TextPrimary);
        }

        // ---------------------------------------------------------------- fast forward (shown during waves, where the next-wave preview sits in build phases)
        static void SpeedPill(RectTransform root, TD_Hud hud) {
            RectTransform panel = Pinned(root, "FastForward", new Vector2(0.5f, 1f), new Vector2(0f, PillRowTop), new Vector2(0f, 48f));
            Rounded(panel, UIColorRole.SurfaceRaised, 24f, StatusBarOpacity, raycast: false);
            Row(panel.gameObject, 10f, Pad(6, 6), TextAnchor.MiddleCenter);
            FitContent(panel.gameObject, true, false);
            panel.gameObject.AddComponent<CanvasGroup>();
            hud.speedPill = panel.gameObject.AddComponent<TD_Fader>();

            RectTransform back = Node(panel, "Back");
            hud.speedBack = Rounded(back, UIColorRole.SurfaceHover, 18f, raycast: false);
            Object.DestroyImmediate(back.GetComponent<UIThemeColor>()); // coloured by state at runtime
            Row(back.gameObject, 6f, Pad(12, 2), TextAnchor.MiddleCenter);
            Size(back, -1f, 36f, 0f);
            hud.speedKeyCap = KeyCap(back, "G");
            hud.speedLabel = Label(back, "Label", "Fast 2x", UIText.Strong, UIColorRole.TextPrimary);
        }

        // ---------------------------------------------------------------- boss bar
        /// <summary>
        /// A pill in the row right under the status bar, left of centre; the fast-forward pill steps to
        /// its right while it shows (TD_Hud.ShowBoss).
        /// </summary>
        static void BossBar(RectTransform root, TD_Hud hud) {
            const float width = 520f, nameColumn = 260f;
            RectTransform holder = Pinned(root, "Boss", new Vector2(0.5f, 1f), new Vector2(0f, PillRowTop), new Vector2(width, 48f));
            holder.pivot = new Vector2(1f, 1f);
            holder.anchoredPosition = new Vector2(-hud.bossPillGap, PillRowTop);
            holder.gameObject.AddComponent<CanvasGroup>();
            hud.bossPanel = holder.gameObject.AddComponent<TD_Fader>();
            RectTransform panel = Fill(holder, "Card");
            Rounded(panel, UIColorRole.SurfaceRaised, 24f, StatusBarOpacity, raycast: false);
            Row(panel.gameObject, 8f, Pad(14, 6), TextAnchor.MiddleLeft);
            // The lead boss's portrait on a light inset, so a dark red bomber still reads on the dark pill.
            RectTransform frame = Node(panel, "Portrait");
            Size(frame, 34f, 34f);
            Rounded(frame, UIColorRole.SurfaceHover, 8f, raycast: false);
            hud.bossIcon = TdIcon(frame, "enemy_boss", 30f, Color.white); // swapped for the lead boss's portrait
            hud.bossIcon.sprite = hud.Portrait(TD_EnemyKind.Boss);
            hud.bossIcon.preserveAspect = true;
            var iconRect = hud.bossIcon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(30f, 30f);
            hud.bossLabel = Label(panel, "Name", "BOSS", UIText.Strong, UIColorRole.TextPrimary);
            hud.bossLabel.fontSize = 17f;
            hud.bossLabel.overflowMode = TextOverflowModes.Ellipsis;
            Size(hud.bossLabel, nameColumn, -1f); // a fixed column: the health track starts at the same place for every boss
            hud.bossFill = Track(panel, "Health", 10f, Theme.danger); // takes the rest of the row
        }

        // ---------------------------------------------------------------- shop
        static void Shop(RectTransform root, TD_Hud hud) {
            RectTransform dock = Pinned(root, "Shop", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(0f, CardSize.y + 14f));
            hud.shopGroup = dock.gameObject.AddComponent<CanvasGroup>();
            hud.shopGroup.blocksRaycasts = false;
            Row(dock.gameObject, Gap, Pad(0, 0), TextAnchor.LowerCenter);
            FitContent(dock.gameObject, true, false);
            hud.shopCards = new TD_ShopCard[TD_Rules.Towers.Length];
            for (int i = 0; i < hud.shopCards.Length; i++) hud.shopCards[i] = Card(dock, (TD_TowerKind)i, i, hud.towerPortraits[i]);
        }

        static TD_ShopCard Card(Transform parent, TD_TowerKind kind, int index, Sprite portrait) {
            var stats = TD_Rules.Tower(kind);
            Color accent = TD_Palette.Tower(kind);
            RectTransform slot = Node(parent, stats.name);
            Size(slot, CardSize.x, CardSize.y + 14f);
            var card = slot.gameObject.AddComponent<TD_ShopCard>();
            card.group = slot.gameObject.AddComponent<CanvasGroup>();
            card.group.blocksRaycasts = true;
            card.index = index;

            RectTransform body = Node(slot, "Body");
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 0f);
            body.pivot = new Vector2(0.5f, 0f);
            body.sizeDelta = new Vector2(0f, CardSize.y);
            card.body = body;
            Shadow(body, 20f, 6f, 0.4f);
            RectTransform outline = Fill(body, "Outline", -3f, -3f, -3f, -3f);
            card.outline = outline.gameObject.AddComponent<Image>();
            card.outline.sprite = Theme.roundedSprite;
            card.outline.type = Image.Type.Sliced;
            card.outline.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / (CardRadius + 3f);
            card.outline.raycastTarget = false;
            Rounded(Fill(body, "Background"), UIColorRole.SurfaceRaised, CardRadius, StatusBarOpacity, raycast: true); // the card's click target; opaque so the map never shows through

            // Picture area tinted with the tower's colour.
            RectTransform art = Fill(body, "Art", 8f, 8f, 8f, 40f);
            Image artBack = Rounded(art, UIColorRole.SurfaceInset, CardRadius - 4f, raycast: false);
            Object.DestroyImmediate(artBack.GetComponent<UIThemeColor>());
            Color artTint = Color.Lerp(Theme.surfaceRaised, accent, 0.24f); // the tower's colour, mixed into the card: opaque, not a see-through wash
            artTint.a = 1f;
            artBack.color = artTint;
            RectTransform picture = Fill(art, "Portrait", 6f, 4f, 6f, 2f);
            card.portrait = picture.gameObject.AddComponent<Image>();
            card.portrait.sprite = portrait;
            card.portrait.preserveAspect = true;
            card.portrait.raycastTarget = false;
            RectTransform key = KeyChip(art, (index + 1).ToString());
            key.anchorMin = key.anchorMax = key.pivot = new Vector2(0f, 1f);
            key.anchoredPosition = new Vector2(6f, -6f);
            if (stats.hitsAir) { // a plane in the art's bottom-right corner marks towers that hit air
                Image air = TdIcon(art, "air", 18f, TD_Palette.Tower(TD_TowerKind.Frost));
                air.rectTransform.anchorMin = air.rectTransform.anchorMax = air.rectTransform.pivot = new Vector2(1f, 0f);
                air.rectTransform.anchoredPosition = new Vector2(-8f, 6f);
                air.rectTransform.sizeDelta = new Vector2(18f, 18f);
            }

            // Locked: a level badge over the darkened portrait (TD_ShopCard.Set shows it, with the level).
            RectTransform locked = Fill(art, "Locked");
            Image lockBack = Rounded(locked, UIColorRole.Scrim, CardRadius - 4f, 0.55f, raycast: false);
            lockBack.raycastTarget = false;
            Column(locked.gameObject, 2f, null, TextAnchor.MiddleCenter);
            TdIcon(locked, IconSprite("lock") != null ? "lock" : "level", 34f, Theme.textPrimary);
            card.lockLabel = Overlay(Label(locked, "Level", "LV 3", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
            card.lockLabel.fontSize = 20f;
            card.lockGroup = locked.gameObject;
            locked.gameObject.SetActive(false);

            // Name and price only: the tower card (hover or select) carries the stats, with their labels and upgrades.
            RectTransform info = Fill(body, "Info", 12f, CardSize.y - 36f, 12f, 6f);
            Column(info.gameObject, 0f, null, TextAnchor.MiddleLeft);
            RectTransform head = Group(info, "Head", false, 6f, TextAnchor.MiddleLeft);
            Size(head, -1f, 24f);
            var title = Label(head, "Name", stats.name, UIText.Title, UIColorRole.TextPrimary);
            title.fontSize = 17f;
            // A long name shrinks rather than running into the price ("Artillery" beside "$360" on a narrow card).
            title.enableAutoSizing = true;
            title.fontSizeMin = 12f;
            title.fontSizeMax = 17f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Size(title, -1f, -1f, 1f);
            RectTransform cost = Group(head, "Cost", false, 3f, TextAnchor.MiddleRight);
            card.costGroup = cost.gameObject;
            card.costIcon = TdIcon(cost, "coins", 16f, Theme.currency);
            card.costLabel = Label(cost, "Cost", $"${stats.cost}", UIText.Strong, UIColorRole.Currency, TextAlignmentOptions.MidlineRight);
            Object.DestroyImmediate(card.costLabel.GetComponent<UIThemeColor>());
            return card;
        }

        // ---------------------------------------------------------------- focus card
        static void Info(RectTransform root, TD_Hud hud) {
            RectTransform holder = Pinned(root, "TowerInfo", new Vector2(1f, 0f), new Vector2(-18f, InfoBottom), new Vector2(360f, InfoHeight));
            holder.gameObject.AddComponent<CanvasGroup>();
            var info = holder.gameObject.AddComponent<TD_InfoPanel>();
            info.fader = holder.gameObject.AddComponent<TD_Fader>();
            hud.info = info;
            RectTransform panel = Fill(holder, "Card");
            Shadow(panel, 22f, 6f, 0.4f);
            Rounded(panel, UIColorRole.SurfaceRaised, CardRadius, raycast: false);

            RectTransform accent = Node(panel, "Accent");
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(0f, 1f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.offsetMin = new Vector2(0f, 14f);
            accent.offsetMax = new Vector2(4f, -14f);
            info.accentBar = accent.gameObject.AddComponent<Image>();
            info.accentBar.raycastTarget = false;

            RectTransform content = Fill(panel, "Content", 18f, 14f, 16f, 14f);
            Column(content.gameObject, 8f, null, TextAnchor.UpperLeft);
            info.content = content;
            info.contentInset = 28f; // the 14 + 14 above

            RectTransform header = Group(content, "Header", false, 12f, TextAnchor.MiddleLeft);
            RectTransform frame = Node(header, "Frame");
            Size(frame, 68f, 68f);
            Rounded(frame, UIColorRole.SurfaceInset, 10f, raycast: false);
            RectTransform picture = Fill(frame, "Portrait", 4f, 4f, 4f, 4f);
            info.portrait = picture.gameObject.AddComponent<Image>();
            info.portrait.preserveAspect = true;
            info.portrait.raycastTarget = false;
            RectTransform titles = Group(header, "Titles", true, 2f, TextAnchor.MiddleLeft);
            Size(titles, -1f, -1f, 1f);
            info.title = Label(titles, "Title", "Gunner", UIText.Title);
            info.subtitle = Label(titles, "Subtitle", "", UIText.Small, UIColorRole.TextSecondary);
            RectTransform stars = Group(titles, "Stars", false, 2f, TextAnchor.MiddleLeft);
            info.stars = new Image[TD_Rules.MaxLevel];
            for (int i = 0; i < info.stars.Length; i++) info.stars[i] = TdIcon(stars, "star", 18f, info.starOn);

            info.tagsLabel = Label(content, "Tags", "", UIText.Small, UIColorRole.TextMuted);
            Divider(content);
            info.damageValue = StatRow(content, "damage", "Damage", Theme.danger, out info.damageIcon);
            info.damageSprite = info.damageIcon.sprite;
            info.incomeSprite = IconSprite("coins");
            info.damageTint = info.damageIcon.color;
            info.incomeTint = TD_Palette.Star;
            info.rangeValue = StatRow(content, "range", "Range", Theme.accent, out _);
            info.rateValue = StatRow(content, "rate", "Fire rate", Theme.warning, out _);
            info.rangeRow = info.rangeValue.transform.parent.gameObject;
            info.rateRow = info.rateValue.transform.parent.gameObject;
            // Keyed lines: the same key cap as everywhere else, then the words (TD_InfoPanel sets both).
            RectTransform targetRow = Group(content, "TargetRow", false, 8f, TextAnchor.MiddleLeft);
            info.targetKeyCap = KeyCap(targetRow, "T", 20f);
            info.targetLabel = Label(targetRow, "Target", "", UIText.Small, UIColorRole.TextPrimary);
            info.targetRow = targetRow.gameObject;
            info.recordLabel = Label(content, "Record", "", UIText.Small, UIColorRole.TextSecondary);
            RectTransform sellRow = Group(content, "SellRow", false, 8f, TextAnchor.MiddleLeft);
            info.sellKeyCap = KeyCap(sellRow, "X", 20f);
            info.sellLabel = Label(sellRow, "Sell", "", UIText.Small, UIColorRole.TextSecondary);
            info.sellRow = sellRow.gameObject;

            RectTransform action = Node(content, "Action");
            Size(action, -1f, 38f, 1f);
            info.actionBack = Rounded(action, UIColorRole.Success, 10f, raycast: false);
            Object.DestroyImmediate(action.GetComponent<UIThemeColor>());
            Row(action.gameObject, 8f, Pad(12, 0), TextAnchor.MiddleCenter);
            info.actionKey = KeyChip(action, "E").gameObject;
            info.actionLock = TdIcon(action, "lock", 18f, Theme.textPrimary).gameObject;
            info.actionLock.SetActive(false);
            info.actionLabel = Label(action, "Label", "Build", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);

            // Level 3 towers: the two elite forms side by side, in place of the action and sell rows.
            RectTransform choices = Group(content, "EliteChoices", false, 8f, TextAnchor.MiddleLeft);
            Size(choices, -1f, 58f, 1f);
            info.choices = choices.gameObject;
            info.choiceBack = new Image[TD_Elites.PathCount];
            info.choiceKey = new TextMeshProUGUI[TD_Elites.PathCount];
            info.choiceLock = new GameObject[TD_Elites.PathCount];
            info.choiceChip = new GameObject[TD_Elites.PathCount];
            info.choiceName = new TextMeshProUGUI[TD_Elites.PathCount];
            info.choiceBlurb = new TextMeshProUGUI[TD_Elites.PathCount];
            for (int i = 0; i < TD_Elites.PathCount; i++) {
                RectTransform cell = Node(choices, $"Choice{i + 1}");
                Size(cell, -1f, 58f, 1f);
                info.choiceBack[i] = Rounded(cell, UIColorRole.SurfaceInset, 10f, raycast: false);
                Object.DestroyImmediate(cell.GetComponent<UIThemeColor>());
                Row(cell.gameObject, 5f, Pad(6, 4), TextAnchor.MiddleLeft);
                RectTransform key = KeyChip(cell, i == 0 ? "E" : "Z");
                info.choiceKey[i] = key.GetComponentInChildren<TextMeshProUGUI>();
                info.choiceChip[i] = key.gameObject;
                info.choiceLock[i] = TdIcon(cell, "lock", 18f, Theme.textSecondary).gameObject;
                info.choiceLock[i].SetActive(false);
                RectTransform words = Group(cell, "Words", true, 0f, TextAnchor.MiddleLeft);
                Size(words, -1f, -1f, 1f);
                info.choiceName[i] = Label(words, "Name", "", UIText.Strong, UIColorRole.TextPrimary);
                info.choiceName[i].fontSize = 14f;
                info.choiceBlurb[i] = Label(words, "Blurb", "", UIText.Small, UIColorRole.TextSecondary);
                info.choiceBlurb[i].fontSize = 13.5f;
                info.choiceBlurb[i].textWrappingMode = TextWrappingModes.Normal;
                info.choiceBlurb[i].overflowMode = TextOverflowModes.Truncate; // Inter has no ellipsis glyph
                info.choiceBlurb[i].maxVisibleLines = 2;
            }
            choices.gameObject.SetActive(false);
        }

        static TextMeshProUGUI StatRow(Transform parent, string icon, string label, Color tint, out Image iconImage) {
            RectTransform row = Group(parent, label, false, 10f, TextAnchor.MiddleLeft);
            Size(row, -1f, 24f);
            iconImage = TdIcon(row, icon, 20f, tint); // tinted so the three icon-only rows tell apart at a glance
            // Icon and number only, side by side: the icon names the stat, and the eye needn't cross the card.
            return Label(row, "Value", "", UIText.Strong, UIColorRole.TextPrimary);
        }

        // ---------------------------------------------------------------- messages
        static void PromptPill(RectTransform root, TD_Hud hud) {
            RectTransform pill = Pinned(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, CardSize.y + 48f), new Vector2(0f, 40f));
            Rounded(pill, UIColorRole.SurfaceRaised, 20f, StatusBarOpacity, raycast: false);
            Row(pill.gameObject, 8f, Pad(18, 0), TextAnchor.MiddleCenter);
            FitContent(pill.gameObject, true, false);
            pill.gameObject.AddComponent<CanvasGroup>();
            hud.prompt = pill.gameObject.AddComponent<TD_Fader>();
            hud.promptLabel = Label(pill, "Label", "", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            RectTransform cancel = Group(pill, "Cancel", false, 6f, TextAnchor.MiddleCenter);
            hud.promptKeyCap = KeyCap(cancel, "Q");
            Label(cancel, "Label", "Cancel", UIText.Strong, UIColorRole.TextSecondary);
            hud.promptCancel = cancel.gameObject;
        }

        static void ToastPill(RectTransform root, TD_Hud hud) {
            RectTransform pill = Pinned(root, "Toast", new Vector2(0.5f, 1f), new Vector2(0f, StatusTop - 172f), new Vector2(0f, 44f));
            Rounded(pill, UIColorRole.SurfaceRaised, 22f, StatusBarOpacity, raycast: false);
            Row(pill.gameObject, 10f, Pad(18, 0), TextAnchor.MiddleCenter);
            FitContent(pill.gameObject, true, false);
            pill.gameObject.AddComponent<CanvasGroup>();
            hud.toast = pill.gameObject.AddComponent<TD_Fader>();
            hud.toastIcon = TdIcon(pill, "upgrade", 22f, Theme.accent);
            hud.toastLabel = Label(pill, "Label", "", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.toastLabel.fontSize = 17f;
        }

        static void WaveBanner(RectTransform root, TD_Hud hud) {
            // Upper third, just under the toast row (so the two never touch), small enough to leave the road clear.
            RectTransform banner = Pinned(root, "WaveBanner", new Vector2(0.5f, 1f), new Vector2(0f, StatusTop - 228f), new Vector2(720f, 104f));
            banner.gameObject.AddComponent<CanvasGroup>();
            hud.banner = banner.gameObject.AddComponent<TD_Fader>();
            hud.banner.popScale = 0.8f;
            hud.banner.duration = 0.25f;
            // A dark pill hugging the words, so the banner reads over bright ground and towers.
            Rounded(banner, UIColorRole.SurfaceRaised, 28f, StatusBarOpacity, raycast: false);
            Column(banner.gameObject, 6f, Pad(32, 10), TextAnchor.MiddleCenter);
            FitContent(banner.gameObject, true, true);
            RectTransform head = Group(banner, "Head", false, 16f, TextAnchor.MiddleCenter);
            hud.bannerIcon = TdIcon(head, "wave", 40f, Theme.warning);
            hud.bannerTitle = Overlay(Label(head, "Title", "WAVE 1", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
            hud.bannerTitle.fontSize = 52f;
            hud.bannerTitle.characterSpacing = 4f;
            hud.bannerSubtitle = Overlay(Label(banner, "Subtitle", "", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
        }

        // ---------------------------------------------------------------- new enemies
        /// <summary>
        /// The new-enemy card at the left edge, centred a little high (clear of the shop, the level chip and the
        /// banner; the match summary that also uses this edge only shows after the game): a heading and up to
        /// two rows (wave 6 brings Shield Tanks and Tanks together), each portrait, name and trait, and its counter.
        /// </summary>
        static void EnemyIntro(RectTransform root, TD_Hud hud) {
            const float width = 360f, portrait = 64f;
            // The fader sits on an outer holder with the shadow and the card inside it, so the shadow fades
            // with the card (UIKit.Shadow makes the shadow a sibling of the panel it is given).
            RectTransform outer = Pinned(root, "EnemyIntro", new Vector2(0f, 0.5f), new Vector2(Theme.screenMargin, 140f), new Vector2(width, 0f));
            outer.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var intro = outer.gameObject.AddComponent<TD_EnemyIntro>();
            intro.fader = outer.gameObject.AddComponent<TD_Fader>();
            hud.enemyIntro = intro;
            RectTransform holder = Pinned(outer, "Card", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            Shadow(holder, 22f, 6f, 0.4f);
            Rounded(holder, UIColorRole.SurfaceRaised, CardRadius, raycast: false);
            Column(holder.gameObject, 10f, Pad(16, 14), TextAnchor.UpperLeft);
            FitContent(holder.gameObject, false, true);

            RectTransform head = Group(holder, "Head", false, 8f, TextAnchor.MiddleLeft);
            TdIcon(head, "enemy_boss", 20f, Theme.warning);
            intro.heading = Label(head, "Heading", "NEW ENEMY", UIText.Caption, UIColorRole.Warning);
            intro.heading.characterSpacing = 2f;
            intro.heading.fontSize = 14f;

            intro.rows = new TD_EnemyIntro.Row[2];
            for (int i = 0; i < intro.rows.Length; i++) {
                RectTransform row = Group(holder, $"Row{i + 1}", false, 12f, TextAnchor.UpperLeft);
                RectTransform frame = Node(row, "Frame");
                Size(frame, portrait, portrait);
                Image frameBack = Rounded(frame, UIColorRole.SurfaceInset, 10f, raycast: false);
                Object.DestroyImmediate(frameBack.GetComponent<UIThemeColor>()); // tinted per enemy by TD_EnemyIntro
                RectTransform picture = Fill(frame, "Portrait", 3f, 3f, 3f, 3f);
                var image = picture.gameObject.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                RectTransform text = Group(row, "Text", true, 2f, TextAnchor.UpperLeft);
                var title = Label(text, "Title", "Shield Tank", UIText.Strong, UIColorRole.TextPrimary);
                title.fontSize = 18f;
                var counter = Label(text, "Counter", "", UIText.Body, UIColorRole.TextSecondary);
                counter.fontSize = 15f;
                counter.textWrappingMode = TextWrappingModes.Normal;
                Size(title, width - 32f - portrait - 12f, -1f);
                Size(counter, width - 32f - portrait - 12f, -1f);
                intro.rows[i] = new TD_EnemyIntro.Row { root = row.gameObject, portrait = image, frame = frameBack, title = title, counter = counter };
            }
        }

        // ---------------------------------------------------------------- abilities
        /// <summary>The ability pills on the right edge, stacked above the tower card (index-aligned with TD_Ability).</summary>
        static readonly string[] TD_AbilityKeys = { "F", "V", "C", "H", "N" };

        static void Abilities(RectTransform root, TD_Hud hud) {
            hud.abilityPills = new TD_AbilityPill[TD_Abilities.Count];
            hud.abilityPillBottom = InfoBottom + InfoHeight + Gap;
            hud.abilityPillStep = AbilityPillSize.y + AbilityPillGap;
            for (int i = 0; i < hud.abilityPills.Length; i++) {
                var ability = (TD_Ability)i;
                float y = InfoBottom + InfoHeight + Gap + i * (AbilityPillSize.y + AbilityPillGap);
                RectTransform holder = Pinned(root, TD_Abilities.Get(ability).name, new Vector2(1f, 0f), new Vector2(-18f, y), AbilityPillSize);
                var pill = new TD_AbilityPill { group = holder.gameObject.AddComponent<CanvasGroup>() };
                pill.group.blocksRaycasts = false;
                RectTransform body = Fill(holder, "Body");
                pill.punch = body;
                Shadow(body, 18f, 5f, 0.35f);
                pill.back = Rounded(body, UIColorRole.Overlay, AbilityPillSize.y * 0.5f, raycast: false);
                Object.DestroyImmediate(body.GetComponent<UIThemeColor>()); // coloured by state at runtime
                Row(body.gameObject, 10f, Pad(14, 6), TextAnchor.MiddleLeft);
                RectTransform key = KeyChip(body, TD_AbilityKeys[i], 26f);
                pill.keyBack = key.GetComponent<Image>();
                pill.keyLabel = key.GetComponentInChildren<TextMeshProUGUI>();
                pill.icon = TdIcon(body, TD_Palette.AbilityIcon(ability), 28f, TD_Palette.Ability(ability));
                RectTransform text = Group(body, "Text", true, 0f, TextAnchor.MiddleLeft);
                Size(text, -1f, -1f, 1f);
                pill.nameLabel = Label(text, "Name", TD_Abilities.Get(ability).name, UIText.Strong, UIColorRole.TextPrimary);
                // Locked: a padlock and the unlock level ("🔒 11"), not "Lv 11" (which read as the ability's power).
                RectTransform state = Group(text, "State", false, 3f, TextAnchor.MiddleLeft);
                pill.lockIcon = TdIcon(state, "lock", 13f, Theme.textSecondary);
                pill.stateLabel = Label(state, "Label", "", UIText.Small, UIColorRole.TextSecondary);
                pill.stateLabel.fontSize = 14.5f;
                hud.abilityPills[i] = pill;
            }
        }

        // ---------------------------------------------------------------- mode vote
        /// <summary>The vote before wave 1: a title with the countdown, one card per mode (keys 1-3) and a hint line.</summary>
        static void ModeVote(RectTransform root, TD_Hud hud) {
            float width = TD_Modes.Count * ModeCardSize.x + (TD_Modes.Count - 1) * 16f;
            RectTransform panel = Pinned(root, "ModeVote", new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(width, ModeCardSize.y + 150f));
            panel.gameObject.AddComponent<CanvasGroup>();
            hud.votePanel = panel.gameObject.AddComponent<TD_Fader>();
            hud.votePanel.popScale = 0.9f;
            Column(panel.gameObject, 12f, null, TextAnchor.UpperCenter);
            // A dark backing behind the title, today's line and the hint, so they read over bright buildings.
            RectTransform backing = Fill(panel, "Backing", -24f, -18f, -24f, -12f);
            // As solid as the status bar: the portal effect and buildings swirl right behind the title.
            Rounded(backing, UIColorRole.SurfaceRaised, CardRadius, StatusBarOpacity, raycast: false);
            backing.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            backing.SetAsFirstSibling();
            hud.voteTitle = Overlay(Label(panel, "Title", "PICK A MODE", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
            hud.voteTitle.fontSize = 38f;
            hud.voteTitle.characterSpacing = 3f;
            // What today's modifier does, under the title, so the vote is made knowing it.
            hud.voteToday = Overlay(Label(panel, "Today", "", UIText.Body, UIColorRole.Warning, TextAlignmentOptions.Center));
            hud.voteToday.fontSize = 18f;
            RectTransform row = Group(panel, "Modes", false, 16f, TextAnchor.LowerCenter);
            Size(row, width, ModeCardSize.y + 14f);
            hud.modeCards = new TD_ModeCard[TD_Modes.Count];
            for (int i = 0; i < hud.modeCards.Length; i++) hud.modeCards[i] = ModeCard(row, (TD_Difficulty)i, i);
            hud.voteHint = Overlay(Label(panel, "Hint", "Press 1-3", UIText.Body, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
            hud.voteHint.fontSize = 17f;
        }

        static TD_ModeCard ModeCard(Transform parent, TD_Difficulty mode, int index) {
            var stats = TD_Modes.Get(mode);
            Color accent = TD_Palette.Mode(mode);
            RectTransform slot = Node(parent, stats.name);
            Size(slot, ModeCardSize.x, ModeCardSize.y + 14f);
            var card = slot.gameObject.AddComponent<TD_ModeCard>();
            card.group = slot.gameObject.AddComponent<CanvasGroup>();
            card.group.blocksRaycasts = false;

            RectTransform body = Node(slot, "Body");
            body.anchorMin = new Vector2(0f, 0f);
            body.anchorMax = new Vector2(1f, 0f);
            body.pivot = new Vector2(0.5f, 0f);
            body.sizeDelta = new Vector2(0f, ModeCardSize.y);
            card.body = body;
            Shadow(body, 22f, 6f, 0.45f);
            RectTransform outline = Fill(body, "Outline", -3f, -3f, -3f, -3f);
            card.outline = outline.gameObject.AddComponent<Image>();
            card.outline.sprite = Theme.roundedSprite;
            card.outline.type = Image.Type.Sliced;
            card.outline.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / (CardRadius + 3f);
            card.outline.raycastTarget = false;
            Rounded(Fill(body, "Background"), UIColorRole.SurfaceRaised, CardRadius, raycast: false);
            RectTransform bar = Node(body, "Accent");
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(18f, -5f);
            bar.offsetMax = new Vector2(-18f, 0f);
            card.accentBar = bar.gameObject.AddComponent<Image>();
            card.accentBar.raycastTarget = false;
            card.accentBar.color = accent;

            RectTransform content = Fill(body, "Content", 20f, 22f, 20f, 18f);
            // Centred, so a mode card (shorter content than a map card) keeps even space above and below.
            Column(content.gameObject, 8f, null, TextAnchor.MiddleCenter);
            RectTransform head = Group(content, "Head", false, 10f, TextAnchor.MiddleCenter);
            card.head = head.gameObject;
            RectTransform key = KeyChip(head, (index + 1).ToString(), 26f);
            card.keyLabel = key.GetComponentInChildren<TextMeshProUGUI>();
            card.icon = TdIcon(head, TD_Palette.ModeIcon(mode), 40f, accent);
            card.title = Label(content, "Title", stats.name.ToUpperInvariant(), UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            card.title.fontSize = 26f;
            card.title.characterSpacing = 2f;
            // The map vote's picture of the battlefield (hidden for modes), with its key chip in the corner.
            RectTransform picture = Node(content, "Picture");
            Size(picture, ModeCardSize.x - 40f, MapPictureHeight);
            Image pictureBack = Rounded(picture, UIColorRole.SurfaceInset, CardRadius - 4f, raycast: false);
            pictureBack.raycastTarget = false;
            RectTransform pictureArt = Fill(picture, "Art", 2f, 2f, 2f, 2f);
            card.picture = pictureArt.gameObject.AddComponent<Image>();
            card.picture.preserveAspect = false;
            card.picture.raycastTarget = false;
            RectTransform pictureKey = KeyChip(picture, (index + 1).ToString(), 24f);
            pictureKey.anchorMin = pictureKey.anchorMax = pictureKey.pivot = new Vector2(0f, 1f);
            pictureKey.anchoredPosition = new Vector2(8f, -8f);
            card.pictureGroup = picture.gameObject;
            picture.gameObject.SetActive(false);
            card.blurb = Label(content, "Blurb", stats.blurb, UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Top); // top-aligned: one- and two-line blurbs start level
            card.blurb.textWrappingMode = TextWrappingModes.Normal;
            card.blurb.fontSize = 16f;
            Size(card.blurb, ModeCardSize.x - 40f, 58f);
            RectTransform starRow = Group(content, "Stars", false, 6f, TextAnchor.MiddleCenter);
            card.starRow = starRow.gameObject;
            card.stars = new Image[TD_Rules.MaxStars];
            for (int i = 0; i < card.stars.Length; i++) card.stars[i] = TdIcon(starRow, "star", 26f, card.starOff);
            card.best = Label(content, "Best", "", UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            card.votes = Label(content, "Votes", "", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);

            // The lock sits where the blurb, stars and votes were (all hidden while locked), under the
            // dimmed title, so nothing overlaps.
            RectTransform locked = Fill(body, "Locked");
            locked.anchorMax = new Vector2(1f, 0.6f);
            Column(locked.gameObject, 6f, Pad(18, 0), TextAnchor.MiddleCenter);
            TdIcon(locked, IconSprite("lock") != null ? "lock" : "level", 44f, Theme.textPrimary);
            card.lockLabel = Overlay(Label(locked, "Hint", stats.lockedHint, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center));
            card.lockLabel.textWrappingMode = TextWrappingModes.Normal;
            Size(card.lockLabel, ModeCardSize.x - 40f, -1f);
            card.lockGroup = locked.gameObject;
            locked.gameObject.SetActive(false);
            return card;
        }

        static void Result(RectTransform root, TD_Hud hud) {
            RectTransform scrimRect = Fill(root, "Result");
            var scrim = scrimRect.gameObject.AddComponent<Image>();
            scrim.raycastTarget = false;
            Paint(scrim, UIColorRole.Scrim, 0.6f);
            scrimRect.gameObject.AddComponent<CanvasGroup>();
            hud.result = scrimRect.gameObject.AddComponent<TD_Fader>();

            RectTransform card = Panel(scrimRect, "Card", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(560f, 370f), UIColorRole.SurfaceRaised, 18f);
            Column(card.gameObject, 10f, Pad(32, 26), TextAnchor.MiddleCenter);
            hud.resultMode = Label(card, "Mode", "NORMAL", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.Center);
            Object.DestroyImmediate(hud.resultMode.GetComponent<UIThemeColor>()); // the mode's colour, set at runtime
            hud.resultMode.characterSpacing = 3f;
            hud.resultMode.fontSize = 14f;
            hud.resultIcon = TdIcon(card, "trophy", 76f, Theme.currency);
            hud.resultTitle = Label(card, "Title", "VICTORY", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.resultTitle.fontSize = 44f;
            RectTransform stars = Group(card, "Stars", false, 10f, TextAnchor.MiddleCenter);
            hud.resultStars = new Image[TD_Rules.MaxStars];
            for (int i = 0; i < hud.resultStars.Length; i++) hud.resultStars[i] = TdIcon(stars, "star", 46f, hud.starOff);
            hud.resultSubtitle = Label(card, "Subtitle", "", UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            hud.resultSubtitle.fontSize = 18f;
            // How the game went in one line: the base left and what the next star needs, or what broke through.
            hud.resultStats = Label(card, "Stats", "", UIText.Body, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            hud.resultStats.fontSize = 15f;
            hud.resultRecord = Label(card, "Record", "", UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            hud.resultRecord.fontSize = 15f;
            hud.resultCountdown = Label(card, "Countdown", "", UIText.Body, UIColorRole.TextMuted, TextAlignmentOptions.Center); // Body: Caption would shout "12S"
            hud.resultCountdown.fontSize = 14f;
            FitContent(card.gameObject, false, true); // as tall as its lines: a loss has fewer than a win
        }
#endif
    }
}
