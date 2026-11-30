using System.IO;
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

        /// <summary>
        /// The material for <paramref name="cover"/> on a piece whose own material is <paramref name="source"/> (made again,
        /// with its palette, in <paramref name="folder"/>); the source itself for <see cref="Upholstery.Pack"/>.
        /// </summary>
        public static Material For(Upholstery cover, string folder, Material source) {
            // The ramps above are oxblood's; a new cover needs its own (and its own palette and material names).
            if (cover != Upholstery.Oxblood)
                return source;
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
                material.SetFloat("_Smoothness", LeatherSmoothness);
            EditorUtility.SetDirty(material);
            return material;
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
