#if !UNITY_SERVER
using System.IO;
using RyanAssets.Shop;
using Universes.UniverseData.tycoon.Client;
using RyanAssets.Shop.Client;
using RyanAssets.Shop.Editor;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Editor {
    /// <summary>
    /// Puts the shared shop panel on the tycoon HUD. <see cref="TY_HudAuthoring"/> calls <see cref="AddTo"/> on a rebuild;
    /// the menu entry adds it to the existing prefab in place (a full HUD rebuild rewrites thousands of lines).
    /// </summary>
    public static class TY_ShopAuthoring {
        /// <summary>Where the shop's round button sits (bottom-left corner, above the goal and wallet stack).</summary>
        static readonly Vector2 ButtonAnchor = new(1f, 0f), ButtonOffset = new(-16f, 330f);

        /// <summary>The equipped skin or trail says so in words, not with a bare tick.</summary>
        static readonly ShopStyle Style = new() { wornLabel = "Equipped" };

        public static ShopPanel AddTo(RectTransform root, TY_Hud hud) {
            TY_BrickPictures.DrawAll();
            TY_TrailPictures.DrawAll();
            ShopPanel panel = ShopPanelAuthoring.AddTo(root, TY_Shop.Catalog, Style, TY_BrickPictures.Load);
            panel.SetOpenButtonPlacement(ButtonAnchor, ButtonOffset);
            hud.shopPanel = panel;
            return panel;
        }

        [MenuItem("Ryan/Tycoon/Add Shop To HUD")]
        public static void AddToExistingHud() {
            GameObject root = PrefabUtility.LoadPrefabContents(TY_HudAuthoring.PrefabPath);
            try {
                var hud = root.GetComponent<TY_Hud>();
                if (hud.shopPanel != null) { Debug.Log("[Tycoon] The HUD already has the shop."); return; }
                hud.retentionHud = root.GetComponentInChildren<RyanAssets.Retention.Client.RetentionHud>(true);
                AddTo((RectTransform)root.transform, hud);
                PrefabUtility.SaveAsPrefabAsset(root, TY_HudAuthoring.PrefabPath);
                Debug.Log("[Tycoon] Shop added to the HUD.");
            } finally {
                PrefabUnloadAndDestroy(root);
            }
        }

        /// <summary>
        /// Redraws every brick and trail picture and reloads the HUD shop's icons in place, after items were added to
        /// <see cref="TY_Cosmetics"/> or <see cref="TY_Abilities"/> (the cards are made from the catalog at runtime).
        /// </summary>
        [MenuItem("Ryan/Tycoon/Refresh Shop Items")]
        public static void RefreshShopItems() {
            TY_BrickPictures.DrawAll();
            TY_TrailPictures.DrawAll();
            AssetDatabase.Refresh();
            GameObject root = PrefabUtility.LoadPrefabContents(TY_HudAuthoring.PrefabPath);
            try {
                var hud = root.GetComponent<TY_Hud>();
                if (hud.shopPanel == null) throw new System.InvalidOperationException("The tycoon HUD has no shop: run Ryan/Tycoon/Add Shop To HUD.");
                ShopPanelAuthoring.RefreshIcons(hud.shopPanel.GetComponent<ShopIcons>(), TY_Shop.Catalog, TY_BrickPictures.Load);
                PrefabUtility.SaveAsPrefabAsset(root, TY_HudAuthoring.PrefabPath);
                Debug.Log("[Tycoon] Shop items refreshed.");
            } finally {
                PrefabUnloadAndDestroy(root);
            }
        }

        static void PrefabUnloadAndDestroy(GameObject root) => PrefabUtility.UnloadPrefabContents(root);

        /// <summary>Batchmode entry (-executeMethod).</summary>
        public static void AddToExistingHudBatch() => AddToExistingHud();
    }

    /// <summary>
    /// Draws each brick skin as a small picture for its shop card: a studded brick seen from above at an angle, in the
    /// skin's upgraded colour, filling the picture (a row of stage-colour dots under it read as meaningless). Drawn in 2D
    /// (no camera or scene), so the pictures come out the same on every rebuild.
    /// </summary>
    static class TY_BrickPictures {
        const string Folder = TY_Authoring.Root + "/UI/Pictures/Skins";
        const int Size = 160;
        /// <summary>Samples per pixel side, for smooth edges.</summary>
        const int Supersample = 3;

        /// <summary>The classic skin has no colour override: these are its authored stage materials (TY_Authoring oreMats).</summary>
        static readonly Color[] ClassicStages = {
            new(0.8f, 0.3f, 0.22f), new(1f, 0.55f, 0.15f), new(0.45f, 0.78f, 1f), new(1f, 0.8f, 0.2f),
        };

        static string PathOf(string icon) => $"{Folder}/{icon}.png";

        public static Sprite Load(string icon) => icon.StartsWith("picture_") ? AssetDatabase.LoadAssetAtPath<Sprite>(PathOf(icon)) : null;

        public static void DrawAll() {
            foreach (TY_BrickSkin skin in TY_Cosmetics.BrickSkins)
                Save(TY_Shop.PictureOf(skin), skin.stages.Length > 0 ? Draw(skin.stages, IsMultiColour(skin.stages)) : Draw(ClassicStages, false));
        }

        /// <summary>
        /// A skin whose stages are different hues (Neon, Prism), not shades of one: one body colour would hide what makes it
        /// special, so its studs show the stage colours instead.
        /// </summary>
        static bool IsMultiColour(Color[] stages) {
            var hues = new System.Collections.Generic.List<float>();
            foreach (Color c in stages) {
                Color.RGBToHSV(c, out float h, out float sat, out _);
                if (sat >= 0.25f) hues.Add(h); // whites and greys carry no hue
            }
            if (hues.Count < 2) return false;
            // Hue is a circle (red sits at both 0 and 1): the hues' spread is the circle minus its widest empty gap.
            hues.Sort();
            float widestGap = 1f - hues[^1] + hues[0];
            for (int i = 1; i < hues.Count; i++) widestGap = Mathf.Max(widestGap, hues[i] - hues[i - 1]);
            return 1f - widestGap > 0.3f;
        }

        /// <summary>Writes a shop picture (brick or trail) as a sprite in the pictures folder, where <see cref="Load"/> finds it.</summary>
        public static void Save(string icon, Texture2D picture) {
            Directory.CreateDirectory(Folder);
            string path = PathOf(icon);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        // Brick box in brick units (a 2x3-stud brick) and the picture's projection: x runs down-right, z down-left, y up,
        // so the faces at x = W and z = D face the viewer. Origin centres the brick (studs included) in the picture.
        const float W = 3f, D = 2f, H = 1.2f;
        static readonly Vector2 AxisX = new(0.866f, -0.5f), AxisZ = new(-0.866f, -0.5f);
        const float Scale = 30f;
        static readonly Vector2 Origin = new(Size * 0.5f - 0.433f * Scale, Size * 0.5f + 0.49f * Scale);

        static Vector2 P(float x, float y, float z) => Origin + (AxisX * x + AxisZ * z) * Scale + Vector2.up * (y * Scale);

        static Texture2D Draw(Color[] stages, bool studStages) {
            Color body = stages[Mathf.Min(1, stages.Length - 1)];
            var pixels = new Color[Size * Size];
            int n = Supersample * Supersample;
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++) {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < Supersample; sy++)
                        for (int sx = 0; sx < Supersample; sx++) {
                            var at = new Vector2(px + (sx + 0.5f) / Supersample, py + (sy + 0.5f) / Supersample);
                            Color c = Sample(at, body, studStages ? stages : null);
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    pixels[py * Size + px] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / n) : Color.clear;
                }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        static Color Shade(Color c, float k) => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);

        /// <summary>The colour at one sample point: studs over the top face over the two side faces. With <paramref name="studColours"/>, each stud takes one of them.</summary>
        static Color Sample(Vector2 at, Color body, Color[] studColours) {
            // Studs: a short cylinder on each stud cell of the top face (drawn back to front).
            const float studR = 0.32f, studH = 0.32f;
            for (int i = (int)W - 1; i >= 0; i--)
                for (int k = (int)D - 1; k >= 0; k--) {
                    float cx = i + 0.5f, cz = k + 0.5f;
                    Color stud = studColours != null ? studColours[(i + k) % studColours.Length] : body;
                    if (InEllipse(at, P(cx, H + studH, cz), studR)) return Shade(stud, 1.32f);
                    if (InStudSide(at, cx, cz, studR, studH)) return Shade(stud, 0.95f);
                }
            if (InQuad(at, P(0, H, 0), P(W, H, 0), P(W, H, D), P(0, H, D))) return Shade(body, 1.15f);
            if (InQuad(at, P(0, 0, D), P(W, 0, D), P(W, H, D), P(0, H, D))) return Shade(body, 0.78f);
            if (InQuad(at, P(W, 0, 0), P(W, 0, D), P(W, H, D), P(W, H, 0))) return Shade(body, 0.6f);
            return Color.clear;
        }

        static bool InEllipse(Vector2 at, Vector2 centre, float r) {
            // A circle on the top face projects to an ellipse with the projection's axes.
            Vector2 d = at - centre;
            float rx = r * Scale * 1.22f, ry = r * Scale * 0.71f;
            return d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry) <= 1f;
        }

        static bool InStudSide(Vector2 at, float cx, float cz, float r, float h) {
            Vector2 bottom = P(cx, H, cz), top = P(cx, H + h, cz);
            float rx = r * Scale * 1.22f;
            if (Mathf.Abs(at.x - bottom.x) > rx || at.y > top.y || at.y < bottom.y - r * Scale * 0.71f) return false;
            return at.y >= bottom.y || InEllipse(at, bottom, r);
        }

        static bool InQuad(Vector2 p, Vector2 a, Vector2 b, Vector2 c, Vector2 d) => InTri(p, a, b, c) || InTri(p, a, c, d);

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c) {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
    }
}
#endif
