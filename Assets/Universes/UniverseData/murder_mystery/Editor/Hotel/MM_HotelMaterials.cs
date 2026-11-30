using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// URP Lit materials for each <see cref="Finish"/>, made from Poly Haven's CC0 texture sets in
    /// Assets/ThirdParty/PolyHaven/Textures (colour, OpenGL normal and a packed mask map). Box faces are
    /// UV-mapped 0..1, so a material is tiled for the size of the box it goes on; materials are cached per
    /// finish and (rounded) tiling and saved next to the map, so a rebuild reuses them.
    /// </summary>
    public sealed class MM_HotelMaterials {
        const string TextureRoot = "Assets/ThirdParty/PolyHaven/Textures";

        readonly struct Look {
            public readonly string texture;
            public readonly float metres, smoothness;
            public readonly Color tint;

            public Look(string texture, float metres, Color tint, float smoothness = 1f) {
                this.texture = texture; this.metres = metres; this.tint = tint; this.smoothness = smoothness;
            }
        }

        static readonly Color White = Color.white;
        /// <summary>A ceiling fixture's frosted glass: a soft sheen, not a mirror.</summary>
        const float FixtureSmoothness = 0.4f;
        /// <summary>
        /// The outside windows' pane (<see cref="Finish.LitGlass"/>): how opaque and glossy, its warm cream colour, and
        /// the glow that makes it read from the garden as a lamp-lit room behind a blind, not a blank white card.
        /// </summary>
        const float LitGlassOpacity = 0.85f, LitGlassSmoothness = 0.35f;
        static readonly Color LitGlassColor = new(0.95f, 0.78f, 0.52f);
        static readonly Color LitGlassGlow = new(0.45f, 0.30f, 0.14f);
        /// <summary>
        /// The windows between rooms (<see cref="Finish.FrostedGlass"/>): pale, unlit and only half opaque, so a body
        /// moving behind one still shows as a shape (a window is a way to be seen) without the room reading through.
        /// </summary>
        const float FrostOpacity = 0.5f, FrostSmoothness = 0.5f;
        static readonly Color FrostColor = new(0.86f, 0.9f, 0.92f);

        // Tints that set a finish's overall shade: each is the wanted colour divided by its texture's average
        // (stucco about 84% grey, the grass a mid olive #978459, the patio tiles a terracotta #B18156), since the texture
        // multiplies the tint.
        /// <summary>The flat roof: tar and gravel, about #4A443E (from #57524C over the stucco), so it reads as a roof from above at night, not a void.</summary>
        static readonly Color RoofTint = new(0.344f, 0.322f, 0.298f);
        /// <summary>The meadow beyond the garden wall: dark grass, about #344028 (from the grass's colour); still darker than the lawn, so the grounds read as the lit place.</summary>
        static readonly Color FieldTint = new(0.344f, 0.486f, 0.449f);
        /// <summary>The mansion's ceilings: dark warm plaster, about #2A2420 (from #322B26 over the stucco).</summary>
        static readonly Color DarkPlasterTint = new(0.196f, 0.169f, 0.153f);
        /// <summary>The mansion's floors: worn stone flags, about #4A4540 (from the patio tiles' terracotta), calm enough that the lamp pools read on them.</summary>
        static readonly Color MansionFloorTint = new(0.417f, 0.533f, 0.743f);
        /// <summary>The mansion's walls: warm taupe plaster, about #6B5E52 (from #7F7265 over the stucco).</summary>
        static readonly Color MansionPlasterTint = new(0.497f, 0.446f, 0.395f);
        /// <summary>
        /// The inner face of an outside window (<see cref="Finish.NightGlass"/>): the dark of the night outside, opaque, and
        /// glossy enough to pick up a faint reflection of the room's lamps.
        /// </summary>
        static readonly Color NightGlassColor = new(0.05f, 0.065f, 0.09f);
        const float NightGlassSmoothness = 0.92f;

        static readonly Dictionary<Finish, Look> Looks = new() {
            [Finish.Lawn] = new("leafy_grass", 4f, new Color(0.78f, 0.86f, 0.72f)),
            [Finish.Paving] = new("patio_tiles", 2f, new Color(0.92f, 0.9f, 0.86f)),
            [Finish.Cobbles] = new("cobblestone_floor_01", 3f, new Color(0.85f, 0.83f, 0.8f)),
            // Cream marble squares for the lobby: the checker tiles, warmed and polished.
            [Finish.Marble] = new("floor_tiles_06", 2.4f, new Color(1f, 0.95f, 0.86f), 1.3f),
            [Finish.Parquet] = new("diagonal_parquet", 2f, White),
            [Finish.Planks] = new("brown_planks_05", 2.5f, new Color(0.9f, 0.76f, 0.6f)),
            [Finish.DarkPlanks] = new("dark_wooden_planks", 2.5f, new Color(1f, 0.9f, 0.8f)),
            [Finish.KitchenTiles] = new("interior_tiles", 1.6f, White),
            // Hotel carpet: deep wine red (#5C1C21) over the stucco's grain, matte, so it reads as pile, not paint.
            [Finish.Carpet] = new("white_stucco", 1.5f, new Color(0.36f, 0.11f, 0.13f), 0.15f),
            // Warm cream plaster, a shade under white so the lamp pools still show on it.
            [Finish.Stucco] = new("white_stucco", 3f, new Color(0.93f, 0.89f, 0.82f)),
            [Finish.Brick] = new("large_red_bricks", 2.5f, new Color(0.92f, 0.86f, 0.82f)),
            // Joinery, frames and the desk: a mid oak, light enough to keep its grain in lamplight.
            [Finish.Wood] = new("brown_planks_05", 2f, new Color(0.74f, 0.52f, 0.34f)),
            // A flat roof's tar and gravel: the stucco's grain at a small repeat reads as grit, matte. (The clay tiles
            // were too dark a brown to show at all under the moon.)
            [Finish.Roof] = new("white_stucco", 1.2f, RoofTint, 0.4f),
            [Finish.PoolTile] = new("interior_tiles", 1f, new Color(0.55f, 0.8f, 0.95f)),
            // The meadow past the garden wall, darker than the lawn so the grounds still read as the lit place.
            [Finish.Field] = new("leafy_grass", 6f, FieldTint),
            [Finish.DarkPlaster] = new("white_stucco", 3f, DarkPlasterTint),
            // Stone flags at about 0.6 m: the patio tiles are low in contrast, so the floor reads calm, not as camouflage.
            [Finish.MansionFloor] = new("patio_tiles", 3f, MansionFloorTint, 0.6f),
            [Finish.MansionPlaster] = new("white_stucco", 3f, MansionPlasterTint),
        };

        readonly string folder;
        readonly Dictionary<string, Material> cache = new();

        /// <param name="folder">Project folder the generated materials are saved in.</param>
        public MM_HotelMaterials(string folder) {
            this.folder = folder.TrimEnd('/');
            MM_HotelAssets.EnsureFolder(this.folder);
        }

        /// <summary>Tiling for a box: the face that matters is the one across its thinnest axis.</summary>
        static Vector2 FaceSize(Vector3 size) {
            if (size.y <= size.x && size.y <= size.z) return new Vector2(size.x, size.z);
            if (size.z <= size.x) return new Vector2(size.x, size.y);
            return new Vector2(size.z, size.y);
        }

        public Material For(Finish finish, Vector3 boxSize) => finish switch {
            Finish.Glass => Glass(),
            Finish.FrostedGlass => FrostedGlass(),
            Finish.LitGlass => LitGlass(),
            Finish.NightGlass => NightGlass(),
            Finish.Water => Water(),
            Finish.Glow => Glow(),
            _ => For(finish, FaceSize(boxSize)),
        };

        /// <summary>How many metres one repeat of a textured finish covers (for surfaces UV-mapped in metres, not 0..1).</summary>
        public static float RepeatMetres(Finish finish) => Looks[finish].metres;

        /// <summary>
        /// A textured finish at one repeat per UV unit, for meshes whose UVs are laid out in repeats
        /// (position / <see cref="RepeatMetres"/>) rather than 0..1 across a box.
        /// </summary>
        public Material Repeating(Finish finish) => For(finish, Vector2.one * Looks[finish].metres);

        Material For(Finish finish, Vector2 faceMetres) {
            Look look = Looks[finish];
            // Round to half repeats so boxes of similar sizes share a material.
            Vector2 tiling = new(Mathf.Max(0.5f, Mathf.Round(faceMetres.x / look.metres * 2f) * 0.5f),
                                 Mathf.Max(0.5f, Mathf.Round(faceMetres.y / look.metres * 2f) * 0.5f));
            string name = $"{finish}_{tiling.x:0.#}x{tiling.y:0.#}";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            string dir = $"{TextureRoot}/{look.texture}/{look.texture}";
            material.SetTexture("_BaseMap", Texture($"{dir}_diff.jpg", TextureImporterType.Default, true));
            material.SetColor("_BaseColor", look.tint);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTexture("_BumpMap", Texture($"{dir}_nor_gl.jpg", TextureImporterType.NormalMap, false));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            // Mask map: R metallic, G occlusion, A smoothness.
            Texture2D mask = Texture($"{dir}_mask.png", TextureImporterType.Default, false);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Smoothness", Mathf.Clamp01(look.smoothness));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>A painting's canvas (<see cref="MM_HotelPaintings"/>), saved with the other materials.</summary>
        public Material Painting(MM_HotelPaintings.Scene scene, Vector2 canvasMetres, bool mirrored = false) =>
            MM_HotelPaintings.MaterialFor(scene, canvasMetres, folder, mirrored);

        Material Glass() => Transparent("Glass", new Color(0.72f, 0.86f, 0.95f, 0.2f), 0.95f, Color.black);

        /// <summary>
        /// The outside windows' pane: warm and glowing, so from the garden it reads as a lamp-lit room behind a blind,
        /// and from inside as a lit window rather than a view of the garden wall's brick a few metres off.
        /// </summary>
        Material LitGlass() => Transparent("LitGlass", WithAlpha(LitGlassColor, LitGlassOpacity), LitGlassSmoothness, LitGlassGlow);

        /// <summary>The inner face of an outside window: the night beyond it, dark and glossy (see <see cref="NightGlassColor"/>).</summary>
        Material NightGlass() {
            const string name = "NightGlass";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", NightGlassColor);
            material.SetFloat("_Smoothness", NightGlassSmoothness);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>Frosted glass for the windows between rooms (see <see cref="FrostOpacity"/>).</summary>
        Material FrostedGlass() => Transparent("FrostedGlass", WithAlpha(FrostColor, FrostOpacity), FrostSmoothness, Color.black);

        static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        /// <summary>The pool's surface: see-through blue that glows a little, so the court has a centre at night.</summary>
        Material Water() => Transparent("Water", new Color(0.18f, 0.55f, 0.8f, 0.62f), 0.98f, new Color(0.04f, 0.22f, 0.36f));

        /// <summary>
        /// A ceiling fixture's glass: opaque, warm and glowing, its strength capped at
        /// <see cref="MM_HotelLighting.MaxFixtureGlow"/> so the bloom round it stays a soft halo.
        /// </summary>
        Material Glow() {
            const string name = "FixtureGlow";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", MM_HotelLighting.FixtureColor);
            material.SetFloat("_Smoothness", FixtureSmoothness);
            Emit(material, MM_HotelLighting.FixtureColor * Mathf.Min(MM_HotelLighting.FixtureGlow, MM_HotelLighting.MaxFixtureGlow));
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>Makes a material glow in <paramref name="emission"/>.</summary>
        static void Emit(Material material, Color emission) {
            material.SetColor("_EmissionColor", emission);
            material.EnableKeyword("_EMISSION");
            // URP's material validation strips _EMISSION unless the material says it emits in real time.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        Material Transparent(string name, Color color, float smoothness, Color emission) {
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (emission.maxColorComponent > 0f) {
                Emit(material, emission);
            } else {
                // A saved material that used to glow (the frosted panes did) must stop.
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        Material LoadOrCreate(string name, string shader) {
            string path = $"{folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Loads a texture, fixing its import settings (normal map, linear masks, repeat) once.</summary>
        static Texture2D Texture(string path, TextureImporterType type, bool sRGB) {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new System.IO.FileNotFoundException($"[MM] Missing texture {path}.");
            if (importer.textureType != type || importer.sRGBTexture != sRGB || importer.wrapMode != TextureWrapMode.Repeat || importer.maxTextureSize != 1024) {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
