using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Universes.UniverseData.classic_horror.Client;

namespace Universes.UniverseData.classic_horror.Editor {
    /// <summary>
    /// The set pieces of the minigames: a starter cord on the pack boat's own outboard, and the chains and padlocks on the
    /// bell. The pack has no chain or padlock, so they are modelled here from lathed and swept meshes (saved as mesh
    /// assets) and lit like everything else; nothing is a Unity primitive and nothing glows.
    /// </summary>
    public static partial class CH_Authoring {
        static readonly Color CordGrip = new(0.85f, 0.5f, 0.12f), EngineRubber = new(0.04f, 0.04f, 0.045f);
        /// <summary>The starter cord is pale, weathered rope, so it reads against the black cowl in a lantern's light.</summary>
        static readonly Color CordRope = new(0.72f, 0.66f, 0.52f), ExtensionWood = new(0.34f, 0.23f, 0.14f);
        static readonly Color ChainIron = new(0.17f, 0.17f, 0.18f), LockBrass = new(0.62f, 0.45f, 0.18f);

        /// <summary>
        /// The pack outboard on <c>lo_Prop_Boat_A</c>, measured from its mesh (metres, the mesh's own frame: +x aft, -z the
        /// motor's side): where the starter cord leaves the cowling, and where on the tiller arm a hand at the helm holds it.
        /// </summary>
        static class Outboard {
            public static readonly Vector3 CordAnchor = new(0.05f, 2.22f, -0.75f);
            /// <summary>Where the grip hangs, from the fairlead: below it and a little further out.</summary>
            public static readonly Vector3 CordDrop = new(0f, -0.26f, -0.1f);
            public const float CordLength = 0.3f, CordRadius = 0.011f, CordStandOff = 0.1f, GripLength = 0.13f, GripRadius = 0.024f;
            public const float FairleadRadius = 0.028f, FairleadDepth = 0.02f;
            public const int CordSegments = 6;
            /// <summary>The tiller arm: the part of the mesh above this height and aft of <see cref="TillerSearchFrom"/>; its forward-most vertices are the grip.</summary>
            public const float TillerAbove = 1.6f, TillerSearchFrom = -2f, TillerGripSpan = 0.18f;
            /// <summary>
            /// The tiller extension, from the tiller's end: how far toward the bow, how high and how far inboard its top is (so
            /// a skipper standing beside it holds it at her hip), its pole's radius, and its rubber grip's length and radius.
            /// </summary>
            public const float ExtensionForward = 0.35f, ExtensionRise = 0.3f, ExtensionInboard = 0.03f, ExtensionRadius = 0.013f;
            public const float ExtensionGripLength = 0.16f, ExtensionGripRadius = 0.018f, ExtensionHingeRadius = 0.024f;
        }

        /// <summary>How thick (radius, metres) the tiller extension's grip is: Mara's fingers close round this.</summary>
        internal const float TillerExtensionGripRadius = Outboard.ExtensionGripRadius;

        /// <summary>Sizes of the chains and padlocks on the bell.</summary>
        static class BellLocks {
            public const float BellRadius = 0.19f, Height = 0.33f, Standoff = 0.03f;
            public const int Links = 13;
            public const float LinkLength = 0.075f, LinkWidth = 0.046f, LinkTube = 0.0105f;
            public const float PadlockWidth = 0.06f, PadlockHeight = 0.11f, PadlockDepth = 0.026f, ShackleRadius = 0.032f, ShackleTube = 0.0085f;
            /// <summary>How far the crown padlock lies over from upright (degrees), shackle up at the crown, body on the bell's front shoulder.</summary>
            public const float CrownLockTilt = 55f;
            /// <summary>How far each strap is turned from across the altar (degrees), so the two cross over the bell's crown.</summary>
            public const float StrapTurn = 25f;
        }

