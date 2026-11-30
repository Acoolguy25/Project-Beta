using RyanAssets.Characters.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using RyanAssets.Cameras;

namespace RyanAssets.Client.ClientUI.NameTag {
    /// <summary>
    /// Draws the overhead name and health tag for every character, and for world entities -
    /// structures, objectives, vehicles - that need one.
    /// <para>
    /// Tags are kept under this manager rather than inside the thing they label, and are moved to
    /// it every frame. A tag parented into a character inherited the character's scale: a build that
    /// made a soldier short, tall, or wide stretched its tag the same way, and because the tag turns
    /// to face the camera, a non-uniformly scaled parent also sheared it - which no counter-scale on
    /// the tag can undo. Held outside, every tag is the one authored size; only its height follows
    /// the body, so it still clears a tall soldier's head and sits low over a short one.
    /// </para>
    /// </summary>
    public class NameTagManager : MonoBehaviour {
        /// <summary>
        /// Optional per-game rule for which character tags this client may see (hide and seek hides the
        /// other side's tags, since tags draw through walls). Null shows every living character's tag.
        /// </summary>
        public static Func<GameCharacter, bool> CharacterTagFilter;

        /// <summary>
        /// Optional per-game rule for which world-entity tags (structures, vehicles, objectives) this
        /// client may see, applied on top of the shared rule (alive, and damaged or always-labelled).
        /// Null keeps the shared rule alone.
        /// </summary>
        public static Func<EntityBase, bool> EntityTagFilter;

        static readonly HashSet<GameCharacter> NamesShown = new();

        /// <summary>
        /// Whether <paramref name="character"/>'s name was drawn last frame: up, faded in, on screen, and not hidden by the
        /// declutter rules or a wall. Lets a game drop its own marker for a character whose name already marks it.
        /// </summary>
        public static bool IsNameShown(GameCharacter character) => character != null && NamesShown.Contains(character);

        void OnDisable() => NamesShown.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFilter() {
            CharacterTagFilter = null;
            EntityTagFilter = null;
            ViewOverrides.Clear();
            NamesShown.Clear();
        }

        /// <summary>
        /// A game's temporary replacement for the prefab's fade distances and screen-size cap, e.g. a
        /// commander camera that looks at the field from far above. Change its fields at any time
        /// (they apply next frame); <see cref="Dispose"/> it to go back to the previous values.
        /// <code>
        /// var view = NameTagManager.OverrideView(150f, 220f);
        /// ...
        /// view.Dispose();
        /// </code>
        /// </summary>
        public sealed class ViewOverride : IDisposable {
            /// <summary>Tags start fading out beyond this distance from the camera (m).</summary>
            public float FadeStartDistance;
            /// <summary>Tags are fully hidden beyond this distance (m); kept at or above the start.</summary>
            public float FadeEndDistance;
            /// <summary>Largest share of the screen height a tag may cover (0..1); 0 or less keeps the prefab's value.</summary>
            public float MaxScreenHeight;
            /// <summary>Show only the health bar, without the "150/200" numbers (applies from the next health change).</summary>
            public bool HideHealthNumbers;
            /// <summary>
            /// Dark outline around character names, as a share of the glyph size (0 keeps the prefab's
            /// plain text). Team colours such as dark blue vanish against sky and bodies without one.
            /// </summary>
            public float NameOutlineWidth;
            /// <summary>Colour of <see cref="NameOutlineWidth"/>'s outline.</summary>
            public Color NameOutlineColor = new(0f, 0f, 0f, 0.85f);
            /// <summary>How far character names are blended from their team colour toward white (0..1), so dark team colours stay readable.</summary>
            public float NameColorLift;
            /// <summary>
            /// Hide a character's name where it would overlap a nearer one, or sit within
            /// <see cref="ScreenEdgeMargin"/> of the screen's sides: a crowd's names then read one at a time
            /// instead of piling into one word, and none is cut off by the screen edge.
            /// </summary>
            public bool DeclutterNames;
            /// <summary>With <see cref="DeclutterNames"/>: share of the screen width at each side where names are hidden.</summary>
            public float ScreenEdgeMargin = 0.02f;
            /// <summary>With <see cref="DeclutterNames"/>: the clear space (pixels) a kept name needs round it; names that only touch still read as one.</summary>
            public float NameGap = 6f;
            /// <summary>A game's own face for character names (null keeps the prefab's font).</summary>
            public TMP_FontAsset NameFont;
            /// <summary>
            /// A ready-styled material for <see cref="NameFont"/> (its outline and shadow). With a <see cref="NameFont"/>,
            /// <see cref="NameOutlineWidth"/> is not used: null draws the font's own plain material.
            /// </summary>
            public Material NameMaterial;
            /// <summary>
            /// With <see cref="DeclutterNames"/>: geometry on these layers hides a name it stands in front of (both ends
            /// of the name must be in clear view), so a name is never sliced by a pillar or door frame. Nothing (0) keeps
            /// names drawn through the world as before.
            /// </summary>
            public LayerMask NameOccluders;
            /// <summary>
            /// Draws each character name on a dark chip sized to the name, so it reads as a label rather
            /// than loose text over a busy scene. Null draws no chip.
            /// </summary>
            public Sprite NameChipSprite;
            /// <summary>Colour of the <see cref="NameChipSprite"/> chip.</summary>
            public Color NameChipColor = new(0.05f, 0.06f, 0.08f, 0.7f);
            /// <summary>Space round the name inside its chip, as a share of the name's height (x: each side, y: top and bottom).</summary>
            public Vector2 NameChipPadding = new(0.45f, 0.18f);
            /// <summary>With a chip: the health bar's height under it, as a share of the chip's height.</summary>
            public float ChipHealthBarHeight = 0.14f;
            /// <summary>With a chip: the gap between the chip and the health bar under it, as a share of the chip's height.</summary>
            public float ChipHealthBarGap = 0.08f;
            /// <summary>
            /// Smallest share of the screen height a tag covers: a further tag is scaled up to it, so (with
            /// <see cref="MaxScreenHeight"/> close to it) every name reads at one size. 0 lets far tags shrink.
            /// </summary>
            public float MinScreenHeight;

