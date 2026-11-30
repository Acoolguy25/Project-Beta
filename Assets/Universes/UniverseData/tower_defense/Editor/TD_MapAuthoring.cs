using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static RyanAssets.Authoring.UniverseAuthoringKit;

namespace Universes.UniverseData.tower_defense.Editor {
    /// <summary>
    /// Builds the Tower Defense battlefield: a flat meadow of KayKit hex tiles ringed by terraced
    /// hills and mountains, a worn dirt road along <see cref="TD_Rules.Lane"/>, the dark tunnel the
    /// enemies drive out of and the defended base, plus trees, rocks and camp props scattered clear
    /// of the road and the build cells. Placement is seeded, so rebuilding gives the same map.
    /// The map is laid out in the original design metres and the whole world is scaled by
    /// <see cref="TD_Rules.WorldScale"/> (the rules' lane, cells, ranges and speeds are scaled the same).
    /// </summary>
    static class TD_MapAuthoring {
        const string KayKit = "Assets/ThirdParty/KayKit/MedievalHexagonPack/";
        const string Nature = KayKit + "decoration/nature/";
        const string Props = KayKit + "decoration/props/";
        const string Buildings = KayKit + "buildings/";
        const string Military = "Assets/CartoonMilitaryModelPack/Prefebs/Building_Prefebs/";

        /// <summary>Hex tile width (corner to corner) in metres.</summary>
        const float HexWidth = 10f;
        /// <summary>The walkable meadow; outside it the ground rises in terraces.</summary>
        static readonly UnityEngine.Rect Field = UnityEngine.Rect.MinMaxRect(-100f, -76f, 100f, 66f);
        /// <summary>How far the hex ground and scenery extend past the field.</summary>
        const float Margin = 70f;
        const float RoadWidth = 9f;
        /// <summary>Paint of the defended base: a slate blue, our side's colour, so it reads as ours and not as a white placeholder.</summary>
        static readonly Color BaseTint = new(0.46f, 0.54f, 0.66f);
        /// <summary>One repeat of the masonry texture (3 x 4 blocks) in metres: 3 m by 1.5 m stones.</summary>
        static readonly Vector2 StoneTile = new(9f, 6f);
        /// <summary>How much wider than the road the grass verge under it is (both sides together).</summary>
        const float VergeExtra = 3f;
        const int Seed = 1337;

        /// <summary>The current map's lane in design metres (the world root scales them down again).</summary>
        static Vector3[] DesignLane => System.Array.ConvertAll(TD_Rules.Lane, p => p / TD_Rules.WorldScale);

        /// <summary>What <see cref="Build"/> made: each map's own root (road, tunnel, base, scenery) and its base and spawn.</summary>
        public readonly struct Result {
            public readonly GameObject[] roots;
            public readonly Transform[] bases;
            public readonly Vector3[] spawns;
            public Result(GameObject[] roots, Transform[] bases, Vector3[] spawns) { this.roots = roots; this.bases = bases; this.spawns = spawns; }
        }

        /// <summary>
        /// Builds the battlefield into the open scene: one shared ground, village, backdrop and boundary, plus a
        /// root per <see cref="TD_MapId"/> holding that map's road, tunnel, base camp and copses. The caller shows one.
        /// </summary>
        public static Result Build(TD_Authoring.Materials m) {
            var world = new GameObject("World");
            var random = new System.Random(Seed);
            Ground(world.transform, random);
            Village(world.transform);
            var roots = new GameObject[TD_Rules.MapCount];
            var bases = new Transform[TD_Rules.MapCount];
            var spawns = new Vector3[TD_Rules.MapCount];
            var tunnels = new Vector3[TD_Rules.MapCount];
            for (int i = 0; i < roots.Length; i++) {
                TD_Rules.UseMap((TD_MapId)i);
                var root = Empty($"Map_{(TD_MapId)i}", world.transform);
                Road(root.transform);
                bases[i] = Landmarks(root.transform);
                Scenery(root.transform, i == 0 ? random : new System.Random(Seed + 101 * i));
                roots[i] = root;
                spawns[i] = SpawnSpot * TD_Rules.WorldScale;
                tunnels[i] = Flat(DesignLane[1]);
            }
            Backdrop(world.transform, random, tunnels); // after the maps' copses: keeps map 0's seeded layout as it was
            Boundary(world.transform);
            TD_Rules.UseMap(TD_MapId.Meadow);
            // Scaled last: the pack models are fitted to their design sizes in unscaled space, then the whole world shrinks.
            world.transform.localScale = Vector3.one * TD_Rules.WorldScale;
            return new Result(roots, bases, spawns);
        }

