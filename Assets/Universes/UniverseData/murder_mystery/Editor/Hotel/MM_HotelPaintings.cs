using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// The wall paintings of the hotel and the mansion: landscapes drawn in code (so there is no licensing to
    /// track) and saved as textures and URP Lit materials next to the hotel's map. Each scene is a few bands of
    /// colour, but painted, not stamped: every edge is pushed about by a brush wobble, strokes leave a grain along
    /// them, and an aged varnish warms the picture and darkens its edges, so a canvas reads as oil, not clip-art.
    /// <see cref="Hang"/> puts one in a wooden frame flat on a wall.
    /// </summary>
    public static class MM_HotelPaintings {
        public enum Scene { SunsetHills, Harbour, MoonlitLake, SnowPeaks, WheatFields, StormCoast }

        public static readonly Scene[] All = (Scene[])Enum.GetValues(typeof(Scene));

        /// <summary>Texture pixels per canvas metre: enough to stay crisp across a room, small on disk.</summary>
        const int PixelsPerMetre = 256;
        /// <summary>How much the brush grain lightens or darkens a pixel (0..1).</summary>
        const float Grain = 0.12f;
        /// <summary>How many pixels a brush stroke smears the grain along (horizontal strokes).</summary>
        const int StrokeLength = 5;
        /// <summary>How far (share of the canvas) the brush wobble pushes an edge, and how many wobbles there are across the canvas.</summary>
        const float BrushWobble = 0.008f, BrushWobbleFrequency = 22f;
        /// <summary>The aged varnish: its warm colour and how strongly it tints the picture (0..1).</summary>
        static readonly Color VarnishColor = new(1f, 0.86f, 0.62f);
        const float VarnishAmount = 0.22f;
        /// <summary>How much darker the canvas gets towards its edges (0..1), as old varnish and the frame's shadow do.</summary>
        const float EdgeDarkening = 0.22f;
        /// <summary>
        /// Bump when the scenes or brushes change: saved canvases carry it (in their importer's user data), and one
        /// painted with an older version is painted again on the next build.
        /// </summary>
        const int BrushVersion = 2;
        static readonly string BrushStamp = $"MM painting brushes v{BrushVersion}";
        /// <summary>How much of the picture shows without any lamp on it (emission strength).</summary>
        const float SelfLight = 0.1f;
        /// <summary>Oil on canvas: a soft sheen, no metal.</summary>
        const float CanvasSmoothness = 0.25f;

        // ---- the frame (metres)
        /// <summary>The frame's width round the canvas, and how far it stands off the wall.</summary>
        public const float FrameBorder = 0.07f, FrameDepth = 0.05f;
        /// <summary>The canvas sits this far in front of the frame's face, so the two never flicker.</summary>
        const float CanvasProud = 0.004f;

        /// <summary>
        /// The painting's material, drawn for a canvas of <paramref name="canvasMetres"/> (width, height), reversed
        /// left to right when <paramref name="mirrored"/>. Saved once in <paramref name="folder"/> and reused.
        /// </summary>
        public static Material MaterialFor(Scene scene, Vector2 canvasMetres, string folder, bool mirrored = false) {
            int width = Mathf.Max(32, Mathf.RoundToInt(canvasMetres.x * PixelsPerMetre));
            int height = Mathf.Max(32, Mathf.RoundToInt(canvasMetres.y * PixelsPerMetre));
            string name = $"Painting_{scene}{(mirrored ? "_Mirrored" : "")}_{width}x{height}";
            string texturePath = $"{folder}/{name}.png";
            string materialPath = $"{folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (material != null && texture != null && AssetImporter.GetAtPath(texturePath).userData == BrushStamp)
                return material;

            // Painted once per brush version: a canvas from older brushes is painted again.
            Texture2D painted = Paint(scene, width, height, mirrored);
            File.WriteAllBytes(texturePath, painted.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(painted);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.userData = BrushStamp;
            importer.SaveAndReimport();
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

            if (material == null) {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", CanvasSmoothness);
            material.SetFloat("_Metallic", 0f);
            // A faint glow from the picture itself, so it still reads on a dim corridor wall.
            material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", Color.white * SelfLight);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Hangs a framed painting under <paramref name="parent"/>: <paramref name="canvasCentre"/> is the middle of
        /// the canvas on the wall's face (parent space), <paramref name="yaw"/> turns its front out of the wall (0
        /// faces +z), and <paramref name="unit"/> is parent units per metre. The frame's back lies on the wall's face,
        /// so it never floats off it or sinks into it. No collider and no shadow.
        /// </summary>
        public static Transform Hang(MM_HotelMaterials materials, Scene scene, Vector2 canvas, bool mirrored, Transform parent, Vector3 canvasCentre, float yaw, float unit) {
            Transform pivot = new GameObject($"Painting {scene}").transform;
            pivot.SetParent(parent, false);
            pivot.SetLocalPositionAndRotation(canvasCentre, Quaternion.Euler(0f, yaw, 0f));
            pivot.localScale = Vector3.one * unit;

            Vector3 frameSize = new(canvas.x + 2f * FrameBorder, canvas.y + 2f * FrameBorder, FrameDepth);
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Frame";
            UnityEngine.Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.transform.SetParent(pivot, false);
            frame.transform.localPosition = new Vector3(0f, 0f, FrameDepth * 0.5f);
            frame.transform.localScale = frameSize;
            Dress(frame, materials.For(Finish.Wood, frameSize));

            GameObject picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
            picture.name = "Canvas";
            UnityEngine.Object.DestroyImmediate(picture.GetComponent<Collider>());
            picture.transform.SetParent(pivot, false);
            // A quad shows its face to -z; turned round, it faces out of the wall like the frame's front.
            picture.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, FrameDepth + CanvasProud), Quaternion.Euler(0f, 180f, 0f));
            picture.transform.localScale = new Vector3(canvas.x, canvas.y, 1f);
            Dress(picture, materials.Painting(scene, canvas, mirrored));
            return pivot;
        }

        static void Dress(GameObject part, Material material) {
            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        // ---------------------------------------------------------------- painting

        /// <summary>Draws <paramref name="scene"/> into a new texture (rows count up from the bottom).</summary>
        static Texture2D Paint(Scene scene, int width, int height, bool mirrored) {
            var pixels = new Color[width * height];
            int seed = (int)scene * 7919 + width * 31 + height;
            var random = new System.Random(seed);
            float[] grain = new float[width * height];
            for (int i = 0; i < grain.Length; i++)
                grain[i] = (float)random.NextDouble() * 2f - 1f;
            float aspect = width / (float)height;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) {
                float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                // The brush wobble: every edge is drawn a little off its line, as a hand would.
                float wu = u + (Noise(u * BrushWobbleFrequency, v * BrushWobbleFrequency, seed) - 0.5f) * 2f * BrushWobble;
                float wv = v + (Noise(u * BrushWobbleFrequency, v * BrushWobbleFrequency, seed + 1) - 0.5f) * 2f * BrushWobble;
                Color c = Sample(scene, mirrored ? 1f - wu : wu, wv, aspect);
                // Horizontal brush strokes: grain smeared along x.
                float stroke = 0f;
                for (int k = 0; k < StrokeLength; k++)
                    stroke += grain[y * width + (x + k) % width];
                c *= 1f + stroke / StrokeLength * Grain;
                // Aged varnish, and the edges darker than the middle.
                c *= Color.Lerp(Color.white, VarnishColor, VarnishAmount);
                float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                c *= 1f - EdgeDarkening * edge * edge * edge;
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
            Scene.SnowPeaks => SnowPeaks(u, v, aspect),
            Scene.WheatFields => WheatFields(u, v, aspect),
            _ => StormCoast(u, v, aspect),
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

        /// <summary>The field colours of <see cref="WheatFields"/>, from ripe wheat to fallow green.</summary>
        static readonly int[] FieldColours = { 0xC9A24B, 0x9BA55A, 0xD8B865, 0x7E8F45, 0xB88E3E };

        /// <summary>The cypresses of <see cref="WheatFields"/>: where each stands across the canvas and how tall it is (shares of the canvas).</summary>
        static readonly (float u, float height)[] Cypresses = { (0.72f, 0.2f), (0.765f, 0.26f), (0.8f, 0.17f) };

        /// <summary>Late afternoon over a patchwork of fields, a farmhouse on the rise and a stand of cypresses.</summary>
        static Color WheatFields(float u, float v, float aspect) {
            Color c = Vertical(v, 0.5f, 1f, Hex(0xF3D9A4), Hex(0x8FB3CF));
            c = Cloud(c, u, v, aspect, 0.62f, 0.84f, 0.08f, 0.45f);
            c = Hill(c, u, v, 0.53f, 0.025f, 1.3f, 0.2f, Hex(0x8A9A6A));
            if (v < 0.5f) {
                // Rows of fields, wider towards the viewer, their boundaries slanting across the slope.
                float row = 1f / (v + 0.12f);
                int index = Mathf.FloorToInt(row * 1.3f + u * 0.9f + Mathf.Sin(u * 5f) * 0.3f);
                c = Hex(FieldColours[((index % FieldColours.Length) + FieldColours.Length) % FieldColours.Length]);
                // Furrows: faint darker lines along each field.
                if (Mathf.Repeat(row * 9f + u * 6f, 1f) < 0.18f)
                    c = Color.Lerp(c, Hex(0x5E5A2E), 0.25f);
            }
            // The farmhouse: cream walls under a red roof.
            if (Mathf.Abs(u - 0.26f) < 0.05f && v > 0.47f && v < 0.53f) c = Hex(0xE8DCC0);
            if (Triangle(u, v, 0.2f, 0.53f, 0.32f, 0.53f, 0.26f, 0.58f)) c = Hex(0xA0442C);
            if (Mathf.Abs(u - 0.245f) < 0.008f && v > 0.48f && v < 0.505f) c = Hex(0x4A3424);
            // Cypresses: tall dark flames on the right.
            foreach ((float cx, float h) in Cypresses)
                if (Sq((u - cx) * aspect / 0.022f) + Sq((v - 0.47f - h * 0.5f) / (h * 0.5f)) < 1f)
                    c = Color.Lerp(Hex(0x2E3B24), Hex(0x46573A), Mathf.Clamp01((u - cx) * 30f + 0.5f));
            return c;
        }

        /// <summary>A grey squall over a dark sea, a lighthouse on the cliff throwing its beam out over the water.</summary>
        static Color StormCoast(float u, float v, float aspect) {
            Color c = Vertical(v, 0.45f, 1f, Hex(0x7D868C), Hex(0x39424C));
            // Storm clouds: soft dark masses drifting across the upper sky.
            if (v > 0.5f) {
                float mass = Noise(u * 4f, v * 7f, 17) * 0.65f + Noise(u * 9f, v * 15f, 23) * 0.35f;
                c = Color.Lerp(c, Hex(0x2A3038), Mathf.Clamp01((mass - 0.45f) * 3f) * 0.75f);
            }
            // The lighthouse's beam, fanning out to the right and fading.
            const float lampU = 0.18f, lampV = 0.675f;
            float dx = (u - lampU) * aspect, dy = v - lampV;
            if (dx > 0f && Mathf.Abs(dy) < dx * 0.09f)
                c = Color.Lerp(c, Hex(0xFFF3C8), 0.35f * Mathf.Clamp01(1f - dx / 1.4f));
            if (v < 0.42f) {
                c = Vertical(v, 0f, 0.42f, Hex(0x1E3134), Hex(0x4E6866));
                // Whitecaps.
                if (Noise(u * 26f, v * 60f, 31) > 0.78f)
                    c = Color.Lerp(c, Hex(0xD9E2DE), 0.55f);
            }
            // The cliff on the left, grass along its top.
            float cliff = 0.48f - Mathf.Max(0f, u - 0.28f) * 1.6f + (Noise(u * 12f, 0.5f, 41) - 0.5f) * 0.03f;
            if (v < cliff) c = v > cliff - 0.02f ? Hex(0x56603F) : Color.Lerp(Hex(0x2F2A26), Hex(0x4A423A), Noise(u * 20f, v * 20f, 43));
            // The lighthouse: banded red and white, its lamp room lit.
            float halfWidth = 0.022f - (v - 0.47f) * 0.03f;
            if (Mathf.Abs(u - lampU) * aspect < halfWidth && v > 0.47f && v < 0.66f)
                c = Mathf.FloorToInt(v * 32f) % 2 == 0 ? Hex(0xE9E4D8) : Hex(0xA33A2E);
            if (Mathf.Abs(u - lampU) < 0.014f && v >= 0.66f && v < 0.69f) c = Hex(0xFFE7A0);
            if (Triangle(u, v, lampU - 0.02f, 0.69f, lampU + 0.02f, 0.69f, lampU, 0.715f)) c = Hex(0x2B2522);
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

        /// <summary>A two-lobed cloud, <paramref name="cover"/> of the way to white.</summary>
        static Color Cloud(Color under, float u, float v, float aspect, float cu, float cv, float size, float cover = 0.85f) {
            float d = Mathf.Min(Mathf.Sqrt(Sq((u - cu) * aspect) + Sq((v - cv) * 2.2f)),
                Mathf.Sqrt(Sq((u - cu - size * 0.6f) * aspect) + Sq((v - cv - size * 0.25f) * 2.2f)));
            return d < size ? Color.Lerp(under, Color.white, cover) : under;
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

        /// <summary>Smooth value noise in 0..1 over the plane, repeatable for a <paramref name="seed"/>.</summary>
        static float Noise(float x, float y, int seed) {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Lattice(x0, y0, seed), b = Lattice(x0 + 1, y0, seed), c = Lattice(x0, y0 + 1, seed), d = Lattice(x0 + 1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Lattice(int x, int y, int seed) {
            unchecked {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)x * 0x85EBCA77u ^ (uint)y * 0xC2B2AE3Du;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                return (h & 0xFFFFu) / 65535f;
            }
        }

        static float Sq(float x) => x * x;

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
