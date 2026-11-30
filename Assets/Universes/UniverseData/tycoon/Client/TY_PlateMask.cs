using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Hides the plated world labels of built items (a dropper's "$4/s", an upgrader's "x1.5", a landmark's name) while
    /// they would show behind or between the HUD's panels, so no plate draws half under the leaderboard or the wallet, and
    /// while a nearer plate already shows on the same spot of the screen (a far plate, such as the plaza board, never
    /// draws through a dropper's rate).
    /// A plate is a "Sign" with a "Back" sprite (see TY_Authoring.DarkSign); the pads' own tags are handled by
    /// <see cref="TY_BuildPreview"/>.
    /// </summary>
    public sealed class TY_PlateMask : MonoBehaviour {
        [Tooltip("Seconds between checks of every plate against the HUD (plates move only with the camera).")]
        [SerializeField, Min(0.02f)] float checkSeconds = 0.1f;
        [Tooltip("Screen pixels kept clear around a shown plate before a farther plate counts as overlapping it.")]
        [SerializeField, Min(0f)] float gapPixels = 4f;

        sealed class Plate {
            public GameObject owner;
            public SpriteRenderer back;
            public Renderer[] renderers;
            public bool hidden;
            public bool onScreen;
            public Rect rect;
            public float distance;
            /// <summary>Centre of the item's body (everything but its plate), for the test that hides a plate whose machine is out of sight.</summary>
            public Vector3 body;
        }

        readonly List<Plate> plates = new();
        readonly List<Plate> byDistance = new();
        readonly List<Rect> shown = new();
        readonly List<float> shownDistance = new();
        TY_HudMask hud;
        float checkAt;

        public void Setup(TY_HudMask hudMask) => hud = hudMask;

        /// <summary>Starts watching the plates of a built item (it is dropped by itself once destroyed).</summary>
        public void Track(GameObject item) {
            foreach (Transform child in item.GetComponentsInChildren<Transform>(true)) {
                if (child.name != "Sign") continue;
                Transform back = child.Find("Back");
                if (back == null || !back.TryGetComponent(out SpriteRenderer sprite)) continue;
                plates.Add(new Plate { owner = item, back = sprite, renderers = child.GetComponentsInChildren<Renderer>(true), body = BodyCentre(item, child) });
            }
        }

        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>
        /// Whether the plate's machine is out of sight: off screen, under a HUD panel, or behind a wall or other scenery. A plate floating over a
        /// wall with its machine hidden behind it read as a stray label. Other machines in front do not count (a
        /// dropper behind its neighbour keeps its rate), nor do characters.
        /// </summary>
        bool BodyHidden(Camera view, Plate plate) {
            if (view == null) return false;
            // Its machine past the screen's edge: the plate alone over a wall read as a stray label too.
            Vector3 onScreen = view.WorldToViewportPoint(plate.body);
            if (onScreen.z <= 0f || onScreen.x < 0f || onScreen.x > 1f || onScreen.y < 0f || onScreen.y > 1f) return true;
            // ...or under a HUD panel (the wallet), which hides the machine just the same.
            Vector3 point = view.ViewportToScreenPoint(onScreen);
            if (hud != null && hud.Covers(new Rect(point.x - 8f, point.y - 8f, 16f, 16f))) return true;
            Vector3 eye = view.transform.position;
            Vector3 toBody = plate.body - eye;
            float reach = toBody.magnitude;
            if (reach < 0.01f) return false;
            int count = Physics.RaycastNonAlloc(eye, toBody / reach, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                Collider hit = hits[i].collider;
                if (hit == null || hit.attachedRigidbody != null || IsMachine(hit.transform)) continue;
                return true;
            }
            return false;
        }

        bool IsMachine(Transform part) {
            foreach (Plate plate in plates)
                if (plate.owner != null && part.IsChildOf(plate.owner.transform)) return true;
            return false;
        }

        /// <summary>The centre of the bounds of <paramref name="item"/>'s renderers outside <paramref name="sign"/>.</summary>
        static Vector3 BodyCentre(GameObject item, Transform sign) {
            bool any = false;
            Bounds body = default;
            foreach (Renderer part in item.GetComponentsInChildren<Renderer>(true)) {
                if (part.transform.IsChildOf(sign)) continue;
                if (any) body.Encapsulate(part.bounds);
                else { body = part.bounds; any = true; }
            }
            return any ? body.center : item.transform.position;
        }

        readonly List<TMP_Text> labels = new();
        readonly List<bool> labelDimmed = new();

        /// <summary>
        /// Starts watching a large world label (a gate board's owner name) that gives way only to a reserved rect (a
        /// banner or a callout): it dims to <see cref="labelDimAlpha"/> while one shows over it, so its letters never
        /// compete with the big text, yet the board never reads as a blank sign.
        /// </summary>
        public void TrackLabel(TMP_Text label) {
            if (label == null) return;
            labels.Add(label);
            labelDimmed.Add(false);
        }

        void LateUpdate() {
            if (hud == null || Time.unscaledTime < checkAt) return;
            checkAt = Time.unscaledTime + checkSeconds;
            Camera view = Camera.main;
            byDistance.Clear();
            for (int i = plates.Count - 1; i >= 0; i--) {
                Plate plate = plates[i];
                if (plate.owner == null || plate.back == null) { plates.RemoveAt(i); continue; }
                plate.onScreen = view != null && TY_HudMask.ScreenRect(view, plate.back, out plate.rect);
                plate.distance = view != null ? Vector3.Distance(view.transform.position, plate.back.transform.position) : 0f;
                byDistance.Add(plate);
            }
            // Nearest first, so a plate gives way only to plates in front of it.
            byDistance.Sort((a, b) => a.distance.CompareTo(b.distance));
            shown.Clear();
            shownDistance.Clear();
            foreach (Plate plate in byDistance) {
                bool hide = plate.onScreen && (plate.rect.height < minPixelHeight || hud.Covers(plate.rect) || InReserved(plate.rect)
                    || Overlaps(plate.rect) || (blocked != null && blocked(view, plate.back.bounds, plate.owner.transform))
                    || BodyHidden(view, plate));
                if (plate.onScreen && !hide) {
                    shown.Add(Grow(plate.rect, gapPixels * 0.5f));
                    shownDistance.Add(plate.distance);
                }
                if (hide == plate.hidden) continue;
                plate.hidden = hide;
                foreach (Renderer renderer in plate.renderers)
                    if (renderer != null) renderer.enabled = !hide;
            }
            UpdateLabels(view);
        }

        void UpdateLabels(Camera view) {
            float now = Time.unscaledTime;
            reserved.RemoveAll(area => now >= area.until);
            for (int i = 0; i < labels.Count; i++) {
                TMP_Text label = labels[i];
                if (label == null) continue;
                bool dim = reserved.Count > 0 && view != null && BoundsRect(view, label.GetComponent<Renderer>().bounds, out Rect rect)
                    && InReserved(TY_HudMask.Grow(rect, labelClearance));
                if (dim == labelDimmed[i]) continue;
                labelDimmed[i] = dim;
                // Colour tags (the gold rebirth tag) ignore the label's alpha: while dimmed the whole name takes the
                // label's own colour, so no bright fragment stays lit behind the big text.
                label.overrideColorTags = dim;
                label.alpha = dim ? labelDimAlpha : 1f;
            }
        }

        [Tooltip("Screen pixels round a tracked label (TrackLabel) that also count as touching a reserved rect.")]
        [SerializeField, Min(0f)] float labelClearance = 24f;
        [Tooltip("Opacity of a tracked label while a banner or callout shows over it.")]
        [SerializeField, Range(0f, 1f)] float labelDimAlpha = 0.08f;

        /// <summary>The screen rect (pixels) of world bounds; false when any corner is behind the camera.</summary>
        static bool BoundsRect(Camera view, Bounds bounds, out Rect rect) {
            rect = default;
            Vector3 min = bounds.min, max = bounds.max;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int corner = 0; corner < 8; corner++) {
                Vector3 point = view.WorldToScreenPoint(new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z));
                if (point.z <= 0f) return false;
                xMin = Mathf.Min(xMin, point.x); yMin = Mathf.Min(yMin, point.y);
                xMax = Mathf.Max(xMax, point.x); yMax = Mathf.Max(yMax, point.y);
            }
            rect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        /// <summary>
        /// True when a shown plate nearer to the camera than <paramref name="distance"/> overlaps the screen rect: a
        /// pad's price tag behind the plaza board gives way to it instead of drawing through it.
        /// </summary>
        public bool CoveredByNearerPlate(Rect rect, float distance) {
            if (InReserved(rect)) return true;
            for (int i = 0; i < shown.Count; i++)
                if (shownDistance[i] < distance && shown[i].Overlaps(rect)) return true;
            return false;
        }

        [Tooltip("Plates drawn shorter than this on screen (pixels) hide: from across the map they were unreadable specks.")]
        [SerializeField, Min(0f)] float minPixelHeight = 16f;

        System.Func<Camera, Bounds, Transform, bool> blocked;

        /// <summary>
        /// The test that hides a plate a machine, wall or gate stands in front of (plates draw over their own machine,
        /// so without it a far plate showed through the gate board); its arguments are the camera, the plate's bounds and its owner.
        /// </summary>
        public void UseBlockedTest(System.Func<Camera, Bounds, Transform, bool> test) => blocked = test;

        readonly List<(Rect rect, float until)> reserved = new();

        /// <summary>
        /// Keeps a screen rect (pixels) clear of plates and tags for <paramref name="seconds"/>: a lucky callout's word
        /// reads whole instead of tangling with the "$/s" plates behind it.
        /// </summary>
        public void Reserve(Rect screenRect, float seconds) {
            reserved.Add((screenRect, Time.unscaledTime + seconds));
            checkAt = 0f;
        }

        bool InReserved(Rect rect) {
            float now = Time.unscaledTime;
            foreach ((Rect area, float until) in reserved)
                if (now < until && area.Overlaps(rect)) return true;
            return false;
        }

        bool Overlaps(Rect rect) {
            foreach (Rect other in shown)
                if (other.Overlaps(rect)) return true;
            return false;
        }

        static Rect Grow(Rect rect, float by) => new(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);
    }
}
