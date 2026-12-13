using System;
using System.Collections.Generic;
using RyanAssets.Characters.Client;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Shows what a buy pad would build: while the local player stands near one of their own pads (the nearest), a see-through
    /// copy of its item hovers on the spot where it will go, tinted in the lane's colour. Without it a pad is
    /// only a name and a price; with it the player sees the Office appear on the back lot before paying.
    /// It also opens the pad's sign from its small price tag into the full card at the same distance, and holds that
    /// card beside the pad on the side away from the player, scaled with camera distance (never taller than a set share
    /// of the screen), so neither the player's body, the preview nor a HUD panel covers it and it never runs off screen. Any other pad's price tag that the open card lands on folds away until
    /// the card closes, so the card never sits on top of a second price. Tags that would show behind or between the
    /// on-screen HUD panels fold away too, so no price peeks out half covered.
    /// </summary>
    public sealed class TY_BuildPreview : MonoBehaviour {
        [Tooltip("How close (metres, on the ground plane) the player must be to a pad to see its preview.")]
        [SerializeField, Min(1f)] float showDistance = 7f;
        [Tooltip("Brightness swing of the preview's pulse, as a fraction of its alpha.")]
        [SerializeField, Range(0f, 0.5f)] float pulseDepth = 0.25f;
        [SerializeField, Min(0.1f)] float pulseSpeed = 2.4f;

        [Header("Open sign")]
        [Tooltip("How far (metres) the open sign sits beside its pad, on the side away from the player.")]
        [SerializeField, Min(0f)] float signSideOffset = 3.2f;
        [Tooltip("Height (metres) of the open sign over its pad.")]
        [SerializeField, Min(0f)] float signHeight = 3.2f;
        [Tooltip("Camera distance (metres) up to which the open sign keeps its authored size; farther away it grows to stay readable.")]
        [SerializeField, Min(1f)] float signScaleDistance = 11f;
        [Tooltip("Largest growth of the open sign over its authored size. The sign keeps one size on screen out to signScaleDistance × this (about 20 m), then shrinks with distance like the rest of the world, so the zoomed-out overview never shows an oversized card.")]
        [SerializeField, Min(1f)] float signMaxScale = 1.8f;
        [Tooltip("How far (metres, across the screen) the player must cross the pad before the sign swaps sides; stops it flickering.")]
        [SerializeField, Min(0f)] float signSwapMargin = 0.6f;
        [Tooltip("Widest item (metres across its footprint) that gets a see-through preview; bigger ones show only their pad's card.")]
        [SerializeField, Min(1f)] float maxPreviewSpan = 20f;
        [Tooltip("Room (metres) between the top of a preview that stands next to its pad and the open sign over it.")]
        [SerializeField, Min(0f)] float signGhostClearance = 0.8f;
        [Tooltip("Camera distance (metres) beyond which the pad keeps its small price tag: the full card is unreadable from that far.")]
        [SerializeField, Min(1f)] float signReadDistance = 32f;
        [Tooltip("Band (metres) around signReadDistance before the card and tag swap, so a camera hovering at that distance does not flicker between them.")]
        [SerializeField, Min(0f)] float signReadMargin = 2f;
        [Tooltip("Height (metres) of the player's body when it has no body collider; used to keep the open sign off the player on screen.")]
        [SerializeField, Min(0.5f)] float playerHeight = 2.2f;
        [Tooltip("Extra room (pixels) around the open sign within which other pads' price tags fold away.")]
        [SerializeField, Min(0f)] float tagClearancePixels = 12f;
        [Tooltip("Room (pixels) kept between two shown price tags; the later of two that would touch folds away.")]
        [SerializeField, Min(0f)] float tagGapPixels = 6f;
        [Tooltip("Camera distance (metres) beyond which another plot's price tags hide: from across the map they only crowd the view.")]
        [SerializeField, Min(1f)] float foreignTagDistance = 18f;
        [Tooltip("Camera distance (metres) beyond which your own plot's price tags hide; the Build list and the pads' colours carry the rest.")]
        [SerializeField, Min(1f)] float ownTagDistance = 26f;
        [Tooltip("Objects at least this tall (metres) hide a price tag they stand in front of: machines, walls, buildings, gates. Lower ones (pads, bricks, bushes) never do.")]
        [SerializeField, Min(0.1f)] float blockerMinHeight = 1.2f;
        [Tooltip("Seconds between refreshes of the list of objects that can hide a tag (items appear as they are bought).")]
        [SerializeField, Min(0.1f)] float blockerRefreshSeconds = 0.5f;

        [Header("Price tags")]
        [Tooltip("Camera distance (metres) up to which a pad's small price tag keeps its authored size; farther away it grows, so the price stays readable zoomed out.")]
        [SerializeField, Min(1f)] float tagScaleDistance = 22f;
        [Tooltip("Largest growth of a price tag over its authored size (reached at tagScaleDistance × this; the camera zooms out to about 45 m).")]
        [SerializeField, Min(1f)] float tagMaxScale = 2.8f;

        [Tooltip("Tallest the open sign may stand on screen, as a share of the screen's height: up close the authored card would fill a third of the view.")]
        [SerializeField, Range(0.05f, 0.5f)] float signMaxScreenShare = 0.22f;

        sealed class Slot {
            public int item = -1;
            public Transform pad;
            public TY_ButtonView view;
            public Vector3 signScale, tagScale;
            public SpriteRenderer signBack, tagBack;
            public float signSide = 1f;
            public Bounds ghostBounds;
            public GameObject ghost;
            /// <summary>The item is too wide for a preview (see maxPreviewSpan): only its pad's card shows.</summary>
            public bool noPreview;
            public Material material;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        const int GhostQueueLead = 10;

        /// <summary>
        /// A small world tag that folds away where it would collide: a pad's price tag (the player's own plot or another's)
        /// or a plot sign such as the pet crate's. <see cref="pad"/> is null for a plain sign.
        /// </summary>
        sealed class Tag {
            public TY_ButtonView pad;
            public GameObject sign;
            public SpriteRenderer back;
            public bool hidden;
        }

        Material template;
        Slot[] slots;
        readonly List<Tag> tags = new();
        bool cardsReadable;
        TY_HudMask hud;
        Func<bool> windowOpen;

        /// <param name="hudMask">The HUD panels and screen edges the open sign and the price tags keep clear of.</param>
        /// <param name="anyWindowOpen">Whether a full UI window is open; no pad card opens meanwhile.</param>
        public void Setup(Material ghostTemplate, int lanes, TY_HudMask hudMask, Func<bool> anyWindowOpen) {
            template = ghostTemplate;
            hud = hudMask;
            windowOpen = anyWindowOpen;
            slots = new Slot[lanes];
            for (int i = 0; i < lanes; i++) slots[i] = new Slot();
        }

        /// <summary>Starts folding <paramref name="pad"/>'s price tag away while the HUD or the open sign covers it.</summary>
        public void TrackTag(TY_ButtonView pad) {
            if (pad != null) tags.Add(new Tag { pad = pad, back = Back(pad.compactSign) });
        }

        /// <summary>Starts folding a plain world sign (a "Sign" with a "Back" sprite, like the pet crate's) by the same rules as the price tags.</summary>
        public void TrackSign(GameObject sign) {
            if (sign != null) tags.Add(new Tag { sign = sign, back = Back(sign) });
        }

        /// <summary>
        /// Points lane <paramref name="lane"/>'s preview at <paramref name="item"/> (-1 for none) on the plot
        /// whose item root is <paramref name="itemRoot"/>, with <paramref name="pad"/> as the thing the player walks to.
        /// </summary>
        public void Set(int lane, int item, GameObject prefab, Transform itemRoot, Transform pad, Color tint) {
            if (slots == null) return;
            Slot slot = slots[lane];
            if (slot.item == item && slot.pad == pad && (item < 0 || slot.ghost != null || slot.noPreview)) return;
            Clear(slot);
            slot.item = item;
            slot.pad = pad;
            slot.view = pad != null ? pad.GetComponent<TY_ButtonView>() : null;
            if (slot.view != null && slot.view.fullSign != null) slot.signScale = slot.view.fullSign.transform.localScale;
            if (slot.view != null && slot.view.compactSign != null) slot.tagScale = slot.view.compactSign.transform.localScale;
            slot.signBack = slot.view != null ? Back(slot.view.fullSign) : null;
            slot.tagBack = slot.view != null ? Back(slot.view.compactSign) : null;
            if (item < 0 || prefab == null || template == null) return;

            TY_Item data = TY_Catalog.Items[item];
            slot.ghost = Instantiate(prefab, itemRoot);
            slot.ghost.name = $"Preview {data.name}";
            slot.ghost.transform.localPosition = data.itemPosition;
            slot.ghost.transform.localRotation = Quaternion.Euler(0f, data.itemYaw, 0f);
            slot.material = new Material(template);
            slot.material.SetColor(BaseColor, new Color(tint.r, tint.g, tint.b, 0.4f));
            slot.material.SetColor(EmissionColor, tint * 0.5f);
            // Drawn before every other see-through thing, so the pad's open sign always reads on top of it.
            slot.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - GhostQueueLead;
            Hologram(slot.ghost, slot.material);
            slot.ghostBounds = WorldBounds(slot.ghost);
            slot.ghost.SetActive(false);
            // A plot-wide item (the brick walls) gets no preview: a see-through copy of it boxed the whole yard in glass.
            Vector3 size = slot.ghostBounds.size;
            if (Mathf.Max(size.x, size.z) > maxPreviewSpan) {
                Destroy(slot.ghost);
                Destroy(slot.material);
                slot.ghost = null;
                slot.material = null;
                slot.ghostBounds = default;
                slot.noPreview = true;
            }
        }

        /// <summary>Drops lane <paramref name="lane"/>'s preview if it belongs to <paramref name="pad"/> (the plot stopped being the player's).</summary>
        public void Release(int lane, Transform pad) {
            if (slots != null && slots[lane].pad == pad) Clear(slots[lane]);
        }

        public void Clear() {
            if (slots != null) foreach (Slot slot in slots) Clear(slot);
        }

        void Update() {
            if (slots == null) return;
            Transform player = LocalPlayer.Character != null ? LocalPlayer.Character.transform : null;
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseDepth;
            // Only the nearest pad in reach opens up: pads sit a few metres apart, so several would overlap.
            Slot nearest = null;
            float best = showDistance * showDistance;
            Camera view = Camera.main;
            float reach = signReadDistance + (cardsReadable ? signReadMargin : -signReadMargin);
            cardsReadable = view != null && player != null
                && (view.transform.position - player.position).sqrMagnitude < reach * reach
                && (windowOpen == null || !windowOpen());
            if (cardsReadable)
                foreach (Slot slot in slots) {
                    if (slot.pad == null) continue;
                    float distance = Flat(player.position - slot.pad.position).sqrMagnitude;
                    if (distance < best) { best = distance; nearest = slot; }
                }
            foreach (Slot slot in slots) {
                bool near = slot == nearest;
                // The pad's sign opens into its full card at the same distance the preview appears.
                if (slot.view != null) {
                    slot.view.SetNear(near);
                    if (near) PlaceSign(slot, player);
                    else if (view != null) ScaleTag(slot, view);
                }
                if (slot.ghost == null) continue;
                if (slot.ghost.activeSelf != near) slot.ghost.SetActive(near);
                if (!near) continue;
                Color color = slot.material.GetColor(BaseColor);
                color.a = 0.3f * pulse;
                slot.material.SetColor(BaseColor, color);
            }
            openSlot = nearest;
            CoverTags(nearest);
        }

        /// <summary>The pad whose sign is open into its full card (null: none).</summary>
        Slot openSlot;

        /// <summary>
        /// The open pad card's screen rect (pixels) and its distance from <paramref name="view"/>; false while no card is open.
        /// The plate mask folds away world plates behind it, so a landmark's name never peeks over the card's top edge.
        /// </summary>
        public bool OpenCard(Camera view, out Rect rect, out float distance) {
            rect = default;
            distance = 0f;
            if (openSlot == null || openSlot.signBack == null || view == null || !openSlot.signBack.gameObject.activeInHierarchy) return false;
            if (!TY_HudMask.ScreenRect(view, openSlot.signBack, out rect)) return false;
            distance = Vector3.Distance(view.transform.position, openSlot.signBack.transform.position);
            return true;
        }

        /// <summary>
        /// Folds away every pad's price tag (other plots' too) that a HUD panel, the open sign of
        /// <paramref name="open"/> (null: none), another shown tag or a nearer world plate overlaps on screen.
        /// </summary>
        void CoverTags(Slot open) {
            Camera view = Camera.main;
            shownTags.Clear();
            // A window, a banner or the rebirth summary is up: the world's labels step back so it reads alone.
            if (windowOpen != null && windowOpen()) {
                foreach (Tag tag in tags) SetCovered(tag, true);
                return;
            }
            if (open != null && TY_HudMask.ScreenRect(view, open.signBack, out Rect sign)) shownTags.Add(TY_HudMask.Grow(sign, tagClearancePixels));
            // The player's own plot claims its room first; another plot's tag shows only up close and where it is clear.
            for (int pass = 0; pass < 2; pass++)
                foreach (Tag tag in tags) {
                    bool own = tag.pad == null || IsOwnPad(tag.pad);
                    if (own != (pass == 0)) continue;
                    GameObject root = tag.pad != null ? tag.pad.gameObject : tag.sign.transform.parent.gameObject;
                    if (root == null || !root.activeInHierarchy || (open != null && tag.pad == open.view)) continue;
                    bool covered = true;
                    float reach = own ? ownTagDistance : foreignTagDistance;
                    if (TY_HudMask.ScreenRect(view, tag.back, out Rect rect)
                        && (view.transform.position - tag.back.transform.position).sqrMagnitude < reach * reach) {
                        float distance = Vector3.Distance(view.transform.position, tag.back.transform.position);
                        covered = (hud != null && hud.Covers(rect)) || OverlapsShown(TY_HudMask.Grow(rect, tagGapPixels * 0.5f))
                            || (plates != null && plates.CoveredByNearerPlate(rect, distance))
                            || Blocked(view, tag.back.bounds, root.transform);
                        if (!covered) shownTags.Add(TY_HudMask.Grow(rect, tagGapPixels * 0.5f));
                    }
                    SetCovered(tag, covered);
                }
        }

        readonly List<Rect> shownTags = new();

        /// <summary>
        /// Whether anything tall (a dropper's frame, a wall, a gate, a building) stands between the camera and the tag's
        /// left end, centre or right end. Tags are drawn with depth, so a tag that is partly behind a machine would show
        /// cut ("$2,5"); it folds away whole instead, and shows again once its pad is in the clear.
        /// </summary>
        public bool Blocked(Camera view, Bounds tag, Transform pad) {
            RefreshBlockers();
            Vector3 eye = view.transform.position;
            Vector3 across = view.transform.right * tag.extents.magnitude * 0.8f;
            foreach (Vector3 point in new[] { tag.center - across, tag.center, tag.center + across }) {
                Vector3 toPoint = point - eye;
                var ray = new Ray(eye, toPoint);
                float reach = toPoint.magnitude;
                foreach (Renderer blocker in blockers) {
                    if (blocker == null || !blocker.enabled || blocker.transform.IsChildOf(pad)) continue;
                    if (blocker.bounds.IntersectRay(ray, out float hit) && hit < reach) return true;
                }
            }
            return false;
        }

        readonly List<Renderer> blockers = new();
        readonly List<MeshRenderer> scratch = new();
        float blockersRefreshAt = float.NegativeInfinity;
        Transform blockerRoot;

        /// <summary>The root whose tall solid objects hide tags behind them (the map: every plot and the plaza).</summary>
        public void UseBlockers(Transform root) => blockerRoot = root;

        void RefreshBlockers() {
            if (Time.unscaledTime < blockersRefreshAt) return;
            blockersRefreshAt = Time.unscaledTime + blockerRefreshSeconds;
            blockers.Clear();
            if (blockerRoot == null) return;
            blockerRoot.GetComponentsInChildren(false, scratch);
            foreach (MeshRenderer renderer in scratch) {
                // Solid geometry only: world text and sign plates are labels, not walls.
                if (renderer.GetComponent<TMP_Text>() != null || renderer.bounds.size.y < blockerMinHeight) continue;
                Material material = renderer.sharedMaterial;
                if (material != null && material.renderQueue > 2500) continue;
                blockers.Add(renderer);
            }
        }

        TY_PlateMask plates;

        /// <summary>Lets the price tags give way to nearer world plates (the plaza board, a dropper's rate).</summary>
        public void UsePlates(TY_PlateMask plateMask) => plates = plateMask;

        bool OverlapsShown(Rect rect) {
            foreach (Rect shown in shownTags)
                if (shown.Overlaps(rect)) return true;
            return false;
        }

        bool IsOwnPad(TY_ButtonView pad) {
            foreach (Slot slot in slots)
                if (slot.view == pad) return true;
            return false;
        }

        static void SetCovered(Tag tag, bool covered) {
            if (tag.pad != null) { tag.pad.SetTagCovered(covered); return; }
            if (tag.hidden == covered) return;
            tag.hidden = covered;
            tag.sign.SetActive(!covered);
        }

        /// <summary>The dark backing sprite ("Back") of a pad sign, which spans the whole sign.</summary>
        static SpriteRenderer Back(GameObject sign) {
            if (sign == null) return null;
            Transform back = sign.transform.Find("Back");
            return back != null ? back.GetComponent<SpriteRenderer>() : null;
        }

        void OnDestroy() => Clear();

        /// <summary>
        /// Holds the nearest pad's open sign beside the pad, as the camera sees it: on the side away from the player, or
        /// from the preview when that stands right by the pad (a landmark's), and then above the preview's top.
        /// </summary>
        void PlaceSign(Slot slot, Transform player) {
            Camera view = Camera.main;
            if (view == null || slot.view.fullSign == null) return;
            Vector3 right = Flat(view.transform.right).normalized;
            float height = signHeight;
            Vector3 avoid = player.position;
            if (slot.ghostBounds.size != Vector3.zero
                && Flat(slot.ghostBounds.center - slot.pad.position).magnitude < signSideOffset + slot.ghostBounds.extents.magnitude) {
                avoid = slot.ghostBounds.center;
                height = Mathf.Max(height, slot.ghostBounds.max.y - slot.pad.position.y + signGhostClearance);
            }
            float across = Vector3.Dot(Flat(slot.pad.position - avoid), right);
            if (Mathf.Abs(across) > signSwapMargin) slot.signSide = Mathf.Sign(across);
            Place(slot, view, height, right, slot.signSide, 1f);
            // Seen from behind the player, both sides are about equally far from them and the card can land on their
            // head (or, up close, under a HUD panel). Then try the other side, then each side a little further out, and only as a last resort lift the
            // card over them (a lifted card drifts away from its pad on screen).
            if (!Blocked(slot, view, player)) return;
            foreach (float reach in SignReaches)
                for (int flip = 0; flip < 2; flip++) {
                    float side = flip == 0 ? slot.signSide : -slot.signSide;
                    if (reach == 1f && flip == 0) continue;
                    Place(slot, view, height, right, side, reach);
                    if (Blocked(slot, view, player)) continue;
                    slot.signSide = side;
                    return;
                }
            // Enough steps to lift the card's bottom past the top of the tallest body.
            int steps = Mathf.CeilToInt(PlayerTop(player) / SignLiftStep);
            for (int step = 1; step <= steps; step++) {
                Place(slot, view, height + step * SignLiftStep, right, slot.signSide, 1f);
                if (!Blocked(slot, view, player)) return;
            }
            // Nowhere is clear (a pad right at the screen's edge): keep the card by its pad and slide it on screen.
            Place(slot, view, height, right, slot.signSide, 1f);
            SlideOnScreen(slot, view);
        }

        /// <summary>Moves the open sign across the view until it fits whole inside the screen's safe area.</summary>
        void SlideOnScreen(Slot slot, Camera view) {
            if (hud == null || !TY_HudMask.ScreenRect(view, slot.signBack, out Rect rect) || rect.width <= 0f) return;
            Vector2 pixels = hud.IntoScreen(rect);
            if (pixels == Vector2.zero) return;
            float metresPerPixel = TY_HudMask.WorldSize(slot.signBack).x / rect.width;
            slot.view.fullSign.transform.position += (view.transform.right * pixels.x + view.transform.up * pixels.y) * metresPerPixel;
        }

        void Place(Slot slot, Camera view, float height, Vector3 right, float side, float reach) {
            Transform sign = slot.view.fullSign.transform;
            sign.position = slot.pad.position + Vector3.up * height + right * (side * signSideOffset * reach);
            float grow = Mathf.Clamp(Vector3.Distance(view.transform.position, sign.position) / signScaleDistance, 1f, signMaxScale);
            sign.localScale = slot.signScale * grow;
            // Up close the card stays a readable size, not a third of the screen.
            float tallest = signMaxScreenShare * Screen.height;
            if (TY_HudMask.ScreenRect(view, slot.signBack, out Rect rect) && rect.height > tallest)
                sign.localScale *= tallest / rect.height;
        }

        /// <summary>Grows the pad's small price tag with camera distance (past <see cref="tagScaleDistance"/>), so it stays readable.</summary>
        void ScaleTag(Slot slot, Camera view) {
            if (slot.view.compactSign == null) return;
            Transform tag = slot.view.compactSign.transform;
            float grow = Mathf.Clamp(Vector3.Distance(view.transform.position, tag.position) / tagScaleDistance, 1f, tagMaxScale);
            tag.localScale = slot.tagScale * grow;
        }

        /// <summary>How far out (times <see cref="signSideOffset"/>) the card may move sideways to clear the player before it lifts.</summary>
        static readonly float[] SignReaches = { 1f, 1.5f, 2f };
        const float SignLiftStep = 0.5f;

        /// <summary>The player's body: its collider (the robot stands far taller than a person), else a <see cref="playerHeight"/> box.</summary>
        Bounds PlayerBody(Transform player) {
            CharacterMovement movement = CharacterMovement.Local;
            return movement != null && movement.BodyCollider != null
                ? movement.BodyCollider.bounds
                : new Bounds(player.position + Vector3.up * (playerHeight * 0.5f), new Vector3(1f, playerHeight, 1f));
        }

        float PlayerTop(Transform player) => PlayerBody(player).max.y - player.position.y;

        /// <summary>The open sign lands on the player's body or under a HUD panel (both hide it), or runs off the screen.</summary>
        bool Blocked(Slot slot, Camera view, Transform player) =>
            CoversPlayer(slot, view, player)
            || (hud != null && TY_HudMask.ScreenRect(view, slot.signBack, out Rect sign) && (hud.Covers(sign) || hud.LeavesScreen(sign)));

        /// <summary>Whether the open sign of <paramref name="slot"/> sits over the player's body on screen.</summary>
        bool CoversPlayer(Slot slot, Camera view, Transform player) {
            if (!TY_HudMask.ScreenRect(view, slot.signBack, out Rect sign)) return false;
            Bounds body = PlayerBody(player);
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int corner = 0; corner < 8; corner++) {
                Vector3 point = new(
                    (corner & 1) == 0 ? body.min.x : body.max.x,
                    (corner & 2) == 0 ? body.min.y : body.max.y,
                    (corner & 4) == 0 ? body.min.z : body.max.z);
                Vector3 screen = view.WorldToScreenPoint(point);
                if (screen.z <= 0f) return false;
                xMin = Mathf.Min(xMin, screen.x); xMax = Mathf.Max(xMax, screen.x);
                yMin = Mathf.Min(yMin, screen.y); yMax = Mathf.Max(yMax, screen.y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax).Overlaps(sign);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static Bounds WorldBounds(GameObject root) {
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>()) {
                if (!renderer.enabled) continue;
                if (any) bounds.Encapsulate(renderer.bounds); else { bounds = renderer.bounds; any = true; }
            }
            return bounds;
        }

        static void Clear(Slot slot) {
            if (slot.ghost != null) Destroy(slot.ghost);
            if (slot.material != null) Destroy(slot.material);
            if (slot.view != null) {
                slot.view.SetNear(false);
                slot.view.SetTagCovered(false);
                if (slot.view.compactSign != null) slot.view.compactSign.transform.localScale = slot.tagScale;
            }
            slot.view = null;
            slot.signBack = null;
            slot.tagBack = null;
            slot.ghost = null;
            slot.noPreview = false;
            slot.ghostBounds = default;
            slot.material = null;
            slot.item = -1;
        }

        /// <summary>Turns a built item into a see-through copy: one material, no lights, signs, labels or shadows.</summary>
        static void Hologram(GameObject ghost, Material material) {
            foreach (Light light in ghost.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (TMP_Text label in ghost.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
            foreach (SpriteRenderer sign in ghost.GetComponentsInChildren<SpriteRenderer>(true)) sign.gameObject.SetActive(false);
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>(true)) {
                if (renderer is ParticleSystemRenderer) { renderer.enabled = false; continue; }
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
        }
    }
}