        /// <summary>The altar's dressing: its frontal, the waterline the flood left on it, a linen runner and two candlesticks.</summary>
        static class AltarDress {
            public static readonly Color Frontal = new(0.22f, 0.06f, 0.07f), Orphrey = new(0.36f, 0.27f, 0.12f), Linen = new(0.55f, 0.51f, 0.43f);
            public const float OrphreyWidth = 0.07f, OrphreyAt = 0.36f, SuperfrontalDepth = 0.12f, FringeStep = 0.025f, FringeLength = 0.045f;
            /// <summary>
            /// The flood line is one line across the whole frontal: every piece samples it in the frontal's own metres, with
            /// this seed and these noise frequencies (cycles per metre), so it runs on unbroken over the gold bands.
            /// </summary>
            public const float FloodSeed = 41.3f, FloodBroad = 3f, FloodFine = 14f;
            /// <summary>
            /// The cloth texture: texels per metre (each piece gets a texture of its own proportions, so the weave is the same
            /// size on a wide frontal and a narrow band), the most texels a side may have, the weave's period in texels, and
            /// how far the weave and the mottling (cycles per metre) move the colour.
            /// </summary>
            public const float TexelsPerMetre = 480f;
            public const int MaxTexels = 1024, MinTexels = 16, WeavePeriod = 4;
            public const float Weave = 0.06f, Mottle = 0.18f, MottleScale = 6f;
            /// <summary>
            /// Below the flood line the cloth is this much darker, fading in over <c>StainSoftness</c> metres; the line wanders
            /// this far (metres) and leaves a soft darker tide mark of about this width.
            /// </summary>
            public const float Stained = 0.45f, StainSoftness = 0.03f, TideWander = 0.035f, TideMark = 0.35f, TideMarkWidth = 0.008f;
            /// <summary>The frontal hangs in soft vertical folds this far apart (metres), shading the cloth by up to this much.</summary>
            public const float FoldSpacing = 0.19f, FoldShade = 0.09f;
            /// <summary>How far the folds wander from even spacing (a share of a fold) and how quickly (cycles per metre).</summary>
            public const float FoldWander = 0.45f, FoldWanderScale = 2.3f;
            /// <summary>How far the flood came up the frontal (metres from the floor), how thick the cloth is, and how far the runner hangs down each end and how wide it is.</summary>
            public const float TideHeight = 0.35f, Cloth = 0.012f, RunnerDrop = 0.18f, RunnerWidth = 0.42f;
            public const float CandlestickHeight = 0.34f, CandleHeight = 0.22f, CandlestickInset = 0.16f, CandlestickMetallic = 0.75f, CandlestickSmoothness = 0.3f;
            /// <summary>Old, darkened brass: the padlocks' bright brass on a stick's end caps read as glowing orange discs.</summary>
            public static readonly Color CandlestickBrass = new(0.34f, 0.26f, 0.14f);
            /// <summary>The fallen candlestick lies on its side this high (its base's radius), this far back and turned this far (degrees).</summary>
            public const float FallenLift = 0.035f, FallenBack = 0.05f, FallenTurn = 30f;
            /// <summary>The fringe's threads: how much of each step is thread, how much shorter the shortest is, the seed of their hashed lengths, and the alpha cut-off.</summary>
            public const float ThreadFill = 0.45f, ThreadRagged = 0.3f, ThreadSeed = 40f, FringeCutoff = 0.5f;
        }

        /// <summary>How thick the altar's cloths are (the story set lays the bell on top of them).</summary>
        internal const float AltarClothThickness = AltarDress.Cloth;

