using UnityEngine;
#if !UNITY_SERVER
using System.IO;
using System.Linq;
using RyanAssets.GameFeel;
using RyanAssets.Retention.Client;
using RyanAssets.Retention.Editor;
using RyanAssets.Shop.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine.UI;
using Universes.UniverseData.hide_and_seek.Client;
using static RyanAssets.UI.Editor.UIKit;
#endif

namespace Universes.UniverseData.hide_and_seek.Editor {
    /// <summary>
    /// Generates the Hide and Seek HUD prefab from the shared UITheme (fonts, rounded
    /// panels, shadows, Material icons), laid out around the shared top bar, chat and player list:
    /// <list type="bullet">
    /// <item>top centre: round card with phase, timer and countdown bar between hiders and seekers left;</item>
    /// <item>bottom left: role card (icon, role, what to do now) and the room you're in;</item>
    /// <item>bottom centre: tag prompt (seekers) or taunt prompt (hiders); right: tag feed; top centre: toasts; left middle:
    /// the results banner with every survivor's hiding spot;</item>
    /// <item>full screen: the seekers' blindfold countdown (the hider's heartbeat vignette is the kit's ScreenFx danger overlay);</item>
    /// <item>bottom centre: the ability bar (keys 1-3); next to the room chip: round points; under the round card: the map event;</item>
    /// <item>the shared retention HUD (<see cref="RetentionHudAuthoring"/>) nested in, its level chip and challenges bottom right.</item>
    /// </list>
    /// The prefab also carries the game's client-side feel: sounds (Audio/, credited in CREDITS.md), the
    /// heartbeat, seeker footsteps, the manor ambience and the candle flicker.
    /// Edit this script, not the prefab, then run Ryan > Hide and Seek > Build Client Assets.
    /// </summary>
    public static class HS_HudAuthoring {
        public const string PrefabPath = HS_Authoring.Root + "/Prefabs/HideAndSeekHUD.prefab";

        // Icon names (Packages/com.ryan.ui/Runtime/UI/Theme/Icons/icon_<name>.png).
        const string HiderIcon = "directions_run", SeekerIcon = "search", CaughtIcon = "pan_tool", SpectatorIcon = "visibility",
            WaitingIcon = "groups", HidingIcon = "visibility_off", SeekingIcon = "search", ResultsIcon = "emoji_events",
            PingIcon = "my_location", TagIcon = "pan_tool", DoorIcon = "door_front", InfoIcon = "timer", LocationIcon = "home", TimerIcon = "timer",
            PointsIcon = "star",
            // The map events and the pumpkins share the abilities' game-icons silhouettes, so everything that
            // happens in the round reads as one family next to the Material chrome icons.
            TauntIcon = "megaphone", BlackoutIcon = "moon", FrenzyIcon = "siren", ShuffleIcon = "cycle", PumpkinIcon = "pumpkin",
            FreezeIcon = "snowflake", GoldenIcon = "pumpkin", MidnightIcon = "pocket_watch";

        const string AudioFolder = HS_Authoring.Root + "/Audio";
        /// <summary>The kit's edge-only vignette (clear centre), reused for the blended hider's tint.</summary>
        const string EdgeVignette = "Packages/com.ryan.gameframework/Runtime/GameFeel/Generated/Textures/screen_danger_vignette.png";
        const string KitAudioFolder = "Packages/com.ryan.gameframework/Runtime/GameFeel/Audio";

        public static GameObject Build() {
#if UNITY_SERVER
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            // Hats first: the shop's cards show their pictures.
            HS_HatModel[] hats = HS_HatAuthoring.Build();
            RectTransform canvas = Canvas("HideAndSeekHUD", 25);
            var hud = canvas.gameObject.AddComponent<HS_ClientController>();
            BuildHeartbeat(canvas, hud);
            BuildBlindfold(canvas, hud);
            BuildRoundCard(canvas, hud);
            BuildRoleCard(canvas, hud);
            BuildTagPrompt(canvas, hud);
            BuildTauntPrompt(canvas, hud);
            BuildDoorPrompt(canvas, hud);
            BuildFeed(canvas, hud);
            BuildToast(canvas, hud);
            BuildAlert(canvas, hud);
            BuildBanner(canvas, hud);
            BuildPointsChip(canvas, hud);
            BuildEventChip(canvas, hud);
            BuildAbilityBar(canvas, hud);
            BuildRetention(canvas, hud);
            BuildShop(canvas, hud);
            hud.hiderIcon = UIThemeAssets.Icon(HiderIcon);
            hud.seekerIcon = UIThemeAssets.Icon(SeekerIcon);
            hud.caughtIcon = UIThemeAssets.Icon(CaughtIcon);
            hud.spectatorIcon = UIThemeAssets.Icon(SpectatorIcon);
            hud.waitingIcon = UIThemeAssets.Icon(WaitingIcon);
            hud.hidingIcon = UIThemeAssets.Icon(HidingIcon);
            hud.seekingIcon = UIThemeAssets.Icon(SeekingIcon);
            hud.resultsIcon = UIThemeAssets.Icon(ResultsIcon);
            hud.pingIcon = UIThemeAssets.Icon(PingIcon);
            hud.tagIcon = UIThemeAssets.Icon(TagIcon);
            hud.infoIcon = UIThemeAssets.Icon(InfoIcon);
            hud.tauntIcon = UIThemeAssets.Icon(TauntIcon);
            hud.blackoutIcon = UIThemeAssets.Icon(BlackoutIcon);
            hud.frenzyIcon = UIThemeAssets.Icon(FrenzyIcon);
            hud.shuffleIcon = UIThemeAssets.Icon(ShuffleIcon);
            hud.freezeIcon = UIThemeAssets.Icon(FreezeIcon);
            hud.goldenIcon = UIThemeAssets.Icon(GoldenIcon);
            hud.midnightIcon = UIThemeAssets.Icon(MidnightIcon);
            hud.pumpkinIcon = UIThemeAssets.Icon(PumpkinIcon);
            hud.abilityIcons = new Sprite[HS_Abilities.Count];
            for (int i = 1; i < HS_Abilities.Count; i++) hud.abilityIcons[i] = UIThemeAssets.Icon(HS_Abilities.Info((HS_Ability)i).Icon);
            AssignSounds(hud);
            BuildFootsteps(canvas, hud);
            BuildAmbience(canvas, hud);
            var flicker = canvas.gameObject.AddComponent<HS_LightFlicker>();
            BuildAbilityFeel(canvas, hud);
            BuildBlackout(canvas, hud, flicker);
            canvas.gameObject.AddComponent<HS_Hats>().Configure(hats, canvas.GetComponent<HS_AbilityFeel>());
            return SavePrefab(canvas.gameObject, PrefabPath);
#endif
        }

#if !UNITY_SERVER
        // ---------------------------------------------------------------- sounds
        static AudioClip Clip(string folder, string name) {
            string path = $"{folder}/{name}.ogg";
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException($"[HideAndSeek] Missing sound {path}.");
        }

