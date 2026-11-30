using System.IO;
using System.Linq;
using RyanAssets.Authoring;
using RyanAssets.Platformer;
using RyanAssets.Rounds;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static RyanAssets.Authoring.UniverseAuthoringKit;

namespace Universes.UniverseData.tycoon.Editor {
    /// <summary>
    /// Rebuilds Brick Tycoon's materials, item/pad prefabs, plot bases, item pictures, HUD and start
    /// scene. Safe to re-run (assets are overwritten in place). Models come from the CC0 KayKit packs
    /// under Assets/ThirdParty/KayKit (see CREDITS.md). Build the server runner from an Editor in the
    /// Linux Server profile: <c>-executeMethod Universes.UniverseData.tycoon.Editor.TY_Authoring.BuildServerAssets</c>.
    /// </summary>
    public static partial class TY_Authoring {
        public const string Universe = "tycoon";
        public const string Root = "Assets/Universes/UniverseData/tycoon";
        internal static readonly UniverseAuthoringKit Kit = new(Root);
        const string ServerPrefab = Root + "/Server/TY_ServerRunner.prefab";
        const string KayKit = "Assets/ThirdParty/KayKit";
        const float Radius = 66f;
        const int PlotCount = 6;

        static readonly Color[] PlotColors = {
            // The red plot is a deep crimson: a salmon board vanished against the brick walls around it.
            new(0.31f, 0.62f, 1f), new(0.72f, 0.12f, 0.18f), new(0.36f, 0.84f, 0.45f),
            new(1f, 0.78f, 0.25f), new(0.72f, 0.5f, 1f), new(0.25f, 0.85f, 0.82f)
        };

        [MenuItem("Ryan/Tycoon/Build Client Assets")]
        public static void BuildClientAssets() {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop play mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Kit.EnsureFolders("Prefabs", "Prefabs/Items", "Prefabs/Pads", "Prefabs/Pets", "Materials", "Textures", "Server", "UI", "UI/Pictures");
            TY_HudAuthoring.ImportIcons();
            BuildTextures();
            var p = BuildPrefabs();
            TY_PictureRenderer.RenderAll(p.items);
            BuildStartScene(p);
            RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));
            AssetDatabase.SaveAssets();
            Debug.Log("[Tycoon] Client assets built.");
        }

        public static void BuildClientAssetsBatch() {
            BuildClientAssets();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) RenderPreviews();
        }

        [MenuItem("Ryan/Tycoon/Build Server Assets (Linux Server profile)")]
        public static void BuildServerAssets() {
#if UNITY_SERVER
            Kit.EnsureFolders("Server");
            Kit.BuildServerRunner<Universes.UniverseData.tycoon.Server.TY_ServerRunner>(ServerPrefab, Kit.ServerScene(Universe));
            RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));
            Debug.Log("[Tycoon] Server assets built.");
#else
            throw new System.InvalidOperationException("Switch to the Linux Server build profile (UNITY_SERVER) to build the server runner prefab.");