        /// <summary>
        /// Dresses an altar of <paramref name="width"/> x <paramref name="depth"/> whose top is <paramref name="top"/> above
        /// <paramref name="floor"/>: a wine frontal on the nave side with a dark tide band at its foot (the flood reached the
        /// altar), a linen runner across the top hanging over both ends, and two brass candlesticks, one knocked over.
        /// The group's forward is <paramref name="nave"/>.
        /// </summary>
        internal static void DressAltar(Transform parent, Vector3 floor, Vector3 nave, float top, float width, float depth) {
            var dress = new GameObject("Altar dressing").transform;
            dress.SetParent(parent, false);
            dress.SetPositionAndRotation(floor, Quaternion.LookRotation(nave));
            float front = depth * 0.5f + AltarDress.Cloth;
            // One cloth from the floor to the top, hanging in folds, the flood's stain woven into its texture (a ragged line,
            // darker below); two gold orphreys and a superfrontal band along the top, as an altar frontal is made. Each piece
            // is painted over its own rectangle of the frontal (metres, from its left foot), so the stain runs on across them.
            float tide = AltarDress.TideHeight;
            Material frontal = Cloth("AltarFrontal", AltarDress.Frontal, new Rect(0f, 0f, width, top), tide, folds: true);
            Material trim = Cloth("AltarOrphrey", AltarDress.Orphrey, new Rect(0f, 0f, width, AltarDress.SuperfrontalDepth), 0f, folds: false);
            Material linen = Cloth("AltarLinen", AltarDress.Linen, new Rect(0f, 0f, width + AltarDress.Cloth * 2f, AltarDress.RunnerWidth), 0f, folds: false);
            Shape("Frontal", PrimitiveType.Cube, dress, new Vector3(0f, top * 0.5f, front), new Vector3(width, top, AltarDress.Cloth), frontal);
            // Two narrow bands of old gold near the ends (a single wide band down the middle reads as a ribboned box), and a
            // fringe under the superfrontal.
            foreach (float side in new[] { -1f, 1f }) {
                float centre = side * width * AltarDress.OrphreyAt;
                // A cube's +Z face runs its texture from +X: the cloth's left foot, as seen from the nave, is the +X end.
                var band = new Rect(width * 0.5f - centre - AltarDress.OrphreyWidth * 0.5f, 0f, AltarDress.OrphreyWidth, top);
                Material orphrey = Cloth(side < 0f ? "AltarOrphreyLeft" : "AltarOrphreyRight", AltarDress.Orphrey, band, tide, folds: true);
                Shape("Orphrey", PrimitiveType.Cube, dress, new Vector3(centre, top * 0.5f, front + AltarDress.Cloth * 0.6f),
                    new Vector3(AltarDress.OrphreyWidth, top, AltarDress.Cloth * 0.4f), orphrey);
            }
            // One strip of thread, cut out of a texture (threads of uneven length), not a row of separate boxes.
            Shape("Fringe", PrimitiveType.Quad, dress, new Vector3(0f, top - AltarDress.SuperfrontalDepth - AltarDress.FringeLength * 0.5f, front + AltarDress.Cloth * 1.3f),
                new Vector3(width, AltarDress.FringeLength, 1f), Fringe(width), new Vector3(0f, 180f, 0f));
            Shape("Superfrontal", PrimitiveType.Cube, dress, new Vector3(0f, top - AltarDress.SuperfrontalDepth * 0.5f, front + AltarDress.Cloth * 1.2f),
                new Vector3(width + AltarDress.Cloth * 2f, AltarDress.SuperfrontalDepth, AltarDress.Cloth * 0.5f), trim);
            // The runner lies along the top to the altar's edges and hangs down its ends; it does not run on past them.
            float runnerLength = width + AltarDress.Cloth * 2f;
            Shape("Runner", PrimitiveType.Cube, dress, new Vector3(0f, top + AltarDress.Cloth * 0.5f, 0f), new Vector3(runnerLength, AltarDress.Cloth, AltarDress.RunnerWidth), linen);
            foreach (float end in new[] { -1f, 1f })
                Shape("Runner end", PrimitiveType.Cube, dress, new Vector3(end * (width * 0.5f + AltarDress.Cloth), top - AltarDress.RunnerDrop * 0.5f, 0f),
                    new Vector3(AltarDress.Cloth, AltarDress.RunnerDrop, AltarDress.RunnerWidth), linen);
            // Duller than the padlocks' brass: polished caps on a lying stick mirrored the chapel's green sky as lime spots.
            Material brass = Metal("CandlestickBrass", AltarDress.CandlestickBrass, AltarDress.CandlestickMetallic, AltarDress.CandlestickSmoothness);
            float x = width * 0.5f - AltarDress.CandlestickInset;
            Candlestick(dress, new Vector3(-x, top, 0f), Quaternion.identity, brass, withCandle: true);
            // The other lies where it fell when the water came in.
            Candlestick(dress, new Vector3(x, top + AltarDress.FallenLift, -AltarDress.FallenBack), Quaternion.Euler(0f, AltarDress.FallenTurn, 90f), brass, withCandle: false);
        }