        // ---------------------------------------------------------------- ground
        /// <summary>A KayKit model placed so its largest side is <paramref name="size"/> metres; null if the pack is missing.</summary>
        static GameObject Kay(string path, Transform parent, Vector3 position, float size, float yaw, bool solid = false) {
            var anchor = Empty(Path.GetFileNameWithoutExtension(path), parent, position);
            var model = Model(path + ".fbx", anchor.transform, size, yaw: yaw);
            if (model == null) {
                Object.DestroyImmediate(anchor);
                return null;
            }
            if (solid) {
                // A trunk-sized box: players bump into trees and rocks but slip past their canopies.
                var b = RendererBounds(model);
                var box = anchor.AddComponent<BoxCollider>();
                box.center = anchor.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(b.size.x * 0.45f, b.size.y, b.size.z * 0.45f);
            }
            if (IsLandform(path)) {
                // The pack's hills and trees keep its raw lime and jade; the meadow's tiles are tinted, so tint these to match.
                // Lone trees get a lighter matte tint than the hills, so they don't read as black blobs on the meadow.
                var grass = Path.GetFileName(path).StartsWith("tree") ? Foliage : HillGrass;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => grass).ToArray();
            }
            GameObjectUtility.SetStaticEditorFlags(anchor, StaticEditorFlags.BatchingStatic);
            foreach (Transform t in anchor.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return anchor;
        }

        static bool IsLandform(string path) {
            string file = Path.GetFileName(path);
            // Trees too: the hill tiles' pines take the tint, so loose trees match them instead of a glossy second style.
            return path.StartsWith(Nature, System.StringComparison.Ordinal) && (file.StartsWith("hill") || file.StartsWith("mountain") || file.StartsWith("tree"));
        }

        /// <summary>The pack atlas tinted a step darker than the meadow's lush tiles: hills sit behind the field, not over it.</summary>
        static Material Foliage => TD_Authoring.Tinted("Foliage", KayKit + "tiles/base/hexagons_medieval.png", new Color(0.68f, 0.8f, 0.6f));

        static Material HillGrass => TD_Authoring.Tinted("HillGrass", KayKit + "tiles/base/hexagons_medieval.png", new Color(0.46f, 0.56f, 0.44f));

        static void Ground(Transform world, System.Random random) {
            var parent = Empty("Ground", world).transform;
            // One invisible collider for the whole walkable meadow (tile meshes have none).
            var floor = Cube("Floor", parent, new Vector3(Field.center.x, -0.5f, Field.center.y), new Vector3(Field.width + 2f * Margin, 1f, Field.height + 2f * Margin), null);
            Object.DestroyImmediate(floor.GetComponent<MeshRenderer>());

            // Measure one tile to learn the pack's orientation and thickness.
            var probe = Kay(KayKit + "tiles/base/hex_grass", parent, Vector3.zero, HexWidth, 0f);
            if (probe == null) {
                Debug.LogWarning("[TowerDefense] KayKit hex tiles missing; using a flat ground.");
                floor.AddComponent<MeshRenderer>().sharedMaterial = TD_Authoring.Kit.Mat("Grass", new Color(0.45f, 0.7f, 0.3f));
                return;
            }
            var bounds = RendererBounds(probe);
            Object.DestroyImmediate(probe);
            bool cornersOnX = bounds.size.x >= bounds.size.z;
            float across = Mathf.Max(bounds.size.x, bounds.size.z); // corner to corner
            float flat = Mathf.Min(bounds.size.x, bounds.size.z);    // edge to edge
            float thickness = bounds.size.y;
            float colStep = across * 0.75f, rowStep = flat;

            // The pack's grass is a bright lime; a tint pulls it toward a meadow green that reads better under the HUD.
            // Three shades picked by smooth noise give the meadow patches of lush, plain and sun-dried grass
            // instead of one flat colour.
            string atlas = KayKit + "tiles/base/hexagons_medieval.png";
            Material[] shades = {
                TD_Authoring.Tinted("HexGrassLush", atlas, new Color(0.54f, 0.66f, 0.5f)),
                TD_Authoring.Tinted("HexGrass", atlas, new Color(0.6f, 0.7f, 0.55f)),
                TD_Authoring.Tinted("HexGrassDry", atlas, new Color(0.64f, 0.69f, 0.5f)),
            };
            Material Shade(float x, float z) {
                float n = Mathf.PerlinNoise(x * 0.018f + 31.7f, z * 0.018f + 12.3f) + 0.08f * (Mathf.PerlinNoise(x * 0.05f + 5f, z * 0.05f + 77f) - 0.5f);
                return shades[n < 0.4f ? 0 : n < 0.66f ? 1 : 2];
            }
            float minX = Field.xMin - Margin, maxX = Field.xMax + Margin, minZ = Field.yMin - Margin, maxZ = Field.yMax + Margin;
            int cols = Mathf.CeilToInt((cornersOnX ? maxX - minX : maxZ - minZ) / colStep) + 1;
            int rows = Mathf.CeilToInt((cornersOnX ? maxZ - minZ : maxX - minX) / rowStep) + 1;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++) {
                    float a = c * colStep, b = r * rowStep + (c % 2 == 1 ? rowStep * 0.5f : 0f);
                    float x = cornersOnX ? minX + a : minX + b, z = cornersOnX ? minZ + b : minZ + a;
                    float outside = Outside(new Vector2(x, z));
                    float lift = outside <= 0f ? 0f : Mathf.Min(4, 1 + Mathf.FloorToInt(outside / 14f)) * 1.6f;
                    lift += outside > 0f ? (float)random.NextDouble() * 0.4f : 0f;
                    // Tiles stand on the floor: their top is at y = 0 inside the field.
                    var tile = Kay(KayKit + "tiles/base/hex_grass", parent, new Vector3(x, lift - thickness, z), HexWidth, 0f);
                    var shade = Shade(x, z);
                    foreach (var renderer in tile.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = shade;
                }
        }

