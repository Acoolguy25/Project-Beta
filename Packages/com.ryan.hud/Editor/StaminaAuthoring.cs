using System.Linq;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static RyanAssets.UI.Editor.UIKit;

namespace RyanAssets.Client.ClientUI.Editor {
    /// <summary>
    /// Restyles the shared stamina bar (<c>StaminaCanvas</c>) from the active <see cref="UITheme"/>: a short rounded
    /// track centred under the hotbar, filled in the theme's warning amber, instead of a raw yellow strip across
    /// the whole bottom edge. Menu: Ryan/UI/Rebuild Stamina Bar.
    /// <para>
    /// Rebuilt <b>in place</b>: <c>StaminaUI</c> references the fill (StaminaBar) and sets its right anchor to the
    /// stamina share, so the fill keeps its left anchor at 0 and only the track (Stamina) moves.
    /// </para>
    /// </summary>
    public static class StaminaAuthoring {
        public const string CanvasPath = "Packages/com.ryan.hud/Runtime/Client/ClientUI/Stamina/StaminaCanvas.prefab";

        /// <summary>Track size and its gap above the screen's bottom edge (below the hotbar's slots).</summary>
        const float TrackWidth = 320f;
        const float TrackHeight = 6f;
        const float BottomGap = 10f;
        const float TrackOpacity = 0.85f;

        [MenuItem("Ryan/UI/Rebuild Stamina Bar")]
        public static void Build() {
            UIThemeAssets.Ensure();
            GameObject root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try {
                Restyle(root);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Stamina bar rebuilt.");
        }

        static void Restyle(GameObject root) {
            Transform Find(string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

            var track = (RectTransform)Find("Stamina");
            track.anchorMin = track.anchorMax = track.pivot = new Vector2(0.5f, 0f);
            track.sizeDelta = new Vector2(TrackWidth, TrackHeight);
            track.anchoredPosition = new Vector2(0f, BottomGap);
            Image trackImage = track.GetComponent<Image>();
            Round(trackImage);
            trackImage.color = WithAlpha(Theme.surfaceRaised, TrackOpacity);

            Image fill = Find("StaminaBar").GetComponent<Image>();
            Round(fill);
            fill.color = Theme.warning;
        }

        static void Round(Image image) {
            image.sprite = Theme.roundedSprite;
            image.type = Image.Type.Sliced;
            // Fully round ends: the radius is half the track's height.
            image.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / (TrackHeight * 0.5f);
            image.raycastTarget = false;
            if (image.TryGetComponent(out UIThemeColor themeColor)) Object.DestroyImmediate(themeColor, true);
        }

        static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
    }
}