        /// <summary>
        /// A woven cloth of <paramref name="colour"/> as a lit material, painted for the piece that covers
        /// <paramref name="area"/> of the frontal (metres from its left foot): a fine weave, soft mottling, optional folds,
        /// and below <paramref name="tide"/> metres (0 for none) the flood's stain with a soft tide mark.
        /// </summary>
        static Material Cloth(string name, Color colour, Rect area, float tide, bool folds) {
            string texturePath = Root + "/Materials/" + name + ".png";
            int Texels(float metres) => Mathf.Clamp(Mathf.RoundToInt(metres * AltarDress.TexelsPerMetre), AltarDress.MinTexels, AltarDress.MaxTexels);
            int wide = Texels(area.width), high = Texels(area.height);
            var texture = new Texture2D(wide, high, TextureFormat.RGB24, false);
            float seed = 0f;
            foreach (char letter in name) seed = (seed * 31f + letter) % 997f; // stable across runs, unlike string hashes
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++) {
                    // Where this texel lies on the frontal, in metres.
                    float across = area.xMin + (x + 0.5f) / wide * area.width, up = area.yMin + (y + 0.5f) / high * area.height;
                    bool warp = ((x / AltarDress.WeavePeriod) + (y / AltarDress.WeavePeriod)) % 2 == 0;
                    float shade = 1f + (warp ? AltarDress.Weave : -AltarDress.Weave) * 0.5f
                        + (Mathf.PerlinNoise(seed + across * AltarDress.MottleScale, seed + up * AltarDress.MottleScale) - 0.5f) * AltarDress.Mottle;
                    if (folds) {
                        // Cloth does not fall in even pleats: the phase drifts along the width, so folds bunch and spread.
                        float drift = (Mathf.PerlinNoise(across * AltarDress.FoldWanderScale, seed) - 0.5f) * 2f * AltarDress.FoldWander;
                        float depth = Mathf.Lerp(0.5f, 1f, Mathf.PerlinNoise(seed, across * AltarDress.FoldWanderScale));
                        shade *= 1f + AltarDress.FoldShade * depth * Mathf.Cos((across / AltarDress.FoldSpacing + drift) * 2f * Mathf.PI);
                    }
                    if (tide > 0f) {
                        // Two octaves from the shared flood seed: the line wanders irregularly, the same on every piece.
                        float wander = (Mathf.PerlinNoise(AltarDress.FloodSeed + across * AltarDress.FloodBroad, AltarDress.FloodSeed) - 0.5f) * 2f
                            + (Mathf.PerlinNoise(AltarDress.FloodSeed + across * AltarDress.FloodFine, AltarDress.FloodSeed * 2f) - 0.5f);
                        float line = tide + wander * AltarDress.TideWander, below = line - up;
                        // Darker below the line, fading in over a few centimetres, and darker still towards the floor.
                        float soaked = Mathf.SmoothStep(0f, 1f, below / AltarDress.StainSoftness) * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(below / line));
                        shade *= 1f - AltarDress.Stained * soaked;
                        float mark = below / AltarDress.TideMarkWidth;
                        shade *= 1f - AltarDress.TideMark * Mathf.Exp(-mark * mark);
                    }
                    texture.SetPixel(x, y, colour * shade);
                }
            System.IO.File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            Material material = Material(name, Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A repeatable value in [0, 1) for <paramref name="index"/>: unrelated between neighbours, unlike Perlin noise.</summary>
        static float Hash01(int index, float seed) => Mathf.Repeat(Mathf.Sin(index * 12.9898f + seed * 78.233f) * 43758.5453f, 1f);

        /// <summary>
        /// The fringe under the superfrontal, <paramref name="width"/> metres long: gold threads of uneven length on a
        /// cut-out texture (alpha-clipped), so it is one quad, not a box per thread.
        /// </summary>
        static Material Fringe(float width) {
            string texturePath = Root + "/Materials/AltarFringe.png";
            int wide = Mathf.Clamp(Mathf.RoundToInt(width * AltarDress.TexelsPerMetre), AltarDress.MinTexels, AltarDress.MaxTexels);
            int high = Mathf.Max(AltarDress.MinTexels, Mathf.RoundToInt(AltarDress.FringeLength * AltarDress.TexelsPerMetre));
            int step = Mathf.Max(2, Mathf.RoundToInt(AltarDress.FringeStep * AltarDress.TexelsPerMetre));
            var texture = new Texture2D(wide, high, TextureFormat.RGBA32, false);
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int x = 0; x < wide; x++) {
                int thread = x / step;
                bool onThread = x % step < step * AltarDress.ThreadFill;
                // Each thread hangs from the top (v = 1) down to its own length.
                // A hash, not smooth noise: neighbouring threads are unrelated lengths, as a worn fringe is.
                float length = 1f - AltarDress.ThreadRagged * Hash01(thread, AltarDress.ThreadSeed);
                for (int y = 0; y < high; y++) {
                    float v = y / (float)(high - 1);
                    bool lit = onThread && v >= 1f - length;
                    float shade = 0.85f + 0.15f * v; // darker towards the frayed ends
                    texture.SetPixel(x, y, lit ? new Color(AltarDress.Orphrey.r * shade, AltarDress.Orphrey.g * shade, AltarDress.Orphrey.b * shade, 1f) : clear);
                }
            }
            System.IO.File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            // Clamped (the threads do not wrap into the top row), and mip levels keep the threads' coverage, so the fringe
            // does not thin to nothing a few metres off.
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = AltarDress.FringeCutoff;
            importer.SaveAndReimport();
            Material material = Material("AltarFringe", Color.white);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", AltarDress.FringeCutoff);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", 0f); // seen from either side
            material.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A brass candlestick; a fallen one has lost its candle (a stick with a candle in it, lying down, reads as a torch).</summary>
        static void Candlestick(Transform parent, Vector3 foot, Quaternion lie, Material brass, bool withCandle) {
            var stick = new GameObject("Candlestick").transform;
            stick.SetParent(parent, false);
            stick.localPosition = foot;
            Shape("Base", PrimitiveType.Cylinder, stick, new Vector3(0f, 0.012f, 0f), new Vector3(0.11f, 0.012f, 0.11f), brass);
            Shape("Stem", PrimitiveType.Cylinder, stick, new Vector3(0f, AltarDress.CandlestickHeight * 0.5f, 0f), new Vector3(0.03f, AltarDress.CandlestickHeight * 0.5f, 0.03f), brass);
            Shape("Drip pan", PrimitiveType.Cylinder, stick, new Vector3(0f, AltarDress.CandlestickHeight, 0f), new Vector3(0.075f, 0.008f, 0.075f), brass);
            if (!withCandle) { stick.localRotation = lie; return; }
            var candle = new GameObject("Candle").transform;
            candle.SetParent(stick, false);
            candle.localPosition = new Vector3(0f, AltarDress.CandlestickHeight + 0.008f, 0f);
            FitHeight(Model(KayKitDungeon + "candle_thin.fbx", candle, "ItemCandleWax", new Color(0.86f, 0.82f, 0.7f)), AltarDress.CandleHeight);
            stick.localRotation = lie; // laid down only once built: the candle is sized standing
        }