        /// <summary>Metres a point lies outside the walkable field (0 or less inside).</summary>
        static float Outside(Vector2 p) {
            float dx = Mathf.Max(Field.xMin - p.x, p.x - Field.xMax);
            float dz = Mathf.Max(Field.yMin - p.y, p.y - Field.yMax);
            return Mathf.Max(dx, dz);
        }

        // ---------------------------------------------------------------- road
        static void Road(Transform world) {
            var lane = DesignLane;
            string meshes = TD_Authoring.Root + "/Meshes";
            var road = TD_Authoring.Kit.Mat("Road", Color.white, TD_Authoring.Kit.Tex("Road"), smoothness: 0.05f);
            // A trodden band of darker, thinner grass either side of the dirt, so the road sinks into the meadow.
            var verge = TD_Authoring.Kit.Mat("RoadVerge", new Color(0.42f, 0.5f, 0.26f), smoothness: 0.05f);
            var parent = Empty("Road", world).transform;
            // Rounded bends (one radius for both strips, so neither inner edge folds); enemies still drive the
            // sharp centre line, which stays well inside the dirt at every corner.
            float corner = (RoadWidth + VergeExtra) * 0.5f + 0.5f;
            // One mesh asset per map: with a shared name, every map's road overwrote the one before it, so the
            // first map drew the last map's road while its enemies drove their own.
            string map = TD_Rules.Map.ToString();
            Piece("Verge", parent, TD_Meshes.RoundedStrip(meshes, $"RoadVerge_{map}", lane, RoadWidth + VergeExtra, 0.14f, 0.1f, corner), verge);
            Piece("Road", parent, TD_Meshes.RoundedStrip(meshes, $"Road_{map}", lane, RoadWidth, 0.2f, 0.06f, corner), road);
            RoadStones(parent, lane);

            // Hazard stripe where enemies reach the base.
            Vector3 end = lane[^1], into = (end - lane[^2]).normalized;
            var stripe = Cube("FinishLine", parent, end + new Vector3(0f, 0.26f, 0f), new Vector3(RoadWidth, 0.06f, 1.4f), TD_Authoring.Kit.Mat("Hazard", Color.white, TD_Authoring.Kit.Tex("Hazard"), 0.2f), false);
            stripe.transform.rotation = Quaternion.LookRotation(into);
        }

        static void Piece(string name, Transform parent, Mesh mesh, Material material) {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>
        /// Small rocks dotted along both road edges (seeded, a few metres apart, never on a corner's inside),
        /// so the dirt has a kerb that reads from the top-down camera.
        /// </summary>
        static void RoadStones(Transform parent, Vector3[] lane) {
            var random = new System.Random(Seed + 3);
            var stones = Empty("EdgeStones", parent).transform;
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            float edge = RoadWidth * 0.5f + 0.2f; // on the dirt's lip, so towers on the nearest cells barely touch them
            for (int s = 1; s + 1 < lane.Length; s++) { // the first leg is inside the tunnel
                Vector3 a = lane[s], b = lane[s + 1], dir = (b - a).normalized, side = Vector3.Cross(Vector3.up, dir);
                float length = Vector3.Distance(a, b);
                for (float d = 6f; d < length - 6f; d += 5f + (float)random.NextDouble() * 6f) {
                    foreach (float sign in new[] { -1f, 1f }) {
                        if (random.NextDouble() < 0.35) continue;
                        Vector3 p = a + dir * (d + (float)random.NextDouble() * 1.5f) + side * sign * (edge + (float)random.NextDouble() * 0.4f);
                        if (DistanceToRoad(p) < edge - 0.2f) continue; // a bend of the next leg
                        Kay(Nature + rocks[random.Next(rocks.Length)], stones, p, 0.7f + (float)random.NextDouble() * 0.9f, (float)random.NextDouble() * 360f);
                    }
                }
            }
        }

        static float DistanceToRoad(Vector3 p) {
            var lane = DesignLane;
            float best = float.MaxValue;
            for (int i = 0; i + 1 < lane.Length; i++) {
                Vector3 a = lane[i], b = lane[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector3 q = a + ab * t;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z)));
            }
            return best;
        }

