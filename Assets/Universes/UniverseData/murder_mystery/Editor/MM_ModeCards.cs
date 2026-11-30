using System.IO;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Ryan > Murder Mystery > Build Mode Cards: draws the pictures on the mode vote from the theme's game
    /// icons (one look for all three modes, instead of a photo pistol, a photo knife and a settings gear) and
    /// sets them on the shared VoteDeclarations prefab. Each card is a dark panel lit from above in the
    /// mode's colour, with the mode's sides as icons standing on a soft floor shadow.
    /// </summary>
    public static class MM_ModeCards {
        const string Folder = MM_Authoring.Root + "/Materials/ModeCards";
        const string IconFolder = "Packages/com.ryan.ui/Runtime/UI/Theme/GameIcons";
        const string DeclarationsPath = "Packages/com.ryan.hud/Runtime/Client/ClientUI/Vote/VoteDeclarations.prefab";
        /// <summary>The murder mystery mode vote's category in VoteDeclarations.</summary>
        const int ModeCategory = 0;

        /// <summary>Twice the 216 x 122 picture slot on a vote card.</summary>
        const int Width = 432, Height = 244;
        /// <summary>The panel's colour away from the light (the theme's inset surface).</summary>
        static readonly Color Base = Hex(0x0F1218);
        /// <summary>How strongly the mode's colour lights the panel at the top centre (0..1).</summary>
        const float LightStrength = 0.38f;
        /// <summary>Icon height in pixels, and how far above the bottom edge the icons stand.</summary>
        const int IconSize = 132, Floor = 46;
        /// <summary>How far apart a pair of icons stands, centre to centre.</summary>
        const int PairSpacing = 150;
        /// <summary>Icons are drawn this far from their pure colour toward white, so they read on the dark panel.</summary>
        const float IconLift = 0.12f;

        static readonly Color Murderer = Hex(0xF2545B), Sheriff = Hex(0x3D8BFF), Infected = Hex(0x34C77B);

        readonly struct Figure {
            public readonly string icon;
            public readonly Color color;
            public Figure(string icon, Color color) { this.icon = icon; this.color = color; }
        }

        /// <summary>The cards, in VoteDeclarations' option order: file name, light colour and the figures.</summary>
        static readonly (string name, Color light, Figure[] figures)[] Cards = {
            ("NpcsVsPlayers", Sheriff, new[] { new Figure("assassin", Murderer), new Figure("sheriff", Sheriff) }),
            ("Classic", Murderer, new[] { new Figure(MM_Authoring.MurdererIcon, Murderer), new Figure("sheriff", Sheriff) }),
            ("Infection", Infected, new[] { new Figure("dead_head", Infected) }),
        };

        [MenuItem("Ryan/Murder Mystery/Build Mode Cards")]
        public static void Build() {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));
            var sprites = new Sprite[Cards.Length];
            for (int i = 0; i < Cards.Length; i++)
                sprites[i] = Save(Cards[i].name, Draw(Cards[i].light, Cards[i].figures));
            Assign(sprites);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MM] Built {Cards.Length} mode cards in {Folder}.");
        }

        static Texture2D Draw(Color light, Figure[] figures) {
            var pixels = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) {
                // A wide soft pool of light from the top centre, fading into the panel colour.
                float dx = (x - Width * 0.5f) / (Width * 0.62f), dy = (Height - y) / (Height * 1.1f);
                float lit = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * Width + x] = Color.Lerp(Base, light, lit * lit * LightStrength);
            }

            float firstX = Width * 0.5f - (figures.Length - 1) * PairSpacing * 0.5f;
            for (int i = 0; i < figures.Length; i++)
                Shadow(pixels, Mathf.RoundToInt(firstX + i * PairSpacing), Floor);
            for (int i = 0; i < figures.Length; i++) {
                Texture2D icon = LoadIcon(figures[i].icon);
                Stamp(pixels, icon, Mathf.RoundToInt(firstX + i * PairSpacing), Floor, Color.Lerp(figures[i].color, Color.white, IconLift));
                Object.DestroyImmediate(icon);
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>A soft dark ellipse on the floor under an icon.</summary>
        static void Shadow(Color[] pixels, int centreX, int floorY) {
            float rx = IconSize * 0.42f, ry = IconSize * 0.07f;
            for (int y = Mathf.Max(0, floorY - (int)ry * 2); y < Mathf.Min(Height, floorY + (int)ry * 2); y++)
            for (int x = Mathf.Max(0, centreX - (int)rx * 2); x < Mathf.Min(Width, centreX + (int)rx * 2); x++) {
                float d = Mathf.Sqrt(Sq((x - centreX) / rx) + Sq((y - floorY) / ry));
                float a = Mathf.Clamp01(1f - d) * 0.55f;
                pixels[y * Width + x] = Color.Lerp(pixels[y * Width + x], Color.black, a);
            }
        }

        /// <summary>Draws a white-on-transparent icon in <paramref name="color"/>, standing on <paramref name="floorY"/>.</summary>
        static void Stamp(Color[] pixels, Texture2D icon, int centreX, int floorY, Color color) {
            int left = centreX - IconSize / 2;
            for (int y = 0; y < IconSize; y++)
            for (int x = 0; x < IconSize; x++) {
                int px = left + x, py = floorY + y;
                if (px < 0 || px >= Width || py < 0 || py >= Height) continue;
                float a = icon.GetPixelBilinear((x + 0.5f) / IconSize, (y + 0.5f) / IconSize).a;
                if (a <= 0f) continue;
                // A little darker toward the feet, as if lit from the same light above.
                Color shaded = Color.Lerp(color * 0.78f, color, y / (float)IconSize);
                shaded.a = 1f;
                pixels[py * Width + px] = Color.Lerp(pixels[py * Width + px], shaded, a);
            }
        }

        static Texture2D LoadIcon(string name) {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes($"{IconFolder}/icon_{name}.png"));
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        static Sprite Save(string name, Texture2D texture) {
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Assign(Sprite[] sprites) {
            GameObject contents = PrefabUtility.LoadPrefabContents(DeclarationsPath);
            try {
                var declarations = contents.GetComponent<RyanAssets.Shared.Declarations.VoteDeclarations>();
                var serialized = new SerializedObject(declarations);
                SerializedProperty options = serialized.FindProperty($"voteCategories.Array.data[{ModeCategory}].options");
                for (int i = 0; i < sprites.Length && i < options.arraySize; i++)
                    options.GetArrayElementAtIndex(i).FindPropertyRelative("image").objectReferenceValue = sprites[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, DeclarationsPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        static float Sq(float x) => x * x;

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