        /// <summary>A game sound from this game's Audio folder. Distances are world units (0 = the kit's default).</summary>
        static SfxSound Sound(float volume, float pitchJitter, float minInterval, float minDistance, float maxDistance, params string[] clips) =>
            Sound(AudioFolder, volume, pitchJitter, minInterval, minDistance, maxDistance, clips);

        static SfxSound Sound(string folder, float volume, float pitchJitter, float minInterval, float minDistance, float maxDistance, params string[] clips) => new() {
            clips = clips.Select(c => Clip(folder, c)).ToArray(),
            volume = volume,
            volumeJitter = 0.1f,
            pitchJitterSemitones = pitchJitter,
            minInterval = minInterval,
            minDistance = minDistance,
            maxDistance = maxDistance,
        };

        static void AssignSounds(HS_ClientController hud) {
            hud.startSound = Sound(KitAudioFolder, 0.7f, 0.5f, 0.1f, 0f, 0f, "whoosh_1", "whoosh_2");
            hud.pingSound = Sound(KitAudioFolder, 0.6f, 0.3f, 0.2f, 0f, 0f, "alarm");
            // The tag sting is heard in 3D by bystanders, across a couple of rooms.
            hud.tagSting = Sound(0.85f, 0f, 0.15f, 12f, 120f, "sting_tag");
            hud.lastHiderSting = Sound(0.9f, 0f, 0.5f, 0f, 0f, "sting_last_hider");
            hud.lastHiderVoice = Sound(0.9f, 0f, 0.5f, 0f, 0f, "voice_hurry_up");
            // Taunts must carry: a seeker anywhere in the house hears roughly where it came from.
            hud.tauntSound = Sound(1f, 1.5f, 0.3f, 15f, 170f, HS_Cosmetics.TauntOrClassic(HS_Cosmetics.ClassicTaunt).Clips);
            // The shop's taunts carry as far; a little less pitch jitter, since several of them are tunes.
            hud.tauntSounds = HS_Cosmetics.Taunts.Where(t => t.Id != HS_Cosmetics.ClassicTaunt)
                .Select(t => new HS_TauntSound { id = t.Id, sound = Sound(1f, 0.5f, 0.3f, 15f, 170f, t.Clips) }).ToArray();
            hud.blindTick = Sound(0.55f, 0.2f, 0.2f, 0f, 0f, "tick");
            hud.pointsSound = Sound(KitAudioFolder, 0.55f, 1f, 0.1f, 0f, 0f, "coin");
            hud.eventSound = Sound(KitAudioFolder, 0.8f, 0f, 0.5f, 0f, 0f, "horn");
            hud.recordSound = Sound(KitAudioFolder, 0.8f, 0f, 0.5f, 0f, 0f, "level_up");
            // Closet doors: a creak you can place from the next room, and a wooden bang when one shuts.
            hud.doorOpenSound = Sound(0.9f, 1.5f, 0.1f, 10f, 90f, "door_creak_1", "door_creak_2");
            hud.doorCloseSound = Sound(KitAudioFolder, 0.8f, 1.5f, 0.1f, 10f, 90f, "build_1", "build_2", "build_3");
            // Pumpkins: the grab carries across the house (that is the risk), a snuff a room or so, a new one lights up softly.
            hud.pumpkinCollectSound = Sound(KitAudioFolder, 0.9f, 1f, 0.1f, 14f, 150f, "pickup");
            hud.pumpkinSnuffSound = Sound(KitAudioFolder, 0.6f, 1.5f, 0.1f, 8f, 60f, "hit_1", "hit_2", "hit_3");
            hud.pumpkinAppearSound = Sound(KitAudioFolder, 0.45f, 1f, 0.2f, 6f, 45f, "whoosh_1", "whoosh_2");
            // Gold Rush: the gold pumpkin's chime is how players find it, so it carries over most of the manor.
            hud.goldenChime = Sound(KitAudioFolder, 0.75f, 0f, 0.5f, 15f, 220f, "coin");
            hud.goldenGrabSound = Sound(KitAudioFolder, 0.9f, 0f, 0.2f, 0f, 0f, "purchase_1", "purchase_2");
        }

        /// <summary>Ability sounds from the kit's library; 3D ones carry about a room or two (world units).</summary>
        static void BuildAbilityFeel(RectTransform canvas, HS_ClientController hud) {
            var feel = canvas.gameObject.AddComponent<HS_AbilityFeel>();
            // The blended hider's view: a cold edge tint behind every HUD element (first child), clear in the middle.
            RectTransform tint = Fill(canvas, "BlendVignette");
            tint.SetAsFirstSibling();
            var tintImage = tint.gameObject.AddComponent<Image>();
            tintImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(EdgeVignette)
                ?? throw new FileNotFoundException($"[HideAndSeek] Missing {EdgeVignette}; rebuild the GameFeel assets.");
            tintImage.color = new Color(0.45f, 0.8f, 1f, 1f);
            tintImage.raycastTarget = false;
            var tintGroup = tint.gameObject.AddComponent<CanvasGroup>();
            tintGroup.alpha = 0f;
            tintGroup.blocksRaycasts = tintGroup.interactable = false;
            Wire(feel, ("controller", hud), ("bar", hud.abilityBar), ("blendVignette", tintGroup),
                ("dashSound", Sound(KitAudioFolder, 0.75f, 1f, 0.1f, 10f, 70f, "whoosh_1", "whoosh_2")),
                ("blendSound", Sound(KitAudioFolder, 0.6f, 0.5f, 0.2f, 0f, 0f, "pickup")),
                ("radarSound", Sound(KitAudioFolder, 0.7f, 0f, 0.2f, 12f, 90f, "countdown_beep")),
                ("flashSound", Sound(KitAudioFolder, 0.8f, 1f, 0.1f, 10f, 80f, "hit_1", "hit_2", "hit_3")),
                ("dazzledSound", Sound(KitAudioFolder, 0.6f, 0f, 0.2f, 0f, 0f, "explosion_1")));
        }

        static void BuildBlackout(RectTransform canvas, HS_ClientController hud, HS_LightFlicker flicker) {
            var blackout = canvas.gameObject.AddComponent<HS_Blackout>();
            Wire(blackout, ("controller", hud), ("flicker", flicker),
                ("powerDown", Sound(KitAudioFolder, 0.7f, 0f, 0.5f, 0f, 0f, "explosion_large_1")),
                ("powerUp", Sound(KitAudioFolder, 0.6f, 0f, 0.5f, 0f, 0f, "build_1")));
        }

