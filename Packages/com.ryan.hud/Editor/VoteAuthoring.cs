using System.Linq;
using RyanAssets.Client.ClientUI.Vote;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static RyanAssets.UI.Editor.UIKit;

namespace RyanAssets.Client.ClientUI.Editor {
    /// <summary>
    /// Restyles the shared vote window (<c>VoteCanvas</c>) and its option card (<c>VoteOptionPrefab</c>) from the
    /// active <see cref="UITheme"/>. The window is a raised card with the title and timer on top, a row of option
    /// cards and two buttons; each card shows its picture in a fixed slot above its name, vote count and pitch,
    /// so text never sits on the art. Menu: Ryan/UI/Rebuild Vote Window.
    /// <para>
    /// Rebuilt <b>in place</b>: <c>ClientVote</c> references the title, timer, buttons, their labels and the scroll
    /// view by file id, and finds the card's parts by name (OptionImage, OptionTitle, OptionVoteCount,
    /// OptionDescription, <see cref="SelectedName"/>), so those objects are kept and only restyled.
    /// </para>
    /// </summary>
    public static class VoteAuthoring {
        const string Folder = "Packages/com.ryan.hud/Runtime/Client/ClientUI/Vote";
        public const string WindowPath = Folder + "/VoteCanvas.prefab";
        public const string CardPath = Folder + "/VoteOptionPrefab.prefab";
        /// <summary>The highlight a card or button shows while it is the local player's vote (ClientVote fades it).</summary>
        public const string SelectedName = "Selected";

        // Window (canvas units at the theme's reference resolution).
        const float WindowRadius = 18f;
        const float Padding = 24f;
        const float HeaderHeight = 72f;
        const float FooterHeight = 72f;
        const float MinimumWidth = 520f;
        const float HeaderTextHeight = 36f;
        const float TimerWidth = 80f;

        // Option cards.
        const float CardWidth = 232f;
        const float CardHeight = 262f;
        const float CardRadius = 14f;
        const float CardInset = 8f;
        const float PictureHeight = 122f;
        const float CardGap = 12f;
        const float PictureGap = 12f;
        const float CardTitleHeight = 26f;
        const float CountHeight = 20f;
        const float PitchGap = 8f;
        /// <summary>The pitch is narrower than the card so its lines stay short and centred.</summary>
        const float PitchInset = 16f;

        // Selection (UI blends in linear space, so these read stronger than the numbers suggest).
        /// <summary>A chosen option card: a clear accent wash.</summary>
        const float CardSelectedOpacity = 0.35f;
        /// <summary>"No vote" starts selected, so its highlight stays quiet: a full accent fill read as the primary action.</summary>
        const float ButtonSelectedOpacity = 0.14f;

        // Buttons.
        const float ButtonWidth = 172f;
        const float ButtonHeight = 44f;
        const float ButtonRadius = 12f;

        // Type.
        const float TitleSize = 28f;
        const float TimerSize = 20f;
        const float CardTitleSize = 19f;
        const float CountSize = 14f;
        const float PitchSize = 15f;
        const float ButtonLabelSize = 16f;

        [MenuItem("Ryan/UI/Rebuild Vote Window")]
        public static void Build() {
            UIThemeAssets.Ensure();
            Edit(CardPath, RestyleCard);
            Edit(WindowPath, RestyleWindow);
            AssetDatabase.SaveAssets();
            Debug.Log("Vote window rebuilt.");
        }

