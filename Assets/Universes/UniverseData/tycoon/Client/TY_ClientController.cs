using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.GameFeel;
using RyanAssets.Client.ClientUI.Chat;
using RyanAssets.Client.ClientUI.NameTag;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Draws Brick Tycoon from server state: who owns each plot, bought items, lane buy pads,
    /// collector totals, gold coins, the local player's daily chest and pet crate, every owner's pet and
    /// the bricks that ride each belt,
    /// and feeds the HUD and the game feel. Bricks are cosmetic; cash is counted on the server.
    /// </summary>
    public sealed class TY_ClientController : MonoBehaviour {
        [Tooltip("The HUD on this prefab.")]
        public TY_Hud hud;
        [Tooltip("Sounds, particles and animations on this prefab.")]
        public TY_Feedback feedback;
        [Tooltip("Most bricks a belt shows at once.")]
        [SerializeField, Min(8)] int maxBricksPerBelt = 80;
        [Tooltip("Height above the belt where a dropped brick appears.")]
        [SerializeField, Min(0f)] float brickDropHeight = 2.2f;
        [Tooltip("How much bigger a brick gets per upgrader it passes (0.1 = 10%).")]
        [SerializeField, Min(0f)] float brickGrowthPerStage = 0.03f;
        [Tooltip("Smallest centre-to-centre gap between bricks on the belt, in metres; keep it above a fully grown brick's length "
            + "so bricks never touch. A due dropper waits for a gap. Visual only: income is counted on the server.")]
        [SerializeField, Min(0.1f)] float minBrickSpacing = 1.4f;
        [Tooltip("Share (0..1) of the belt's room the droppers may fill. When the owned droppers together want more bricks than that, "
            + "every dropper's visual interval is stretched by the same factor, so all of them keep dropping in proportion.")]
        [SerializeField, Range(0.1f, 1f)] float beltFill = 0.75f;

        [Header("Brick glow")]
        [Tooltip("Strength (0..1) of the pool of light under a brick per upgrade stage (0 = raw), in that stage's colour; 0 hides it. "
            + "It lies on the dark belt, so upgraded bricks stand out without bloom.")]
        [SerializeField] float[] brickGlowStrength = { 0f, 0f, 0f, 0f };

        [Header("Belt texture")]
        [Tooltip("+1 or -1: whichever makes the belt's arrows move with the bricks.")]
        [SerializeField] float beltScrollDirection = 1f;

        [Header("Lucky bricks")]
        [Tooltip("Size of a lucky brick against a plain one at the same stage.")]
        [SerializeField, Min(1f)] float luckyScale = 1.05f;
        [Tooltip("Degrees a lucky brick turns per second as it rides.")]
        [SerializeField] float luckySpinSpeed = 120f;
        [Tooltip("How much a lucky brick's glow swells and fades as it rides (0.5 = ±50% of luckyEmission), so it throbs among the plain ones. "
            + "Its size stays put: a swelling body puffed the studs into a pillow.")]
        [SerializeField, Range(0f, 1f)] float luckyPulse = 0.5f;
        [Tooltip("Glow pulses of a lucky brick per second.")]
        [SerializeField, Min(0.1f)] float luckyPulseRate = 2.5f;
        [Tooltip("Seconds between the sparkle bursts a lucky brick throws off as it rides.")]
        [SerializeField, Min(0.05f)] float luckySparkleSeconds = 0.35f;

        [Header("Auto-collector")]
        [Tooltip("Seconds between the '+$' popups of an auto-collecting plot.")]
        [SerializeField, Min(0.5f)] float autoPopupSeconds = 3f;

        static TY_ItemKind[] PadLanes => TY_Lanes.PadLanes;

        sealed class Ore {
            public Transform t; public TY_OreView view; public float distance; public int stage; public float scale;
            /// <summary>A lucky brick's tier (None for a plain brick), what it pays, its light pillar and its next sparkle burst.</summary>
            public TY_LuckyTier lucky;
            public long luckyValue;
            public FxHandle beam;
            public float sparkleAt;
        }

        sealed class PlotVisual {
            public TY_PlotState state;
            public readonly GameObject[] items = new GameObject[TY_Catalog.Count];
            public readonly TY_ButtonView[] pads = new TY_ButtonView[PadLanes.Length];
            public readonly float[] dropTimers = new float[TY_Catalog.Count];
#if UNITY_EDITOR
            /// <summary>Editor-only diagnostics: bricks dropped per item on this plot (read by test probes).</summary>
            public readonly int[] dropCounts = new int[TY_Catalog.Count];
#endif
            public readonly List<Ore> ores = new();
            public GameObject golden;
            public Renderer[] goldenParts;
            public Light[] goldenLights;
            public bool goldenTucked;
            public FxHandle beacon;
            /// <summary>The daily chest: shown on the local player's own plot only.</summary>
            public TY_ChestView chest;
            /// <summary>The pet crate: shown on the local player's own plot only.</summary>
            public TY_CrateView crate;
            public bool hasState;
        }

        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        TY_Map map;
        ClientManager manager;
        PlotVisual[] visuals;
        readonly Stack<Ore> orePool = new();
        TY_WalletBroadcast wallet;
        bool hasWallet, hasPlots;
        float nextRequest;
        float[] upgraderDistances;
        int[] upgraderItems;
        Color[] oreTints;
        MaterialPropertyBlock beltBlock;
        Vector4 beltTiling;
        float beltOffset, beltOffsetPerSecond;
        long autoEarned;
        float nextAutoPopup;
        float brickHalfHeight;
        /// <summary>Unscaled time when the daily chest comes back (from the last wallet).</summary>
        float chestBackAt;

        void Awake() {
            map = GetComponentInParent<TY_Map>();
            var distances = new List<float>();
            var items = new List<int>();
            for (int i = 0; i < TY_Catalog.Count; i++)
                if (TY_Catalog.Items[i].kind == TY_ItemKind.Upgrader) { distances.Add(TY_Catalog.BeltDistance(TY_Catalog.Items[i].itemPosition)); items.Add(i); }
            upgraderDistances = distances.ToArray();
            upgraderItems = items.ToArray();
            oreTints = new Color[map.oreMaterials?.Length ?? 0];
            for (int i = 0; i < oreTints.Length; i++)
                oreTints[i] = map.oreMaterials[i] != null && map.oreMaterials[i].HasProperty("_BaseColor") ? map.oreMaterials[i].GetColor("_BaseColor") : Color.white;
            brickHalfHeight = map.orePrefab != null ? HalfHeight(map.orePrefab.GetComponent<TY_OreView>()) : 0f;
        }

        /// <summary>Distance from the brick's pivot down to its bottom face, read from the authored brick mesh.</summary>
        static float HalfHeight(TY_OreView view) {
            var filter = view != null && view.body != null ? view.body.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null) return 0f;
            var body = view.body.transform;
            // From the mesh's lowest point (the studded body is not centred on its pivot: the studs stand above it).
            return -(filter.sharedMesh.bounds.min.y * body.localScale.y + body.localPosition.y);
        }

        [Tooltip("The HUD panels and screen edges that world signs (pad cards, price tags, item plates) keep clear of.")]
        [SerializeField] TY_HudMask hudMask = new();

        TY_BuildPreview preview;
        TY_PlateMask plates;
        TY_PetFollowers pets;
        TY_TrailFollowers trails;
        TY_AbilityInput abilityInput;
        MaterialPropertyBlock skinBlock;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Start() {
            // Tycoon places nothing: the shared Build menu would also open on B, the shop's key.
            RyanAssets.Input.StructureControls.onToggleStructureMenuEvent = null;
            gameObject.AddComponent<TY_CameraPost>();
            PrewarmWorldFonts();
            preview = gameObject.AddComponent<TY_BuildPreview>();
            preview.Setup(map.ghostMaterial, PadLanes.Length, hudMask, ScreenBusy);
            plates = gameObject.AddComponent<TY_PlateMask>();
            plates.Setup(hudMask);
            preview.UsePlates(plates);
            preview.UseBlockers(map.transform);
            plates.UseBlockedTest(preview.Blocked);
            plates.UseOpenCard(preview.OpenCard);
            if (feedback != null) feedback.ScreenReserved += plates.Reserve;
            // A rebirth's summary card waits for the rebirth banner to finish fading, rather than open under it.
            if (feedback != null && hud.retentionHud != null) hud.retentionHud.HoldSummary = () => feedback.BannerShowing;
            pets = gameObject.AddComponent<TY_PetFollowers>();
            pets.Setup(map, feedback);
            trails = gameObject.AddComponent<TY_TrailFollowers>();
            trails.Setup(map.PlotCount);
            abilityInput = gameObject.AddComponent<TY_AbilityInput>();
            if (hud.abilityBar != null) hud.abilityBar.Bind(abilityInput);
            visuals = new PlotVisual[map.PlotCount];
            for (int i = 0; i < visuals.Length; i++) {
                var v = visuals[i] = new PlotVisual();
                var view = map.plots[i];
                plates.TrackLabel(view.ownerLabel);
                plates.TrackLabel(view.ownerLabelInside);
                if (view.ownerLabel != null && view.ownerLabel.transform.parent.Find("BoardFrame") is Transform frame && frame.TryGetComponent(out Renderer board))
                    feedback.TrackBoard(board);
                for (int lane = 0; lane < PadLanes.Length; lane++) {
                    var go = Instantiate(map.padPrefabs[(int)PadLanes[lane]], view.itemRoot);
                    go.transform.localPosition = TY_Catalog.LanePosition(PadLanes[lane]);
                    go.transform.localRotation = Quaternion.identity;
                    go.name = $"Pad {TY_Lanes.Title(PadLanes[lane])}";
                    v.pads[lane] = go.GetComponent<TY_ButtonView>();
                    preview.TrackTag(v.pads[lane]);
                    go.SetActive(false);
                }
                if (map.goldCoinPrefab != null) {
                    v.golden = Instantiate(map.goldCoinPrefab, view.itemRoot);
                    v.golden.SetActive(false);
                    v.goldenParts = v.golden.GetComponentsInChildren<Renderer>(true);
                    v.goldenLights = v.golden.GetComponentsInChildren<Light>(true);
                }
                if (map.chestPrefab != null) {
                    var chest = Instantiate(map.chestPrefab, view.itemRoot);
                    chest.transform.localPosition = TY_Catalog.ChestPosition;
                    chest.transform.localRotation = Quaternion.identity;
                    v.chest = chest.GetComponent<TY_ChestView>();
                    chest.SetActive(false);
                }
                if (map.cratePrefab != null) {
                    var crate = Instantiate(map.cratePrefab, view.itemRoot);
                    crate.transform.localPosition = TY_Catalog.CratePosition;
                    crate.transform.localRotation = Quaternion.identity;
                    v.crate = crate.GetComponent<TY_CrateView>();
                    // The crate's price sign folds away under the pad cards and the HUD like a pad's price tag.
                    if (v.crate.label != null) preview.TrackSign(v.crate.label.transform.parent.gameObject);
                    crate.SetActive(false);
                }
                ApplyPlot(i, new TY_PlotState { plot = (byte)i, ownerId = -1, pet = -1 }, false);
            }
            SetUpBelt();
            hud.offlineCard.Closed += feedback.OfflineCollected;
        }

        /// <summary>
        /// Whether something has the whole screen's attention (a window, a big banner, the rebirth summary): pad cards
        /// stay shut and price tags fold away meanwhile.
        /// </summary>
        bool ScreenBusy() =>
            (hud != null && (hud.WindowOpen || (hud.retentionHud != null && hud.retentionHud.SummaryVisible)))
            || (feedback != null && feedback.BannerShowing);

        /// <summary>Every character a world label can show (names, prices, rates, multipliers).</summary>
        const string WorldCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789$.,/x%+-!?:·' ";

        /// <summary>
        /// Puts the world labels' characters in their fonts' atlases up front: a dynamic atlas that grew while a new label
        /// first drew showed that label's glyphs as solid blocks for a moment.
        /// </summary>
        void PrewarmWorldFonts() {
            var fonts = new HashSet<TMP_FontAsset>();
            foreach (TMP_Text text in map.GetComponentsInChildren<TMP_Text>(true))
                if (text.font != null) fonts.Add(text.font);
            foreach (TMP_FontAsset font in fonts) font.TryAddCharacters(WorldCharacters, out _);
        }

        void OnDestroy() {
            RestoreChat();
            if (feedback != null && plates != null) feedback.ScreenReserved -= plates.Reserve;
            if (hud != null && hud.retentionHud != null) hud.retentionHud.HoldSummary = null;
            nameView?.Dispose();
            if (hud != null && hud.offlineCard != null && feedback != null) hud.offlineCard.Closed -= feedback.OfflineCollected;
            // The game-feel kit outlives this scene: stop the coin beacons.
            if (visuals != null) foreach (var v in visuals) v.beacon.Stop(true);
            if (manager == null) return;
            manager.UnregisterBroadcast<TY_PlotsBroadcast>(OnPlots);
            manager.UnregisterBroadcast<TY_WalletBroadcast>(OnWallet);
            manager.UnregisterBroadcast<TY_EventBroadcast>(OnEvent);
            manager.UnregisterBroadcast<TY_LuckyBrickBroadcast>(OnLuckyBrick);
        }

        void Update() {
            if (manager == null && InstanceFinder.ClientManager != null) {
                manager = InstanceFinder.ClientManager;
                manager.RegisterBroadcast<TY_PlotsBroadcast>(OnPlots);
                manager.RegisterBroadcast<TY_WalletBroadcast>(OnWallet);
                manager.RegisterBroadcast<TY_EventBroadcast>(OnEvent);
                manager.RegisterBroadcast<TY_LuckyBrickBroadcast>(OnLuckyBrick);
            }
            if (manager != null && manager.Started && !hasPlots && Time.unscaledTime > nextRequest) {
                nextRequest = Time.unscaledTime + 2f;
                manager.Broadcast(new TY_StateRequest());
            }
            if (visuals == null) return;
            int local = LocalClientId;
            for (int i = 0; i < visuals.Length; i++) AnimateOre(i, Time.deltaTime, visuals[i].state.ownerId == local);
            ScrollBelts(Time.deltaTime);
            PopAutoEarnings();
            RefreshChest();
            UpdateBeacons();
            QuietChat();
            nameView ??= NameTagManager.OverrideView(nameFadeStart, Mathf.Max(nameFadeStart, nameFadeEnd));
        }

        // ---------------------------------------------------------------- chat
        [Tooltip("How visible chat lines stay once the chat is idle: joins and plot claims are not worth a permanent corner of the screen.")]
        [SerializeField, Range(0f, 1f)] float idleChatAlpha = 0f;
        ClientChat quietedChat;
        [Tooltip("Player name tags fade out between these camera distances (m): a neighbour's name across the map read as a stray line under the chat.")]
        [SerializeField, Min(0f)] float nameFadeStart = 32f, nameFadeEnd = 46f;
        NameTagManager.ViewOverride nameView;
        float chatIdleAlpha;
        bool chatSystemWakes;

        /// <summary>System lines no longer wake the chat, and idle lines fade out; restored when the game ends.</summary>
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

        /// <summary>
        /// A light pillar over your own gold coin, only while the coin itself is out of sight: it finds a coin across
        /// the plot, and stays off once the coin is in view so it never stands through the avatar.
        /// </summary>
        void UpdateBeacons() {
            Camera view = Camera.main;
            int local = LocalClientId;
            foreach (PlotVisual v in visuals) {
                if (v.golden == null) continue;
                TuckCoin(v, view);
                bool wanted = v.golden.activeInHierarchy && v.state.ownerId == local && !feedback.CoinInSight(view, v.golden.transform.position);
                if (wanted && !v.beacon.IsPlaying) v.beacon = feedback.StartBeacon(v.golden.transform);
                else if (!wanted && v.beacon.IsPlaying) v.beacon.Stop();
            }
        }

        [Tooltip("Metres from the camera inside which a gold coin is hidden: right by the lens it filled the foreground as a cut-off, blooming disc.")]
        [SerializeField, Min(0f)] float coinNearHide = 7f;

        /// <summary>Hides a gold coin (body and light) while it sits right in front of the camera.</summary>
        void TuckCoin(PlotVisual v, Camera view) {
            bool tuck = view != null && v.golden.activeInHierarchy
                && (v.golden.transform.position + Vector3.up * 1.4f - view.transform.position).sqrMagnitude < coinNearHide * coinNearHide;
            if (tuck == v.goldenTucked) return;
            v.goldenTucked = tuck;
            foreach (Renderer part in v.goldenParts) if (part != null) part.enabled = !tuck;
            foreach (Light glow in v.goldenLights) if (glow != null) glow.enabled = !tuck;
        }

        // ---------------------------------------------------------------- state
        void OnPlots(TY_PlotsBroadcast message, Channel channel) {
            if (message.plots == null || visuals == null) return;
            // The first snapshot after joining is drawn as it is; later changes are animated.
            bool live = hasPlots;
            hasPlots = true;
            foreach (var state in message.plots)
                if (state.plot < visuals.Length) ApplyPlot(state.plot, state, live);
            RefreshHud();
        }

        void OnWallet(TY_WalletBroadcast message, Channel channel) {
            if (hasWallet && message.plot != wallet.plot) ResetAutoEarnings();
            else if (hasWallet && message.plot >= 0 && message.plot == wallet.plot && message.plot < visuals.Length
                && TY_Catalog.AutoCollects(visuals[message.plot].state.purchased))
                autoEarned += message.lifetime - wallet.lifetime;
            wallet = message;
            hasWallet = true;
            abilityInput.SetWallet(message);
            chestBackAt = Time.unscaledTime + message.chestSeconds;
            RefreshPads();
            RefreshCrate();
            RefreshHud();
        }

        void OnEvent(TY_EventBroadcast e, Channel channel) {
            hud.ShowEvent(e);
            bool onPlot = e.plot >= 0 && e.plot < visuals.Length;
            switch (e.kind) {
                case TY_EventKind.Bought when onPlot && IsLandmark(e.item): LandmarkBuilt(e.plot, e.item); break;
                case TY_EventKind.Bought: feedback.Bought(); break;
                case TY_EventKind.Claimed when onPlot: feedback.Claimed(map.World(e.plot, TY_Catalog.ClaimPosition)); break;
                case TY_EventKind.TooPoor: feedback.Denied(); break;
                case TY_EventKind.Collected when onPlot:
                    feedback.Collected(map.World(e.plot, TY_Catalog.CollectPosition), e.amount);
                    hud.PunchCash();
                    break;
                case TY_EventKind.GoldenBrick when onPlot:
                    feedback.CoinGrabbed(map.World(e.plot, visuals[e.plot].state.goldenPosition), e.amount);
                    hud.PunchCash();
                    // Already shown: keep it out of the auto-collector's next popup.
                    if (TY_Catalog.AutoCollects(visuals[e.plot].state.purchased)) autoEarned -= e.amount;
                    break;
                case TY_EventKind.Rebirth:
                    // Earnings from before the rebirth must not pop up over the torn-down plot.
                    ResetAutoEarnings();
                    feedback.RebirthScreen((int)e.amount);
                    break;
                case TY_EventKind.Perk: feedback.Perk(); break;
                case TY_EventKind.CollectorFull: feedback.CollectorFull(); break;
                // The server sends wallets (with its multiplier) before this event.
                case TY_EventKind.Ability when e.item >= 0 && e.item < TY_Abilities.All.Length:
                    feedback.AbilityUsed((TY_AbilityId)e.item, e.extra == 1, LocalPlayerPosition());
                    break;
                case TY_EventKind.RushHour: feedback.RushStarted(hasWallet ? wallet.rushMultiplier : 0f); break;
                case TY_EventKind.RushHourOver: feedback.RushEnded(); break;
                case TY_EventKind.LuckyStorm: feedback.LuckyStormStarted(LocalPlayerPosition()); break;
                case TY_EventKind.LuckyStormOver: feedback.LuckyStormEnded(); break;
                case TY_EventKind.Goal: feedback.GoalCompleted(e.extra > 0); break;
                case TY_EventKind.DailyChest when onPlot:
                    feedback.ChestOpened(map.World(e.plot, TY_Catalog.ChestPosition), e.amount);
                    hud.PunchCash();
                    break;
                case TY_EventKind.OfflineEarnings: feedback.WelcomeBack(); break;
                case TY_EventKind.LuckyBrick when onPlot:
                    feedback.LuckyBrickSold(map.World(e.plot, TY_Catalog.FurnacePosition), (TY_LuckyTier)e.item, e.amount);
                    hud.PunchCash();
                    // Already shown: keep it out of the auto-collector's next popup.
                    if (TY_Catalog.AutoCollects(visuals[e.plot].state.purchased)) autoEarned -= e.amount;
                    break;
                case TY_EventKind.PetHatched when onPlot:
                    feedback.PetHatched(visuals[e.plot].crate, map.PetPrefab(e.item), e.item, (int)e.amount, e.extra);
                    break;
            }
        }

        static bool IsLandmark(int item) => item >= 0 && item < TY_Catalog.Count && TY_Catalog.Items[item].kind == TY_ItemKind.Landmark;

        /// <summary>
        /// A landmark is the reward of a rebirth milestone: a banner and fanfare as it lands, and the Brick
        /// Rocket (the last one) takes off once it has landed, then comes back to its pad.
        /// </summary>
        void LandmarkBuilt(int plot, int item) {
            TY_Item data = TY_Catalog.Items[item];
            feedback.LandmarkBuilt(map.World(plot, data.itemPosition), data.name);
            // The event comes before the plot update that places the model: launch once it is there.
            StartCoroutine(LaunchWhenPlaced(plot, item));
        }

        System.Collections.IEnumerator LaunchWhenPlaced(int plot, int item) {
            for (float waited = 0f; waited < 5f; waited += Time.deltaTime) {
                GameObject built = visuals[plot].items[item];
                if (built != null) {
                    if (built.TryGetComponent(out TY_RocketView rocket)) feedback.LaunchRocket(rocket);
                    yield break;
                }
                yield return null;
            }
        }

        Vector3 LocalPlayerPosition() {
            var character = RyanAssets.Rounds.CharacterLookup.ByClientId(LocalClientId);
            return character != null ? character.transform.position : Vector3.zero;
        }

        int LocalClientId => manager != null && manager.Connection != null ? manager.Connection.ClientId : -2;

        /// <param name="live">Animate what changed (false for the first state drawn after joining).</param>
        void ApplyPlot(int index, TY_PlotState state, bool live) {
            var v = visuals[index];
            var view = map.plots[index];
            TY_PlotState previous = v.state;
            bool ownerChanged = !v.hasState || previous.ownerId != state.ownerId;
            v.state = state;
            v.hasState = true;
            bool owned = state.ownerId >= 0;
            bool mine = owned && state.ownerId == LocalClientId;
            // A claim drops the claimer's saved build in; a rebirth tears the old build down and rebuilds.
            bool claimed = live && owned && ownerChanged && previous.ownerId < 0;
            bool reborn = live && owned && !ownerChanged && state.rebirths > previous.rebirths;
            bool animate = live && owned && (!ownerChanged || claimed);
            if (view.claimPad != null && view.claimPad.activeSelf == owned) view.claimPad.SetActive(!owned);
            string owner = owned
                ? state.ownerName + (state.rebirths > 0 ? $"  <size=70%><color=#FFC83D>R{state.rebirths}</color></size>" : "")
                : "FREE PLOT";
            if (view.ownerLabel != null) view.ownerLabel.text = owner;
            if (view.ownerLabelInside != null) view.ownerLabelInside.text = owner;
            if (reborn) {
                feedback.RebirthWorld(map.World(index, Vector3.zero));
                // The server drops lucky bricks still riding when the plot rebirths: they belong to the old run.
                PlainLuckyBricks(v);
            }
            int dropped = 0, torn = 0;
            // On a rebirth the starter collapses with the rest of the build and drops back in, so it shares the
            // tear-down spread; what the rebirth keeps (landmarks, a Head Office collector lane) stands still.
            ulong rebuilt = reborn ? previous.purchased & state.purchased & TY_Catalog.StarterMask : 0ul;
            int collapsing = TY_Catalog.OwnedCount(previous.purchased & ~state.purchased) + TY_Catalog.OwnedCount(rebuilt);
            float rebuildDelay = reborn ? feedback.rebuildDelay : 0f;
            for (int item = 0; item < TY_Catalog.Count; item++) {
                var data = TY_Catalog.Items[item];
                bool has = owned && TY_Catalog.Owns(state.purchased, item) && map.itemPrefabs[item] != null;
                if (has && v.items[item] == null) {
                    var go = Instantiate(map.itemPrefabs[item], view.itemRoot);
                    go.transform.localPosition = data.itemPosition;
                    go.transform.localRotation = Quaternion.Euler(0f, data.itemYaw, 0f);
                    go.name = data.name;
                    v.items[item] = go;
                    plates.Track(go);
                    if (animate) DropIn(go.transform, data.itemPosition, dropped++);
                } else if (has && TY_Catalog.Owns(rebuilt, item)) {
                    // Restored by the rebirth: it collapses with the rest of the build, then drops back in.
                    int order = dropped++;
                    feedback.Rebuild(v.items[item].transform, data.itemPosition, feedback.TearDownDelay(torn++, collapsing),
                        rebuildDelay + feedback.DropDelay(order), mine && order == 0);
                } else if (!has && v.items[item] != null) {
                    if (animate) feedback.TearDown(v.items[item], feedback.TearDownDelay(torn++, collapsing));
                    else Destroy(v.items[item]);
                    v.items[item] = null;
                }
            }
            if (v.golden != null) {
                bool show = owned && state.golden;
                bool appeared = show && !v.golden.activeSelf;
                if (show) v.golden.transform.localPosition = state.goldenPosition;
                if (v.golden.activeSelf != show) v.golden.SetActive(show);
                if (appeared && mine && live) feedback.CoinAppeared(v.golden.transform.position);
            }
            if (!owned) ClearOre(v);
            if (v.chest != null && v.chest.gameObject.activeSelf != mine) v.chest.gameObject.SetActive(mine);
            if (v.crate != null && v.crate.gameObject.activeSelf != mine) v.crate.gameObject.SetActive(mine);
            if (mine) RefreshCrate();
            pets.Set(index, state.ownerId, owned ? state.pet : -1, state.petLevel, live);
            trails.Set(index, owned ? state.ownerId : -1, state.trail);
            RefreshPads(index);

            // Only the first of several drops shakes the camera, so a restored build doesn't rattle for seconds.
            void DropIn(Transform item, Vector3 rest, int order) =>
                feedback.DropIn(item, rest, rebuildDelay + feedback.DropDelay(order), mine && order == 0);
        }

        void RefreshPads() {
            if (visuals != null) for (int i = 0; i < visuals.Length; i++) RefreshPads(i);
        }

        void RefreshPads(int index) {
            var v = visuals[index];
            bool owned = v.state.ownerId >= 0;
            bool mine = owned && v.state.ownerId == LocalClientId;
            for (int lane = 0; lane < PadLanes.Length; lane++) {
                var pad = v.pads[lane];
                if (pad == null) continue;
                ulong purchased = v.state.purchased;
                int rebirths = v.state.rebirths;
                int item = TY_Catalog.PadItem(purchased, PadLanes[lane], rebirths);
                // Investments are the owner's own business: other players' plots do not show the pad.
                bool show = owned && item >= 0 && (mine || PadLanes[lane] != TY_ItemKind.Invest);
                if (pad.gameObject.activeSelf != show) pad.gameObject.SetActive(show);
                // Your own pads hover a see-through copy of what they would build, where it would stand.
                if (mine) preview.Set(lane, show ? item : -1, show ? map.itemPrefabs[item] : null, map.plots[index].itemRoot, pad.transform, TY_Lanes.Color(PadLanes[lane]));
                else preview.Release(lane, pad.transform);
                if (!show) continue;
                var data = TY_Catalog.Items[item];
                long price = TY_Catalog.Price(item, rebirths, mine && hasWallet ? wallet.invested : 0);
                bool locked = !TY_Catalog.Available(purchased, item, rebirths);
                TY_ButtonLook look = !mine ? TY_ButtonLook.Foreign
                    : locked ? TY_ButtonLook.Locked
                    : hasWallet && wallet.cash >= price ? TY_ButtonLook.Affordable
                    : TY_ButtonLook.Expensive;
                float saved = price <= 0 ? 1f : hasWallet ? Mathf.Clamp01((float)wallet.cash / price) : 0f;
                TY_ButtonLook before = pad.Look;
                pad.Show(data, price, TY_Catalog.Effect(item, rebirths), map.Picture(item), look, TY_Catalog.LockReason(purchased, item, rebirths), saved);
                if (before == TY_ButtonLook.Expensive && look == TY_ButtonLook.Affordable) feedback.PadAffordable(pad.transform);
            }
        }

        void RefreshHud() {
            if (!hasWallet) return;
            TY_PlotState? plot = wallet.plot >= 0 && wallet.plot < visuals.Length ? visuals[wallet.plot].state : null;
            hud.Refresh(wallet, plot, map);
        }

        // ---------------------------------------------------------------- bricks on the belt
        /// <param name="mine">The local player's plot: dropper ticks and upgrade sparkles play only there.</param>
        void AnimateOre(int index, float dt, bool mine) {
            var v = visuals[index];
            if (!v.hasState || v.state.ownerId < 0 || map.orePrefab == null) return;
            var plot = map.plots[index].transform;
            DropBricks(v, plot, dt, mine);
            float end = TY_Catalog.BeltExit;
            for (int i = v.ores.Count - 1; i >= 0; i--) {
                var ore = v.ores[i];
                ore.distance += TY_Catalog.BeltSpeed * dt;
                int stage = 0;
                for (int u = 0; u < upgraderDistances.Length; u++)
                    if (ore.distance >= upgraderDistances[u] && TY_Catalog.Owns(v.state.purchased, upgraderItems[u])) stage++;
                if (stage != ore.stage) {
                    // Each upgrader passed: the brick takes the next stage's colour and glow, grows, and sparkles.
                    bool upgraded = ore.stage >= 0 && stage > ore.stage;
                    ore.stage = stage;
                    ore.scale = 1f + brickGrowthPerStage * stage;
                    Color tint = ore.lucky != TY_LuckyTier.None ? StyleLucky(ore) : StyleStage(ore, v.state.brick);
                    if (upgraded && mine) feedback.BrickUpgraded(ore.t.position, tint);
                }
                if (ore.distance >= end) {
                    // Someone else's lucky brick shows what it paid them; the owner's own pay pops up with the server's event.
                    if (ore.lucky != TY_LuckyTier.None) feedback.LuckyBrickBurned(ore.t.position, ore.lucky, mine ? 0 : ore.luckyValue);
                    RecycleOre(ore);
                    v.ores.RemoveAt(i);
                    continue;
                }
                // The brick grows about its centre, so lift it with its size: its bottom (and the light under it) stays on the belt.
                float size = ore.t.localScale.y;
                ore.t.position = plot.TransformPoint(new Vector3(TY_Catalog.BeltStartX + ore.distance, TY_Catalog.BeltTop + brickHalfHeight * size, TY_Catalog.BeltZ));
                ore.t.rotation = plot.rotation;
                if (ore.lucky != TY_LuckyTier.None) AnimateLucky(ore, plot);
            }
        }

        /// <summary>A lucky brick turns, throbs and throws off sparkles as it rides, so it reads as special even from far away.</summary>
        void AnimateLucky(Ore ore, Transform plot) {
            float time = Time.time;
            ore.t.rotation = plot.rotation * Quaternion.Euler(0f, ore.distance / TY_Catalog.BeltSpeed * luckySpinSpeed, 0f);
            Color tint = feedback.LuckyColor(ore.lucky);
            SetBodyColor(ore, tint, tint * (luckyEmission * (1f + luckyPulse * Mathf.Sin(time * luckyPulseRate * 2f * Mathf.PI))));
            if (time < ore.sparkleAt) return;
            ore.sparkleAt = time + luckySparkleSeconds;
            feedback.LuckySparkle(ore.t.position, ore.lucky);
        }

        /// <summary>
        /// Runs the droppers' visual timers and drops the bricks that are due. Every owned dropper must visibly drop, so:
        /// intervals are stretched by one common factor when the belt cannot fit them all (<see cref="DropStretch"/>), and a
        /// dropper may not drop while a dropper further down the belt has been waiting longer, because its brick would ride
        /// through that dropper's gap. Downstream droppers therefore cannot be starved by the cheap upstream ones.
        /// </summary>
        void DropBricks(PlotVisual v, Transform plot, float dt, bool mine) {
            float stretch = DropStretch(v.state.purchased);
            for (int item = 0; item < TY_Catalog.Count; item++) {
                if (!IsOwnedDropper(v, item)) continue;
                float interval = TY_Catalog.Items[item].interval * stretch;
                v.dropTimers[item] = Mathf.Min(v.dropTimers[item] + dt, interval * MaxDropBacklog);
            }
            for (int item = 0; item < TY_Catalog.Count; item++) {
                if (!IsOwnedDropper(v, item)) continue;
                var data = TY_Catalog.Items[item];
                float interval = data.interval * stretch;
                float waited = v.dropTimers[item] - interval;
                if (waited < 0f) continue;
                float drop = TY_Catalog.BeltDistance(data.itemPosition);
                if (!BeltClearAt(v, drop) || LongerWaitDownstream(v, item, drop, waited, stretch)) continue;
                v.dropTimers[item] -= interval;
                if (v.ores.Count >= maxBricksPerBelt) continue;
                v.ores.Add(SpawnOre(plot, drop));
#if UNITY_EDITOR
                v.dropCounts[item]++;
#endif
                if (mine) feedback.BrickDropped(plot.TransformPoint(data.itemPosition + Vector3.up * TY_Catalog.BeltTop));
            }
        }

        /// <summary>Most intervals a waiting dropper may fall behind; beyond that its missed bricks are skipped, not queued.</summary>
        const float MaxDropBacklog = 2f;

        static bool IsOwnedDropper(PlotVisual v, int item) =>
            TY_Catalog.Items[item].kind == TY_ItemKind.Dropper && TY_Catalog.Owns(v.state.purchased, item);

        /// <summary>1, or the factor that slows every dropper equally so their bricks fill at most <see cref="beltFill"/> of the belt.</summary>
        float DropStretch(ulong purchased) {
            float bricksPerSecond = 0f;
            for (int item = 0; item < TY_Catalog.Count; item++)
                if (TY_Catalog.Items[item].kind == TY_ItemKind.Dropper && TY_Catalog.Owns(purchased, item))
                    bricksPerSecond += 1f / TY_Catalog.Items[item].interval;
            float room = beltFill * TY_Catalog.BeltSpeed / minBrickSpacing;
            return bricksPerSecond > room ? bricksPerSecond / room : 1f;
        }

        /// <summary>True when a due dropper further down the belt than <paramref name="drop"/> has waited longer.</summary>
        bool LongerWaitDownstream(PlotVisual v, int item, float drop, float waited, float stretch) {
            for (int other = 0; other < TY_Catalog.Count; other++) {
                if (other == item || !IsOwnedDropper(v, other)) continue;
                var data = TY_Catalog.Items[other];
                float otherWaited = v.dropTimers[other] - data.interval * stretch;
                if (otherWaited > waited && TY_Catalog.BeltDistance(data.itemPosition) > drop) return true;
            }
            return false;
        }

        /// <summary>True when no brick on the belt is within <see cref="minBrickSpacing"/> of <paramref name="distance"/>.</summary>
        bool BeltClearAt(PlotVisual v, float distance) {
            foreach (var ore in v.ores)
                if (Mathf.Abs(ore.distance - distance) < minBrickSpacing) return false;
            return true;
        }

        /// <summary>Tints the light under the brick for its stage; raw bricks (strength 0) have none.</summary>
        /// <param name="skinTint">The brick skin's colour for this stage, or null for the authored look.</param>
        /// <param name="skinGlow">Extra glow a lit skin adds (it shows even on a raw brick).</param>
        void SetGlow(Ore ore, int stage, int look, Color? skinTint = null, float skinGlow = 0f) {
            float strength = brickGlowStrength.Length > 0 ? brickGlowStrength[Mathf.Min(stage, brickGlowStrength.Length - 1)] : 0f;
            strength = Mathf.Clamp01(strength + skinGlow * 0.5f);
            bool show = strength > 0f && (look >= 0 || skinTint.HasValue);
            ore.view.glow.enabled = show;
            if (show) {
                Color tint = skinTint ?? oreTints[look];
                tint.a = strength;
                ore.view.glow.color = tint;
            }
        }

        /// <summary>The look of a plain brick at <see cref="Ore.stage"/>: that stage's material and glow, or the owner's brick skin. Returns its tint.</summary>
        Color StyleStage(Ore ore, byte brickSkin) {
            int look = oreTints.Length > 0 ? Mathf.Min(ore.stage, oreTints.Length - 1) : -1;
            if (look >= 0) ore.view.body.sharedMaterial = map.oreMaterials[look];
            Color tint = look >= 0 ? oreTints[look] : Color.white;
            bool skinned = TY_Cosmetics.OverridesBricks(brickSkin);
            TY_BrickSkin skin = TY_Cosmetics.Brick(brickSkin);
            if (skinned) {
                tint = skin.Stage(ore.stage);
                SetBodyColor(ore, tint);
            } else {
                ore.view.body.SetPropertyBlock(null);
            }
            ore.t.localScale = Vector3.one * ore.scale;
            SetGlow(ore, ore.stage, look, skinned ? tint : null, skinned ? skin.emission : 0f);
            return tint;
        }

        [Tooltip("Stage material a Diamond or Cosmic brick is drawn with (tinted to its tier): the fired stage, a solid non-metallic plastic. The metallic gold stage tinted purple or blue read as see-through jelly.")]
        [SerializeField, Min(0)] int luckyMaterialStage = 1;
        [Tooltip("How strongly a lucky brick glows in its tier's colour (low: brighter, the pale tiers bloomed until the studs melted into a pillow).")]
        [SerializeField, Range(0f, 2f)] float luckyEmission = 0.25f;

        /// <summary>The look of a lucky brick: its tier's colour on a solid stage material, its own glow and a bigger body, with no light pool under it. Returns its tint.</summary>
        Color StyleLucky(Ore ore) {
            Color tint = feedback.LuckyColor(ore.lucky);
            if (map.oreMaterials != null && map.oreMaterials.Length > 0) {
                // A Gold brick is the gold stage's metal; Diamond and Cosmic are solid plastic in their colour.
                int stage = ore.lucky == TY_LuckyTier.Gold ? map.oreMaterials.Length - 1 : luckyMaterialStage;
                ore.view.body.sharedMaterial = map.oreMaterials[Mathf.Min(stage, map.oreMaterials.Length - 1)];
            }
            SetBodyColor(ore, tint, tint * luckyEmission);
            ore.t.localScale = Vector3.one * (ore.scale * luckyScale);
            // The brick glows by itself: a tinted pool under it read as a puddle on the belt.
            ore.view.glow.enabled = false;
            return tint;
        }

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        void SetBodyColor(Ore ore, Color color, Color? emission = null) {
            skinBlock ??= new MaterialPropertyBlock();
            // Rebuilt from scratch: a pooled brick that was lucky must not keep its glow as a plain one.
            skinBlock.Clear();
            skinBlock.SetColor(BaseColor, color);
            if (emission.HasValue) skinBlock.SetColor(EmissionColor, emission.Value);
            ore.view.body.SetPropertyBlock(skinBlock);
        }

        Ore SpawnOre(Transform plot, float distance) {
            Ore ore = orePool.Count > 0 ? orePool.Pop() : null;
            if (ore == null) {
                var go = Instantiate(map.orePrefab, map.transform);
                ore = new Ore { t = go.transform, view = go.GetComponent<TY_OreView>() };
            }
            ore.distance = distance;
            ore.stage = -1;
            ore.scale = 1f;
            ore.lucky = TY_LuckyTier.None;
            ore.t.gameObject.SetActive(true);
            ore.t.position = plot.TransformPoint(new Vector3(TY_Catalog.BeltStartX + distance, TY_Catalog.BeltTop + brickDropHeight, TY_Catalog.BeltZ));
            return ore;
        }

        /// <summary>Hides a brick and returns it to the pool (a lucky brick stops its light pillar).</summary>
        void RecycleOre(Ore ore) {
            MakePlain(ore);
            ore.t.gameObject.SetActive(false);
            orePool.Push(ore);
        }

        /// <summary>Turns the plot's riding lucky bricks back into plain ones (restyled on the next frame).</summary>
        void PlainLuckyBricks(PlotVisual v) {
            foreach (var ore in v.ores) {
                if (ore.lucky == TY_LuckyTier.None) continue;
                MakePlain(ore);
                ore.stage = -1;
            }
        }

        /// <summary>Takes a brick's lucky tier and effects away.</summary>
        static void MakePlain(Ore ore) {
            ore.beam.Stop(true);
            ore.beam = default;
            ore.lucky = TY_LuckyTier.None;
        }

        void ClearOre(PlotVisual v) {
            foreach (var ore in v.ores) RecycleOre(ore);
            v.ores.Clear();
        }

        /// <summary>
        /// A lucky brick dropped on a plot: the brick just dropped under that dropper turns lucky (or a new one drops
        /// there), so it never overlaps a plain brick. It is paid by the server when it reaches the furnace.
        /// </summary>
        void OnLuckyBrick(TY_LuckyBrickBroadcast message, Channel channel) {
            if (visuals == null || message.plot >= visuals.Length || message.dropper >= TY_Catalog.Count || map.orePrefab == null) return;
            var v = visuals[message.plot];
            if (!v.hasState || v.state.ownerId < 0) return;
            Transform plot = map.plots[message.plot].transform;
            float drop = TY_Catalog.BeltDistance(TY_Catalog.Items[message.dropper].itemPosition);
            Ore ore = null;
            foreach (var candidate in v.ores)
                if (candidate.lucky == TY_LuckyTier.None && Mathf.Abs(candidate.distance - drop) < minBrickSpacing) { ore = candidate; break; }
            if (ore == null) {
                ore = SpawnOre(plot, drop);
                v.ores.Add(ore);
            }
            ore.lucky = message.tier;
            // Restyled on the next frame by the stage check (as a lucky brick), whatever stage it had reached.
            ore.stage = -1;
            ore.luckyValue = message.value;
            ore.sparkleAt = 0f;
            // One light pillar per belt: a second lucky brick riding behind the first gets its sparkle, not another pillar.
            bool beamOnBelt = false;
            foreach (var other in v.ores) beamOnBelt |= other != ore && other.beam.IsPlaying;
            ore.beam = beamOnBelt ? default : feedback.StartLuckyBeam(ore.t, message.tier);
            bool mine = v.state.ownerId == LocalClientId;
            feedback.LuckyBrickDropped(plot.TransformPoint(new Vector3(TY_Catalog.BeltStartX + drop, TY_Catalog.BeltTop, TY_Catalog.BeltZ)), message.tier, mine);
        }

        // ---------------------------------------------------------------- belt texture
        /// <summary>Reads the belt's tiling so its arrows can scroll at the speed the bricks ride.</summary>
        void SetUpBelt() {
            Renderer belt = map.plots.Length > 0 ? map.plots[0].belt : null;
            if (belt == null || belt.sharedMaterial == null || !belt.sharedMaterial.HasProperty(BaseMapST)) return;
            beltBlock = new MaterialPropertyBlock();
            beltTiling = belt.sharedMaterial.GetVector(BaseMapST);
            // The belt is a unit cube stretched along X; its texture repeats beltTiling.x times over that length.
            float length = Mathf.Max(0.01f, belt.transform.localScale.x);
            beltOffsetPerSecond = TY_Catalog.BeltSpeed * beltTiling.x / length * Mathf.Sign(beltScrollDirection);
        }

        void ScrollBelts(float dt) {
            if (beltBlock == null) return;
            beltOffset = Mathf.Repeat(beltOffset + beltOffsetPerSecond * dt, 1f);
            beltBlock.SetVector(BaseMapST, new Vector4(beltTiling.x, beltTiling.y, beltTiling.z + beltOffset, beltTiling.w));
            for (int i = 0; i < visuals.Length; i++) {
                // Idle (unclaimed) belts stand still.
                Renderer belt = map.plots[i].belt;
                if (belt != null && visuals[i].state.ownerId >= 0) belt.SetPropertyBlock(beltBlock);
            }
        }

        // ---------------------------------------------------------------- daily chest
        /// <summary>Keeps the local player's chest ready or counting down to the next UTC day.</summary>
        void RefreshChest() {
            if (!hasWallet || wallet.plot < 0 || wallet.plot >= visuals.Length) return;
            TY_ChestView chest = visuals[wallet.plot].chest;
            if (chest != null && chest.gameObject.activeSelf)
                chest.Show(wallet.chestReady, chestBackAt - Time.unscaledTime, wallet.chestStreak, TY_DailyChest.PrizeText(wallet.chestMinutes, wallet.chestTokens));
        }

        // ---------------------------------------------------------------- pet crate
        /// <summary>The local player's crate sign: price (green when affordable), pets found and the pity countdown.</summary>
        void RefreshCrate() {
            if (!hasWallet || wallet.plot < 0 || wallet.plot >= visuals.Length) return;
            TY_CrateView crate = visuals[wallet.plot].crate;
            if (crate != null && crate.gameObject.activeSelf)
                crate.Show(wallet.cratePrice, wallet.cash >= wallet.cratePrice, TY_Pets.Found(wallet.pets), TY_Pets.Count, wallet.crateUntilPity);
        }

        // ---------------------------------------------------------------- auto-collector popups
        /// <summary>Drops earnings not shown yet and holds the next popup back for a full interval.</summary>
        void ResetAutoEarnings() {
            autoEarned = 0;
            nextAutoPopup = Time.time + autoPopupSeconds;
        }

        void PopAutoEarnings() {
            if (autoEarned <= 0 || Time.time < nextAutoPopup || !hasWallet || wallet.plot < 0 || wallet.plot >= visuals.Length) return;
            nextAutoPopup = Time.time + autoPopupSeconds;
            feedback.Earned(map.World(wallet.plot, TY_Catalog.CollectPosition), autoEarned);
            autoEarned = 0;
        }
    }
}
