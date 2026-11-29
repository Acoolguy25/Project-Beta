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
            // Hotel carpet: deep wine red over the stucco's grain, matte.
            [Finish.Carpet] = new("white_stucco", 1.5f, new Color(0.78f, 0.36f, 0.33f), 0.15f),
            [Finish.Stucco] = new("white_stucco", 3f, new Color(1f, 0.94f, 0.84f)),
            [Finish.Brick] = new("large_red_bricks", 2.5f, new Color(0.92f, 0.86f, 0.82f)),
            [Finish.Wood] = new("brown_planks_05", 2f, new Color(0.62f, 0.42f, 0.28f)),
            [Finish.Roof] = new("clay_roof_tiles", 2.5f, new Color(0.42f, 0.4f, 0.44f), 0.4f),
            [Finish.PoolTile] = new("interior_tiles", 1f, new Color(0.55f, 0.8f, 0.95f)),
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
            Finish.Water => Water(),
            _ => For(finish, FaceSize(boxSize)),
        };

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
        public Material Painting(MM_HotelPaintings.Scene scene, Vector2 canvasMetres) => MM_HotelPaintings.MaterialFor(scene, canvasMetres, folder);

        Material Glass() => Transparent("Glass", new Color(0.72f, 0.86f, 0.95f, 0.2f), 0.95f, Color.black);

        /// <summary>The pool's surface: see-through blue that glows a little, so the court has a centre at night.</summary>
        Material Water() => Transparent("Water", new Color(0.18f, 0.55f, 0.8f, 0.62f), 0.98f, new Color(0.04f, 0.22f, 0.36f));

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
                material.SetColor("_EmissionColor", emission);
                material.EnableKeyword("_EMISSION");
                // URP's material validation strips _EMISSION unless the material says it emits in real time.
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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
