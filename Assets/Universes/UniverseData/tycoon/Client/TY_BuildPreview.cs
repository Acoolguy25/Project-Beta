using RyanAssets.Characters.Client;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Shows what a buy pad would build: while the local player stands near one of their own pads (the nearest), a see-through
    /// copy of its item hovers on the spot where it will go, tinted in the lane's colour. Without it a pad is
    /// only a name and a price; with it the player sees the Office appear on the back lot before paying.
    /// It also opens the pad's sign from its small price tag into the full card at the same distance, and holds that
    /// card beside the pad on the side away from the player, scaled up with camera distance, so neither the player's
    /// body nor the preview ever covers it. Any other pad's price tag that the open card lands on folds away until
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

        [Header("Price tags")]
        [Tooltip("Camera distance (metres) up to which a pad's small price tag keeps its authored size; farther away it grows, so the price stays readable zoomed out.")]
        [SerializeField, Min(1f)] float tagScaleDistance = 22f;
        [Tooltip("Largest growth of a price tag over its authored size (reached at tagScaleDistance × this; the camera zooms out to about 45 m).")]
        [SerializeField, Min(1f)] float tagMaxScale = 2.8f;

        [Header("HUD")]
        [Tooltip("Extra room (pixels) around HUD panels within which price tags fold away, so none peeks out between two panels.")]
        [SerializeField, Min(0f)] float hudClearancePixels = 10f;
        [Tooltip("Seconds between re-reading where the HUD panels are (they move only when a panel opens, closes or fades).")]
        [SerializeField, Min(0.02f)] float hudRefreshSeconds = 0.2f;
        [Tooltip("HUD images smaller than this (pixels, either side) are icons inside panels and are skipped.")]
        [SerializeField, Min(0f)] float hudMinPanelPixels = 24f;
        [Tooltip("HUD images covering more than this share of the screen (dimmed backdrops) are skipped.")]
        [SerializeField, Range(0f, 1f)] float hudMaxScreenShare = 0.5f;

        sealed class Slot {
            public int item = -1;
            public Transform pad;
            public TY_ButtonView view;
            public Vector3 signScale, tagScale;
            public SpriteRenderer signBack, tagBack;
            public float signSide = 1f;
            public Bounds ghostBounds;
            public GameObject ghost;
            public Material material;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        const int GhostQueueLead = 10;

        Material template;
        Slot[] slots;
        bool cardsReadable;
        Canvas hudCanvas;
        Image[] hudImages;
        readonly List<Rect> hudRects = new();
        readonly Vector3[] corners = new Vector3[4];
        float hudReadAt = float.NegativeInfinity, hudScanAt = float.NegativeInfinity;
        const float HudRescanSeconds = 2f;

        public void Setup(Material ghostTemplate, int lanes) {
            template = ghostTemplate;
            slots = new Slot[lanes];
            for (int i = 0; i < lanes; i++) slots[i] = new Slot();
        }

        /// <summary>Folds price tags away where they would show behind or between the panels of <paramref name="hud"/>.</summary>
        public void SetHud(Canvas hud) {
            hudCanvas = hud;
            hudImages = null;
            hudReadAt = hudScanAt = float.NegativeInfinity;
        }

        /// <summary>
        /// Points lane <paramref name="lane"/>'s preview at <paramref name="item"/> (-1 for none) on the plot
        /// whose item root is <paramref name="itemRoot"/>, with <paramref name="pad"/> as the thing the player walks to.
        /// </summary>
        public void Set(int lane, int item, GameObject prefab, Transform itemRoot, Transform pad, Color tint) {
            if (slots == null) return;
            Slot slot = slots[lane];
            if (slot.item == item && slot.pad == pad && (item < 0 || slot.ghost != null)) return;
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
                && (view.transform.position - player.position).sqrMagnitude < reach * reach;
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
                color.a = 0.4f * pulse;
                slot.material.SetColor(BaseColor, color);
            }
            CoverTags(nearest);
        }

        /// <summary>Folds away every other pad's price tag that the open sign of <paramref name="open"/> (null: none) overlaps on screen.</summary>
        void CoverTags(Slot open) {
            Camera view = Camera.main;
            Rect sign = default;
            bool hasSign = open != null && view != null && ScreenRect(view, open.signBack, out sign);
            if (hasSign) sign = Grow(sign, tagClearancePixels);
            ReadHud();
            foreach (Slot slot in slots) {
                if (slot.view == null || slot == open) continue;
                bool covered = false;
                if (view != null && ScreenRect(view, slot.tagBack, out Rect tag))
                    covered = (hasSign && tag.Overlaps(sign)) || UnderHud(tag);
                slot.view.SetTagCovered(covered);
            }
        }

        bool UnderHud(Rect tag) {
            foreach (Rect panel in hudRects)
                if (panel.Overlaps(tag)) return true;
            return false;
        }

        /// <summary>Re-reads the screen boxes of the visible HUD panels, a few times a second.</summary>
        void ReadHud() {
            if (hudCanvas == null || Time.unscaledTime < hudReadAt) return;
            hudReadAt = Time.unscaledTime + hudRefreshSeconds;
            hudRects.Clear();
            // Panels made after SetHud (toasts, pop-ups) join the list on the next re-scan.
            if (hudImages == null || Time.unscaledTime >= hudScanAt) {
                hudImages = hudCanvas.GetComponentsInChildren<Image>(true);
                hudScanAt = Time.unscaledTime + HudRescanSeconds;
            }
            Camera canvasCamera = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hudCanvas.worldCamera;
            float maxArea = hudMaxScreenShare * Screen.width * Screen.height;
            foreach (Image image in hudImages) {
                if (image == null || !image.enabled || !image.gameObject.activeInHierarchy) continue;
                if (image.color.a * image.canvasRenderer.GetInheritedAlpha() < 0.2f) continue;
                image.rectTransform.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[2]);
                var rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
                if (rect.width < hudMinPanelPixels || rect.height < hudMinPanelPixels || rect.width * rect.height > maxArea) continue;
                hudRects.Add(Grow(rect, hudClearancePixels));
            }
        }

        /// <summary>
        /// Where a billboarded sprite sits on screen, worked out from its sprite size and the camera's axes, so it also
        /// works while the sprite is hidden.
        /// </summary>
        static bool ScreenRect(Camera view, SpriteRenderer back, out Rect rect) {
            rect = default;
            if (back == null || back.sprite == null) return false;
            Vector3 center = back.transform.position;
            Vector3 scale = back.transform.lossyScale;
            Vector3 extents = back.sprite.bounds.extents;
            Vector3 across = view.transform.right * (extents.x * Mathf.Abs(scale.x));
            Vector3 up = view.transform.up * (extents.y * Mathf.Abs(scale.y));
            Vector3 a = view.WorldToScreenPoint(center - across - up);
            Vector3 b = view.WorldToScreenPoint(center + across + up);
            if (a.z <= 0f || b.z <= 0f) return false;
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        static Rect Grow(Rect rect, float by) => Rect.MinMaxRect(rect.xMin - by, rect.yMin - by, rect.xMax + by, rect.yMax + by);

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
        }

        void Place(Slot slot, Camera view, float height, Vector3 right, float side, float reach) {
            Transform sign = slot.view.fullSign.transform;
            sign.position = slot.pad.position + Vector3.up * height + right * (side * signSideOffset * reach);
            float grow = Mathf.Clamp(Vector3.Distance(view.transform.position, sign.position) / signScaleDistance, 1f, signMaxScale);
            sign.localScale = slot.signScale * grow;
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

        /// <summary>Whether the open sign of <paramref name="slot"/> sits over the player's body on screen.</summary>
        /// <summary>The open sign lands on the player's body or under a HUD panel (both hide it), on screen.</summary>
        bool Blocked(Slot slot, Camera view, Transform player) =>
            CoversPlayer(slot, view, player) || (ScreenRect(view, slot.signBack, out Rect sign) && UnderHud(sign));

        bool CoversPlayer(Slot slot, Camera view, Transform player) {
            if (!ScreenRect(view, slot.signBack, out Rect sign)) return false;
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