        // ---------------------------------------------------------------- landmarks
        static Vector3 BaseSpot => DesignLane[^1] + (DesignLane[^1] - DesignLane[^2]).normalized * 12f;

        /// <summary>
        /// Where players appear (design metres): beside the last leg of road, a little back from the base and to
        /// the road's left, so they start next to the defence whichever way the road meets the base.
        /// </summary>
        static Vector3 SpawnSpot {
            get {
                Vector3 end = DesignLane[^1], dir = (end - DesignLane[^2]).normalized;
                return end - dir * 12f - Vector3.Cross(Vector3.up, dir) * 8f;
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static Transform Landmarks(Transform world) {
            var lane = DesignLane;
            var parent = Empty("Landmarks", world).transform;
            Tunnel(parent, lane[0], lane[1]);
            var baseModel = MilitaryModel(parent, "MilitaryBase_Prefeb", BaseSpot, 22f, Yaw(lane[^2] - lane[^1]));
            // The pack paints the base flat white; our side's slate blue ties it to the blue flags and tents.
            var paint = TD_Authoring.Tinted("BasePaint", "Assets/CartoonMilitaryModelPack/Textures/Building_Texture/MilitaryBase_Texture.png", BaseTint);
            foreach (var r in baseModel.GetComponentsInChildren<Renderer>()) {
                r.sharedMaterials = r.sharedMaterials.Select(_ => paint).ToArray();
                // The pack's wire antennas render as stray black lattices from the play camera: none of them.
                if (r.name.StartsWith("Antena")) r.enabled = false;
            }
            // A stone apron under the base, in the tunnel's stone, so it stands on a yard like the village houses.
            var apronBounds = new Bounds(baseModel.transform.position, Vector3.zero);
            foreach (var r in baseModel.GetComponentsInChildren<Renderer>()) if (r.enabled) apronBounds.Encapsulate(r.bounds);
            float scale = parent.lossyScale.x; // the world may be scaled; the bounds are in world units
            Vector3 apronCentre = parent.InverseTransformPoint(apronBounds.center);
            var apron = Cube("BaseApron", parent, new Vector3(apronCentre.x, 0.12f, apronCentre.z),
                new Vector3(apronBounds.size.x / scale * 1.15f, 0.24f, apronBounds.size.z / scale * 1.15f), TD_Authoring.Kit.Mat("TunnelStone", new Color(0.62f, 0.58f, 0.53f), TD_Authoring.Kit.Tex("Masonry"), smoothness: 0.08f), false);
            apron.GetComponent<MeshFilter>().sharedMesh = TD_Meshes.TiledBox(TD_Authoring.Root + "/Meshes", apron.transform.localScale, StoneTile.x, StoneTile.y);
#if !UNITY_SERVER
            baseModel.AddComponent<RyanAssets.GameFeel.HitFlash>(); // flashed by the client when enemies get through
#endif
            // No floating "defend the base" sign: it sat behind the status bar, and the HUD's base bar says it.

            // Enemy camp: red flags, ammo and crates around the tunnel mouth. Both camps are laid out for a road
            // heading +Z and turned with the road, so on every map they flank it instead of standing on it.
            var enemyCamp = Quaternion.LookRotation(Flat(lane[2] - lane[1]));
            Vector3 h = lane[1] + enemyCamp * new Vector3(0f, 0f, 2f);
            void Enemy(string prop, Vector3 offset, float size, float yaw) => Kay(Props + prop, parent, h + enemyCamp * offset, size, yaw + enemyCamp.eulerAngles.y);
            Enemy("flag_red", new Vector3(-9f, 0f, 6f), 5f, 0f);
            Enemy("flag_red", new Vector3(9f, 0f, 6f), 5f, 0f);
            Enemy("crate_A_big", new Vector3(-11f, 0f, -2f), 2.4f, 20f);
            Enemy("crate_B_small", new Vector3(-12.5f, 0f, 0.5f), 1.4f, 45f);
            Enemy("barrel", new Vector3(11f, 0f, -1f), 1.6f, 0f);
            Enemy("barrel", new Vector3(12.4f, 0f, 0.3f), 1.6f, 30f);
            Enemy("weaponrack", new Vector3(10.5f, 0f, -4f), 2.6f, 90f);

            // Our camp: blue flags, tents, supplies around the base.
            var ourCamp = Quaternion.LookRotation(Flat(lane[^1] - lane[^2]));
            Vector3 b = BaseSpot;
            void Ours(string prop, Vector3 offset, float size, float yaw) => Kay(Props + prop, parent, b + ourCamp * offset, size, yaw + ourCamp.eulerAngles.y);
            Ours("flag_blue", new Vector3(-13f, 0f, -10f), 5.5f, 0f);
            Ours("flag_blue", new Vector3(13f, 0f, -10f), 5.5f, 0f);
            Ours("tent", new Vector3(-18f, 0f, 2f), 4.5f, 100f);
            Ours("tent", new Vector3(18f, 0f, 4f), 4.5f, -80f);
            Ours("crate_long_A", new Vector3(-15f, 0f, -14f), 3f, 15f);
            Ours("sack", new Vector3(-16.5f, 0f, -12f), 1.4f, 0f);
            Ours("resource_stone", new Vector3(16f, 0f, -14f), 3f, 40f);
            Ours("wheelbarrow", new Vector3(19f, 0f, -9f), 2.4f, 210f);
            return baseModel.transform;
        }

        /// <summary>
        /// A little KayKit village (CC0) along the field's north and south edges and a mill by the base, so the
        /// battlefield looks lived in. Fixed positions, clear of the road and the build cells.
        /// </summary>
        static void Village(Transform parent) {
            var village = Empty("Village", parent).transform;
            (string folder, string model, float x, float z, float size, float yaw)[] houses = {
                ("blue", "building_home_A_blue", -60f, 60f, 9f, 180f), ("green", "building_home_B_green", -42f, 61f, 9f, 170f),
                ("yellow", "building_tavern_yellow", -22f, 60f, 11f, 185f), ("blue", "building_church_blue", 0f, 61f, 13f, 180f),
                ("green", "building_market_green", 22f, 60f, 11f, 175f), ("yellow", "building_home_A_yellow", 42f, 61f, 9f, 185f),
                ("blue", "building_home_B_blue", 60f, 60f, 9f, 180f), ("blue", "building_barracks_blue", -30f, -70f, 12f, 0f),
                ("green", "building_archeryrange_green", -4f, -71f, 12f, 5f), ("yellow", "building_blacksmith_yellow", 24f, -70f, 11f, 0f),
                ("blue", "building_windmill_blue", 92f, 30f, 13f, -90f), ("blue", "building_watermill_blue", 92f, -22f, 12f, -90f),
                ("blue", "building_well_blue", 86f, 14f, 4f, 0f),
            };
            // Each house steps a little off the row and turns a little, and a few village props and trees stand
            // between neighbours, so the edges read as a lived-in hamlet rather than a parade of models.
            var random = new System.Random(Seed + 11);
            float Jitter(float range) => ((float)random.NextDouble() * 2f - 1f) * range;
            string[] yard = { "barrel", "crate_A_small", "crate_B_big", "sack", "wheelbarrow", "bucket_water", "resource_lumber", "crate_open", "pallet" };
            string[] trees = { "tree_single_A", "tree_single_B", "trees_A_small", "trees_B_small" };
            for (int i = 0; i < houses.Length; i++) {
                var h = houses[i];
                bool row = Mathf.Abs(h.z) > 55f; // the north and south rows (the mills stand alone by the base)
                // Every other house steps back from the field, so a row reads as a hamlet's two lines of houses.
                float stagger = row && i % 2 == 1 ? 8f * Mathf.Sign(h.z) : 0f;
                var at = new Vector3(h.x + (row ? Jitter(2.5f) : 0f), 0f, h.z + stagger + (row ? Jitter(3.5f) : 0f));
                Kay($"{Buildings}{h.folder}/{h.model}", village, at, h.size, h.yaw + (row ? Jitter(25f) : 0f), solid: true);
                if (!row || i + 1 >= houses.Length || Mathf.Abs(houses[i + 1].z - h.z) > 6f) continue;
                // Between this house and the next one in the row: two props and a tree.
                var gap = (at + new Vector3(houses[i + 1].x, 0f, houses[i + 1].z)) * 0.5f;
                float back = Mathf.Sign(h.z); // away from the field
                Kay(Props + yard[random.Next(yard.Length)], village, gap + new Vector3(Jitter(1.5f), 0f, -back * 3f + Jitter(1f)), 1.6f + Jitter(0.3f), Jitter(180f));
                Kay(Props + yard[random.Next(yard.Length)], village, gap + new Vector3(Jitter(2f), 0f, -back * 1f + Jitter(1f)), 1.4f + Jitter(0.3f), Jitter(180f));
                Kay(Nature + trees[random.Next(trees.Length)], village, gap + new Vector3(Jitter(2f), 0f, back * 4f), 6f + Jitter(1.5f), Jitter(180f), solid: true);
            }
        }

        static GameObject MilitaryModel(Transform parent, string model, Vector3 position, float size, float yaw) {
            var anchor = Empty(model, parent, position);
            Model(Military + model + ".prefab", anchor.transform, size, yaw: yaw, keepColliders: true);
            return anchor;
        }

        /// <summary>
        /// A black concrete tunnel the enemies drive out of: they start deep inside, under its roof and out of
        /// sight, so the spawn point is never visible. <paramref name="inside"/> is where they start,
        /// <paramref name="mouth"/> where the road leaves the tunnel.
        /// </summary>
        static void Tunnel(Transform parent, Vector3 inside, Vector3 mouth) {
            var root = Empty("EnemyTunnel", parent, mouth);
            Vector3 out_ = (mouth - inside).normalized;
            root.transform.rotation = Quaternion.LookRotation(out_); // local +z drives out of the tunnel
            float length = Vector3.Distance(inside, mouth) + 4f, width = RoadWidth + 3f, height = 6.5f;
            var dark = TD_Authoring.Kit.Mat("TunnelDark", new Color(0.015f, 0.015f, 0.02f), smoothness: 0f);
            var stone = TD_Authoring.Kit.Mat("TunnelStone", new Color(0.62f, 0.58f, 0.53f), TD_Authoring.Kit.Tex("Masonry"), smoothness: 0.08f);
            var hazard = TD_Authoring.Kit.Mat("Hazard", Color.white, TD_Authoring.Kit.Tex("Hazard"), 0.2f);
            string meshes = TD_Authoring.Root + "/Meshes";
            GameObject Part(string name, Vector3 centre, Vector3 size, Material material) {
                var part = Cube(name, root.transform, Vector3.zero, size, material);
                part.transform.localPosition = centre;
                // Stone gets UVs in metres, so every face shows real-sized blocks instead of one stretched panel.
                if (material == stone) part.GetComponent<MeshFilter>().sharedMesh = TD_Meshes.TiledBox(meshes, size, StoneTile.x, StoneTile.y);
                GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
                return part;
            }
            float wall = 2.5f, half = width * 0.5f;
            // Stone shell outside, a black lining inside: from the field it reads as masonry, and the
            // opening is still a dark hole the enemies roll out of.
            Part("WallLeft", new Vector3(-half - wall * 0.5f, height * 0.5f, -length * 0.5f), new Vector3(wall, height, length), stone);
            Part("WallRight", new Vector3(half + wall * 0.5f, height * 0.5f, -length * 0.5f), new Vector3(wall, height, length), stone);
            // The roof is turf (the hills sit on it), so no bare paving shows between them.
            // Flat turf: the hex-tile atlas would stretch into stripes over a plain box.
            Part("Roof", new Vector3(0f, height + wall * 0.5f, -length * 0.5f), new Vector3(width + wall * 2f, wall, length), TD_Authoring.Kit.Mat("TunnelTurf", new Color(0.42f, 0.53f, 0.12f), smoothness: 0.05f));
            Part("Back", new Vector3(0f, height * 0.5f, -length - wall * 0.5f), new Vector3(width + wall * 2f, height + wall, wall), stone);
            const float Lining = 0.12f;
            Part("LiningLeft", new Vector3(-half + Lining * 0.5f, height * 0.5f, -length * 0.5f), new Vector3(Lining, height, length), dark);
            Part("LiningRight", new Vector3(half - Lining * 0.5f, height * 0.5f, -length * 0.5f), new Vector3(Lining, height, length), dark);
            Part("LiningRoof", new Vector3(0f, height - Lining * 0.5f, -length * 0.5f), new Vector3(width, Lining, length), dark);
            Part("LiningBack", new Vector3(0f, height * 0.5f, -length + Lining * 0.5f), new Vector3(width, height, Lining), dark);
            Part("LiningFloor", new Vector3(0f, 0.25f, -length * 0.5f), new Vector3(width, 0.1f, length), dark);
            // Stone portal frame with a hazard band over the opening.
            float pillar = 3f;
            Part("PillarLeft", new Vector3(-half - pillar * 0.5f - 0.2f, (height + wall) * 0.5f, 0.6f), new Vector3(pillar, height + wall, pillar), stone);
            Part("PillarRight", new Vector3(half + pillar * 0.5f + 0.2f, (height + wall) * 0.5f, 0.6f), new Vector3(pillar, height + wall, pillar), stone);
            Part("Lintel", new Vector3(0f, height + wall * 0.5f, 0.6f), new Vector3(width + pillar * 2f + 0.4f, wall + 1f, pillar), stone);
            Part("HazardBand", new Vector3(0f, height - 0.9f, 2.2f), new Vector3(width, 1.6f, 0.2f), hazard);
            // A bank of earth and rock heaped over and behind the bunker, so it reads as a tunnel into a hill.
            var random = new System.Random(Seed + 7);
            string[] hills = { "hill_single_A", "hill_single_B", "hill_single_C" };
            // Beside and behind the bunker, clear of its interior, close enough to bury its walls.
            float side = half + wall + 4f;
            Vector3[] mounds = {
                new(-side, 0f, -length * 0.85f), new(side, 0f, -length * 0.85f), // none by the mouth: a bare dirt mound read as a heap
                new(-8f, 0f, -length - 12f), new(8f, 0f, -length - 14f),
            };
            // Hill tiles are hexagons: turned in 60° steps (in world space) they sit on the field's hex grid like the
            // backdrop terraces instead of reading as tiles dropped at random angles.
            float gridYaw = root.transform.eulerAngles.y;
            for (int i = 0; i < mounds.Length; i++)
                Kay(Nature + hills[random.Next(hills.Length)], root.transform, mounds[i] + Vector3.down * 4.5f, 14f + i % 3 * 3f, 60f * random.Next(6) - gridYaw);
            // A wooded hill sunk onto the roof, so only the portal shows and trees break the outline.
            float roofHill = width + wall * 2f - 1f; // inside the roof: no dirt sides hanging over the walls
            Kay(Nature + "hills_A_trees", root.transform, new Vector3(0f, height + wall - 4.5f, -length * 0.3f), roofHill, -gridYaw);
            Kay(Nature + "hills_B_trees", root.transform, new Vector3(0f, height + wall - 4.5f, -length * 0.78f), roofHill, 60f - gridYaw);
            // Trees along both roof edges break the box's straight top line, so the roof reads as a wooded bank.
            string[] edgeTrees = { "trees_A_small", "trees_B_small" };
            // Kept low (under the Sky Fortress's flight height) and away from the mouth, where it climbs out.
            for (int i = 1; i < 4; i++)
                foreach (float x in new[] { -half - wall * 0.5f, half + wall * 0.5f })
                    Kay(Nature + edgeTrees[random.Next(edgeTrees.Length)], root.transform,
                        new Vector3(x + (float)(random.NextDouble() - 0.5), height + wall, -length * (0.12f + 0.24f * i)), 3.5f + (float)random.NextDouble(), random.Next(360));
            // A darker plinth course where the walls meet the grass.
            var plinth = TD_Authoring.Kit.Mat("TunnelPlinth", new Color(0.43f, 0.41f, 0.38f), smoothness: 0.05f);
            Part("PlinthLeft", new Vector3(-half - wall * 0.5f, 0.2f, -length * 0.5f), new Vector3(wall + 0.3f, 0.4f, length + 0.3f), plinth);
            Part("PlinthRight", new Vector3(half + wall * 0.5f, 0.2f, -length * 0.5f), new Vector3(wall + 0.3f, 0.4f, length + 0.3f), plinth);
            // A low wooded hill behind it, so the road visibly comes out of the hills without a dark mountain over the spawn.
            Kay(Nature + "hills_C_trees", root.transform, new Vector3(0f, -1.5f, -length - 14f), 20f, 60f * random.Next(6) - gridYaw);
        }

        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        // ---------------------------------------------------------------- scenery
        static void Scenery(Transform world, System.Random random) {
            var parent = Empty("Scenery", world).transform;
            var blocked = new List<(Vector3 centre, float radius)> {
                (DesignLane[0], 30f), (DesignLane[1], 20f), (BaseSpot, 24f), (SpawnSpot, 10f),
            };
            foreach (var slot in TD_Rules.Slots) blocked.Add((slot / TD_Rules.WorldScale, 4.5f));
            bool Clear(Vector3 p, float pad) {
                if (DistanceToRoad(p) < RoadWidth * 0.5f + 3f + pad) return false;
                foreach (var (c, r) in blocked) if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z)) < r + pad) return false;
                return true;
            }
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            T Pick<T>(T[] items) => items[random.Next(items.Length)];

