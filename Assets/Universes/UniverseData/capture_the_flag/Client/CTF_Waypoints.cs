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
        [Tooltip("Share of the screen (width, height, 0-1) round the centre the killer's skull keeps out of while you are dead " +
                 "(it moves to the nearer side edge): the death camera frames your body there. (0, 0) turns it off.")]
        public Vector2 bodyZone = new(0.3f, 0.7f);
        [Tooltip("Bottom, as a share of the screen height: above the objective, team card and toolbar.")]
        [Range(0f, 0.4f)] public float bottomMargin = 0.24f;
        [Tooltip("Hide a marker when you are closer than this to its target (it is right in front of you).")]
        [Min(0f)] public float hideWithin = 10f;

        [Header("Feeds kept clear")]
        [Tooltip("HUD rectangles markers never sit on (the kill feed and flag toasts on the right edge): a marker that would " +
                 "land on one moves sideways, just left of the shown rows.")]
        public RectTransform[] keepClear = new RectTransform[0];
        [Tooltip("Extra gap around those rectangles, in pixels (about half a marker).")]
        [Min(0f)] public float keepClearPadding = 28f;
        [Tooltip("Half a marker's width with its distance label, in pixels: a marker moved off a feed is centred this far left " +
                 "of the padded rows, so its edge (not its centre) clears them.")]
        [Min(0f)] public float markerHalfWidth = 40f;

        [Header("Crosshair clearance")]
        [Tooltip("Within this distance of the screen centre (share of the screen height) a marker fades so the crosshair stays readable.")]
        [Range(0f, 0.5f)] public float centreClear = 0.12f;
        [Tooltip("Marker opacity right on the crosshair.")]
        [Range(0f, 1f)] public float centreAlpha = 0.2f;

        [Header("Stacking")]
        [Tooltip("Two markers closer than this (pixels) are pulled apart, so both icons and distances read (carrying " +
                 "while your flag was taken stacked two on one spot).")]
        [Min(0f)] public float stackGap = 64f;

        Camera cam;
        readonly Vector3[] corners = new Vector3[4];
        readonly Vector2[] placed = new Vector2[4];
        int placedCount, placedFrame = -1;

        /// <summary>
        /// A flag's marker. <paramref name="onScreenHideWithin"/> (metres, 0 = never) drops it while the target is on screen
        /// and that close: for a carried flag, whose carrier's name chip already marks it (the two overlapped).
        /// </summary>
        public void SetFlag(int index, bool show, Vector3 target, Sprite icon, Color color, float onScreenHideWithin = 0f) =>
            Place(flagMarkers[index], show, target, icon, color, default, onScreenHideWithin);

        public void SetHome(bool show, Vector3 target, Sprite icon, Color color) =>
            Place(homeMarker, show, target, icon, color);

        /// <summary>
        /// The skull over whoever eliminated you. Only shown while you are dead, when the death camera frames your body in
        /// the middle of the screen, so a marker that would land inside <see cref="bodyZone"/> moves out to the nearer side edge.
        /// </summary>
        public void SetKiller(bool show, Vector3 target, Sprite icon, Color color) {
            if (killerMarker != null) Place(killerMarker, show, target, icon, color, bodyZone);
        }

        void Place(CTF_WaypointMarker marker, bool show, Vector3 target, Sprite icon, Color color, Vector2 avoidCentre = default, float onScreenHideWithin = 0f) {
            // The player switches between camera modes, each its own Camera: follow the live one.
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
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
                // The arrow sprite points up.
                arrowDegrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            }
            if (!offScreen && metres < onScreenHideWithin) {
                marker.Hide();
                return;
            }
            if (avoidCentre != Vector2.zero
                && Mathf.Abs(point.x - w * 0.5f) < w * avoidCentre.x * 0.5f && Mathf.Abs(point.y - h * 0.5f) < h * avoidCentre.y * 0.5f) {
                // Out to the nearer side edge, pointing that way: the marker stays, off the body in the middle.
                bool left = point.x < w * 0.5f;
                point.x = left ? inner.xMin : inner.xMax;
                offScreen = true;
                arrowDegrees = left ? 90f : -90f;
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
