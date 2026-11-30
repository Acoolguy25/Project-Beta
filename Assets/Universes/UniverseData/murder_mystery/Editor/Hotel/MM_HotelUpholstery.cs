using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// Re-covers KayKit's upholstered furniture (<see cref="Upholstery"/>). The couches and armchairs take their cover
    /// from one cell of the Furniture pack's palette texture (mustard) and their cushions from the cell beside it (royal
    /// blue), so the palette is copied with those two cells repainted as new ramps, and every re-covered piece gets a
    /// material on the copy (its wood and legs keep the pack's other cells). Both are made again on each Build Hotel,
    /// next to the hotel's other materials, the way <see cref="MM_HotelFoliage"/> recolours the pines.
    /// </summary>
    public static class MM_HotelUpholstery {
        const string SourcePalette = "Assets/ThirdParty/KayKit/FurnitureBits/Models/furniturebits_texture.png";
        const string PaletteName = "MM_OxbloodPalette", MaterialName = "MM_OxbloodLeather";
        /// <summary>The palette is a grid of this many cells across and down (each cell a ramp, lit at its top).</summary>
        const int PaletteColumns = 4, PaletteRows = 4;
        /// <summary>The cover's cell and the cushions' cell (column, and row counted from the top).</summary>
        const int CoverColumn = 0, CushionColumn = 1, UpholsteryRow = 1;
        /// <summary>The leather's ramp, top of the cell (the lit tops) to bottom (the shaded undersides): about #5A2420 in the middle.</summary>
        static readonly Color LeatherTop = new(0.48f, 0.2f, 0.18f), LeatherBottom = new(0.25f, 0.09f, 0.08f);
        /// <summary>The cushions' ramp: a worn brass gold, which sits with the oxblood and the rugs' gold field.</summary>
        static readonly Color CushionTop = new(0.85f, 0.72f, 0.48f), CushionBottom = new(0.56f, 0.42f, 0.24f);
        /// <summary>Leather has a soft sheen.</summary>
        const float LeatherSmoothness = 0.45f;

        // ---- warmed (Upholstery.Warmed): the pack's cold colours turned warm, for the pieces that read cold in the warm rooms
        /// <summary>
        /// Models (by name, any pack) whose cold colours are warmed: the seating's royal-blue cushions read teal under the
        /// warm grade (a cold spot in the mansion's halls), the restaurant pack's fridges are mint, and its round tables'
        /// navy stands read as a flat navy blot on the lobby's rug.
        /// </summary>
        static readonly string[] WarmedModels = { "armchair", "couch", "fridge", "table_round" };
        /// <summary>The cold hues (0..1 round the colour wheel: mint green through teal to royal blue) that are warmed.</summary>
        const float ColdHueMin = 0.4f, ColdHueMax = 0.7f;
        /// <summary>Greys and near-whites keep their colour: only a pixel at least this saturated counts as cold.</summary>
        const float ColdMinSaturation = 0.2f;
        /// <summary>The warm cream a cold colour becomes (hue and saturation), at its own brightness times the last.</summary>
        const float WarmHue = 0.09f, WarmSaturation = 0.32f, WarmValueScale = 0.95f;
        /// <summary>The warmed copy of each source material made since the last domain reload, so a build makes each once.</summary>
        static readonly Dictionary<Material, Material> WarmedCopies = new();

        /// <summary>Whether <paramref name="model"/> ("pack/name" or a bare name) is one whose cold colours are warmed (<see cref="WarmedModels"/>).</summary>
        public static bool NeedsWarming(string model) => WarmedModels.Any(name => model.Contains(name));

        /// <summary>
        /// The material for <paramref name="cover"/> on a piece whose own material is <paramref name="source"/> (made again,
        /// with its palette, in <paramref name="folder"/>); the source itself for <see cref="Upholstery.Pack"/>.
        /// </summary>
        public static Material For(Upholstery cover, string folder, Material source) {
            if (cover == Upholstery.Warmed)
                return Warmed(folder, source);
            // The ramps above are oxblood's; a new cover needs its own (and its own palette and material names).
            if (cover != Upholstery.Oxblood)
                return source;
            Material material = MaterialOn(source, BuildPalette($"{folder}/{PaletteName}.png"), $"{folder}/{MaterialName}.mat");
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", LeatherSmoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// <paramref name="source"/> on a copy of its own palette with every cold colour turned to a warm cream at the same
        /// brightness (<see cref="WarmPixel"/>), saved in <paramref name="folder"/>; the source itself when it has no palette texture.
        /// </summary>
        public static Material Warmed(string folder, Material source) {
            if (source == null)
                return null;
            if (WarmedCopies.TryGetValue(source, out Material made) && made != null)
                return made;
            Texture texture = source.mainTexture != null ? source.mainTexture : source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            string sourcePalette = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
            if (string.IsNullOrEmpty(sourcePalette))
                return source;
            string name = $"MM_Warmed_{source.name}";
            Material material = MaterialOn(source, BuildWarmPalette(sourcePalette, $"{folder}/{name}_Palette.png"), $"{folder}/{name}.mat");
            EditorUtility.SetDirty(material);
            return WarmedCopies[source] = material;
        }

        /// <summary>A copy of <paramref name="source"/> (made or refreshed at <paramref name="path"/>) drawn with <paramref name="palette"/>.</summary>
        static Material MaterialOn(Material source, Texture2D palette, string path) {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            } else {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            material.mainTexture = palette;
            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", palette);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Color.white);
            return material;
        }

        /// <summary>The palette at <paramref name="source"/> with every pixel passed through <see cref="WarmPixel"/>, saved as a PNG at <paramref name="path"/>.</summary>
        static Texture2D BuildWarmPalette(string source, string path) {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try {
                if (!texture.LoadImage(File.ReadAllBytes(source)))
                    throw new IOException($"[MM] Could not read the palette {source}.");
                Color[] pixels = texture.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = WarmPixel(pixels[i]);
                texture.SetPixels(pixels);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            } finally {
                Object.DestroyImmediate(texture);
            }
            return ImportPalette(path);
        }

        /// <summary>A cold colour (<see cref="ColdHueMin"/>..<see cref="ColdHueMax"/>, not grey) as a warm cream of the same brightness; any other as it is.</summary>
        static Color WarmPixel(Color color) {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            if (hue < ColdHueMin || hue > ColdHueMax || saturation < ColdMinSaturation)
                return color;
            Color warm = Color.HSVToRGB(WarmHue, WarmSaturation, value * WarmValueScale);
            warm.a = color.a;
            return warm;
        }

        /// <summary>The pack's palette with the cover and cushion cells repainted, saved as a PNG at <paramref name="path"/>.</summary>
        static Texture2D BuildPalette(string path) {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try {
                if (!texture.LoadImage(File.ReadAllBytes(SourcePalette)))
                    throw new IOException($"[MM] Could not read the palette {SourcePalette}.");
                int cellWidth = texture.width / PaletteColumns, cellHeight = texture.height / PaletteRows;
                Paint(texture, CoverColumn, UpholsteryRow, cellWidth, cellHeight, LeatherBottom, LeatherTop);
                Paint(texture, CushionColumn, UpholsteryRow, cellWidth, cellHeight, CushionBottom, CushionTop);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            } finally {
                Object.DestroyImmediate(texture);
            }
            return ImportPalette(path);
        }

        /// <summary>Imports a palette PNG written at <paramref name="path"/> with the pack's palette settings.</summary>
        static Texture2D ImportPalette(string path) {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            // As the pack's palette: crisp cells, no bleed between them.
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Repaints one cell (column, row from the top) as a vertical ramp from <paramref name="bottom"/> to <paramref name="top"/>.</summary>
        static void Paint(Texture2D texture, int column, int row, int cellWidth, int cellHeight, Color bottom, Color top) {
            // Texture rows count from the bottom; the palette's cells from the top.
            int x0 = column * cellWidth, y0 = texture.height - (row + 1) * cellHeight;
            var cell = new Color[cellWidth * cellHeight];
            for (int y = 0; y < cellHeight; y++) {
                Color c = Color.Lerp(bottom, top, y / (cellHeight - 1f));
                for (int x = 0; x < cellWidth; x++)
                    cell[y * cellWidth + x] = c;
            }
            texture.SetPixels(x0, y0, cellWidth, cellHeight, cell);
        }
    }
}
