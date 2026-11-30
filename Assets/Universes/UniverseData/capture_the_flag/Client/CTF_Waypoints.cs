using RyanAssets.Characters.Client;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Keeps the flag (and, while you carry, home) markers over their targets, clamped to the screen
    /// edge with an arrow when the target is behind you or off screen. Told what to show by
    /// <see cref="CTF_ClientController"/>; this only does the screen maths.
    /// </summary>
    public sealed class CTF_Waypoints : MonoBehaviour {
        [Tooltip("Full-screen rect the markers live in.")]
        public RectTransform area;
        [Tooltip("Index 0 red flag, 1 blue flag.")]
        public CTF_WaypointMarker[] flagMarkers = new CTF_WaypointMarker[2];
        public CTF_WaypointMarker homeMarker;
        [Tooltip("Over whoever just eliminated you, until you are back (see CTF_CombatFeedback).")]
        public CTF_WaypointMarker killerMarker;
        [Tooltip("Metres above the target the marker points at (the robot is about 5.6 m tall).")]
        [Min(0f)] public float heightOffset = 6f;
        [Header("Safe area (share of the screen kept clear for the HUD)")]
        [Tooltip("Left and right, as a share of the screen width.")]
        [Range(0f, 0.4f)] public float sideMargin = 0.06f;
        [Tooltip("Top, as a share of the screen height: below the scoreboard and flag chips.")]
        [Range(0f, 0.4f)] public float topMargin = 0.27f;
        [Tooltip("Bottom, as a share of the screen height: above the objective, team card and toolbar.")]
        [Range(0f, 0.4f)] public float bottomMargin = 0.24f;
        [Tooltip("Hide a marker when you are closer than this to its target (it is right in front of you).")]
        [Min(0f)] public float hideWithin = 10f;

        [Header("Killer marker")]
        [Tooltip("Box round the screen centre (share of the width and height, 0-1) where the death camera frames your body. " +
                 "The killer's skull never sits inside it: on screen there, it moves to the nearer side edge and points back " +
                 "at the killer. (0, 0) turns this off.")]
        public Vector2 bodyZone = new(0.3f, 0.7f);

        [Header("Feeds kept clear")]
        [Tooltip("HUD rectangles markers never sit on (the kill feed and flag toasts on the right edge): a marker that would " +
                 "land on one moves sideways, just left of the shown rows.")]
        public RectTransform[] keepClear = new RectTransform[0];
        [Tooltip("Extra gap around those rectangles, in pixels (about half a marker).")]
        [Min(0f)] public float keepClearPadding = 28f;
        [Tooltip("Half a marker's width with its distance label, in pixels: a marker moved off a feed is centred this far left " +
                 "of the padded rows, so its edge (not its centre) clears them.")]
        [Min(0f)] public float markerHalfWidth = 40f;
        [Tooltip("How far (pixels) a marker reaches below its centre with the distance pill, and above it with the arrow: " +
                 "a feed row that close above or below counts as under the marker.")]
        [Min(0f)] public float markerHalfHeight = 36f;

        [Header("Crosshair clearance")]
        [Tooltip("Within this distance of the screen centre (share of the screen height) a marker fades so the crosshair stays readable.")]
        [Range(0f, 0.5f)] public float centreClear = 0.12f;
        [Tooltip("Marker opacity right on the crosshair.")]
        [Range(0f, 1f)] public float centreAlpha = 0.2f;

        [Header("Stacking")]
        [Tooltip("Two markers closer than this (pixels) are pulled apart, so both icons and distances read (e.g. home " +
                 "and your taken flag while you carry).")]
        [Min(0f)] public float stackGap = 64f;

        Camera cam;
        int camFrame = -1;
        Camera[] cameras = new Camera[8];
        readonly Vector3[] corners = new Vector3[4];
        readonly Vector2[] placed = new Vector2[4];
        int placedCount, placedFrame = -1;

        /// <summary>
        /// A flag's marker. With <paramref name="coveredByNameTag"/> it is dropped while the target is on screen: a carried
        /// flag whose carrier's name is drawn already has a label there, and the two would stack. Off screen it stays, as
        /// the edge arrow.
        /// </summary>
        public void SetFlag(int index, bool show, Vector3 target, Sprite icon, Color color, bool coveredByNameTag) =>
            Place(flagMarkers[index], show, target, icon, color, Vector2.zero, coveredByNameTag);

        public void SetHome(bool show, Vector3 target, Sprite icon, Color color) =>
            Place(homeMarker, show, target, icon, color, Vector2.zero, false);

        /// <summary>
        /// The skull over whoever eliminated you. Only shown while you are dead, when the death camera frames your body in
        /// the middle of the screen, so a marker that would land inside <see cref="bodyZone"/> moves out to the nearer side edge.
        /// </summary>
        public void SetKiller(bool show, Vector3 target, Sprite icon, Color color) {
            if (killerMarker != null) Place(killerMarker, show, target, icon, color, bodyZone, false);
        }

        /// <summary>
        /// Whether <paramref name="point"/> (pixels) lies inside the box of <paramref name="zone"/> (share of the width and
        /// height) centred on a <paramref name="screen"/>-sized view. A zero-sized zone holds nothing.
        /// </summary>
        public static bool InCentreZone(Vector2 point, Vector2 screen, Vector2 zone) =>
            zone.x > 0f && zone.y > 0f
            && Mathf.Abs(point.x - screen.x * 0.5f) < screen.x * zone.x * 0.5f
            && Mathf.Abs(point.y - screen.y * 0.5f) < screen.y * zone.y * 0.5f;

        /// <summary>Rotation (degrees, counter-clockwise) that turns the arrow sprite, which points up, along <paramref name="direction"/>.</summary>
        public static float ArrowDegrees(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;

        /// <summary>
        /// Puts <paramref name="marker"/> over <paramref name="target"/>, or on the safe-area edge with an arrow when it is off
        /// screen. An on-screen marker inside <paramref name="avoidCentre"/> (see <see cref="InCentreZone"/>) moves to the nearer
        /// side edge, its arrow pointing back in at the target; <paramref name="hideOnScreen"/> drops it while on screen.
        /// </summary>
        void Place(CTF_WaypointMarker marker, bool show, Vector3 target, Sprite icon, Color color, Vector2 avoidCentre, bool hideOnScreen) {
            if (camFrame != Time.frameCount) {
                camFrame = Time.frameCount;
                cam = ViewCamera();
            }
            if (!show || cam == null) {
                marker.Hide();
                return;
            }
            Vector3 from = LocalPlayer.Character != null ? LocalPlayer.Character.transform.position : cam.transform.position;
            float metres = Vector3.Distance(from, target);
            if (metres < hideWithin) {
                marker.Hide();
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(target + Vector3.up * heightOffset);
            bool behind = screen.z < 0f;
            // Behind the camera the projection mirrors through the centre; flip it back.
            if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);
            Vector2 point = screen;
            float w = Screen.width, h = Screen.height;
            Rect inner = Rect.MinMaxRect(w * sideMargin, h * bottomMargin, w * (1f - sideMargin), h * (1f - topMargin));
            bool offScreen = behind || !inner.Contains(point);
            if (offScreen && !behind && InView(target, w, h)) {
                // The target itself is in view and only its marker's spot (above it) falls outside the safe area, e.g. up
                // under the scoreboard: pull the marker into the safe area right over it, with no arrow.
                point = new Vector2(Mathf.Clamp(point.x, inner.xMin, inner.xMax), Mathf.Clamp(point.y, inner.yMin, inner.yMax));
                offScreen = false;
            }
            float arrowDegrees = 0f;
            if (offScreen) {
                Vector2 centre = inner.center;
                Vector2 direction = point - centre;
                // A target behind you sits on the left or right edge (turn that way), never under the HUD.
                if (behind) direction = new Vector2(direction.x >= 0f ? 1f : -1f, 0f);
                // Scale the direction until it touches the safe rectangle.
                float scaleX = Mathf.Abs(direction.x) > 0.001f ? (inner.width * 0.5f) / Mathf.Abs(direction.x) : float.PositiveInfinity;
                float scaleY = Mathf.Abs(direction.y) > 0.001f ? (inner.height * 0.5f) / Mathf.Abs(direction.y) : float.PositiveInfinity;
                point = centre + direction * Mathf.Min(scaleX, scaleY);
                arrowDegrees = ArrowDegrees(direction);
            }
            if (!offScreen && hideOnScreen) {
                marker.Hide();
                return;
            }
            if (InCentreZone(point, new Vector2(w, h), avoidCentre)) {
                if (offScreen) {
                    // Already an edge arrow (the top edge crosses the zone): slide along the edge out of the zone, keeping its aim.
                    float half = w * avoidCentre.x * 0.5f + markerHalfWidth;
                    point.x = point.x < w * 0.5f ? w * 0.5f - half : w * 0.5f + half;
                } else {
                    // Out to the nearer side edge, its arrow pointing back in at the target: the marker stays readable, off
                    // the body in the middle.
                    Vector2 onTarget = point;
                    point.x = point.x < w * 0.5f ? inner.xMin : inner.xMax;
                    offScreen = true;
                    arrowDegrees = ArrowDegrees(onTarget - point);
                }
            }
            point = KeepClear(point, inner);
            // Unstacking moves a marker up or down, which can land it back on a feed: clear it again after.
            point = KeepClear(Unstack(point, inner), inner);
            float alpha = 1f;
            if (!offScreen && centreClear > 0f) {
                float fromCentre = Vector2.Distance(point, new Vector2(w * 0.5f, h * 0.5f)) / (h * centreClear);
                alpha = Mathf.Lerp(centreAlpha, 1f, Mathf.Clamp01(fromCentre * fromCentre));
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, point, null, out Vector2 local);
            marker.Show(local, offScreen, arrowDegrees, Mathf.RoundToInt(metres), icon, color, alpha);
        }

        /// <summary>
        /// The camera whose picture is on screen: the enabled one with the highest depth that draws to the display. The
        /// player's camera modes (play, death, results) are separate Cameras, so markers follow whichever is shown.
        /// </summary>
        Camera ViewCamera() {
            if (cameras.Length < Camera.allCamerasCount) cameras = new Camera[Camera.allCamerasCount * 2];
            int count = Camera.GetAllCameras(cameras);
            Camera best = null;
            for (int i = 0; i < count; i++) {
                Camera c = cameras[i];
                if (c.targetTexture != null || !c.isActiveAndEnabled) continue;
                if (best == null || c.depth > best.depth) best = c;
            }
            return best != null ? best : Camera.main;
        }

        /// <summary>Whether <paramref name="target"/> (world) is in front of the camera and inside a <paramref name="w"/> x <paramref name="h"/> view.</summary>
        bool InView(Vector3 target, float w, float h) {
            Vector3 p = cam.WorldToScreenPoint(target);
            return p.z > 0f && p.x >= 0f && p.x <= w && p.y >= 0f && p.y <= h;
        }

        /// <summary>Moves <paramref name="point"/> off the markers already placed this frame: down (or up at the bottom edge) by <see cref="stackGap"/>.</summary>
        Vector2 Unstack(Vector2 point, Rect inner) {
            if (placedFrame != Time.frameCount) {
                placedFrame = Time.frameCount;
                placedCount = 0;
            }
            for (int pass = 0; pass < placed.Length; pass++) {
                bool moved = false;
                for (int i = 0; i < placedCount; i++) {
                    if ((placed[i] - point).sqrMagnitude >= stackGap * stackGap) continue;
                    point.y = placed[i].y - stackGap >= inner.yMin ? placed[i].y - stackGap : placed[i].y + stackGap;
                    moved = true;
                }
                if (!moved) break;
            }
            if (placedCount < placed.Length) placed[placedCount++] = point;
            return point;
        }

        /// <summary>
        /// Moves <paramref name="point"/> (screen pixels) off any kept-clear feed: sideways, to just left of
        /// its shown rows, so a marker never lands on (or is pushed back between) stacked feed rows.
        /// </summary>
        Vector2 KeepClear(Vector2 point, Rect inner) {
            if (keepClear == null) return point;
            // Two passes: leaving one feed can land on the other (the flag toasts sit right above the kill feed).
            for (int pass = 0; pass < 2; pass++)
                foreach (var rect in keepClear) {
                    if (rect == null || !rect.gameObject.activeInHierarchy || !TryRowBounds(rect, out Rect r)) continue;
                    r = Rect.MinMaxRect(r.xMin - keepClearPadding, r.yMin - keepClearPadding, r.xMax + keepClearPadding, r.yMax + keepClearPadding);
                    // The marker's own width counts: a centre just outside the rows still drew it over them.
                    r.xMin -= markerHalfWidth;
                    r.yMin -= markerHalfHeight;
                    r.yMax += markerHalfHeight;
                    if (r.Contains(point)) point.x = Mathf.Max(inner.xMin, r.xMin);
                }
            return point;
        }

        /// <summary>
        /// Screen rectangle of a feed's shown rows (none shown: false). The feed's own rect is sized for
        /// four rows, so empty space under one toast would push markers aside for nothing.
        /// </summary>
        bool TryRowBounds(RectTransform feed, out Rect bounds) {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < feed.childCount; i++) {
                if (!(feed.GetChild(i) is RectTransform row) || !row.gameObject.activeInHierarchy) continue;
                // A row faded out (a toast on its way in or gone) covers nothing.
                if (row.TryGetComponent(out CanvasGroup rowGroup) && rowGroup.alpha <= 0.01f) continue;
                // The HUD canvas is screen-space overlay: world corners are screen pixels.
                row.GetWorldCorners(corners);
                xMin = Mathf.Min(xMin, corners[0].x);
                yMin = Mathf.Min(yMin, corners[0].y);
                xMax = Mathf.Max(xMax, corners[2].x);
                yMax = Mathf.Max(yMax, corners[2].y);
            }
            bounds = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return xMax > xMin;
        }
    }
}