            string[] trees = { "trees_A_large", "trees_A_medium", "trees_B_large", "trees_B_medium", "tree_single_A", "tree_single_B" };
            string[] small = { "trees_A_small", "trees_B_small", "tree_single_A", "tree_single_B" };
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            string[] hills = { "hills_A_trees", "hills_B_trees", "hills_C_trees", "hill_single_A", "hill_single_B", "hill_single_C" };
            string[] mountains = { "mountain_A_grass_trees", "mountain_B_grass_trees", "mountain_C_grass_trees", "mountain_A_grass", "mountain_B" };

            // Inside the meadow: copses and rocks away from the road and pads.
            for (int placed = 0, tries = 0; placed < 46 && tries < 2000; tries++) {
                var p = new Vector3(Range(Field.xMin + 4f, Field.xMax - 4f), 0f, Range(Field.yMin + 4f, Field.yMax - 4f));
                bool tree = placed % 3 != 2;
                if (!Clear(p, tree ? 3f : 1f)) continue;
                Kay(Nature + (tree ? Pick(placed % 2 == 0 ? trees : small) : Pick(rocks)), parent, p, tree ? Range(6f, 10f) : Range(1.6f, 3.2f), Range(0f, 360f), solid: true);
                placed++;
            }

        }

        /// <summary>The terraced hills, forest and mountains around the field and the clouds over it (shared by every map).</summary>
        /// <summary>No mountains or big trees this close to a tunnel mouth: the fight's first stretch stays open and light.</summary>
        const float SpawnClearRadius = 70f;

        static void Backdrop(Transform world, System.Random random, Vector3[] tunnels) {
            var parent = Empty("Backdrop", world).transform;
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            T Pick<T>(T[] items) => items[random.Next(items.Length)];
            string[] trees = { "trees_A_large", "trees_A_medium", "trees_B_large", "trees_B_medium", "tree_single_A", "tree_single_B" };
            string[] rocks = { "rock_single_A", "rock_single_B", "rock_single_C", "rock_single_D", "rock_single_E" };
            string[] hills = { "hills_A_trees", "hills_B_trees", "hills_C_trees" }; // no lone hill tiles: they read as stray blocks on the flat ring
            string[] mountains = { "mountain_A_grass_trees", "mountain_B_grass_trees", "mountain_C_grass_trees", "mountain_A_grass", "mountain_B" };

            // Terraces: hills and forest on the first rings, mountains on the outer one.
            float LiftAt(Vector3 p) {
                float o = Outside(new Vector2(p.x, p.z));
                return o <= 0f ? 0f : Mathf.Min(4, 1 + Mathf.FloorToInt(o / 14f)) * 1.6f;
            }
            for (int i = 0; i < 160; i++) {
                var p = new Vector3(Range(Field.xMin - Margin + 6f, Field.xMax + Margin - 6f), 0f, Range(Field.yMin - Margin + 6f, Field.yMax + Margin - 6f));
                float o = Outside(new Vector2(p.x, p.z));
                if (o < 6f) continue;
                p.y = LiftAt(p);
                bool nearSpawn = tunnels.Any(t => (Flat(p) - t).sqrMagnitude < SpawnClearRadius * SpawnClearRadius);
                if (nearSpawn) {
                    if (o > 20f) Kay(Nature + Pick(hills), parent, p + Vector3.down * 3.5f, Range(10f, 14f), 60f * random.Next(6)); // low wooded hills instead
                    continue;
                }
                if (o > 55f) Kay(Nature + Pick(mountains), parent, p, Range(26f, 40f), 60f * random.Next(6));
                else if (o > 20f) {
                    // Hill tiles are hexagons: 60° turns keep them on the field's grid, sunk into the terrace.
                    if (i % 2 == 0) Kay(Nature + Pick(hills), parent, p + Vector3.down * 3.5f, Range(14f, 22f), 60f * random.Next(6));
                    else Kay(Nature + Pick(trees), parent, p, Range(8f, 12f), Range(0f, 360f));
                }
                else Kay(Nature + Pick(i % 4 == 0 ? rocks : trees), parent, p, i % 4 == 0 ? Range(2f, 4f) : Range(7f, 11f), Range(0f, 360f));
            }

            // Clouds drifting high over the map.
            for (int i = 0; i < 14; i++) {
                var p = new Vector3(Range(-190f, 190f), Range(85f, 120f), Range(-150f, 150f));
                var cloud = Kay(Nature + (i % 2 == 0 ? "cloud_big" : "cloud_small"), parent, p, Range(16f, 30f), Range(0f, 360f));
                if (cloud != null) NoShadows(cloud);
            }
        }

        /// <summary>Invisible walls at the meadow's edge so players can't walk into the terraces.</summary>
        static void Boundary(Transform world) {
            var parent = Empty("Bounds", world).transform;
            float h = 12f, t = 2f;
            void Wall(string name, Vector3 centre, Vector3 size) {
                var wall = Cube(name, parent, centre, size, null);
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }
            Wall("North", new Vector3(Field.center.x, h * 0.5f, Field.yMax + t * 0.5f), new Vector3(Field.width + 2f * t, h, t));
            Wall("South", new Vector3(Field.center.x, h * 0.5f, Field.yMin - t * 0.5f), new Vector3(Field.width + 2f * t, h, t));
            Wall("East", new Vector3(Field.xMax + t * 0.5f, h * 0.5f, Field.center.y), new Vector3(t, h, Field.height));
            Wall("West", new Vector3(Field.xMin - t * 0.5f, h * 0.5f, Field.center.y), new Vector3(t, h, Field.height));
        }
    }
}