        static void Edit(string path, System.Action<GameObject> restyle) {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try {
                restyle(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- window

        static void RestyleWindow(GameObject root) {
            Transform Find(string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

            ScaleWithTheme(root);
            var window = (RectTransform)Find("VoteWindow");
            ClearBackground(window);
            window.sizeDelta = new Vector2(MinimumWidth, HeaderHeight + CardHeight + FooterHeight);
            Rounded(window, UIColorRole.SurfaceRaised, WindowRadius);
            RemoveChild(window.parent, window.name + "Shadow");
            Shadow(window);

            var title = Find("VoteTitle").GetComponent<TextMeshProUGUI>();
            TopStrip(title.rectTransform, Padding, HeaderTextHeight, Padding, Padding + TimerWidth);
            Style(title, Theme.boldFont, TitleSize, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);

            var timer = Find("VoteTimer").GetComponent<TextMeshProUGUI>();
            TopRight(timer.rectTransform, Padding, new Vector2(TimerWidth, HeaderTextHeight));
            Style(timer, Theme.semiBoldFont, TimerSize, UIColorRole.TextSecondary, TextAlignmentOptions.MidlineRight);

            var scroll = (RectTransform)Find("VoteScrollView");
            scroll.anchoredPosition = new Vector2(0f, (FooterHeight - HeaderHeight) * 0.5f);
            foreach (var part in new[] { scroll, (RectTransform)Find("VoteViewport"), (RectTransform)Find("VoteOptions") })
                part.sizeDelta = new Vector2(CardWidth, CardHeight);
            var grid = Find("VoteOptions").GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(CardGap, CardGap);
            grid.childAlignment = TextAnchor.UpperCenter;

            RestyleButton((RectTransform)Find("NoVoteButton"), Find("NoVoteLabel").GetComponent<TextMeshProUGUI>(), -1f);
            RestyleButton((RectTransform)Find("SkipVoteButton"), Find("SkipVoteLabel").GetComponent<TextMeshProUGUI>(), 1f);

            // The old corner "X" did nothing.
            RemoveChild(window, "MinimizeButton");

            var vote = root.GetComponent<ClientVote>();
            SerializedFields.Set(vote, "gap", CardGap);
            SerializedFields.Set(vote, "sideMargin", Padding);
            SerializedFields.Set(vote, "minWindowWidth", MinimumWidth);
        }

        /// <summary>A button at the bottom centre: <paramref name="side"/> -1 sits left of centre, 1 right.</summary>
        static void RestyleButton(RectTransform button, TextMeshProUGUI label, float side) {
            ClearBackground(button);
            RemoveChild(button, "StateLayer");
            RemoveChild(button, SelectedName);
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0f);
            button.pivot = new Vector2(0.5f, 0f);
            button.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            button.anchoredPosition = new Vector2(side * (ButtonWidth + CardGap) * 0.5f, (FooterHeight - ButtonHeight) * 0.5f);
            Rounded(button, UIColorRole.SurfaceInset, ButtonRadius);
            SelectedHighlight(button, ButtonRadius, ButtonSelectedOpacity);
            Hover(button.GetComponent<Button>(), ButtonRadius);
            label.transform.SetAsLastSibling();
            Style(label, Theme.semiBoldFont, ButtonLabelSize, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
        }

        // ---------------------------------------------------------------- card

        static void RestyleCard(GameObject root) {
            Transform Find(string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
            var card = (RectTransform)root.transform;
            ClearBackground(card);
            RemoveChild(card, SelectedName);
            RemoveChild(card, "StateLayer");
            Rounded(card, UIColorRole.SurfaceInset, CardRadius);
            SelectedHighlight(card, CardRadius, CardSelectedOpacity);

            var picture = Find("OptionImage").GetComponent<Image>();
            TopStrip(picture.rectTransform, CardInset, PictureHeight, CardInset, CardInset);
            picture.preserveAspect = true;
            picture.raycastTarget = false;

            float top = CardInset + PictureHeight + PictureGap;
            var title = Find("OptionTitle").GetComponent<TextMeshProUGUI>();
            TopStrip(title.rectTransform, top, CardTitleHeight, CardInset, CardInset);
            Style(title, Theme.semiBoldFont, CardTitleSize, UIColorRole.TextPrimary, TextAlignmentOptions.Center);

            top += CardTitleHeight;
            var count = Find("OptionVoteCount").GetComponent<TextMeshProUGUI>();
            TopStrip(count.rectTransform, top, CountHeight, CardInset, CardInset);
            Style(count, Theme.regularFont, CountSize, UIColorRole.TextMuted, TextAlignmentOptions.Center);

            top += CountHeight + PitchGap;
            var pitch = Find("OptionDescription").GetComponent<TextMeshProUGUI>();
            TopStrip(pitch.rectTransform, top, CardHeight - top - CardInset, PitchInset, PitchInset);
            Style(pitch, Theme.regularFont, PitchSize, UIColorRole.TextSecondary, TextAlignmentOptions.Top);
            pitch.textWrappingMode = TextWrappingModes.Normal;
            pitch.lineSpacing = 4f;

            Hover(card.GetComponent<Button>(), CardRadius);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Scales the vote canvas like every other shared canvas, from the theme's reference resolution.</summary>
        static void ScaleWithTheme(GameObject root) {
            if (!root.TryGetComponent(out CanvasScaler scaler))
                scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Theme.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>A strip across the top of its parent, <paramref name="top"/> below its top edge, inset left and right.</summary>
        static void TopStrip(RectTransform rect, float top, float height, float left, float right) {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>A fixed-size rect in the parent's top-right corner, inset by <paramref name="inset"/>.</summary>
        static void TopRight(RectTransform rect, float inset, Vector2 size) {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-inset, -inset);
            rect.sizeDelta = size;
        }

        static void Style(TextMeshProUGUI text, TMP_FontAsset font, float size, UIColorRole role, TextAlignmentOptions align) {
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.fontStyle = FontStyles.Normal;
            text.characterSpacing = 0f;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            Paint(text, role);
        }

        /// <summary>An accent fill behind the content, hidden until the vote is the local player's (CanvasGroup alpha 0).</summary>
        static RectTransform SelectedHighlight(RectTransform target, float radius, float opacity) {
            RectTransform selected = Fill(target, SelectedName);
            selected.SetSiblingIndex(0);
            Rounded(selected, UIColorRole.Accent, radius, opacity, raycast: false);
            selected.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            selected.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            return selected;
        }

        /// <summary>
        /// Hover and press feedback: a white "state layer" over the content that lightens it a little, so it reads
        /// on any background (the same feedback as <see cref="UIKit.Clickable"/>).
        /// </summary>
        static void Hover(Button button, float radius) {
            RectTransform layer = Fill(button.transform, "StateLayer");
            var overlay = layer.gameObject.AddComponent<Image>();
            overlay.sprite = Theme.roundedSprite;
            overlay.type = Image.Type.Sliced;
            overlay.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / Mathf.Max(0.5f, radius);
            overlay.color = Color.white;
            overlay.raycastTarget = false;
            layer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            button.targetGraphic = overlay;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = new ColorBlock {
                normalColor = new Color(1f, 1f, 1f, 0f),
                highlightedColor = new Color(1f, 1f, 1f, 0.06f),
                pressedColor = new Color(1f, 1f, 1f, 0.12f),
                selectedColor = new Color(1f, 1f, 1f, 0f),
                disabledColor = new Color(0f, 0f, 0f, 0.3f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            NoNavigation(button);
        }

        /// <summary>Removes a background image (and its theme binding, which would otherwise keep it alive) so a rebuild can add it again.</summary>
        static void ClearBackground(Component target) {
            if (target.TryGetComponent(out UIThemeColor themeColor)) Object.DestroyImmediate(themeColor);
            if (target.TryGetComponent(out Image image)) Object.DestroyImmediate(image);
        }

        static void RemoveChild(Transform parent, string name) {
            Transform child = parent.Find(name);
            if (child != null)
                Object.DestroyImmediate(child.gameObject);
        }
    }
}
