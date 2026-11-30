using System;
using System.Collections.Generic;
using RyanAssets.Client.ClientUI.Topbar;
using RyanAssets.GameFeel;
using RyanAssets.Retention.Client;
using RyanAssets.UI.GameHud;
using UnityEngine;
using UnityEngine.UI;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// Stages the round for the commander: a horn and a banner as each wave begins, arrows at the edge
    /// of the screen pointing to the sides it comes from, an alarm and a red edge flash when the flag is
    /// hit (with an arrow to the flag if it is off screen), and a banner and fanfare when the round is
    /// won or lost.
    /// <para>
    /// Driven by the server's <see cref="WV_WaveStarted"/> and <see cref="WV_RoundEnded"/> broadcasts,
    /// which the client controller hands over, and by the flag's replicated health. Every piece is
    /// authored in the HUD prefab and wired here; this component only shows, hides, and places them.
    /// </para>
    /// </summary>
    public sealed class WV_WaveDrama : MonoBehaviour {
        [Header("Banner")]
        [SerializeField] HudBanner banner;
        [SerializeField] Sprite waveIcon;
        [SerializeField] Sprite bossIcon;
        [SerializeField] Sprite victoryIcon;
        [SerializeField] Sprite defeatIcon;
        [SerializeField, Min(0.5f)] float waveBannerSeconds = 4.5f;
        [SerializeField, Min(0.5f)] float resultBannerSeconds = 8f;
        [SerializeField] Color waveAccent = new(1f, 0.72f, 0.3f, 1f);
        [SerializeField] Color surgeAccent = new(1f, 0.45f, 0.25f, 1f);
        [SerializeField] Color bossAccent = new(0.95f, 0.25f, 0.2f, 1f);
        [SerializeField] Color victoryAccent = new(0.45f, 0.9f, 0.5f, 1f);
        [SerializeField] Color defeatAccent = new(0.85f, 0.25f, 0.22f, 1f);
        [Tooltip("Size of the banner's second line (theme, advice, boss), as a percentage of the subtitle's.")]
        [SerializeField, Range(50, 100)] int detailTextPercent = 85;
        [Tooltip("Size of the confetti burst over the flag when the round is won.")]
        [SerializeField, Min(0.1f)] float victoryConfettiScale = 4f;
        [Tooltip("Theme icons by name, for the fronts' emblems; the HUD builder points this at the retention HUD's table.")]
        [SerializeField] RetentionIcons icons;

        [Header("Stars")]
        [Tooltip("The row of star icons on the result banner, shown for a starred tier's win.")]
        [SerializeField] GameObject starRow;
        [SerializeField] Image[] bannerStars = Array.Empty<Image>();
        [SerializeField] Color starOn = new(1f, 0.8f, 0.3f, 1f);
        [SerializeField] Color starOff = new(1f, 1f, 1f, 0.16f);
        [Tooltip("Seconds after the banner opens before the first star fills.")]
        [SerializeField, Min(0f)] float firstStarDelay = 0.7f;
        [Tooltip("Seconds between stars.")]
        [SerializeField, Min(0.05f)] float starStepSeconds = 0.45f;

        [Header("Round Briefing")]
        [Tooltip("Seconds the round's briefing (today's front and the tier) stays up.")]
        [SerializeField, Min(0.5f)] float briefingSeconds = 6f;

        [Header("Sound")]
        [Tooltip("Volume of the kit's war horn blown as a wave begins.")]
        [SerializeField, Range(0f, 1f)] float hornVolume = 1f;
        [Tooltip("A boss wave's horn is pitched down by this many semitones.")]
        [SerializeField, Range(0f, 12f)] float bossHornDrop = 3f;
        [Tooltip("Camera kick when a boss wave begins.")]
        [SerializeField, Range(0f, 1f)] float bossKick = 0.25f;
        [SerializeField, Min(0.05f)] float bossKickSeconds = 0.4f;

        [Header("Approach Arrows")]
        [Tooltip("One arrow per approach, in WV_Approach order (west, north, south, east). Each is a " +
                 "container whose first child is the arrow image, rotated to point at the approach.")]
        [SerializeField] RectTransform[] approachArrows = Array.Empty<RectTransform>();
        [Tooltip("Seconds the arrows stay up after a wave begins.")]
        [SerializeField, Min(1f)] float arrowSeconds = 30f;
        [Tooltip("Gap kept between an arrow and the left and right screen edges, in canvas pixels.")]
        [SerializeField, Min(0f)] float edgeMargin = 80f;
        [Tooltip("Gap kept below the top edge, clear of the top bar, in canvas pixels.")]
        [SerializeField, Min(0f)] float topMargin = 110f;
        [Tooltip("Gap kept above the bottom edge, clear of the command bar and the funds and selection " +
                 "panels, in canvas pixels.")]
        [SerializeField, Min(0f)] float bottomMargin = 300f;
        [Tooltip("Gap kept between the arrows and the bottom of the wave banner while it shows, in canvas pixels.")]
        [SerializeField, Min(0f)] float bannerClearance = 24f;
        [Tooltip("HUD panels an approach arrow hides under instead of drawing across (doctrine hand, inspector, menus).")]
        [SerializeField] RectTransform[] arrowOccluders = Array.Empty<RectTransform>();
        [Tooltip("Height above the point an arrow aims at (m): an approach's entrance, or the flag.")]
        [SerializeField, Min(0f)] float arrowHeight = 12f;

        [Header("Flag Alarm")]
        [Tooltip("Arrow to the flag, shown at the screen edge while it is under attack and out of view.")]
        [SerializeField] RectTransform flagArrow;
        [Tooltip("Seconds between alarms while the flag keeps being hit.")]
        [SerializeField, Min(1f)] float flagAlarmCooldown = 7f;
        [Tooltip("Seconds the flag arrow stays up after the last hit.")]
        [SerializeField, Min(1f)] float flagArrowSeconds = 6f;
        [Tooltip("Colour of the edge vignette while the flag is under attack. Drawn under the HUD.")]
        [SerializeField] Color flagDangerColor = new(1f, 0.16f, 0.1f, 1f);
        [Tooltip("Peak opacity of the edge flash on each alarm.")]
        [SerializeField, Range(0f, 1f)] float flagFlashAlpha = 0.3f;
        [SerializeField, Min(0.1f)] float flagFlashSeconds = 1.4f;
        [Tooltip("While the flag keeps being hit at or below this share of its health, the screen edges " +
                 "keep a heartbeat that grows as it falls; it fades once the attack stops.")]
        [SerializeField, Range(0f, 1f)] float flagLowHealth = 0.35f;
        [Tooltip("Peak opacity of the heartbeat at an almost-fallen flag.")]
        [SerializeField, Range(0f, 1f)] float flagDangerAlpha = 0.45f;
        [Tooltip("Heartbeat strength the moment the flag drops to the low-health line; it rises to full " +
                 "as the flag nears zero.")]
        [SerializeField, Range(0f, 1f)] float flagDangerFloor = 0.4f;
        [SerializeField, Min(0f)] float flagHeartbeatPerSecond = 1.3f;
        [Tooltip("Red pill under the top bar, up while the flag is being hit.")]
        [SerializeField] GameObject flagAlarm;
        [SerializeField] TMPro.TextMeshProUGUI flagAlarmLabel;
        [SerializeField] string flagAlarmFormat = "Flag {0}%";
        [Tooltip("How fast the alarm pill and the ring round the flag pulse (cycles per second).")]
        [SerializeField, Min(0.1f)] float flagPulsePerSecond = 1.6f;

        [Tooltip("Gap kept between the bottom of a showing banner and the flag alarm pill, in canvas pixels.")]
        [SerializeField, Min(0f)] float flagAlarmBannerGap = 10f;

        [Header("Flag Ring")]
        [Tooltip("Material for the red ring drawn on the ground round the flag while it is under attack.")]
        [SerializeField] Material flagRingMaterial;
        [SerializeField] Color flagRingColor = new(1f, 0.2f, 0.12f, 0.95f);
        [SerializeField, Min(0.5f)] float flagRingRadius = 9f;
        [SerializeField, Min(0.05f)] float flagRingWidth = 0.9f;
        [Tooltip("How far the ring breathes outwards on each pulse, as a share of its radius.")]
        [SerializeField, Range(0f, 1f)] float flagRingPulse = 0.18f;

        const int FlagRingPoints = 48;

        readonly List<WV_Approach> activeApproaches = new();
        LineRenderer flagRing;
        Vector2 flagAlarmHome;
        bool flagAlarmHomeKnown;
        Canvas canvas;
        float arrowsUntil;
        float flagArrowUntil;
        float nextFlagAlarm;
        long lastFlagHealth = -1;
        WV_Flag watchedFlag;
        float lastDanger;
        readonly Vector3[] bannerCorners = new Vector3[4];
        WV_DifficultyTier roundTier;
        WV_Front roundFront;
        string roundTierName;
        int starsToShow;
        int starsShown;
        float nextStarAt;

        /// <summary>
        /// Canvas units kept clear on the left while the campaign card is up, so an arrow pinned to the
        /// left edge is drawn beside the card rather than through it. 0 when nothing is there.
        /// </summary>
        public float LeftClearance { get; set; }

        /// <summary>Raised with each flag alarm, so panels over the middle of the screen can step aside.</summary>
        public event Action FlagAlarmRaised;

        void Awake() {
            canvas = GetComponentInParent<Canvas>();
            HideArrows();
            SetArrowVisible(flagArrow, false);
        }

        void OnDisable() {
            HideArrows();
            SetArrowVisible(flagArrow, false);
            ShowFlagAlarm(false, 0f, 0f);
            ClientTopbar.SetStatusHidden(false);
            if (lastDanger > 0f)
                ScreenFx.ClearDanger();
            lastDanger = 0f;
        }

        // --- Waves --------------------------------------------------------------

        /// <summary>
        /// The round's tier and the day's front are settled: a banner names the front and its rules, and
        /// from now on every wave banner carries the tier's colour and a "VETERAN · IRON STORM" line.
        /// </summary>
        public void ShowBriefing(WV_RoundBriefing briefing) {
            roundTier = (WV_DifficultyTier)briefing.difficulty;
            roundFront = (WV_Front)briefing.front;
            roundTierName = string.IsNullOrEmpty(briefing.difficultyName) ? roundTier.ToString() : briefing.difficultyName;
            HideStars();
            if (banner == null)
                return;
            // Short on purpose: the tier names itself in the kicker, the front's rules are the one line.
            string xp = briefing.xpBonusPercent > 0 ? $"+{briefing.xpBonusPercent}% XP" : string.Empty;
            // A round on a new map opens with this banner, which would cover the map's own at once:
            // the map's name rides in the kicker instead.
            string map = TakeAnnouncedMap();
            if (roundFront == WV_Front.None) {
                SetKicker(map, WV_TierStyle.Accent(roundTier));
                banner.Show(waveIcon, WV_TierStyle.Accent(roundTier), roundTierName.ToUpperInvariant(), xp, briefingSeconds);
            } else {
                SetKicker(string.IsNullOrEmpty(map) ? roundTierName.ToUpperInvariant() : $"{map}  ·  {roundTierName.ToUpperInvariant()}",
                    WV_TierStyle.Accent(roundTier));
                Sprite icon = icons != null ? icons.Get(WV_TierStyle.FrontIcon(roundFront)) : waveIcon;
                banner.Show(icon, WV_TierStyle.FrontAccent(roundFront), WV_DailyFront.Title(roundFront).ToUpperInvariant(),
                    Capitalise(briefing.frontRules), briefingSeconds);
            }
            GameSfx.Play(SfxCue.Go, 0.8f);
        }

        /// <summary>Accent of the map banner: a warm gold, apart from every tier and front colour.</summary>
        static readonly Color BattlefieldAccent = new(0.96f, 0.76f, 0.32f);

        /// <summary>How long after a map is announced the round's briefing still names it.</summary>
        const float MapKickerWindowSeconds = 3f;
        string announcedMap;
        float announcedMapAt = float.NegativeInfinity;

        /// <summary>
        /// A new map for the coming round: its name as the banner title, its one line under it. When
        /// the round's briefing follows straight after, it takes over the banner and carries the map's
        /// name in its kicker (<see cref="TakeAnnouncedMap"/>).
        /// </summary>
        public void ShowBattlefield(WV_Battlefield battlefield) {
            if (banner == null || battlefield == null)
                return;
            announcedMap = battlefield.DisplayName.ToUpperInvariant();
            announcedMapAt = Time.unscaledTime;
            SetKicker(string.Empty, BattlefieldAccent);
            banner.Show(waveIcon, BattlefieldAccent, announcedMap, battlefield.Tagline, briefingSeconds);
        }

        /// <summary>The map announced just now, once, or empty when none was.</summary>
        string TakeAnnouncedMap() {
            string map = Time.unscaledTime - announcedMapAt <= MapKickerWindowSeconds ? announcedMap : string.Empty;
            announcedMap = null;
            announcedMapAt = float.NegativeInfinity;
            return map ?? string.Empty;
        }

        static string Capitalise(string text) =>
            string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>The banner's small line above the title, in <paramref name="color"/>, or hidden when empty.</summary>
        void SetKicker(string text, Color color) {
            if (banner == null || banner.kicker == null)
                return;
            bool show = !string.IsNullOrEmpty(text);
            banner.kicker.gameObject.SetActive(show);
            banner.kicker.text = text ?? string.Empty;
            banner.kicker.color = color;
        }

        public void ShowWave(WV_WaveStarted wave) {
            var theme = (WV_WaveTheme)wave.theme;
            WV_WavePlan.DecodeApproaches(wave.approaches, activeApproaches);
            arrowsUntil = Time.unscaledTime + arrowSeconds;
            HideStars();
            roundTier = (WV_DifficultyTier)wave.difficulty;

            // A plain wave wears the tier's colour, so a Veteran round never looks like a Recruit one;
            // a surge and a boss keep their warning colours.
            Color accent = wave.hasBoss ? bossAccent : wave.isSurge ? surgeAccent
                : roundTier == WV_DifficultyTier.Recruit ? waveAccent : WV_TierStyle.Accent(roundTier);
            // The tier and front were named on the briefing and stay on the campaign card, so a wave
            // banner carries no kicker.
            SetKicker(string.Empty, WV_TierStyle.Accent(roundTier));
            // The title stays short enough for one line of the banner; the theme leads the
            // subtitle instead, and only when it is not a plain assault.
            // A wave count of 0 is an Endless round, which has no final wave.
            string title = wave.waveCount <= 0
                ? $"ENDLESS WAVE {wave.waveNumber}"
                : wave.waveNumber >= wave.waveCount
                    ? "FINAL WAVE"
                    : $"WAVE {wave.waveNumber}/{wave.waveCount}";
            // The subtitle is broken on purpose into at most two lines that each fit the banner:
            // who comes and from where, then what kind of wave it is. A plain assault needs no
            // second line; a boss wave names its boss there instead of the theme's advice.
            // One short line: how many and from where. A themed wave adds only its name (the
            // arrows already show the sides), a boss wave names its boss.
            // How many, not from where: the arrows at the screen edge already point the way, and a
            // compass word cannot, since the commander camera is not north-up.
            string subtitle = $"{wave.enemyCount} {(wave.enemyCount == 1 ? "raider" : "raiders")}";
            if (wave.hasBoss)
                subtitle += $"\n<size={detailTextPercent}%>{(string.IsNullOrEmpty(wave.bossName) ? WV_WaveBoss.DefaultName : wave.bossName).ToUpperInvariant()}</size>";
            else if (theme != WV_WaveTheme.Standard)
                subtitle += $"\n<size={detailTextPercent}%>{WV_WavePlan.GetThemeName(theme).ToUpperInvariant()}</size>";
            if (banner != null)
                banner.Show(wave.hasBoss ? bossIcon : waveIcon, accent, title, subtitle, waveBannerSeconds);

            GameSfx.Play(SfxCue.Horn, hornVolume, wave.hasBoss ? GameSfx.Semitones(-bossHornDrop) : 1f);
            if (wave.hasBoss)
                CameraShake.Kick(bossKick, bossKickSeconds);
        }

        public void ShowRoundEnd(WV_RoundEnded result) {
            HideArrows();
            arrowsUntil = 0f;
            // The round is over, so a flag alarm still up no longer applies.
            flagArrowUntil = 0f;
            ShowFlagAlarm(false, 0f, 0f);
            // One fact per line, so neither wraps and leaves a word alone. Stars are drawn as icons
            // that fill one by one, not written; a win that does not count says so instead.
            var tier = (WV_DifficultyTier)result.difficulty;
            string tierName = !string.IsNullOrEmpty(roundTierName) && roundTier == tier ? roundTierName : tier.ToString();
            bool starred = result.victory && !result.lateJoin && WV_Campaign.HasStars(tier);
            string subtitle;
            if (result.victory && result.lateJoin)
                subtitle = "Joined late: no stars";
            else if (result.victory)
                subtitle = $"{result.wavesHeld} waves held  ·  {result.enemiesDefeated:N0} kills";
            else
                subtitle = $"Wave {result.waveReached}  ·  {result.enemiesDefeated:N0} kills";
            SetKicker(result.victory && result.firstWin && !result.lateJoin ? $"FIRST {tierName.ToUpperInvariant()} WIN" : string.Empty,
                result.victory ? victoryAccent : WV_TierStyle.Accent(tier));
            resultBannerUntil = Time.unscaledTime + resultBannerSeconds;
            if (banner != null)
                banner.Show(result.victory ? victoryIcon : defeatIcon,
                    // A win is a win in its own colour; a late join is told in words, not in a greyed-out card.
                    result.victory ? victoryAccent : defeatAccent,
                    result.victory ? "VICTORY" : "DEFEAT", subtitle, resultBannerSeconds);
            if (starred)
                RevealStars(result.stars);
            else
                HideStars();
            GameSfx.Play(result.victory ? SfxCue.Win : SfxCue.Lose);
            if (result.victory && WV_Flag.Instance != null)
                GameFx.Play(FxKind.Confetti, WV_Flag.Instance.transform.position, victoryConfettiScale);
        }

        float resultBannerUntil;

        /// <summary>
        /// Takes down a wave, map or front card that is showing, for when a window (the shop) opens over
        /// the screen. The round's result card stays: it is the one thing the player must see.
        /// </summary>
        public void DismissWaveBanner() {
            if (banner != null && banner.Visible && Time.unscaledTime >= resultBannerUntil)
                banner.Hide();
        }

        void RevealStars(int stars) {
            if (starRow == null)
                return;
            starRow.SetActive(true);
            foreach (Image star in bannerStars) {
                if (star == null)
                    continue;
                star.color = starOff;
                star.transform.localScale = Vector3.one;
            }
            starsToShow = Mathf.Clamp(stars, 0, bannerStars.Length);
            starsShown = 0;
            nextStarAt = Time.unscaledTime + firstStarDelay;
        }

        void HideStars() {
            starsToShow = starsShown = 0;
            if (starRow != null)
                starRow.SetActive(false);
        }

        /// <summary>Fills the next star with a pop and a rising chime, one at a time.</summary>
        void TickStars(float now) {
            if (starsShown >= starsToShow || now < nextStarAt)
                return;
            Image star = bannerStars[starsShown];
            starsShown++;
            nextStarAt = now + starStepSeconds;
            if (star == null)
                return;
            star.color = starOn;
            Punch.Pop(star.transform, 0.4f, 0.35f);
            GameSfx.Play(SfxCue.Pickup, 1f, GameSfx.Semitones(starsShown * 3f));
            if (starsShown == WV_Campaign.MaxStars)
                GameSfx.Play(SfxCue.LevelUp, 0.7f);
        }

        // --- Per frame ----------------------------------------------------------

        void LateUpdate() {
            TickStars(Time.unscaledTime);
            // The banner hangs just under the top pill and says the same wave or result, bigger.
            ClientTopbar.SetStatusHidden(banner != null && banner.Visible);
            Camera camera = Camera.main;
            WatchFlag();
            if (camera == null) {
                HideArrows();
                SetArrowVisible(flagArrow, false);
                return;
            }

            float now = Time.unscaledTime;
            for (int i = 0; i < approachArrows.Length; i++) {
                RectTransform arrow = approachArrows[i];
                bool show = now < arrowsUntil && activeApproaches.Contains((WV_Approach)i);
                // An arrow only points off screen: an entrance in view shows the raiders themselves,
                // and an arrow floating over open ground mid-screen reads as a stray cursor.
                if (show)
                    show = !PlaceArrow(arrow, camera, WV_WavePlan.GetEntrance((WV_Approach)i) + Vector3.up * arrowHeight);
                SetArrowVisible(arrow, show && !IsUnderPanel(arrow));
            }

            // The flag arrow is only for a flag the commander cannot see: a flag anywhere in the
            // view already shows its own bar, and an arrow there would sit on top of it.
            bool flagShown = now < flagArrowUntil && watchedFlag != null && !IsInView(camera, watchedFlag.transform.position);
            if (flagShown)
                PlaceArrow(flagArrow, camera, watchedFlag.transform.position + Vector3.up * arrowHeight);
            SetArrowVisible(flagArrow, flagShown);
        }

        readonly Vector3[] occluderCorners = new Vector3[4];

        /// <summary>True when the arrow's spot overlaps an open HUD panel, where it would draw over the panel's text.</summary>
        bool IsUnderPanel(RectTransform arrow) {
            if (arrow == null)
                return false;
            Rect spot = WorldRect(arrow);
            foreach (RectTransform panel in arrowOccluders) {
                if (panel != null && panel.gameObject.activeInHierarchy && spot.Overlaps(WorldRect(panel)))
                    return true;
            }
            return false;
        }

        Rect WorldRect(RectTransform rect) {
            rect.GetWorldCorners(occluderCorners);
            // Corner 0 is the bottom-left, 2 the top-right.
            return Rect.MinMaxRect(occluderCorners[0].x, occluderCorners[0].y, occluderCorners[2].x, occluderCorners[2].y);
        }

        /// <summary>True when <paramref name="world"/> is in front of the camera and inside the viewport.</summary>
        static bool IsInView(Camera camera, Vector3 world) {
            Vector3 viewport = camera.WorldToViewportPoint(world);
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        /// <summary>
        /// Places an arrow over a world point, or pinned to the screen edge toward it when the point is
        /// off screen. Returns true when the point is on screen.
        /// </summary>
        bool PlaceArrow(RectTransform arrow, Camera camera, Vector3 world) {
            if (arrow == null)
                return false;
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            Vector2 size = new Vector2(Screen.width, Screen.height) / scale;
            Vector3 screen = camera.WorldToScreenPoint(world);
            bool behind = screen.z < 0f;
            Vector2 point = new Vector2(screen.x, screen.y) / scale;
            if (behind)
                point = size - point;

            var min = new Vector2(Mathf.Max(edgeMargin, LeftClearance), bottomMargin);
            Vector2 max = size - new Vector2(edgeMargin, GetTopClearance(size, scale));
            bool onScreen = !behind && point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;

            // Directions are taken from the middle of the free area, so an arrow pinned to an edge
            // points the same way the point lies from the battlefield the commander is looking at.
            Vector2 centre = (min + max) * 0.5f;
            Vector2 direction = point - centre;
            if (onScreen) {
                // Over the point itself, pointing down at it.
                arrow.anchoredPosition = point;
                SetArrowAngle(arrow, 180f);
                return true;
            }

            if (direction.sqrMagnitude < 0.01f)
                direction = Vector2.down;
            Vector2 half = max - centre;
            float stretch = Mathf.Min(
                Mathf.Abs(direction.x) > 0.001f ? half.x / Mathf.Abs(direction.x) : float.MaxValue,
                Mathf.Abs(direction.y) > 0.001f ? half.y / Mathf.Abs(direction.y) : float.MaxValue);
            arrow.anchoredPosition = centre + direction * stretch;
            SetArrowAngle(arrow, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            return false;
        }

        /// <summary>
        /// How far below the top edge arrows must stay: under the top bar, and under the wave banner
        /// while it shows, so an approach straight ahead never lands its arrow on the banner.
        /// </summary>
        float GetTopClearance(Vector2 size, float scale) {
            if (banner == null || !banner.Visible)
                return topMargin;
            ((RectTransform)banner.transform).GetWorldCorners(bannerCorners);
            Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            // Corner 0 is the bottom-left.
            float bottom = RectTransformUtility.WorldToScreenPoint(eventCamera, bannerCorners[0]).y / scale;
            return Mathf.Max(topMargin, size.y - bottom + bannerClearance);
        }

        /// <summary>Turns the arrow image (the container's first child) and leaves its label upright.</summary>
        static void SetArrowAngle(RectTransform arrow, float degrees) {
            if (arrow.childCount > 0)
                arrow.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        void HideArrows() {
            foreach (RectTransform arrow in approachArrows)
                SetArrowVisible(arrow, false);
        }

        static void SetArrowVisible(RectTransform arrow, bool visible) {
            if (arrow != null && arrow.gameObject.activeSelf != visible)
                arrow.gameObject.SetActive(visible);
        }

        // --- Flag ---------------------------------------------------------------

        /// <summary>
        /// Raises the alarm when the flag loses health: a siren, an edge flash, a hint and an arrow
        /// to it. A badly hurt flag that is still being hit keeps a heartbeat on the screen edges,
        /// which fades as soon as the attack stops, so the screen is never left tinted.
        /// </summary>
        void WatchFlag() {
            WV_Flag flag = WV_Flag.Instance;
            if (flag != watchedFlag) {
                watchedFlag = flag;
                lastFlagHealth = flag != null ? flag.Health.Value : -1;
            }
            if (flag == null || flag.IsDead) {
                SetDanger(0f);
                ShowFlagAlarm(false, 0f, 0f);
                return;
            }

            long health = flag.Health.Value;
            long max = flag.MaxHealth.Value;
            float fraction = max > 0 ? Mathf.Clamp01(health / (float)max) : 1f;
            float now = Time.unscaledTime;
            bool underAttack = now < flagArrowUntil;
            SetDanger(underAttack && fraction <= flagLowHealth && flagLowHealth > 0f
                ? Mathf.Lerp(1f, flagDangerFloor, fraction / flagLowHealth)
                : 0f);

            bool hit = lastFlagHealth >= 0 && health < lastFlagHealth;
            lastFlagHealth = health;
            if (hit) {
                flagArrowUntil = now + flagArrowSeconds;
                if (now >= nextFlagAlarm) {
                    nextFlagAlarm = now + flagAlarmCooldown;
                    GameSfx.Play(SfxCue.Alarm);
                    ScreenFx.DangerFlash(flagDangerColor, flagFlashSeconds, flagFlashAlpha);
                    FlagAlarmRaised?.Invoke();
                }
            }

            bool alarmed = now < flagArrowUntil;
            ShowFlagAlarm(alarmed, fraction, now);
            if (alarmed)
                PlaceFlagRing(flag.transform.position, now);
        }

        /// <summary>The red pill under the top bar, with the flag's health, pulsing while it is up.</summary>
        void ShowFlagAlarm(bool show, float fraction, float now) {
            if (flagRing != null && flagRing.enabled != show)
                flagRing.enabled = show;
            if (flagAlarm == null)
                return;
            if (flagAlarm.activeSelf != show)
                flagAlarm.SetActive(show);
            if (!show)
                return;
            PlaceFlagAlarm();
            if (flagAlarmLabel != null)
                flagAlarmLabel.SetText(flagAlarmFormat, Mathf.RoundToInt(fraction * 100f));
            float pulse = 1f + 0.06f * Pulse(now);
            flagAlarm.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        /// <summary>
        /// The pill sits at the top centre, where the top bar's status pill would be; while a banner
        /// hangs there it drops to just under the banner, so the alarm never hides behind it.
        /// </summary>
        void PlaceFlagAlarm() {
            var rect = (RectTransform)flagAlarm.transform;
            if (!flagAlarmHomeKnown) {
                flagAlarmHome = rect.anchoredPosition;
                flagAlarmHomeKnown = true;
            }
            float y = flagAlarmHome.y;
            if (banner != null && banner.Visible) {
                float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                Vector2 size = new Vector2(Screen.width, Screen.height) / scale;
                // The clearance already leaves a gap under the banner for the arrows; reuse it.
                y = Mathf.Min(y, -(GetTopClearance(size, scale) - bannerClearance + flagAlarmBannerGap));
            }
            rect.anchoredPosition = new Vector2(flagAlarmHome.x, y);
        }

        /// <summary>A breathing red ring on the ground round the flag, so the eye finds it on the map.</summary>
        void PlaceFlagRing(Vector3 flagPosition, float now) {
            if (flagRingMaterial == null)
                return;
            if (flagRing == null)
                flagRing = CreateFlagRing();
            float pulse = Pulse(now);
            float radius = flagRingRadius * (1f + flagRingPulse * pulse);
            flagRing.transform.position = flagPosition + Vector3.up * 0.3f;
            flagRing.transform.localScale = new Vector3(radius, radius, 1f);
            // Local-space lines scale their width with the transform, so undo that to keep it in metres.
            flagRing.widthMultiplier = flagRingWidth / radius;
            Color color = flagRingColor;
            color.a *= Mathf.Lerp(0.55f, 1f, pulse);
            flagRing.startColor = flagRing.endColor = color;
            flagRing.enabled = true;
        }

        LineRenderer CreateFlagRing() {
            var ring = new GameObject("FlagAlarmRing").AddComponent<LineRenderer>();
            ring.sharedMaterial = flagRingMaterial;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.alignment = LineAlignment.TransformZ;
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.positionCount = FlagRingPoints;
            // A unit circle in the ring's XY plane, which the rotation lays flat on the ground.
            for (int i = 0; i < FlagRingPoints; i++) {
                float angle = i * Mathf.PI * 2f / FlagRingPoints;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
            }
            return ring;
        }

        /// <summary>0..1 heartbeat shared by the pill and the ring.</summary>
        float Pulse(float now) => 0.5f + 0.5f * Mathf.Sin(now * flagPulsePerSecond * Mathf.PI * 2f);

        void OnDestroy() {
            if (flagRing != null)
                Destroy(flagRing.gameObject);
        }

        /// <summary>Forwards the heartbeat strength to the screen edges, only when it changes.</summary>
        void SetDanger(float strength) {
            if (Mathf.Approximately(strength, lastDanger))
                return;
            ScreenFx.SetDanger(strength, flagDangerColor, flagDangerAlpha, flagHeartbeatPerSecond);
            lastDanger = strength;
        }
    }
}