            internal ViewOverride() { }

            /// <summary>Removes this override; the one pushed before it (or the prefab's values) applies again.</summary>
            public void Dispose() => ViewOverrides.Remove(this);
        }

        // The most recent override wins; releasing it restores the one under it.
        static readonly List<ViewOverride> ViewOverrides = new();

        static bool HealthNumbersHidden => ViewOverrides.Count > 0 && ViewOverrides[ViewOverrides.Count - 1].HideHealthNumbers;

        /// <summary>How character names are drawn right now: the newest override's outline and colour lift, or plain.</summary>
        readonly struct NameStyle : IEquatable<NameStyle> {
            public readonly float OutlineWidth, ColorLift;
            public readonly Color32 OutlineColor;
            public readonly TMP_FontAsset Font;
            public readonly Material Material;

            public NameStyle(float outlineWidth, Color outlineColor, float colorLift, TMP_FontAsset font, Material material) {
                OutlineWidth = Mathf.Clamp(outlineWidth, 0f, 1f);
                OutlineColor = outlineColor;
                ColorLift = Mathf.Clamp01(colorLift);
                Font = font;
                Material = material;
            }

            public bool Equals(NameStyle other) =>
                OutlineWidth == other.OutlineWidth && ColorLift == other.ColorLift && OutlineColor.Equals(other.OutlineColor)
                && Font == other.Font && Material == other.Material;
        }

        static NameStyle CurrentNameStyle {
            get {
                if (ViewOverrides.Count == 0) return default;
                ViewOverride view = ViewOverrides[^1];
                return new NameStyle(view.NameOutlineWidth, view.NameOutlineColor, view.NameColorLift, view.NameFont, view.NameMaterial);
            }
        }

        /// <summary>
        /// Replaces the tag fade distances (and, when <paramref name="maxScreenHeight"/> is above 0, the
        /// screen-size cap) until the returned handle is disposed. Several can be active; the newest wins.
        /// </summary>
        public static ViewOverride OverrideView(float fadeStartDistance, float fadeEndDistance, float maxScreenHeight = 0f) {
            var view = new ViewOverride {
                FadeStartDistance = fadeStartDistance,
                FadeEndDistance = fadeEndDistance,
                MaxScreenHeight = maxScreenHeight,
            };
            ViewOverrides.Add(view);
            return view;
        }

        [SerializeField]
        GameObject nameTagPrefab;
        [SerializeField]
        Vector2 nameTagSize;
        [Tooltip("Offset from a character's root to its tag, for a body at its authored size. The " +
                 "offset follows the character's build, so a taller body carries its tag higher.")]
        [SerializeField]
        Vector3 nameTagOffset;

        [Header("World Entities")]
        [Tooltip("Overhead size used for structures and other world entities, which are far larger " +
                 "than a character and would otherwise carry a tag too small to read.")]
        [SerializeField]
        Vector2 entityNameTagSize = new(6f, 2f);
        [Tooltip("World-space gap left between the top of an entity's bounds and its tag.")]
        [SerializeField]
        float entityNameTagPadding = 2f;

        [Header("Distance")]
        [Tooltip("Tags start fading out beyond this distance from the camera (m).")]
        [SerializeField, Min(0f)]
        float fadeStartDistance = 60f;
        [Tooltip("Tags are fully hidden beyond this distance from the camera (m).")]
        [SerializeField, Min(0f)]
        float fadeEndDistance = 95f;
        [Tooltip("Largest share of the screen height a tag may cover. A closer tag is shrunk to this, " +
                 "so names near the camera never turn into giant overlapping banners.")]
        [SerializeField, Range(0.01f, 0.5f)]
        float maxScreenHeight = 0.07f;

        /// <summary>One character's tag and the subscriptions that keep it current.</summary>
        sealed class CharacterTag {
            public Canvas Canvas;
            public CanvasGroup Group;
            public Vector3 BaseScale;
            public GameCharacter Character;
            public Action Unbind;
            public TextMeshProUGUI Name;
            /// <summary>The team colour as authored; the shown colour may be lifted toward white.</summary>
            public Color TeamColor = Color.white;
            /// <summary>The style last applied to <see cref="Name"/>; null until the first.</summary>
            public NameStyle? Style;
            /// <summary>The backing chip behind <see cref="Name"/>, made on first use.</summary>
            public UnityEngine.UI.Image Chip;
            /// <summary>The health bar's backing (shown while hurt); with a chip it is docked under it at the chip's width.</summary>
            public RectTransform HealthBar;
            /// <summary>The name text, override and font size the chip was last fitted to (refit only when one changes).</summary>
            public string ChipText;
            public ViewOverride ChipView;
            public float ChipFontSize;
            /// <summary>The health bar's own layout, saved before it is first docked under a chip and put back when the chip goes.</summary>
            public RectLayout? HealthBarHome;
        }