#endif
        }

        // ---------------------------------------------------------------- textures
        /// <summary>Smooth value noise (0-1) on a <paramref name="cells"/>-square lattice that wraps at the texture's edge, so it tiles.</summary>
        static float TileNoise(float u, float v, int cells, int seed) {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0f, 1f, x - x0), fy = Mathf.SmoothStep(0f, 1f, y - y0);
            float Corner(int cx, int cy) => Hash((cx % cells + cells) % cells + seed * 97, (cy % cells + cells) % cells + seed * 57);
            return Mathf.Lerp(Mathf.Lerp(Corner(x0, y0), Corner(x0 + 1, y0), fx), Mathf.Lerp(Corner(x0, y0 + 1), Corner(x0 + 1, y0 + 1), fx), fy);
        }

        static void BuildTextures() {
            Kit.SaveTexture("Tile", Studded);
            // A mid lawn green mottled by two octaves of smooth, tileable value noise (about 6 m and 1.5 m patches at the
            // lawn's tiling) and a faint grain: sine-wave patches repeated as visible stripes across the open ground.
            Kit.SaveTexture("Grass", (u, v) => {
                float broad = TileNoise(u, v, 6, 0) - 0.5f;
                float fine = TileNoise(u, v, 22, 1) - 0.5f;
                float grain = Hash(Mathf.Floor(u * 256f), Mathf.Floor(v * 256f)) - 0.5f;
                float c = 0.95f + 0.12f * broad + 0.07f * fine + 0.03f * grain;
                // Darker patches lean a touch bluer, lighter ones a touch yellower, like real turf.
                return new Color(0.31f * c * (1f + 0.1f * broad), 0.54f * c, 0.25f * c * (1f - 0.1f * broad));
            }, 256);
            Kit.SaveTexture("Arrows", (u, v) => {
                float x = Mathf.Abs(v - 0.5f);
                float chevron = Mathf.Repeat(u - x * 0.9f, 0.5f);
                return chevron < 0.18f && x < 0.38f ? new Color(1f, 0.85f, 0.2f) : new Color(0.16f, 0.17f, 0.2f);
            });
            Kit.SaveTexture("Brick", (u, v) => {
                float row = Mathf.Floor(v * 8f);
                float x = Mathf.Repeat(u * 4f + (row % 2) * 0.5f, 1f);
                float y = Mathf.Repeat(v * 8f, 1f);
                bool mortar = x < 0.05f || y < 0.1f;
                float n = 0.9f + 0.1f * Hash(Mathf.Floor(u * 4f + (row % 2) * 0.5f), row);
                return mortar ? new Color(0.82f, 0.8f, 0.76f) : new Color(0.72f * n, 0.3f * n, 0.22f * n);
            });
            // Poured concrete slabs: a faint grain, darker saw-cut seams on a 2x2 grid and a soft wear patch per slab.
            Kit.SaveTexture("Concrete", (u, v) => {
                float su = Mathf.Repeat(u * 2f, 1f), sv = Mathf.Repeat(v * 2f, 1f);
                bool seam = su < 0.012f || sv < 0.012f;
                float slab = 0.96f + 0.04f * Hash(Mathf.Floor(u * 2f), Mathf.Floor(v * 2f));
                float grain = 0.93f + 0.07f * Hash(Mathf.Floor(u * 96f), Mathf.Floor(v * 96f));
                float c = seam ? 0.72f : slab * grain;
                return new Color(c, c, c, 1f);
            }, 256);
            // Plaza pavers: running-bond stones with light joints and a little colour drift per stone.
            Kit.SaveTexture("Pavers", (u, v) => {
                float row = Mathf.Floor(v * 6f);
                float x = Mathf.Repeat(u * 3f + (row % 2) * 0.5f, 1f), y = Mathf.Repeat(v * 6f, 1f);
                bool joint = x < 0.03f || y < 0.06f;
                float stone = 0.9f + 0.1f * Hash(Mathf.Floor(u * 3f + (row % 2) * 0.5f), row);
                float grain = 0.95f + 0.05f * Hash(Mathf.Floor(u * 128f), Mathf.Floor(v * 128f));
                float c = joint ? 0.66f : stone * grain;
                return new Color(c, c * 0.98f, c * 0.95f, 1f);
            }, 256);
            Kit.SaveTexture("Stripes", (u, v) => Mathf.Repeat(u + v, 0.5f) < 0.25f ? new Color(1f, 0.82f, 0.1f) : new Color(0.12f, 0.12f, 0.14f));
            // Brick face: soft bevel so a single cube reads as a brick.
            Kit.SaveTexture("BrickFace", (u, v) => {
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float shade = Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0f, 0.12f, edge));
                float grain = 0.94f + 0.06f * Hash(Mathf.Floor(u * 24f), Mathf.Floor(v * 24f));
                return new Color(shade * grain, shade * grain, shade * grain);
            }, 64);
        }

        /// <summary>The plots' concrete, before each takes <see cref="FloorTint"/> of its plot colour.</summary>
        static readonly Color FloorConcrete = new(0.64f, 0.65f, 0.67f);
        const float FloorTint = 0.06f;
        /// <summary>Warm sandstone for the plaza pavers, so the centre reads as a town square, not more plot floor.</summary>
        static readonly Color PlazaColor = new(0.8f, 0.75f, 0.68f);

        internal sealed class Prefabs {
            public GameObject plotBase, ore, coin, chest, crate;
            public GameObject[] items, pads, pets;
            public Material[] plotMats, oreMats, floorMats;
            public Material grass, plaza, stone, kerb, city, space, proto, dungeon, medieval;
        }

        // ---------------------------------------------------------------- KayKit models
        enum Pack { City, Space, Proto, Dungeon, Medieval }

        static string PackPath(Pack pack) => pack switch {
            Pack.City => KayKit + "/CityBuilderBits/Models",
            Pack.Space => KayKit + "/SpaceBaseBits/Models",
            Pack.Dungeon => KayKit + "/DungeonRemastered/Models",
            Pack.Medieval => KayKit + "/MedievalHexagonPack/decoration",
            _ => KayKit + "/PrototypeBits/Models",
        };

        /// <summary>One URP material per KayKit pack: every model in a pack shares its palette texture.</summary>
        static Material PackMaterial(Pack pack) {
            string texture = pack switch {
                Pack.City => "citybits_texture", Pack.Space => "spacebits_texture", Pack.Dungeon => "dungeon_texture", Pack.Medieval => "hexagons_medieval", _ => "prototypebits_texture",
            };
            // The medieval pack keeps its palette with the tiles, not beside the decoration models.
            string texturePath = pack == Pack.Medieval ? $"{KayKit}/MedievalHexagonPack/tiles/base/hexagons_medieval.png" : $"{PackPath(pack)}/{texture}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null) throw new FileNotFoundException($"KayKit texture missing: {texturePath}");
            return Kit.Mat($"KayKit{pack}", Color.white, tex, smoothness: 0.3f);
        }

        static Material Pal(Prefabs p, Pack pack) => pack switch { Pack.City => p.city, Pack.Space => p.space, Pack.Dungeon => p.dungeon, Pack.Medieval => p.medieval, _ => p.proto };

        /// <summary>A KayKit model under <paramref name="parent"/>, largest side <paramref name="size"/> m, base on the parent origin + offset.</summary>
        static GameObject Kay(Prefabs p, Pack pack, string model, Transform parent, float size, Vector3 offset = default, float yaw = 0f, Material overrideMaterial = null) {
            string path = $"{PackPath(pack)}/{model}.fbx";
            var go = Model(path, parent, size, offset, yaw);
            if (go == null) throw new FileNotFoundException("KayKit model missing: " + path);
            var mat = overrideMaterial != null ? overrideMaterial : Pal(p, pack);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
            return go;
        }

        // ---------------------------------------------------------------- prefabs
        static Prefabs BuildPrefabs() {
            var tile = Kit.Tex("Tile");
            var p = new Prefabs {
                // Plain painted colour on the trim and the owner board (a tile texture there read as a grid placeholder).
                plotMats = PlotColors.Select((c, i) => Kit.Mat($"Plot{i}", c, smoothness: 0.35f)).ToArray(),
                // Raw clay -> fired -> glazed -> gold, one stage per upgrader; each stage glows brighter. Plain moulded
                // plastic, no texture: these are toy bricks, and a mortar texture on a studded brick reads as mud.
                oreMats = new[] {
                    Kit.Mat("Ore0", RawBrickColor, smoothness: 0.6f),
                    // Low emission on every stage: brighter ones bloomed to cream and lost the brick's edges and studs.
                    Kit.Mat("Ore1", new Color(1f, 0.52f, 0.12f), emission: 0.12f, smoothness: 0.75f),
                    Kit.Mat("Ore2", new Color(0.2f, 0.55f, 1f), emission: 0.18f, smoothness: 0.85f, metallic: 0.3f),
                    // Deeper gold, glossier and a touch brighter: with little sky to reflect, the metal read as matte yellow plastic.
                    Kit.Mat("Ore3", new Color(1f, 0.72f, 0.16f), emission: 0.16f, smoothness: 0.9f, metallic: 0.9f),
                },
                grass = Tiled(Kit.Mat("Grass", Color.white, Kit.Tex("Grass"), smoothness: 0.1f), 14f, 14f),
                plaza = Tiled(Kit.Mat("Plaza", PlazaColor, Kit.Tex("Pavers"), smoothness: 0.12f), 6f, 6f),
                stone = Tiled(Kit.Mat("Stone", new Color(0.55f, 0.57f, 0.62f), tile, smoothness: 0.2f), 2f, 8f),
                kerb = Kit.Mat("Kerb", new Color(0.7f, 0.6f, 0.45f), smoothness: 0.2f),
                city = PackMaterial(Pack.City),
                space = PackMaterial(Pack.Space),
                proto = PackMaterial(Pack.Proto),
                dungeon = PackMaterial(Pack.Dungeon),
                medieval = PackMaterial(Pack.Medieval),
            };
            // A mid-grey concrete yard with a hint of the plot's colour: the machines and bricks read against it, where the
            // old near-white studded floor glared and flattened everything on it.
            p.floorMats = PlotColors.Select((c, i) => Tiled(Kit.Mat($"PlotFloor{i}", Color.Lerp(FloorConcrete, c, FloorTint), Kit.Tex("Concrete"), smoothness: 0.12f), 4f, 4f)).ToArray();
            var mats = new Mats {
                belt = Tiled(Kit.Mat("Belt", Color.white, Kit.Tex("Arrows"), 0.15f, smoothness: 0.2f), 17f, 1f),
                brickWall = Tiled(Kit.Mat("BrickWall", Color.white, Kit.Tex("Brick")), 10f, 1f),
                steel = Kit.Mat("Steel", new Color(0.55f, 0.58f, 0.64f), smoothness: 0.7f, metallic: 0.8f),
                // Dark steel, not black: wall caps, gate posts and machine feet keep their shading in sun and shade.
                dark = DarkSteel(),
                // One dark steel for every machine frame, so the yard reads as one factory, not a mix of pack palettes.
                frame = Kit.Mat("MachineFrame", new Color(0.3f, 0.32f, 0.36f), smoothness: 0.55f, metallic: 0.6f),
                heap = Kit.Mat("HeapBrick", RawBrickColor, smoothness: 0.6f),
                kiln = Tiled(Kit.Mat("KilnBrick", new Color(0.82f, 0.5f, 0.4f), Kit.Tex("Brick"), smoothness: 0.15f), 1.5f, 1.5f),
                lava = Kit.Mat("FurnaceGlow", new Color(1f, 0.45f, 0.1f), emission: 2.2f),
                gold = Kit.Mat("Gold", new Color(1f, 0.78f, 0.2f), emission: 0.35f, smoothness: 0.85f, metallic: 0.95f),
                claim = Kit.Mat("Claim", new Color(0.3f, 1f, 0.6f), tile, 1.1f),
                // A deeper blue with a softer glow: the bright pastel tile washed out to a pale pane in sunlight.
                collect = Kit.Mat("Collect", new Color(0.15f, 0.5f, 0.95f), tile, 0.55f),
                padReady = Kit.Mat("PadReady", new Color(0.25f, 0.9f, 0.35f), tile, 0.9f),
                // Not yet affordable is a calm warm grey (the lane colour stays on the rim, the price on the tag): four
                // salmon-red slabs read as errors across the plot. Locked is a darker, colder grey.
                padExpensive = Kit.Mat("PadExpensive", new Color(0.66f, 0.63f, 0.58f), tile, 0.08f),
                padLocked = Kit.Mat("PadLocked", new Color(0.36f, 0.38f, 0.43f), tile, 0.02f),
                padForeign = Kit.Mat("PadForeign", new Color(0.62f, 0.64f, 0.68f), tile, 0.1f),
                landmarkBase = Kit.Mat("LandmarkBase", TY_Lanes.Color(TY_ItemKind.Landmark), tile, 0.5f, smoothness: 0.6f, metallic: 0.4f),
            };

            p.plotBase = PlotBase(p, mats);
            p.pads = System.Enum.GetValues(typeof(TY_ItemKind)).Cast<TY_ItemKind>().Select(kind => Pad(kind, mats)).ToArray();
            p.ore = Brick(p.oreMats[0]);
            p.coin = Coin(p);
            p.chest = Chest(p, mats);
            p.crate = Crate();
            p.pets = PetPrefabs();

            p.items = new GameObject[TY_Catalog.Count];
            int dropperTier = 0, upgraderTier = 0;
            for (int i = 0; i < TY_Catalog.Count; i++) {
                var item = TY_Catalog.Items[i];
                if (item.kind == TY_ItemKind.Dropper) p.items[i] = Dropper(p, item, dropperTier++, mats);
                else if (item.kind == TY_ItemKind.Upgrader) p.items[i] = Upgrader(p, item, upgraderTier++, mats);
            }
            p.items[Index("Brick Walls")] = Walls(mats);
            p.items[Index("Street Lamps")] = Lamps(p);
            p.items[Index("Office")] = Building(p, "Office", "building_C");
            p.items[Index("Corner Shop")] = Building(p, "CornerShop", "building_A");
            p.items[Index("Apartments")] = Building(p, "Apartments", "building_H");
            p.items[Index("Wind Farm")] = WindFarm(p);
            p.items[Index("Golden Statue")] = Statue(mats.gold, p.stone);
            p.items[Index("Vault")] = Safe(mats, "Vault", 2f);
            p.items[Index("Big Vault")] = Props(p, "BigVault", Pack.Space, "cargodepot_A", 3.4f);
            p.items[Index("Mega Vault")] = Props(p, "MegaVault", Pack.Space, "basemodule_A", 3.6f);
            p.items[Index("Auto-Collector")] = AutoCollector(p);
            p.items[Index("Bank Tower")] = Building(p, "BankTower", "building_E");
            // Landmarks: each base is the catalog's footprint (TY_Item.size), so they never overlap (tested).
            // The solar panels turn their blue faces towards the gate, where the owner spawns and players pass.
            p.items[Index("Solar Farm")] = Landmark(p, mats, "Solar Farm",
                new LandmarkPart(Pack.Space, "solarpanel", 2.2f, new Vector3(-1.15f, 0f, -1.15f), 180f),
                new LandmarkPart(Pack.Space, "solarpanel", 2.2f, new Vector3(1.15f, 0f, -1.15f), 180f),
                new LandmarkPart(Pack.Space, "solarpanel", 2.2f, new Vector3(-1.15f, 0f, 1.15f), 180f),
                new LandmarkPart(Pack.Space, "solarpanel", 2.2f, new Vector3(1.15f, 0f, 1.15f), 180f));
            // A warehouse with containers waiting at its door.
            p.items[Index("Cargo Port")] = Landmark(p, mats, "Cargo Port",
                new LandmarkPart(Pack.Space, "cargodepot_B", 3.4f, new Vector3(-0.5f, 0f, -0.6f), 180f),
                new LandmarkPart(Pack.Space, "containers_A", 1.7f, new Vector3(1.4f, 0f, 1.4f), 0f),
                new LandmarkPart(Pack.Space, "cargo_B_stacked", 1.3f, new Vector3(-1.5f, 0f, 1.6f), 25f));
            // A garage with its trucks parked out front.
            p.items[Index("Truck Depot")] = Landmark(p, mats, "Truck Depot",
                new LandmarkPart(Pack.Space, "basemodule_garage", 3.2f, new Vector3(0f, 0f, -0.8f), 180f),
                new LandmarkPart(Pack.Space, "spacetruck_large", 2.4f, new Vector3(-1.1f, 0f, 1.3f), 90f),
                new LandmarkPart(Pack.Space, "spacetruck", 1.8f, new Vector3(1.2f, 0f, 1.4f), 90f));
            p.items[Index("Landing Pad")] = Landmark(p, mats, "Landing Pad",
                new LandmarkPart(Pack.Space, "landingpad_large", 4f, Vector3.zero, 0f),
                new LandmarkPart(Pack.Space, "lander_A", 3f, new Vector3(0f, 0.3f, 0f), 180f));
            p.items[Index("Brick Rocket")] = BrickRocket(p, mats);
            BuildDecorations(p);
            return p;
        }

        sealed class Mats {
            public Material belt, brickWall, steel, dark, frame, heap, kiln, lava, gold, claim, collect, padReady, padExpensive, padLocked, padForeign, landmarkBase;
        }

        /// <summary>The upgraders' light-strip colours, cycling by tier (polish, wash, glaze).</summary>
        static readonly Color[] UpgraderColors = { new(1f, 0.45f, 0.35f), new(0.35f, 0.75f, 1f), new(1f, 0.8f, 0.25f) };

        static int Index(string name) {
            int i = System.Array.FindIndex(TY_Catalog.Items, item => item.name == name);
            if (i < 0) throw new System.ArgumentException($"No catalog item named {name}");
            return i;
        }

        /// <summary>
        /// The kiln at the belt's end (local +X is away from the belt): a brick body, a dark steel frame and lintel round
        /// a glowing mouth at the belt's height, a slab roof and a chimney with a steel cap.
        /// </summary>
        static void Kiln(Transform parent, Mats m) {
            Cube("Body", parent, new Vector3(0.5f, 1.6f, 0f), new Vector3(3f, 3.2f, 3.6f), m.kiln);
            Cube("Roof", parent, new Vector3(0.5f, 3.35f, 0f), new Vector3(3.3f, 0.3f, 3.9f), m.frame);
            for (int side = -1; side <= 1; side += 2)
                Cube($"Jamb{side}", parent, new Vector3(-1.02f, 1.05f, side * 1.05f), new Vector3(0.3f, 2.1f, 0.3f), m.frame);
            Cube("Lintel", parent, new Vector3(-1.02f, 2.15f, 0f), new Vector3(0.34f, 0.32f, 2.4f), m.frame);
            NoShadows(Cube("Mouth", parent, new Vector3(-1.04f, 1.0f, 0f), new Vector3(0.1f, 1.9f, 1.8f), m.lava, false));
            Cube("Chimney", parent, new Vector3(1.3f, 4.6f, 1f), new Vector3(0.9f, 2.6f, 0.9f), m.kiln);
            Cube("ChimneyCap", parent, new Vector3(1.3f, 5.95f, 1f), new Vector3(1.1f, 0.18f, 1.1f), m.frame);
        }

        /// <summary>Plot base: floor, belt, furnace, collector, owner sign, claim pad.</summary>
        static GameObject PlotBase(Prefabs p, Mats m) {
            var root = new GameObject("PlotBase");
            var view = root.AddComponent<TY_PlotView>();
            Cube("Floor", root.transform, new Vector3(0f, -0.25f, 0f), new Vector3(TY_Catalog.PlotSize, 0.5f, TY_Catalog.PlotSize), p.floorMats[0]);
            Cube("Trim", root.transform, new Vector3(0f, -0.3f, 0f), new Vector3(TY_Catalog.PlotSize + 1.2f, 0.5f, TY_Catalog.PlotSize + 1.2f), p.plotMats[0]);

            Footing(root.transform, m);

            float len = TY_Catalog.BeltEndX - TY_Catalog.BeltStartX + 2f;
            float mid = (TY_Catalog.BeltEndX + TY_Catalog.BeltStartX) * 0.5f + 1f;
            view.belt = Cube("Belt", root.transform, new Vector3(mid, TY_Catalog.BeltTop * 0.5f, TY_Catalog.BeltZ), new Vector3(len, TY_Catalog.BeltTop, 1.6f), m.belt).GetComponent<Renderer>();
            for (int s = -1; s <= 1; s += 2)
                Cube($"Rail{s}", root.transform, new Vector3(mid, TY_Catalog.BeltTop + 0.15f, TY_Catalog.BeltZ + s * 0.9f), new Vector3(len, 0.3f, 0.2f), m.steel);

            // Furnace: a brick kiln the belt runs into, with a dark arched frame round its glowing mouth and a chimney.
            var furnace = Empty("Furnace", root.transform, TY_Catalog.FurnacePosition);
            Kiln(furnace.transform, m);
            var fire = new GameObject("FireLight", typeof(Light));
            fire.transform.SetParent(furnace.transform, false);
            fire.transform.localPosition = new Vector3(-1.6f, 1.2f, 0f);
            var light = fire.GetComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.55f, 0.2f); light.range = 6f; light.intensity = 2.5f;

            // A pressure plate in a dark steel rim, like the build pads: a bare glowing tile read as a glass pane on the floor.
            PlateWithRim("CollectPad", root.transform, TY_Catalog.CollectPosition, m.collect, m.dark);
            Kay(p, Pack.Proto, "Coin_A", Empty("CollectCoin", root.transform, TY_Catalog.CollectPosition + new Vector3(0f, 0.4f, 0f)).transform, 1.2f)
                .transform.parent.gameObject.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 90f, 0f);

            var sign = Empty("OwnerSign", root.transform, new Vector3(0f, 0f, TY_Catalog.PlotSize * 0.5f + 1.2f));
            Cube("PostL", sign.transform, new Vector3(-5.5f, 2.5f, 0f), new Vector3(0.4f, 5f, 0.4f), m.dark);
            Cube("PostR", sign.transform, new Vector3(5.5f, 2.5f, 0f), new Vector3(0.4f, 5f, 0.4f), m.dark);
            Cube("Board", sign.transform, new Vector3(0f, 5.4f, 0f), new Vector3(11.8f, 2.2f, 0.3f), p.plotMats[0], false);
            // A dark steel frame round the board, so its colour reads as a sign against the walls and lawn behind it.
            Cube("BoardFrame", sign.transform, new Vector3(0f, 5.4f, 0f), new Vector3(12.1f, 2.5f, 0.24f), m.dark, false);
            view.ownerLabel = OwnerLettering(WorldText("Owner", sign.transform, new Vector3(0f, 5.4f, 0.2f), "FREE PLOT", 6f, Color.white, new Vector2(11f, 2f), 180f));
            view.ownerLabelInside = OwnerLettering(WorldText("OwnerInside", sign.transform, new Vector3(0f, 5.4f, -0.2f), "FREE PLOT", 6f, Color.white, new Vector2(11f, 2f)));

            var claim = Empty("ClaimPad", root.transform, TY_Catalog.ClaimPosition);
            PlateWithRim("Pad", claim.transform, Vector3.zero, m.claim, m.dark);
            WorldText("Label", claim.transform, new Vector3(0f, 2.4f, 0f), "CLAIM", 5f, new Color(0.6f, 1f, 0.7f), new Vector2(6f, 3f)).gameObject.FaceCamera();
            view.claimPad = claim;
            view.itemRoot = Empty("Items", root.transform).transform;
            return Kit.Save(root, "", "PlotBase");
        }

        /// <summary>A pad-sized plate (<paramref name="top"/>) set in a slightly wider, lower rim (<paramref name="rim"/>), centred on <paramref name="at"/>.</summary>
        static void PlateWithRim(string name, Transform parent, Vector3 at, Material top, Material rim) {
            Vector3 size = TY_Catalog.PadSize;
            Cube(name + "Rim", parent, at + new Vector3(0f, 0.08f, 0f), new Vector3(size.x + 0.4f, 0.16f, size.z + 0.4f), rim);
            Cube(name, parent, at + new Vector3(0f, 0.11f, 0f), new Vector3(size.x, 0.2f, size.z), top);
        }

        /// <summary>Tile behind a pad sign's item picture: a step lighter than the sign, so dark pictures read.</summary>
        static readonly Color PictureBackColor = new(0.2f, 0.23f, 0.31f, 1f);
        /// <summary>Side (sign units) of that tile: a margin around the picture box (1.2), clear of the text column.</summary>
        const float PictureTile = 1.4f;
        static readonly Color LockBadgeColor = new(0.9f, 0.92f, 0.96f, 1f);
        const float LockBadgeScale = 0.6f;

        /// <summary>Backing of every dark world sign (pads, plates, chest, crate): fully opaque, so nothing behind shows through the text.</summary>
        // Slate, like the HUD's cards: pure black read as holes cut in the world.
        static readonly Color SignBackColor = new(0.12f, 0.135f, 0.19f, 1f);

        /// <summary>
        /// A lane's buy pad with two floating signs: a small price tag seen from afar, and the full card
        /// (picture, name, effect, price, savings bar) that opens when the owner walks up to it.
        /// </summary>
        static GameObject Pad(TY_ItemKind kind, Mats m) {
            Color laneColor = TY_Lanes.Color(kind);
            var laneMat = Kit.Mat($"Lane{kind}", laneColor, Kit.Tex("Tile"), 0.6f, smoothness: 0.4f);
            var root = new GameObject($"Pad{kind}");
            var view = root.AddComponent<TY_ButtonView>();
            var pulse = Empty("Pulse", root.transform);
            view.pulse = pulse.transform;
            view.pad = Cube("Pad", pulse.transform, new Vector3(0f, 0.15f, 0f), new Vector3(TY_Catalog.ButtonSize.x - 0.4f, 0.3f, TY_Catalog.ButtonSize.z - 0.4f), m.padReady, false).GetComponent<Renderer>();
            Cube("Rim", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(TY_Catalog.ButtonSize.x + 0.2f, 0.16f, TY_Catalog.ButtonSize.z + 0.2f), laneMat, false);
            view.affordable = m.padReady; view.expensive = m.padExpensive; view.locked = m.padLocked; view.foreign = m.padForeign;

            // High enough to clear the player standing on the pad and a landmark's preview behind it.
            var sign = Empty("Sign", root.transform, new Vector3(0f, 3.6f, 0f));
            sign.transform.localScale = Vector3.one * 0.85f;
            view.fullSign = sign;
            sign.FaceCamera();
            Panel("Back", sign.transform, Vector3.zero, new Vector2(4.4f, 2.3f), SignBackColor, 0);
            AccentStrip("LaneStrip", sign.transform, new Vector2(4.4f, 2.3f), laneColor);
            // A lighter tile behind the picture, so a dark or thin item (a lamp post) still stands out from the panel.
            Panel("PictureBack", sign.transform, new Vector3(-1.25f, 0.05f, -0.005f), new Vector2(PictureTile, PictureTile), PictureBackColor, 1);
            view.picture = SpriteChild("Picture", sign.transform, new Vector3(-1.25f, 0.05f, -0.01f), null, Color.white, 2);
            view.lockBadge = SpriteChild("LockBadge", sign.transform, new Vector3(-1.25f, 0.05f, -0.015f), TY_HudAuthoring.IconSprite("lock"), LockBadgeColor, 3);
            view.lockBadge.transform.localScale = Vector3.one * LockBadgeScale;
            view.lockBadge.enabled = false;
            // No lane icon on the open sign: the lane strip already carries the colour and the icon sat on the strip.
            view.title = SignText("Title", sign.transform, new Vector3(0.9f, 0.52f, -0.02f), 2.6f, Color.white, FontStyles.Bold, new Vector2(2.45f, 0.6f));
            view.effect = SignText("Effect", sign.transform, new Vector3(0.9f, 0.02f, -0.02f), 1.9f, laneColor, FontStyles.Normal, new Vector2(2.45f, 0.5f));
            view.price = SignText("Price", sign.transform, new Vector3(0.9f, -0.58f, -0.02f), 3.2f, view.affordablePrice, FontStyles.Bold, new Vector2(2.45f, 0.7f));
            SaveBar(view, sign.transform);
            sign.SetActive(false);
            PriceTag(view, root.transform, kind, laneColor);
            return Kit.Save(root, "Pads", $"Pad{kind}");
        }

        /// <summary>Size (metres, before the tag's own scale) of the price tag seen from a distance.</summary>
        static readonly Vector2 PriceTagSize = new(3.2f, 1.25f);
        /// <summary>Font size of the price on the tag: about 11 px cap height at the usual viewing distance.</summary>
        const float PriceTagFontSize = 4.2f;

        /// <summary>The pad's sign from a distance: the lane icon and the price, nothing else.</summary>
        static void PriceTag(TY_ButtonView view, Transform pad, TY_ItemKind kind, Color laneColor) {
            var tag = Empty("PriceTag", pad, new Vector3(0f, 1.9f, 0f));
            tag.transform.localScale = Vector3.one * 0.75f;
            tag.FaceCamera();
            Panel("Back", tag.transform, Vector3.zero, PriceTagSize, SignBackColor, 0);
            AccentStrip("LaneStrip", tag.transform, PriceTagSize, laneColor);
            float left = -PriceTagSize.x * 0.5f;
            SpriteChild("LaneIcon", tag.transform, new Vector3(left + 0.5f, -0.04f, -0.01f), TY_HudAuthoring.IconSprite(TY_Lanes.Icon(kind)), laneColor, 2).transform.localScale = Vector3.one * 0.46f;
            view.compactPrice = SignText("Price", tag.transform, new Vector3(0.32f, -0.04f, -0.02f), PriceTagFontSize, view.affordablePrice, FontStyles.Bold, new Vector2(PriceTagSize.x - 1.15f, 0.9f));
            view.compactSign = tag;
        }

        /// <summary>Savings bar: money green, so it never reads as the sign's lane-coloured edge strip.</summary>
        static readonly Color SaveFillColor = new(0.3f, 0.92f, 0.45f);
        /// <summary>A light track, so the empty part of the bar reads as a bar on the dark sign, not as nothing.</summary>
        static readonly Color SaveTrackColor = new(1f, 1f, 1f, 0.14f);

        /// <summary>A bar along the sign's bottom edge that fills as the owner saves up for the item.</summary>
        static void SaveBar(TY_ButtonView view, Transform sign) {
            // Inset from the sign's edges like the text, so it reads as part of the card rather than a stray block.
            const float width = 3.7f, height = 0.14f, y = -0.9f;
            var bar = Empty("SaveBar", sign, new Vector3(0f, y, -0.015f));
            SpriteChild("Track", bar.transform, Vector3.zero, TY_HudAuthoring.WhiteSprite(), SaveTrackColor, 2).transform.localScale = new Vector3(width, height, 1f);
            // The fill's parent sits on the bar's left end, so scaling it along X grows the bar to the right.
            var fill = Empty("Fill", bar.transform, new Vector3(-width * 0.5f, 0f, -0.005f));
            SpriteChild("Bar", fill.transform, new Vector3(width * 0.5f, 0f, 0f), TY_HudAuthoring.WhiteSprite(), SaveFillColor, 3).transform.localScale = new Vector3(width, height, 1f);
            fill.transform.localScale = new Vector3(0.4f, 1f, 1f);
            view.saveBar = bar;
            view.saveFill = fill.transform;
        }

        /// <summary>Corner radius (metres) of the rounded sign sprite when drawn sliced: the same on every sign.</summary>
        const float SignCorner = 0.25f;

        /// <summary>
        /// A rounded sign panel of <paramref name="size"/> metres. Drawn 9-sliced at scale 1, so the corners keep
        /// their shape on any width or height instead of stretching into ellipses.
        /// </summary>
        static SpriteRenderer Panel(string name, Transform parent, Vector3 position, Vector2 size, Color color, int order) {
            var panel = SpriteChild(name, parent, position, TY_HudAuthoring.SignSprite(), color, order);
            panel.drawMode = SpriteDrawMode.Sliced;
            panel.size = size;
            return panel;
        }

        /// <summary>Height of the coloured accent bar along a sign's top edge.</summary>
        const float AccentHeight = 0.1f;

        /// <summary>
        /// A round-ended accent bar along the top of a panel of <paramref name="panelSize"/>, inset by the corner
        /// radius so its ends never poke past the panel's rounded corners.
        /// </summary>
        static SpriteRenderer AccentStrip(string name, Transform parent, Vector2 panelSize, Color color) {
            var strip = SpriteChild(name, parent, new Vector3(0f, panelSize.y * 0.5f - SignCorner * 0.6f, -0.01f), TY_HudAuthoring.PillSprite(), color, 1);
            strip.drawMode = SpriteDrawMode.Sliced;
            strip.size = new Vector2(Mathf.Max(AccentHeight, panelSize.x - SignCorner * 2f), AccentHeight);
            return strip;
        }

        static SpriteRenderer SpriteChild(string name, Transform parent, Vector3 position, Sprite sprite, Color color, int order) {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return sr;
        }

        /// <summary>
        /// Draws every sprite and text under <paramref name="root"/> over the world's geometry (depth test off). Only for
        /// the machines' own rate plates, which float just above them: a plate half behind the next dropper's hopper read
        /// as a fragment. Which plates show is decided on the client (TY_PlateMask). Pads' price tags and cards keep
        /// their depth (drawn through a machine they read as stickers); TY_BuildPreview hides a tag a machine stands in front of.
        /// </summary>
        static void DrawOnTop(Transform root) {
            Material sprite = OverlaySpriteMaterial();
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sharedMaterial = sprite;
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true)) text.fontSharedMaterial = OverlayFontMaterial(text.fontSharedMaterial);
        }

        const string SignOnTopShader = "Tycoon/Sign On Top";
        const string FontOnTopShader = "TextMeshPro/Mobile/Distance Field Overlay";

        /// <summary>The sign-back material: a sprite shader with no depth test (Shaders/SignOnTop.shader), saved so prefabs keep it.</summary>
        static Material OverlaySpriteMaterial() {
            string path = $"{Root}/Materials/SignOnTop.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) {
                mat = new Material(Shader.Find(SignOnTopShader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(SignOnTopShader);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// A saved copy of a TMP font material on TMP's overlay shader (no depth test). It stays in the ordinary
        /// transparent queue so the text's sorting order, not the queue, puts it over its own sign back.
        /// </summary>
        static Material OverlayFontMaterial(Material font) {
            if (font == null) return null;
            string name = font.name.Replace(" (Instance)", "");
            if (name.EndsWith(" OnTop")) return font;
            string path = $"{Root}/Materials/{name} OnTop.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) {
                mat = new Material(font) { name = name + " OnTop" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(FontOnTopShader);
            mat.CopyPropertiesFromMaterial(font);
            mat.shader = Shader.Find(FontOnTopShader);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static TextMeshPro SignText(string name, Transform parent, Vector3 position, float size, Color color, FontStyles style, Vector2 box) {
            var text = WorldText(name, parent, position, "", size, color, box);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.fontStyle = style;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate; // Inter has no ellipsis glyph
            text.sortingOrder = 3;
            var font = TY_HudAuthoring.Font(style == FontStyles.Bold);
            if (font != null) text.font = font;
            return text;
        }

        /// <summary>A raw brick's moulded red (the first stage, and the heaps in the droppers' hoppers).</summary>
        static readonly Color RawBrickColor = new(0.88f, 0.24f, 0.18f);

        /// <summary>Size of a brick riding the belt.</summary>
        static readonly Vector3 BrickSize = new(1f, 0.46f, 0.56f);
        /// <summary>Width of the light under an upgraded brick, in brick lengths.</summary>
        const float BrickGlowSize = 2.2f;
        /// <summary>Height of that light above the brick's bottom face, so it never flickers into the belt.</summary>
        const float BrickGlowLift = 0.03f;

        /// <summary>
        /// Studs on the brick's top: a 2x4 toy brick (four along, two across). Small studs keep the box the silhouette;
        /// two fat studs made the riding bricks read as round lumps from the camera.
        /// </summary>
        const int BrickStudsAlong = 4, BrickStudsAcross = 2;
        const float StudRadius = 0.085f, StudHeight = 0.08f;

        /// <summary>
        /// The brick body as one mesh (box plus studs), so a stud never needs its own renderer and the client's stage
        /// and skin colours paint the whole brick. The box is centred on the origin; the studs stand on its top.
        /// </summary>
        static Mesh StuddedBrickMesh() {
            string path = Root + "/Models/BrickBody.asset";
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var parts = new CombineInstance[1 + BrickStudsAlong * BrickStudsAcross];
            parts[0] = new CombineInstance { mesh = cube, transform = Matrix4x4.Scale(BrickSize) };
            int part = 1;
            for (int i = 0; i < BrickStudsAlong; i++)
                for (int j = 0; j < BrickStudsAcross; j++) {
                    float x = (i + 0.5f) / BrickStudsAlong * BrickSize.x - BrickSize.x * 0.5f;
                    float z = (j + 0.5f) / BrickStudsAcross * BrickSize.z - BrickSize.z * 0.5f;
                    // The built-in cylinder is 2 m tall and 1 m across, centred.
                    parts[part++] = new CombineInstance {
                        mesh = cylinder,
                        transform = Matrix4x4.TRS(new Vector3(x, BrickSize.y * 0.5f + StudHeight * 0.5f, z), Quaternion.identity,
                            new Vector3(StudRadius * 2f, StudHeight * 0.5f, StudRadius * 2f)),
                    };
                }
            var mesh = new Mesh { name = "BrickBody" };
            mesh.CombineMeshes(parts, true, true);
            mesh.RecalculateBounds();
            Directory.CreateDirectory(Root + "/Models");
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static GameObject Brick(Material mat) {
            var root = new GameObject("Brick");
            var view = root.AddComponent<TY_OreView>();
            var body = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(root.transform, false);
            body.GetComponent<MeshFilter>().sharedMesh = StuddedBrickMesh();
            body.GetComponent<MeshRenderer>().sharedMaterial = mat;
            view.body = body.GetComponent<Renderer>();
            view.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Lies flat just above the belt surface (the brick rides with its bottom on the belt), so the
            // light shows on the dark belt around the brick from any camera angle.
            view.glow = SpriteChild("Glow", root.transform, new Vector3(0f, -BrickSize.y * 0.5f + BrickGlowLift, 0f), TY_HudAuthoring.GlowSprite(), Color.clear, 0);
            view.glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            view.glow.transform.localScale = Vector3.one * (BrickSize.x * BrickGlowSize);
            view.glow.enabled = false;
            return Kit.Save(root, "", "Ore");
        }

        static GameObject Coin(Prefabs p) {
            var root = new GameObject("GoldCoin");
            var spin = Empty("Spin", root.transform, new Vector3(0f, 1.4f, 0f));
            var spinner = spin.AddComponent<Spinner>();
            spinner.degreesPerSecond = new Vector3(0f, 150f, 0f);
            spinner.bobHeight = 0.35f;
            // Leaned back a little, so the spin never shows a bare edge-on sliver; about knee-to-chest high on the
            // avatar (at 1.8 m it filled the foreground whenever the camera passed it).
            var tilt = Empty("Tilt", spin.transform, Vector3.zero);
            tilt.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            // Low emission and a soft light: brighter, the coin bloomed into a featureless yellow ball.
            Kay(p, Pack.Proto, "Coin_A", tilt.transform, 1.4f, new Vector3(0f, -0.7f, 0f), 0f, Kit.Mat("CoinGold", new Color(1f, 0.78f, 0.2f), emission: 0.2f, smoothness: 0.85f, metallic: 0.95f));
            var glow = new GameObject("Glow", typeof(Light));
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.82f, 0.3f); light.range = 5f; light.intensity = 1.5f;
            return Kit.Save(root, "", "GoldCoin");
        }

        static readonly (string model, float size)[] DropperModels = {
            ("structure_low", 3.3f), ("structure_low", 3.4f), ("structure_tall", 4.6f), ("structure_tall", 4.8f),
            ("drill_structure", 5f), ("drill_structure", 5.4f), ("drill_structure", 6.2f),
        };

        /// <summary>
        /// A dropper: a KayKit frame painted one dark steel (the pack's red and purple legs fought the plot's colours),
        /// carrying a steel hopper with a dark rim, heaped with the raw studded bricks it drops. Every tier drops the same
        /// raw brick, so the hopper shows no tier colour (a different rim over the same bricks read as a mismatch); the
        /// tier shows in the frame's size and the "$/s" plate. Origin on the belt line.
        /// </summary>
        static GameObject Dropper(Prefabs p, in TY_Item item, int tier, Mats m) {
            string name = item.name.Replace(" ", "");
            var (model, size) = DropperModels[Mathf.Min(tier, DropperModels.Length - 1)];
            var root = new GameObject(name);
            var frame = Kay(p, Pack.Space, model, root.transform, size, Vector3.zero, 0f, m.frame);
            float top = RendererBounds(frame).max.y;
            float hopper = tier >= 4 ? 2.1f : 1.6f;
            Cube("Hopper", root.transform, new Vector3(0f, top + HopperHeight * 0.5f - 0.15f, 0f), new Vector3(hopper, HopperHeight, hopper), m.steel);
            Cube("Band", root.transform, new Vector3(0f, top + HopperHeight - 0.2f, 0f), new Vector3(hopper + 0.08f, 0.22f, hopper + 0.08f), m.dark);
            BrickHeap(root.transform, new Vector3(0f, top + HopperHeight - 0.15f, 0f), hopper, tier, m.heap);
            PlatedLabel(root.transform, new Vector3(0f, top + HopperHeight + 1.7f, 0f), $"${item.value / item.interval:0.#}/s", RateLabelColor);
            return Kit.Save(root, "Items", name);
        }

        /// <summary>Height (metres) of a dropper's hopper.</summary>
        const float HopperHeight = 0.9f;

        /// <summary>
        /// Raw studded bricks stacked in a hopper's mouth like a toy set: a bottom layer laid in rows and a smaller layer
        /// across it, each brick nudged a little (the same every rebuild) so the stack reads as handled, not a grid.
        /// </summary>
        static void BrickHeap(Transform parent, Vector3 at, float width, int seed, Material mat) {
            var heap = Empty("Heap", parent, at).transform;
            const float scale = 0.6f;
            float length = BrickSize.x * scale, depth = BrickSize.z * scale, height = BrickSize.y * scale;
            int rows = width > 2f ? 3 : 2;
            int index = 0;
            for (int layer = 0; layer < 2; layer++) {
                // The top layer turns a quarter and has one row less, the way bricks are stacked to lock together.
                int layerRows = rows - layer;
                float yaw = layer * 90f;
                for (int row = 0; row < layerRows; row++)
                    for (int col = 0; col < 2; col++, index++) {
                        float a = Hash(seed, index), b = Hash(index, seed + 3f);
                        var brick = new GameObject($"Brick{index}", typeof(MeshFilter), typeof(MeshRenderer));
                        brick.transform.SetParent(heap, false);
                        var cell = new Vector3((col - 0.5f) * (length + 0.04f), 0.1f + height * (layer + 0.5f), (row - (layerRows - 1) * 0.5f) * (depth + 0.05f));
                        brick.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) * cell + new Vector3((a - 0.5f) * 0.06f, 0f, (b - 0.5f) * 0.06f);
                        brick.transform.localRotation = Quaternion.Euler(0f, yaw + (a - 0.5f) * 10f, 0f);
                        brick.transform.localScale = Vector3.one * scale;
                        brick.GetComponent<MeshFilter>().sharedMesh = StuddedBrickMesh();
                        brick.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    }
            }
        }

        /// <summary>
        /// Length of an upgrader tunnel along the belt, as a fraction of the model's size. Upgraders stand
        /// 2.8 m apart; a shorter tunnel leaves a stretch of open belt after each one, so the bricks can be
        /// seen changing colour stage by stage.
        /// </summary>
        const float UpgraderTunnelLength = 0.62f;

        /// <summary>How much of the upgrader's field colour is lightened in its label, so it reads on the dark plate.</summary>
        const float UpgraderLabelLighten = 0.45f;

        public static Color UpgraderLabelColor(Color field) {
            Color light = Color.Lerp(field, Color.white, UpgraderLabelLighten);
            light.a = 1f;
            return light;
        }

        /// <summary>
        /// A KayKit tunnel over the belt, in the droppers' dark steel with a light strip of its stage's colour along the
        /// top; bricks change look as they pass. No glowing pane inside: from above it read as a translucent X decal.
        /// </summary>
        static GameObject Upgrader(Prefabs p, in TY_Item item, int tier, Mats m) {
            string name = item.name.Replace(" ", "");
            var root = new GameObject(name);
            var tunnel = Kay(p, Pack.Space, tier % 2 == 0 ? "tunnel_straight_A" : "tunnel_straight_B", root.transform, 2.6f, Vector3.zero, 0f, m.frame);
            tunnel.transform.localScale = Vector3.Scale(tunnel.transform.localScale, new Vector3(UpgraderTunnelLength, 2.6f, 2.4f));
            var b = RendererBounds(tunnel);
            tunnel.transform.position += Vector3.down * b.min.y;
            b = RendererBounds(tunnel);
            Color stripColor = UpgraderColors[tier % UpgraderColors.Length];
            var band = Kit.Mat($"UpgraderBand{tier % UpgraderColors.Length}", stripColor, emission: 0.35f, smoothness: 0.5f);
            // A thin light strip along the roof, not a slab: a wide band read as a pastel plank lying on the machine.
            Cube("Band", root.transform, new Vector3(b.center.x - root.transform.position.x, b.max.y + 0.03f, 0f), new Vector3(b.size.x * 0.8f, 0.06f, 0.12f), band, false);
            PlatedLabel(root.transform, new Vector3(0f, RendererBounds(tunnel).max.y + 1.1f, 0f), $"x{item.value:0.##}",
                UpgraderLabelColor(stripColor));
            return Kit.Save(root, "Items", name);
        }

        /// <summary>
        /// A low brick footing with a steel cap along the wall line, and brick stubs at the gate: always there, so a fresh
        /// (or reborn) plot reads as a walled lot waiting for its walls rather than a bare slab. The walls item stands on it.
        /// </summary>
        static void Footing(Transform plot, Mats m) {
            const float h = 0.35f, gap = 5f;
            float half = TY_Catalog.PlotSize * 0.5f - 0.3f, seg = (TY_Catalog.PlotSize - gap * 2f) * 0.5f;
            var root = Empty("Footing", plot, Vector3.zero).transform;
            void Run(string name, Vector3 centre, Vector3 size) {
                Cube(name, root, centre + Vector3.up * h * 0.5f, size + Vector3.up * h, m.brickWall);
                Cube(name + "Cap", root, centre + Vector3.up * (h + 0.04f), new Vector3(size.x + 0.08f, 0.08f, size.z + 0.08f), m.dark, false);
            }
            Run("Back", new Vector3(0f, 0f, -half), new Vector3(TY_Catalog.PlotSize, 0f, 0.6f));
            Run("Left", new Vector3(-half, 0f, 0f), new Vector3(0.6f, 0f, TY_Catalog.PlotSize));
            Run("Right", new Vector3(half, 0f, 0f), new Vector3(0.6f, 0f, TY_Catalog.PlotSize));
            for (int side = -1; side <= 1; side += 2) {
                Run($"Front{side}", new Vector3(side * (gap + seg * 0.5f), 0f, half), new Vector3(seg, 0f, 0.6f));
                // A 1 m brick stub either side of the gate, so the entrance is framed even before the walls are bought.
                Cube($"GateStub{side}", root, new Vector3(side * gap, 0.5f, half), new Vector3(1.2f, 1f, 1.2f), m.brickWall);
                Cube($"GateStubCap{side}", root, new Vector3(side * gap, 1.04f, half), new Vector3(1.3f, 0.08f, 1.3f), m.dark, false);
            }
        }

        static GameObject Walls(Mats m) {
            var root = new GameObject("BrickWalls");
            float h = 3f, half = TY_Catalog.PlotSize * 0.5f - 0.3f;
            Cube("Back", root.transform, new Vector3(0f, h * 0.5f, -half), new Vector3(TY_Catalog.PlotSize, h, 0.6f), m.brickWall);
            Cube("Left", root.transform, new Vector3(-half, h * 0.5f, 0f), new Vector3(0.6f, h, TY_Catalog.PlotSize), m.brickWall);
            Cube("Right", root.transform, new Vector3(half, h * 0.5f, 0f), new Vector3(0.6f, h, TY_Catalog.PlotSize), m.brickWall);
            float gap = 5f, seg = (TY_Catalog.PlotSize - gap * 2f) * 0.5f;
            for (int side = -1; side <= 1; side += 2)
                Cube($"Front{side}", root.transform, new Vector3(side * (gap + seg * 0.5f), h * 0.5f, half), new Vector3(seg, h, 0.6f), m.brickWall);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-gap / half, 1), new Vector2(gap / half, 1) })
                Cube("Cap", root.transform, new Vector3(c.x * half, h + 0.3f, c.y * half), new Vector3(1.2f, 0.6f, 1.2f), m.dark);
            return Kit.Save(root, "Items", "BrickWalls");
        }

        static GameObject Lamps(Prefabs p) {
            var root = new GameObject("StreetLamps");
            float r = TY_Catalog.PlotSize * 0.5f - 1.6f;
            (Vector2 spot, float yaw)[] lamps = {
                (new(-1f, -0.35f), 0f), (new(1f, -0.35f), 180f), (new(-1f, 0.45f), 0f), (new(1f, 0.45f), 180f),
                (new(-0.35f, 1f), 90f), (new(0.35f, 1f), 90f),
            };
            for (int i = 0; i < lamps.Length; i++) {
                var lamp = Empty(i == 0 ? TY_PictureRenderer.FocusName : $"Lamp{i}", root.transform, new Vector3(lamps[i].spot.x * r, 0f, lamps[i].spot.y * r));
                Kay(p, Pack.City, "streetlight", lamp.transform, 5.2f, Vector3.zero, lamps[i].yaw);
                var glow = new GameObject("Light", typeof(Light));
                glow.transform.SetParent(lamp.transform, false);
                glow.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                var light = glow.GetComponent<Light>();
                light.type = LightType.Point; light.color = new Color(1f, 0.9f, 0.7f); light.range = 9f; light.intensity = 1.2f;
                light.shadows = LightShadows.None;
            }
            return Kit.Save(root, "Items", "StreetLamps");
        }

        /// <summary>A KayKit city building whose door and shop front face +Z, out toward the player and the gate.</summary>
        static GameObject Building(Prefabs p, string name, string model) {
            var root = new GameObject(name);
            Kay(p, Pack.City, model, root.transform, 8.2f, Vector3.zero, 0f);
            return Kit.Save(root, "Items", name);
        }

        /// <summary>
        /// A steel safe (the first vault) built from primitives: a body in the machines' dark steel, a darker door on the
        /// side facing the belt, a gold dial and handle. The pack's strapped cargo crate it replaces read as dynamite.
        /// </summary>
        static GameObject Safe(Mats m, string name, float size) {
            var root = new GameObject(name);
            float h = size * 0.9f;
            Cube("Body", root.transform, new Vector3(0f, h * 0.5f + 0.1f, 0f), new Vector3(size, h, size), m.frame);
            Cube("Feet", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(size * 0.9f, 0.1f, size * 0.9f), m.dark);
            Cube("Door", root.transform, new Vector3(size * 0.5f + 0.03f, h * 0.5f + 0.1f, 0f), new Vector3(0.06f, h * 0.8f, size * 0.8f), m.dark);
            var dial = Primitive(PrimitiveType.Cylinder, "Dial", root.transform, new Vector3(size * 0.5f + 0.1f, h * 0.58f + 0.1f, -size * 0.12f), new Vector3(0.36f, 0.04f, 0.36f), m.gold);
            dial.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Cube("Handle", root.transform, new Vector3(size * 0.5f + 0.1f, h * 0.42f + 0.1f, size * 0.18f), new Vector3(0.08f, 0.08f, 0.4f), m.gold);
            return Kit.Save(root, "Items", name);
        }

        static GameObject WindFarm(Prefabs p) {
            var root = new GameObject("WindFarm");
            for (int k = -1; k <= 1; k++)
                Kay(p, Pack.Space, "windturbine_tall", Empty($"Turbine{k + 1}", root.transform, new Vector3(0f, 0f, k * 4.5f)).transform, 7f, Vector3.zero, 90f);
            return Kit.Save(root, "Items", "WindFarm");
        }

        /// <summary>
        /// A model-only item. The vaults used to float their name ("BIG VAULT") over the model, but that was faint text
        /// on a bright floor and only repeated the pad sign; their size already tells them apart.
        /// </summary>
        static GameObject Props(Prefabs p, string name, Pack pack, string model, float size) {
            var root = new GameObject(name);
            Kay(p, pack, model, root.transform, size, Vector3.zero, 270f);
            return Kit.Save(root, "Items", name);
        }

        static GameObject AutoCollector(Prefabs p) {
            var root = new GameObject("AutoCollector");
            Kay(p, Pack.Space, "lights", root.transform, 3.2f, Vector3.zero, 270f);
            WorldText("Label", root.transform, new Vector3(0f, 4f, 0f), "AUTO", 2.6f, new Color(0.35f, 1f, 0.6f), new Vector2(4f, 1f)).gameObject.FaceCamera();
            return Kit.Save(root, "Items", "AutoCollector");
        }

        /// <summary>One model of a landmark: pack, model, largest side in metres, offset and yaw on the landmark's base.</summary>
        readonly struct LandmarkPart {
            public readonly Pack pack;
            public readonly string model;
            public readonly float size, yaw;
            public readonly Vector3 offset;
            /// <summary>Replaces the pack's palette (the Brick Rocket is gold), or null.</summary>
            public readonly Material material;

            public LandmarkPart(Pack pack, string model, float size, Vector3 offset, float yaw, Material material = null) {
                this.pack = pack; this.model = model; this.size = size; this.offset = offset; this.yaw = yaw; this.material = material;
            }
        }

        /// <summary>
        /// A landmark: KayKit models on a glowing gold-rimmed base the size of its catalog footprint, with a
        /// small one-line name plate (name and multiplier) over it, so five of them never crowd the plot.
        /// Origin at the base's centre.
        /// </summary>
        static GameObject Landmark(Prefabs p, Mats m, string itemName, params LandmarkPart[] parts) {
            var (root, top) = LandmarkBody(p, m, itemName, parts);
            LandmarkPlate(root.transform, TY_Catalog.Items[Index(itemName)], top);
            return Kit.Save(root, "Items", root.name);
        }

        /// <summary>The base and models of a landmark (not saved yet); returns the root and the models' top.</summary>
        static (GameObject root, float top) LandmarkBody(Prefabs p, Mats m, string itemName, params LandmarkPart[] parts) {
            var item = TY_Catalog.Items[Index(itemName)];
            if (item.size <= 0f) throw new System.ArgumentException($"{itemName} needs a footprint size in TY_Catalog.");
            var root = new GameObject(itemName.Replace(" ", ""));
            NoShadows(Cube("Base", root.transform, new Vector3(0f, LandmarkBaseHeight * 0.5f, 0f), new Vector3(item.size, LandmarkBaseHeight, item.size), m.landmarkBase, false));
            float top = LandmarkBaseHeight;
            foreach (LandmarkPart part in parts) {
                var go = Kay(p, part.pack, part.model, root.transform, part.size, part.offset + Vector3.up * LandmarkBaseHeight, part.yaw, part.material);
                top = Mathf.Max(top, RendererBounds(go).max.y);
            }
            return (root, top);
        }

        /// <summary>Size of a built landmark's name plate: one line, about a third of a pad sign's area.</summary>
        static readonly Vector2 PlateSize = new(3.4f, 0.72f);

        /// <summary>The landmark's colour on its plate: bright, like the ready chest's sign.</summary>
        static Color PlateColor => Color.Lerp(TY_Lanes.Color(TY_ItemKind.Landmark), Color.white, 0.15f);

        /// <param name="top">Height of the models the plate floats over.</param>
        /// <param name="x">Where the plate hangs on the base (x and z in the landmark's space); centred by default.</param>
        static void LandmarkPlate(Transform root, in TY_Item item, float top, float x = 0f, float z = 0f) {
            Transform sign = DarkSign(root, new Vector3(x, top + 0.75f, z), PlateSize, TY_Lanes.Color(TY_ItemKind.Landmark));
            var text = WorldText("Label", sign, new Vector3(0f, -0.03f, -0.02f), $"{item.name.ToUpperInvariant()}  <size=80%>x{item.value:0.##}</size>", 2.4f,
                PlateColor, new Vector2(PlateSize.x - 0.2f, PlateSize.y - 0.1f));
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate; // Inter has no ellipsis glyph
            text.sortingOrder = 3;
            var font = TY_HudAuthoring.Font(true);
            if (font != null) text.font = font;
        }

        const string RocketModel = "Assets/CartoonMilitaryModelPack/OriginalMeshes&Materials/CustomPart/Missiles/ICBM/ICBM_01.fbx";
        const string RocketMaterial = "Assets/CartoonMilitaryModelPack/OriginalMeshes&Materials/CustomPart/Missiles/ICBM/Materials/ICBM_01_BodyTexture.mat";
        /// <summary>Where the launch gantry stands on the Brick Rocket's base (its name plate hangs over it).</summary>
        static readonly Vector3 GantryOffset = new(1.55f, 0f, -1.2f);
        /// <summary>Height of the Brick Rocket: the capstone landmark is the tallest thing on the plot.</summary>
        const float RocketHeight = 8.5f;

        /// <summary>
        /// The Brick Rocket, the last landmark: a tall rocket standing on a launch pad beside a gantry. The
        /// rocket is its own child (TY_RocketView), so clients can launch it when it is built.
        /// </summary>
        static GameObject BrickRocket(Prefabs p, Mats m) {
            var (root, gantryTop) = LandmarkBody(p, m, "Brick Rocket",
                new LandmarkPart(Pack.Space, "landingpad_small", 3.2f, new Vector3(-0.3f, 0f, 0.2f), 0f),
                new LandmarkPart(Pack.Space, "structure_tall", 3.6f, GantryOffset, 90f));
            var view = root.AddComponent<TY_RocketView>();
            var holder = Empty("Rocket", root.transform, new Vector3(-0.3f, LandmarkBaseHeight + 0.25f, 0.2f));
            var model = Model(RocketModel, holder.transform, RocketHeight);
            if (model == null) throw new FileNotFoundException("Rocket model missing: " + RocketModel);
            StandUp(model, holder.transform);
            var material = RocketBody();
            if (material != null) foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => material).ToArray();
            view.rocket = holder.transform;
            view.nozzle = Empty("Nozzle", holder.transform, new Vector3(0f, 0.2f, 0f)).transform;
            // The plate hangs at the gantry's height, not over the rocket's nose: up there it sat on the HUD's
            // player list from the spawn camera.
            LandmarkPlate(root.transform, TY_Catalog.Items[Index("Brick Rocket")], gantryTop, GantryOffset.x, GantryOffset.z);
            return Kit.Save(root, "Items", root.name);
        }

        /// <summary>Brick red, so the Brick Rocket reads as the tycoon's own rocket against the white gantry.</summary>
        static readonly Color RocketRed = new(0.86f, 0.36f, 0.26f);

        /// <summary>
        /// The rocket's body: the military pack's painted texture tinted brick red (its white hull took the
        /// colour; the dark details stay dark), in the tycoon's own Materials folder so the pack stays as it is.
        /// </summary>
        static Material RocketBody() {
            var source = AssetDatabase.LoadAssetAtPath<Material>(RocketMaterial);
            if (source == null) throw new FileNotFoundException("Rocket material missing: " + RocketMaterial);
            Texture texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
            return Kit.Mat("BrickRocketBody", RocketRed, texture as Texture2D, smoothness: 0.45f, metallic: 0.1f);
        }

        /// <summary>Turns a model whose long side lies flat so it stands on <paramref name="holder"/>'s origin, pointing up.</summary>
        static void StandUp(GameObject model, Transform holder) {
            Bounds b = RendererBounds(model);
            if (b.size.y < Mathf.Max(b.size.x, b.size.z)) {
                Vector3 axis = b.size.z >= b.size.x ? Vector3.right : Vector3.forward;
                model.transform.rotation = Quaternion.AngleAxis(b.size.z >= b.size.x ? -90f : 90f, axis) * model.transform.rotation;
                b = RendererBounds(model);
            }
            Vector3 foot = new(b.center.x, b.min.y, b.center.z);
            model.transform.position += holder.position - foot;
        }

        /// <summary>A billboarded dark rounded sign with a coloured top strip, like the buy pads' signs; returns its transform.</summary>
        static Transform DarkSign(Transform parent, Vector3 position, Vector2 size, Color? strip) {
            var sign = Empty("Sign", parent, position);
            sign.FaceCamera();
            Panel("Back", sign.transform, Vector3.zero, size, SignBackColor, 0);
            if (strip.HasValue) AccentStrip("Strip", sign.transform, size, strip.Value);
            return sign.transform;
        }

        /// <summary>Colour of a dropper's "$/s" label.</summary>
        static readonly Color RateLabelColor = new(0.55f, 1f, 0.6f);
        /// <summary>Font size of the droppers' and upgraders' plated labels.</summary>
        const float PlatedLabelSize = 2.2f;
        /// <summary>Room (metres) around a plated label's text, across and down.</summary>
        static readonly Vector2 PlatePadding = new(0.5f, 0.28f);

        /// <summary>
        /// A short label ("$4/s", "x1.5") on a billboarded dark plate sized to its text: plain text over the pale floor and
        /// the sky washes out at mid distance, a plate reads from across the plot.
        /// </summary>
        static TextMeshPro PlatedLabel(Transform parent, Vector3 position, string text, Color color) {
            var label = WorldText("Label", parent, position, text, PlatedLabelSize, color, new Vector2(8f, 2f));
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var font = TY_HudAuthoring.Font(true);
            if (font != null) label.font = font;
            Vector2 textSize = label.GetPreferredValues(text);
            if (textSize.x <= 0f || float.IsNaN(textSize.x)) textSize = new Vector2(text.Length * PlatedLabelSize * 0.17f, PlatedLabelSize * 0.3f);
            Vector2 plate = textSize + PlatePadding;
            // No accent bar: on a plate this small it reads as an empty progress bar; the text colour names the lane.
            Transform sign = DarkSign(parent, position, plate, null);
            label.transform.SetParent(sign, false);
            label.transform.localPosition = new Vector3(0f, -0.04f, -0.02f);
            label.rectTransform.sizeDelta = plate;
            // Drawn over the plate's back (equal orders sort by distance and can hide it).
            label.sortingOrder = 3;
            DrawOnTop(sign);
            return label;
        }

        /// <summary>Height of a landmark's base slab.</summary>
        const float LandmarkBaseHeight = 0.14f;

        /// <summary>
        /// The daily chest: a bobbing gold chest with a light while today's is waiting, a plain one once it
        /// is opened, on a small pad, with a label the client fills in (see <see cref="TY_ChestView"/>).
        /// </summary>
        static GameObject Chest(Prefabs p, Mats m) {
            var root = new GameObject("DailyChest");
            var view = root.AddComponent<TY_ChestView>();
            NoShadows(Cube("Pad", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(TY_Catalog.ChestPadSize, 0.1f, TY_Catalog.ChestPadSize), m.landmarkBase, false));
            var ready = Empty("Ready", root.transform, new Vector3(0f, 0.25f, 0f));
            var spinner = ready.AddComponent<Spinner>();
            spinner.degreesPerSecond = new Vector3(0f, 45f, 0f);
            spinner.bobHeight = 0.2f;
            Kay(p, Pack.Dungeon, "chest_gold", ready.transform, 2.1f);
            view.readyModel = ready;
            var opened = Empty("Opened", root.transform, new Vector3(0f, 0.1f, 0f));
            Kay(p, Pack.Dungeon, "chest", opened.transform, 1.8f);
            view.openedModel = opened;
            var glow = new GameObject("Glow", typeof(Light));
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.82f, 0.3f); light.range = 5f; light.intensity = 3f;
            light.shadows = LightShadows.None;
            view.readyGlow = glow;
            // Ready: no sign, the bobbing gold chest and its light are the call. Opened: a small timer tag
            // counting down to the next chest, a little to the plot's side (-x) so it clears the rebirth pad's sign.
            Transform waiting = DarkSign(root.transform, new Vector3(-0.4f, 2.4f, 0f), new Vector2(2.1f, 0.62f), new Color(0.6f, 0.63f, 0.7f));
            view.waitingSign = waiting.gameObject;
            SpriteChild("Timer", waiting, new Vector3(-0.68f, -0.03f, -0.01f), TY_HudAuthoring.ThemeIcon("timer"), view.waitingColor, 2).transform.localScale = Vector3.one * 0.3f;
            view.waitingLabel = WorldText("Label", waiting, new Vector3(0.18f, -0.03f, -0.02f), "", 1.9f, view.waitingColor, new Vector2(1.5f, 0.55f));
            view.waitingLabel.textWrappingMode = TextWrappingModes.NoWrap;
            // The plates' bold font (and its material): the default font's material does not come along here.
            var font = TY_HudAuthoring.Font(true);
            if (font != null) view.waitingLabel.font = font;
            // Drawn over the sign's back, like the pads' text (equal orders sort by distance and can hide it).
            ((TextMeshPro)view.waitingLabel).sortingOrder = 3;
            waiting.gameObject.SetActive(false);
            return Kit.Save(root, "", "DailyChest");
        }

        static GameObject Statue(Material gold, Material stone) {
            var root = new GameObject("GoldenStatue");
            Cube("Plinth", root.transform, new Vector3(0f, 0.75f, 0f), new Vector3(4f, 1.5f, 4f), stone);
            var figure = Model("Assets/UnityTechnologies/SpaceRobotKyle/Models/KyleRobot.fbx", Empty("Figure", root.transform, new Vector3(0f, 1.5f, 0f)).transform, 4.5f, yaw: 180f);
            if (figure == null) throw new FileNotFoundException("KyleRobot model missing for the Golden Statue.");
            foreach (var r in figure.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => gold).ToArray();
            return Kit.Save(root, "Items", "GoldenStatue");
        }

        // ---------------------------------------------------------------- scene
        static T Override<T>(VolumeProfile profile) where T : VolumeComponent {
            if (!profile.TryGet(out T component)) {
                component = profile.Add<T>(true);
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            return component;
        }

        static VolumeProfile BuildPostProfile() {
            string path = Root + "/Materials/TycoonPost.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var bloom = Override<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.6f);
            var color = Override<ColorAdjustments>(profile);
            // ACES darkens and desaturates: a little exposure and saturation back keeps the toy colours.
            color.postExposure.Override(0.35f);
            color.contrast.Override(12f);
            color.saturation.Override(6f);
            var vignette = Override<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Heights (metres) of the water towers standing between every other pair of plots.</summary>
        static readonly float[] TowerSizes = { 8.5f, 6.5f, 7.5f };

        /// <summary>
        /// A clear blue sky: the procedural skybox at its neutral tint (strong tints turn its horizon yellow-green) with a
        /// little more atmosphere, a darker ground, and an ambient light that matches.
        /// </summary>
        static void BlueSky() {
            Material sky = RenderSettings.skybox;
            if (sky != null) {
                sky.SetColor("_SkyTint", new Color(0.5f, 0.52f, 0.56f));
                sky.SetColor("_GroundColor", new Color(0.33f, 0.38f, 0.34f));
                sky.SetFloat("_AtmosphereThickness", 1f);
                sky.SetFloat("_Exposure", 1.2f);
                EditorUtility.SetDirty(sky);
            }
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.6f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.35f, 0.3f);
            // A light haze from mid-map out, so the hills on the horizon recede instead of crowding the plots.
            RenderSettings.fogColor = new Color(0.78f, 0.84f, 0.92f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 300f;
        }

        /// <summary>Models (and sizes, metres) of the hills and mountains ringing the map, so the plots do not end at a bare horizon.</summary>
        static readonly (string model, float size)[] HorizonPieces = {
            ("mountain_A_grass_trees", 28f), ("hills_A_trees", 22f), ("mountain_B_grass", 26f), ("hills_B_trees", 20f),
            ("mountain_C_grass_trees", 30f), ("hills_C_trees", 21f), ("mountain_A_grass", 27f), ("hills_A", 19f),
            ("mountain_B_grass_trees", 29f), ("hills_B", 20f), ("mountain_C_grass", 26f), ("hills_C", 22f),
        };

        /// <summary>Distance (metres) of the horizon ring from the plaza, and how much each piece varies from it.</summary>
        const float HorizonRadius = 175f, HorizonJitter = 25f;

        /// <summary>
        /// Hills and mountains ringing the map well past the plots, in one muted sage (the pack's lime tops and grey
        /// rock pulled the eye) so they read as distance, hazed further by the fog.
        /// </summary>
        static void Horizon(Prefabs p, Transform parent) {
            var root = Empty("Horizon", parent, Vector3.zero).transform;
            var sage = Kit.Mat("HorizonSage", new Color(0.45f, 0.55f, 0.42f), smoothness: 0.05f);
            for (int i = 0; i < HorizonPieces.Length; i++) {
                (string model, float size) = HorizonPieces[i];
                float angle = (i + 0.25f) * 360f / HorizonPieces.Length;
                float distance = HorizonRadius + HorizonJitter * Hash(i, 7f);
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance + Vector3.down * 0.4f;
                Kay(p, Pack.Medieval, NatureDir + model, Empty($"Hill{i}", root, at).transform, size, Vector3.zero, angle * 2.3f, sage);
            }
        }

        /// <summary>Young trees for the verges and open lawn (the medieval pack's, pot-less).</summary>
        static readonly string[] VergeTrees = { "tree_single_A", "tree_single_B", "trees_A_small", "trees_B_small" };

        /// <summary>The paths from the plaza to the plots: centre (m from the middle), length and width.</summary>
        const float PathCentre = Radius * 0.5f - 2f, PathLength = Radius - 34f, PathWidth = 6f;

        /// <summary>
        /// A path's edges: a low sandstone kerb down each side and, just past it, small seeded clusters of rocks and
        /// young trees every 8-12 m, so the walk to a plot passes planted verges instead of bare, flat lawn.
        /// </summary>
        static void PathEdges(Prefabs p, Transform parent, int index, float angle) {
            Quaternion turn = Quaternion.Euler(0f, angle, 0f);
            Vector3 along = turn * Vector3.forward, right = turn * Vector3.right;
            var root = Empty($"PathEdges{index}", parent, Vector3.zero).transform;
            for (int side = -1; side <= 1; side += 2) {
                var kerb = Cube($"Kerb{side}", root, along * PathCentre + right * side * (PathWidth * 0.5f + 0.15f) + Vector3.up * 0.02f,
                    new Vector3(0.3f, 0.18f, PathLength), p.kerb, false);
                kerb.transform.rotation = turn;
            }
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            var random = new System.Random(31 + index);
            float start = PathCentre - PathLength * 0.5f + 3f, end = PathCentre + PathLength * 0.5f - 4f;
            for (int side = -1; side <= 1; side += 2) {
                for (float at = start + (float)random.NextDouble() * 3f; at < end; at += 8f + (float)random.NextDouble() * 4f) {
                    // Clear of the lamp (22 m) and the bush (18 m) already standing on each side.
                    if (Mathf.Abs(at - 22f) < 1.8f || Mathf.Abs(at - 18f) < 1.5f) continue;
                    Vector3 centre = along * at + right * side * (PathWidth * 0.5f + 2.4f + (float)random.NextDouble() * 0.8f);
                    var cluster = Empty($"Verge{side}_{at:0}", root, centre).transform;
                    // Rocks and young trees, no pots: the potted bush belongs to the paved plaza, and pots on open grass read as stray props.
                    int pieces = 5 + random.Next(4);
                    for (int k = 0; k < pieces; k++) {
                        Vector3 offset = new((float)random.NextDouble() * 2.8f - 1.4f, 0f, (float)random.NextDouble() * 2.8f - 1.4f);
                        float yaw = (float)random.NextDouble() * 360f;
                        float vary = 0.7f + (float)random.NextDouble() * 0.7f;
                        if (random.NextDouble() < 0.6)
                            Kay(p, Pack.Medieval, NatureDir + rocks[random.Next(rocks.Length)], cluster, 0.45f * vary, offset, yaw);
                        else
                            Kay(p, Pack.Medieval, NatureDir + VergeTrees[random.Next(VergeTrees.Length)], cluster, 1.9f * vary, offset, yaw);
                    }
                }
            }
        }

        /// <summary>The dark steel of wall caps, gate posts, machine feet and bench legs (one shared material asset).</summary>
        static Material DarkSteel() => Kit.Mat("Dark", new Color(0.38f, 0.4f, 0.44f), smoothness: 0.35f, metallic: 0.3f);

        /// <summary>A park bench facing <paramref name="yaw"/>: a slatted wooden seat and backrest on two steel legs.</summary>
        static void Bench(Transform spot, float yaw, Material wood, Material steel) {
            spot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int side = -1; side <= 1; side += 2)
                Cube($"Leg{side}", spot, new Vector3(side * 0.85f, 0.22f, 0f), new Vector3(0.1f, 0.44f, 0.5f), steel, false);
            for (int slat = 0; slat < 3; slat++)
                Cube($"Seat{slat}", spot, new Vector3(0f, 0.47f, -0.18f + slat * 0.18f), new Vector3(2.1f, 0.06f, 0.15f), wood, slat == 1);
            // The backrest stands on the side away from the bench's facing (towards the lawn).
            Cube("BackPost", spot, new Vector3(0f, 0.72f, -0.29f), new Vector3(2.1f, 0.04f, 0.04f), steel, false);
            Cube("Back0", spot, new Vector3(0f, 0.68f, -0.3f), new Vector3(2.1f, 0.14f, 0.06f), wood, false);
            Cube("Back1", spot, new Vector3(0f, 0.86f, -0.3f), new Vector3(2.1f, 0.14f, 0.06f), wood, false);
        }

        /// <summary>
        /// The plaza's furniture between the paths: benches in pairs facing the monument, and a ring of potted bushes in
        /// three sizes with every third pot swapped for a street lamp, so the ring does not read as one prop stamped by a loop.
        /// </summary>
        static void PlazaFurniture(Prefabs p, Transform parent) {
            float[] potSizes = { 1.8f, 2.2f, 2.75f };
            // Wood on dark steel legs: the city pack's bench read as a legless orange slab on the paving.
            var wood = Kit.Mat("BenchWood", new Color(0.55f, 0.38f, 0.24f), smoothness: 0.25f);
            var steel = DarkSteel();
            var random = new System.Random(17);
            for (int i = 0; i < PlotCount; i++) {
                float angle = (i + 0.5f) * 360f / PlotCount;
                Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                Vector3 dir = turn * Vector3.forward, right = turn * Vector3.right;
                for (int side = -1; side <= 1; side += 2)
                    Bench(Empty($"Bench{i}{side}", parent, dir * 12.5f + right * side * 1.7f).transform, angle + 180f, wood, steel);
                var spot = Empty($"PlazaPot{i}", parent, dir * 14.6f).transform;
                if (i % 3 == 2) Kay(p, Pack.City, "streetlight", spot, 4.2f, Vector3.zero, angle + 180f);
                else Kay(p, Pack.City, "bush", spot, potSizes[random.Next(potSizes.Length)]);
            }
        }

        /// <summary>
        /// Rocks, young trees and lone big trees scattered over the open grass between the plaza, the plots and the hills, so the
        /// ground between them is not one flat green plane. Kept off the plaza, the paths, the plots and the gap props;
        /// seeded, so a rebuild puts every piece in the same place. Decoration only: no colliders.
        /// </summary>
        static void GroundScatter(Prefabs p, Transform parent) {
            var root = Empty("GroundScatter", parent, Vector3.zero).transform;
            var random = new System.Random(23);
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            string[] trees = { "tree_single_A", "tree_single_B", "trees_A_small", "trees_B_small" };
            int placed = 0;
            for (int attempt = 0; attempt < 900 && placed < 170; attempt++) {
                float angle = (float)random.NextDouble() * 360f;
                float distance = 18f + (float)random.NextDouble() * 132f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                if (!OpenGround(at, angle, distance)) continue;
                double kind = random.NextDouble();
                float yaw = (float)random.NextDouble() * 360f;
                var spot = Empty($"Scatter{placed}", root, at).transform;
                if (kind < 0.45) Kay(p, Pack.Medieval, NatureDir + rocks[random.Next(rocks.Length)], spot, 0.6f + (float)random.NextDouble() * 0.9f, Vector3.zero, yaw);
                else if (kind < 0.8 || distance < 50f) Kay(p, Pack.Medieval, NatureDir + VergeTrees[random.Next(VergeTrees.Length)], spot, 1.8f + (float)random.NextDouble() * 1.2f, Vector3.zero, yaw);
                else Kay(p, Pack.Medieval, NatureDir + trees[random.Next(trees.Length)], spot, 3.5f + (float)random.NextDouble() * 2.5f, Vector3.zero, yaw);
                placed++;
            }
        }

        /// <summary>Whether a scatter piece at <paramref name="at"/> stays clear of the plaza, the paths, the plots and the gap props.</summary>
        static bool OpenGround(Vector3 at, float angle, float distance) {
            if (distance < 17f) return false;
            float step = 360f / PlotCount;
            float fromPlot = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / step) * step));
            // The path to each plot: 6 m wide plus the lamps and bushes along it.
            if (distance < Radius && Mathf.Abs(Mathf.Sin(fromPlot * Mathf.Deg2Rad) * distance) < 7f) return false;
            // The water tower or tree stand in each gap between plots (at 40 m).
            float fromGap = Mathf.Abs(Mathf.DeltaAngle(angle, (Mathf.Floor(angle / step) + 0.5f) * step));
            if (Mathf.Abs(distance - 40f) < 9f && Mathf.Abs(Mathf.Sin(fromGap * Mathf.Deg2Rad) * distance) < 9f) return false;
            for (int i = 0; i < PlotCount; i++) {
                Quaternion turn = Quaternion.Euler(0f, i * step, 0f);
                Vector3 local = Quaternion.Inverse(turn) * (at - turn * Vector3.forward * Radius);
                // The plot square plus its yard of decor outside the gate and a margin.
                if (Mathf.Abs(local.x) < TY_Catalog.PlotSize * 0.5f + 4f && Mathf.Abs(local.z) < TY_Catalog.PlotSize * 0.5f + 9f) return false;
            }
            return true;
        }

        /// <summary>Room (metres, across and up) for the game's name on each face of the plaza's plinth.</summary>
        static readonly Vector2 PlinthTitleBox = new(3.9f, 0.9f);
        /// <summary>Half the plinth's width (metres): where its faces are.</summary>
        const float PlinthHalfWidth = 2.1f;
        /// <summary>Height (metres) of the plinth's steel cap top, where the giant brick sits.</summary>
        const float PlinthTop = 2.25f;

        /// <summary>
        /// The plaza's landmark: a low stone plinth with a steel cap, a giant red studded brick turning on it, and the
        /// game's name in outlined gold on a slate plate set into each of the plinth's four faces (a board floating
        /// above it read as a slab hung in the air; gold straight on the sandstone had no contrast).
        /// </summary>
        static void PlazaCentrepiece(Prefabs p, Transform parent, TY_Map map) {
            var root = Empty("PlazaSign", parent, Vector3.zero).transform;
            map.landmark = root.gameObject;
            var steel = Kit.Mat("MachineFrame", new Color(0.3f, 0.32f, 0.36f), smoothness: 0.55f, metallic: 0.6f);
            // Plain warm sandstone: the shared stone texture's panel lines read as a filing cabinet at this size.
            var sandstone = Kit.Mat("Sandstone", new Color(0.84f, 0.74f, 0.56f), smoothness: 0.25f);
            Primitive(PrimitiveType.Cylinder, "PlinthBase", root, new Vector3(0f, 0.3f, 0f), new Vector3(6f, 0.3f, 6f), sandstone);
            // The cap is 0.4 m wider than the turning brick's longest side, so no corner ever overhangs it.
            Cube("Plinth", root, new Vector3(0f, 1.3f, 0f), new Vector3(PlinthHalfWidth * 2f, 1.4f, PlinthHalfWidth * 2f), sandstone);
            Cube("PlinthCap", root, new Vector3(0f, PlinthTop - 0.125f, 0f), new Vector3(4.6f, 0.25f, 4.6f), steel);
            GiantBrick(root, Kit.Mat("MonumentBrick", new Color(0.88f, 0.2f, 0.14f), smoothness: 0.6f));
            var slate = Kit.Mat("PlinthPlate", SignBackColor, smoothness: 0.45f);
            for (int face = 0; face < 4; face++) {
                float yaw = face * 90f;
                Vector3 outward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var plate = Cube($"NamePlate{face}", root, new Vector3(0f, 1.3f, 0f) + outward * (PlinthHalfWidth + 0.02f),
                    new Vector3(PlinthTitleBox.x + 0.1f, PlinthTitleBox.y + 0.1f, 0.04f), slate, false);
                plate.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                // TMP text reads from its -z side, so each face's text is turned to look back out of the plinth.
                var title = WorldText($"Title{face}", root, new Vector3(0f, 1.3f, 0f) + outward * (PlinthHalfWidth + 0.05f), "BRICK TYCOON", 5f,
                    new Color(1f, 0.82f, 0.3f), PlinthTitleBox - new Vector2(0.3f, 0.15f), yaw + 180f);
                title.fontStyle = FontStyles.Bold;
                title.characterSpacing = 4f;
                title.enableAutoSizing = true;
                title.fontSizeMin = 2f;
                title.fontSizeMax = 5f;
                title.fontSharedMaterial = OutlinedFontMaterial(title, "TitleOutline", new Color(0.27f, 0.16f, 0.03f), 0.22f);
            }
        }

        /// <summary>
        /// The plaza's giant toy brick, turning on the plinth: a plain body with a 2x4 grid of separate studs (the small
        /// bricks' two merged studs fused into one blob at this size).
        /// </summary>
        static void GiantBrick(Transform root, Material mat) {
            Vector3 body = new(3.6f, 1.6f, 2f);
            const float studRadius = 0.34f, studHeight = 0.32f;
            var spin = Empty("GiantBrick", root, new Vector3(0f, PlinthTop + body.y * 0.5f, 0f));
            spin.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 30f, 0f);
            Cube("Body", spin.transform, Vector3.zero, body, mat, false);
            for (int x = 0; x < 4; x++)
                for (int z = 0; z < 2; z++) {
                    var position = new Vector3((x - 1.5f) * body.x / 4f, body.y * 0.5f + studHeight * 0.5f, (z - 0.5f) * body.z / 2f);
                    Primitive(PrimitiveType.Cylinder, $"Stud{x}{z}", spin.transform, position, new Vector3(studRadius * 2f, studHeight * 0.5f, studRadius * 2f), mat, false);
                }
        }

        /// <summary>A saved copy of <paramref name="text"/>'s font material with a solid outline (so no per-object material leaks into the scene).</summary>
        /// <summary>
        /// The gate board's owner name in the HUD's bold face, white with a dark outline, shrinking to fit a long name: thin
        /// default lettering on the pale plot colours read at about 1.5:1.
        /// </summary>
        static TextMeshPro OwnerLettering(TextMeshPro text) {
            var font = TY_HudAuthoring.Font(true);
            if (font != null) text.font = font;
            text.enableAutoSizing = true;
            text.fontSizeMin = 3f;
            text.fontSizeMax = 6f;
            text.fontSharedMaterial = OutlinedFontMaterial(text, "OwnerOutline", new Color(0.1f, 0.13f, 0.19f), 0.25f);
            return text;
        }

        static Material OutlinedFontMaterial(TMP_Text text, string name, Color outline, float width) {
            string path = $"{Root}/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) {
                mat = new Material(text.font.material);
                AssetDatabase.CreateAsset(mat, path);
            } else {
                mat.CopyPropertiesFromMaterial(text.font.material);
            }
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetColor("_OutlineColor", outline);
            mat.SetFloat("_OutlineWidth", width);
            mat.SetFloat("_FaceDilate", width * 0.5f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildStartScene(Prefabs p) {
            var hud = TY_HudAuthoring.Build();
            Kit.NewLitScene(new Color(0.45f, 0.68f, 1f), new Color(0.72f, 0.84f, 0.98f), 160f, 460f, new Vector3(50f, -30f, 0f));
            BlueSky();
            var world = new GameObject("World");
            // The grade: filmic tonemapping, a soft bloom on the glowing bricks and furnaces, a touch of contrast and a light vignette.
            var post = new GameObject("Post", typeof(Volume));
            var volume = post.GetComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f; // below the game-feel kit's moods (20), which still take over
            volume.sharedProfile = BuildPostProfile();
            // Wide enough to run under the horizon ring (HorizonRadius + jitter + the largest hill).
            Cube("Baseplate", world.transform, new Vector3(0f, -0.6f, 0f), new Vector3(480f, 1f, 480f), p.grass);
            Primitive(PrimitiveType.Cylinder, "Plaza", world.transform, new Vector3(0f, -0.08f, 0f), new Vector3(30f, 0.1f, 30f), p.plaza);
            // A darker sandstone border ring round the paving, so the plaza has an edge instead of fading into the lawn.
            Primitive(PrimitiveType.Cylinder, "PlazaBorder", world.transform, new Vector3(0f, -0.1f, 0f), new Vector3(31.6f, 0.1f, 31.6f), p.kerb);
            for (int i = 0; i < PlotCount; i++) {
                float angle = i * 360f / PlotCount;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                var path = Cube($"Path{i}", world.transform, dir * PathCentre + new Vector3(0f, -0.07f, 0f), new Vector3(PathWidth, 0.1f, PathLength), p.stone);
                path.transform.rotation = Quaternion.Euler(0f, angle, 0f);
                PathEdges(p, world.transform, i, angle);
                // Lamps and bushes line each path between plots and plaza.
                for (int side = -1; side <= 1; side += 2) {
                    Vector3 across = Quaternion.Euler(0f, angle, 0f) * Vector3.right * side * 4.2f;
                    var lamp = Empty($"PathLamp{i}{side}", world.transform, dir * 22f + across);
                    Kay(p, Pack.City, "streetlight", lamp.transform, 5.2f, Vector3.zero, angle + (side < 0 ? 0f : 180f));
                    Kay(p, Pack.Medieval, NatureDir + "tree_single_A", Empty($"PathTree{i}{side}", world.transform, dir * 18f + across).transform, 2.6f, Vector3.zero, angle * 7f + side * 40f);
                }
            }
            // Plaza furniture between the paths; between the plots, every other gap gets a water tower (three sizes) and
            // the rest a stand of trees, so the ring of plots does not repeat one prop six times.
            PlazaFurniture(p, world.transform);
            for (int i = 0; i < PlotCount; i++) {
                float angle = (i + 0.5f) * 360f / PlotCount;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                var gap = Empty($"Gap{i}", world.transform, dir * 40f).transform;
                if (i % 2 == 0) Kay(p, Pack.City, "watertower", gap, TowerSizes[i / 2 % TowerSizes.Length], Vector3.zero, angle);
                else {
                    Kay(p, Pack.Medieval, NatureDir + "trees_A_large", gap, 9f, Vector3.zero, angle * 3f);
                    Kay(p, Pack.Medieval, NatureDir + "trees_B_medium", gap, 6f, new Vector3(4.5f, 0f, 3f), angle * 5f);
                }
            }
            Horizon(p, world.transform);
            GroundScatter(p, world.transform);

            var mapGo = new GameObject("TycoonMap");
            var map = mapGo.AddComponent<TY_Map>();
            PlazaCentrepiece(p, world.transform, map);
            var spawn = Empty("PlazaSpawn", mapGo.transform, new Vector3(0f, 0f, -6f));
            map.plazaSpawn = spawn.transform;
            map.plots = new TY_PlotView[PlotCount];
            for (int i = 0; i < PlotCount; i++) {
                float angle = i * 360f / PlotCount;
                Vector3 pos = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Radius;
                var plot = (GameObject)PrefabUtility.InstantiatePrefab(p.plotBase, mapGo.scene);
                plot.name = $"Plot{i + 1}";
                plot.transform.SetParent(mapGo.transform, false);
                plot.transform.position = pos;
                plot.transform.rotation = Quaternion.LookRotation(-pos.normalized, Vector3.up);
                // Each plot gets its own colour on the trim and owner board (prefab overrides).
                foreach (var r in plot.GetComponentsInChildren<Renderer>())
                    if (r.name is "Trim" or "Board") r.sharedMaterial = p.plotMats[i % p.plotMats.Length];
                    else if (r.name == "Floor") r.sharedMaterial = p.floorMats[i % p.floorMats.Length];
                map.plots[i] = plot.GetComponent<TY_PlotView>();
            }
            map.itemPrefabs = p.items;
            map.itemPictures = TY_PictureRenderer.LoadAll();
            map.padPrefabs = p.pads;
            map.orePrefab = p.ore;
            map.goldCoinPrefab = p.coin;
            map.chestPrefab = p.chest;
            map.cratePrefab = p.crate;
            map.petPrefabs = p.pets;
            map.oreMaterials = p.oreMats;
            // A plain see-through preview in the lane's colour (set by the client): a glowing ghost read as a yellow smear.
            map.ghostMaterial = Kit.Mat("BuildGhost", Color.white, alpha: 0.3f);
            map.clientPrefab = hud;
            EditorUtility.SetDirty(map);
            Kit.SaveActiveScene(Kit.StartScene(Universe));
        }

        /// <summary>Like <see cref="Shoot"/>, but first turns every <see cref="Billboard"/> flat to the camera, as it would at runtime.</summary>
        static void Shot(Camera cam, Vector3 position, Vector3 target, string path, int width, int height) {
            Vector3 forward = target - position;
            if (forward.sqrMagnitude > 1e-4f)
                foreach (var billboard in Object.FindObjectsByType<Billboard>(FindObjectsInactive.Exclude))
                    billboard.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            Shoot(cam, position, target, path, width, height);
        }

        [MenuItem("Ryan/Tycoon/Register Scenes")]
        public static void RegisterScenesMenu() => RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));

        // ---------------------------------------------------------------- previews
        /// <summary>Renders an overview and a fully built plot (thumbnail) in a temporary copy of the start scene.</summary>
        [MenuItem("Ryan/Tycoon/Render Previews")]
        public static void RenderPreviews() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Kit.StartScene(Universe), OpenSceneMode.Single);
            var map = Object.FindAnyObjectByType<TY_Map>();
            string dir = PreviewDir(Universe);
            // Fill plot 1 completely and plot 2 halfway, like a server would after a few minutes.
            for (int plot = 0; plot < 2; plot++) {
                var view = map.plots[plot];
                view.claimPad.SetActive(false);
                view.ownerLabel.text = plot == 0 ? "Ryan's Tycoon" : "Guest's Tycoon";
                if (view.ownerLabelInside != null) view.ownerLabelInside.text = view.ownerLabel.text;
                for (int i = 0; i < TY_Catalog.Count; i++) {
                    if (map.itemPrefabs[i] == null || plot == 1 && TY_Catalog.Items[i].price > 2500) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(map.itemPrefabs[i], view.itemRoot);
                    go.transform.localPosition = TY_Catalog.Items[i].itemPosition;
                    go.transform.localRotation = Quaternion.Euler(0f, TY_Catalog.Items[i].itemYaw, 0f);
                }
                for (int k = 0; k < 14; k++) {
                    var ore = (GameObject)PrefabUtility.InstantiatePrefab(map.orePrefab, view.itemRoot);
                    float x = TY_Catalog.BeltStartX + 1f + k * 2.2f;
                    ore.transform.localPosition = new Vector3(x, TY_Catalog.BeltTop + 0.2f, TY_Catalog.BeltZ);
                    ore.transform.localRotation = Quaternion.identity;
                    int stage = x < 7.4f ? 0 : x < 10.2f ? 1 : x < 13f ? 2 : 3;
                    ore.GetComponent<TY_OreView>().body.sharedMaterial = map.oreMaterials[stage];
                }
                if (plot == 1) {
                    foreach (var kind in TY_Lanes.BuildLanes) {
                        int next = TY_Catalog.Items.Select((item, i) => (item, i)).First(x => x.item.kind == kind && x.item.price > 2500).i;
                        var pad = (GameObject)PrefabUtility.InstantiatePrefab(map.padPrefabs[(int)kind], view.itemRoot);
                        pad.transform.localPosition = TY_Catalog.LanePosition(kind);
                        bool affordable = kind == TY_ItemKind.Building;
                        pad.GetComponent<TY_ButtonView>().Show(TY_Catalog.Items[next], TY_Catalog.Items[next].price, TY_Catalog.Effect(next, 1), map.Picture(next),
                            affordable ? TY_ButtonLook.Affordable : TY_ButtonLook.Expensive, "", affordable ? 1f : 0.45f);
                    }
                }
            }
            var coin = (GameObject)PrefabUtility.InstantiatePrefab(map.goldCoinPrefab, map.plots[1].itemRoot);
            coin.transform.localPosition = new Vector3(-4f, 0f, 3f);
            var cam = PreviewCamera();
            Shot(cam, new Vector3(-70f, 80f, -105f), new Vector3(0f, 0f, 10f), Path.Combine(dir, "overview.png"), 1600, 900);
            var plotT = map.plots[0].transform;
            Shot(cam, plotT.TransformPoint(new Vector3(-26f, 18f, 32f)), plotT.TransformPoint(new Vector3(0f, 2f, -4f)), Path.Combine(dir, "plot.png"), 1600, 900);
            var plot2 = map.plots[1].transform;
            Shot(cam, plot2.TransformPoint(new Vector3(-8f, 9f, 24f)), plot2.TransformPoint(new Vector3(-2f, 2f, 3f)), Path.Combine(dir, "pads.png"), 1600, 900);
            Shot(cam, plotT.TransformPoint(new Vector3(-17f, 10f, 23f)), plotT.TransformPoint(new Vector3(2f, 2f, -6f)), Path.Combine(dir, "thumbnail.png"), 640, 360);
            Object.DestroyImmediate(cam.gameObject);
            Kit.PublishThumbnail(Universe, Path.Combine(dir, "thumbnail.png"));
            EditorSceneManager.OpenScene(Kit.StartScene(Universe), OpenSceneMode.Single);
        }
    }

    static class TY_BillboardAuthoring {
        /// <summary>
        /// Keeps a world sign or label flat to the screen (aligned with the camera plane, tilting with the camera): an
        /// upright sign that only turned towards the camera looked skewed near the screen edges and leaned when seen
        /// from above.
        /// </summary>
        public static Billboard FaceCamera(this GameObject target) {
            var billboard = target.AddComponent<Billboard>();
            billboard.facing = Billboard.Facing.CameraPlane;
            billboard.yawOnly = false;
            return billboard;
        }
    }
}
