using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Where the on-screen UI panels sit, so world signs (pad cards, price tags, item plates) can stay out from under
    /// them, and where a world sign sits on screen. Every screen-space canvas counts: the tycoon HUD and the shared kits'
    /// own (the player list, the shop). The panel boxes are re-read a few times a second; callers share one mask, so
    /// the UI is scanned once however many signs ask.
    /// </summary>
    [Serializable]
    public sealed class TY_HudMask {
        [Tooltip("Extra room (pixels) around HUD panels within which world signs count as covered, so none peeks out between two panels.")]
        [Min(0f)] public float clearancePixels = 10f;
        [Tooltip("Seconds between re-reading where the HUD panels are (they move only when a panel opens, closes or fades).")]
        [Min(0.02f)] public float refreshSeconds = 0.2f;
        [Tooltip("HUD images smaller than this (pixels, either side) are icons inside panels and are skipped.")]
        [Min(0f)] public float minPanelPixels = 24f;
        [Tooltip("HUD images covering more than this share of the screen (dimmed backdrops) are skipped.")]
        [Range(0f, 1f)] public float maxScreenShare = 0.5f;
        [Tooltip("Room (pixels) a world sign keeps from the screen's edges.")]
        [Min(0f)] public float screenMarginPixels = 12f;

        const float RescanSeconds = 2f;

        readonly List<Image> images = new();
        readonly List<Image> canvasImages = new();
        readonly List<Rect> panels = new();
        readonly Vector3[] corners = new Vector3[4];
        float readAt = float.NegativeInfinity, scanAt = float.NegativeInfinity;

        /// <summary>Whether <paramref name="rect"/> (screen pixels) overlaps a visible HUD panel.</summary>
        public bool Covers(Rect rect) {
            Read();
            foreach (Rect panel in panels)
                if (panel.Overlaps(rect)) return true;
            return false;
        }

        /// <summary>The screen, inset by <see cref="screenMarginPixels"/>: where a world sign must fit whole.</summary>
        public Rect SafeScreen {
            get {
                Rect safe = Screen.safeArea;
                return Rect.MinMaxRect(safe.xMin + screenMarginPixels, safe.yMin + screenMarginPixels, safe.xMax - screenMarginPixels, safe.yMax - screenMarginPixels);
            }
        }

        /// <summary>Whether <paramref name="rect"/> (screen pixels) runs past the edge of <see cref="SafeScreen"/>.</summary>
        public bool LeavesScreen(Rect rect) {
            Rect safe = SafeScreen;
            return rect.xMin < safe.xMin || rect.yMin < safe.yMin || rect.xMax > safe.xMax || rect.yMax > safe.yMax;
        }

        /// <summary>The pixels to move <paramref name="rect"/> by so it fits inside <see cref="SafeScreen"/> (zero when it does).</summary>
        public Vector2 IntoScreen(Rect rect) {
            Rect safe = SafeScreen;
            return new Vector2(Shift(rect.xMin, rect.xMax, safe.xMin, safe.xMax), Shift(rect.yMin, rect.yMax, safe.yMin, safe.yMax));
        }

        static float Shift(float min, float max, float lo, float hi) =>
            max - min > hi - lo ? (lo + hi - min - max) * 0.5f : min < lo ? lo - min : max > hi ? hi - max : 0f;

        /// <summary>
        /// Where a billboarded sprite sits on screen, worked out from its sprite size and the camera's axes, so it also
        /// works while the sprite is hidden. False when it is behind the camera.
        /// </summary>
        public static bool ScreenRect(Camera view, SpriteRenderer back, out Rect rect) {
            rect = default;
            if (view == null || back == null || back.sprite == null) return false;
            Vector3 center = back.transform.position;
            Vector2 half = WorldSize(back) * 0.5f;
            Vector3 across = view.transform.right * half.x;
            Vector3 up = view.transform.up * half.y;
            Vector3 a = view.WorldToScreenPoint(center - across - up);
            Vector3 b = view.WorldToScreenPoint(center + across + up);
            if (a.z <= 0f || b.z <= 0f) return false;
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        /// <summary>
        /// A sprite's drawn width and height in metres: its sliced size when 9-sliced (sign panels), else its
        /// sprite bounds, times the world scale either way.
        /// </summary>
        public static Vector2 WorldSize(SpriteRenderer sprite) {
            Vector2 local = sprite.drawMode == SpriteDrawMode.Simple ? (Vector2)sprite.sprite.bounds.size : sprite.size;
            Vector3 scale = sprite.transform.lossyScale;
            return new Vector2(local.x * Mathf.Abs(scale.x), local.y * Mathf.Abs(scale.y));
        }

        public static Rect Grow(Rect rect, float by) => Rect.MinMaxRect(rect.xMin - by, rect.yMin - by, rect.xMax + by, rect.yMax + by);

        /// <summary>Re-reads the screen boxes of the visible HUD panels, at most every <see cref="refreshSeconds"/>.</summary>
        void Read() {
            if (Time.unscaledTime < readAt) return;
            readAt = Time.unscaledTime + refreshSeconds;
            panels.Clear();
            // Canvases and panels made since (toasts, pop-ups, a kit's window) join the list on the next re-scan.
            if (Time.unscaledTime >= scanAt) Scan();
            float maxArea = maxScreenShare * Screen.width * Screen.height;
            foreach (Image image in images) {
                if (image == null || !image.enabled || !image.gameObject.activeInHierarchy) continue;
                Canvas canvas = image.canvas;
                if (canvas == null) continue;
                Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
                if (image.color.a * image.canvasRenderer.GetInheritedAlpha() < 0.2f) continue;
                image.rectTransform.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[2]);
                var rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
                if (rect.width < minPanelPixels || rect.height < minPanelPixels || rect.width * rect.height > maxArea) continue;
                panels.Add(Grow(rect, clearancePixels));
            }
        }

        /// <summary>Collects the images of every screen-space canvas (world-space ones are signs in the world, not UI).</summary>
        void Scan() {
            scanAt = Time.unscaledTime + RescanSeconds;
            images.Clear();
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                canvas.GetComponentsInChildren(true, canvasImages);
                images.AddRange(canvasImages);
            }
        }
    }
}