        /// <summary>A RectTransform's anchors, pivot, size and position, to put it back exactly as authored.</summary>
        struct RectLayout {
            Vector2 anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition;

            public static RectLayout Of(RectTransform rect) => new() {
                anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot, sizeDelta = rect.sizeDelta, anchoredPosition = rect.anchoredPosition,
            };

            public readonly void ApplyTo(RectTransform rect) {
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.pivot = pivot;
                rect.sizeDelta = sizeDelta;
                rect.anchoredPosition = anchoredPosition;
            }
        }

        /// <summary>One world entity's tag, and how far above the entity's root it floats.</summary>
        sealed class EntityTag {
            public Canvas Canvas;
            public CanvasGroup Group;
            public Vector3 BaseScale;
            public EntityBase Entity;
            public GameObject HealthBar;
            public float Height;
            public Action Unbind;
        }

        readonly List<CharacterTag> nameTags = new();
        // World entities - structures, objectives - carry a tag that only appears once they have
        // actually taken damage, so an untouched base stays clean while a building being chewed on
        // reads as such from across the map. Entities that ask for it, such as vehicles, keep theirs
        // up the way a player does.
        readonly List<EntityTag> entityNameTags = new();

        void Start() {
            GameCharacter.GameCharacterAdded += GameCharacterAdded;
            GameCharacter.GameCharacterRemoved += GameCharacterRemoved;
            EntityBase.EntityAdded += EntityAdded;
            EntityBase.EntityRemoved += EntityRemoved;

            // The manager can be created after a scene's structures have already spawned, so adopt
            // whatever is on the field rather than waiting for the next spawn.
            foreach (EntityBase entity in EntityBase.All.ToArray())
                EntityAdded(entity);
        }

        /// <summary>
        /// Resolves the three labels the authored tag prefab contains. Both the character tag and the
        /// world-entity tag are the same prefab, so they bind through one lookup rather than each
        /// re-walking the hierarchy with its own assumptions about the child order.
        /// </summary>
        static void GetNameTagParts(
            GameObject nameTag,
            out Transform healthBarBacking,
            out TextMeshProUGUI displayNameText,
            out RectTransform healthBar,
            out TextMeshProUGUI healthLabelText) {
            Transform backing = nameTag.transform.Find("Backing");
            healthBarBacking = backing.Find("HealthBarBacking");
            displayNameText = backing.GetChild(0).GetComponent<TextMeshProUGUI>();
            healthBar = healthBarBacking.GetChild(0).GetComponent<RectTransform>();
            healthLabelText = healthBarBacking.GetChild(1).GetComponent<TextMeshProUGUI>();
        }

        /// <summary>
        /// Creates a tag under this manager at the authored size. The manager is expected to be
        /// unscaled; should it ever sit under a scaled parent, that scale is divided back out once
        /// here so every tag still comes out at <paramref name="size"/> world units.
        /// </summary>
        Canvas CreateTag(Vector2 size) {
            GameObject nameTag = Instantiate(nameTagPrefab, transform, false);
            Vector3 managerScale = transform.lossyScale;
            nameTag.transform.localScale = new Vector3(
                Mathf.Approximately(managerScale.x, 0f) ? 1f : 1f / managerScale.x,
                Mathf.Approximately(managerScale.y, 0f) ? 1f : 1f / managerScale.y,
                Mathf.Approximately(managerScale.z, 0f) ? 1f : 1f / managerScale.z);
            nameTag.GetComponent<RectTransform>().sizeDelta = size;
            return nameTag.GetComponent<Canvas>();
        }

        // --- Characters -------------------------------------------------------