        /// <summary>Sets serialized fields (private ones included) on a component the prefab is built with.</summary>
        static void Wire(Object target, params (string field, object value)[] fields) {
            var so = new SerializedObject(target);
            foreach (var (field, value) in fields) {
                SerializedProperty property = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name} has no serialized field '{field}'.");
                if (value is Object reference) property.objectReferenceValue = reference;
                else property.boxedValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static AudioSource Loop(RectTransform canvas, string name, string clip, float volume, float spatialBlend, float minDistance = 1f, float maxDistance = 500f) {
            var go = new GameObject(name, typeof(AudioSource));
            go.transform.SetParent(canvas, false);
            var source = go.GetComponent<AudioSource>();
            source.clip = Clip(AudioFolder, clip);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = UITheme.Active.soundGroup;
            return source;
        }

        static void BuildAmbience(RectTransform canvas, HS_ClientController hud) {
            var ambience = canvas.gameObject.AddComponent<HS_Ambience>();
            AudioSource wind = Loop(canvas, "Wind", "wind_loop", 0.5f, 0f);
            // The clock is heard through the foyer and the rooms beside it (world units).
            AudioSource clock = Loop(canvas, "Clock", "clock_loop", 0.7f, 1f, 8f, 70f);
            // Door creaks belong to the real closet doors now, so the house's random creaks never fake one.
            // Midnight's stroke of twelve rings from the clock across the whole manor.
            Wire(ambience, ("controller", hud), ("wind", wind), ("clock", clock), ("midnightBell", Sound(1f, 0f, 1f, 30f, 320f, "midnight_bell")),
                ("creaks", Sound(0.55f, 2f, 1f, 6f, 60f, "creak_1", "creak_2", "creak_3")));
        }

        static void BuildFootsteps(RectTransform canvas, HS_ClientController hud) {
            var footsteps = canvas.gameObject.AddComponent<HS_SeekerFootsteps>();
            // Heavy wooden thuds that carry through floors and walls.
            Wire(footsteps, ("controller", hud), ("step", Sound(0.9f, 1.5f, 0.05f, 10f, 90f, "seeker_step_1", "seeker_step_2", "seeker_step_3", "seeker_step_4", "seeker_step_5")));
        }

        /// <summary>The hider's heartbeat; its vignette is the kit's danger overlay, which sits under every HUD.</summary>
        static void BuildHeartbeat(RectTransform canvas, HS_ClientController hud) {
            var heartbeat = canvas.gameObject.AddComponent<HS_Heartbeat>();
            Wire(heartbeat, ("controller", hud), ("beat", Sound(0.9f, 0f, 0.15f, 0f, 0f, "heartbeat")));
        }

        /// <summary>Graphics whose colour the controller sets at runtime must not follow a theme slot.</summary>
        static T Free<T>(T graphic) where T : Graphic {
            if (graphic.TryGetComponent(out UIThemeColor themeColor)) Object.DestroyImmediate(themeColor);
            return graphic;
        }

        /// <summary>
        /// A full-screen, non-blocking layer that one panel and its shadow live in. Shadows are siblings of
        /// their panel, so the layer (not the panel) gets the fader, or a hidden panel leaves its shadow behind.
        /// </summary>
        static RectTransform Layer(RectTransform canvas, string name) => Fill(canvas, name + "Layer");

        static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, UIColorRole role = UIColorRole.Surface, float radius = 16f) {
            RectTransform card = Pinned(parent, name, anchor, position, size);
            Shadow(card, 24f, 6f, 0.35f);
            Rounded(card, role, radius, raycast: false);
            return card;
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, UIText style, UIColorRole role, TextAlignmentOptions align, Vector2 min, Vector2 max) {
            TextMeshProUGUI label = Text(parent, name, text, style, role, align);
            label.rectTransform.anchorMin = min;
            label.rectTransform.anchorMax = max;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        static Image PlaceIcon(Transform parent, string icon, float size, Vector2 anchor, Vector2 position, UIColorRole role = UIColorRole.TextPrimary) {
            Image image = Icon(parent, icon, size, role);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            return image;
        }

        // ---------------------------------------------------------------- round card
        static void BuildRoundCard(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Round");
            RectTransform card = Card(layer, "RoundCard", new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(460f, 96f), UIColorRole.Overlay, 20f);
            hud.roundCard = Fader(layer, false);

            // Centre: phase over timer, countdown bar along the bottom.
            RectTransform centre = Pinned(card, "Phase", new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(200f, 84f));
            RectTransform phaseRow = Pinned(centre, "PhaseRow", new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(200f, 24f));
            Row(phaseRow.gameObject, 6f, Pad(0), TextAnchor.MiddleCenter);
            hud.phaseIcon = Free(Icon(phaseRow, HidingIcon, 18f));
            hud.phaseLabel = Free(Text(phaseRow, "PhaseLabel", "WAITING", UIText.Caption, UIColorRole.TextSecondary, TextAlignmentOptions.Center));
            hud.phaseLabel.characterSpacing = 6f;
            hud.timerLabel = Label(centre, "Timer", "0:00", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center, new Vector2(0f, 0.12f), new Vector2(1f, 0.74f));
            hud.timerLabel.fontSize = 40f;
            hud.timerLabel.fontStyle = FontStyles.Bold;

            RectTransform track = Pinned(card, "CountdownTrack", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(180f, 6f));
            Rounded(track, UIColorRole.SurfaceInset, 3f, raycast: false);
            RectTransform fill = Fill(track, "Fill");
            var fillImage = Free(Rounded(fill, UIColorRole.Warning, 3f, raycast: false));
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;
            hud.timerFill = fillImage;

            hud.hidersLabel = TeamCounter(card, "Hiders", HiderIcon, UIColorRole.Success, new Vector2(0f, 0.5f), new Vector2(16f, 0f));
            hud.seekersLabel = TeamCounter(card, "Seekers", SeekerIcon, UIColorRole.Danger, new Vector2(1f, 0.5f), new Vector2(-16f, 0f));
        }

        /// <summary>An icon badge and a big count on one side of the round card.</summary>
        static TMP_Text TeamCounter(RectTransform card, string caption, string icon, UIColorRole color, Vector2 anchor, Vector2 position) {
            RectTransform box = Pinned(card, caption, anchor, position, new Vector2(110f, 76f));
            RectTransform badge = Pinned(box, "Badge", new Vector2(anchor.x, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            Rounded(badge, color, 22f, 0.18f, raycast: false);
            PlaceIcon(badge, icon, 26f, new Vector2(0.5f, 0.5f), Vector2.zero, color);
            bool left = anchor.x < 0.5f;
            var align = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            Vector2 min = left ? new Vector2(0.46f, 0.38f) : new Vector2(0f, 0.38f), max = left ? new Vector2(1f, 0.95f) : new Vector2(0.54f, 0.95f);
            // The badge's icon names the side; no caption under the count.
            TMP_Text count = Label(box, "Count", "-", UIText.Title, UIColorRole.TextPrimary, align, new Vector2(min.x, 0.12f), max);
            count.fontSize = 30f;
            return count;
        }

        // ---------------------------------------------------------------- role card and location
        static void BuildRoleCard(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Role");
            RectTransform card = Card(layer, "RoleCard", Vector2.zero, new Vector2(16f, 16f), new Vector2(300f, 88f), UIColorRole.Overlay, 18f);
            hud.roleCard = Fader(layer, false);
            hud.roleCardRect = card;
            RectTransform accent = Pinned(card, "Accent", new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, 64f));
            hud.roleAccent = Free(Rounded(accent, UIColorRole.Success, 3f, raycast: false));
            RectTransform badge = Pinned(card, "Badge", new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(56f, 56f));
            Rounded(badge, UIColorRole.SurfaceInset, 28f, raycast: false);
            hud.roleIcon = Free(PlaceIcon(badge, HiderIcon, 32f, new Vector2(0.5f, 0.5f), Vector2.zero));
            hud.roleTitle = Free(Label(card, "Role", "HIDER", UIText.Title, UIColorRole.Success, TextAlignmentOptions.MidlineLeft, new Vector2(0.32f, 0.48f), new Vector2(0.96f, 0.86f)));
            hud.roleTitle.fontSize = 24f;
            hud.roleTitle.overflowMode = TextOverflowModes.Overflow; // a tight one-word line: never let TMP truncate it away
            hud.roleHint = Label(card, "Hint", "", UIText.Strong, UIColorRole.TextSecondary, TextAlignmentOptions.TopLeft, new Vector2(0.32f, 0.14f), new Vector2(0.96f, 0.46f));
            // One line of keys and single words ("E tag  1-3 tools"), never a sentence.
            hud.roleHint.textWrappingMode = TextWrappingModes.NoWrap;
            hud.roleHint.overflowMode = TextOverflowModes.Overflow;
            // The text column starts after the badge at a fixed inset, so the card can hug its text (the controller sets
            // its width: HS_ClientController.roleCardWidth).
            foreach (TMP_Text label in new[] { hud.roleTitle, hud.roleHint }) {
                RectTransform rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
                rect.anchorMax = new Vector2(1f, rect.anchorMax.y);
                rect.offsetMin = new Vector2(RoleTextLeft, 0f);
                rect.offsetMax = new Vector2(-RoleTextRight, 0f);
            }
            hud.roleTextInset = RoleTextLeft + RoleTextRight;

            // The room chip and the points chip share one row over the role card, each hugging its text; the points
            // chip is hidden between rounds and the row closes up around it (a hidden fader deactivates its chip).
            RectTransform chipLayer = Layer(canvas, "Location");
            RectTransform row = Pinned(chipLayer, "Chips", Vector2.zero, new Vector2(16f, 126f), new Vector2(300f, ChipHeight));
            Row(row.gameObject, ChipGap, Pad(0), TextAnchor.MiddleLeft);
            FitContent(row.gameObject, true, false);
            chipsRow = row;
            RectTransform chip = Chip(row, "LocationChip", LocationIcon, UIColorRole.Accent);
            hud.locationLabel = Text(chip, "Room", "Living Room", UIText.Strong, UIColorRole.TextPrimary);
            hud.locationLabel.textWrappingMode = TextWrappingModes.NoWrap;
            hud.locationLabel.overflowMode = TextOverflowModes.Overflow;
            hud.locationChip = Fader(chipLayer, false);
        }

        /// <summary>Where the role card's text column starts (after the accent and badge) and its right margin.</summary>
        const float RoleTextLeft = 98f, RoleTextRight = 20f;

        /// <summary>The row the room and points chips sit in (BuildRoleCard makes it, BuildPointsChip adds to it).</summary>
        static RectTransform chipsRow;
        const float ChipHeight = 38f, ChipGap = 8f;

        /// <summary>
        /// A pill that hugs its icon and label, on the Surface plate (Overlay's see-through alpha vanishes over a dark
        /// room), with its shadow inside it so the row's layout ignores the shadow.
        /// </summary>
        static RectTransform Chip(RectTransform row, string name, string icon, UIColorRole iconRole) {
            RectTransform chip = Node(row, name);
            Size(chip, -1f, ChipHeight);
            Image shade = Shadow(chip, 16f, 4f, 0.3f);
            shade.rectTransform.SetParent(chip, false);
            shade.rectTransform.SetAsFirstSibling();
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = new Vector2(-16f, -20f);
            shade.rectTransform.offsetMax = new Vector2(16f, 12f);
            if (shade.TryGetComponent(out UIShadowFollower follower)) Object.DestroyImmediate(follower);
            shade.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Rounded(chip, UIColorRole.Surface, ChipHeight / 2f, raycast: false);
            Row(chip.gameObject, 8f, Pad((int)ChipPadding, 0), TextAnchor.MiddleLeft);
            Icon(chip, icon, 18f, iconRole);
            return chip;
        }

        // ---------------------------------------------------------------- prompt, feed, toast, banner
        /// <summary>A key cap big enough to read at a glance: the prompts say little else.</summary>
        /// <remarks>
        /// On a coloured pill (the red tag prompt) the kit's faint white cap washes out to pink, so
        /// <paramref name="solidCap"/> makes it a near-black cap that the white letter reads against.
        /// </remarks>
        const float SolidCapOpacity = 1f;

        static void Key(Transform parent, string key, UIColorRole foreground, bool solidCap = false) {
            RectTransform cap = KeyHint(parent, key, foreground);
            Size(cap, -1f, KeyCapHeight, 0f);
            var label = cap.GetComponentInChildren<TMP_Text>();
            label.fontSize = KeyCapFontSize;
            label.fontStyle = FontStyles.Bold;
            // A single letter sits on a square cap, the same on every prompt.
            if (key.Length == 1) Size(cap, KeyCapHeight, KeyCapHeight, 0f);
            if (solidCap) Paint(cap.GetComponent<Image>(), UIColorRole.Overlay, SolidCapOpacity);
        }

        const float KeyCapHeight = 28f, KeyCapFontSize = 16f;

        static void BuildTagPrompt(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Tag");
            RectTransform prompt = Pinned(layer, "TagPrompt", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(380f, 52f));
            Shadow(prompt, 20f, 6f, 0.4f);
            Rounded(prompt, UIColorRole.Danger, 26f, raycast: false);
            Row(prompt.gameObject, 10f, Pad(16, 0), TextAnchor.MiddleCenter);
            Key(prompt, "E", UIColorRole.TextPrimary, solidCap: true);
            Icon(prompt, TagIcon, 22f, UIColorRole.OnAccent);
            hud.tagLabel = Text(prompt, "Label", "Tag", UIText.Strong, UIColorRole.OnAccent, TextAlignmentOptions.MidlineLeft);
            hud.tagLabel.fontSize = 18f;
            FitContent(prompt.gameObject, true, false); // the pill hugs "E  Tag Bramble"
            hud.tagPrompt = Fader(layer, false);
        }

        /// <summary>Hiders' taunt prompt, in the tag prompt's place (nobody sees both): key, label and a recharge bar.</summary>
        static void BuildTauntPrompt(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Taunt");
            RectTransform prompt = Pinned(layer, "TauntPrompt", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(230f, 52f));
            Shadow(prompt, 20f, 6f, 0.4f);
            Rounded(prompt, UIColorRole.Overlay, 26f, raycast: false);
            RectTransform row = Fill(prompt, "Row", 16f, 0f, 16f, 6f);
            Row(row.gameObject, 10f, Pad(0), TextAnchor.MiddleCenter);
            Key(row, "R", UIColorRole.TextPrimary);
            Icon(row, TauntIcon, 22f, UIColorRole.Warning);
            hud.tauntLabel = Text(row, "Label", "Taunt", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
            hud.tauntLabel.fontSize = 17f;
            RectTransform track = Pinned(prompt, "RechargeTrack", new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(170f, 4f));
            Rounded(track, UIColorRole.SurfaceInset, 2f, raycast: false);
            var fill = Rounded(Fill(track, "Fill"), UIColorRole.Warning, 2f, raycast: false);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            hud.tauntFill = fill;
            hud.tauntPrompt = Fader(layer, false);
        }

        /// <summary>
        /// The closet-door prompt: neutral, with a door icon, and a row above the tag and taunt prompts so a hider
        /// sees "R Taunt" and "E Shut in" together.
        /// </summary>
        static void BuildDoorPrompt(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Door");
            RectTransform prompt = Pinned(layer, "DoorPrompt", new Vector2(0.5f, 0f), new Vector2(0f, 212f), new Vector2(380f, 48f));
            Shadow(prompt, 20f, 6f, 0.4f);
            Rounded(prompt, UIColorRole.Overlay, 24f, raycast: false);
            Row(prompt.gameObject, 10f, Pad(16, 0), TextAnchor.MiddleCenter);
            Key(prompt, "E", UIColorRole.TextPrimary);
            Icon(prompt, DoorIcon, 22f, UIColorRole.Accent);
            hud.doorLabel = Text(prompt, "Label", "Shut", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
            hud.doorLabel.fontSize = 17f;
            FitContent(prompt.gameObject, true, false); // one word ("Shut", "Search"): a small pill
            hud.doorPrompt = Fader(layer, false);
        }

        static void BuildFeed(RectTransform canvas, HS_ClientController hud) {
            RectTransform list = Pinned(canvas, "TagFeed", new Vector2(1f, 0.5f), new Vector2(-16f, -40f), new Vector2(FeedWidth, 200f));
            var column = Column(list.gameObject, 8f, Pad(0), TextAnchor.UpperRight);
            column.childControlHeight = column.childControlWidth = true;
            column.childForceExpandHeight = false;
            hud.feedList = list;

            RectTransform row = Node(list, "FeedRow");
            Size(row, -1f, 36f, 1f);
            Rounded(row, UIColorRole.Overlay, 10f, raycast: false);
            Row(row.gameObject, 8f, Pad(10, 0), TextAnchor.MiddleLeft, controlWidth: false);
            var feedRow = row.gameObject.AddComponent<HS_FeedRow>();
            feedRow.icon = Icon(row, TagIcon, 18f, UIColorRole.Warning);
            feedRow.label = Text(row, "Text", "Seeker found Hider", UIText.Body, UIColorRole.TextPrimary);
            // One line across the rest of the row (the row does not size its children, so set the rect
            // itself). Two 16-character names fit at full size; anything longer shrinks a little, never wraps.
            const float labelWidth = FeedWidth - 20f - 18f - 8f;
            Size(feedRow.label, labelWidth, 36f, 1f);
            feedRow.label.rectTransform.sizeDelta = new Vector2(labelWidth, 36f);
            feedRow.label.textWrappingMode = TextWrappingModes.NoWrap;
            ShrinkToFit(feedRow.label, 14f);
            hud.feedTemplate = feedRow;
        }

        const float FeedWidth = 460f;

        static void ShrinkToFit(TMP_Text label, float minSize) {
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = minSize;
        }

        static void BuildToast(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Toast");
            // Under the round card and the event chip: clear of the character's head and of the world popups above it (taunt XP).
            // The same corner radius as the headline card, which takes this spot's turn when it is up.
            RectTransform toast = Pinned(layer, "Toast", new Vector2(0.5f, 1f), new Vector2(0f, -MessageTop), new Vector2(780f, 64f));
            Shadow(toast, 24f, 6f, 0.4f);
            Rounded(toast, UIColorRole.Surface, CardRadius, raycast: false);
            Row(toast.gameObject, 12f, Pad(22, 0), TextAnchor.MiddleCenter);
            hud.toastIcon = Icon(toast, InfoIcon, 28f, UIColorRole.Warning);
            hud.toastLabel = Text(toast, "Message", "HIDE!", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            // The controller sets the label's preferred width per message; the pill hugs it, so a one-word toast is a chip.
            FitContent(toast.gameObject, true, false);
            hud.toast = Fader(layer, false);
        }

        /// <summary>
        /// The headline card (GO, an event's name, the last hider): upper third, above the characters' heads and
        /// under the toast. A tinted badge with the moment's icon, the word, and one line of what it means for you,
        /// on the same dark plate as the round card. It hugs its text, so "GO" is a small card and an event a wider one.
        /// </summary>
        static void BuildAlert(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Alert");
            RectTransform card = Pinned(layer, "Alert", new Vector2(0.5f, 1f), new Vector2(0f, -MessageTop), new Vector2(360f, AlertHeight));
            Shadow(card, 24f, 6f, 0.4f);
            Rounded(card, UIColorRole.Surface, CardRadius, raycast: false);
            Row(card.gameObject, 16f, new RectOffset(16, 32, 12, 12), TextAnchor.MiddleLeft);
            // Hugs its text both ways: GO's word is bigger than an event's (HS_ClientController.goTitleScale).
            FitContent(card.gameObject, true, true);

            RectTransform badge = Node(card, "Badge");
            Size(badge, AlertBadgeSize, AlertBadgeSize, 0f);
            // A solid disc in the moment's colour with a white glyph: a glyph tinted like its own disc disappears into it.
            hud.alertBadge = Free(Rounded(badge, UIColorRole.Danger, AlertBadgeSize / 2f, raycast: false));
            hud.alertIcon = Free(PlaceIcon(badge, SeekingIcon, 30f, new Vector2(0.5f, 0.5f), Vector2.zero, UIColorRole.OnAccent));

            RectTransform lines = Node(card, "Lines");
            VerticalLayoutGroup column = Column(lines.gameObject, 0f, Pad(0), TextAnchor.MiddleLeft);
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            TextMeshProUGUI title = Text(lines, "Title", "LAST HIDER", UIText.Display, UIColorRole.Danger, TextAlignmentOptions.MidlineLeft);
            title.fontSize = 34f;
            title.characterSpacing = 2f;
            title.overflowMode = TextOverflowModes.Overflow;
            // Fixed line heights (Unity 6.6 layout groups clamp a TMP label to its last size): the controller
            // re-pins the title's when it scales the word up for GO.
            Size(title, -1f, title.fontSize * LineHeight);
            TextMeshProUGUI subline = Text(lines, "Subline", "Find them before time runs out", UIText.Strong, UIColorRole.TextSecondary, TextAlignmentOptions.MidlineLeft);
            subline.fontSize = 17f;
            subline.overflowMode = TextOverflowModes.Overflow;
            Size(subline, -1f, subline.fontSize * LineHeight);
            hud.alertLabel = title;
            hud.alertSubline = subline;
            hud.alertCard = card;
            hud.alert = Fader(layer, false);
        }

        const float AlertHeight = 84f, AlertBadgeSize = 52f;
        /// <summary>A text row's height as a multiple of its font size.</summary>
        const float LineHeight = 1.25f;
        /// <summary>
        /// Top edge of the message slot (canvas units from the top), shared by the toast and the headline card, which
        /// take turns there: under the round card (ends at 162) and a two-row event chip (EventChipTop + EventChipMaxHeight),
        /// plus a gap. In canvas units, not a fraction of the screen, so it keeps its distance on any aspect ratio.
        /// </summary>
        const float MessageTop = EventChipTop + EventChipMaxHeight + 16f;
        /// <summary>The event chip's height with both rows (it hugs its text; this is the most it grows to).</summary>
        const float EventChipMaxHeight = 66f;
        /// <summary>Corner radius shared by the toast, the headline card and the event chip, so the stack reads as one family.</summary>
        const float CardRadius = 18f;

        const string BoldFont = "Packages/com.ryan.ui/Runtime/UI/Theme/Fonts/Inter-Bold SDF.asset";
        const string BoldShadowMaterial = "Packages/com.ryan.ui/Runtime/UI/Theme/Fonts/Inter-Bold SDF Shadow.mat";

        /// <summary>
        /// Gives bare HUD text (no pill behind it) the theme's drop-shadow material. The material belongs to the bold
        /// font's atlas, so the label moves to that font first: a SemiBold label would silently keep no shadow.
        /// </summary>
        static void DropShadow(TMP_Text label) {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFont);
            var shadowed = AssetDatabase.LoadAssetAtPath<Material>(BoldShadowMaterial);
            if (font == null || shadowed == null || shadowed.mainTexture != font.material.mainTexture) {
                Debug.LogWarning($"[HideAndSeek] No drop shadow for '{label.name}': {BoldFont} or its shadow material is missing.");
                return;
            }
            label.font = font;
            label.fontSharedMaterial = shadowed;
        }

        /// <summary>
        /// The results card, top centre under the round card: a badge in the winning side's colour, who won, what it
        /// means for you (in your win or loss colour), the count, the MVP and where the survivors hid. Rows stack
        /// with a layout group and empty ones are switched off, so the card is always as tall as what it says.
        /// </summary>
        static void BuildBanner(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Results");
            RectTransform banner = Card(layer, "ResultsBanner", new Vector2(0.5f, 1f), new Vector2(0f, -BannerTop), new Vector2(BannerWidth, 260f), UIColorRole.SurfaceRaised, 24f);
            banner.pivot = new Vector2(0.5f, 1f);
            ((RectTransform)layer.Find(banner.name + "Shadow")).pivot = new Vector2(0.5f, 1f);
            VerticalLayoutGroup column = Column(banner.gameObject, 4f, new RectOffset(28, 28, 22, 22), TextAnchor.UpperCenter);
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            FitContent(banner.gameObject, false, true);

            RectTransform badgeRow = Node(banner, "BadgeRow");
            Size(badgeRow, -1f, BannerBadgeSize + 8f, 1f);
            RectTransform badge = Pinned(badgeRow, "Badge", new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(BannerBadgeSize, BannerBadgeSize));
            badge.pivot = new Vector2(0.5f, 1f);
            hud.bannerBadge = Free(Rounded(badge, UIColorRole.Success, BannerBadgeSize / 2f, raycast: false));
            hud.bannerIcon = Free(PlaceIcon(badge, HiderIcon, 34f, new Vector2(0.5f, 0.5f), Vector2.zero, UIColorRole.OnAccent));

            hud.bannerTitle = BannerRow(banner, "Title", "HIDERS WIN", UIText.Display, UIColorRole.TextPrimary, 34f);
            hud.bannerTitle.characterSpacing = 2f;
            // Your side's result, in your win/loss colour: the line a player reads first after the headline.
            hud.bannerOutcome = Free(BannerRow(banner, "Outcome", "You survived", UIText.Strong, UIColorRole.Success, 20f));
            hud.bannerSubtitle = BannerRow(banner, "Subtitle", "1 of 2 stayed hidden", UIText.Body, UIColorRole.TextSecondary, BannerListFontSize);
            // The round's MVP (HS_RoundRecapBroadcast); your own points are on the match summary card.
            hud.bannerMvp = BannerRow(banner, "Mvp", "", UIText.Body, UIColorRole.TextSecondary, BannerListFontSize);
            // Where the survivors hid: up to bannerSpotLines lines, then "+N more".
            hud.bannerSpots = BannerRow(banner, "HidingSpots", "", UIText.Body, UIColorRole.TextSecondary, BannerListFontSize);
            hud.bannerSpots.lineSpacing = 0f;
            hud.bannerSpots.textWrappingMode = TextWrappingModes.NoWrap;
            hud.bannerSpotLines = BannerListLines - 1;
            hud.banner = Fader(layer, false);
        }

        /// <summary>The results card: its list holds this many lines (the survivors plus "+N more").</summary>
        const int BannerListLines = 5;
        const float BannerListFontSize = 18f, BannerWidth = 480f, BannerBadgeSize = 60f;
        /// <summary>The card's top edge (canvas units from the top of the screen): 24 under the round card, which ends at 162.</summary>
        const float BannerTop = 186f;

        /// <summary>A full-width centred text row of the banner; the layout group stacks it.</summary>
        static TextMeshProUGUI BannerRow(RectTransform banner, string name, string text, UIText style, UIColorRole role, float size) {
            TextMeshProUGUI label = Text(banner, name, text, style, role, TextAlignmentOptions.Center);
            label.fontSize = size;
            // Short lines that fit the width: never cut (the font's ellipsis would drop a too-tall line whole).
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        // ---------------------------------------------------------------- round points, map event
        /// <summary>Round points, beside the room chip: a star and the total, punched when it grows.</summary>
        static void BuildPointsChip(RectTransform canvas, HS_ClientController hud) {
            RectTransform chip = Chip(chipsRow, "PointsChip", PointsIcon, UIColorRole.Warning);
            // "12 PTS" in one label (the controller writes the muted caption right after the number), so the
            // caption sits a space after the number however many digits it has.
            hud.pointsLabel = Text(chip, "Points", "0", UIText.Strong, UIColorRole.TextPrimary);
            hud.pointsLabel.textWrappingMode = TextWrappingModes.NoWrap;
            hud.pointsLabel.overflowMode = TextOverflowModes.Overflow;
            hud.pointsPunch = chip;
            hud.pointsChip = Fader(chip, false);

            // "+15 Close call": a small plate that rises from just under the crosshair and fades
            // (HS_ClientController.ShowPointsPopup), where the player is looking when they earn it.
            RectTransform layer = Layer(canvas, "PointsPopup");
            RectTransform plate = Pinned(layer, "PointsPopup", new Vector2(0.5f, PointsPopupAnchorY), Vector2.zero, new Vector2(200f, 44f));
            Shadow(plate, 16f, 4f, 0.35f);
            Rounded(plate, UIColorRole.Surface, 22f, raycast: false);
            Row(plate.gameObject, 8f, Pad(16, 0), TextAnchor.MiddleCenter);
            FitContent(plate.gameObject, true, false);
            Icon(plate, PointsIcon, 20f, UIColorRole.Warning);
            TextMeshProUGUI popup = Text(plate, "Award", "+15 Close call", UIText.Strong, UIColorRole.Warning, TextAlignmentOptions.MidlineLeft);
            popup.fontSize = 22f;
            popup.textWrappingMode = TextWrappingModes.NoWrap;
            popup.overflowMode = TextOverflowModes.Overflow;
            popup.raycastTarget = false;
            hud.pointsPopup = popup;
            hud.pointsPopupPlate = plate;
            hud.pointsPopupGroup = plate.gameObject.AddComponent<CanvasGroup>();
            plate.gameObject.SetActive(false);
        }

        /// <summary>Where the points popup starts (0-1 of the screen height): a little under the crosshair.</summary>
        const float PointsPopupAnchorY = 0.4f;
        const float ChipPadding = 12f;

        /// <summary>
        /// The running map event, just under the round card: its icon, name and countdown on the first row, and what
        /// it means for you on the second (for Gold Rush, how warm you are), inside one plate that hugs both.
        /// </summary>
        static void BuildEventChip(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Event");
            RectTransform chip = Pinned(layer, "EventChip", new Vector2(0.5f, 1f), new Vector2(0f, -EventChipTop), new Vector2(260f, 60f));
            chip.pivot = new Vector2(0.5f, 1f);
            Shadow(chip, 16f, 4f, 0.35f).rectTransform.pivot = new Vector2(0.5f, 1f);
            Rounded(chip, UIColorRole.Surface, CardRadius, raycast: false);
            VerticalLayoutGroup column = Column(chip.gameObject, 2f, new RectOffset(18, 18, 8, 10), TextAnchor.UpperCenter);
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            FitContent(chip.gameObject, true, true);

            RectTransform head = Node(chip, "Head");
            Row(head.gameObject, 8f, Pad(0), TextAnchor.MiddleCenter);
            hud.eventIcon = Free(Icon(head, BlackoutIcon, 24f, UIColorRole.Warning));
            hud.eventLabel = Text(head, "Event", "BLACKOUT 0:18", UIText.Strong, UIColorRole.Warning, TextAlignmentOptions.MidlineLeft);
            hud.eventLabel.fontSize = 18f;
            hud.eventLabel.characterSpacing = 1f;
            hud.eventLabel.overflowMode = TextOverflowModes.Overflow;
            hud.eventHelp = Text(chip, "Help", "Move while it's dark", UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            hud.eventHelp.fontSize = 17f;
            hud.eventHelp.overflowMode = TextOverflowModes.Overflow;
            hud.eventChip = Fader(layer, false);
        }

        /// <summary>The event chip's top edge (canvas units from the top): under the round card.</summary>
        const float EventChipTop = 174f;

        // ---------------------------------------------------------------- abilities
        const float SlotSize = 76f, SlotGap = 14f, SlotLabelHeight = 20f, SlotIconSize = 34f, UpgradeRing = 2f;

        /// <summary>Three ability keys at the bottom centre, under the tag and taunt prompts.</summary>
        static void BuildAbilityBar(RectTransform canvas, HS_ClientController hud) {
            RectTransform layer = Layer(canvas, "Abilities");
            int count = HS_Abilities.SlotsPerSide;
            float width = count * SlotSize + (count - 1) * SlotGap;
            RectTransform bar = Pinned(layer, "AbilityBar", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(width, SlotSize + SlotLabelHeight + 4f));
            var slots = new HS_AbilitySlotView[count];
            for (int i = 0; i < count; i++) slots[i] = BuildSlot(bar, i, new Vector2(i * (SlotSize + SlotGap), 0f));
            // On the canvas, not the layer: a hidden layer is deactivated, and the bar must keep listening.
            // The line above the bar for ability results (HS_AbilityBar.Say): clear of the view and of the centre toast.
            TextMeshProUGUI message = Text(layer, "AbilityMessage", "Radar: 2 contacts nearby!", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            RectTransform messageRect = message.rectTransform;
            messageRect.anchorMin = messageRect.anchorMax = new Vector2(0.5f, 0f);
            messageRect.pivot = new Vector2(0.5f, 0f);
            messageRect.anchoredPosition = new Vector2(0f, 18f + SlotSize + SlotLabelHeight + 12f);
            messageRect.sizeDelta = new Vector2(720f, 30f);
            message.fontSize = 20f;
            message.textWrappingMode = TextWrappingModes.NoWrap;
            message.overflowMode = TextOverflowModes.Overflow;
            message.raycastTarget = false;
            DropShadow(message);
            var abilityBar = canvas.gameObject.AddComponent<HS_AbilityBar>();
            Wire(abilityBar, ("controller", hud), ("bar", Fader(layer, false)), ("messageLabel", message),
                ("readySound", Sound(KitAudioFolder, 0.35f, 0f, 0.3f, 0f, 0f, "pickup")));
            hud.abilityBar = abilityBar;
            var so = new SerializedObject(abilityBar);
            SerializedProperty list = so.FindProperty("slots");
            list.arraySize = count;
            for (int i = 0; i < count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static HS_AbilitySlotView BuildSlot(RectTransform bar, int index, Vector2 offset) {
            RectTransform slot = Pinned(bar, $"Slot{index + 1}", Vector2.zero, offset, new Vector2(SlotSize, SlotSize + SlotLabelHeight + 4f));
            var view = slot.gameObject.AddComponent<HS_AbilitySlotView>();
            // Upgraded: a gold ring around the face (behind it, showing UpgradeRing past its edge), not another badge.
            RectTransform ring = Pinned(slot, "Upgraded", new Vector2(0.5f, 1f), new Vector2(0f, UpgradeRing), new Vector2(SlotSize + 2f * UpgradeRing, SlotSize + 2f * UpgradeRing));
            Rounded(ring, UIColorRole.Warning, 18f + UpgradeRing, 0.45f, raycast: false);
            ring.gameObject.SetActive(false);
            RectTransform face = Pinned(slot, "Face", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(SlotSize, SlotSize));
            Shadow(face, 18f, 5f, 0.4f);
            Rounded(face, UIColorRole.SurfaceRaised, 18f, raycast: false);
            // Inset clear of the key badge in the corner.
            Image icon = Free(PlaceIcon(face, "sprint", SlotIconSize, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f)));
            Image cooldown = Radial(face, "Cooldown", UIColorRole.SurfaceInset, 0.8f, 1f);
            cooldown.fillAmount = 0f;
            Image active = Radial(face, "Active", UIColorRole.Success, 0.35f, 1f);
            active.gameObject.SetActive(false);
            TextMeshProUGUI timer = Label(face, "Timer", "", UIText.Title, UIColorRole.TextPrimary, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            timer.fontSize = 26f;
            RectTransform key = Pinned(face, "Key", new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(22f, 22f));
            Rounded(key, UIColorRole.TextPrimary, 6f, 0.16f, raycast: false);
            TextMeshProUGUI keyLabel = Label(key, "Key", (index + 1).ToString(), UIText.Caption, UIColorRole.TextPrimary, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            keyLabel.fontSize = 13f;
            keyLabel.overflowMode = TextOverflowModes.Overflow;

            // Locked: a light veil (the ability's icon stays readable under it at lockedIconAlpha) and the unlock
            // level along the bottom: one signal, not a padlock as well.
            RectTransform locked = Fill(face, "Locked");
            Rounded(locked, UIColorRole.Surface, 18f, 0.35f, raycast: false);
            RectTransform levelPill = Pinned(locked, "LevelPill", new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(46f, 18f));
            Rounded(levelPill, UIColorRole.SurfaceInset, 9f, raycast: false);
            TextMeshProUGUI lockLabel = Label(levelPill, "Level", "Lv 2", UIText.Strong, UIColorRole.Warning, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            lockLabel.fontSize = 12f;
            lockLabel.overflowMode = TextOverflowModes.Overflow;

            TextMeshProUGUI nameLabel = Label(slot, "Name", "Dash", UIText.Strong, UIColorRole.TextSecondary, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1f, SlotLabelHeight / (SlotSize + SlotLabelHeight + 4f)));
            nameLabel.fontSize = 15f;
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.overflowMode = TextOverflowModes.Overflow;
            Wire(view, ("icon", icon), ("cooldownFill", cooldown), ("activeRing", active), ("keyLabel", keyLabel), ("nameLabel", nameLabel),
                ("timerLabel", timer), ("lockOverlay", locked.gameObject), ("lockLabel", lockLabel), ("upgradeRing", ring.gameObject), ("punchTarget", face));
            return view;
        }

        /// <summary>A full-size radial overlay (clockwise from the top) on a rounded face.</summary>
        static Image Radial(RectTransform face, string name, UIColorRole role, float opacity, float fill) {
            Image image = Free(Rounded(Fill(face, name), role, 18f, opacity, raycast: false));
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
            image.fillAmount = fill;
            return image;
        }

        // ---------------------------------------------------------------- shared retention HUD
        /// <summary>
        /// Nests the kit's HUD and moves its level chip and challenges panel to the bottom right (the role
        /// card holds the bottom left). The kit (try 2) puts the match summary at the left edge, where this
        /// game's results banner sits, so the summary moves to the right centre: the tag feed there is
        /// cleared at round end, and the kit keeps the challenges panel shut while the summary shows.
        /// Toasts keep the kit's top-right spot.
        /// </summary>
        static void BuildRetention(RectTransform canvas, HS_ClientController hud) {
            RetentionHud retention = RetentionHudAuthoring.AddTo(canvas);
            retention.SetPlacement(RetentionHudPart.LevelChip, new RetentionPlacement(new Vector2(1f, 0f), new Vector2(-16f, 16f)));
            retention.SetPlacement(RetentionHudPart.ChallengesPanel, new RetentionPlacement(new Vector2(1f, 0f), new Vector2(-16f, 70f)));
            retention.SetPlacement(RetentionHudPart.SummaryCard, new RetentionPlacement(new Vector2(1f, 0.5f), new Vector2(-24f, 0f)));
            // Script changes to a nested prefab instance are only kept when recorded as overrides.
            PrefabUtility.RecordPrefabInstancePropertyModifications(retention);
            RecordRect(retention.GetComponentInChildren<RetentionLevelChip>(true));
            RecordRect(retention.GetComponentInChildren<RetentionChallengesPanel>(true));
            RecordRect(retention.GetComponentInChildren<RetentionSummaryCard>(true));
            hud.retentionHud = retention;
        }

        /// <summary>The shared shop window; its small open button sits above the challenges panel's spot, bottom right.</summary>
        static void BuildShop(RectTransform canvas, HS_ClientController hud) {
            var panel = ShopPanelAuthoring.AddTo(canvas, HS_Shop.Catalog, pictures: HS_HatAuthoring.Picture);
            panel.SetOpenButtonPlacement(new Vector2(1f, 0f), new Vector2(-16f, 124f));
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            hud.shopPanel = panel;
        }

        static void RecordRect(Component part) {
            if (part == null) throw new FileNotFoundException("The retention HUD prefab is missing a part; rebuild it (Ryan > Retention > Rebuild HUD).");
            PrefabUtility.RecordPrefabInstancePropertyModifications(part.transform);
        }

        // ---------------------------------------------------------------- blindfold
        /// <summary>
        /// The seekers' blindfold: from the top, the closed-eye icon, your job ("Seeker · find 2 hiders"), the map,
        /// the big count, and today's twist and goal well above the ability bar. The round card hides meanwhile, so
        /// the count is on screen once.
        /// </summary>
        static void BuildBlindfold(RectTransform canvas, HS_ClientController hud) {
            RectTransform blind = Fill(canvas, "Blindfold");
            var cover = blind.gameObject.AddComponent<Image>();
            cover.color = new Color(0.02f, 0.025f, 0.04f, 1f);
            cover.raycastTarget = false;
            hud.blindfold = blind.gameObject;
            PlaceIcon(blind, HidingIcon, 56f, new Vector2(0.5f, 0.76f), Vector2.zero, UIColorRole.TextMuted);
            hud.blindHint = Label(blind, "Role", "SEEKER", UIText.Caption, UIColorRole.TextSecondary, TextAlignmentOptions.Center, new Vector2(0f, 0.665f), new Vector2(1f, 0.705f));
            hud.blindHint.fontSize = 18f;
            hud.blindHint.overflowMode = TextOverflowModes.Overflow;
            hud.blindMapName = Label(blind, "MapName", "", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.Center, new Vector2(0f, 0.635f), new Vector2(1f, 0.665f));
            hud.blindMapName.fontSize = 15f;
            hud.blindCountdown = Label(blind, "Countdown", "30", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center, new Vector2(0f, 0.40f), new Vector2(1f, 0.62f));
            hud.blindCountdown.fontSize = 150f;
            // The 30 s a seeker waits is the best time to read what today is about: the twist and a challenge.
            hud.blindToday = Label(blind, "Today", "", UIText.Body, UIColorRole.TextPrimary, TextAlignmentOptions.Center, new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.32f));
            hud.blindToday.fontSize = 18f;
            hud.blindToday.lineSpacing = 12f;
            hud.blindToday.textWrappingMode = TextWrappingModes.Normal;
            hud.blindToday.overflowMode = TextOverflowModes.Overflow;
            blind.gameObject.SetActive(false);
        }
#endif
    }
}
