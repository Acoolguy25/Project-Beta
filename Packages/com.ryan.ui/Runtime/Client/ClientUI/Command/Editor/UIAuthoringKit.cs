using System;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.Hover;
using RyanAssets.UI.Textbox;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RyanAssets.Client.ClientUI.Command.Editor {
    /// <summary>
    /// Shared building blocks for editor scripts that author UI prefabs.
    /// <para>
    /// Every universe's HUD is generated as a prefab from code, and each authoring script used to
    /// carry its own copy of the same panel, label, and anchor helpers with its own colours. This
    /// kit is the one copy: the command UI prefabs are built with it, and a universe HUD that nests
    /// them uses the same palette and primitives so the pieces read as one interface.
    /// </para>
    /// </summary>
    public static class UIAuthoringKit {
        // --- Palette ----------------------------------------------------------
        // Read from the shared UITheme (Ryan > UI), so generated command panels and universe HUDs
        // match the top bar, chat and menus, and follow the theme when it changes.
        static UITheme Theme => UIThemeAssets.Theme;

        public static Color PanelFill => Theme.surfaceRaised;
        public static Color PanelBorder => Theme.stroke;
        public static Color CardFill => Color.Lerp(Theme.surfaceRaised, Color.white, 0.05f);
        public static Color Track => new(0.03f, 0.035f, 0.05f, 0.85f);
        public static Color Header => Theme.textPrimary;
        public static Color Ink => Theme.textPrimary;
        public static Color Muted => Theme.textSecondary;
        public static Color Accent => Theme.accent;
        public static Color Gold => Theme.currency;
        /// <summary>
        /// A match's own money (an RTS's funds), kept apart from the gold of the persistent coin
        /// currency, so build prices never read as coin prices or the reverse.
        /// </summary>
        public static Color Funds => new(0.45f, 0.87f, 0.58f, 1f);
        public static Color Danger => Color.Lerp(Theme.danger, Color.black, 0.3f);
        public static Color Warning => Theme.warning;
        public static Color Scrim => Theme.scrim;

        /// <summary>Corner radius, in canvas units, of panels made by <see cref="Panel"/>.</summary>
        public const float CornerRadius = 10f;

        // --- Built-in art -----------------------------------------------------

        /// <summary>The theme's nine-sliced rounded rectangle.</summary>
        public static Sprite RoundedSprite => Theme.roundedSprite;

        /// <summary>Unity's built-in circle, for badges.</summary>
        public static Sprite CircleSprite => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        // --- Primitives -------------------------------------------------------

        public static GameObject Node(Transform parent, string name) {
            var node = new GameObject(name, typeof(RectTransform));
            node.transform.SetParent(parent, false);
            return node;
        }

        /// <summary>
        /// A filled rectangle. Rounded panels use the built-in sliced sprite; a transparent colour
        /// never blocks clicks, so an invisible layout parent cannot swallow input meant for the world.
        /// </summary>
        public static Image Panel(Transform parent, string name, Color color, bool rounded = true) {
            GameObject node = Node(parent, name);
            var image = node.AddComponent<Image>();
            image.color = color;
            if (rounded) {
                image.sprite = RoundedSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / CornerRadius;
            }
            image.raycastTarget = color.a > 0.01f;
            return image;
        }

        /// <summary>A bar that fills by <see cref="Image.fillAmount"/>. A sprite is required: Unity ignores fill on a sprite-less Image.</summary>
        public static Image Fill(Transform parent, string name, Color color, Image.FillMethod method = Image.FillMethod.Horizontal) {
            Image image = Panel(parent, name, color, rounded: false);
            image.sprite = RoundedSprite;
            image.type = Image.Type.Filled;
            image.fillMethod = method;
            image.fillOrigin = method == Image.FillMethod.Vertical
                ? (int)Image.OriginVertical.Bottom
                : (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// The component already on <paramref name="target"/>, or a new one. Builders use this for
        /// everything they put on a prefab's root, because an in-place rebuild keeps the root's
        /// existing components (and the references into them) rather than starting from nothing.
        /// </summary>
        public static T Ensure<T>(GameObject target) where T : Component {
            // Deliberately not ??: a destroyed component is only null through Unity's == operator.
            T existing = target.GetComponent<T>();
            return existing != null ? existing : target.AddComponent<T>();
        }

        public static void Border(Component target, Color color, float width = 1.5f) {
            var outline = Ensure<Outline>(target.gameObject);
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
        }

        public static TextMeshProUGUI Label(
            Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false) {
            GameObject node = Node(parent, name);
            var label = node.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            // The theme's Inter faces: semi-bold for text, bold for figures and titles.
            label.font = bold ? Theme.boldFont : Theme.semiBoldFont;
            return label;
        }

        /// <summary>
        /// A button with a rounded background and a centred caption. Colour transitions are tinted
        /// from the authored background so hover and press read on any accent.
        /// </summary>
        public static Button Button(
            Transform parent, string name, string caption, Color color, float fontSize, out TextMeshProUGUI label) {
            Image background = Panel(parent, name, color);
            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            // Keyboard navigation would steal focus from the world input on every click.
            var navigation = new Navigation { mode = Navigation.Mode.None };
            button.navigation = navigation;

            label = Label(background.transform, "Label", caption, fontSize, Ink, TextAlignmentOptions.Center, bold: true);
            Stretch(label, 4f);
            return button;
        }

        // --- Icons ------------------------------------------------------------

        /// <summary>Shared Material icon set, imported white so an Image's colour tints it.</summary>
        public const string IconFolder = "Packages/com.ryan.ui/Runtime/UI/Icons/Material";

        /// <summary>The icon named <paramref name="name"/> (e.g. "shield"), or null with a warning.</summary>
        public static Sprite LoadIcon(string name) {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_{name}.png");
            if (sprite == null)
                Debug.LogWarning($"UI authoring: no icon '{name}' in {IconFolder}.");
            return sprite;
        }

        /// <summary>A tinted, aspect-preserving icon image that never blocks clicks.</summary>
        public static Image Icon(Transform parent, string name, string icon, Color color) {
            Image image = Node(parent, name).AddComponent<Image>();
            image.sprite = LoadIcon(icon);
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// A square-ish button with a centred icon, an optional caption under it, and an optional
        /// keyboard-shortcut badge in its corner, so the key can be learned from the button itself.
        /// </summary>
        public static Button IconButton(
            Transform parent, string name, string icon, string caption, string key, Color fill,
            out TextMeshProUGUI label, Color? iconColor = null) {
            Button button = Button(parent, name, caption ?? string.Empty, fill, 12f, out label);
            label.fontStyle = FontStyles.Normal;
            label.color = Muted;
            bool hasCaption = !string.IsNullOrEmpty(caption);
            if (hasCaption) {
                label.alignment = TextAlignmentOptions.Bottom;
                Stretch(label, 2f, 2f, 0f, 5f);
            } else {
                label.gameObject.SetActive(false);
            }

            Image glyph = Icon(button.transform, "Icon", icon, iconColor ?? Ink);
            RectTransform rect = Rect(glyph);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, hasCaption ? 0.62f : 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(24f, 24f);

            if (!string.IsNullOrEmpty(key))
                KeyCap(button.transform, key);
            return button;
        }

        /// <summary>
        /// A keyboard key drawn as a small cap tucked into the bottom-right corner of a button, the one
        /// shortcut style every button shares, so the key reads as a key rather than a superscript.
        /// </summary>
        public static TextMeshProUGUI KeyCap(Transform button, string key) {
            Image cap = Panel(button, "KeyCap", new Color(0f, 0f, 0f, 0.38f));
            cap.raycastTarget = false;
            cap.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / 4f;
            RectTransform rect = Rect(cap);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-3f, 3f);
            rect.sizeDelta = new Vector2(key.Length > 1 ? 22f : 17f, 16f);
            TextMeshProUGUI label = Label(cap.transform, "Key", key, 10f, Muted, TextAlignmentOptions.Center, bold: true);
            Stretch(label, 0f);
            return label;
        }

        /// <summary>
        /// A single-line TextMeshPro input field with a placeholder. It carries the shared
        /// <see cref="TextboxHelper"/>, so while it has focus the keyboard types into it instead of
        /// also moving the player's character and firing hotkeys.
        /// </summary>
        public static TMP_InputField InputField(
            Transform parent, string name, string placeholder, float fontSize,
            TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard) {
            Image background = Panel(parent, name, Track);
            Border(background, PanelBorder, 1f);

            GameObject viewport = Node(background.transform, "TextArea");
            Stretch(viewport.transform, 10f, 10f, 4f, 4f);
            viewport.AddComponent<RectMask2D>();

            TextMeshProUGUI hint = Label(viewport.transform, "Placeholder", placeholder, fontSize, Muted);
            // Not italic: the project font has no italic face, so TMP cannot find its ellipsis
            // glyph for italic text and warns on every rebuild. Muted colour marks it as a hint.
            Stretch(hint, 0f);
            TextMeshProUGUI text = Label(viewport.transform, "Text", string.Empty, fontSize, Ink);
            text.overflowMode = TextOverflowModes.Overflow;
            Stretch(text, 0f);

            var field = background.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = background;
            field.textViewport = Rect(viewport.transform);
            field.textComponent = text;
            field.placeholder = hint;
            field.contentType = contentType;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.fontAsset = Theme.regularFont;
            field.pointSize = fontSize;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            background.gameObject.AddComponent<TextboxHelper>();
            return field;
        }

        /// <param name="gameHelp">
        /// True when the text teaches a game mode's controls rather than stating a fact, so the
        /// player's Game Help setting (<see cref="GameHelp"/>) can hide it.
        /// </param>
        public static HoverItem Hover(Component target, string text, bool gameHelp = false) {
            var hover = Ensure<HoverItem>(target.gameObject);
            hover.SetText(text);
            var serialized = new SerializedObject(hover);
            serialized.FindProperty("isGameHelp").boolValue = gameHelp;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return hover;
        }

        public static LayoutElement Layout(Component target, float preferredWidth = -1f, float preferredHeight = -1f,
            float flexibleWidth = -1f, float flexibleHeight = -1f) {
            var element = Ensure<LayoutElement>(target.gameObject);
            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            element.flexibleHeight = flexibleHeight;
            return element;
        }

        public static VerticalLayoutGroup Column(Component target, int padding, float spacing) {
            var layout = Ensure<VerticalLayoutGroup>(target.gameObject);
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static HorizontalLayoutGroup Row(Component target, int padding, float spacing) {
            var layout = Ensure<HorizontalLayoutGroup>(target.gameObject);
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            return layout;
        }

        /// <summary>Grows the target to fit its layout vertically, keeping its authored width.</summary>
        public static void FitHeight(Component target) {
            var fitter = Ensure<ContentSizeFitter>(target.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // --- Rect helpers -----------------------------------------------------

        public static RectTransform Rect(Component target) => target.GetComponent<RectTransform>();

        public static void Anchor(Component target, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size) {
            RectTransform rect = Rect(target);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Stretch(Component target, float padding) =>
            Stretch(target, padding, padding, padding, padding);

        public static void Stretch(Component target, float left, float right, float top, float bottom) {
            RectTransform rect = Rect(target);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Spans the parent's width at a fixed height, measured down from its top edge.</summary>
        public static void TopBand(Component target, float top, float height, float left = 0f, float right = 0f) {
            RectTransform rect = Rect(target);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Spans the parent's width at a fixed height, measured up from its bottom edge.</summary>
        public static void BottomBand(Component target, float bottom, float height, float left = 0f, float right = 0f) {
            RectTransform rect = Rect(target);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
        }

        // --- Serialization ----------------------------------------------------

        /// <summary>
        /// Writes serialized fields through <see cref="SerializedObject"/>, so references are recorded
        /// exactly as the Inspector would record them. An unknown field name is a bug in the authoring
        /// script and fails loudly rather than leaving a silently unwired prefab.
        /// </summary>
        public static void Wire(Object target, params (string field, Object value)[] bindings) {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in bindings) {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null)
                    throw new InvalidOperationException(
                        $"UI authoring: {target.GetType().Name} has no serialized field '{field}'.");
                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Writes colour fields, so a rebuild resets colours the component kept from an older build.</summary>
        public static void SetColors(Object target, params (string field, Color value)[] colors) {
            var serialized = new SerializedObject(target);
            foreach ((string field, Color value) in colors) {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null)
                    throw new InvalidOperationException(
                        $"UI authoring: {target.GetType().Name} has no serialized colour '{field}'.");
                property.colorValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireArray(Object target, string field, Object[] values) {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || !property.isArray)
                throw new InvalidOperationException(
                    $"UI authoring: {target.GetType().Name} has no serialized array '{field}'.");
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void EnsureFolder(string path) {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>
        /// Rebuilds a code-authored prefab in place. An existing asset is opened with its root
        /// GameObject and root components intact - so scene fields and nested prefab instances that
        /// point into it survive - its children are cleared, <paramref name="build"/> repopulates it,
        /// and it is saved back over itself. A missing asset is created from a fresh root.
        /// </summary>
        public static GameObject RebuildPrefab(string path, string rootName, Action<GameObject> build) {
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root = exists
                ? PrefabUtility.LoadPrefabContents(path)
                : new GameObject(rootName, typeof(RectTransform));
            try {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                build(root);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            } finally {
                if (exists)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    Object.DestroyImmediate(root);
            }
        }

        /// <summary>Nests an authored prefab as a connected instance, so later changes to it still flow through.</summary>
        public static T Nest<T>(T prefab, Transform parent, string name) where T : Component {
            if (prefab == null)
                throw new InvalidOperationException($"UI authoring: cannot nest a missing prefab for '{name}'.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
            instance.name = name;
            return instance.GetComponent<T>();
        }
    }
}