        void GameCharacterAdded(GameCharacter gameCharater) {
            if (!gameCharater.ShowNameTag) return;
            Canvas nameTagCanvas = CreateTag(nameTagSize);
            GameObject nameTag = nameTagCanvas.gameObject;
            var tag = new CharacterTag {
                Canvas = nameTagCanvas,
                Group = nameTagCanvas.GetComponent<CanvasGroup>(),
                BaseScale = nameTag.transform.localScale,
                Character = gameCharater
            };

            GetNameTagParts(
                nameTag,
                out Transform HealthBarBacking,
                out TextMeshProUGUI displayNameText,
                out RectTransform healthBar,
                out TextMeshProUGUI healthLabelText);
            void OnPlayerNameChanged(string _, string newValue, bool asServer) {
                // Use the value supplied by FishNet. This also remains correct if a
                // callback is raised before another reader observes the SyncVar value.
                displayNameText.text = GameCharacter.NormalizeDisplayName(newValue);
            }
            void OnPlayerHealthChanged(long _1, long _2, bool asServer) {
                float healthPercent = (gameCharater.MaxHealth.Value == 0)? 1f: ((float)gameCharater.Health.Value / (float)gameCharater.MaxHealth.Value);
                healthBar.anchorMax = new Vector2(healthPercent, healthBar.anchorMax.y);
                healthLabelText.text = $"{gameCharater.Health.Value}/{gameCharater.MaxHealth.Value}";
                healthLabelText.enabled = !HealthNumbersHidden;
                HealthBarBacking.gameObject.SetActive(gameCharater.Health.Value < gameCharater.MaxHealth.Value && !gameCharater.IsDead && !gameCharater.IsEffectActive(CharacterEffect.Invul));
            }
            void OnPlayerTeamChanged(TeamConfig _, TeamConfig newValue, bool asServer) {
                tag.TeamColor = newValue.displayTeamColor;
                tag.Style = null;
                StyleName(tag);
            }
            void OnActiveEffectsChanged(FishNet.Object.Synchronizing.SyncDictionaryOperation op, CharacterEffect _2, float _3, bool _4) {
                if (op == FishNet.Object.Synchronizing.SyncDictionaryOperation.Complete)
                    OnPlayerHealthChanged(default, default, default);
            }
            void UnsubscribeNameTag() {
                gameCharater.DisplayNameSync.OnChange -= OnPlayerNameChanged;
                gameCharater.Health.OnChange -= OnPlayerHealthChanged;
                gameCharater.MaxHealth.OnChange -= OnPlayerHealthChanged;
                gameCharater.ActiveEffects.OnChange -= OnActiveEffectsChanged;
                gameCharater.TeamSync.OnChange -= OnPlayerTeamChanged;
                gameCharater.OnDied -= OnCharacterDied;
            }
            void OnCharacterRevived() {
                gameCharater.OnRevive -= OnCharacterRevived;
                GameCharacterAdded(gameCharater);
            }
            void OnCharacterDied(DamageType damageType, IEntity ownerObj) {
                // Removed first: removal unbinds the revival hook, which is only then armed.
                RemoveCharacterTag(tag);
                gameCharater.OnRevive += OnCharacterRevived;
            }
            tag.Name = displayNameText;
            tag.HealthBar = HealthBarBacking as RectTransform;
            gameCharater.DisplayNameSync.OnChange += OnPlayerNameChanged;

            gameCharater.Health.OnChange += OnPlayerHealthChanged;
            gameCharater.MaxHealth.OnChange += OnPlayerHealthChanged;
            gameCharater.ActiveEffects.OnChange += OnActiveEffectsChanged;
            gameCharater.TeamSync.OnChange += OnPlayerTeamChanged;
            gameCharater.OnDied += OnCharacterDied;

            OnPlayerNameChanged(default, gameCharater.DisplayName, false);
            OnPlayerHealthChanged(default, default, false);
            OnPlayerTeamChanged(default, gameCharater.Team, false);

            // A character leaving the game drops its tag without dying first; a revival waiting to
            // re-add one must not outlive it either.
            tag.Unbind = () => {
                UnsubscribeNameTag();
                gameCharater.OnRevive -= OnCharacterRevived;
            };

            PlaceCharacterTag(tag, Camera.main);
            nameTags.Add(tag);
        }

        void GameCharacterRemoved(GameCharacter gameCharater) {
            int index = nameTags.FindIndex(t => t.Character == gameCharater);
            if (index != -1)
                RemoveCharacterTag(nameTags[index]);
        }

        void RemoveCharacterTag(CharacterTag tag) {
            nameTags.Remove(tag);
            tag.Unbind?.Invoke();
            tag.Unbind = null;
            if (tag.Canvas != null)
                Destroy(tag.Canvas.gameObject);
        }

        /// <summary>
        /// Shared outlined copy of the tag font's material, made on first use; every outlined name
        /// draws with it so the tags still batch.
        /// </summary>
        Material outlinedNameMaterial;
        Material plainNameMaterial;
        TMP_FontAsset plainNameFont;
        NameStyle outlinedNameStyle;

        /// <summary>Applies the current <see cref="NameStyle"/> to a tag's name when it changed (cheap to call every frame).</summary>
        void StyleName(CharacterTag tag) {
            if (tag.Name == null) return;
            NameStyle style = CurrentNameStyle;
            if (tag.Style.HasValue && tag.Style.Value.Equals(style)) return;
            tag.Style = style;
            tag.ChipText = null; // a new font or outline changes the glyph bounds the chip wraps
            if (plainNameMaterial == null) {
                plainNameMaterial = tag.Name.fontSharedMaterial;
                plainNameFont = tag.Name.font;
            }
            tag.Name.color = Color.Lerp(tag.TeamColor, Color.white, style.ColorLift);
            // The font goes first: setting it resets the material to the font's own.
            TMP_FontAsset font = style.Font != null ? style.Font : plainNameFont;
            if (tag.Name.font != font) tag.Name.font = font;
            if (style.Font != null)
                tag.Name.fontSharedMaterial = style.Material != null ? style.Material : style.Font.material;
            else
                tag.Name.fontSharedMaterial = style.OutlineWidth > 0f ? OutlinedNameMaterial(style) : plainNameMaterial;
            // Glyph quads are padded for the material they were built with; an outline outside that
            // padding is clipped to nothing, so the mesh is rebuilt for the new one.
            tag.Name.UpdateMeshPadding();
            tag.Name.SetVerticesDirty();
        }

