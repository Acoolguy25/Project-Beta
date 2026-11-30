using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// The wall paintings of the hotel and the mansion: landscapes and a still life drawn in code (so there is no
    /// licensing to track) and saved as textures and URP Lit materials next to the hotel's map. Each scene is a few
    /// masses of colour, but painted, not stamped: ridges, clouds and foliage follow layered noise rather than
    /// sine waves and straight lines, every edge is pushed about by a brush wobble, strokes leave a grain along them,
    /// broad dabs break up each flat area, and an aged varnish warms the picture and darkens its edges, so a canvas
    /// reads as oil, not clip-art. <see cref="Hang"/> puts one in a wooden frame flat on a wall.
    /// </summary>
    public static class MM_HotelPaintings {
        public enum Scene { SunsetHills, Harbour, MoonlitLake, AlpineValley, WheatFields, StormCoast, StillLife, AutumnWood }

        public static readonly Scene[] All = (Scene[])Enum.GetValues(typeof(Scene));

        /// <summary>Texture pixels per canvas metre: enough to stay crisp across a room, small on disk.</summary>
        const int PixelsPerMetre = 256;
        /// <summary>How much the brush grain lightens or darkens a pixel (0..1).</summary>
        const float Grain = 0.28f;
        /// <summary>How many pixels a brush stroke smears the grain along (horizontal strokes).</summary>
        const int StrokeLength = 9;
        /// <summary>
        /// Broad brush dabs, so no area is one flat colour: how much each one lightens or darkens the paint under it
        /// (0..1), and how many fit across the canvas's height.
        /// </summary>
        const float DabStrength = 0.09f, DabFrequency = 26f;
        /// <summary>The warmest and the coolest a dab turns the paint (multipliers); each dab lands somewhere between.</summary>
        static readonly Color DabWarm = new(1.05f, 1f, 0.93f), DabCool = new(0.95f, 0.99f, 1.06f);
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
        const int BrushVersion = 3;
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
                // Broad dabs: a soft patch lighter or darker, and warmer or cooler, every few centimetres.
                float dab = Noise(u * DabFrequency * aspect, v * DabFrequency, seed + 2) * 2f - 1f;
                float tone = Noise(u * DabFrequency * aspect * 0.7f, v * DabFrequency * 0.7f, seed + 3);
                c *= 1f + dab * DabStrength;
                c *= Color.Lerp(DabCool, DabWarm, tone);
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
            Scene.AlpineValley => AlpineValley(u, v, aspect),
            Scene.WheatFields => WheatFields(u, v, aspect),
            Scene.StormCoast => StormCoast(u, v, aspect),
            Scene.StillLife => StillLife(u, v, aspect),
            _ => AutumnWood(u, v, aspect),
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

        /// <summary>
        /// A high valley in summer: hazy blue ranges with snow on their crests, each nearer one darker and greener (air
        /// between), a ragged band of spruce along the valley floor, and a meadow in front.
        /// </summary>
        static Color AlpineValley(float u, float v, float aspect) {
            Color c = Vertical(v, 0.4f, 1f, Hex(0xEDE3CC), Hex(0x86A3C2));
            c = SoftClouds(c, u, v, aspect, 0.72f, 11, 0.22f);
            // The far range: tall and pale, snow where it stands highest, lit on its left flanks.
            float far = 0.58f + 0.45f * Ridge(u * 2.2f, 51);
            if (v < far) {
                float slope = Ridge(u * 2.2f + 0.02f, 51) - Ridge(u * 2.2f - 0.02f, 51);
                c = Color.Lerp(Hex(0x8E9CB4), Hex(0xB7C1D1), Mathf.Clamp01(0.5f - slope * 6f));
                float snow = Mathf.Clamp01((v - 0.64f) * 12f) * Mathf.Clamp01((v - far + 0.07f) * 30f + Noise(u * 40f, v * 30f, 53) - 0.5f);
                c = Color.Lerp(c, Hex(0xF2F4F2), snow);
            }
            // The middle range: lower, blue-green, softer.
            float middle = 0.47f + 0.1f * Ridge(u * 3.1f + 4f, 57);
            if (v < middle)
                c = Color.Lerp(Hex(0x5F7470), Hex(0x76887E), Mathf.Clamp01((v - 0.3f) * 4f));
            // The spruce along the valley floor: a dark, ragged band.
            float trees = 0.34f + 0.035f * Noise(u * 60f, 0.5f, 59) + 0.02f * Noise(u * 140f, 0.5f, 61);
            if (v < trees)
                c = Color.Lerp(Hex(0x26382B), Hex(0x33473A), Noise(u * 90f, v * 40f, 63));
            // The meadow, warm green in the evening light, darker towards the bottom edge.
            float meadow = 0.26f + 0.03f * Ridge(u * 1.6f + 9f, 67);
            if (v < meadow)
                c = Color.Lerp(Hex(0x4C6A34), Hex(0x8A9A52), Mathf.Clamp01(v / meadow) * Noise(u * 12f, v * 18f, 69) + 0.2f);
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

        /// <summary>The blooms of <see cref="StillLife"/>: centre (shares of the canvas), radius (of its height) and colour.</summary>
        static readonly (float u, float v, float radius, int colour)[] Blooms = {
            (0.36f, 0.66f, 0.075f, 0xB8402F), (0.47f, 0.74f, 0.07f, 0xE9DDB8), (0.56f, 0.63f, 0.065f, 0xD58A3A),
            (0.41f, 0.81f, 0.055f, 0x8A2E3B), (0.29f, 0.58f, 0.05f, 0xE2C26A), (0.52f, 0.55f, 0.05f, 0xC9584A),
        };
        /// <summary>The leaves of <see cref="StillLife"/>, behind the blooms: centre, half length and half width (of the height), turn (radians).</summary>
        static readonly (float u, float v, float length, float width, float turn)[] Leaves = {
            (0.3f, 0.7f, 0.07f, 0.025f, 0.7f), (0.6f, 0.71f, 0.07f, 0.025f, -0.6f), (0.48f, 0.6f, 0.06f, 0.02f, 1.3f), (0.25f, 0.52f, 0.06f, 0.02f, 2.4f),
        };

        /// <summary>Where the stems of <see cref="StillLife"/> leave the jug (shares of the canvas), and their half width (of the height).</summary>
        static readonly Vector2 JugMouth = new(0.44f, 0.52f);
        const float StemWidth = 0.006f;

        /// <summary>
        /// Flowers in a pale glazed jug on a wooden table against a dark wall, lit from the left, with a pear beside
        /// it: the kind of still life a dining room hangs.
        /// </summary>
        static Color StillLife(float u, float v, float aspect) {
            // The wall: warm umber, lighter round where the light falls.
            float light = Mathf.Clamp01(1f - Mathf.Sqrt(Sq((u - 0.35f) * aspect * 0.8f) + Sq(v - 0.65f)) * 1.4f);
            Color c = Color.Lerp(Hex(0x241A13), Hex(0x5A4430), light * light);
            // The table top and its front edge.
            const float tableTop = 0.3f, tableEdge = 0.2f;
            if (v < tableTop)
                c = v > tableEdge
                    ? Color.Lerp(Hex(0x5B3B22), Hex(0x8A5E37), Mathf.Clamp01(1f - Mathf.Abs(u - 0.4f) * 1.6f) * Noise(u * 30f, v * 4f, 71))
                    : Color.Lerp(Hex(0x2A1A10), Hex(0x3F2717), Noise(u * 50f, v * 6f, 73));
            // Leaves, then the blooms over them, each shaded from its lit upper left.
            foreach ((float lu, float lv, float length, float width, float turn) in Leaves) {
                float dx = (u - lu) * aspect, dy = v - lv;
                float along = dx * Mathf.Cos(turn) + dy * Mathf.Sin(turn), across = -dx * Mathf.Sin(turn) + dy * Mathf.Cos(turn);
                if (Sq(along / length) + Sq(across / width) < 1f)
                    c = Color.Lerp(Hex(0x2F4A2A), Hex(0x587A42), Mathf.Clamp01(0.5f - across / width * 0.5f));
            }
            // Stems from the jug's mouth to each bloom.
            foreach (var (stemU, stemV, _, _) in Blooms) {
                float sx = (u - JugMouth.x) * aspect, sy = v - JugMouth.y, ex = (stemU - JugMouth.x) * aspect, ey = stemV - JugMouth.y;
                float along = Mathf.Clamp01((sx * ex + sy * ey) / (ex * ex + ey * ey));
                if (Sq(sx - ex * along) + Sq(sy - ey * along) < Sq(StemWidth))
                    c = Hex(0x3A5530);
            }
            foreach ((float bu, float bv, float radius, int colour) in Blooms) {
                float dx = (u - bu) * aspect, dy = v - bv;
                float edge = radius * (0.85f + 0.3f * Noise(Mathf.Atan2(dy, dx) * 2f + bu * 10f, bv * 10f, 75));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < edge) {
                    float lit = Mathf.Clamp01(0.55f - (dx - dy) / radius * 0.45f);
                    c = Color.Lerp(Hex(colour) * 0.55f, Color.Lerp(Hex(colour), Color.white, 0.15f), lit);
                    // Petal folds: darker rings round the heart.
                    c *= 1f - 0.12f * Mathf.Clamp01(Mathf.Sin(d / radius * 14f) * 0.5f + 0.5f) * (d / radius);
                }
            }
            // The jug: a round body and a neck, pale glaze, lit on its left, with a highlight.
            float jx = (u - 0.44f) * aspect;
            float body = Sq(jx / 0.13f) + Sq((v - 0.38f) / 0.13f);
            bool neck = Mathf.Abs(jx) < 0.055f && v > 0.44f && v < 0.54f;
            if (v > tableTop - 0.04f && (body < 1f || neck)) {
                c = Color.Lerp(Hex(0x8E9A9A), Hex(0xD8DED6), Mathf.Clamp01(0.6f - jx / 0.13f * 0.5f));
                if (Sq((jx + 0.06f) / 0.02f) + Sq((v - 0.43f) / 0.035f) < 1f)
                    c = Color.Lerp(c, Color.white, 0.6f);
            }
            // The pear on the table, right of the jug, and its shadow.
            float px = (u - 0.68f) * aspect;
            if (Sq(px / 0.09f) + Sq((v - 0.235f) / 0.025f) < 1f && v < tableTop)
                c *= 0.6f;
            float pear = Mathf.Min(Sq(px / 0.055f) + Sq((v - 0.28f) / 0.055f), Sq(px / 0.035f) + Sq((v - 0.345f) / 0.04f));
            if (pear < 1f)
                c = Color.Lerp(Hex(0x7E8A2C), Hex(0xD3BE55), Mathf.Clamp01(0.6f - px / 0.055f * 0.5f));
            return c;
        }

        /// <summary>The trunks of <see cref="AutumnWood"/>: where each stands across the canvas, how wide it is and how far it leans.</summary>
        static readonly (float u, float width, float lean)[] Trunks = {
            (0.08f, 0.035f, 0.02f), (0.21f, 0.022f, -0.015f), (0.33f, 0.014f, 0.01f), (0.62f, 0.016f, -0.01f), (0.74f, 0.026f, 0.02f), (0.9f, 0.04f, -0.02f),
        };
        /// <summary>The autumn leaves of <see cref="AutumnWood"/>, from deep red to pale gold.</summary>
        static readonly int[] Foliage = { 0x8C2F1C, 0xB5552A, 0xD08A36, 0xE0B357, 0x9A6B2A };

        /// <summary>A path into a beech wood in autumn: low gold light between the trunks, the canopy turning, leaves on the ground.</summary>
        static Color AutumnWood(float u, float v, float aspect) {
            // The light far down the path, pale gold, fading to a grey-blue sky over the canopy.
            float glow = Mathf.Clamp01(1f - Mathf.Sqrt(Sq((u - 0.48f) * aspect * 0.7f) + Sq(v - 0.42f)) * 1.6f);
            Color c = Color.Lerp(Vertical(v, 0.3f, 1f, Hex(0xA69A7A), Hex(0x8C98A4)), Hex(0xF2DDA0), glow);
            // Distant trunks, faint in the haze.
            if (Mathf.Repeat(u * 23f + Noise(v * 3f, u * 4f, 81) * 0.6f, 1f) < 0.12f && v > 0.3f)
                c = Color.Lerp(c, Hex(0x6E6656), 0.35f * (1f - glow));
            // The canopy: clumps of leaves, thick overhead and thinning towards the light, their edges soft.
            float clump = Noise(u * 9f * aspect, v * 9f, 83) * 0.6f + Noise(u * 24f * aspect, v * 24f, 85) * 0.4f;
            float leaves = Mathf.Clamp01((clump - (0.68f - (v - 0.4f) * 1.1f + glow * 0.2f)) * 8f);
            if (leaves > 0f) {
                int pick = Mathf.Clamp(Mathf.FloorToInt(Noise(u * 6f * aspect, v * 6f, 87) * Foliage.Length), 0, Foliage.Length - 1);
                c = Color.Lerp(c, Color.Lerp(Hex(Foliage[pick]), Hex(Foliage[pick]) * 0.7f, Noise(u * 40f, v * 40f, 89)), leaves);
            }
            // The ground: leaf litter, lighter in the middle where the path runs off towards the light.
            const float ground = 0.32f;
            if (v < ground) {
                c = Color.Lerp(Hex(0x4A2E1A), Hex(0x9A5A2A), Noise(u * 30f * aspect, v * 60f, 91));
                float path = Mathf.Abs(u - 0.48f - (ground - v) * 0.25f) / (0.02f + (ground - v) * 0.9f);
                if (path < 1f)
                    c = Color.Lerp(c, Hex(0xC79A5E), (1f - path) * 0.7f);
            }
            // The near trunks: grey bark, lit on the side facing the light.
            foreach ((float tu, float width, float lean) in Trunks) {
                float centre = tu + (v - 0.5f) * lean, dx = (u - centre) * aspect;
                if (Mathf.Abs(dx) < width * (1.1f - v * 0.25f) && v > 0.16f - width) {
                    float side = Mathf.Sign(0.48f - centre) * dx / width;
                    c = Color.Lerp(Hex(0x3C3833), Hex(0x8C8679), Mathf.Clamp01(0.45f + side * 0.45f)) * (0.9f + 0.2f * Noise(u * 10f, v * 80f, 93));
                }
            }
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

        /// <summary>
        /// A cloud round (<paramref name="cu"/>, <paramref name="cv"/>), up to <paramref name="cover"/> of the way to white:
        /// a soft, ragged mass (layered noise) that fades out at its edge rather than a cut-out shape.
        /// </summary>
        static Color Cloud(Color under, float u, float v, float aspect, float cu, float cv, float size, float cover = 0.85f) {
            float d = Mathf.Sqrt(Sq((u - cu) * aspect) + Sq((v - cv) * 2.2f)) / size;
            float puff = Noise(u * 14f * aspect, v * 20f, 7) * 0.6f + Noise(u * 34f * aspect, v * 48f, 9) * 0.4f;
            float amount = Mathf.Clamp01((1.15f - d + (puff - 0.5f) * 0.9f) * 2.5f);
            // Lit from above: its underside a little grey.
            Color body = Color.Lerp(Color.Lerp(Color.white, under, 0.35f), Color.white, Mathf.Clamp01((v - cv) / size * 2f + 0.6f));
            return Color.Lerp(under, body, amount * cover);
        }

        /// <summary>Thin, drifting cloud over a whole sky above <paramref name="from"/>: <paramref name="cover"/> of the way to white at most.</summary>
        static Color SoftClouds(Color under, float u, float v, float aspect, float from, int seed, float cover) {
            if (v < from) return under;
            float mass = Noise(u * 3f * aspect, v * 9f, seed) * 0.65f + Noise(u * 8f * aspect, v * 22f, seed + 1) * 0.35f;
            return Color.Lerp(under, Color.white, Mathf.Clamp01((mass - 0.5f) * 3f) * cover * Mathf.Clamp01((v - from) * 6f));
        }

        /// <summary>A ridge line in about -1..1 along <paramref name="x"/>: layered noise, broad swells with smaller peaks on them.</summary>
        static float Ridge(float x, int seed) =>
            (Noise(x, 0.5f, seed) * 0.6f + Noise(x * 2.7f, 0.5f, seed + 1) * 0.28f + Noise(x * 7.3f, 0.5f, seed + 2) * 0.12f) * 2f - 1f;

        /// <summary>
        /// A rolling hill line at <paramref name="height"/> (swell amplitude, frequency and phase), filled below; the
        /// line wanders with a little noise too, so no two humps are alike.
        /// </summary>
        static Color Hill(Color under, float u, float v, float height, float amplitude, float frequency, float phase, Color color, bool where = true) {
            float line = height + amplitude * Mathf.Sin((u * frequency + phase) * Mathf.PI * 2f) + amplitude * 0.5f * Ridge(u * frequency * 3f + phase, 13);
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
