using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// The hotel's wall paintings: simple flat-shaded landscapes, drawn in code (so there is no licensing to
    /// track) and saved as textures and URP Lit materials next to the map. They match the low-poly KayKit
    /// furniture: a few bands of colour, soft gradients and a little brush grain.
    /// </summary>
    public static class MM_HotelPaintings {
        public enum Scene { SunsetHills, Harbour, MoonlitLake, SnowPeaks }

        public static readonly Scene[] All = (Scene[])Enum.GetValues(typeof(Scene));

        /// <summary>Texture pixels per canvas metre: enough to stay crisp across a room, small on disk.</summary>
        const int PixelsPerMetre = 256;
        /// <summary>How much the brush grain lightens or darkens a pixel (0..1).</summary>
        const float Grain = 0.06f;
        /// <summary>How much of the picture shows without any lamp on it (emission strength).</summary>
        const float SelfLight = 0.25f;

        /// <summary>The painting's material, drawn for a canvas of <paramref name="canvasMetres"/> (width, height).</summary>
        public static Material MaterialFor(Scene scene, Vector2 canvasMetres, string folder) {
            int width = Mathf.Max(32, Mathf.RoundToInt(canvasMetres.x * PixelsPerMetre));
            int height = Mathf.Max(32, Mathf.RoundToInt(canvasMetres.y * PixelsPerMetre));
            string name = $"Painting_{scene}_{width}x{height}";
            string texturePath = $"{folder}/{name}.png";
            string materialPath = $"{folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (material != null && texture != null)
                return material;

            Texture2D painted = Paint(scene, width, height);
            File.WriteAllBytes(texturePath, painted.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(painted);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

            if (material == null) {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            // Oil on canvas: a soft sheen, no metal.
            material.SetFloat("_Smoothness", 0.25f);
            material.SetFloat("_Metallic", 0f);
            // A faint glow from the picture itself, so it still reads on a dim corridor wall.
            material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", Color.white * SelfLight);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Draws <paramref name="scene"/> into a new texture (rows count up from the bottom).</summary>
        static Texture2D Paint(Scene scene, int width, int height) {
            var pixels = new Color[width * height];
            var random = new System.Random((int)scene * 7919 + width * 31 + height);
            float[] grain = new float[width * height];
            for (int i = 0; i < grain.Length; i++)
                grain[i] = (float)random.NextDouble() * 2f - 1f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) {
                float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                Color c = Sample(scene, u, v, width / (float)height);
                // Horizontal brush strokes: grain smeared along x.
                float stroke = (grain[y * width + x] + grain[y * width + (x + 1) % width] + grain[y * width + (x + 2) % width]) / 3f;
                c *= 1f + stroke * Grain;
                c.a = 1f;
                pixels[y * width + x] = c;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static Color Sample(Scene scene, float u, float v, float aspect) => scene switch {
            Scene.SunsetHills => SunsetHills(u, v, aspect),
            Scene.Harbour => Harbour(u, v, aspect),
            Scene.MoonlitLake => MoonlitLake(u, v, aspect),
            _ => SnowPeaks(u, v, aspect),
        };

        // ---------------------------------------------------------------- scenes

        static Color SunsetHills(float u, float v, float aspect) {
            Color sky = Vertical(v, 0.45f, 1f, Hex(0xF6A04D), Hex(0x6A4C93));
            sky = Disc(sky, u, v, aspect, 0.68f, 0.5f, 0.11f, Hex(0xFFE08A));
            Color c = sky;
            c = Hill(c, u, v, 0.46f, 0.05f, 2.1f, 0.3f, Hex(0x7B8B4F));
            c = Hill(c, u, v, 0.34f, 0.06f, 1.4f, 1.7f, Hex(0x4F6B3A));
            c = Hill(c, u, v, 0.2f, 0.05f, 2.6f, 4.2f, Hex(0x2F4A2C));
            return c;
        }

        static Color Harbour(float u, float v, float aspect) {
            Color c = Vertical(v, 0.42f, 1f, Hex(0xBFE3F2), Hex(0x4E8FC6));
            c = Cloud(c, u, v, aspect, 0.25f, 0.8f, 0.12f);
            c = Cloud(c, u, v, aspect, 0.7f, 0.7f, 0.09f);
            if (v < 0.42f)
                c = Vertical(v, 0f, 0.42f, Hex(0x1F4E79), Hex(0x3F7FB0));
            // Glints on the water.
            if (v < 0.4f && Mathf.Repeat(Mathf.Sin(u * 731.7f + v * 143.3f) * 4375.5f, 1f) > 0.985f)
                c = Color.Lerp(c, Color.white, 0.6f);
            // A sailboat: hull and two sails.
            if (Mathf.Abs(u - 0.38f) < 0.13f - (0.42f - v) * 0.6f && v > 0.36f && v < 0.42f)
                c = Hex(0x7A4A2A);
            if (Triangle(u, v, 0.38f, 0.42f, 0.38f, 0.74f, 0.5f, 0.44f)) c = Hex(0xF4F1E8);
            if (Triangle(u, v, 0.37f, 0.44f, 0.37f, 0.68f, 0.28f, 0.44f)) c = Hex(0xE7DCC8);
            // The far headland, rising out of the sea on the right.
            c = Hill(c, u, v, 0.5f, 0.04f, 1.2f, 0.1f, Hex(0x5C7F6A), u > 0.66f && v > 0.4f);
            return c;
        }

        static Color MoonlitLake(float u, float v, float aspect) {
            Color c = Vertical(v, 0.4f, 1f, Hex(0x2B3A67), Hex(0x0E1630));
            float star = Mathf.Repeat(Mathf.Sin(u * 912.3f + v * 417.1f) * 4375.5f, 1f);
            if (v > 0.55f && star > 0.995f)
                c = Color.Lerp(c, Color.white, 0.8f);
            c = Disc(c, u, v, aspect, 0.3f, 0.78f, 0.08f, Hex(0xF3F0D7));
            c = Hill(c, u, v, 0.4f, 0.12f, 1.6f, 0.8f, Hex(0x1B2440));
            if (v < 0.4f) {
                c = Vertical(v, 0f, 0.4f, Hex(0x0B1226), Hex(0x223159));
                // The moon's path across the water.
                float path = Mathf.Abs(u - 0.3f) * (1f + (0.4f - v) * 2f);
                if (path < 0.05f && Mathf.Repeat(v * 40f, 1f) < 0.55f)
                    c = Color.Lerp(c, Hex(0xE8E4C4), 0.5f);
            }
            return c;
        }

        static Color SnowPeaks(float u, float v, float aspect) {
            Color c = Vertical(v, 0.3f, 1f, Hex(0xDDEFF7), Hex(0x7FB2D9));
            float peak1 = 0.85f - Mathf.Abs(u - 0.32f) * 1.9f;
            float peak2 = 0.72f - Mathf.Abs(u - 0.72f) * 1.6f;
            float mountain = Mathf.Max(peak1, peak2);
            if (v < mountain) {
                c = Hex(0x6E7F99);
                if (v > mountain - 0.12f) c = Hex(0xF5F8FA);
                else if (u < 0.32f + (v - 0.3f) * 0.2f && peak1 >= peak2) c = Hex(0x5A6A84);
            }
            c = Hill(c, u, v, 0.28f, 0.04f, 3f, 0.5f, Hex(0x3E6B48));
            // Pines along the meadow.
            for (int i = 0; i < 7; i++) {
                float tx = 0.08f + i * 0.14f;
                if (Triangle(u, v, tx - 0.04f, 0.18f, tx + 0.04f, 0.18f, tx, 0.36f + (i % 2) * 0.04f))
                    c = Hex(0x23452E);
            }
            if (v < 0.18f)
                c = Vertical(v, 0f, 0.18f, Hex(0x4F7A3C), Hex(0x6A9150));
            return c;
        }

        // ---------------------------------------------------------------- brushes

        static Color Vertical(float v, float from, float to, Color bottom, Color top) =>
            Color.Lerp(bottom, top, Mathf.InverseLerp(from, to, v));

        /// <summary>A round body (sun or moon) with a soft glow round it.</summary>
        static Color Disc(Color under, float u, float v, float aspect, float cu, float cv, float radius, Color color) {
            float d = Mathf.Sqrt(Sq((u - cu) * aspect) + Sq(v - cv));
            if (d < radius) return color;
            float glow = Mathf.Clamp01(1f - (d - radius) / (radius * 1.6f));
            return Color.Lerp(under, color, glow * glow * 0.45f);
        }

        static Color Cloud(Color under, float u, float v, float aspect, float cu, float cv, float size) {
            float d = Mathf.Min(Mathf.Sqrt(Sq((u - cu) * aspect) + Sq((v - cv) * 2.2f)),
                Mathf.Sqrt(Sq((u - cu - size * 0.6f) * aspect) + Sq((v - cv - size * 0.25f) * 2.2f)));
            return d < size ? Color.Lerp(under, Color.white, 0.85f) : under;
        }

        /// <summary>A rolling hill line at <paramref name="height"/> (wave amplitude, frequency and phase), filled below.</summary>
        static Color Hill(Color under, float u, float v, float height, float amplitude, float frequency, float phase, Color color, bool where = true) {
            float line = height + amplitude * Mathf.Sin((u * frequency + phase) * Mathf.PI * 2f);
            if (!where || v > line) return under;
            // Lighter along the ridge, as if lit from the sky.
            return Color.Lerp(color, Color.Lerp(color, Color.white, 0.18f), Mathf.Clamp01(1f - (line - v) * 14f));
        }

        static bool Triangle(float u, float v, float ax, float ay, float bx, float by, float cx, float cy) {
            float d1 = Side(u, v, ax, ay, bx, by), d2 = Side(u, v, bx, by, cx, cy), d3 = Side(u, v, cx, cy, ax, ay);
            bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
            return !(negative && positive);
        }

        static float Side(float px, float py, float ax, float ay, float bx, float by) => (px - bx) * (ay - by) - (ax - bx) * (py - by);

        static float Sq(float x) => x * x;

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
