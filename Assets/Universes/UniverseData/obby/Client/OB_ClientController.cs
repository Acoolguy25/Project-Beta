using System.Collections.Generic;
using System.Text;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using RyanAssets.Client.ClientUI.NameTag;
using RyanAssets.Client.ClientUI.Chat;
using RyanAssets.Client.ClientUI.Topbar;
using RyanAssets.GameFeel;
using RyanAssets.Platformer;
using RyanAssets.Retention.Client;
using RyanAssets.Shop.Client;
using RyanAssets.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.obby.Client {
    /// <summary>
    /// Builds the course the server announces and presents the race: HUD, race strip, effects and the
    /// sky around the course. Decides nothing; every rule lives on the server.
    /// </summary>
    public sealed class OB_ClientController : MonoBehaviour {
        [Header("Stage card")]
        public TMP_Text stageLabel;
        public TMP_Text stageNameLabel, hintLabel;
        [Tooltip("Chip naming the current difficulty tier, coloured with the tier's accent.")]
        public TMP_Text tierLabel;
        public Image tierChip;
        [Tooltip("Seconds a stage hint stays up before fading out.")]
        [Min(0f)] public float hintSeconds = 7f;
        [Min(0.01f)] public float hintFadeSeconds = 0.8f;
        // Appended fields.
        [Tooltip("Fades the hint and its backing together (falls back to the label's alpha when empty).")]
        public CanvasGroup hintGroup;
        [Tooltip("Dark pill behind the hint, fitted to its text so it reads over a bright sky.")]
        public RectTransform hintBacking;
        [Tooltip("Room around the hint text inside its backing, in pixels (x: sides, y: top and bottom).")]
        public Vector2 hintBackingPadding = new(14f, 8f);
        [Tooltip("Seconds between checks of where the local player is: which segment the stage card names and the fall-warning height.")]
        [Min(0.02f)] public float trackSeconds = 0.2f;
        [Tooltip("Course progress bar fill; its anchor max x is set to the fraction of checkpoints reached.")]
        public RectTransform progressFill;
        public RectTransform stageCard;
        [Tooltip("Seconds the stage progress bar takes to catch up.")]
        [Min(0.01f)] public float progressSmoothing = 0.25f;

        [Header("Race strip")]
        [Tooltip("Other racers' dots on the progress track and your place, with pass pops.")]
        public OB_RaceStrip raceStrip;

        [Header("Race status")]
        public TMP_Text timerLabel;
        public TMP_Text statusLabel, coinsLabel, leaderLabel;
        [Tooltip("Dark pill behind the status line, shown while a split is up and fitted to its text.")]
        public RectTransform statusBacking;
        [Tooltip("Horizontal room around the split text inside its pill.")]
        [Min(0f)] public float statusBackingPadding = 32f;
        public RectTransform coinPill;
        [Tooltip("Stars collected in the current tier, out of the tier's stars (hidden on tiers without stars).")]
        public TMP_Text starsLabel;
        public RectTransform starPill;
        [Tooltip("Seconds a checkpoint split (and its difference to the gold medal pace) replaces the clock status.")]
        [Min(0f)] public float splitSeconds = 4f;

        [Header("Announcements")]
        public TMP_Text toastLabel;
        public RectTransform toast;
        public CanvasGroup toastGroup;
        public Image toastBackground;
        public TMP_Text centerLabel;
        [Min(0.1f)] public float toastSeconds = 2.2f;
        [Min(0.01f)] public float toastFadeInSeconds = 0.08f;
        [Min(0.01f)] public float toastFadeOutSeconds = 0.25f;
        [Range(0f, 1f)] public float toastOpacity = 1f;
        [Tooltip("The toast pill fits its text: the room around the text, and the narrowest and widest the pill gets.")]
        [Min(0f)] public float toastPadding = 64f;
        [Min(0f)] public float toastMinWidth = 200f;
        [Min(0f)] public float toastMaxWidth = 500f;

        [Header("Results")]
        public GameObject resultsPanel;
        public TMP_Text resultsBody;
        public TMP_Text resultsFooter;
        [Tooltip("Shortest time the board stays up; through the Results phase it stays until the next countdown.")]
        [Min(1f)] public float resultsSeconds = 9f;
        [Tooltip("Most rows the board lists. With more racers it lists the leaders and always your own row.")]
        [Min(1)] public int resultsMaxRows = 8;
        [Tooltip("Height of the board around its rows (header, margins and footer); the rows add their own height.")]
        [Min(0f)] public float resultsFrameHeight = 236f;
        [Tooltip("Longest racer name shown in full; longer names are cut with \"..\".")]
        [Min(4)] public int resultsNameLength = 16;
        [Tooltip("Height of the footer line (the next medal's time); the board drops it when there is no footer.")]
        [Min(0f)] public float resultsFooterHeight = 60f;

        [Header("Retention")]
        [Tooltip("The shared levels / challenges / summary HUD (nested in this HUD by OB_Authoring).")]
        public RetentionHud retentionHud;
        [Tooltip("Level unlocks: trails, star radar, gold flags, finish fireworks.")]
        public OB_Cosmetics cosmetics;
        [Tooltip("The shared shop window (key B): skins, trails and abilities for account gold.")]
        public ShopPanel shopPanel;

        [Header("Presentation")]
        public OB_Fx fx;
        public OB_PlayerFeel feel;
        public OB_Backdrop backdrop;
        public OB_Atmosphere atmosphere;
        [Tooltip("Parkour moves and ragdoll for the local player; hazards knock the character limp.")]
        public CharacterParkour parkour;
        [Tooltip("The opt-in Dash: the obby turns it on while it is shown (and the sprint key stops sprinting).")]
        public CharacterDash dash;
        [Tooltip("Velocity (m/s, along up) a hazard flings the character with before the respawn.")]
        [Min(0f)] public float hazardFling = 11f;
        [Tooltip("Random sideways part (m/s) of the hazard fling.")]
        [Min(0f)] public float hazardFlingSideways = 3f;

        [Header("Pops")]
        [Min(0.01f)] public float stagePopSeconds = 0.35f;
        [Tooltip("Scale the stage card pops in from when the stage changes.")]
        public float stagePopFrom = 0.92f;
        [Min(0.01f)] public float coinPopSeconds = 0.3f;
        public float coinPopFrom = 1.35f;
        [Min(0.01f)] public float toastPopSeconds = 0.4f;
        public float toastPopFrom = 0.6f;
        [Min(0.01f)] public float centerPopSeconds = 0.45f;
        public float centerPopFrom = 1.8f;

        [Tooltip("Dark disc behind the countdown digits (hidden for GO! and when nothing is counting).")]
        public RectTransform centerBacking;

        [Header("Name tags")]
        [Tooltip("Height of a name tag above a racer's feet (the shared tag's offset, times the body scale).")]
        public float nameTagHeight = 5.5f;
        [Tooltip("Tags fade out between these distances, and never cover more than this share of the screen.")]
        [Min(0f)] public float tagFadeStart = 22f;
        [Min(0f)] public float tagFadeEnd = 38f;
        [Range(0.01f, 0.2f)] public float tagMaxScreen = 0.04f;
        [Tooltip("Names use the HUD's display face, with its ink outline and shadow material, so tags match the rest of the obby.")]
        public TMP_FontAsset tagFont;
        public Material tagMaterial;
        [Tooltip("The display face's lighter weight: with tagFont (bold), the shared panels' text takes these while the obby is loaded.")]
        public TMP_FontAsset hudFont;
        [Tooltip("Margin (pixels) round the toast and the results board inside which tags hide, so text never prints over text.")]
        [Min(0f)] public float tagClearance = 24f;

        [Header("Chat")]
        [Tooltip("How visible chat lines stay once the chat goes idle during the obby (0: they fade out until a hover, \"/\" or a new message).")]
        [Range(0f, 1f)] public float idleChatAlpha = 0f;

        OB_Course course;
        ClientManager manager;
        // The course is keyed on seed, stage count and rules: the same seed with another count or other
        // rules is another course, so any of them changing rebuilds.
        int builtSeed, builtStages, builtRulesHash, wantedSeed, wantedStages, wantedRulesHash;
        bool BuiltWanted => builtSeed == wantedSeed && builtStages == wantedStages && builtRulesHash == wantedRulesHash;
        float wantedCoinBonus, wantedGoldPerStage, wantedStarBonus, wantedGoldFactor;
        OB_ProgressBroadcast progress;
        bool hasProgress;

        /// <summary>True once the local racer has crossed this race's finish line.</summary>
        public bool LocalFinished => hasProgress && progress.finished;
        OB_RoundBroadcast round;
        float roundReceivedAt, toastShownAt, toastUntil, resultsUntil, nextRequest, splitUntil, nextViewClock;
        /// <summary>Seconds between view-clock samples (the server judges lasers and crushers at the moment this client saw).</summary>
        const float ViewClockInterval = 0.2f;
        /// <summary>Toast colours brighter than this get Ink text, darker ones (lava, rush pink) white text.</summary>
        const float ToastInkAbove = 0.68f;
        float progressShown, progressTarget, progressVelocity, hintShownAt;
        int hintStage = -1;
        // Mechanics whose hint this session already showed, and the hint text for the current stage part ("" = none).
        ulong hintsShown;
        string hintText = "";
        OB_StageKind hintKind;

        /// <summary>
        /// What the toast is announcing right now. While it says the new tier or the medal, the tier chip and the
        /// card's medal line stay quiet, so the same word is never on screen twice; they come back when it ends.
        /// </summary>
        enum Headline { None, Tier, Medal }
        Headline headline;
        // The segment of the current stage the local player is on (named on the stage card).
        int segmentStage = -1, shownSegment;
        float nextTrack;
        OB_CourseLayout indexedLayout;
        readonly List<List<int>> piecesByStage = new();
        readonly List<OB_Volume> pieceVolumes = new();
        string splitText = "";
        // What the clock and status line show, so their strings are only rebuilt when it changes.
        int shownClockTenths = -1;
        readonly char[] clockChars = new char[16];
        string shownStatusKey;
        int shownStatusSeconds = -1;
        readonly StringBuilder rows = new(), segmentDots = new();
        // Where the result rows end above the board's bottom edge (as authored, with room for the footer).
        float rowsBottom;

        void Awake() {
            course = GetComponentInParent<OB_Course>();
            resultsPanel.SetActive(false);
            rowsBottom = resultsBody.rectTransform.offsetMin.y;
            toastLabel.text = "";
            toastGroup.alpha = 0f;
            centerLabel.text = "";
            stageLabel.text = "SKY OBBY";
            stageNameLabel.text = "";
            hintLabel.text = "";
            tierLabel.text = "";
            tierChip.enabled = false;
            coinsLabel.text = "0";
            if (starPill != null) starPill.gameObject.SetActive(false);
            timerLabel.text = "0:00.0";
            statusLabel.text = "";
            leaderLabel.text = "";
            SetProgress(0f, true);
            if (backdrop != null && course != null) backdrop.Arrange(null, course.LobbySpawn);
        }

        void OnEnable() {
            RisingLava.ChaseStarted += OnLavaChase;
            NameTagManager.CharacterTagFilter = ShowTag;
            tagView = NameTagManager.OverrideView(tagFadeStart, Mathf.Max(tagFadeStart, tagFadeEnd), tagMaxScreen);
            tagView.NameFont = tagFont;
            tagView.NameMaterial = tagMaterial;
            tagView.NameColorLift = 1f;
            // The shared panels (players, chat, reward card, shop) take the obby's ink and gold while it runs.
            if (theme == null) theme = OB_UITheme.Create(UITheme.Shared, tagFont, hudFont);
            UITheme.SetScoped(theme);
            if (shopPanel != null) {
                shopPanel.SetAccent(OB_Palette.Gold, OB_Palette.Ink);
                shopPanel.Bind(OB_Shop.Catalog, () => retentionHud != null ? retentionHud.Level : 1);
            }
            if (dash != null) dash.SetEnabled(true);
        }

        void OnDisable() {
            RisingLava.ChaseStarted -= OnLavaChase;
            if (NameTagManager.CharacterTagFilter == (System.Func<GameCharacter, bool>)ShowTag) NameTagManager.CharacterTagFilter = null;
            tagView?.Dispose();
            tagView = null;
            UITheme.ClearScoped(theme);
            ClientTopbar.SetStatusOverride(null);
            if (dash != null) dash.SetEnabled(false);
            RestoreChat();
        }

        NameTagManager.ViewOverride tagView;
        UITheme theme;
        static readonly Vector3[] corners = new Vector3[4];

        /// <summary>
        /// Racers' name tags stay off the HUD's own text: a tag under the toast (a power-up, a split) or the results board
        /// hides until they part, so a name never prints across a message.
        /// </summary>
        bool ShowTag(GameCharacter character) {
            Camera cam = Camera.main;
            if (cam == null) return true;
            Vector3 screen = cam.WorldToScreenPoint(character.transform.position + Vector3.up * (nameTagHeight * character.BodyScale.y));
            if (screen.z <= 0f) return true;
            if (toastGroup != null && toastGroup.alpha > 0.05f && Covers(toast, screen)) return false;
            return !(resultsPanel != null && resultsPanel.activeInHierarchy && Covers((RectTransform)resultsPanel.transform, screen));
        }

        bool Covers(RectTransform rect, Vector2 screen) {
            if (rect == null) return false;
            rect.GetWorldCorners(corners);
            // The HUD canvas is screen-space overlay, so its world corners are screen pixels.
            var area = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            area.xMin -= tagClearance; area.yMin -= tagClearance; area.xMax += tagClearance; area.yMax += tagClearance;
            return area.Contains(screen);
        }

        // The chat shares the top-left corner with the stage card: in the obby its lines fade out once the chat
        // goes idle (a hover, "/" or a player's message brings them back) instead of sitting over the course all
        // race, and system lines (joins, level-ups) no longer wake it over the results.
        ClientChat quietedChat;
        float chatIdleAlpha;
        bool chatSystemWakes;

        void QuietChat() {
            ClientChat chat = ClientChat.Instance;
            if (chat == null || chat == quietedChat) return;
            RestoreChat();
            quietedChat = chat;
            chatIdleAlpha = chat.IdleMessagesAlpha;
            chatSystemWakes = chat.SystemMessagesWake;
            chat.IdleMessagesAlpha = idleChatAlpha;
            chat.SystemMessagesWake = false;
        }

        void RestoreChat() {
            if (quietedChat != null) {
                quietedChat.IdleMessagesAlpha = chatIdleAlpha;
                quietedChat.SystemMessagesWake = chatSystemWakes;
            }
            quietedChat = null;
        }

        void OnLavaChase(RisingLava lava) => Toast("LAVA RISING!", OB_Palette.Lava, 2.5f);

        void OnDestroy() {
            if (manager != null) {
                manager.UnregisterBroadcast<OB_CourseBroadcast>(OnCourse);
                manager.UnregisterBroadcast<OB_ProgressBroadcast>(OnProgress);
                manager.UnregisterBroadcast<OB_RoundBroadcast>(OnRound);
                manager.UnregisterBroadcast<OB_ResultsBroadcast>(OnResults);
                manager.UnregisterBroadcast<OB_StandingsBroadcast>(OnStandings);
            }
            if (theme != null) Destroy(theme);
        }

        void Update() {
            QuietChat();
            if (manager == null && InstanceFinder.ClientManager != null) {
                manager = InstanceFinder.ClientManager;
                manager.RegisterBroadcast<OB_CourseBroadcast>(OnCourse);
                manager.RegisterBroadcast<OB_ProgressBroadcast>(OnProgress);
                manager.RegisterBroadcast<OB_RoundBroadcast>(OnRound);
                manager.RegisterBroadcast<OB_ResultsBroadcast>(OnResults);
                manager.RegisterBroadcast<OB_StandingsBroadcast>(OnStandings);
            }
            if (manager != null && manager.Started && builtSeed == 0 && Time.unscaledTime > nextRequest) {
                nextRequest = Time.unscaledTime + 2f;
                manager.Broadcast(new OB_CourseRequest { knownSeed = builtSeed });
            }
            if (manager != null && manager.Started && manager.Connection.IsAuthenticated && Time.unscaledTime > nextViewClock) {
                nextViewClock = Time.unscaledTime + ViewClockInterval;
                manager.Broadcast(new OB_ViewClock { time = PlatformerClock.Now }, Channel.Unreliable);
            }
            if (resultsPanel.activeSelf && Time.unscaledTime > resultsUntil && round.phase != OB_Phase.Results) resultsPanel.SetActive(false);
            if (headline != Headline.None && Time.unscaledTime >= toastUntil) ReleaseHeadline();
            RefreshTimer();
            AnimateHud();
            TrackLocalPlayer();
        }

        void AnimateHud() {
            float fadeOut = Mathf.Clamp01((toastUntil - Time.unscaledTime) / toastFadeOutSeconds);
            float fadeIn = Mathf.Clamp01((Time.unscaledTime - toastShownAt) / toastFadeInSeconds);
            toastGroup.alpha = Mathf.Min(fadeIn, fadeOut);
            // Hint: shown when a stage starts, then fades so it stays out of the way.
            float hint = 1f - Mathf.Clamp01((Time.unscaledTime - hintShownAt - hintSeconds) / hintFadeSeconds);
            if (hintGroup != null) hintGroup.alpha = hint;
            else hintLabel.alpha = hint;
            progressShown = Mathf.SmoothDamp(progressShown, progressTarget, ref progressVelocity, progressSmoothing, Mathf.Infinity, Time.unscaledDeltaTime);
            SetProgress(progressShown, false);
        }

        void SetProgress(float fraction, bool snap) {
            if (snap) progressShown = progressTarget = fraction;
            if (progressFill == null) return;
            var max = progressFill.anchorMax;
            max.x = Mathf.Clamp01(progressShown);
            progressFill.anchorMax = max;
        }

        bool Racing => round.phase is OB_Phase.Racing or OB_Phase.Closing;

        // ---------------------------------------------------------------- course and progress
        void OnCourse(OB_CourseBroadcast message, Channel channel) {
            wantedSeed = message.seed;
            wantedStages = message.stageCount;
            wantedRulesHash = message.rulesHash;
            wantedCoinBonus = message.coinBonus;
            wantedGoldPerStage = message.goldPerStage;
            wantedStarBonus = message.starBonus;
            wantedGoldFactor = message.goldFactor;
            if (course == null || message.seed == 0 || BuiltWanted) return;
            int localRules = (course.rules ?? OB_CourseRules.Default).Hash();
            if (message.rulesHash != 0 && message.rulesHash != localRules)
                Debug.LogError($"[Obby] The server built course {message.seed} from other rules (hash {message.rulesHash:x8}, this client {localRules:x8}): " +
                               "the course shown here will not match the server's. Client and server must ship the same OB_Course rules.");
            if (cosmetics != null) cosmetics.ShowStars(null, 0);
            course.Build(message.seed, message.stageCount);
            builtSeed = message.seed;
            builtStages = message.stageCount;
            builtRulesHash = message.rulesHash;
            hasProgress = false;
            splitUntil = 0f;
            if (raceStrip != null) raceStrip.Clear();
            if (fx != null) {
                fx.CoinBonus = wantedCoinBonus;
                fx.StarBonus = wantedStarBonus;
                fx.RegisterCourse(course);
            }
            if (cosmetics != null) cosmetics.ShowStars(course.Layout, 0);
            resultsPanel.SetActive(false);
            SetProgress(0f, true);
            if (backdrop != null) backdrop.Arrange(course.Layout, course.LobbySpawn);
            RefreshStage();
        }

        /// <summary>Builds the announced course if a message for it arrived before the course itself was built.</summary>
        void CatchUp(int seed, Channel channel) {
            if (seed == wantedSeed && wantedSeed != 0 && !BuiltWanted)
                OnCourse(new OB_CourseBroadcast {
                    seed = wantedSeed, stageCount = wantedStages, coinBonus = wantedCoinBonus, goldPerStage = wantedGoldPerStage,
                    starBonus = wantedStarBonus, goldFactor = wantedGoldFactor, rulesHash = wantedRulesHash
                }, channel);
        }

        void OnProgress(OB_ProgressBroadcast message, Channel channel) {
            CatchUp(message.seed, channel);
            if (message.seed != builtSeed) return;
            int previous = hasProgress ? progress.checkpoint : 0;
            OB_Tier tierBefore = TierAt(previous);
            progress = message;
            hasProgress = true;
            ApplyMarkers(message.reason == OB_ProgressReason.Checkpoint, message.reason == OB_ProgressReason.Coin,
                message.reason == OB_ProgressReason.Star);
            RefreshStage();
            int total = course.Layout.StageCount;
            switch (message.reason) {
                case OB_ProgressReason.Checkpoint: {
                    OB_Tier tier = TierAt(message.checkpoint);
                    bool newTier = tier > tierBefore;
                    Color accent = OB_Themes.Get(tier).accent;
                    if (newTier)
                        Toast(OB_Tiers.Name(tier).ToUpperInvariant(), accent, 3f, Headline.Tier);
                    else if (!HintJustShown)
                        // Same numbering as the stage card: reaching checkpoint 3 starts stage 4. A new mechanic's
                        // hint says enough on its own, so the toast stays quiet then (one line in the centre, not two).
                        Toast($"CHECKPOINT  <size=75%><alpha=#CC>{message.checkpoint + 1}/{total}</size>", OB_Palette.Go);
                    if (fx != null) fx.Checkpoint(newTier, accent, course.Layout.stages[message.checkpoint].spawn);
                    // A flip pad holds until the next one: a flip never carries into the next stage.
                    if (CharacterMovement.Local != null && CharacterMovement.Local.Gravity != null) CharacterMovement.Local.Gravity.Clear();
                    ShowSplit(message);
                    ShowTierSplit(message);
                    Punch.Pop(stageCard, stagePopFrom, stagePopSeconds);
                    break;
                }
                case OB_ProgressReason.Coin:
                    Punch.Pop(coinPill, coinPopFrom, coinPopSeconds);
                    break;
                case OB_ProgressReason.Star: {
                    int got = OB_Scoring.CountCoins(message.stars);
                    Toast($"STAR!  <size=75%><alpha=#CC>{got}/{course.Layout.StarCount}</size>", OB_Palette.Star, 2.5f);
                    if (starPill != null) Punch.Pop(starPill, coinPopFrom, coinPopSeconds);
                    if (cosmetics != null) cosmetics.ShowStars(course.Layout, message.stars);
                    break;
                }
                case OB_ProgressReason.Finish:
                    // No medal is not gold: a plain finish gets the "go" green.
                    Toast(FinishToast(message), message.medal == OB_Medal.None ? OB_Palette.Go : OB_Palette.Medal(message.medal), 5f,
                        message.medal == OB_Medal.None ? Headline.None : Headline.Medal);
                    Punch.Pop(stageCard, stagePopFrom, stagePopSeconds);
                    if (fx != null) fx.Finish(course.Layout.finishTop, message.personalBest);
                    if (cosmetics != null) cosmetics.Finish(course.Layout.finishTop);
                    break;
                case OB_ProgressReason.Hazard:
                    Toast("OUCH!", OB_Palette.Lava, 1.2f);
                    if (fx != null) fx.Hazard();
                    // Yelp off the hazard limp; the server respawns the character a moment later.
                    if (parkour != null && CharacterMovement.Local != null) {
                        Vector3 up = CharacterMovement.Local.Up;
                        Vector3 sideways = Vector3.ProjectOnPlane(Random.onUnitSphere, up) * hazardFlingSideways;
                        parkour.Tumble(up * hazardFling + sideways);
                    }
                    break;
                case OB_ProgressReason.Fell:
                    // The respawn effect says it all: no words for a fall.
                    if (fx != null) fx.Fell();
                    break;
                case OB_ProgressReason.OutOfBounds:
                    if (fx != null) fx.Fell();
                    break;
            }
        }

        /// <summary>
        /// The finish toast: the medal won ("GOLD!"), or "FINISHED!" without one. A new best stays on the stage card.
        /// </summary>
        static string FinishToast(in OB_ProgressBroadcast message) {
            // The time is already on the clock, the top bar and the board: the toast only names what it earned.
            return message.medal != OB_Medal.None ? $"{message.medal.ToString().ToUpperInvariant()}!" : "FINISHED!";
        }

        /// <summary>
        /// Shows the split for a checkpoint under the clock against the gold medal pace: the gold factor
        /// times the par of the stages done (coins and stars count, as in the medal).
        /// </summary>
        void ShowSplit(in OB_ProgressBroadcast message) {
            if (message.raceTime <= 0f || splitSeconds <= 0f) return;
            string clock = OB_Scoring.Clock(message.raceTime, true);
            if (wantedGoldFactor > 0f) {
                float scored = OB_Scoring.ScoredTime(message.raceTime, OB_Scoring.CountCoins(message.coins), wantedCoinBonus,
                    OB_Scoring.CountCoins(message.stars), wantedStarBonus);
                float delta = OB_Scoring.GoldPaceDelta(scored, wantedGoldFactor * course.Layout.ParBefore(message.checkpoint));
                Color color = delta <= 0f ? OB_Palette.Go : OB_Palette.Behind;
                // The delta names what it is measured against: the gold pace.
                splitText = $"{clock}  <color=#{ColorUtility.ToHtmlStringRGB(color)}>{(delta <= 0f ? "-" : "+")}{Mathf.Abs(delta):0.0}</color>{Versus("GOLD")}";
            } else {
                splitText = clock;
            }
            splitUntil = Time.unscaledTime + splitSeconds;
            shownStatusKey = null;
        }

        /// <summary>When a checkpoint closes a tier, the line under the clock shows the tier's time against the saved best instead.</summary>
        void ShowTierSplit(in OB_ProgressBroadcast message) {
            if (message.tierTime <= 0f || splitSeconds <= 0f) return;
            string time = OB_Scoring.Clock(message.tierTime, true);
            // Against the saved best for the tier, signed like the gold split: green ahead, red behind.
            float delta = message.tierTime - message.tierBest;
            string best = message.tierBest <= 0f ? ""
                : delta < 0f ? $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Go)}>-{-delta:0.0} NEW BEST</color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Behind)}>+{delta:0.0}</color>{Versus("BEST")}";
            splitText = $"{time}  {best}";
            splitUntil = Time.unscaledTime + splitSeconds * 1.5f;
            shownStatusKey = null;
        }

        // ---------------------------------------------------------------- round
        void OnRound(OB_RoundBroadcast message, Channel channel) {
            OB_Phase previousPhase = round.phase;
            round = message;
            // A new course's countdown closes last race's summary card and board. Through Results the board stands alone (the
            // stage card under it only repeated the medal and place the board lists).
            if (message.phase == OB_Phase.Countdown && previousPhase != OB_Phase.Countdown) {
                if (retentionHud != null) retentionHud.DismissSummary();
                resultsPanel.SetActive(false);
                if (feel != null) feel.FaceCourseSoon();
            }
            if (stageCard != null) stageCard.gameObject.SetActive(message.phase != OB_Phase.Results);
            roundReceivedAt = Time.unscaledTime;
            if (course != null) course.SetGateClosed(message.phase is OB_Phase.Waiting or OB_Phase.Countdown or OB_Phase.Results);
            CatchUp(message.seed, channel);
            string center = message.phase switch {
                OB_Phase.Countdown => message.secondsLeft.ToString(),
                OB_Phase.Racing when message.raceTime < 1.5f => "GO!",
                _ => ""
            };
            if (center != centerLabel.text) {
                bool go = center == "GO!";
                centerLabel.text = center;
                bool counting = center.Length > 0 && !go;
                if (centerBacking != null) {
                    centerBacking.gameObject.SetActive(counting);
                    if (counting) Punch.Pop(centerBacking, centerPopFrom, centerPopSeconds);
                }
                centerLabel.color = go ? OB_Palette.Go : OB_Palette.Paper;
                if (center.Length > 0) {
                    Punch.Pop(centerLabel.rectTransform, centerPopFrom, centerPopSeconds);
                    if (fx != null) {
                        if (go) fx.Go();
                        else fx.CountdownTick();
                    }
                }
            }
            // The shared top bar names the headline's racer; that racer reads it in their own words instead ("You win!").
            ClientTopbar.SetStatusOverride(message.headlineSubject >= 0 && message.headlineSubject == LocalClientId
                ? message.subjectTopMessage : null);
            // The top bar already carries the headline and the results board the field, so this line stays empty.
            leaderLabel.text = "";
            if (raceStrip != null) raceStrip.Refresh(LocalClientId, StageCount, Racing || message.phase == OB_Phase.Results);
        }

        int StageCount => course != null && course.Layout != null ? course.Layout.StageCount : 0;

        // ---------------------------------------------------------------- standings
        void OnStandings(OB_StandingsBroadcast message, Channel channel) {
            CatchUp(message.seed, channel);
            if (message.seed != builtSeed || message.racers == null) return;
            CelebrateFinishers(message);
            if (raceStrip != null) raceStrip.Apply(message, LocalClientId, StageCount, Racing);
        }

        /// <summary>Racers whose finish show already played on this course (shows play once, when they cross the line).</summary>
        readonly HashSet<int> celebrated = new();
        int celebratedSeed;

        /// <summary>Plays the finish show of every other racer who just crossed the line (your own plays from your progress).</summary>
        void CelebrateFinishers(in OB_StandingsBroadcast message) {
            if (celebratedSeed != message.seed) {
                celebratedSeed = message.seed;
                celebrated.Clear();
            }
            int me = LocalClientId;
            foreach (var racer in message.racers) {
                if (!racer.finished || racer.clientId == me || !celebrated.Add(racer.clientId)) continue;
                if (Racing && cosmetics != null && course != null && course.Layout != null)
                    cosmetics.RemoteFinish(racer.clientId, course.Layout.finishTop);
            }
        }

        static int LocalClientId {
            get {
                var connection = InstanceFinder.ClientManager != null ? InstanceFinder.ClientManager.Connection : null;
                return connection != null ? connection.ClientId : -1;
            }
        }

        // ---------------------------------------------------------------- results
        void OnResults(OB_ResultsBroadcast message, Channel channel) {
            var entries = message.entries ?? System.Array.Empty<OB_ResultEntry>();
            int me = LocalClientId, mine = -1;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].clientId == me) mine = i;
            // Too many racers for the board: the leaders, a line counting the rows left out, then your own
            // row in its real place (so the board never grows past resultsMaxRows lines).
            int listed = Mathf.Min(entries.Length, resultsMaxRows);
            bool appendMine = mine >= resultsMaxRows;
            if (appendMine) listed = Mathf.Max(1, resultsMaxRows - 2);
            rows.Clear();
            for (int i = 0; i < listed; i++) AppendRow(entries[i], i + 1, i == mine);
            if (appendMine) {
                int skipped = mine - listed;
                if (skipped > 0) rows.Append($"<alpha=#88><pos=13%>+{skipped}<alpha=#FF>\n");
                AppendRow(entries[mine], mine + 1, true);
            }
            resultsBody.text = rows.Length > 0 ? rows.ToString() : "No racers.";
            resultsFooter.text = NextMedal(message, mine >= 0 && entries[mine].finished ? entries[mine].medal : OB_Medal.None);
            // The board is as tall as its rows (and its footer when there is one), so one racer is not an empty board and eight still fit.
            var board = (RectTransform)resultsPanel.transform;
            // Without a footer the rows take its room at the bottom, so the board is that much shorter.
            bool footer = resultsFooter.text.Length > 0;
            var rowsRect = resultsBody.rectTransform;
            rowsRect.offsetMin = new Vector2(rowsRect.offsetMin.x, rowsBottom - (footer ? 0f : resultsFooterHeight));
            float height = resultsFrameHeight + resultsBody.GetPreferredValues(resultsBody.text, rowsRect.rect.width, 0f).y
                           - (footer ? 0f : resultsFooterHeight);
            board.sizeDelta = new Vector2(board.sizeDelta.x, height);
            resultsPanel.SetActive(true);
            // The board repeats your finish line, so the finish toast makes way for it.
            toastUntil = Mathf.Min(toastUntil, Time.unscaledTime);
            ReleaseHeadline();
            resultsUntil = Time.unscaledTime + resultsSeconds;
            if (raceStrip != null) raceStrip.Refresh(me, StageCount, true);
        }

        void AppendRow(in OB_ResultEntry entry, int place, bool mine) {
            // Podium colours only for finishers: a racer who ran out of time is placed, but never shown as a gold "1st".
            string rank = ColorUtility.ToHtmlStringRGB(!entry.finished ? OB_Palette.Paper : place switch {
                1 => OB_Palette.Gold,
                2 => OB_Palette.Silver,
                3 => OB_Palette.Bronze,
                _ => OB_Palette.Paper
            });
            string name = string.IsNullOrEmpty(entry.name) ? "?" : entry.name;
            if (name.Length > resultsNameLength) name = name.Substring(0, resultsNameLength - 2) + "..";
            rows.Append($"<color=#{rank}><b>{OB_Scoring.Ordinal(place)}</b></color><pos=13%>");
            if (mine) rows.Append($"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Gold)}>{name}</color>");
            else rows.Append(name);
            rows.Append("<pos=60%>");
            if (entry.finished) {
                rows.Append(OB_Scoring.Clock(entry.scoredTime, true));
            } else {
                rows.Append($"<alpha=#99>{Mathf.Min(entry.stage + 1, StageCount)}/{StageCount}<alpha=#FF>");
            }
            // The medal, one small word in its colour at the row's end (colour alone is lost on a silver time).
            // Every row names its medal, so all racers read the same board (the stage card is hidden during results).
            if (entry.medal != OB_Medal.None)
                rows.Append("<pos=82%>").Append(Dot(OB_Palette.Medal(entry.medal), 110)).Append("<size=70%>").Append(MedalWord(entry.medal)).Append("</size>");
            rows.Append('\n');
        }

        /// <summary>The one medal worth chasing next (the next better one than <paramref name="mine"/>) and its time; empty with gold.</summary>
        static string NextMedal(in OB_ResultsBroadcast message, OB_Medal mine) {
            if (message.goldTime <= 0f || mine == OB_Medal.Gold) return "";
            OB_Medal next = mine switch { OB_Medal.Silver => OB_Medal.Gold, OB_Medal.Bronze => OB_Medal.Silver, _ => OB_Medal.Bronze };
            float seconds = next switch { OB_Medal.Gold => message.goldTime, OB_Medal.Silver => message.silverTime, _ => message.bronzeTime };
            return $"{MedalWord(next)}  {OB_Scoring.Clock(seconds)}";
        }

        /// <summary>The medal's name in capitals and its colour.</summary>
        /// <summary>A countdown under a minute in seconds ("45s"), longer ones as a clock ("2:27").</summary>
        static string Seconds(int seconds) => seconds >= 60 ? OB_Scoring.Clock(seconds) : seconds + "s";

        static string MedalWord(OB_Medal medal) => $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Medal(medal))}>{medal.ToString().ToUpperInvariant()}</color>";

        /// <summary>A small muted "vs GOLD" after a split delta, naming what it is measured against.</summary>
        static string Versus(string reference) => $"<size=70%><alpha=#AA> vs {reference}</size><alpha=#FF>";

        /// <summary>A coloured dot that stands in for a word (the gold pace on the split).</summary>
        static string Dot(Color color, int sizePercent = 130) => $"<size={sizePercent}%><color=#{ColorUtility.ToHtmlStringRGB(color)}>•</color></size> ";

        /// <summary>Whether a new mechanic's hint went up this very frame.</summary>
        bool HintJustShown => hintText.Length > 0 && hintShownAt >= Time.unscaledTime;

        // ---------------------------------------------------------------- course markers and HUD
        void ApplyMarkers(bool celebrate, bool coinCollected, bool starCollected) {
            if (course == null || course.Layout == null) return;
            var pieces = course.Layout.pieces;
            var instances = course.Instances;
            for (int i = 0; i < pieces.Count && i < instances.Count; i++) {
                if (instances[i] == null) continue;
                switch (pieces[i].kind) {
                    case OB_PieceKind.CheckpointPad: {
                        bool reached = pieces[i].stage <= progress.checkpoint;
                        bool cheer = celebrate && pieces[i].stage == progress.checkpoint;
                        var marker = instances[i].GetComponentInChildren<CheckpointMarker>();
                        if (marker != null) marker.SetReached(reached, cheer);
                        var flag = instances[i].GetComponentInChildren<OB_CheckpointFlag>();
                        if (flag != null) flag.SetRaised(reached, cheer);
                        if (cosmetics != null) cosmetics.DecorateFlag(flag, reached);
                        break;
                    }
                    case OB_PieceKind.Star: {
                        int stage = pieces[i].stage;
                        bool collected = stage < 64 && (progress.stars & (1UL << stage)) != 0;
                        if (instances[i].activeSelf == collected) {
                            if (collected && starCollected && fx != null) fx.Star(instances[i].transform.position);
                            instances[i].SetActive(!collected);
                        }
                        break;
                    }
                    case OB_PieceKind.Coin: {
                        int stage = pieces[i].stage;
                        bool collected = stage < 64 && (progress.coins & (1UL << stage)) != 0;
                        if (instances[i].activeSelf == collected) {
                            if (collected && coinCollected && fx != null) fx.Coin(instances[i].transform.position);
                            instances[i].SetActive(!collected);
                        }
                        break;
                    }
                }
            }
        }

        OB_Tier TierAt(int checkpoint) {
            var layout = course != null ? course.Layout : null;
            return layout == null || layout.StageCount == 0 ? OB_Tier.Basic : layout.stages[Mathf.Clamp(checkpoint, 0, layout.StageCount - 1)].tier;
        }

        void RefreshStage() {
            if (course == null || course.Layout == null) return;
            var layout = course.Layout;
            int checkpoint = hasProgress ? progress.checkpoint : 0;
            bool finished = hasProgress && progress.finished;
            if (checkpoint != segmentStage) {
                segmentStage = checkpoint;
                shownSegment = 0;
                nextTrack = 0f;
            }
            var current = layout.stages[Mathf.Clamp(checkpoint, 0, layout.StageCount - 1)];
            int parts = current.segments.Length;
            OB_StageKind part = parts > 0 ? current.segments[Mathf.Clamp(shownSegment, 0, parts - 1)] : current.kind;
            ulong seen = hasProgress ? progress.seenMechanics : 0UL;
            // A new stage, or a new segment of it, brings up its mechanic's hint: only while the player has never
            // cleared that mechanic (saved on the server), and once per session.
            int hintFor = finished ? -2 : checkpoint * 16 + shownSegment;
            if (hintFor != hintStage) {
                hintStage = hintFor;
                hintShownAt = Time.unscaledTime;
                hintKind = part;
                bool teach = !finished && !OB_StageHints.Has(seen | hintsShown, part);
                hintText = teach ? OB_StageText.Hint(part) : "";
                if (teach && hintText.Length > 0) {
                    hintsShown |= OB_StageHints.Bit(part);
                    hintText = $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Gold)}><b>NEW</b></color>  {hintText}";
                }
            } else if (!finished && OB_StageHints.Has(seen, hintKind)) {
                // The save arrived after the hint went up: this player already knows the mechanic.
                hintText = "";
            }
            OB_Tier tier = finished ? OB_Tier.Extreme : TierAt(checkpoint);
            Color accent = OB_Themes.Get(tier).accent;
            // After the finish the tier no longer matters: the chip goes. While the toast names a new tier, it waits.
            bool chip = !finished && headline != Headline.Tier;
            tierChip.enabled = chip;
            tierLabel.enabled = chip;
            tierChip.color = accent;
            tierLabel.text = OB_Tiers.Name(tier).ToUpperInvariant();
            tierLabel.color = accent.grayscale > 0.55f ? OB_Palette.Ink : OB_Palette.Paper;
            if (atmosphere != null) atmosphere.SetTier(tier);
            if (finished) {
                // The finish toast gives way to the results board, so a new best also stays on the card.
                stageLabel.text = progress.personalBest ? $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Go)}>NEW BEST!</color>" : "FINISHED";
                // The clock, the top bar and the board show the time; the card only names the medal, in its colour.
                stageNameLabel.text = progress.medal != OB_Medal.None ? MedalWord(progress.medal) : OB_Scoring.Clock(progress.scoredTime, true);
                hintLabel.text = "";
                progressTarget = 1f;
            } else {
                stageLabel.text = $"STAGE {checkpoint + 1}<alpha=#88> / {layout.StageCount}";
                // Named after the segment the player is on, with its place in the stage when it chains several.
                stageNameLabel.text = parts > 1 ? OB_StageText.Name(part) + SegmentDots(Mathf.Clamp(shownSegment, 0, parts - 1), parts) : OB_StageText.Name(part);
                hintLabel.text = hintText;
                progressTarget = layout.StageCount > 0 ? (float)checkpoint / layout.StageCount : 0f;
            }
            int coins = OB_Scoring.CountCoins(hasProgress ? progress.coins : 0);
            coinsLabel.text = $"{coins}<size=70%><alpha=#99> / {layout.StageCount}</size>";
            FitHint();
            RefreshStars(tier);
        }

        static readonly string SegmentOn = $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Gold)}>";
        static readonly string SegmentOff = $"<color=#{ColorUtility.ToHtmlStringRGBA(OB_Palette.PaperDim)}>";

        /// <summary>One small dot per part of a chained stage, the current one bright: where you are, without "1/3".</summary>
        string SegmentDots(int current, int parts) {
            segmentDots.Clear().Append("<size=90%> ");
            for (int i = 0; i < parts; i++)
                segmentDots.Append(i == current ? SegmentOn : SegmentOff).Append(" •</color>");
            return segmentDots.Append("</size>").ToString();
        }

        /// <summary>Sizes the hint's backing to its text, and hides it with no text.</summary>
        void FitHint() {
            if (hintBacking == null) return;
            bool any = !string.IsNullOrEmpty(hintLabel.text);
            hintBacking.gameObject.SetActive(any);
            if (!any) return;
            float room = hintLabel.rectTransform.rect.width;
            Vector2 size = hintLabel.GetPreferredValues(hintLabel.text, room, 0f);
            size.x = Mathf.Min(size.x, room);
            hintBacking.sizeDelta = size + hintBackingPadding * 2f;
            // The hint's text is centred in its box, so the backing is centred under the race clock with it.
            hintBacking.anchoredPosition = new Vector2((room - size.x) * 0.5f - hintBackingPadding.x, -hintBackingPadding.y);
        }

        /// <summary>
        /// A few times a second: the fall-warning height for where the local player is (an earlier stage's
        /// when they went back for a star, as the server judges it), and which segment the card names.
        /// </summary>
        void TrackLocalPlayer() {
            if (Time.unscaledTime < nextTrack) return;
            nextTrack = Time.unscaledTime + trackSeconds;
            var layout = course != null ? course.Layout : null;
            var local = CharacterMovement.Local;
            if (layout == null || layout.StageCount == 0 || local == null || local.Body == null) return;
            Vector3 position = local.Body.position;
            bool finished = hasProgress && progress.finished;
            int checkpoint = Mathf.Clamp(hasProgress ? progress.checkpoint : 0, 0, layout.StageCount - 1);
            if (feel != null) {
                float killY = layout.finishTop.y - OB_CourseGenerator.KillDepth;
                if (!finished) layout.KillHeights(checkpoint, position, out killY, out _);
                feel.KillHeight = killY;
            }
            if (finished || !layout.IsOver(checkpoint, position)) return;
            int segment = SegmentAt(layout, checkpoint, position);
            if (segment >= 0 && segment != shownSegment) {
                shownSegment = segment;
                RefreshStage();
            }
        }

        /// <summary>
        /// Segment of <paramref name="stage"/> whose closest piece is nearest <paramref name="position"/>; -1 if
        /// none. Distance is to the space each piece takes up (<see cref="OB_PieceVolumes"/>), so the far end of a
        /// long corridor or belt still names its own segment rather than a small piece whose centre is nearer.
        /// </summary>
        int SegmentAt(OB_CourseLayout layout, int stage, Vector3 position) {
            if (indexedLayout != layout) {
                indexedLayout = layout;
                piecesByStage.Clear();
                pieceVolumes.Clear();
                for (int s = 0; s < layout.StageCount; s++) piecesByStage.Add(new List<int>());
                for (int i = 0; i < layout.pieces.Count; i++) {
                    OB_Piece piece = layout.pieces[i];
                    // Pieces that take no space (fields, pickups) count as a point at their centre.
                    pieceVolumes.Add(OB_PieceVolumes.TryGet(piece, out OB_Volume volume) ? volume : new OB_Volume(piece.position, Vector3.zero, 0f));
                    if (piece.segment >= 0 && piece.stage >= 0 && piece.stage < layout.StageCount) piecesByStage[piece.stage].Add(i);
                }
            }
            int best = -1;
            float bestDistance = float.PositiveInfinity, bestCentre = float.PositiveInfinity;
            foreach (int i in piecesByStage[stage]) {
                OB_Piece piece = layout.pieces[i];
                float distance = pieceVolumes[i].SqrDistance(position);
                // Inside two pieces at once (a coin over a platform, the seam of two corridors): the nearer centre.
                float centre = (piece.position - position).sqrMagnitude;
                if (distance < bestDistance || (distance == bestDistance && centre < bestCentre)) {
                    bestDistance = distance;
                    bestCentre = centre;
                    best = piece.segment;
                }
            }
            return best;
        }

        /// <summary>The star pill: stars collected in <paramref name="tier"/> out of the tier's stars.</summary>
        void RefreshStars(OB_Tier tier) {
            if (starPill == null || starsLabel == null) return;
            var layout = course.Layout;
            int total = layout.StarsInTier(tier);
            starPill.gameObject.SetActive(total > 0);
            if (total == 0) return;
            int got = 0;
            ulong stars = hasProgress ? progress.stars : 0;
            for (int s = 0; s < layout.StageCount && s < 64; s++)
                if (layout.stages[s].hasStar && layout.stages[s].tier == tier && (stars & (1UL << s)) != 0) got++;
            // Counted per tier (the toast counts the whole course).
            starsLabel.text = $"{got}<size=70%><alpha=#99> / {total}</size>";
        }

        /// <summary>Updates the clock and the line under it; strings are only rebuilt when what they show changes.</summary>
        void RefreshTimer() {
            float elapsed = Time.unscaledTime - roundReceivedAt;
            // Once finished, the clock holds the scored time (coins and stars off), the time the medal was judged on.
            float clock = hasProgress && progress.finished ? progress.scoredTime : Racing ? round.raceTime + elapsed : 0f;
            // A running clock never shows a tenth early; a finished one rounds like every other finish time on screen.
            bool final = hasProgress && progress.finished;
            int tenths = final ? Mathf.RoundToInt(Mathf.Max(0f, clock) * 10f) : Mathf.FloorToInt(Mathf.Max(0f, clock) * 10f);
            if (tenths != shownClockTenths) {
                shownClockTenths = tenths;
                timerLabel.SetCharArray(clockChars, 0, OB_Scoring.ClockTenths(tenths, clockChars));
            }
            bool split = Racing && Time.unscaledTime < splitUntil;
            // The clock speaks for itself: the line only shows a split, the closing count, or the wait for racers.
            // A racer who has finished is not short of time: they only wait for the results.
            string key = split ? "split" : round.phase switch {
                OB_Phase.Closing => final ? "results" : "closing",
                OB_Phase.Waiting => "waiting",
                _ => ""
            };
            int closesIn = key is "closing" or "results" ? Mathf.Max(0, round.secondsLeft - (int)elapsed) : -1;
            // The keys are literals, so a reference check is enough (a new split clears the key).
            if (ReferenceEquals(key, shownStatusKey) && closesIn == shownStatusSeconds) return;
            shownStatusKey = key;
            shownStatusSeconds = closesIn;
            statusLabel.text = key switch {
                "split" => splitText,
                "closing" => $"<color=#{ColorUtility.ToHtmlStringRGB(OB_Palette.Lava)}>{Seconds(closesIn)} left</color>",
                "results" => $"Results in {Seconds(closesIn)}",
                _ => key
            };
            // The split and the closing count sit on a pill: they are the lines read at a glance while running.
            bool pill = split || key is "closing" or "results";
            statusBacking.gameObject.SetActive(pill);
            if (pill) {
                float width = statusLabel.GetPreferredValues(statusLabel.text).x + statusBackingPadding;
                statusBacking.sizeDelta = new Vector2(width, statusBacking.sizeDelta.y);
            }
        }

        /// <summary>Shows a short message in the toast pill (other obby HUD parts, such as power-ups, announce through it too).</summary>
        public void Toast(string message, Color accent, float seconds = -1f) => Toast(message, accent, seconds, Headline.None);

        void Toast(string message, Color accent, float seconds, Headline says) {
            // A new toast replaces the one that held a HUD word back, so that word comes back first.
            if (headline != Headline.None && says != headline) ReleaseHeadline();
            headline = says;
            toastLabel.text = message;
            // Short words get a short pill: the pill hugs its text instead of spanning the screen.
            float width = toastLabel.GetPreferredValues(message, toastMaxWidth, 0f).x + toastPadding;
            toast.sizeDelta = new Vector2(Mathf.Clamp(width, toastMinWidth, Mathf.Max(toastMinWidth, toastMaxWidth)), toast.sizeDelta.y);
            toastBackground.color = accent.WithAlpha(toastOpacity);
            toastLabel.color = accent.grayscale > ToastInkAbove ? OB_Palette.Ink : OB_Palette.Paper;
            toastShownAt = Time.unscaledTime;
            toastUntil = Time.unscaledTime + (seconds > 0f ? seconds : toastSeconds);
            Punch.Pop(toast, toastPopFrom, toastPopSeconds);
            // The HUD word this toast now says hides at once (the card and chip were drawn before the toast went up).
            if (says != Headline.None) RefreshStage();
        }

        /// <summary>The toast stopped naming the tier or the medal: the word it held back comes back, with a pop.</summary>
        void ReleaseHeadline() {
            Headline was = headline;
            if (was == Headline.None) return;
            headline = Headline.None;
            RefreshStage();
            if (was == Headline.Tier && tierChip.enabled) Punch.Pop(tierChip.rectTransform, stagePopFrom, stagePopSeconds);
            else if (was == Headline.Medal) Punch.Pop(stageCard, stagePopFrom, stagePopSeconds);
        }
    }
}