        Material OutlinedNameMaterial(NameStyle style) {
            if (outlinedNameMaterial == null) {
                outlinedNameMaterial = new Material(plainNameMaterial) { name = plainNameMaterial.name + " (Name Outline)" };
                outlinedNameMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            }
            if (!outlinedNameStyle.Equals(style)) {
                outlinedNameStyle = style;
                outlinedNameMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, style.OutlineWidth);
                outlinedNameMaterial.SetColor(ShaderUtilities.ID_OutlineColor, style.OutlineColor);
                // The outline is drawn inside the glyph edge and eats the face; dilating it by most of
                // the outline width keeps thin letters from turning into dark smudges.
                outlinedNameMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, style.OutlineWidth * 0.8f);
                ShaderUtilities.UpdateShaderRatios(outlinedNameMaterial);
            }
            return outlinedNameMaterial;
        }

        /// <summary>
        /// Seats a character's tag over its head. The offset is authored for the body at its
        /// authored size and is scaled by the character's build, so the tag clears a tall soldier's
        /// head and does not float over a short one; the tag itself keeps its one size.
        /// </summary>
        void PlaceCharacterTag(CharacterTag tag, Camera mainCamera) {
            StyleName(tag);
            FitChip(tag);
            Transform body = tag.Character.transform;
            Vector3 offset = Vector3.Scale(nameTagOffset, tag.Character.BodyScale);
            Transform tagTransform = tag.Canvas.transform;
            tagTransform.position = body.position + body.rotation * offset;
            if (mainCamera != null)
                tagTransform.forward = mainCamera.transform.forward;
            FitToView(tag.Canvas, tag.Group, tag.BaseScale, nameTagSize.y, mainCamera);
        }

        /// <summary>
        /// Sizes the name's backing chip to the rendered name (names differ in length) and docks the health bar under it,
        /// or hides the chip when no override asks for one. The chip is the name's sibling just behind it, so it shares its
        /// parent; it is refitted only when the name, the override or the font size changes.
        /// </summary>
        void FitChip(CharacterTag tag) {
            if (tag.Name == null) return;
            ViewOverride view = ViewOverrides.Count > 0 ? ViewOverrides[^1] : null;
            if (view == null || view.NameChipSprite == null) {
                if (tag.Chip != null && tag.Chip.enabled) tag.Chip.enabled = false;
                UndockHealthBar(tag);
                tag.ChipView = null;
                return;
            }
            string text = tag.Name.text;
            if (tag.ChipView == view && tag.ChipText == text && tag.ChipFontSize == tag.Name.fontSize) return;
            tag.ChipText = text;
            tag.ChipView = view;
            tag.ChipFontSize = tag.Name.fontSize;
            // The mesh must match the text before its bounds are read (a new or renamed tag has none yet).
            tag.Name.ForceMeshUpdate();
            if (!ChipLayout(tag.Name.textBounds, tag.Name.textInfo.characterCount, view.NameChipPadding, out Vector2 centre, out Vector2 size)) {
                // Nothing to wrap (an empty name): no chip until the name, override or font size changes.
                if (tag.Chip != null) tag.Chip.enabled = false;
                UndockHealthBar(tag);
                return;
            }
            if (tag.Chip == null) tag.Chip = CreateChip(tag.Name.rectTransform);
            UnityEngine.UI.Image chip = tag.Chip;
            chip.enabled = true;
            chip.sprite = view.NameChipSprite;
            chip.color = view.NameChipColor;
            RectTransform rect = chip.rectTransform, name = tag.Name.rectTransform;
            Transform parent = rect.parent;
            Vector3 middle = parent.InverseTransformPoint(name.TransformPoint(centre));
            rect.localPosition = middle;
            rect.sizeDelta = size;
            // Sliced corners are authored in sprite pixels; scaled to the chip's height they stay round, not squashed.
            float cornerPixels = view.NameChipSprite.border.y > 0f ? view.NameChipSprite.border.y : view.NameChipSprite.rect.height * 0.5f;
            float multiplier = cornerPixels / Mathf.Max(0.01f, size.y * 0.5f);
            if (!Mathf.Approximately(chip.pixelsPerUnitMultiplier, multiplier)) chip.pixelsPerUnitMultiplier = multiplier;
            if (tag.HealthBar != null && tag.HealthBar.parent == parent) {
                RectTransform bar = tag.HealthBar;
                tag.HealthBarHome ??= RectLayout.Of(bar);
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0.5f);
                float barHeight = size.y * view.ChipHealthBarHeight;
                bar.sizeDelta = new Vector2(size.x, barHeight);
                bar.localPosition = middle + Vector3.down * (size.y * 0.5f + size.y * view.ChipHealthBarGap + barHeight * 0.5f);
            }
        }

        /// <summary>Puts a health bar docked under a chip back where the prefab had it.</summary>
        static void UndockHealthBar(CharacterTag tag) {
            if (tag.HealthBar == null || tag.HealthBarHome is not RectLayout home) return;
            home.ApplyTo(tag.HealthBar);
            tag.HealthBarHome = null;
        }

        static UnityEngine.UI.Image CreateChip(RectTransform name) {
            var holder = new GameObject("NameChip", typeof(RectTransform));
            holder.transform.SetParent(name.parent, false);
            holder.transform.SetSiblingIndex(name.GetSiblingIndex());
            var chip = holder.AddComponent<UnityEngine.UI.Image>();
            chip.raycastTarget = false;
            chip.type = UnityEngine.UI.Image.Type.Sliced;
            RectTransform rect = chip.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = name.localScale;
            rect.localRotation = name.localRotation;
            return chip;
        }

        /// <summary>Wider than any real name (text-space units): TextMeshPro's placeholder bounds for a mesh it has not built.</summary>
        const float UnbuiltTextWidth = 1e5f;

        /// <summary>
        /// The chip round a name whose glyphs span <paramref name="glyphs"/> (the text's local space): centred on them,
        /// <paramref name="padding"/> (shares of the glyph height) wider each side and taller top and bottom. False when
        /// there is nothing drawn to wrap: TextMeshPro reports huge negative bounds for an empty or not yet built mesh.
        /// </summary>
        public static bool ChipLayout(Bounds glyphs, int characterCount, Vector2 padding, out Vector2 centre, out Vector2 size) {
            centre = glyphs.center;
            size = default;
            if (characterCount <= 0 || glyphs.size.x <= 0f || glyphs.size.y <= 0f || glyphs.size.x > UnbuiltTextWidth) return false;
            float pad = glyphs.size.y;
            size = new Vector2(glyphs.size.x + pad * padding.x * 2f, glyphs.size.y + pad * padding.y * 2f);
            return true;
        }

        /// <summary>
        /// Shrinks a tag that would cover more than <see cref="maxScreenHeight"/> of the screen and
        /// fades it out between the fade distances. Further tags keep their authored size, so they
        /// shrink naturally with perspective until they fade, unless the top view override sets a
        /// <see cref="ViewOverride.MinScreenHeight"/>: then they are scaled up to it (character and entity tags alike).
        /// </summary>
        void FitToView(Canvas canvas, CanvasGroup group, Vector3 baseScale, float worldHeight, Camera camera) {
            float fadeStartDistance = this.fadeStartDistance, fadeEndDistance = this.fadeEndDistance, maxScreenHeight = this.maxScreenHeight, minScreenHeight = 0f;
            if (ViewOverrides.Count > 0) {
                ViewOverride view = ViewOverrides[^1];
                fadeStartDistance = Mathf.Max(0f, view.FadeStartDistance);
                fadeEndDistance = Mathf.Max(fadeStartDistance, view.FadeEndDistance);
                if (view.MaxScreenHeight > 0f)
                    maxScreenHeight = Mathf.Min(1f, view.MaxScreenHeight);
                minScreenHeight = Mathf.Clamp(view.MinScreenHeight, 0f, maxScreenHeight);
            }
            float scale = 1f, alpha = 1f;
            if (camera != null) {
                Transform tagTransform = canvas.transform;
                float distance = Vector3.Distance(camera.transform.position, tagTransform.position);
                alpha = fadeEndDistance > fadeStartDistance
                    ? 1f - Mathf.InverseLerp(fadeStartDistance, fadeEndDistance, distance)
                    : distance <= fadeEndDistance ? 1f : 0f;
                float viewHeight = camera.orthographic
                    ? camera.orthographicSize * 2f
                    : 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float share = viewHeight > 0f ? worldHeight / viewHeight : 0f;
                if (share > maxScreenHeight)
                    scale = maxScreenHeight / share;
                else if (minScreenHeight > 0f && share > 0f && share < minScreenHeight)
                    scale = minScreenHeight / share;
            }
            canvas.transform.localScale = baseScale * scale;
            if (group != null)
                group.alpha = alpha;
            bool visible = alpha > 0f;
            if (canvas.enabled != visible)
                canvas.enabled = visible;
        }

        // --- World entities ---------------------------------------------------

        /// <summary>
        /// Gives a structure, objective, or vehicle the same overhead tag characters carry. By
        /// default the tag stays hidden until the entity is actually hurt: a player needs to see
        /// which of their buildings is being taken apart, not a label over every wall they own.
        /// Entities that ask to be labelled all the time get a player-style tag instead.
        /// </summary>
        void EntityAdded(EntityBase entity) {
            // Characters run through GameCharacterAdded, which also handles death, revival, and the
            // spectated-character case. Never give one two tags.
            if (entity == null || entity is GameCharacter || entity.HealthComponent == null)
                return;
            if (entityNameTags.FindIndex(t => t.Entity == entity) != -1)
                return;

            Canvas nameTagCanvas = CreateTag(entityNameTagSize);

            GetNameTagParts(
                nameTagCanvas.gameObject,
                out Transform healthBarBacking,
                out TextMeshProUGUI displayNameText,
                out RectTransform healthBar,
                out TextMeshProUGUI healthLabelText);

            var tag = new EntityTag {
                Canvas = nameTagCanvas,
                Group = nameTagCanvas.GetComponent<CanvasGroup>(),
                BaseScale = nameTagCanvas.transform.localScale,
                Entity = entity,
                HealthBar = healthBarBacking.gameObject
            };

            // A game mode can hand a placed structure or a built vehicle to its commander a frame
            // after it spawns, so the tag follows the team and the name rather than keeping
            // whatever the prefab was authored with.
            void OnEntityTeamChanged(EntityBase changed) {
                if (displayNameText != null)
                    displayNameText.color = changed.Team != null ? changed.Team.displayTeamColor : Color.white;
            }
            void OnEntityNameChanged(EntityBase changed) {
                if (displayNameText != null)
                    displayNameText.text = changed.DisplayName;
            }
            void OnEntityHealthChanged(long _1, long _2, bool asServer) {
                long max = entity.MaxHealth.Value;
                float healthPercent = max <= 0 ? 1f : Mathf.Clamp01(entity.Health.Value / (float)max);
                healthBar.anchorMax = new Vector2(healthPercent, healthBar.anchorMax.y);
                healthLabelText.text = $"{entity.Health.Value}/{max}";
            }

            entity.TeamChanged += OnEntityTeamChanged;
            entity.DisplayNameChanged += OnEntityNameChanged;
            entity.Health.OnChange += OnEntityHealthChanged;
            entity.MaxHealth.OnChange += OnEntityHealthChanged;
            tag.Unbind = () => {
                entity.TeamChanged -= OnEntityTeamChanged;
                entity.DisplayNameChanged -= OnEntityNameChanged;
                if (entity.HealthComponent != null) {
                    entity.Health.OnChange -= OnEntityHealthChanged;
                    entity.MaxHealth.OnChange -= OnEntityHealthChanged;
                }
            };

            OnEntityTeamChanged(entity);
            OnEntityNameChanged(entity);
            OnEntityHealthChanged(default, default, false);

            tag.Height = MeasureTagHeight(entity);
            nameTagCanvas.gameObject.SetActive(false);

            entityNameTags.Add(tag);
        }

        void EntityRemoved(EntityBase entity) {
            int index = entityNameTags.FindIndex(t => t.Entity == entity);
            if (index != -1)
                RemoveEntityTag(index);
        }

        void RemoveEntityTag(int index) {
            EntityTag tag = entityNameTags[index];
            entityNameTags.RemoveAt(index);
            if (tag.Entity != null)
                tag.Unbind?.Invoke();
            tag.Unbind = null;
            if (tag.Canvas != null)
                Destroy(tag.Canvas.gameObject);
        }

        static bool IsDamaged(EntityBase entity) {
            long max = entity.MaxHealth.Value;
            return max > 0 && entity.Health.Value < max;
        }

        /// <summary>
        /// A living entity shows its tag once damaged, or always when it asks to be labelled like a
        /// player. Dead ones never do.
        /// </summary>
        static bool ShouldShowEntityTag(EntityBase entity) =>
            !entity.IsDead && (entity.AlwaysShowNameTag || IsDamaged(entity));

        /// <summary>
        /// How far above the entity's root its tag floats: just clear of its own bounds rather than
        /// at a fixed character-sized offset, because a refinery and a fence post are nothing like
        /// the same height.
        /// </summary>
        float MeasureTagHeight(EntityBase entity) =>
            GetWorldTop(entity.transform) + entityNameTagPadding - entity.transform.position.y;

        /// <summary>
        /// Highest point of an entity's visible body. Renderers are preferred over colliders because a
        /// structure's collider is often a single box that stops short of its roof.
        /// </summary>
        static float GetWorldTop(Transform root) {
            bool found = false;
            Bounds bounds = default;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true)) {
                // Canvases a game mode hangs on the entity - a build timer - are not its body.
                if (renderer.GetComponentInParent<Canvas>() != null)
                    continue;
                if (!found) {
                    bounds = renderer.bounds;
                    found = true;
                } else {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!found) {
                foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) {
                    if (!found) {
                        bounds = collider.bounds;
                        found = true;
                    } else {
                        bounds.Encapsulate(collider.bounds);
                    }
                }
            }

            return found ? bounds.max.y : root.position.y + 2f;
        }

        void LateUpdate() {
            // Camera switches briefly leave no active MainCamera. Nametags
            // can wait a frame rather than throwing during that transition.
            Camera mainCamera = Camera.main;

            for (int i = nameTags.Count - 1; i >= 0; i--) {
                CharacterTag tag = nameTags[i];
                if (tag.Canvas == null || tag.Character == null) {
                    // The character went without a removal event; its tag lives here, not under it.
                    RemoveCharacterTag(tag);
                    continue;
                }

                bool show = CameraController.targetCharacter != tag.Character && !tag.Character.IsDead
                    && (CharacterTagFilter == null || CharacterTagFilter(tag.Character));
                if (tag.Canvas.gameObject.activeSelf != show)
                    tag.Canvas.gameObject.SetActive(show);
                if (show)
                    PlaceCharacterTag(tag, mainCamera);
            }
            if (ViewOverrides.Count > 0 && ViewOverrides[^1].DeclutterNames && mainCamera != null)
                DeclutterNames(mainCamera, ViewOverrides[^1]);
            NamesShown.Clear();
            foreach (CharacterTag tag in nameTags)
                if (tag.Canvas != null && tag.Canvas.enabled && tag.Canvas.gameObject.activeSelf && (tag.Group == null || tag.Group.alpha > 0f)
                    && InView(tag.Canvas.transform.position, mainCamera))
                    NamesShown.Add(tag.Character);

            for (int i = entityNameTags.Count - 1; i >= 0; i--) {
                EntityTag tag = entityNameTags[i];
                if (tag.Canvas == null || tag.Entity == null) {
                    RemoveEntityTag(i);
                    continue;
                }

                EntityBase entity = tag.Entity;
                bool show = ShouldShowEntityTag(entity) && (EntityTagFilter == null || EntityTagFilter(entity));
                if (show != tag.Canvas.gameObject.activeSelf) {
                    tag.Canvas.gameObject.SetActive(show);
                    // A structure finishes construction, and a vehicle is built, at its full size only
                    // after it spawns, so the tag is re-seated the moment it is first needed.
                    if (show)
                        tag.Height = MeasureTagHeight(entity);
                }
                if (!show)
                    continue;

                // A player-style tag shows health only once there is damage to show, as a
                // character's does; a damage-only tag is up precisely because there is.
                bool showHealth = !entity.AlwaysShowNameTag || IsDamaged(entity);
                if (tag.HealthBar.activeSelf != showHealth)
                    tag.HealthBar.SetActive(showHealth);

                Transform tagTransform = tag.Canvas.transform;
                tagTransform.position = entity.transform.position + Vector3.up * tag.Height;
                if (mainCamera != null)
                    tagTransform.forward = mainCamera.transform.forward;
                FitToView(tag.Canvas, tag.Group, tag.BaseScale, entityNameTagSize.y, mainCamera);
            }
        }

        // Scratch lists for DeclutterNames, kept to avoid a per-frame allocation.
        readonly List<(CharacterTag tag, float distance)> declutterOrder = new();
        readonly List<Rect> keptNameRects = new();
        /// <summary>The measured name's corners: bottom-left, bottom-right, top-left, top-right (world space).</summary>
        readonly Vector3[] nameCorners = new Vector3[4];
        readonly Vector3[] worldCorners = new Vector3[4];

        /// <summary>
        /// Nearest names first: each one that overlaps (or comes within <paramref name="gap"/> pixels of) a name already kept, or reaches into the screen's side
        /// margins, is faded to nothing for this frame (its canvas stays up, so it returns the moment it is clear).
        /// </summary>
        void DeclutterNames(Camera camera, ViewOverride view) {
            float edgeMargin = view.ScreenEdgeMargin, gap = view.NameGap;
            int occluders = view.NameOccluders;
            declutterOrder.Clear();
            Vector3 eye = camera.transform.position;
            foreach (CharacterTag tag in nameTags)
                if (tag.Canvas != null && tag.Canvas.enabled && tag.Canvas.gameObject.activeSelf && tag.Group != null && tag.Group.alpha > 0f && tag.Name != null)
                    declutterOrder.Add((tag, (tag.Canvas.transform.position - eye).sqrMagnitude));
            declutterOrder.Sort((a, b) => a.distance.CompareTo(b.distance));

            keptNameRects.Clear();
            float left = Screen.width * edgeMargin, right = Screen.width * (1f - edgeMargin);
            foreach ((CharacterTag tag, float _) in declutterOrder) {
                // A shown chip is the name's footprint: two chips that only clear each other's glyphs still merge into one pill.
                Rect rect = tag.Chip != null && tag.Chip.enabled ? ScreenRect(tag.Chip.rectTransform, camera, out bool inFront) : ScreenRect(tag.Name, camera, out inFront);
                // Grown by half the gap on every side, so two kept names are at least the gap apart.
                rect = new Rect(rect.x - gap * 0.5f, rect.y - gap * 0.5f, rect.width + gap, rect.height + gap);
                bool clear = inFront && rect.xMin >= left && rect.xMax <= right && (occluders == 0 || InClearView(eye, occluders));
                for (int i = 0; clear && i < keptNameRects.Count; i++)
                    if (keptNameRects[i].Overlaps(rect))
                        clear = false;
                if (clear)
                    keptNameRects.Add(rect);
                else
                    tag.Group.alpha = 0f;
            }
        }

        /// <summary>
        /// Whether both ends of the name last measured by <see cref="ScreenRect"/> (the middles of its left and right
        /// edges) can be seen from <paramref name="eye"/> past <paramref name="occluders"/>.
        /// </summary>
        bool InClearView(Vector3 eye, int occluders) {
            Vector3 leftEnd = (nameCorners[0] + nameCorners[2]) * 0.5f, rightEnd = (nameCorners[1] + nameCorners[3]) * 0.5f;
            return !Physics.Linecast(eye, leftEnd, occluders, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(eye, rightEnd, occluders, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whether <paramref name="point"/> (world) is in front of <paramref name="camera"/> and inside its view.</summary>
        static bool InView(Vector3 point, Camera camera) {
            if (camera == null) return false;
            Vector3 v = camera.WorldToViewportPoint(point);
            return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        /// <summary>The screen rectangle of a UI rectangle in a world-space tag.</summary>
        Rect ScreenRect(RectTransform rect, Camera camera, out bool inFront) {
            // GetWorldCorners runs clockwise from bottom-left; nameCorners is bottom row then top row, left to right.
            rect.GetWorldCorners(worldCorners);
            nameCorners[0] = worldCorners[0];
            nameCorners[1] = worldCorners[3];
            nameCorners[2] = worldCorners[1];
            nameCorners[3] = worldCorners[2];
            return ScreenBounds(camera, out inFront);
        }

        /// <summary>The screen rectangle of the text's rendered glyphs.</summary>
        Rect ScreenRect(TMPro.TMP_Text text, Camera camera, out bool inFront) {
            Bounds local = text.textBounds;
            Transform t = text.transform;
            nameCorners[0] = t.TransformPoint(new Vector3(local.min.x, local.min.y));
            nameCorners[1] = t.TransformPoint(new Vector3(local.max.x, local.min.y));
            nameCorners[2] = t.TransformPoint(new Vector3(local.min.x, local.max.y));
            nameCorners[3] = t.TransformPoint(new Vector3(local.max.x, local.max.y));
            return ScreenBounds(camera, out inFront);
        }

        /// <summary>The screen rectangle round <see cref="nameCorners"/> (world points); false in front when any is behind the camera.</summary>
        Rect ScreenBounds(Camera camera, out bool inFront) {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            inFront = true;
            foreach (Vector3 corner in nameCorners) {
                Vector3 p = camera.WorldToScreenPoint(corner);
                if (p.z <= 0f) inFront = false;
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        void OnDestroy() {
            GameCharacter.GameCharacterAdded -= GameCharacterAdded;
            GameCharacter.GameCharacterRemoved -= GameCharacterRemoved;
            EntityBase.EntityAdded -= EntityAdded;
            EntityBase.EntityRemoved -= EntityRemoved;

            foreach (CharacterTag tag in nameTags)
                tag.Unbind?.Invoke();
            nameTags.Clear();
            NamesShown.Clear();
            foreach (EntityTag tag in entityNameTags) {
                if (tag.Entity != null)
                    tag.Unbind?.Invoke();
            }
            entityNameTags.Clear();
            if (outlinedNameMaterial != null)
                Destroy(outlinedNameMaterial);
        }
    }
}
