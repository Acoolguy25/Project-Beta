using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Universes.UniverseData.murder_mystery.Editor.Hotel;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Ryan > Murder Mystery > Light Mansion: warms the hand-made mansion so no room or hall reads as a black void.
    /// <para>
    /// The mansion's floors, walls and ceilings are a few huge meshes, and URP (Forward, 8 additional lights per
    /// object) gives each only its 8 most important lights, so most of a hall got none and went black whatever
    /// lights stood in it. This pass first cuts every big surface (and every floor, wall and ceiling, whatever its
    /// size) into tiles about <see cref="SurfaceTile"/> across: copies of the map's own triangles; the originals
    /// keep their colliders, so the NavMesh and physics are untouched, but stop rendering. The tiles are re-finished
    /// as they are cut, so every room of the house wears the same calm finishes instead of the map's blotched tiles
    /// and cave-like render: floors in stone flags (<see cref="FloorFinish"/>), walls in taupe plaster
    /// (<see cref="WallFinish"/>) and ceilings in dark warm plaster (<see cref="CeilingFinish"/>); doors, metal and
    /// trim keep their own look. Then it probes the floors on a grid (collider
    /// hits with a ceiling over them and the mansion's NavMesh under them) and adds, against the walls, a KayKit
    /// standing lamp with a furniture set roughly every <see cref="LampSpacing"/>, and a warm ceiling fill under a
    /// flush fixture wherever a spot is still dark, about every <see cref="FillSpacing"/>. A light that would push
    /// a surface past the per-object limit is left out, and the worst surface is logged.
    /// </para>
    /// <para>
    /// The lamp groups must not look stamped from one template: each takes one of several <see cref="Sets"/> by a
    /// hash of where it stands (never the same set as a group close by), its spacing varies, some slots are left
    /// empty on purpose, every piece is turned a few degrees off square, and about half hang a painting from the
    /// hotel's (<see cref="MM_HotelPaintings"/>) flush on the wall behind them, where that wall is flat and clear.
    /// </para>
    /// Everything it makes is under one root (<see cref="RootName"/>) in the mansion's root, and the tile meshes
    /// are one asset (<see cref="TileMeshPath"/>): running it again replaces both. Decoration has no colliders.
    /// Sizes are in a person's metres (as in the hotel's plan) and scaled by <see cref="Scale"/>. Run Apply
    /// Atmosphere first when you run both: this pass reads the mansion's lamps and fills to find the dark spots.
    /// </summary>
    public static class MM_MansionLighting {
        public const string RootName = "MM_MansionDressing";
        const string TilesName = "Surface Tiles", FillsName = "Fills", LampsName = "Lamp Groups";
        const string TileMeshPath = MM_Authoring.Root + "/map1/MM_MansionTiles.asset";
        /// <summary>The mansion's own lamps glow with this (MM_Authoring's lamp shade); ours match them.</summary>
        const string LampGlowMaterialPath = MM_Authoring.Root + "/Materials/MM_LampGlow.mat";
        /// <summary>The mansion's root children that hold its rooms (their colliders are probed, their surfaces tiled).</summary>
        static readonly string[] SurfaceParts = { "Map", "Floor (1)" };
        /// <summary>Apply Atmosphere's backdrop panel (a wall the map only has from behind): tiled and re-finished with the walls, but not probed.</summary>
        const string BackdropName = "MM_Backdrop";
        /// <summary>The root that MM_Authoring's Apply Atmosphere puts the mansion's standing lamps under.</summary>
        const string AtmosphereLampsName = "MM_Lamps";

        /// <summary>World units per person's metre: the mansion is drawn at the hotel's character scale.</summary>
        const float Scale = MM_Maps.HotelPlanScale;

        // ---- surface tiles (metres)
        /// <summary>Big meshes are cut into square tiles this wide (on the ground plan), so each tile gets its own 8 lights.</summary>
        const float SurfaceTile = 3f;
        /// <summary>A clipped piece smaller than this (square metres) is a sliver along a tile edge and is dropped.</summary>
        const float MinPieceArea = 1e-5f;

        // ---- finding floors (metres)
        /// <summary>The floors are probed on a grid this fine; lamps and fills then go at their own spacing.</summary>
        const float ProbeSpacing = 2f;
        /// <summary>A hit counts as floor when its normal is at least this upright.</summary>
        const float FloorNormalMin = 0.7f;
        /// <summary>A floor is indoors when a ceiling is within this height over it.</summary>
        const float MaxCeilingHeight = 12f;
        /// <summary>A floor spot must have the mansion's NavMesh within this distance (so wall tops and props are not floors).</summary>
        const float NavMeshSnap = 0.6f;
        /// <summary>Two spots further apart in height than this are on different storeys.</summary>
        const float StoreySpan = 2.5f;

        // ---- ceiling fills (metres; intensity before the scale)
        /// <summary>One fill per this many metres each way, as the hotel's rooms have (<see cref="MM_HotelLighting.FillSpacing"/>).</summary>
        const float FillSpacing = MM_HotelLighting.FillSpacing;
        const float FillIntensity = 1.2f, FillRange = 6f;
        /// <summary>A spot counts as lit when it is within this share of an existing light's range: no fill there.</summary>
        const float LitShare = 0.6f;
        /// <summary>A fill hangs <see cref="MM_HotelLighting.FillDrop"/> under the ceiling, but never higher than this over the floor (a fill at the top of a tall shaft lights nothing).</summary>
        const float MaxFillHeight = MM_HotelPlan.StoreyHeight - MM_HotelLighting.FillDrop;
        /// <summary>...nor lower than this, or a head would brush it.</summary>
        const float MinFillHeight = 2.2f;

        // ---- lamp groups (metres)
        /// <summary>No two standing lamps (ours or Apply Atmosphere's) on one storey closer than this.</summary>
        const float LampSpacing = 8f;
        /// <summary>A lamp group goes against a wall at most this far from the probed spot.</summary>
        const float LampWallReach = 6f;
        /// <summary>A group's footprint: this far along the wall either side of the lamp and this deep into the room; it must be clear floor against unbroken wall.</summary>
        const float GroupHalfWidth = 1.8f, GroupDepth = 1.1f;
        /// <summary>Pieces stand this far off the wall.</summary>
        const float WallClearance = 0.05f;
        /// <summary>The wall is checked for doorways at these heights (a ray that passes through is an opening).</summary>
        static readonly float[] OpeningProbeHeights = { 0.5f, 1.2f, 2f };
        /// <summary>How many rays across the group's width look for an opening in the wall behind it.</summary>
        const int OpeningProbes = 7;
        /// <summary>How far the wall behind may vary along the group (a niche or a pillar is not a wall to stand against).</summary>
        const float WallFlatness = 0.25f;
        /// <summary>The floor under the group may step by at most this (no lamp on a stair).</summary>
        const float MaxFloorStep = 0.15f;
        /// <summary>The footprint check starts this high over the floor, so the floor itself is not an obstacle.</summary>
        const float FootprintLift = 0.1f;
        /// <summary>Directions a wall is looked for in from a floor spot.</summary>
        const int WallProbeDirections = 8;
        /// <summary>A wall hit counts when its normal is this close to level.</summary>
        const float WallNormalMaxY = 0.2f;

        const string LampModel = "furniture/lamp_standing";
        /// <summary>The footprint check only needs to know whether anything is there.</summary>
        static readonly Collider[] FootprintHits = new Collider[1];

        // ---- variety: no two groups alike (every choice is a hash of where a group stands, so a rerun places the same)
        /// <summary>Seeds every choice below.</summary>
        const int DressingSeed = 4271;
        /// <summary>Each slot's spacing from its neighbours is <see cref="LampSpacing"/> times a share between these.</summary>
        const float SpacingMin = 0.8f, SpacingMax = 1.35f;
        /// <summary>Share of slots left empty on purpose (a ceiling fill lights the gap), so the rhythm along a wall breaks.</summary>
        const float SkipShare = 0.2f;
        /// <summary>Each piece is turned up to this many degrees either way off its set's angle, as furniture stands in a lived-in room.</summary>
        const float PieceYawJitter = 8f;
        /// <summary>No set is used again within this distance (metres, same storey).</summary>
        const float SetRepeatDistance = 20f;
        // Salts: one per choice, so the choices at one spot do not follow each other.
        const int SaltSpacing = 1, SaltSkip = 2, SaltSet = 3, SaltPainting = 4, SaltCanvas = 5, SaltScene = 6, SaltMirror = 7;
        /// <summary>The yaw salts of a group's pieces start here (one each).</summary>
        const int SaltPieceBase = 100;

        // ---- paintings over the groups (metres)
        /// <summary>Share of groups that hang a painting over their furniture (where the wall allows).</summary>
        const float PaintingShare = 0.55f;
        /// <summary>The canvas's centre height over the floor.</summary>
        const float PaintingHeight = 1.8f;
        /// <summary>
        /// The canvases a painting may have (the last one upright), tried from a hashed start; one that clashes with the
        /// furniture, the lamp's clearance or the ceiling gives way to a smaller one.
        /// </summary>
        static readonly Vector2[] PaintingCanvases = { new(1.05f, 0.7f), new(0.9f, 0.6f), new(0.8f, 0.55f), new(0.7f, 0.45f), new(0.6f, 0.42f), new(0.46f, 0.62f) };
        /// <summary>
        /// A frame keeps at least this far sideways from the edge of its group's lamp (the shade's rim), and moves
        /// further along the wall than its set asks when it must, so the shade never hides it from someone walking by.
        /// </summary>
        const float PaintingLampClearance = 0.6f;
        /// <summary>A frame keeps this clear of any piece of its group (beside or under it) and of the ceiling.</summary>
        const float PaintingClearance = 0.12f;
        /// <summary>The wall behind a frame is found by rays from this far in front of it, aimed this far in from the frame's corners.</summary>
        const float PaintingProbeOut = 0.3f, PaintingProbeInset = 0.02f;
        /// <summary>The space a frame takes is checked for the map's things from this far off the wall (so the wall itself is not one).</summary>
        const float PaintingOverlapInset = 0.01f;
        /// <summary>The wall under a frame may vary by at most this (so the frame sits flush, neither floating nor sunk in).</summary>
        const float PaintingFlushTolerance = 0.01f;
        /// <summary>The wall under a frame must face the room this squarely (dot of its normal and the group's facing).</summary>
        const float PaintingWallSquare = 0.995f;
        /// <summary>No scene hangs again within this distance (metres, same storey).</summary>
        const float PaintingRepeatDistance = 40f;

        /// <summary>One piece of a lamp group: a model, how far along the wall from the lamp (right is +), and its turn (0 faces the room).</summary>
        readonly struct Piece {
            public readonly string model;
            public readonly float along, yaw;
            public Piece(string model, float along, float yaw = 0f) { this.model = model; this.along = along; this.yaw = yaw; }
        }

        /// <summary>A furniture set beside a lamp, and where along the wall (metres, right of the lamp is +) a painting over it hangs.</summary>
        readonly struct FurnitureSet {
            public readonly string name;
            public readonly float paintingAlong;
            public readonly Piece[] pieces;
            public FurnitureSet(string name, float paintingAlong, params Piece[] pieces) { this.name = name; this.paintingAlong = paintingAlong; this.pieces = pieces; }
        }

        /// <summary>
        /// The sets a lamp group can be: shallow pieces with their backs to the wall, all within
        /// <see cref="GroupHalfWidth"/> of the lamp. Only one has a plant, so the house is not lined with cacti.
        /// </summary>
        static readonly FurnitureSet[] Sets = {
            new("Reading Corner", -1.15f, new Piece("furniture/armchair", 1f, -20f), new Piece("furniture/table_small", -0.8f)),
            new("Sideboard", -1.1f, new Piece("furniture/cabinet_medium_decorated", -1f)),
            // KayKit's shelf_B is a wall shelf: stood on the floor it read as litter (a blank frame at the skirting).
            new("Console", -1.15f, new Piece("furniture/cabinet_small", -0.95f)),
            new("Writing Corner", -1.15f, new Piece("furniture/cabinet_small_decorated", -0.8f), new Piece("furniture/chair_A_wood", 0.9f, -15f)),
            new("Plant Stand", -1.15f, new Piece("furniture/cabinet_small_decorated", -0.75f), new Piece("furniture/cactus_medium_A", 0.9f)),
            new("Waiting Chairs", -1.15f, new Piece("furniture/chair_B_wood", -0.8f, 12f), new Piece("furniture/chair_B_wood", -1.42f, -8f)),
            new("Armchairs", 1.15f, new Piece("furniture/armchair_pillows", 1f, -15f), new Piece("furniture/armchair_pillows", -1.05f, 15f)),
        };

        // ---- finishes (see the class summary): the hotel's materials, UV-mapped flat on each face in metres
        /// <summary>A tiled triangle whose normals point down at least this steeply is ceiling, whatever the map drew it in.</summary>
        const float CeilingNormalMin = 0.7f;
        /// <summary>
        /// The map's structural materials (by name prefix): a tiled face in one of these is floor when it looks up (more
        /// than <see cref="WallNormalMaxY"/>), ceiling when it looks down, and wall otherwise. Anything else (doors,
        /// metal, white trim) keeps the map's material unless it is a ceiling.
        /// </summary>
        static readonly string[] StructuralMaterials = { "Floor", "Cement", "Stucco", BackdropName };
        const Finish FloorFinish = Finish.MansionFloor, WallFinish = Finish.MansionPlaster, CeilingFinish = Finish.DarkPlaster;
        /// <summary>The faces a tile re-finishes; each gets an extra submesh after the source's own, in this order.</summary>
        enum SurfaceKind { Floor, Wall, Ceiling }
        /// <summary>The finish of each <see cref="SurfaceKind"/>, in its order.</summary>
        static readonly Finish[] SurfaceFinishes = { FloorFinish, WallFinish, CeilingFinish };

        [MenuItem("Ryan/Murder Mystery/Light Mansion")]
        public static void LightMansion() {
            MM_Authoring.EditInStartScene(scene => {
                Transform mansion = MM_MapWiring.MansionRoot(scene);
                bool shown = mansion.gameObject.activeSelf;
                mansion.gameObject.SetActive(true);
                try {
                    Build(scene, mansion);
                } finally {
                    if (!shown)
                        mansion.gameObject.SetActive(false);
                }
                AssetDatabase.SaveAssets();
                // The vote card shows the mansion as it now looks.
                MM_MapPreviews.Render(scene, mansion.GetComponent<MM_MapSite>());
                return true;
            });
        }

        /// <summary>Takes the pass back out: the map's own surfaces render again and the generated root and meshes go.</summary>
        [MenuItem("Ryan/Murder Mystery/Remove Mansion Lighting")]
        public static void Remove() {
            MM_Authoring.EditInStartScene(scene => {
                Transform mansion = MM_MapWiring.MansionRoot(scene);
                foreach (MeshRenderer source in RemoveOld(mansion))
                    source.enabled = true;
                AssetDatabase.DeleteAsset(TileMeshPath);
                return true;
            });
        }

        static void Build(Scene scene, Transform mansion) {
            List<MeshRenderer> tiledBefore = RemoveOld(mansion);
            AssetDatabase.DeleteAsset(TileMeshPath);
            Transform root = new GameObject(RootName).transform;
            root.SetParent(mansion, false);
            Transform tiles = Group(TilesName, root), fills = Group(FillsName, root), lampGroups = Group(LampsName, root);
            var materials = new MM_HotelMaterials(MM_HotelAssets.MaterialFolder);

            int tiled = TileSurfaces(mansion, root, tiles, tiledBefore, materials, out int tileCount);
            Physics.SyncTransforms();
            PhysicsScene physics = scene.GetPhysicsScene();
            List<FloorSpot> spots = FindFloors(mansion, physics);

            var reach = new LightReach(mansion);
            GroupCounts groups = PlaceLampGroups(mansion, physics, spots, lampGroups, reach, materials);
            int fillsAdded = PlaceFills(spots, fills, reach, materials, out int fillsBlocked);

            (int most, string where) = reach.Worst();
            string summary = $"at most {most} lights reach one surface ({where})";
            Debug.Log($"[MM] Mansion lighting: {tiled} surfaces cut into {tileCount} tiles, {spots.Count} floor spots, {groups.placed} lamp groups "
                + $"({groups.painted} with a painting, {groups.skipped} slots left empty), {fillsAdded} ceiling fills "
                + $"({groups.blocked + fillsBlocked} left out at the light limit), {summary}.");
            if (most > MM_HotelLighting.MaxLightsPerObject)
                Debug.LogWarning($"[MM] Mansion: {summary}, over URP's {MM_HotelLighting.MaxLightsPerObject} per object; lamp pools there will pop.");
        }

        static Transform Group(string name, Transform parent) {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>Deletes the last run's root and returns the map renderers it had tiled (and switched off).</summary>
        static List<MeshRenderer> RemoveOld(Transform mansion) {
            var sources = new List<MeshRenderer>();
            Transform old = mansion.Find(RootName);
            if (old == null)
                return sources;
            Transform tiles = old.Find(TilesName);
            if (tiles != null)
                foreach (Transform source in tiles) {
                    Transform found = mansion.Find(source.name);
                    if (found != null && found.TryGetComponent(out MeshRenderer renderer))
                        sources.Add(renderer);
                }
            Object.DestroyImmediate(old.gameObject);
            return sources;
        }

        // ---------------------------------------------------------------- surface tiles

        /// <summary>One vertex while a triangle is clipped: every attribute the map's meshes may carry, in the dressing root's space.</summary>
        struct Vert {
            public Vector3 position, normal;
            public Vector4 tangent;
            public Vector2 uv0, uv1;
            public Color color;

            public static Vert Lerp(Vert a, Vert b, float t) => new() {
                position = Vector3.Lerp(a.position, b.position, t),
                normal = Vector3.Lerp(a.normal, b.normal, t),
                tangent = Vector4.Lerp(a.tangent, b.tangent, t),
                uv0 = Vector2.Lerp(a.uv0, b.uv0, t),
                uv1 = Vector2.Lerp(a.uv1, b.uv1, t),
                color = Color.Lerp(a.color, b.color, t),
            };
        }

        /// <summary>The triangles of one source mesh that fall in one tile.</summary>
        sealed class TileMesh {
            public readonly List<Vector3> positions = new(), normals = new();
            public readonly List<Vector4> tangents = new();
            public readonly List<Vector2> uv0 = new(), uv1 = new();
            public readonly List<Color> colors = new();
            public readonly List<int>[] triangles;

            public TileMesh(int submeshes) {
                triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++)
                    triangles[i] = new List<int>();
            }

            public void Add(int submesh, Vert v) {
                triangles[submesh].Add(positions.Count);
                positions.Add(v.position);
                normals.Add(v.normal.normalized);
                tangents.Add(v.tangent);
                uv0.Add(v.uv0);
                uv1.Add(v.uv1);
                colors.Add(v.color);
            }
        }

        /// <summary>
        /// Cuts every map mesh wider than a tile, or drawn in a structural material, into tiles (under
        /// <paramref name="tiles"/>, one child per source, named by its path under the mansion so a rerun can find it)
        /// and switches the source's renderer off. Floor, wall and ceiling faces are drawn in the mansion's finishes.
        /// </summary>
        static int TileSurfaces(Transform mansion, Transform root, Transform tiles, List<MeshRenderer> tiledBefore, MM_HotelMaterials materials, out int tileCount) {
            float tile = SurfaceTile * Scale;
            var sources = new List<MeshRenderer>(tiledBefore);
            foreach (string part in SurfaceParts.Append(BackdropName)) {
                Transform partRoot = mansion.Find(part);
                if (partRoot == null) {
                    if (part != BackdropName)
                        Debug.LogWarning($"[MM] The mansion has no '{part}'; run Wire Maps first.");
                    continue;
                }
                foreach (MeshRenderer renderer in partRoot.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.enabled && !sources.Contains(renderer)) {
                        Bounds b = renderer.bounds;
                        if (b.size.x > tile || b.size.z > tile || renderer.sharedMaterials.Any(IsStructural))
                            sources.Add(renderer);
                    }
            }
            Material[] finishes = SurfaceFinishes.Select(materials.Repeating).ToArray();
            float[] repeats = SurfaceFinishes.Select(finish => MM_HotelMaterials.RepeatMetres(finish) * Scale).ToArray();

            var meshes = new List<Mesh>();
            var kept = new HashSet<string>();
            int count = 0;
            foreach (MeshRenderer source in sources) {
                Mesh mesh = source.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0 || Enumerable.Range(0, mesh.subMeshCount).Any(i => mesh.GetTopology(i) != MeshTopology.Triangles)) {
                    Debug.LogWarning($"[MM] {Path(source.transform, mansion)} has no triangle mesh to tile; left as it is.", source);
                    continue;
                }
                // A material for each of the source's submeshes (none past its materials: those never drew), then the finishes.
                var slots = new Material[mesh.subMeshCount + finishes.Length];
                var structural = new bool[mesh.subMeshCount];
                for (int i = 0; i < mesh.subMeshCount; i++) {
                    slots[i] = i < source.sharedMaterials.Length ? source.sharedMaterials[i] : null;
                    structural[i] = IsStructural(slots[i]);
                    if (slots[i] != null && !structural[i])
                        kept.Add(slots[i].name);
                }
                finishes.CopyTo(slots, mesh.subMeshCount);
                var pieces = Cut(mesh, root.worldToLocalMatrix * source.transform.localToWorldMatrix, tile, structural, repeats).ToList();
                if (pieces.Count == 0) {
                    // An unreadable mesh reads as empty: the source keeps drawing rather than vanish.
                    Debug.LogWarning($"[MM] Could not read {Path(source.transform, mansion)}'s mesh; left as it is.", source);
                    continue;
                }
                Transform group = Group(Path(source.transform, mansion), tiles);
                foreach (var (cell, piece) in pieces) {
                    Mesh tileMesh = ToMesh(piece, $"{source.name} {cell.x},{cell.y}", slots, out Material[] tileMaterials);
                    if (tileMesh == null)
                        continue;
                    meshes.Add(tileMesh);
                    var go = new GameObject($"Tile {cell.x},{cell.y}", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(group, false);
                    go.layer = source.gameObject.layer;
                    go.GetComponent<MeshFilter>().sharedMesh = tileMesh;
                    MeshRenderer renderer = go.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = tileMaterials;
                    renderer.shadowCastingMode = source.shadowCastingMode;
                    renderer.receiveShadows = source.receiveShadows;
                    GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(source.gameObject));
                    count++;
                }
                // The source keeps its collider (physics and the NavMesh) but no longer draws.
                source.enabled = false;
            }
            SaveMeshes(meshes);
            if (kept.Count > 0)
                Debug.Log($"[MM] Mansion surfaces: kept the map's own look (except on ceilings) for {string.Join(", ", kept.OrderBy(name => name))}.");
            tileCount = count;
            return tiles.childCount;
        }

        /// <summary>Whether <paramref name="material"/> is one of the map's <see cref="StructuralMaterials"/>.</summary>
        static bool IsStructural(Material material) =>
            material != null && StructuralMaterials.Any(prefix => material.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The triangles of <paramref name="mesh"/>, moved by <paramref name="toRoot"/>, sorted into square cells
        /// <paramref name="tile"/> wide on the ground plan; a triangle across a cell edge is clipped at it. A floor,
        /// wall or ceiling triangle (<see cref="Classify"/>; floors and walls only in a <paramref name="structural"/>
        /// submesh) goes into the extra submesh of its <see cref="SurfaceKind"/>, its UVs laid flat on its face in repeats
        /// of <paramref name="repeats"/> (world units, per surface), whatever the map's own UVs were.
        /// </summary>
        static IEnumerable<(Vector2Int cell, TileMesh piece)> Cut(Mesh mesh, Matrix4x4 toRoot, float tile, bool[] structural, float[] repeats) {
            var positions = new List<Vector3>(); mesh.GetVertices(positions);
            var normals = new List<Vector3>(); mesh.GetNormals(normals);
            var tangents = new List<Vector4>(); mesh.GetTangents(tangents);
            var uv0 = new List<Vector2>(); mesh.GetUVs(0, uv0);
            var uv1 = new List<Vector2>(); mesh.GetUVs(1, uv1);
            var colors = new List<Color>(); mesh.GetColors(colors);
            Matrix4x4 normalMatrix = toRoot.inverse.transpose;
            // A mirrored source (the workshops have a scale of -1) turns its triangles inside out once baked flat.
            bool mirrored = toRoot.determinant < 0f;
            var verts = new Vert[positions.Count];
            for (int i = 0; i < verts.Length; i++) {
                Vector4 t = i < tangents.Count ? tangents[i] : new Vector4(1f, 0f, 0f, 1f);
                Vector3 tangent = toRoot.MultiplyVector(t).normalized;
                verts[i] = new Vert {
                    position = toRoot.MultiplyPoint3x4(positions[i]),
                    normal = i < normals.Count ? normalMatrix.MultiplyVector(normals[i]).normalized : Vector3.up,
                    tangent = new Vector4(tangent.x, tangent.y, tangent.z, mirrored ? -t.w : t.w),
                    uv0 = i < uv0.Count ? uv0[i] : Vector2.zero,
                    uv1 = i < uv1.Count ? uv1[i] : Vector2.zero,
                    color = i < colors.Count ? colors[i] : Color.white,
                };
            }

            var cells = new Dictionary<Vector2Int, TileMesh>();
            int slotCount = mesh.subMeshCount + SurfaceFinishes.Length;
            TileMesh CellMesh(Vector2Int cell) {
                if (!cells.TryGetValue(cell, out TileMesh piece))
                    cells[cell] = piece = new TileMesh(slotCount);
                return piece;
            }
            var triangle = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++) {
                mesh.GetTriangles(triangle, sub);
                for (int i = 0; i + 2 < triangle.Count; i += 3) {
                    Vert a = verts[triangle[i]], b = mirrored ? verts[triangle[i + 2]] : verts[triangle[i + 1]], c = mirrored ? verts[triangle[i + 1]] : verts[triangle[i + 2]];
                    int target = sub;
                    Vector3 faceNormal = (a.normal + b.normal + c.normal) / 3f;
                    SurfaceKind? surface = Classify(faceNormal, structural[sub]);
                    if (surface.HasValue) {
                        SurfaceKind kind = surface.Value;
                        target = mesh.subMeshCount + (int)kind;
                        float repeat = repeats[(int)kind];
                        a = Refinished(a, kind, faceNormal, repeat); b = Refinished(b, kind, faceNormal, repeat); c = Refinished(c, kind, faceNormal, repeat);
                    }
                    float minX = Mathf.Min(a.position.x, b.position.x, c.position.x), maxX = Mathf.Max(a.position.x, b.position.x, c.position.x);
                    float minZ = Mathf.Min(a.position.z, b.position.z, c.position.z), maxZ = Mathf.Max(a.position.z, b.position.z, c.position.z);
                    int x0 = Mathf.FloorToInt(minX / tile), x1 = Mathf.FloorToInt(maxX / tile);
                    int z0 = Mathf.FloorToInt(minZ / tile), z1 = Mathf.FloorToInt(maxZ / tile);
                    if (x0 == x1 && z0 == z1) {
                        TileMesh piece = CellMesh(new Vector2Int(x0, z0));
                        piece.Add(target, a); piece.Add(target, b); piece.Add(target, c);
                        continue;
                    }
                    for (int cx = x0; cx <= x1; cx++)
                    for (int cz = z0; cz <= z1; cz++) {
                        List<Vert> polygon = new() { a, b, c };
                        polygon = Clip(polygon, 0, cx * tile, true);
                        polygon = Clip(polygon, 0, (cx + 1) * tile, false);
                        polygon = Clip(polygon, 2, cz * tile, true);
                        polygon = Clip(polygon, 2, (cz + 1) * tile, false);
                        if (polygon.Count < 3 || Area(polygon) < MinPieceArea * Scale * Scale)
                            continue;
                        TileMesh piece = CellMesh(new Vector2Int(cx, cz));
                        for (int k = 1; k + 1 < polygon.Count; k++) {
                            piece.Add(target, polygon[0]); piece.Add(target, polygon[k]); piece.Add(target, polygon[k + 1]);
                        }
                    }
                }
            }
            return cells.OrderBy(cell => cell.Key.x).ThenBy(cell => cell.Key.y).Select(cell => (cell.Key, cell.Value));
        }

        /// <summary>
        /// Which mansion finish a face with this (average) normal takes: any face looking steeply down is ceiling; a
        /// face in a structural material is floor when it looks up, ceiling when it looks down and wall when it is
        /// upright; anything else keeps the map's material (null).
        /// </summary>
        static SurfaceKind? Classify(Vector3 normal, bool structural) {
            if (normal.y < -CeilingNormalMin)
                return SurfaceKind.Ceiling;
            if (!structural)
                return null;
            if (normal.y > WallNormalMaxY)
                return SurfaceKind.Floor;
            return normal.y < -WallNormalMaxY ? SurfaceKind.Ceiling : SurfaceKind.Wall;
        }

        /// <summary>
        /// A vertex of a re-finished face, mapped flat on it in repeats of <paramref name="repeat"/>: floors and ceilings
        /// from the plan position, walls along the wall (from the face's level normal) and up. The tangent goes with
        /// those UVs (URP's bitangent is the normal crossed with it, times its w), so the finishes' normal maps light
        /// the right way (the mansion stands upright in its root).
        /// </summary>
        static Vert Refinished(Vert v, SurfaceKind surface, Vector3 faceNormal, float repeat) {
            switch (surface) {
                case SurfaceKind.Floor:
                    v.uv0 = new Vector2(v.position.x, v.position.z) / repeat;
                    v.tangent = new Vector4(1f, 0f, 0f, -1f);
                    break;
                case SurfaceKind.Ceiling:
                    v.uv0 = new Vector2(v.position.x, v.position.z) / repeat;
                    v.tangent = new Vector4(1f, 0f, 0f, 1f);
                    break;
                default:
                    // Along the wall to the right of someone facing it, so the plaster is not drawn mirrored.
                    Vector3 level = new(faceNormal.x, 0f, faceNormal.z);
                    Vector3 across = level.sqrMagnitude > 1e-6f ? Vector3.Cross(level, Vector3.up).normalized : Vector3.right;
                    v.uv0 = new Vector2(Vector3.Dot(v.position, across), v.position.y) / repeat;
                    v.tangent = new Vector4(across.x, across.y, across.z, -1f);
                    break;
            }
            return v;
        }

        /// <summary>
        /// The part of <paramref name="polygon"/> on one side of the plane where coordinate <paramref name="axis"/>
        /// is <paramref name="bound"/>: above it with <paramref name="keepAbove"/>, else below (Sutherland-Hodgman).
        /// </summary>
        static List<Vert> Clip(List<Vert> polygon, int axis, float bound, bool keepAbove) {
            var kept = new List<Vert>(polygon.Count + 2);
            for (int i = 0; i < polygon.Count; i++) {
                Vert a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                float da = keepAbove ? a.position[axis] - bound : bound - a.position[axis];
                float db = keepAbove ? b.position[axis] - bound : bound - b.position[axis];
                if (da >= 0f)
                    kept.Add(a);
                if ((da >= 0f) != (db >= 0f))
                    kept.Add(Vert.Lerp(a, b, da / (da - db)));
            }
            return kept;
        }

        static float Area(List<Vert> polygon) {
            Vector3 sum = Vector3.zero;
            for (int k = 1; k + 1 < polygon.Count; k++)
                sum += Vector3.Cross(polygon[k].position - polygon[0].position, polygon[k + 1].position - polygon[0].position);
            return sum.magnitude * 0.5f;
        }

        /// <summary>
        /// The tile's mesh, with one submesh for each of <paramref name="slots"/> that has a material and triangles
        /// here, and <paramref name="materials"/> to draw them; null when nothing in the tile is drawn.
        /// </summary>
        static Mesh ToMesh(TileMesh piece, string name, Material[] slots, out Material[] materials) {
            int[] used = Enumerable.Range(0, piece.triangles.Length).Where(i => slots[i] != null && piece.triangles[i].Count > 0).ToArray();
            materials = used.Select(i => slots[i]).ToArray();
            if (used.Length == 0)
                return null;
            var mesh = new Mesh { name = name };
            if (piece.positions.Count > ushort.MaxValue)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(piece.positions);
            mesh.SetNormals(piece.normals);
            mesh.SetTangents(piece.tangents);
            mesh.SetUVs(0, piece.uv0);
            mesh.SetUVs(1, piece.uv1);
            mesh.SetColors(piece.colors);
            mesh.subMeshCount = used.Length;
            for (int i = 0; i < used.Length; i++)
                mesh.SetTriangles(piece.triangles[used[i]], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Saves the tile meshes as one asset, so the scene refers to them rather than carrying them inline.</summary>
        static void SaveMeshes(List<Mesh> meshes) {
            if (meshes.Count == 0)
                return;
            AssetDatabase.CreateAsset(meshes[0], TileMeshPath);
            for (int i = 1; i < meshes.Count; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], TileMeshPath);
        }

        static string Path(Transform t, Transform root) {
            var names = new List<string>();
            for (; t != null && t != root; t = t.parent)
                names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }

        // ---------------------------------------------------------------- floors

        /// <summary>A probed spot on an indoor floor (world space) and the ceiling height over it.</summary>
        readonly struct FloorSpot {
            public readonly Vector3 floor;
            public readonly float ceiling;
            public FloorSpot(Vector3 floor, float ceiling) { this.floor = floor; this.ceiling = ceiling; }
        }

        /// <summary>
        /// Every indoor floor under a grid over the mansion's colliders: each upward-facing hit straight down
        /// (so every storey) with a ceiling over it and NavMesh on it. In grid order, so a rerun places the same.
        /// </summary>
        static List<FloorSpot> FindFloors(Transform mansion, PhysicsScene physics) {
            var spots = new List<FloorSpot>();
            Collider[] colliders = SurfaceParts.Select(name => mansion.Find(name)).Where(part => part != null)
                .SelectMany(part => part.GetComponentsInChildren<Collider>()).Where(c => c.enabled && !c.isTrigger).ToArray();
            if (colliders.Length == 0) {
                Debug.LogWarning("[MM] The mansion has no colliders to find its floors from.");
                return spots;
            }
            Bounds bounds = colliders[0].bounds;
            foreach (Collider c in colliders)
                bounds.Encapsulate(c.bounds);
            bool useNavMesh = NavMesh.CalculateTriangulation().vertices.Length > 0;
            if (!useNavMesh)
                Debug.LogWarning("[MM] No NavMesh is loaded for the mansion; its floors are found from colliders alone.");

            float step = ProbeSpacing * Scale;
            var hits = new RaycastHit[32];
            for (float x = bounds.min.x + step * 0.5f; x < bounds.max.x; x += step)
            for (float z = bounds.min.z + step * 0.5f; z < bounds.max.z; z += step) {
                Vector3 top = new(x, bounds.max.y + 1f, z);
                int n = physics.Raycast(top, Vector3.down, hits, bounds.size.y + 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit hit in hits.Take(n).OrderByDescending(h => h.point.y)) {
                    if (hit.normal.y < FloorNormalMin || !hit.collider.transform.IsChildOf(mansion))
                        continue;
                    if (!physics.Raycast(hit.point + Vector3.up * (0.1f * Scale), Vector3.up, out RaycastHit ceiling, MaxCeilingHeight * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;
                    if (useNavMesh && !NavMesh.SamplePosition(hit.point, out _, NavMeshSnap * Scale, NavMesh.AllAreas))
                        continue;
                    spots.Add(new FloorSpot(hit.point, ceiling.point.y));
                }
            }
            return spots;
        }

        static bool Near(Vector3 a, Vector3 b, float distance) =>
            Mathf.Abs(a.y - b.y) < StoreySpan * Scale && new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < distance * distance;

        // ---------------------------------------------------------------- light reach

        /// <summary>
        /// How many lights reach each drawn surface of the mansion, kept up to date as lights are added, so no
        /// new light pushes a surface past URP's per-object limit (it would drop one and pools would pop).
        /// </summary>
        sealed class LightReach {
            /// <summary>A drawn surface: its bounds (read once) and how many lights reach it.</summary>
            sealed class Surface {
                public MeshRenderer renderer;
                public Bounds bounds;
                public int lights;
            }

            readonly List<(Vector3 at, float range)> lights = new();
            readonly List<Surface> surfaces = new();
            readonly Transform mansion;

            public LightReach(Transform mansion) {
                this.mansion = mansion;
                foreach (Light light in mansion.GetComponentsInChildren<Light>())
                    if (light.enabled && light.type is LightType.Point or LightType.Spot)
                        lights.Add((light.transform.position, light.range));
                foreach (MeshRenderer renderer in mansion.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.enabled)
                        Track(renderer);
            }

            static bool Reaches(Bounds bounds, Vector3 at, float range) => bounds.SqrDistance(at) <= range * range;

            /// <summary>A point counts as lit when an existing light is near enough.</summary>
            public bool IsLit(Vector3 at) => lights.Any(l => (l.at - at).sqrMagnitude < l.range * LitShare * l.range * LitShare);

            /// <summary>Whether a light here would keep every surface it reaches within the limit.</summary>
            public bool Fits(Vector3 at, float range) =>
                surfaces.All(s => s.lights < MM_HotelLighting.MaxLightsPerObject || !Reaches(s.bounds, at, range));

            public void Add(Light light) {
                Vector3 at = light.transform.position;
                lights.Add((at, light.range));
                foreach (Surface surface in surfaces)
                    if (Reaches(surface.bounds, at, light.range))
                        surface.lights++;
            }

            /// <summary>Counts a surface (also a lamp group's new furniture) with the lights already placed.</summary>
            public void Track(MeshRenderer renderer) {
                Bounds bounds = renderer.bounds;
                surfaces.Add(new Surface { renderer = renderer, bounds = bounds, lights = lights.Count(l => Reaches(bounds, l.at, l.range)) });
            }

            public (int count, string where) Worst() {
                if (surfaces.Count == 0)
                    return (0, "nothing");
                Surface worst = surfaces.OrderByDescending(s => s.lights).First();
                return (worst.lights, Path(worst.renderer.transform, mansion));
            }
        }

        // ---------------------------------------------------------------- lamp groups

        /// <summary>What <see cref="PlaceLampGroups"/> did: groups placed, of them with a painting, slots left empty, and groups left out at the light limit.</summary>
        readonly struct GroupCounts {
            public readonly int placed, painted, skipped, blocked;
            public GroupCounts(int placed, int painted, int skipped, int blocked) { this.placed = placed; this.painted = painted; this.skipped = skipped; this.blocked = blocked; }
        }

        /// <summary>
        /// A standing lamp and a furniture set against a wall near every probed spot that has no lamp (or empty slot)
        /// within its spacing, where the wall behind is unbroken (no doorway) and the floor in front is clear. See the
        /// class summary for how the groups vary.
        /// </summary>
        static GroupCounts PlaceLampGroups(Transform mansion, PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials) {
            // Every slot taken so far: Apply Atmosphere's lamps, our groups, and the slots left empty on purpose.
            var taken = new List<Vector3>();
            Transform atmosphere = mansion.Find(AtmosphereLampsName);
            if (atmosphere != null)
                foreach (Transform lamp in atmosphere)
                    if (lamp.GetComponentInChildren<Light>() != null)
                        taken.Add(lamp.position);
            var sets = new List<(Vector3 at, int set)>();
            var paintings = new List<(Vector3 at, MM_HotelPaintings.Scene scene)>();
            Material glow = AssetDatabase.LoadAssetAtPath<Material>(LampGlowMaterialPath);
            PropLight bulb = MM_HotelLighting.PropLightFor(LampModel);
            int placed = 0, painted = 0, skipped = 0, blocked = 0;
            foreach (FloorSpot spot in spots) {
                float spacing = LampSpacing * Mathf.Lerp(SpacingMin, SpacingMax, Hash01(spot.floor, SaltSpacing)) * Scale;
                if (taken.Any(l => Near(l, spot.floor, spacing)))
                    continue;
                if (!FindWall(physics, mansion, spot.floor, out Vector3 origin, out Quaternion facing))
                    continue;
                if (taken.Any(l => Near(l, origin, spacing)))
                    continue;
                if (Hash01(origin, SaltSkip) < SkipShare) {
                    taken.Add(origin);
                    skipped++;
                    continue;
                }
                Transform group = new GameObject($"Lamp Group {placed + 1:00}").transform;
                group.SetParent(parent, false);
                group.SetPositionAndRotation(origin, facing);
                Transform lampModel = AddPiece(group, new Piece(LampModel, 0f));
                if (glow != null)
                    foreach (MeshRenderer renderer in lampModel.GetComponentsInChildren<MeshRenderer>())
                        renderer.sharedMaterial = glow;
                Bounds lampBounds = MM_HotelBuilder.LocalBounds(lampModel, group);
                Vector3 bulbAt = group.TransformPoint(new Vector3(lampBounds.center.x, lampBounds.min.y + lampBounds.size.y * bulb.height, lampBounds.center.z));
                float range = bulb.range * Scale;
                if (!reach.Fits(bulbAt, range)) {
                    Object.DestroyImmediate(group.gameObject);
                    blocked++;
                    continue;
                }
                Light light = MM_HotelLighting.NewPointLight("Lamp Light", group, group.InverseTransformPoint(bulbAt), bulb.color, range, bulb.intensity * Scale * Scale);
                reach.Add(light);

                int setIndex = ChooseSet(origin, sets);
                FurnitureSet set = Sets[setIndex];
                group.name += $" ({set.name})";
                for (int i = 0; i < set.pieces.Length; i++) {
                    Piece piece = set.pieces[i];
                    float turn = (Hash01(origin, SaltPieceBase + i) * 2f - 1f) * PieceYawJitter;
                    AddPiece(group, new Piece(piece.model, piece.along, piece.yaw + turn));
                }
                if (Hash01(origin, SaltPainting) < PaintingShare && TryHangPainting(physics, mansion, group, set, lampBounds, paintings, materials))
                    painted++;
                foreach (MeshRenderer renderer in group.GetComponentsInChildren<MeshRenderer>())
                    reach.Track(renderer);
                taken.Add(origin);
                sets.Add((origin, setIndex));
                placed++;
            }
            return new GroupCounts(placed, painted, skipped, blocked);
        }

        /// <summary>A repeatable 0..1 value for a spot (to the centimetre, in plan metres) and a salt: moving one group never reshuffles the others.</summary>
        static float Hash01(Vector3 at, int salt) {
            unchecked {
                uint h = (uint)DressingSeed;
                h = h * 31u + (uint)Mathf.RoundToInt(at.x / Scale * 100f);
                h = h * 31u + (uint)Mathf.RoundToInt(at.y / Scale * 100f);
                h = h * 31u + (uint)Mathf.RoundToInt(at.z / Scale * 100f);
                h = h * 31u + (uint)salt;
                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h & 0xffffu) / 65536f;
            }
        }

        /// <summary>Picks from <paramref name="count"/> choices from a hashed start, stepping on past any <paramref name="usedNearby"/> rejects.</summary>
        static int Pick(Vector3 at, int salt, int count, System.Func<int, bool> usedNearby) {
            int start = Mathf.FloorToInt(Hash01(at, salt) * count);
            for (int k = 0; k < count; k++) {
                int choice = (start + k) % count;
                if (!usedNearby(choice))
                    return choice;
            }
            return start;
        }

        /// <summary>The set for a group at <paramref name="at"/>: hashed, but never one a group within <see cref="SetRepeatDistance"/> already has.</summary>
        static int ChooseSet(Vector3 at, List<(Vector3 at, int set)> placed) =>
            Pick(at, SaltSet, Sets.Length, set => placed.Any(p => p.set == set && Near(p.at, at, SetRepeatDistance * Scale)));

        // ---------------------------------------------------------------- paintings

        /// <summary>
        /// Hangs a painting over <paramref name="set"/>'s furniture at <see cref="PaintingHeight"/>, flush on the wall
        /// the group backs onto, if a canvas fits there: <see cref="PaintingLampClearance"/> clear of the lamp
        /// (<paramref name="lamp"/>, in the group's space) sideways, clear of every other piece of the group and of the
        /// ceiling, inside the stretch of wall <see cref="CanStand"/> checked, on wall that is flat and square under
        /// the whole frame, with nothing of the map's in the way.
        /// </summary>
        static bool TryHangPainting(PhysicsScene physics, Transform mansion, Transform group, FurnitureSet set, Bounds lamp,
            List<(Vector3 at, MM_HotelPaintings.Scene scene)> hung, MM_HotelMaterials materials) {
            Vector3 origin = group.position, inward = group.forward;
            if (!physics.Raycast(origin + inward * (GroupDepth * 0.5f * Scale) + Vector3.up * (FootprintLift * Scale), Vector3.up, out RaycastHit ceiling,
                    MaxCeilingHeight * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            float headroom = (ceiling.point.y - origin.y) / Scale;
            var pieces = new List<Bounds>();
            foreach (Transform piece in group)
                if (piece.GetComponentInChildren<MeshRenderer>() != null)
                    pieces.Add(MM_HotelBuilder.LocalBounds(piece, group));

            float centreY = PaintingHeight * Scale, gap = PaintingClearance * Scale;
            // How far the lamp reaches either side of its pole (its shade's rim), in metres.
            float lampReach = Mathf.Max(-lamp.min.x, lamp.max.x) / Scale;
            int first = Mathf.FloorToInt(Hash01(origin, SaltCanvas) * PaintingCanvases.Length);
            for (int k = 0; k < PaintingCanvases.Length; k++) {
                Vector2 canvas = PaintingCanvases[(first + k) % PaintingCanvases.Length];
                float halfWidth = canvas.x * 0.5f + MM_HotelPaintings.FrameBorder, halfHeight = canvas.y * 0.5f + MM_HotelPaintings.FrameBorder;
                // On the set's side of the lamp, moved further out if the frame would come within the clearance of the shade.
                float alongMetres = Mathf.Sign(set.paintingAlong) * Mathf.Max(Mathf.Abs(set.paintingAlong), lampReach + PaintingLampClearance + halfWidth);
                if (PaintingHeight + halfHeight + PaintingClearance > headroom || Mathf.Abs(alongMetres) + halfWidth > GroupHalfWidth)
                    continue;
                float along = alongMetres * Scale;
                float left = along - halfWidth * Scale, right = along + halfWidth * Scale, bottom = centreY - halfHeight * Scale;
                if (pieces.Any(b => b.max.y > bottom - gap && b.min.x < right + gap && b.max.x > left - gap))
                    continue;
                if (!FlushWall(physics, mansion, group, along, centreY, halfWidth * Scale, halfHeight * Scale, out float wallZ))
                    continue;
                // Nothing of the map's (a sconce, a pipe) where the frame goes.
                Vector3 frameCentre = group.TransformPoint(new Vector3(along, centreY, wallZ + (PaintingOverlapInset + MM_HotelPaintings.FrameDepth) * 0.5f * Scale));
                Vector3 frameHalf = new Vector3(halfWidth, halfHeight, (MM_HotelPaintings.FrameDepth - PaintingOverlapInset) * 0.5f) * Scale;
                if (physics.OverlapBox(frameCentre, frameHalf, FootprintHits, group.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) > 0)
                    continue;

                MM_HotelPaintings.Scene scene = MM_HotelPaintings.All[Pick(origin, SaltScene, MM_HotelPaintings.All.Length,
                    i => hung.Any(h => h.scene == MM_HotelPaintings.All[i] && Near(h.at, origin, PaintingRepeatDistance * Scale)))];
                bool mirrored = Hash01(origin, SaltMirror) < 0.5f;
                MM_HotelPaintings.Hang(materials, scene, canvas, mirrored, group, new Vector3(along, centreY, wallZ), 0f, Scale);
                hung.Add((origin, scene));
                return true;
            }
            return false;
        }

        /// <summary>
        /// Whether the wall behind a frame (centred <paramref name="along"/> the group's wall at <paramref name="centreY"/>,
        /// these half sizes; all in the group's space) is flat and square to the group under all of it:
        /// <paramref name="wallZ"/> is where its face is (the frontmost hit, so the frame's back never sinks into it).
        /// </summary>
        static bool FlushWall(PhysicsScene physics, Transform mansion, Transform group, float along, float centreY, float halfWidth, float halfHeight, out float wallZ) {
            wallZ = 0f;
            float probeOut = PaintingProbeOut * Scale, inset = PaintingProbeInset * Scale;
            float nearest = float.NegativeInfinity, furthest = float.PositiveInfinity;
            for (int sx = -1; sx <= 1; sx++)
            for (int sy = -1; sy <= 1; sy++) {
                Vector3 from = group.TransformPoint(new Vector3(along + sx * (halfWidth - inset), centreY + sy * (halfHeight - inset), probeOut));
                if (!physics.Raycast(from, -group.forward, out RaycastHit wall, probeOut + WallFlatness * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || !wall.collider.transform.IsChildOf(mansion) || Vector3.Dot(wall.normal, group.forward) < PaintingWallSquare)
                    return false;
                float z = group.InverseTransformPoint(wall.point).z;
                nearest = Mathf.Max(nearest, z);
                furthest = Mathf.Min(furthest, z);
            }
            if (nearest - furthest > PaintingFlushTolerance * Scale)
                return false;
            wallZ = nearest;
            return true;
        }

        /// <summary>
        /// The nearest wall round <paramref name="floor"/> that a group can stand against: <paramref name="origin"/>
        /// is the foot of the wall behind the lamp, <paramref name="facing"/> looks out into the room.
        /// </summary>
        static bool FindWall(PhysicsScene physics, Transform mansion, Vector3 floor, out Vector3 origin, out Quaternion facing) {
            origin = default;
            facing = Quaternion.identity;
            Vector3 from = floor + Vector3.up * (OpeningProbeHeights[1] * Scale);
            var walls = new List<RaycastHit>();
            for (int i = 0; i < WallProbeDirections; i++) {
                Vector3 direction = Quaternion.Euler(0f, i * 360f / WallProbeDirections, 0f) * Vector3.forward;
                if (physics.Raycast(from, direction, out RaycastHit wall, LampWallReach * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(wall.normal.y) <= WallNormalMaxY && wall.collider.transform.IsChildOf(mansion))
                    walls.Add(wall);
            }
            foreach (RaycastHit wall in walls.OrderBy(w => w.distance)) {
                Vector3 normal = new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
                Vector3 foot = new(wall.point.x, floor.y, wall.point.z);
                Quaternion turn = Quaternion.LookRotation(normal, Vector3.up);
                if (CanStand(physics, foot, turn)) {
                    origin = foot;
                    facing = turn;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Whether a group fits at <paramref name="foot"/>: unbroken wall behind, flat floor under, nothing in the way.</summary>
        static bool CanStand(PhysicsScene physics, Vector3 foot, Quaternion facing) {
            Vector3 right = facing * Vector3.right, inward = facing * Vector3.forward;
            float halfWidth = GroupHalfWidth * Scale, depth = GroupDepth * Scale;
            // The wall behind: every ray across the group, at every height, hits it at about the same distance.
            foreach (float height in OpeningProbeHeights)
                for (int i = 0; i < OpeningProbes; i++) {
                    float along = Mathf.Lerp(-halfWidth, halfWidth, i / (OpeningProbes - 1f));
                    Vector3 from = foot + right * along + inward * depth + Vector3.up * (height * Scale);
                    if (!physics.Raycast(from, -inward, out RaycastHit wall, depth + WallFlatness * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        || Mathf.Abs(wall.distance - depth) > WallFlatness * Scale)
                        return false;
                }
            // The floor under its corners: no step, no stair, no drop.
            float step = MaxFloorStep * Scale;
            foreach (float along in new[] { -halfWidth, halfWidth })
            foreach (float off in new[] { WallClearance * Scale, depth })
                if (!physics.Raycast(foot + right * along + inward * off + Vector3.up * step, Vector3.down, out RaycastHit ground, 2f * step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || ground.normal.y < FloorNormalMin)
                    return false;
            // Nothing standing where it goes (the map's furniture, stairs, rails).
            float boxHeight = MM_HotelPlan.DoorHeight * Scale;
            Vector3 centre = foot + inward * (WallClearance * Scale + depth * 0.5f) + Vector3.up * (FootprintLift * Scale + boxHeight * 0.5f);
            Vector3 half = new(halfWidth, boxHeight * 0.5f, depth * 0.5f - WallClearance * Scale);
            return physics.OverlapBox(centre, half, FootprintHits, facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) == 0;
        }

        /// <summary>A KayKit model in a group, turned and with its back to the wall, with no collider.</summary>
        static Transform AddPiece(Transform group, Piece piece) {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(MM_HotelProps.Load(piece.model), group);
            model.name = piece.model[(piece.model.IndexOf('/') + 1)..];
            model.transform.SetLocalPositionAndRotation(new Vector3(piece.along * Scale, 0f, 0f), Quaternion.Euler(0f, piece.yaw, 0f));
            model.transform.localScale = Vector3.one * (MM_HotelProps.PackScale(piece.model) * Scale);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(collider);
            // Push it back until its rearmost point is just off the wall.
            Bounds bounds = MM_HotelBuilder.LocalBounds(model.transform, group);
            model.transform.localPosition += Vector3.forward * (WallClearance * Scale - bounds.min.z);
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return model.transform;
        }

        // ---------------------------------------------------------------- ceiling fills

        /// <summary>
        /// A warm fill over every probed spot still dark, at least <see cref="FillSpacing"/> apart, each under a flush
        /// fixture on the ceiling straight over it (in a tall hall the fill hangs lower, but its light still has a source).
        /// </summary>
        static int PlaceFills(List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials, out int blocked) {
            var fills = new List<Vector3>();
            blocked = 0;
            float range = FillRange * Scale, intensity = FillIntensity * Scale * Scale;
            foreach (FloorSpot spot in spots) {
                Vector3 eye = spot.floor + Vector3.up * (MinFillHeight * 0.5f * Scale);
                if (reach.IsLit(eye) || fills.Any(f => Near(f, spot.floor, FillSpacing * Scale)))
                    continue;
                float hung = spot.ceiling - MM_HotelLighting.FillDrop * Scale;
                float y = Mathf.Clamp(hung, spot.floor.y + MinFillHeight * Scale, spot.floor.y + MaxFillHeight * Scale);
                Vector3 at = new(spot.floor.x, Mathf.Min(y, spot.ceiling - 0.1f * Scale), spot.floor.z);
                if (!reach.Fits(at, range)) {
                    blocked++;
                    continue;
                }
                Light light = MM_HotelLighting.NewPointLight($"Fill {fills.Count + 1:00}", parent, parent.InverseTransformPoint(at), MM_HotelLighting.FillColor, range, intensity);
                reach.Add(light);
                fills.Add(spot.floor);
                Fixture(light.transform, spot.ceiling, materials);
            }
            return fills.Count;
        }

        /// <summary>The hotel's flush ceiling fixture (glowing glass in an oak rim) over a fill, at the ceiling.</summary>
        static void Fixture(Transform fill, float ceiling, MM_HotelMaterials materials) {
            Disc("Fixture Rim", fill, ceiling, MM_HotelLighting.FixtureRimDiameter, MM_HotelLighting.FixtureRimDepth, materials.For(Finish.Wood, Vector3.one * MM_HotelLighting.FixtureRimDiameter));
            Disc("Fixture", fill, ceiling, MM_HotelLighting.FixtureDiameter, MM_HotelLighting.FixtureDepth, materials.For(Finish.Glow, Vector3.one));
        }

        /// <summary>A flat disc (metres) flush under the ceiling, straight over <paramref name="fill"/>, with no collider or shadow.</summary>
        static void Disc(string name, Transform fill, float ceiling, float diameter, float depth, Material material) {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(fill, false);
            disc.transform.position = new Vector3(fill.position.x, ceiling - depth * 0.5f * Scale, fill.position.z);
            // Unity's cylinder is 1 across and 2 tall.
            disc.transform.localScale = new Vector3(diameter, depth * 0.5f, diameter) * Scale;
            MeshRenderer renderer = disc.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(disc, StaticEditorFlags.BatchingStatic);
        }
    }
}
