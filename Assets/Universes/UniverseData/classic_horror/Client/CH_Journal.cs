using RyanAssets.GameFeel;
using RyanAssets.Input;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// The field journal. Each record is a page with its heading set apart from the text; new
    /// records announce themselves with a page-turn sound, a "New" badge and a punch on the
    /// F hint, and the journal opens on the first unread page (<see cref="CH_JournalPages"/>). The world keeps moving while it is open.
    /// </summary>
    public sealed class CH_Journal : MonoBehaviour {
        public GameObject panel;
        public TMP_Text body, pageLabel;
        public Button close, next, previous;
        [Tooltip("The F Journal hint on the objective card; punched when a new entry arrives.")]
        public RectTransform hint;
        [Tooltip("\"New entry\" badge shown until the journal is opened.")]
        public HudPopup newEntryBadge;
        [SerializeField] Color headingColor = new(0.86f, 0.62f, 0.32f);
        [SerializeField, Range(0.3f, 1f)] float headingScale = 0.72f;
        [Header("Story books")]
        [Tooltip("Crane's sermon pages are set in his book's old serif; anything else keeps the body's own font.")]
        [SerializeField] TMP_FontAsset sermonFont;
        [Tooltip("Lily's drawings are captioned in a child's hand.")]
        [SerializeField] TMP_FontAsset drawingFont;

        [Header("Sounds")]
        public AudioClip openSound;
        public AudioClip closeSound;
        public AudioClip[] pageSounds = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] float soundVolume = 0.7f;
        [SerializeField, Min(0f)] float hintPunch = 0.35f;
        [Tooltip("How visible a page button is on the first or last page.")]
        [SerializeField, Range(0f, 1f)] float disabledButtonAlpha = 0.2f;

        readonly CH_JournalPages pages = new();
        InputAction closeInput;
        string headingHex;
        TMP_FontAsset bodyFont;
        /// <summary>The heading colour as hex, read on first use (so pages render even before Awake, as in an editor preview).</summary>
        string HeadingHex => headingHex ??= ColorUtility.ToHtmlStringRGB(headingColor);

        public bool IsOpen { get; private set; }

        void Awake() {
            closeInput = new InputAction("Close journal", InputActionType.Button, "<Keyboard>/f");
            closeInput.AddBinding("<Keyboard>/escape");
            closeInput.AddBinding("<Gamepad>/buttonEast");
            closeInput.performed += OnCloseInput;
            close.onClick.AddListener(Close);
            next.onClick.AddListener(NextPage);
            previous.onClick.AddListener(PreviousPage);
            panel.SetActive(false);
            if (newEntryBadge != null) newEntryBadge.HideImmediate();
        }

        void OnDestroy() {
            closeInput?.Dispose();
        }

        /// <summary>
        /// Replaces the journal's pages. New pages announce themselves; <paramref name="announce"/> false adds them
        /// silently and counts them read (the Choir Book arriving from the save is no news).
        /// </summary>
        public void SetEntries(string[] journal, bool announce = true) {
            if (pages.Set(journal, announce)) Announce();
            if (IsOpen) pages.MarkAllRead();
            Refresh();
        }

        /// <summary>A new night: closed, back on the first page, and no badge left over from last night.</summary>
        public void NewNight() {
            Close();
            pages.NewNight();
            if (newEntryBadge != null) newEntryBadge.HideImmediate();
        }

        void Announce() {
            PlayPageSound();
            if (hint != null) Punch.Scale(hint, hintPunch);
            if (!IsOpen && newEntryBadge != null) newEntryBadge.Show();
        }

        public void Open() {
            if (IsOpen || pages.Count == 0) return;
            IsOpen = true;
            pages.Open(); // the first unread page, so a new record is what the investigator sees
            panel.SetActive(true);
            if (newEntryBadge != null) newEntryBadge.Hide();
            InputService.SetInputScreenActive(InputScreen.GameMenu, true);
            closeInput.Enable();
            PlaySound(openSound);
            Refresh();
        }

        public void Close() {
            if (!IsOpen) return;
            IsOpen = false;
            panel.SetActive(false);
            closeInput.Disable();
            InputService.SetInputScreenActive(InputScreen.GameMenu, false);
            PlaySound(closeSound);
        }

        void OnCloseInput(InputAction.CallbackContext _) => Close();
        void NextPage() { pages.Turn(1); PlayPageSound(); Refresh(); }
        void PreviousPage() { pages.Turn(-1); PlayPageSound(); Refresh(); }

        void Refresh() {
            if (pages.Count == 0) return;
            int page = pages.Current;
            string entry = pages.Pages[page];
            bodyFont ??= body.font;
            CH_StoryBook book = CH_StoryBooks.OfEntry(entry);
            TMP_FontAsset hand = book == CH_StoryBooks.Sermon ? sermonFont : book == CH_StoryBooks.Lily ? drawingFont : null;
            body.font = hand != null ? hand : bodyFont;
            body.text = Format(entry);
            pageLabel.text = $"{page + 1} / {pages.Count}";
            SetTurnable(previous, page > 0);
            SetTurnable(next, page + 1 < pages.Count);
        }

        /// <summary>
        /// A page button that leads nowhere fades out of the way. Faded through a group, not the button's colour tint,
        /// so the whole button (face and arrow) fades the same and it shows whatever state the tint is in.
        /// </summary>
        void SetTurnable(Button button, bool turnable) {
            button.interactable = turnable;
            var group = button.GetComponent<CanvasGroup>(); // authored on both page buttons (CH_Authoring.BuildJournal)
            group.alpha = turnable ? 1f : disabledButtonAlpha;
        }

        /// <summary>"Heading / text" becomes a small amber heading above the text.</summary>
        string Format(string entry) {
            CH_StoryText.Split(entry, out string heading, out string text);
            if (string.IsNullOrEmpty(heading)) return text;
            return $"<size={headingScale * 100f:0}%><color=#{HeadingHex}><b>{heading.ToUpperInvariant()}</b></color></size>\n\n{text}";
        }

        void PlayPageSound() {
            if (pageSounds.Length > 0) PlaySound(pageSounds[Random.Range(0, pageSounds.Length)]);
        }

        void PlaySound(AudioClip clip) {
            if (clip != null) GameSfx.PlayClip(clip, soundVolume);
        }
    }
}