        static Material Metal(string name, Color colour, float metallic, float smoothness) {
            Material material = Material(name, colour);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Piece(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 angles = default, Vector3? scale = null) {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localEulerAngles = angles;
            piece.transform.localScale = scale ?? Vector3.one;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;
            return piece;
        }

        /// <summary>A round part from its rings: each is (height, half width, half depth) in metres.</summary>
        static Mesh Turned(string name, params Vector3[] rings) => LatheMesh(name, rings, 1f);

        /// <summary>
        /// A chain link: a tube swept round a stadium (two half circles joined by straight sides) in the XY plane, long
        /// side along Y. <paramref name="length"/> is the straight part; with zero it is a plain ring.
        /// </summary>
        static Mesh LinkMesh(string name, float length, float width, float tube) {
            const int Path = 40, Around = 10;
            string path = Root + "/Materials/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            float radius = width * 0.5f, half = length * 0.5f;
            Vector3 Centre(float t, out Vector3 tangent) {
                // Perimeter split: two straights of `length`, two half circles of pi * radius.
                float arc = Mathf.PI * radius, total = 2f * length + 2f * arc, d = t * total;
                if (d < length) { tangent = Vector3.up; return new Vector3(radius, -half + d, 0f); }
                d -= length;
                if (d < arc) { float a = d / radius; tangent = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f); return new Vector3(Mathf.Cos(a) * radius, half + Mathf.Sin(a) * radius, 0f); }
                d -= arc;
                if (d < length) { tangent = Vector3.down; return new Vector3(-radius, half - d, 0f); }
                d -= length;
                { float a = d / radius; tangent = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f); return new Vector3(-Mathf.Cos(a) * radius, -half - Mathf.Sin(a) * radius, 0f); }
            }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= Path; i++) {
                Vector3 centre = Centre(Mathf.Min(i / (float)Path, 0.9999f), out Vector3 tangent);
                Vector3 side = Vector3.forward, up = Vector3.Cross(tangent, side).normalized;
                for (int j = 0; j < Around; j++) {
                    float a = j * Mathf.PI * 2f / Around;
                    vertices.Add(centre + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * tube);
                }
            }
            for (int i = 0; i < Path; i++)
                for (int j = 0; j < Around; j++) {
                    int a = i * Around + j, b = i * Around + (j + 1) % Around, c = a + Around, d = b + Around;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// The ferry's engine is the outboard the pack's boat already carries (<c>lo_Prop_Boat_A</c> models one on the
        /// transom). All it lacks for the minigame is a starter cord, so this hangs one off the cowling's outboard face: a
        /// slack cord and a bright T-grip, in the boat's own frame so it sails with her (and follows the hull's mirroring).
        /// </summary>
        internal static GameObject BuildPullCord(Transform ferry) {
            var root = new GameObject("Outboard pull cord").transform;
            root.SetParent(ferry, false);
            root.localPosition = Outboard.CordAnchor;
            Material rubber = Metal("EngineRubber", EngineRubber, 0f, 0.3f), grip = Metal("EngineCord", CordGrip, 0f, 0.4f);
            Material rope = Metal("EngineRope", CordRope, 0f, 0.15f);
            Mesh run = Turned("CHEngineCord", new Vector3(0f, Outboard.CordRadius, Outboard.CordRadius), new Vector3(Outboard.CordLength, Outboard.CordRadius, Outboard.CordRadius));
            // A round fairlead on the cowl's face (-z is outboard), where the cord comes out.
            Piece("Cord fairlead", root, Turned("CHEngineFairlead", new Vector3(-0.012f, Outboard.FairleadRadius, Outboard.FairleadRadius),
                new Vector3(0.008f, Outboard.FairleadRadius, Outboard.FairleadRadius), new Vector3(Outboard.FairleadDepth, Outboard.FairleadRadius * 0.6f, Outboard.FairleadRadius * 0.6f)),
                rubber, Vector3.zero, new Vector3(-90f, 0f, 0f));
            // The cord: straight out of the fairlead, then sagging down to the grip, as short runs along a curve.
            Vector3 start = Vector3.forward * -Outboard.FairleadDepth, handle = Outboard.CordDrop;
            Vector3 outOfCowl = start + Vector3.back * Outboard.CordStandOff, intoGrip = handle + Vector3.up * Outboard.CordStandOff;
            Vector3 previous = start;
            for (int i = 1; i <= Outboard.CordSegments; i++) {
                Vector3 next = Bezier(start, outOfCowl, intoGrip, handle, i / (float)Outboard.CordSegments);
                Vector3 span = next - previous;
                Piece($"Cord {i}", root, run, rope, previous, Quaternion.FromToRotation(Vector3.up, span).eulerAngles, new Vector3(1f, span.magnitude / Outboard.CordLength, 1f));
                previous = next;
            }
            Piece("Cord grip", root, Turned("CHEngineGrip", new Vector3(0f, 0.006f, 0.006f), new Vector3(0.008f, Outboard.GripRadius * 0.9f, Outboard.GripRadius * 0.9f),
                new Vector3(Outboard.GripLength * 0.5f, Outboard.GripRadius, Outboard.GripRadius), new Vector3(Outboard.GripLength - 0.008f, Outboard.GripRadius * 0.9f, Outboard.GripRadius * 0.9f),
                new Vector3(Outboard.GripLength, 0.006f, 0.006f)), grip, handle + Vector3.left * (Outboard.GripLength * 0.5f), new Vector3(0f, 0f, -90f));
            return root.gameObject;
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        /// <summary>
        /// Where the pack outboard's tiller grip is, in the boat mesh's own frame (Mara's right hand goes here at the helm):
        /// the middle of the tiller arm's free end.
        /// </summary>
        internal static Vector3 TillerGrip(Mesh hull) => TillerGripBounds(hull).center;

        /// <summary>
        /// A tiller extension on the outboard's tiller: a varnished pole on a rubber hinge at the tiller's end, rising toward the
        /// bow to a rubber grip at hip height, so the skipper steers standing (the tiller itself is down at her knee). Built in
        /// the world at <paramref name="tip"/> and then put on <paramref name="ferry"/>, so it sails with her. Returns the middle
        /// of the grip and the pole's direction (up it), where Mara's right hand holds it.
        /// </summary>
        internal static (Vector3 grip, Vector3 along) BuildTillerExtension(Transform ferry, Vector3 tip, Vector3 bow, Vector3 right) {
            Vector3 top = tip + bow * Outboard.ExtensionForward + Vector3.up * Outboard.ExtensionRise - right * Outboard.ExtensionInboard;
            Vector3 along = (top - tip).normalized;
            float length = Vector3.Distance(tip, top), pole = length - Outboard.ExtensionGripLength;
            Vector3 angles = Quaternion.FromToRotation(Vector3.up, along).eulerAngles;
            Material wood = Metal("TillerExtensionWood", ExtensionWood, 0f, 0.35f), rubber = Metal("EngineRubber", EngineRubber, 0f, 0.3f);
            var root = new GameObject("Tiller extension").transform;
            root.position = tip;
            float r = Outboard.ExtensionRadius, g = Outboard.ExtensionGripRadius, h = Outboard.ExtensionHingeRadius;
            Piece("Hinge", root, Turned("CHTillerHinge", new Vector3(-h, 0.004f, 0.004f), new Vector3(-h * 0.6f, h * 0.8f, h * 0.8f), new Vector3(0f, h, h),
                new Vector3(h * 0.6f, h * 0.8f, h * 0.8f), new Vector3(h, r, r)), rubber, Vector3.zero, angles);
            Piece("Pole", root, Turned("CHTillerExtensionPole", new Vector3(0f, r, r), new Vector3(pole, r, r)), wood, Vector3.zero, angles);
            Piece("Grip", root, Turned("CHTillerExtensionGrip", new Vector3(0f, g * 0.85f, g * 0.85f), new Vector3(0.01f, g, g),
                new Vector3(Outboard.ExtensionGripLength - 0.012f, g, g), new Vector3(Outboard.ExtensionGripLength, g * 0.6f, g * 0.6f),
                new Vector3(Outboard.ExtensionGripLength + 0.004f, 0.004f, 0.004f)), rubber, along * pole, angles);
            root.SetParent(ferry, true);
            return (tip + along * (pole + Outboard.ExtensionGripLength * 0.5f), along);
        }

        /// <summary>The tiller arm's free end, found from the mesh as its forward-most vertices above the gunwale (mesh frame).</summary>
        static Bounds TillerGripBounds(Mesh hull) {
            Vector3[] vertices = hull.vertices;
            bool OnTiller(Vector3 v) => v.y > Outboard.TillerAbove && v.x > Outboard.TillerSearchFrom;
            float tip = float.MaxValue;
            foreach (Vector3 v in vertices) if (OnTiller(v)) tip = Mathf.Min(tip, v.x);
            if (tip == float.MaxValue) throw new System.InvalidOperationException($"{hull.name} has no tiller above {Outboard.TillerAbove} m.");
            Bounds grip = default;
            bool any = false;
            foreach (Vector3 v in vertices) {
                if (!OnTiller(v) || v.x >= tip + Outboard.TillerGripSpan) continue;
                if (any) grip.Encapsulate(v); else { grip = new Bounds(v, Vector3.zero); any = true; }
            }
            return grip;
        }

        /// <summary>Link <paramref name="index"/> of a strap: a half ellipse over the bell, its feet on the altar's top.</summary>
        static Vector3 StrapPoint(int index, float reach, float rise) {
            float t = (index + 0.5f) / BellLocks.Links * Mathf.PI;
            return new Vector3(Mathf.Cos(t) * reach, BellLocks.LinkTube + Mathf.Sin(t) * rise, 0f);
        }

        /// <summary>
        /// The chains and three padlocks holding the bell to the altar: two straps of links crossed over where the bell
        /// stands, one lock at each end and one where they cross. The client hides them when the third lock is picked.
        /// </summary>
        internal static GameObject BuildBellChains(Transform parent, Vector3 altarTop, Vector3 nave) {
            var root = new GameObject("Bell chains").transform;
            root.SetParent(parent, false);
            nave.y = 0f;
            root.SetPositionAndRotation(altarTop, Quaternion.LookRotation(nave.sqrMagnitude > 1e-4f ? nave : Vector3.forward));
            Material iron = Metal("ChainIron", ChainIron, 0.85f, 0.4f), brass = Metal("LockBrass", LockBrass, 0.9f, 0.6f);
            Mesh link = LinkMesh("CHChainLink", BellLocks.LinkLength, BellLocks.LinkWidth, BellLocks.LinkTube);
            const float Reach = BellLocks.BellRadius + BellLocks.Standoff, Rise = BellLocks.Height + BellLocks.Standoff;
            // Each strap is a half ellipse over the bell; links alternate a quarter turn about the strap's direction.
            for (int strap = 0; strap < 2; strap++) {
                var arc = new GameObject($"Strap {strap + 1}").transform;
                arc.SetParent(root, false);
                arc.localEulerAngles = new Vector3(0f, strap == 0 ? BellLocks.StrapTurn : -BellLocks.StrapTurn, 0f);
                for (int i = 0; i < BellLocks.Links; i++) {
                    float t = (i + 0.5f) / BellLocks.Links * Mathf.PI;
                    Vector3 at = StrapPoint(i, Reach, Rise);
                    Vector3 along = new Vector3(-Mathf.Sin(t) * Reach, Mathf.Cos(t) * Rise, 0f).normalized;
                    float roll = i % 2 == 0 ? 0f : 90f;
                    Quaternion face = Quaternion.FromToRotation(Vector3.up, along) * Quaternion.AngleAxis(roll, Vector3.up);
                    Piece($"Link {i + 1}", arc, link, iron, at, face.eulerAngles);
                }
            }
            // Three padlocks, each shackled through a link: one at the foot of each strap, lying on the altar, and one
            // where the straps cross on the bell's crown, hanging down its shoulder towards the nave.
            Mesh body = Turned("CHPadlockBody", new Vector3(0f, 0.045f, 0.02f), new Vector3(0.012f, BellLocks.PadlockWidth * 0.5f, BellLocks.PadlockDepth * 0.5f),
                new Vector3(BellLocks.PadlockHeight * 0.85f, BellLocks.PadlockWidth * 0.5f, BellLocks.PadlockDepth * 0.5f), new Vector3(BellLocks.PadlockHeight, 0.045f, 0.02f));
            Mesh shackle = LinkMesh("CHPadlockShackle", 0.012f, BellLocks.ShackleRadius * 2f, BellLocks.ShackleTube);
            Mesh keyhole = Turned("CHPadlockKeyhole", new Vector3(0f, 0.008f, 0.008f), new Vector3(0.003f, 0.008f, 0.008f), new Vector3(0.006f, 0.003f, 0.003f));
            Material hole = Metal("LockKeyhole", Color.black, 0f, 0.1f);
            // From a lock's root to the top of its shackle: the shackle loops through the link this far out.
            const float ShackleReach = BellLocks.PadlockHeight + 0.018f + BellLocks.ShackleRadius;
            Vector3 foot = StrapPoint(0, Reach, Rise);
            Transform Padlock(int number, Transform strap, Vector3 position, Vector3 angles) {
                var padlock = new GameObject($"Padlock {number}").transform;
                padlock.SetParent(strap, false);
                padlock.localPosition = position;
                padlock.localEulerAngles = angles;
                Piece("Body", padlock, body, brass, Vector3.zero);
                Piece("Shackle", padlock, shackle, iron, new Vector3(0f, BellLocks.PadlockHeight + 0.018f, 0f));
                Piece("Keyhole", padlock, keyhole, hole, new Vector3(0f, BellLocks.PadlockHeight * 0.45f, BellLocks.PadlockDepth * 0.5f), new Vector3(90f, 0f, 0f));
                return padlock;
            }
            // At each foot a lock lies on the altar's top, shackle through the last link, body pointing away from the bell.
            Padlock(1, root.Find("Strap 1"), new Vector3(foot.x + ShackleReach, BellLocks.PadlockDepth * 0.5f, 0f), new Vector3(-90f, 0f, 90f));
            Padlock(2, root.Find("Strap 2"), new Vector3(-(foot.x + ShackleReach), BellLocks.PadlockDepth * 0.5f, 0f), new Vector3(-90f, 0f, -90f));
            // On the crown: tipped forward so it rests on the bell's shoulder instead of standing in the air.
            Vector3 crown = StrapPoint(BellLocks.Links / 2, Reach, Rise);
            Quaternion rest = Quaternion.Euler(-BellLocks.CrownLockTilt, 0f, 0f); // the shackle points up and back to the crown
            Padlock(3, root, crown - rest * (Vector3.up * ShackleReach), rest.eulerAngles);
            return root.gameObject;
        }
    }
}
