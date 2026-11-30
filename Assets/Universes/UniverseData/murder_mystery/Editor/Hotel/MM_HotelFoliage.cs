using System.IO;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// One tree style for the whole hotel: KayKit's faceted pine, drawn dark green instead of its Halloween orange.
    /// The pine takes its colour from one cell of the Halloween pack's palette texture (its trunk from another), so
    /// the pack's palette is copied with that cell repainted as a green ramp, and every pine gets a material on the
    /// copy. Both are made again on each Build Hotel, next to the hotel's other materials.
    /// </summary>
    public static class MM_HotelFoliage {
        /// <summary>The pines the plan uses: any model whose name starts with this is drawn green.</summary>
        const string PinePrefix = "halloween/tree_pine_orange";
        const string SourcePalette = "Assets/ThirdParty/KayKit/HalloweenBits/Models/halloweenbits_texture.png";
        const string PaletteName = "MM_PinePalette", MaterialName = "MM_PineGreen";
        /// <summary>The palette is a grid of this many cells across and down.</summary>
        const int PaletteColumns = 8, PaletteRows = 4;
        /// <summary>The orange pine's foliage cell (column, and row counted from the top); its trunk uses another cell, left as it is.</summary>
        const int FoliageColumn = 0, FoliageRow = 1;
        /// <summary>
        /// The foliage ramp, top of the cell (the lit tips) to bottom (the shaded underside): about #2E4A32 in the middle,
        /// a dark pine green that keeps its facets at night.
        /// </summary>
        static readonly Color FoliageTop = new(0.3f, 0.47f, 0.31f), FoliageBottom = new(0.1f, 0.17f, 0.12f);
        /// <summary>The needles are matte.</summary>
        const float FoliageSmoothness = 0.15f;

        /// <summary>Whether the plan's <paramref name="model"/> is one of the pines this recolours.</summary>
        public static bool IsPine(string model) => model.StartsWith(PinePrefix, System.StringComparison.Ordinal);

        /// <summary>
        /// The green pine material (and its palette), made again from the pack's palette, in <paramref name="folder"/>;
        /// <paramref name="source"/> is the pine's own material, whose settings it copies.
        /// </summary>
        public static Material PineMaterial(string folder, Material source) {
            Texture2D palette = BuildPalette($"{folder}/{PaletteName}.png");
            string path = $"{folder}/{MaterialName}.mat";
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
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", FoliageSmoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The pack's palette with the foliage cell repainted (see <see cref="FoliageTop"/>), saved as a PNG at <paramref name="path"/>.</summary>
        static Texture2D BuildPalette(string path) {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try {
                if (!texture.LoadImage(File.ReadAllBytes(SourcePalette)))
                    throw new IOException($"[MM] Could not read the palette {SourcePalette}.");
                int cellWidth = texture.width / PaletteColumns, cellHeight = texture.height / PaletteRows;
                // Texture rows count from the bottom; the palette's cells from the top.
                int x0 = FoliageColumn * cellWidth, y0 = texture.height - (FoliageRow + 1) * cellHeight;
                var cell = new Color[cellWidth * cellHeight];
                for (int y = 0; y < cellHeight; y++) {
                    Color c = Color.Lerp(FoliageBottom, FoliageTop, y / (cellHeight - 1f));
                    for (int x = 0; x < cellWidth; x++)
                        cell[y * cellWidth + x] = c;
                }
                texture.SetPixels(x0, y0, cellWidth, cellHeight, cell);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            } finally {
                Object.DestroyImmediate(texture);
            }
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
    }
}
