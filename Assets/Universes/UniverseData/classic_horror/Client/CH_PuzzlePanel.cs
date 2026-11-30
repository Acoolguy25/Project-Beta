using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// The screen for the three minigames: a gauge with a needle and a brass mark (the engine), four lit keys played back
    /// and sung (a hymn), a dial that warms as it nears its angle (the bell's locks). The server owns the rules
    /// (<see cref="CH_PuzzleRun"/>) and sends what to draw; this only draws it and sends the investigator's presses.
    /// Everything stays under the HUD canvas so the world is still visible around it: you can look up and see him coming.
    /// </summary>
    public sealed class CH_PuzzlePanel : MonoBehaviour {
        [Header("Layout (built by Rebuild Investigation HUD)")]
        public CanvasGroup group;
        public TMP_Text title, status, readout;
        [Tooltip("The controls row for each minigame (indexed by CH_PuzzleKind): key caps and a word.")]
        public GameObject[] controlRows = new GameObject[3];
        [Tooltip("Gauge: the needle and brass mark of the engine, the dial marker of the locks.")]
        public GameObject gaugeRoot;
        public RectTransform gauge, zone, needle;
        [Tooltip("The lock's dial: a round face (turns a full circle without a jump) and the needle that turns on it.")]
        public GameObject dialRoot;
        public RectTransform dialNeedle;
        public Image dialNeedleImage;
        public Image needleImage, zoneImage;
        [Tooltip("The lock's heat bar.")]
        public GameObject heatRoot;
        public RectTransform heatFill;
        public Image heatImage;
        [Tooltip("The hymn's four keys.")]
        public GameObject tilesRoot;
        public Image[] tiles = new Image[4];
        public TMP_Text[] tileKeys = new TMP_Text[4];
        [Tooltip("One pip per step; the unused ones are hidden.")]
        public Image[] pips = new Image[5];
        [Tooltip("The card's width for each game (CH_PuzzleKind order): the lock's dial needs less room than a gauge or four keys.")]
        public float[] cardWidths = { 700f, 700f, 480f };

        [Header("Look")]
        [SerializeField] Color pipDone = new(0.94f, 0.68f, 0.32f);
        [SerializeField] Color pipTodo = new(0.25f, 0.22f, 0.2f, 0.9f);
        [SerializeField] Color good = new(0.45f, 0.7f, 0.52f);
        [Tooltip("The engine's mark on the gauge: brass, brightening while the needle is inside it.")]
        [SerializeField] Color zoneColour = new(0.78f, 0.55f, 0.28f, 0.03f);
        [SerializeField, Range(0f, 1f)] float zoneLitBlend = 0.45f;
        [Tooltip("How many times more opaque the band's wash is while the needle is in it.")]
        [SerializeField, Range(1f, 10f)] float zoneLitAlpha = 4f;
        [Tooltip("The mark is a band through the gauge: this share of the gauge's height is left clear above and below it.")]
        [SerializeField, Range(0f, 0.45f)] float zoneInset = 0.22f;
        [SerializeField] Color bad = new(0.9f, 0.25f, 0.2f);
        [Tooltip("A hymn note-head at rest on the stave; it takes the lit colour while it sounds.")]
        [SerializeField] Color idle = new(0.42f, 0.39f, 0.35f);
        [SerializeField] Color lit = new(0.98f, 0.8f, 0.45f);
        [Tooltip("How much larger a hymn note-head is while it sounds.")]
        [SerializeField, Range(1f, 2f)] float noteLitScale = 1.3f;
        [Tooltip("The lock's heat, cold to hot: dull brass warming to the HUD's amber (one accent, not a second hue).")]
        [SerializeField] Color coldDial = new(0.4f, 0.35f, 0.3f);
        [SerializeField] Color hotDial = new(0.98f, 0.72f, 0.36f);

        [Header("Feel")]
        [Tooltip("Seconds a hymn note is lit and rings while the hymn is played to you.")]
        [SerializeField, Min(0.2f)] float noteSeconds = 0.72f;
        [SerializeField, Min(0f)] float replayAfterMistake = 1.3f;
        [Tooltip("The dial turns this fast while A or D is held (degrees per second).")]
        [SerializeField, Min(10f)] float dialSpeed = 70f;
        [Tooltip("The dial is probed at most this often (seconds).")]
        [SerializeField, Min(0.03f)] float probeInterval = 0.1f;
        [SerializeField, Min(0f)] float resultSeconds = 1.4f;
        [Tooltip("Seconds the card flashes for a step done, a mistake, and being chased off (which also closes it after interruptedSeconds).")]
        [SerializeField, Min(0f)] float progressFlashSeconds = 0.25f, mistakeFlashSeconds = 0.5f, interruptedFlashSeconds = 0.6f, interruptedSeconds = 0.9f;
        [Tooltip("How strongly a flash colours the hymn's keys.")]
        [SerializeField, Range(0f, 1f)] float tileFlashBlend = 0.5f;
        [Tooltip("Seconds before the hymn is first played, and a played note's light as a share of its length.")]
        [SerializeField, Min(0f)] float firstPlaybackDelay = 0.8f;
        [SerializeField, Range(0.1f, 1f)] float noteLitShare = 0.8f;
        [Tooltip("Seconds a key stays lit when you sing it.")]
        [SerializeField, Min(0.05f)] float pressLightSeconds = 0.3f;
        [Tooltip("Pixels between the centres of the step pips (the row is centred on the card for however many steps there are).")]
        [SerializeField, Min(1f)] float pipSpacing = 40f;
        [SerializeField, Range(0f, 1f)] float volume = 0.8f;
        [Tooltip("Seconds the dial must have been still before the readout may say Catching: the heat arrives a round trip after the turn that earned it.")]
        [SerializeField, Min(0f)] float settleSeconds = 0.3f;
        [Tooltip("Warmth at which the lock reads Near and Faint (Catching is exactly where the ring would open: CH_PuzzleRun.HotWarmth).")]
        [SerializeField, Range(0f, 1f)] float warmAt = 0.7f, coolAt = 0.35f;
        [Tooltip("Seconds the panel waits for the server to open a station before it asks again.")]
        [SerializeField, Min(0.5f)] float pendingSeconds = 1.5f;
        [Tooltip("Seconds a refusal (\"Move closer.\") stays on the prompt.")]
        [SerializeField, Min(0.5f)] float refusalSeconds = 2.5f;
        [Tooltip("How loud the lock's hum gets at full heat, and how far its pitch rises (a share, then a pitch).")]
        [SerializeField, Range(0f, 1f)] float humLoudness = 0.7f;
        [SerializeField] Vector2 humPitch = new(0.75f, 1.65f);

        Func<CH_PuzzleAction, int, float, bool> send;
        AudioSource sound, humSource;
        CH_PuzzleBroadcast current;
        int stationId = -1, pendingStation = -1;
        float pendingUntil, syncedAt, resultUntil;
        string result;
        // Hymn playback.
        int[] playing = Array.Empty<int>();
        int playPos = -1;
        float playNextAt, replayAt = -1f, litUntil;
        int litTile = -1;
        // Lock.
        float dialAngle, nextProbe, lastProbedAngle = -1000f, warmth, externalTurn, lastTurnAt;
        float flashUntil;
        Color flashColour;
        readonly InputAction[] keys = new InputAction[4];
        internal InputAction turnLeft, turnRight;

        public bool IsOpen { get; private set; }

        /// <summary>The station being worked or asked for (-1 when none).</summary>
        public int StationId => IsOpen ? stationId : pendingStation;

        /// <summary>The client gives the panel a way to send: (action, station, value) returns false if it could not be sent.</summary>
        public void Bind(Func<CH_PuzzleAction, int, float, bool> sender) {
            send = sender;
            Initialise();
        }

        void Awake() => Initialise();

        /// <summary>
        /// Creates the panel's sound sources and key bindings. The card starts hidden (its object inactive), so Awake may not
        /// have run by the time the controller first binds or closes it: both paths come here, and the second is a no-op.
        /// </summary>
        internal void Initialise() {
            if (sound != null) return;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            humSource = gameObject.AddComponent<AudioSource>();
            humSource.playOnAwake = false;
            humSource.loop = true;
            humSource.spatialBlend = 0f;
            for (int i = 0; i < keys.Length; i++) {
                keys[i] = new InputAction($"Choir note {i + 1}", InputActionType.Button, $"<Keyboard>/{CH_Story.HymnKeys[i].ToLowerInvariant()}");
                keys[i].Enable();
            }
            turnLeft = new InputAction("Dial left", InputActionType.Value, "<Keyboard>/a");
            turnLeft.AddBinding("<Keyboard>/leftArrow");
            turnRight = new InputAction("Dial right", InputActionType.Value, "<Keyboard>/d");
            turnRight.AddBinding("<Keyboard>/rightArrow");
            turnLeft.Enable();
            turnRight.Enable();
            SetVisible(false);
        }

        void OnDestroy() {
            foreach (InputAction key in keys) key?.Dispose();
            turnLeft?.Dispose();
            turnRight?.Dispose();
        }

        // ---- From the controller ---------------------------------------------------------------------------------------------

        /// <summary>E at a station asks to open it; E in the panel is the minigame's action (cord, lock).</summary>
        public void Request(int station) {
            if (send == null || IsOpen) return;
            pendingStation = station;
            pendingUntil = Time.unscaledTime + pendingSeconds;
            send(CH_PuzzleAction.Open, station, 0f);
        }

        /// <summary>E while a station is open.</summary>
        public void Action() {
            if (!IsOpen) return;
            if (current.kind == CH_PuzzleKind.Engine) {
                Play(CH_Tones.Cord(), 1f);
                send(CH_PuzzleAction.Strike, stationId, 0f);
            } else if (current.kind == CH_PuzzleKind.BellLock) {
                // Set where the readout was judged: the last probed angle, which can trail the dial by a fraction of a degree.
                send(CH_PuzzleAction.Set, stationId, lastProbedAngle > -999f ? lastProbedAngle : dialAngle);
            }
        }

        /// <summary>R or walking off: step back from the station.</summary>
        public void Step() {
            if (!IsOpen) return;
            send(CH_PuzzleAction.Close, stationId, 0f);
        }

        /// <summary>The night changed under the panel (a new night, a cutscene): close it without a word.</summary>
        public void ForceClose() {
            IsOpen = false;
            externalTurn = 0f;
            pendingStation = -1;
            humSource.Stop();
            SetVisible(false);
        }

        public void OnBroadcast(CH_PuzzleBroadcast message) {
            current = message;
            switch (message.evt) {
                case CH_PuzzleEvent.Opened:
                    IsOpen = true;
                    stationId = message.stationId;
                    pendingStation = -1;
                    Layout(message);
                    SetVisible(true);
                    Sync(message);
                    break;
                case CH_PuzzleEvent.Progress:
                    Sync(message);
                    Flash(good, progressFlashSeconds);
                    SetPips(message.progress, message.total);
                    if (message.kind == CH_PuzzleKind.Engine) { Play(CH_Tones.Click(), 0.8f); status.text = "Again"; }
                    else if (message.kind == CH_PuzzleKind.BellLock) { Play(CH_Tones.Chain(), 0.7f); status.text = "Open"; dialAngle = UnityEngine.Random.Range(0f, 360f); lastProbedAngle = -1000f; }
                    else status.text = "";
                    break;
                case CH_PuzzleEvent.Mistake:
                    Sync(message);
                    Flash(bad, mistakeFlashSeconds);
                    SetPips(message.progress, message.total);
                    bool heard = message.message != CH_Story.MistakeUnheard;
                    string tail = heard ? " He heard that." : "";
                    status.text = message.kind switch {
                        CH_PuzzleKind.Engine => "Flooded." + tail,
                        CH_PuzzleKind.Hymn => "Wrong note." + tail,
                        _ => "Clank." + tail
                    };
                    if (message.kind == CH_PuzzleKind.Hymn) replayAt = Time.unscaledTime + replayAfterMistake;
                    else Play(CH_Tones.Chain(), 1f);
                    break;
                case CH_PuzzleEvent.Warmth:
                    warmth = message.warmth;
                    break;
                case CH_PuzzleEvent.Solved:
                    SetPips(message.total, message.total);
                    Flash(good, resultSeconds);
                    status.text = message.kind switch { CH_PuzzleKind.Engine => "Running", CH_PuzzleKind.Hymn => "Free", _ => "Loose" };
                    if (message.kind == CH_PuzzleKind.Engine) Play(CH_Tones.Ignition(), 1f);
                    else Play(CH_Tones.Chain(), 1f);
                    End(resultSeconds);
                    break;
                case CH_PuzzleEvent.Interrupted:
                    Flash(bad, interruptedFlashSeconds);
                    status.text = string.IsNullOrEmpty(message.message) ? "Run!" : message.message;
                    End(interruptedSeconds);
                    break;
                default:
                    if (pendingStation >= 0) pendingStation = -1;
                    if (!IsOpen) { feedback = message.message; feedbackUntil = Time.unscaledTime + refusalSeconds; }
                    End(0f);
                    break;
            }
        }

        /// <summary>A refusal from the server (not now, move closer), for the controller's prompt.</summary>
        public string Feedback => Time.unscaledTime < feedbackUntil ? feedback : null;
        string feedback;
        float feedbackUntil;

        // ---- Showing ------------------------------------------------------------------------------------------------------

        void Layout(CH_PuzzleBroadcast message) {
            title.text = CH_Story.StationTitle(message.kind, StationSingerOf(message));
            int kind = (int)message.kind;
            if (kind < cardWidths.Length && transform is RectTransform card) card.sizeDelta = new Vector2(cardWidths[kind], card.sizeDelta.y);
            for (int i = 0; i < controlRows.Length; i++) if (controlRows[i] != null) controlRows[i].SetActive(i == (int)message.kind);
            // The card's column hugs what this game shows: no controls row for the hymn (its tiles carry their keys), and the
            // readout only for the locks (the engine's needle on the mark says "now" by itself).
            if (controlRows.Length > 0 && controlRows[0] != null) controlRows[0].transform.parent.gameObject.SetActive(CH_Story.StationControls(message.kind).Length > 0);
            readout.gameObject.SetActive(message.kind == CH_PuzzleKind.BellLock);
            gaugeRoot.SetActive(message.kind == CH_PuzzleKind.Engine);
            dialRoot.SetActive(message.kind == CH_PuzzleKind.BellLock);
            tilesRoot.SetActive(message.kind == CH_PuzzleKind.Hymn);
            heatRoot.SetActive(message.kind == CH_PuzzleKind.BellLock);
            readout.text = "";
            for (int i = 0; i < tileKeys.Length; i++) tileKeys[i].text = CH_Story.HymnKeys[i];
            status.text = message.kind switch { CH_PuzzleKind.Engine => "", CH_PuzzleKind.Hymn => "Listen", _ => "" };
            SetPips(message.progress, message.total);
            warmth = 0f;
            dialAngle = UnityEngine.Random.Range(0f, 360f);
            lastProbedAngle = -1000f;
            litTile = -1;
            if (message.kind == CH_PuzzleKind.Hymn) StartPlayback(message.sequence, firstPlaybackDelay);
            if (message.kind == CH_PuzzleKind.BellLock) { humSource.clip = CH_Tones.Hum(); humSource.volume = 0f; humSource.Play(); }
            else humSource.Stop();
        }

        /// <summary>The singer a hymn belongs to is carried by the station list the controller keeps; the title falls back to the bare kind.</summary>
        public Func<int, int> SingerOfStation { get; set; }

        int StationSingerOf(CH_PuzzleBroadcast message) => SingerOfStation != null ? SingerOfStation(message.stationId) : -1;

        void Sync(CH_PuzzleBroadcast message) {
            syncedAt = Time.unscaledTime;
            if (message.kind == CH_PuzzleKind.Engine && message.total > 0) {
                SetZone(message.zoneCenter, message.zoneWidth);
            }
        }

        void SetZone(float center, float width) {
            zone.anchorMin = new Vector2(center - width * 0.5f, zoneInset);
            zone.anchorMax = new Vector2(center + width * 0.5f, 1f - zoneInset);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
        }

        /// <summary>One pip per step, the row centred on the card however many steps this game has.</summary>
        void SetPips(int done, int total) {
            int shown = Mathf.Min(total, pips.Length);
            for (int i = 0; i < pips.Length; i++) {
                pips[i].gameObject.SetActive(i < shown);
                pips[i].color = i < done ? pipDone : pipTodo;
                pips[i].rectTransform.anchoredPosition = new Vector2((i - (shown - 1) * 0.5f) * pipSpacing, 0f);
            }
        }

        /// <summary>The card is shown by fading it, never by deactivating it, so its timeouts keep running while it is hidden.</summary>
        void SetVisible(bool visible) {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = false;
            gameObject.SetActive(true);
        }

        void End(float after) {
            IsOpen = false;
            externalTurn = 0f;
            pendingStation = -1;
            humSource.Stop();
            resultUntil = Time.unscaledTime + after;
            if (after <= 0f) SetVisible(false);
        }

        void Flash(Color colour, float seconds) {
            flashColour = colour;
            flashUntil = Time.unscaledTime + seconds;
        }

        void Play(AudioClip clip, float gain) {
            if (clip != null) sound.PlayOneShot(clip, gain * volume);
        }

        // ---- Frame ----------------------------------------------------------------------------------------------------------

        /// <summary>One frame of the open game: the key tests drive it directly.</summary>
        internal void Update() {
            if (pendingStation >= 0 && Time.unscaledTime > pendingUntil) pendingStation = -1;
            if (!IsOpen) {
                if (group.alpha > 0f && Time.unscaledTime >= resultUntil) SetVisible(false);
                return;
            }
            switch (current.kind) {
                case CH_PuzzleKind.Engine: UpdateEngine(); break;
                case CH_PuzzleKind.Hymn: UpdateHymn(); break;
                default: UpdateLock(); break;
            }
        }

        /// <summary>The status line takes room on the card only while it says something.</summary>
        internal void LateUpdate() {
            bool show = !string.IsNullOrEmpty(status.text);
            if (status.gameObject.activeSelf != show) status.gameObject.SetActive(show);
        }

        void UpdateEngine() {
            float position = CH_PuzzleRun.NeedleAt(Time.unscaledTime - syncedAt, current.sweepSpeed);
            // Only across: the needle keeps the band's height (zoneInset from the top and the foot of the well).
            needle.anchorMin = new Vector2(position, zoneInset);
            needle.anchorMax = new Vector2(position, 1f - zoneInset);
            // Pivoted at its own position along the well, so at either end it stops flush with the edge instead of hanging out.
            needle.pivot = new Vector2(position, 0.5f);
            needle.anchoredPosition = Vector2.zero;
            needleImage.color = Time.unscaledTime < flashUntil ? flashColour : lit;
            float zoneLow = current.zoneCenter - current.zoneWidth * 0.5f, zoneHigh = current.zoneCenter + current.zoneWidth * 0.5f;
            bool inside = position >= zoneLow && position <= zoneHigh;
            // In the band it brightens, but stays a wash: the colour moves towards white and the alpha only a little.
            if (inside) {
                Color brighter = Color.Lerp(zoneColour, Color.white, zoneLitBlend);
                brighter.a = Mathf.Min(1f, zoneColour.a * zoneLitAlpha);
                zoneImage.color = brighter;
            } else zoneImage.color = zoneColour;
        }

        void UpdateHymn() {
            // The hymn is played to you first (and again after a mistake); keys do nothing until it has finished.
            if (replayAt > 0f && Time.unscaledTime >= replayAt) { replayAt = -1f; StartPlayback(current.sequence, 0f); }
            bool listening = playPos >= 0;
            if (listening && Time.unscaledTime >= playNextAt) {
                if (playPos >= playing.Length) {
                    playPos = -1;
                    litTile = -1;
                    status.text = "Your turn";
                } else {
                    LightTile(playing[playPos], noteSeconds * noteLitShare);
                    playPos++;
                    playNextAt = Time.unscaledTime + noteSeconds;
                }
            }
            if (litTile >= 0 && Time.unscaledTime >= litUntil) litTile = -1;
            Color unlit = Time.unscaledTime < flashUntil ? Color.Lerp(idle, flashColour, tileFlashBlend) : idle;
            for (int i = 0; i < tiles.Length; i++) {
                bool sounding = i == litTile;
                tiles[i].color = sounding ? lit : unlit;
                // The sounding note swells as well as lighting, so the cue reads by shape and not only by colour.
                tiles[i].rectTransform.localScale = Vector3.one * (sounding ? noteLitScale : 1f);
            }
            if (listening || replayAt > 0f) return;
            for (int i = 0; i < keys.Length; i++) {
                if (keys[i].WasPressedThisFrame()) Sing(i);
            }
        }

        /// <summary>
        /// What the lock's readout says, in a padlock's own terms: the tumbler is Silent, Faint, Near, and Catching where
        /// setting it opens the ring (<see cref="ReadsHot"/>).
        /// </summary>
        internal static string LockReadout(bool catching, float warmth, float warmAt, float coolAt) =>
            catching ? "Catching" : warmth > warmAt ? "Near" : warmth > coolAt ? "Faint" : "Silent";

        /// <summary>The lock readout says Catching: the answer to the last probe is the ring's open range and the dial has been still long enough for that answer to be about where it stopped.</summary>
        public bool ReadsHot => IsOpen && warmth >= CH_PuzzleRun.HotWarmth && Time.unscaledTime - lastTurnAt >= settleSeconds;

        /// <summary>The hymn is being played to the player (or about to be again after a mistake): notes are ignored until it ends.</summary>
        public bool Listening => playPos >= 0 || replayAt > 0f;

        /// <summary>Sings one note of the hymn (what a press of its key does). Bots and tests use it where no keyboard can reach the window.</summary>
        public void Sing(int tile) {
            if (!IsOpen || Listening || tile < 0 || tile >= tiles.Length) return;
            LightTile(tile, pressLightSeconds);
            send(CH_PuzzleAction.Press, stationId, tile);
        }

        /// <summary>Holds the dial's turn input: -1 left (A), 1 right (D), 0 let go. It adds to the keys, and is let go when the station closes.</summary>
        public void TurnDial(float direction) => externalTurn = Mathf.Clamp(direction, -1f, 1f);

        void StartPlayback(int[] sequence, float delay) {
            playing = sequence ?? Array.Empty<int>();
            playPos = playing.Length > 0 ? 0 : -1;
            playNextAt = Time.unscaledTime + delay;
            litTile = -1;
            if (playPos >= 0) status.text = "Listen";
        }

        void LightTile(int note, float seconds) {
            litTile = Mathf.Clamp(note, 0, tiles.Length - 1);
            litUntil = Time.unscaledTime + seconds;
            Play(CH_Tones.Note(litTile), 1f);
        }

        void UpdateLock() {
            float turn = Mathf.Clamp(turnRight.ReadValue<float>() - turnLeft.ReadValue<float>() + externalTurn, -1f, 1f) * dialSpeed * Time.unscaledDeltaTime;
            dialAngle = Mathf.Repeat(dialAngle + turn, 360f);
            if (turn != 0f) lastTurnAt = Time.unscaledTime;
            if (Time.unscaledTime >= nextProbe && Mathf.Abs(Mathf.DeltaAngle(dialAngle, lastProbedAngle)) > 0.4f) {
                nextProbe = Time.unscaledTime + probeInterval;
                lastProbedAngle = dialAngle;
                send(CH_PuzzleAction.Probe, stationId, dialAngle);
            }
            dialNeedle.localRotation = Quaternion.Euler(0f, 0f, -dialAngle); // clockwise, and 359 to 0 is a small step
            heatFill.anchorMax = new Vector2(Mathf.Clamp01(warmth), 1f);
            heatFill.offsetMax = Vector2.zero;
            Color heat = Color.Lerp(coldDial, hotDial, warmth);
            heatImage.color = heat;
            dialNeedleImage.color = Time.unscaledTime < flashUntil ? flashColour : heat;
            readout.text = LockReadout(ReadsHot, warmth, warmAt, coolAt);
            humSource.volume = warmth * warmth * humLoudness * volume;
            humSource.pitch = Mathf.Lerp(humPitch.x, humPitch.y, warmth);
        }
    }
}
