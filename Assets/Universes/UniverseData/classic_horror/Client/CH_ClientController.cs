using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using RyanAssets.Client.ClientUI.Spectate;
using RyanAssets.Client.ClientUI.Topbar;
using RyanAssets.GameFeel;
using RyanAssets.Shop.Client;
using RyanAssets.Input;
using RyanAssets.Shared.Globals;
using RyanAssets.Tools.Shared;
using RyanAssets.UI.GameHud;
using RyanAssets.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// Presentation and input for The Drowned Choir; the server decides everything. Binds the night's state to the HUD,
    /// the items in the world, the cutscenes, the voices and the scares, and sends what the investigator presses E on
    /// (and R, to put down what they carry).
    /// </summary>
    public sealed class CH_ClientController : MonoBehaviour {
        [Header("Objective card")]
        public GameObject objectiveCard;
        public TMP_Text chapterLabel;
        public TMP_Text objectiveLabel;
        public TMP_Text detailLabel;
        public UnityEngine.UI.Image actIcon;
        [Tooltip("Tonight's progress (\"2/4 ready\", \"1/3 freed\") and the time since the night began.")]
        public HudChip progressChip, timerChip;
        [Tooltip("What you are carrying and where it goes; hidden with empty hands.")]
        public HudChip carryChip;
        public ObjectiveCompass objectiveCompass;

        [Header("Prompts")]
        public HudPopup interactionPrompt;
        public TMP_Text interactionLabel;
        public GameObject interactionKey;
        [Tooltip("The dot in the middle of the screen; hidden while a card, the shop or a hiding place has the view.")]
        public GameObject reticle;
        [SerializeField, Min(0.5f)] float interactionReach = CH_Reach.Interaction;
        [SerializeField, Range(0f, 1f)] float focusAlignment = 0.88f;
        [SerializeField, Min(0.02f)] float focusInterval = 0.08f;
        [Tooltip("Pointing at something this close is easier: the alignment it needs falls to this at closeFocusDistance.")]
        [SerializeField, Range(0f, 1f)] float closeFocusAlignment = 0.55f;
        [SerializeField, Min(0.1f)] float closeFocusDistance = 0.8f;
        [Tooltip("A candidate must be within this much alignment of the best one so far to take the focus from it.")]
        [SerializeField, Range(0f, 1f)] float focusAlignmentSlack = 0.25f;
        [Tooltip("Seconds the wardrobe crack takes to fade in or out as you hide or leave.")]
        [SerializeField, Min(0.01f)] float hidingFadeSeconds = 0.25f;
        [Tooltip("Above this fear, the hiding label tells you to keep quiet instead of how to leave.")]
        [SerializeField, Range(0f, 1f)] float quietFear = 0.4f;
        [SerializeField, Min(0.5f)] float feedbackSeconds = 2.5f;
        [SerializeField, Min(0.1f)] float pendingInteractionSeconds = 1.5f;
        [Tooltip("Seconds between requests for the night's state until the first one arrives.")]
        [SerializeField, Min(0.5f)] float stateRequestInterval = 2f;

        [Header("Hiding")]
        [Tooltip("The view through the gaps of a wardrobe door while you hide.")]
        public CanvasGroup hidingOverlay;
        public TMP_Text hidingLabel;
        [Tooltip("The E key cap beside the hiding label; hidden while the label says to keep quiet.")]
        public GameObject hidingKey;

        [Header("Minigames")]
        public CH_PuzzlePanel puzzle;

        [Header("Boarding")]
        public HudPopup boardingPopup;
        public TMP_Text boardingLabel;

        [Header("Presenters")]
        public CH_RadioFeed radio;
        public CH_Journal journal;
        [Tooltip("Mara's shop: kit and torch glass, bought with account gold (key P).")]
        public ShopPanel shop;
        public CH_FearLoop fearLoop;
        public CH_AmbientScares ambientScares;
        public CH_Jumpscare jumpscare;
        public CH_VoicePlayer voice;
        public CH_CutsceneDirector cutscenes;
        public CH_ItemPresenter items;
        public CH_Apparitions apparitions;
        public CH_HidingView hidingView;

        [Header("Ending")]
        public HudPopup endingPopup;
        public UnityEngine.UI.Image endingDisc, endingIcon, endingStripe;
        public TMP_Text endingTitle, endingLabel;
        [Tooltip("The ending card's numbers, each over its caption: singers freed, lives lost, the night's time.")]
        public TMP_Text endingFreed, endingLivesLost, endingTime;
        [Tooltip("The record across nights beside tonight's numbers: endings found, and the best time when tonight did not set it.")]
        public TMP_Text endingEndings, endingBest;
        public GameObject endingEndingsStat, endingBestStat;
        [Tooltip("The line under the numbers: when the next night starts.")]
        public TMP_Text endingNextNight;
        [Tooltip("The ending card's emblem for each ending (CH_Story Ending* order; index 0 unused).")]
        public Sprite[] endingIcons = new Sprite[CH_Story.EndingCount];
        [Tooltip("How far the ending's title is lightened from its accent towards white.")]
        [SerializeField, Range(0f, 1f)] float endingTitleLift = 0.3f;
        [SerializeField] Color solvedAccent = new(0.94f, 0.68f, 0.32f);
        [SerializeField] Color failedAccent = new(0.86f, 0.24f, 0.2f);

        [Header("Story pieces (sermon pages, Lily's drawings)")]
        [Tooltip("The callout over a sermon page as it is read, and the dust it crumbles into.")]
        [SerializeField] Color sermonPageColor = new(0.86f, 0.8f, 0.62f);
        [Tooltip("The callout over one of Lily's drawings as it is read, and the dust it crumbles into: her crayon red.")]
        [SerializeField] Color drawingColor = new(0.92f, 0.5f, 0.48f);
        [Tooltip("A piece crumbling where it hung, heard by everyone near it (the journal's page turn plays as well).")]
        [SerializeField, FormerlySerializedAs("sermonPageCue")] SfxCue storyPieceCue = SfxCue.Whoosh;
        [SerializeField, Range(0f, 1f), FormerlySerializedAs("sermonPageVolume")] float storyPieceVolume = 0.5f;
        [SerializeField, Range(0.3f, 2f), FormerlySerializedAs("sermonPagePitch")] float storyPiecePitch = 0.55f;
        [Tooltip("The puff of dust a piece crumbles into: its size and how long it hangs.")]
        [SerializeField, Min(0.05f), FormerlySerializedAs("sermonPageDustSize")] float storyPieceDustSize = 0.4f;
        [SerializeField, Min(0.05f), FormerlySerializedAs("sermonPageDustSeconds")] float storyPieceDustSeconds = 0.5f;
        [Tooltip("How far above the sheet the \"Page III\" callout rises from.")]
        [SerializeField, Min(0f), FormerlySerializedAs("sermonPageCalloutLift")] float storyPieceCalloutLift = 0.6f;

        [Header("Icons")]
        public Sprite boatIcon;
        public Sprite choirIcon, bellIcon;

        [Header("Feedback")]
        public AudioSource objectiveCollectAudio;
        public AudioClip objectiveCollectCue;
        [SerializeField, Range(0f, 1f)] float collectShake = 0.12f;
        [SerializeField, Min(0.01f)] float collectShakeSeconds = 0.2f;
        [SerializeField] Color actTitleColor = new(0.94f, 0.68f, 0.32f);
        [SerializeField, Min(0.5f)] float actTitleSeconds = 3.5f;
        [Tooltip("Act card size relative to the shared overlay's largest text (1 = a countdown number).")]
        [SerializeField, Range(0.2f, 1f)] float actTitleSize = 0.45f;
        [SerializeField] bool equipFlashlightOnSpawn = true;
        [SerializeField, Min(0.1f)] float footstepPaceMultiplier = 3f;
        [Tooltip("Radio lines on one page of the journal's night log.")]
        [SerializeField, Min(1)] int linesPerLogPage = 4;

        enum FocusKind { None, Item, Slot, Hide, Station }

        readonly List<Vector3> navigationObjectives = new();
        // Teammates in a hiding place, with the renderers this switched off (only those come back on), and everyone hidden now.
        readonly Dictionary<int, List<Renderer>> hiddenCharacters = new();
        readonly HashSet<int> hiddenNow = new();
        readonly List<int> releasedCharacters = new();
        bool localHidden;
        CH_Map map;
        ClientManager manager;
        CH_StateBroadcast state;
        bool hasState;
        FocusKind focusKind, promptKind;
        int focusId = -1, focusIndex = -1, promptIndex = -1, pendingId = -1;
        CH_ItemKind? promptCarried;
        string focusPrompt;
        FocusKind pendingKind;
        float nextSnapshot, nextFocus, feedbackUntil, pendingUntil;
        string feedback;
        int visibilityMask;
        CharacterAnimator localCharacterAnimator;
        float previousFootstepPaceMultiplier = 1f;
        CH_ItemGlow focusedGlow;
        ToolFlashlightShared offeredFlashlight;
        string shownObjective, shownDetail;
        int shownProgress = -1, shownTotal = -1, shownCountdown = -1, shownTranscript = -1;
        CH_Phase? shownPhase;
        CH_ItemKind? shownCarry;
        bool endingShown, hasProgress;
        CH_ProgressBroadcast progress;
        CH_Phase cutscenePhase = CH_Phase.Waiting;
        readonly List<Transform> placedItems = new();
        /// <summary>Story pieces read tonight, newest first: they head the journal until the night ends (the save keeps them after).</summary>
        readonly List<string> nightPages = new();

        bool NightOver => hasState && state.phase is CH_Phase.Complete or CH_Phase.Failed;
        bool InCutscene => hasState && CH_Story.IsCutscene(state.phase);

        void Awake() {
            map = GetComponentInParent<CH_Map>();
            visibilityMask = ~LayerMask.GetMask("Character", "LocalCharacter", "UI", "Ignore Raycast");
            endingPopup.HideImmediate();
            interactionPrompt.HideImmediate();
            boardingPopup?.HideImmediate();
            puzzle.Bind(SendPuzzle);
            puzzle.SingerOfStation = SingerOfStation;
            if (hidingOverlay != null) hidingOverlay.alpha = 0f;
            radio.Clear();
            chapterLabel.text = CH_Story.Title;
            objectiveLabel.text = "";
            if (detailLabel != null) detailLabel.text = string.Empty;
            if (map != null) {
                voice.Bind(map.voices);
                // One puppet priest for the cutscenes and another for the apparitions, so neither interrupts the other.
                cutscenes.Bind(map.cutscenes, SpawnPuppet(map.priestActorPrefab, "Priest (cutscenes)"), SpawnPuppet(map.maraActorPrefab, "Mara (cutscenes)"));
                apparitions.actor = SpawnPuppet(map.priestActorPrefab, "Priest (apparitions)");
            }
        }

        CH_Puppet SpawnPuppet(GameObject prefab, string label) {
            if (prefab == null) { Debug.LogError($"[Drowned Choir] CH_Map has no puppet prefab for {label}; run Build Story Set."); return null; }
            GameObject puppet = Instantiate(prefab, map.transform);
            puppet.name = label;
            return puppet.GetComponent<CH_Puppet>();
        }

        void OnEnable() {
            if (shop != null) shop.Bind(CH_Shop.Catalog);
            ShopState.InventoryChanged += ApplyGlowReach;
            ApplyGlowReach();
            // A catch is always fatal and lives are what count: the shared health bar has nothing to say here.
            ClientHealthbar.Suppressed = true;
            ToolControls.interactPressed += Interact;
            CharacterControls.LockKeyboardZoom(); // E is this game's action key, not camera zoom
            ToolControls.journalPressed += OpenJournal;
            ToolControls.reloadToolPressed += PutDown;
        }

        void OnDisable() {
            ClientHealthbar.Suppressed = false;
            ShopState.InventoryChanged -= ApplyGlowReach;
            CH_ItemGlow.ReachScale = 1f;
            ToolControls.interactPressed -= Interact;
            CharacterControls.UnlockKeyboardZoom();
            ToolControls.journalPressed -= OpenJournal;
            ToolControls.reloadToolPressed -= PutDown;
            objectiveCompass?.SetDisplayAllowed(false);
            journal.Close();
        }

        void OnDestroy() {
            if (localCharacterAnimator != null) localCharacterAnimator.FootstepPaceMultiplier = previousFootstepPaceMultiplier;
            if (manager == null) return;
            manager.UnregisterBroadcast<CH_StateBroadcast>(OnState);
            manager.UnregisterBroadcast<CH_ScareBroadcast>(OnScare);
            manager.UnregisterBroadcast<CH_InteractionResult>(OnInteractionResult);
            manager.UnregisterBroadcast<CH_AmbientScareBroadcast>(OnAmbientScare);
            manager.UnregisterBroadcast<CH_VoiceBroadcast>(OnVoice);
            manager.UnregisterBroadcast<CH_ProgressBroadcast>(OnProgress);
            manager.UnregisterBroadcast<CH_PuzzleBroadcast>(OnPuzzle);
            manager.UnregisterBroadcast<CH_PageBroadcast>(OnPage);
        }

        void Update() {
            ConfigureLocalFootsteps();
            EquipFlashlightOnSpawn();
            if (manager == null && InstanceFinder.ClientManager != null) {
                manager = InstanceFinder.ClientManager;
                manager.RegisterBroadcast<CH_StateBroadcast>(OnState);
                manager.RegisterBroadcast<CH_ScareBroadcast>(OnScare);
                manager.RegisterBroadcast<CH_InteractionResult>(OnInteractionResult);
                manager.RegisterBroadcast<CH_AmbientScareBroadcast>(OnAmbientScare);
                manager.RegisterBroadcast<CH_VoiceBroadcast>(OnVoice);
                manager.RegisterBroadcast<CH_ProgressBroadcast>(OnProgress);
                manager.RegisterBroadcast<CH_PuzzleBroadcast>(OnPuzzle);
                manager.RegisterBroadcast<CH_PageBroadcast>(OnPage);
                items.Bind(map, manager);
            }
            if (manager != null && manager.Started && Time.unscaledTime > nextSnapshot && !hasState) {
                nextSnapshot = Time.unscaledTime + stateRequestInterval;
                manager.Broadcast(new CH_StateRequest { version = CH_StateRequest.CurrentVersion });
            }
            if (!hasState) return;
            if (Time.unscaledTime > nextFocus) { nextFocus = Time.unscaledTime + focusInterval; UpdateFocus(); }
            radio.SetSuppressed(NightOver);
            items.SetLocalHeldVisible(!InCutscene && !localHidden);
            items.SetGlowsAllowed(!InCutscene);
            UpdateHiding();
            UpdateReticle();
            if (voice.TranscriptRevision != shownTranscript) {
                shownTranscript = voice.TranscriptRevision;
                journal.SetEntries(TranscriptEntries());
            }
        }

        /// <summary>The dot is for aiming at the world: not while a card, the journal, the shop or a wardrobe door has the view.</summary>
        void UpdateReticle() {
            if (reticle == null) return;
            bool show = !puzzle.IsOpen && !journal.IsOpen && !(shop != null && shop.IsOpen) && !LocalHidden && !NightOver && !InCutscene;
            if (reticle.activeSelf != show) reticle.SetActive(show);
        }

        /// <summary>Field Glasses make items glow from further off: set when the loadout changes, not every frame.</summary>
        void ApplyGlowReach() =>
            CH_ItemGlow.ReachScale = ShopState.IsEquipped(CH_PerkIds.KeenEye) ? CH_PerkEffects.Of(CH_PerkIds.KeenEye).GlowScale : 1f;

        void ConfigureLocalFootsteps() {
            if (localCharacterAnimator != null || LocalPlayer.Character == null
                || !LocalPlayer.Character.TryGetComponent(out localCharacterAnimator)) return;
            previousFootstepPaceMultiplier = localCharacterAnimator.FootstepPaceMultiplier;
            localCharacterAnimator.FootstepPaceMultiplier = footstepPaceMultiplier;
        }

        /// <summary>Once per flashlight the server hands out: put it in the investigator's hand unless they hold another tool.</summary>
        void EquipFlashlightOnSpawn() {
            GameCharacter character = LocalPlayer.Character;
            if (!equipFlashlightOnSpawn || character == null || character.IsDead) return;
            ToolFlashlightShared flashlight = fearLoop.LocalFlashlight;
            if (flashlight == null || flashlight == offeredFlashlight) return;
            offeredFlashlight = flashlight;
            if (character.ActiveTool.Value == null) character.SwitchTool(flashlight);
        }

        // ---- Broadcasts --------------------------------------------------------------------------------------------------

        CH_NightVariant? shownVariant;

        /// <summary>Fog for tonight's variant, set once per change.</summary>
        void ApplyNightVariant(CH_NightVariant variant) {
            if (shownVariant == variant) return;
            shownVariant = variant;
            if (TryGetComponent(out CH_Atmosphere atmosphere)) atmosphere.SetNightVariant(variant);
        }

        void OnState(CH_StateBroadcast next, Channel channel) {
            if (next.items == null || next.slots == null || map == null) return;
            bool fresh = !hasState || state.seed != next.seed;
            if (fresh) ResetNight();
            CH_Phase previous = hasState ? state.phase : CH_Phase.Waiting;
            state = next;
            hasState = true;

            UpdateCutscene(next, previous, fresh);
            UpdateObjective(next);
            ApplyNightVariant((CH_NightVariant)next.variant);
            if (!fresh && next.phase != previous && CH_Story.ActCard(next.phase, (CH_NightVariant)next.variant) is string card)
                ScreenFx.ShowText(card, actTitleColor, actTitleSeconds, actTitleSize);
            items.Apply(next, LocalCharacterId(), LocalCarried(), fresh);
            KeepReadPages(next);
            UpdateStations(next);
            UpdateHiddenCharacters(next);
            UpdateBoarding(next);
            ShowEnding(next);
            RefreshNavigation();
            Transform presence = FindObject(next.monsterId);
            voice.SetMonster(presence);
            fearLoop.SetThreat(presence, CH_Story.IsPlayable(next.phase));
        }

        void ResetNight() {
            journal.NewNight();
            jumpscare.ResetNight();
            apparitions.ResetNight();
            voice.ResetNight();
            nightPages.Clear();
            items.ResetNight();
            cutscenes.Stop();
            puzzle.ForceClose();
            cutscenePhase = CH_Phase.Waiting;
            feedbackUntil = 0;
            endingShown = false;
            pendingId = -1;
            shownObjective = shownDetail = null;
            shownProgress = shownTotal = shownCountdown = -1;
            shownPhase = null;
            shownCarry = null;
            foreach (var pair in hiddenCharacters) ShowCharacter(pair.Value);
            hiddenCharacters.Clear();
            localHidden = false;
            hidingView.Exit();
            promptKind = FocusKind.None;
            promptIndex = -1;
        }

        void OnPuzzle(CH_PuzzleBroadcast message, Channel channel) {
            if (!hasState || message.seed != state.seed) return;
            puzzle.OnBroadcast(message);
            nextFocus = 0;
        }

        /// <summary>The bell's chains are shown until its locks are picked.</summary>
        void UpdateStations(CH_StateBroadcast next) {
            if (map.bellChains == null || next.stations == null) return;
            bool chained = !BellUnchained(next);
            if (map.bellChains.activeSelf != chained) map.bellChains.SetActive(chained);
        }

        static bool BellUnchained(CH_StateBroadcast from) {
            if (from.stations == null) return true;
            foreach (CH_StationView station in from.stations) if (station.kind == CH_PuzzleKind.BellLock) return station.done;
            return true;
        }

        int SingerOfStation(int stationId) =>
            hasState && state.stations != null && stationId >= 0 && stationId < state.stations.Length ? state.stations[stationId].singer : -1;

        void OnVoice(CH_VoiceBroadcast line, Channel channel) {
            if (!hasState || line.seed != state.seed) return;
            voice.Play(line);
        }

        void OnProgress(CH_ProgressBroadcast record, Channel channel) {
            progress = record;
            hasProgress = true;
            journal.SetEntries(TranscriptEntries(), announce: false);
            // The card may already be up when the record arrives (it is sent once the night's ending is saved).
            if (endingShown) ShowTonight(state);
        }

        /// <summary>Someone read one of the night's story pieces: it crumbles where it hung, and its words head everyone's journal.</summary>
        void OnPage(CH_PageBroadcast page, Channel channel) {
            CH_StoryBook book = CH_StoryBooks.Of(page.kind);
            if (!hasState || page.seed != state.seed || book == null || !book.IsValid(page.page)) return;
            AddNightPage(book, page.page);
            Vector3 sheet = CH_Night.ItemReachPoint(page.kind, page.position);
            Color colour = book == CH_StoryBooks.Lily ? drawingColor : sermonPageColor;
            GameFx.Poof(sheet, storyPieceDustSize, colour, storyPieceDustSeconds);
            GameSfx.PlayAt(storyPieceCue, sheet, storyPieceVolume, storyPiecePitch);
            FloatingText.Callout(sheet + Vector3.up * storyPieceCalloutLift, book.Label(page.page), colour);
        }

        /// <summary>
        /// A page that is gone from the night's items was read: someone who joined after it was read (and so never got its
        /// broadcast) still finds it in the journal. Without the crumble, which already happened.
        /// </summary>
        void KeepReadPages(CH_StateBroadcast next) {
            foreach (CH_ItemView item in next.items)
                if (item.state == CH_ItemState.Read && CH_StoryBooks.Of(item.kind) is { } book && book.IsValid(item.page)) AddNightPage(book, item.page);
        }

        void AddNightPage(CH_StoryBook book, int page) {
            string entry = book.Entry(page);
            if (nightPages.Contains(entry)) return;
            nightPages.Insert(0, entry);
            journal.SetEntries(TranscriptEntries());
        }

        void OnScare(CH_ScareBroadcast scare, Channel channel) {
            if (!hasState || scare.seed != state.seed) return;
            if (scare.kind is CH_ScareKind.Apparition or CH_ScareKind.Watcher) {
                // One that arrives as a scene starts would stand in the scene's frame.
                if (!cutscenes.Playing) apparitions.Play(scare.kind, scare.sequence);
            }
            else jumpscare.Play(scare.sequence, scare.kind);
        }

        void OnAmbientScare(CH_AmbientScareBroadcast scare, Channel channel) {
            if (!hasState || scare.seed != state.seed || NightOver) return;
            ambientScares.Play(scare);
        }

        void OnInteractionResult(CH_InteractionResult result, Channel channel) {
            if (!hasState || result.seed != state.seed) return;
            feedback = result.accepted ? "" : result.message;
            feedbackUntil = result.accepted ? 0 : Time.unscaledTime + feedbackSeconds;
            pendingId = -1;
            if (result.accepted && result.target is CH_Target.Item or CH_Target.Slot) {
                if (objectiveCollectAudio != null && objectiveCollectCue != null) objectiveCollectAudio.PlayOneShot(objectiveCollectCue);
                CameraShake.Kick(collectShake, collectShakeSeconds);
            }
            nextFocus = 0;
        }

        // ---- Presentation ------------------------------------------------------------------------------------------------

        void UpdateCutscene(CH_StateBroadcast next, CH_Phase previous, bool fresh) {
            if (CH_Story.IsCutscene(next.phase)) {
                if (cutscenePhase != next.phase) {
                    cutscenePhase = next.phase;
                    journal.Close();
                    puzzle.ForceClose();
                    placedItems.Clear();
                    items.CollectPlaced(placedItems);
                    apparitions.Cancel();
                    cutscenes.Play(next.phase, fresh ? next.phaseSeconds : 0f, placedItems);
                }
            } else if (cutscenePhase != CH_Phase.Waiting) {
                cutscenePhase = CH_Phase.Waiting;
                cutscenes.Stop();
            }
        }

        void UpdateObjective(CH_StateBroadcast next) {
            if (objectiveCard != null && objectiveCard.activeSelf == NightOver) objectiveCard.SetActive(!NightOver);
            if (next.objective != shownObjective) {
                shownObjective = next.objective;
                chapterLabel.text = CH_Story.ActName(next.phase);
                objectiveLabel.text = next.objective;
                if (actIcon != null) actIcon.sprite = ActIcon(next.phase);
            }
            if (detailLabel != null && next.detail != shownDetail) {
                shownDetail = next.detail;
                detailLabel.text = next.detail;
                detailLabel.gameObject.SetActive(!string.IsNullOrEmpty(next.detail));
            }
            // The act too: the chip's word and icon change with it even when the count happens to stay the same.
            if (next.progress != shownProgress || next.progressTotal != shownTotal || next.phase != shownPhase) {
                shownProgress = next.progress;
                shownTotal = next.progressTotal;
                shownPhase = next.phase;
                progressChip.gameObject.SetActive(next.progressTotal > 0);
                progressChip.SetIcon(ActIcon(next.phase));
                progressChip.Text = $"{next.progress}/{next.progressTotal} {ProgressWord(next.phase)}";
            }
            // The clock counts the night up; the boarding card carries the countdown on its own.
            int seconds = next.nightSeconds;
            if (seconds != shownCountdown) {
                shownCountdown = seconds;
                timerChip.Text = FormatTime(seconds);
            }
            CH_ItemKind? carried = LocalCarried();
            if (carryChip != null && carried != shownCarry) {
                shownCarry = carried;
                carryChip.gameObject.SetActive(carried.HasValue);
                if (carried.HasValue) carryChip.Text = CarryText(carried.Value);
            }
        }

        // Boarding is about the boat again, whatever act it closes.
        Sprite ActIcon(CH_Phase phase) => phase is CH_Phase.Boarding or CH_Phase.Departure ? boatIcon : Act(phase) switch { 1 => boatIcon, 2 => choirIcon, _ => bellIcon };

        /// <summary>The word after the act's count: parts "ready", singers "freed", padlocks "open".</summary>
        static string ProgressWord(CH_Phase phase) => Act(phase) switch { 1 => "ready", 2 => "freed", _ => "open" };

        static int Act(CH_Phase phase) => phase switch {
            CH_Phase.Choir or CH_Phase.ChapelOpens => 2,
            CH_Phase.Sermon or CH_Phase.Boarding or CH_Phase.Departure => 3,
            _ => 1
        };

        // One or two words: the chip sits in the objective card's row next to the timer (R drops it, as the hotbar shows).
        static string CarryText(CH_ItemKind kind) => kind switch {
            CH_ItemKind.Fuel => "Fuel can",
            CH_ItemKind.Toolbox => "Toolbox",
            CH_ItemKind.Lantern => "Lantern",
            CH_ItemKind.Photograph => "Photo",
            CH_ItemKind.Candle => "Candle",
            CH_ItemKind.MusicBox => "Music box",
            _ => CH_Story.ItemName(kind)
        };

        void UpdateBoarding(CH_StateBroadcast next) {
            if (boardingPopup == null) return;
            bool boarding = next.phase == CH_Phase.Boarding;
            boardingPopup.SetVisible(boarding);
            if (boarding) boardingLabel.text = next.countdown.ToString();
        }

        void UpdateHiddenCharacters(CH_StateBroadcast next) {
            // A teammate inside a wardrobe is not standing in front of it.
            hiddenNow.Clear();
            if (next.hides != null) foreach (CH_HideView hide in next.hides) if (hide.occupantId >= 0) hiddenNow.Add(hide.occupantId);
            int local = LocalCharacterId();
            bool wasHidden = localHidden;
            localHidden = local >= 0 && hiddenNow.Contains(local);
            if (localHidden && !wasHidden) LookOutOf(next.hides, local);
            else if (!localHidden && wasHidden) hidingView.Exit();
            items.SetHiddenCharacters(hiddenNow);
            // Only remembered once their character exists here, so a late joiner keeps trying on each state.
            foreach (int id in hiddenNow)
                if (id != local && !hiddenCharacters.ContainsKey(id) && TryHideCharacter(id, out List<Renderer> switchedOff)) hiddenCharacters.Add(id, switchedOff);
            releasedCharacters.Clear();
            foreach (int id in hiddenCharacters.Keys) if (!hiddenNow.Contains(id)) releasedCharacters.Add(id);
            foreach (int id in releasedCharacters) { ShowCharacter(hiddenCharacters[id]); hiddenCharacters.Remove(id); }
        }

        /// <summary>Switches off a teammate's visible renderers and returns them; false if their character has not spawned here.</summary>
        bool TryHideCharacter(int characterId, out List<Renderer> switchedOff) {
            switchedOff = null;
            Transform character = FindObject(characterId);
            if (character == null) return false;
            switchedOff = new List<Renderer>();
            foreach (Renderer part in character.GetComponentsInChildren<Renderer>(true)) {
                if (!part.enabled) continue;
                part.enabled = false;
                switchedOff.Add(part);
            }
            return true;
        }

        /// <summary>Turns back on exactly what <see cref="TryHideCharacter"/> turned off (parts off for other reasons stay off).</summary>
        static void ShowCharacter(List<Renderer> switchedOff) {
            foreach (Renderer part in switchedOff) if (part != null) part.enabled = true;
        }

        bool LocalHidden => hasState && localHidden;

        /// <summary>Looks out through the door of the hiding place <paramref name="local"/> is in.</summary>
        void LookOutOf(CH_HideView[] hides, int local) {
            foreach (CH_HideView hide in hides) {
                if (hide.occupantId != local || map.hidingSpots == null || hide.id < 0 || hide.id >= map.hidingSpots.Length) continue;
                CH_HidingSpot spot = map.hidingSpots[hide.id];
                if (spot == null) return;
                hidingView.Enter(spot.Exit - spot.Inside, fearLoop.LocalFlashlight != null ? fearLoop.LocalFlashlight.gameObject : null);
                return;
            }
        }

        void UpdateHiding() {
            if (hidingOverlay == null) return;
            float target = LocalHidden ? 1f : 0f;
            cutscenes.HideGameplayHud = LocalHidden;
            hidingOverlay.alpha = Mathf.MoveTowards(hidingOverlay.alpha, target, Time.unscaledDeltaTime / hidingFadeSeconds);
            if (hidingLabel != null && LocalHidden) {
                bool hush = fearLoop.Fear > quietFear;
                hidingLabel.text = hush ? "Shh" : "Leave";
                if (hidingKey != null) hidingKey.SetActive(!hush);
            }
        }

        /// <summary>The ending card: its emblem and title, the epilogue, the night in numbers and when the next night starts.</summary>
        void ShowEnding(CH_StateBroadcast next) {
            bool over = next.phase is CH_Phase.Complete or CH_Phase.Failed;
            endingPopup.SetVisible(over);
            // The spectate bar shares the bottom of the screen with the card; while the night is over the card wins.
            ClientSpectate.SetBarHidden(over);
            if (!over) { endingShown = false; return; }
            if (endingNextNight != null) endingNextNight.text = $"Next night in {next.nextNightSeconds}s";
            if (endingShown) return;
            endingShown = true;
            int ending = Mathf.Clamp(next.ending, 0, CH_Story.Endings.Length - 1);
            string text = CH_Story.Endings[ending];
            int split = text.IndexOf('\n');
            bool escaped = next.phase == CH_Phase.Complete;
            Color accent = escaped ? solvedAccent : failedAccent;
            endingTitle.text = split >= 0 ? text.Substring(0, split) : text;
            endingTitle.color = Color.Lerp(accent, Color.white, endingTitleLift);
            endingLabel.text = split >= 0 ? text.Substring(split + 1) : string.Empty;
            ShowTonight(next);
            endingDisc.color = endingStripe.color = accent;
            if (ending < endingIcons.Length && endingIcons[ending] != null) endingIcon.sprite = endingIcons[ending];
        }

        /// <summary>The night in numbers, and the investigator's record beside them.</summary>
        void ShowTonight(CH_StateBroadcast next) {
            int freed = 0;
            if (next.stations != null) foreach (CH_StationView station in next.stations) if (station.kind == CH_PuzzleKind.Hymn && station.done) freed++;
            if (endingFreed != null) endingFreed.text = $"{freed}/{CH_Story.SingersPerNight}";
            if (endingLivesLost != null) endingLivesLost.text = next.livesLost.ToString();
            if (endingTime != null) endingTime.text = FormatTime(next.nightSeconds);
            ShowRecord(next.nightSeconds);
        }

        /// <summary>The investigator's record: endings found, and the best time only when it differs from tonight's.</summary>
        void ShowRecord(int tonightSeconds) {
            if (endingEndingsStat != null) endingEndingsStat.SetActive(hasProgress);
            if (hasProgress && endingEndings != null) endingEndings.text = $"{EndingsFound(progress)}/{RealEndings.Length}";
            bool showBest = hasProgress && progress.bestSeconds > 0 && progress.bestSeconds != tonightSeconds;
            if (endingBestStat != null) endingBestStat.SetActive(showBest);
            if (showBest && endingBest != null) endingBest.text = FormatTime(progress.bestSeconds);
        }

        static int EndingsFound(CH_ProgressBroadcast record) {
            int endings = 0;
            foreach (byte ending in RealEndings) if ((record.endingsSeen & (1 << ending)) != 0) endings++;
            return endings;
        }

        static readonly byte[] RealEndings = { CH_Story.EndingTrue, CH_Story.EndingEscaped, CH_Story.EndingDrowned };

        // ---- Focus and interaction ------------------------------------------------------------------------------------------

        void UpdateFocus() {
            focusKind = FocusKind.None;
            focusId = focusIndex = -1;
            string prompt = null;
            Camera camera = Camera.main;
            bool canAct = camera != null && LocalPlayer.Character != null && !LocalPlayer.Character.IsDead
                && !journal.IsOpen && !NightOver && !InCutscene && CH_Story.IsPlayable(state.phase) && !puzzle.IsOpen;
            objectiveCompass?.SetDisplayAllowed(canAct && !LocalHidden);
            if (!canAct) {
                SetFocusedGlow(null);
                interactionPrompt.SetVisible(false);
                return;
            }
            if (pendingId >= 0 && Time.unscaledTime > pendingUntil) pendingId = -1;
            if (LocalHidden) {
                focusKind = FocusKind.Hide;
                focusId = -1;
                interactionPrompt.SetVisible(false);
                return;
            }
            Vector3 eye = camera.transform.position, forward = camera.transform.forward;
            float best = focusAlignment;
            CH_ItemKind? carried = LocalCarried();
            for (int i = 0; i < state.items.Length; i++) {
                CH_ItemView item = state.items[i];
                if (item.state != CH_ItemState.Resting || (pendingKind == FocusKind.Item && item.id == pendingId)) continue;
                if (item.kind == CH_ItemKind.Bell && !BellUnchained(state)) continue; // chained to the altar
                Consider(FocusKind.Item, i, CH_Night.ItemReachPoint(item.kind, item.position));
            }
            if (carried.HasValue) {
                for (int i = 0; i < state.slots.Length; i++)
                    if (state.slots[i].open) Consider(FocusKind.Slot, i, CH_Night.SlotReachPoint(state.slots[i].kind, state.slots[i].position));
            }
            if (!carried.HasValue && state.stations != null) {
                for (int i = 0; i < state.stations.Length; i++)
                    if (state.stations[i].available && puzzle.StationId != state.stations[i].id)
                        Consider(FocusKind.Station, i, CH_Night.StationReachPoint(state.stations[i].kind, state.stations[i].position));
            }
            if (map.hidingSpots != null) {
                for (int i = 0; i < map.hidingSpots.Length; i++) {
                    CH_HidingSpot spot = map.hidingSpots[i];
                    if (spot == null || (state.hides != null && i < state.hides.Length && state.hides[i].occupantId >= 0)) continue;
                    Consider(FocusKind.Hide, i, spot.Handle);
                }
            }
            // Only the winner's prompt is built, and only when the focus changed.
            if (focusKind != FocusKind.None) {
                if (focusKind != promptKind || focusIndex != promptIndex || carried != promptCarried) {
                    promptKind = focusKind;
                    promptIndex = focusIndex;
                    promptCarried = carried;
                    focusPrompt = PromptFor(focusKind, focusIndex, carried);
                }
                prompt = focusPrompt;
                focusId = focusKind switch {
                    FocusKind.Item => state.items[focusIndex].id, FocusKind.Slot => state.slots[focusIndex].id,
                    FocusKind.Station => state.stations[focusIndex].id, _ => focusIndex
                };
            }
            SetFocusedGlow(focusKind == FocusKind.Item ? items.GlowOf(focusId) : null);
            bool actionable = prompt != null;
            if (Time.unscaledTime < feedbackUntil && !string.IsNullOrEmpty(feedback)) { prompt = feedback; actionable = false; }
            else if (puzzle.Feedback is string refusal && !string.IsNullOrEmpty(refusal)) { prompt = refusal; actionable = false; }
            interactionPrompt.SetVisible(prompt != null);
            if (prompt == null) return;
            if (interactionLabel.text != prompt) interactionLabel.text = prompt;
            if (interactionKey.activeSelf != actionable) interactionKey.SetActive(actionable);

            void Consider(FocusKind kind, int index, Vector3 point) {
                Vector3 direction = point - eye;
                float distance = direction.magnitude;
                if (distance > interactionReach) return;
                float alignment = distance < 0.1f ? 1f : Vector3.Dot(forward, direction / distance);
                // Close things are easier to point at.
                float needed = Mathf.Lerp(closeFocusAlignment, best, Mathf.InverseLerp(closeFocusDistance, interactionReach, distance));
                if (alignment <= needed || alignment <= best - focusAlignmentSlack || !WorldInteraction.CanReach(eye, point, interactionReach, visibilityMask)) return;
                best = Mathf.Max(best, alignment);
                focusKind = kind;
                focusIndex = index;
            }
        }

        string PromptFor(FocusKind kind, int index, CH_ItemKind? carried) {
            switch (kind) {
                case FocusKind.Item:
                    if (CH_StoryBooks.Of(state.items[index].kind) is { } book) return book == CH_StoryBooks.Lily ? "Look" : "Read";
                    return (carried.HasValue ? "Swap for " : "Take ") + CH_Story.ItemInPrompt(state.items[index].kind);
                case FocusKind.Slot:
                    return SlotPrompt(state.slots[index], carried);
                case FocusKind.Station:
                    return CH_Story.StationPrompt(state.stations[index].kind, state.stations[index].singer);
                default:
                    return "Hide";
            }
        }

        /// <summary>What E does at a slot with the item in hand: two or three words, each place its own verb.</summary>
        static string SlotPrompt(CH_SlotView slot, CH_ItemKind? carried) => slot.kind switch {
            CH_SlotKind.BoatFuel => "Fill the tank",
            CH_SlotKind.BoatToolbox => "Stow the toolbox",
            CH_SlotKind.BoatLantern => "Hang the lantern",
            CH_SlotKind.Grave => "Lay it here",
            CH_SlotKind.LilyMarker => "Leave it for Lily",
            CH_SlotKind.BoatBell => "Load the bell",
            _ => carried.HasValue ? "Put down the " + CH_Story.ItemInPrompt(carried.Value) : "Put it here"
        };

        void SetFocusedGlow(CH_ItemGlow glow) {
            if (focusedGlow == glow) return;
            if (focusedGlow != null) focusedGlow.SetFocused(false);
            focusedGlow = glow;
            if (focusedGlow != null) focusedGlow.SetFocused(true);
        }

        void Interact() {
            if (!hasState) return;
            if (puzzle.IsOpen) { puzzle.Action(); return; }
            UpdateFocus();
            if (focusKind == FocusKind.Station && focusId >= 0 && !InCutscene) { puzzle.Request(focusId); return; }
            if (focusKind == FocusKind.Hide && LocalHidden) { Send(CH_Target.Hide, -1); return; }
            if (focusKind == FocusKind.None || focusId < 0) return;
            CH_Target target = focusKind switch { FocusKind.Item => CH_Target.Item, FocusKind.Slot => CH_Target.Slot, _ => CH_Target.Hide };
            if (!Send(target, focusId)) return;
            pendingKind = focusKind;
            pendingId = focusId;
            pendingUntil = Time.unscaledTime + pendingInteractionSeconds;
        }

        /// <summary>R: set down what you carry, at your feet.</summary>
        void PutDown() {
            if (puzzle.IsOpen) { puzzle.Step(); return; }
            if (!hasState || LocalHidden || !CH_Story.IsPlayable(state.phase) || LocalCarried() == null) return;
            if (LocalPlayer.Character == null || LocalPlayer.Character.IsDead) return;
            Send(CH_Target.Drop, -1);
        }

        bool Send(CH_Target target, int id) {
            if (manager == null || !manager.Started || journal.IsOpen || InCutscene) return false;
            manager.Broadcast(new CH_InteractRequest { seed = state.seed, target = target, id = id });
            return true;
        }

        bool SendPuzzle(CH_PuzzleAction action, int station, float value) {
            if (manager == null || !manager.Started || !hasState || InCutscene) return false;
            manager.Broadcast(new CH_PuzzleRequest { seed = state.seed, stationId = station, action = action, value = value });
            return true;
        }

        void OpenJournal() {
            if (hasState && !InCutscene) journal.Open();
        }

        /// <summary>
        /// The journal's pages: tonight's story pieces first (the "New" badge announces it), then tonight's radio log a few
        /// lines to a page, then the Choir Book from the save, opening on its contents.
        /// </summary>
        string[] TranscriptEntries() {
            var lines = voice.Transcript;
            var entries = new List<string>(nightPages.Count + lines.Count / linesPerLogPage + CH_Story.SingerCount + CH_Story.EndingCount + CH_StoryBooks.Sermon.Count + CH_StoryBooks.Lily.Count + 4);
            entries.AddRange(nightPages);
            if (lines.Count == 0 && nightPages.Count == 0) entries.Add($"{TonightHeading}{CH_StoryText.Separator}Nothing yet.");
            for (int first = 0; first < lines.Count; first += linesPerLogPage) entries.Add(LogPage(lines, first));
            if (hasProgress) {
                entries.Add(CH_ChoirBook.Contents(progress.singersMet, progress.endingsSeen, progress.sermonPages, progress.lilyDrawings));
                foreach (string page in CH_ChoirBook.Pages(progress.singersMet, progress.endingsSeen, progress.sermonPages, progress.lilyDrawings))
                    if (!nightPages.Contains(page)) entries.Add(page); // tonight's page already heads the journal
            }
            return entries.ToArray();
        }

        /// <summary>The log's heading on its first page, and on the pages that carry it on.</summary>
        const string TonightHeading = "TONIGHT", TonightContinued = "TONIGHT, CONTINUED";
        /// <summary>The colour of a speaker's name in the log: the muted card text, so the words lead.</summary>
        const string LogSpeakerHex = "9A97A6";

        /// <summary>One page of the night's log: up to <see cref="linesPerLogPage"/> lines from <paramref name="first"/>, each under its speaker.</summary>
        string LogPage(IReadOnlyList<string> lines, int first) {
            logPage.Clear();
            logPage.Append(first == 0 ? TonightHeading : TonightContinued).Append(CH_StoryText.Separator);
            int last = Mathf.Min(lines.Count, first + linesPerLogPage);
            string previousSpeaker = null;
            for (int i = first; i < last; i++) {
                if (i > first && lines[i] == lines[i - 1]) continue; // a line said twice is logged once
                CH_StoryText.Split(lines[i], out string speaker, out string words);
                // A speaker's name heads their run of lines, as in a script, not every line.
                if (speaker != previousSpeaker) {
                    if (i > first) logPage.Append("\n");
                    if (!string.IsNullOrEmpty(speaker)) logPage.Append("<color=#").Append(LogSpeakerHex).Append("><size=85%>").Append(speaker).Append("</size></color>\n");
                    previousSpeaker = speaker;
                }
                logPage.Append(words).Append("\n");
            }
            return logPage.ToString().TrimEnd('\n');
        }

        readonly System.Text.StringBuilder logPage = new();

        // ---- Navigation --------------------------------------------------------------------------------------------------

        /// <summary>The compass points at the act's items, or, with something in hand, at where it goes.</summary>
        void RefreshNavigation() {
            navigationObjectives.Clear();
            if (hasState && !NightOver && CH_Story.IsPlayable(state.phase)) {
                CH_ItemKind? carried = LocalCarried();
                CH_ItemView? held = LocalCarriedView();
                if (carried.HasValue) {
                    foreach (CH_SlotView slot in state.slots)
                        if (slot.open && Fits(held.Value, slot)) navigationObjectives.Add(slot.position);
                } else if (state.phase == CH_Phase.Boarding) {
                    navigationObjectives.Add(map.boardingPoint.position);
                } else {
                    foreach (CH_ItemView item in state.items)
                        if (item.objective && item.state == CH_ItemState.Resting) navigationObjectives.Add(item.position);
                    if (state.stations != null)
                        foreach (CH_StationView station in state.stations) if (station.available) navigationObjectives.Add(station.position);
                }
            }
            objectiveCompass?.SetObjectives(navigationObjectives);
        }

        /// <summary>A relic goes on its own singer's grave; everything else goes where its kind goes (as CH_Night.Fits).</summary>
        static bool Fits(CH_ItemView item, CH_SlotView slot) =>
            slot.kind == CH_SlotKind.Grave ? item.singer >= 0 && item.singer == slot.singer : slot.accepts == item.kind;

        // ---- Lookups -----------------------------------------------------------------------------------------------------

        int LocalCharacterId() => LocalPlayer.Character != null ? LocalPlayer.Character.ObjectId : -1;

        CH_ItemView? LocalCarriedView() {
            if (!hasState || state.items == null) return null;
            int local = LocalCharacterId();
            if (local < 0) return null;
            foreach (CH_ItemView item in state.items) if (item.state == CH_ItemState.Carried && item.carrierId == local) return item;
            return null;
        }

        CH_ItemKind? LocalCarried() => LocalCarriedView()?.kind;

        Transform FindObject(int objectId) =>
            manager != null && objectId >= 0 && manager.Objects.Spawned.TryGetValue(objectId, out var found) && found != null ? found.transform : null;

        static string FormatTime(int seconds) {
            seconds = Mathf.Max(0, seconds);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
