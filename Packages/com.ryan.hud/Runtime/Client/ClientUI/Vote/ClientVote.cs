using System;
using FishNet;
using FishNet.Object.Synchronizing;
using RyanAssets.Client.ClientCore;
using RyanAssets.DataService;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shared.Global;
using RyanAssets.Shared.Requests;
using RyanAssets.TweenService;
using RyanAssets.UI.ListGrid;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RyanAssets.Client.ClientUI.Vote {
    public class ClientVote : ListGridUI<ClientVoteOption> {
        /// <summary>
        /// Lets a game draw its own panel for a dynamic vote: return true for a vote the game presents
        /// itself and this shared panel stays hidden while it runs. Votes still go through
        /// <see cref="VoteRequest"/>, so the server side does not change.
        /// </summary>
        public static Predicate<SharedDynamicVote> CustomDynamicVote;

        static readonly System.Collections.Generic.Dictionary<string, Sprite[]> imageSets = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() {
            CustomDynamicVote = null;
            imageSets.Clear();
        }

        /// <summary>
        /// Gives the options of dynamic votes that name <paramref name="set"/> (<see cref="SharedDynamicVote.imageSet"/>)
        /// a picture each, by option index. A missing or null picture leaves that option without one.
        /// </summary>
        public static void RegisterImages(string set, Sprite[] images) => imageSets[set] = images;

        public static void UnregisterImages(string set) => imageSets.Remove(set);

        static Sprite DynamicOptionImage(SharedDynamicVote vote, int option) =>
            !string.IsNullOrEmpty(vote.imageSet) && imageSets.TryGetValue(vote.imageSet, out Sprite[] images) &&
            images != null && option < images.Length ? images[option] : null;

        CanvasGroup canvasGroup;
        [SerializeField]
        TextMeshProUGUI titleText, descriptionText, timerText;
        [SerializeField]
        Button noVoteButton;
        [SerializeField]
        TextMeshProUGUI noVoteCountText;
        [SerializeField]
        Button skipVoteButton;
        [SerializeField]
        TextMeshProUGUI skipVoteCountText;

        [Header("Layout")]
        [SerializeField, Min(0f), Tooltip("Space between option cards, and between the No Vote and Skip Vote buttons.")]
        float gap = 12f;
        [SerializeField, Min(1), Tooltip("Cards per row before the options wrap onto another row.")]
        int maxColumns = 3;
        [SerializeField, Min(0f), Tooltip("Space between the cards and the sides of the window.")]
        float sideMargin = 20f;
        [SerializeField, Min(0f), Tooltip("The window never gets narrower than this, so the title and timer always fit.")]
        float minWindowWidth = 480f;

        readonly System.Collections.Generic.Dictionary<int, TextMeshProUGUI> optionCountTexts = new();
        readonly System.Collections.Generic.Dictionary<Image, Color> buttonColors = new();
        Image selectedVoteButtonImage;
        Image selectedSkipButtonImage;
        SharedGlobalEvents subscribedEvents;
        bool initialized;
        bool displayedVote;
        bool localCanVote = true;
        SharedVoteHeader displayedHeader;

        protected override void Start() {
            base.Start();
            canvasGroup = GetComponent<CanvasGroup>();

            OnCreatePrefab += BindOption;
            if (noVoteButton != null)
                noVoteButton.onClick.AddListener(() => SubmitVote(-1));
            if (skipVoteButton != null)
                skipVoteButton.onClick.AddListener(SubmitSkipVote);
            ClientConnector.OnDisconnected += Clear;
            SharedGlobalEvents.OnInstanceReady += OnSharedEventsReady;
            PlayerData.OnPlayerAdded += OnPlayerChanged;
            PlayerData.OnPlayerRemoved += OnPlayerChanged;
            initialized = true;
            Subscribe();
            Refresh();
        }

        void OnEnable() {
            if (!initialized)
                return;
            Subscribe();
            Refresh();
        }

        protected override void OnDestroy() {
            Unsubscribe();
            ClientConnector.OnDisconnected -= Clear;
            SharedGlobalEvents.OnInstanceReady -= OnSharedEventsReady;
            PlayerData.OnPlayerAdded -= OnPlayerChanged;
            PlayerData.OnPlayerRemoved -= OnPlayerChanged;
            base.OnDestroy();
        }

        void OnSharedEventsReady() {
            Subscribe();
            Refresh();
        }

        void Update() {
            if (!initialized)
                return;

            bool sourceChanged = Subscribe();
            bool voting = SharedGlobalEvents.isVoting;
            SharedVoteHeader header = voting ? SharedGlobalEvents.Instance.SharedVoteHeader.Value : default;
            if (sourceChanged || voting != displayedVote || (voting && (header.voteId != displayedHeader.voteId || header.endTime != displayedHeader.endTime)))
                Refresh();

            if (timerText != null && displayedVote)
                timerText.text = $"{Mathf.CeilToInt(Mathf.Max(1f, displayedHeader.endTime - RyanAssets.Core.NetworkHelper.ServerTime))}s";
        }

        bool Subscribe() {
            SharedGlobalEvents events = SharedGlobalEvents.Instance;
            if (ReferenceEquals(subscribedEvents, events))
                return false;

            Unsubscribe();
            if (events == null)
                return true;

            events.SharedVoteHeader.OnChange += OnVoteHeaderChanged;
            events.VoteTotals.OnChange += OnVoteTotalsChanged;
            events.SkipVoteCount.OnChange += OnSkipVoteCountChanged;
            events.DynamicVote.OnChange += OnDynamicVoteChanged;
            subscribedEvents = events;
            return true;
        }

        void Unsubscribe() {
            SharedGlobalEvents events = subscribedEvents;
            subscribedEvents = null;
            if (events == null)
                return;

            events.SharedVoteHeader.OnChange -= OnVoteHeaderChanged;
            events.VoteTotals.OnChange -= OnVoteTotalsChanged;
            events.SkipVoteCount.OnChange -= OnSkipVoteCountChanged;
            events.DynamicVote.OnChange -= OnDynamicVoteChanged;
        }

        void OnVoteHeaderChanged(SharedVoteHeader previous, SharedVoteHeader next, bool asServer) => Refresh();

        void OnVoteTotalsChanged(SyncListOperation operation, int index, int oldValue, int newValue, bool asServer) {
            if (operation == SyncListOperation.Complete)
                UpdateVoteCounts();
        }

        void OnSkipVoteCountChanged(int previous, int next, bool asServer) => UpdateVoteCounts();

        void OnDynamicVoteChanged(SharedDynamicVote previous, SharedDynamicVote next, bool asServer) {
            // Also refreshes a hidden panel: the new vote may be one no game draws itself.
            if (SharedGlobalEvents.isVoting)
                Refresh();
        }

        /// <summary>True while the running vote is a dynamic one that a game presents itself.</summary>
        static bool PresentedByGame() {
            Predicate<SharedDynamicVote> custom = CustomDynamicVote;
            SharedGlobalEvents events = SharedGlobalEvents.Instance;
            return custom != null && events != null && events.SharedVoteHeader.Value.voteId == VoteEnum.Dynamic &&
                custom(events.DynamicVote.Value);
        }

        /// <summary>Presentation data for the running vote: declared in the prefab, or sent by the server for dynamic votes.</summary>
        static ClientVoteInfo GetDisplayedVoteInfo(SharedVoteHeader header, out bool canVote) {
            canVote = true;
            if (header.voteId != VoteEnum.Dynamic)
                return VoteDeclarations.GetVoteInfo(header.voteId);

            SharedDynamicVote dynamicVote = SharedGlobalEvents.Instance.DynamicVote.Value;
            int localId = InstanceFinder.ClientManager != null && InstanceFinder.ClientManager.Connection != null
                ? InstanceFinder.ClientManager.Connection.ClientId : -1;
            canVote = dynamicVote.CanVote(localId);
            int count = dynamicVote.OptionCount;
            ClientVoteOption[] options = new ClientVoteOption[count];
            for (int i = 0; i < count; i++) {
                options[i] = new ClientVoteOption {
                    optionId = i,
                    title = dynamicVote.options[i],
                    description = dynamicVote.optionDescriptions != null && i < dynamicVote.optionDescriptions.Length
                        ? dynamicVote.optionDescriptions[i] : string.Empty,
                    image = DynamicOptionImage(dynamicVote, i),
                };
            }
            string description = dynamicVote.description;
            if (!canVote)
                description = string.IsNullOrWhiteSpace(description) ? "You are spectating and can't vote." : description + "\nYou are spectating and can't vote.";
            return new ClientVoteInfo {
                voteId = VoteEnum.Dynamic,
                title = dynamicVote.title,
                description = description,
                options = options,
            };
        }

        void OnPlayerChanged(PlayerData player) => UpdateVoteCounts();

        void Refresh() {
            if (!initialized)
                return;

            Subscribe();
            bool visible = SharedGlobalEvents.isVoting && VoteDeclarations.Instance != null && !PresentedByGame();
            displayedVote = visible;
            SetVisible(visible);
            if (!visible)
                return;

            displayedHeader = SharedGlobalEvents.Instance.SharedVoteHeader.Value;
            ClientVoteInfo voteInfo = GetDisplayedVoteInfo(displayedHeader, out localCanVote);
            if (titleText != null)
                titleText.text = voteInfo.title;
            if (descriptionText != null) {
                descriptionText.text = voteInfo.description;
                descriptionText.gameObject.SetActive(!string.IsNullOrWhiteSpace(voteInfo.description));
            }
            optionCountTexts.Clear();
            ResetButtonSelections();
            FadeSelectedVoteButton(noVoteButton); // no vote is selected by default
            ClientVoteOption[] options = voteInfo.options ?? System.Array.Empty<ClientVoteOption>();
            FitWindow(options.Length);
            RefreshPrefabs(options);
            if (noVoteButton != null)
                noVoteButton.interactable = localCanVote;
            if (skipVoteButton != null)
                skipVoteButton.interactable = localCanVote;
            UpdateVoteCounts();
        }

        /// <summary>
        /// Sizes the window to its cards: as many columns as there are options (up to <see cref="maxColumns"/>),
        /// <see cref="gap"/> apart, so two maps do not sit in a window built for three. The window is the scroll
        /// view's parent; the cards keep the width the prefab gives them.
        /// </summary>
        void FitWindow(int optionCount) {
            if (scrollRect == null || scrollRect.content == null || !scrollRect.content.TryGetComponent(out GridLayoutGroup grid))
                return;
            int columns = Mathf.Clamp(optionCount, 1, maxColumns);
            grid.spacing = new Vector2(gap, grid.spacing.y);
            float cardsWidth = grid.padding.horizontal + columns * grid.cellSize.x + (columns - 1) * gap;
            foreach (RectTransform part in new[] { (RectTransform)scrollRect.transform, scrollRect.viewport, scrollRect.content })
                if (part != null)
                    part.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, cardsWidth);
            if (scrollRect.transform.parent is RectTransform window)
                window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(minWindowWidth, cardsWidth + 2f * sideMargin));
            SpreadButtons(noVoteButton, skipVoteButton);
        }

        /// <summary>Centres the two buttons side by side, <see cref="gap"/> apart.</summary>
        void SpreadButtons(Button left, Button right) {
            if (left == null || right == null)
                return;
            var leftRect = (RectTransform)left.transform;
            var rightRect = (RectTransform)right.transform;
            float half = gap * 0.5f;
            leftRect.anchoredPosition = new Vector2(-(leftRect.rect.width * 0.5f + half), leftRect.anchoredPosition.y);
            rightRect.anchoredPosition = new Vector2(rightRect.rect.width * 0.5f + half, rightRect.anchoredPosition.y);
        }

        void BindOption(GameObject prefab, ClientVoteOption option) {
            Transform root = prefab.transform;
            TextMeshProUGUI optionTitle = FindText(root, "OptionTitle");
            TextMeshProUGUI optionDescription = FindText(root, "OptionDescription");
            TextMeshProUGUI optionVoteCount = FindText(root, "OptionVoteCount");
            Image optionImage = FindTransform(root, "OptionImage")?.GetComponent<Image>();
            Button button = prefab.GetComponent<Button>();

            if (optionTitle != null)
                optionTitle.text = option.title;
            if (optionDescription != null)
                optionDescription.text = option.description;
            if (optionImage != null) {
                optionImage.sprite = option.image;
                optionImage.enabled = option.image != null;
            }
            if (button != null) {
                int optionId = option.optionId;
                if (optionVoteCount != null)
                    optionCountTexts[optionId] = optionVoteCount;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SubmitVote(optionId, button));
                button.interactable = localCanVote;
            }

            UpdateVoteCounts();
        }

        void SubmitVote(int optionId) => SubmitVote(optionId, optionId < 0 ? noVoteButton : null);

        void SubmitVote(int optionId, Button button) {
            FadeSelectedVoteButton(button);
            InstanceFinder.ClientManager.Broadcast(new VoteRequest { optionId = optionId });
        }

        void SubmitSkipVote() {
            FadeSelectedSkipButton(skipVoteButton);
            InstanceFinder.ClientManager.Broadcast(new VoteRequest { optionId = VoteRequest.SkipVoteOptionId });
        }

        void UpdateVoteCounts() {
            SharedGlobalEvents events = SharedGlobalEvents.Instance;
            if (events == null)
                return;

            int selectedVotes = 0;
            for (int i = 0; i < events.VoteTotals.Count; i++) {
                int count = events.VoteTotals[i];
                selectedVotes += count;
                if (optionCountTexts.TryGetValue(i, out TextMeshProUGUI label) && label != null)
                    label.text = $"{count} vote{(count == 1 ? string.Empty : "s")}";
            }

            int voterCount = PlayerData.Players.Count;
            if (displayedVote && displayedHeader.voteId == VoteEnum.Dynamic)
                voterCount = events.DynamicVote.Value.VoterCount(voterCount);
            if (noVoteCountText != null) {
                int noVoteCount = Mathf.Max(0, voterCount - selectedVotes);
                noVoteCountText.text = $"No Vote ({noVoteCount})";
            }

            if (skipVoteCountText != null)
                skipVoteCountText.text = $"Skip Vote ({events.SkipVoteCount.Value}/{voterCount})";
        }

        void FadeSelectedVoteButton(Button button) {
            if (button == null)
                return;

            Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
            if (image == null)
                return;

            if (!buttonColors.TryGetValue(image, out Color initialColor)) {
                initialColor = image.color;
                buttonColors.Add(image, initialColor);
            }

            if (selectedVoteButtonImage != null && selectedVoteButtonImage != image)
                RestoreButtonColor(selectedVoteButtonImage);

            selectedVoteButtonImage = image;
            FadeImage(image, new Color(0.20f, 0.72f, 0.34f, initialColor.a));
        }

        void FadeSelectedSkipButton(Button button) {
            if (button == null)
                return;

            Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
            if (image == null)
                return;

            if (!buttonColors.TryGetValue(image, out Color initialColor)) {
                initialColor = image.color;
                buttonColors.Add(image, initialColor);
            }

            if (selectedSkipButtonImage != null && selectedSkipButtonImage != image)
                RestoreButtonColor(selectedSkipButtonImage);

            selectedSkipButtonImage = image;
            FadeImage(image, new Color(0.20f, 0.72f, 0.34f, initialColor.a));
        }

        void ResetButtonSelections() {
            RestoreButtonColor(selectedVoteButtonImage);
            RestoreButtonColor(selectedSkipButtonImage);
            selectedVoteButtonImage = null;
            selectedSkipButtonImage = null;
        }

        void RestoreButtonColor(Image image) {
            if (image != null && buttonColors.TryGetValue(image, out Color initialColor))
                FadeImage(image, initialColor);
        }

        static void FadeImage(Image image, Color color) {
            if (TweenManager.Instance == null) {
                image.color = color;
                return;
            }
            TweenManager.Instance.ClearTweens(image);
            Color startColor = image.color;
            TweenManager.Instance.RegisterTween(0.2f, percent => image.color = Color.Lerp(startColor, color, percent), targetObject: image);
        }

        void Clear() {
            ClearPrefabs();
            optionCountTexts.Clear();
            ResetButtonSelections();
            SetVisible(false);
        }

        void SetVisible(bool visible) {
            if (canvasGroup == null)
                return;
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        Transform FindTransform(string path) => transform.Find(path);
        TextMeshProUGUI FindText(string path) => FindTransform(path)?.GetComponentInChildren<TextMeshProUGUI>(true);

        static Transform FindTransform(Transform root, string name) {
            foreach (Transform child in root) {
                if (child.name == name)
                    return child;
                Transform nested = FindTransform(child, name);
                if (nested != null)
                    return nested;
            }
            return null;
        }

        static TextMeshProUGUI FindText(Transform root, string name) =>
            FindTransform(root, name)?.GetComponent<TextMeshProUGUI>();
    }
}
