using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// Builds <see cref="MM_HotelPlan"/> under one root, in plan metres, then scales the root to the game's
    /// characters, so the plan reads like a real floor plan. Walls are split round their doors and windows
    /// (and into short pieces, for the per-object light limit), outside walls get a brick skin, every opening
    /// a wooden casing, and every indoor face a skirting board. Rooms get a floor, a ceiling and a parapeted
    /// roof over them, props get box colliders, and lit props and big rooms get shadowless point lights
    /// (<see cref="MM_HotelLighting"/>), each fill under a flush ceiling fixture. Trim, fixtures and copings have
    /// no colliders, so they never snag a player or change the NavMesh.
    /// </summary>
    public sealed class MM_HotelBuilder {
        /// <summary>Name of the group that holds the pool's basin (the NavMesh treats it as not walkable).</summary>
        public const string PoolBasinName = "Pool Basin";

        // ---- the grounds and the roof (plan metres)
        /// <summary>The paved walk round the hotel, and the drive's sides from the gate to the front door.</summary>
        const float GardenWalk = 2.4f, DriveWest = 23f, DriveEast = 33f;
        /// <summary>How far the roof overhangs the outer walls, how far its top stands above the ceilings, and its thickness.</summary>
        const float RoofOverhang = 0.6f, RoofRise = 0.35f, RoofThickness = 0.3f;
        /// <summary>The brick parapet round the roof's edge and round the court.</summary>
        const float ParapetHeight = 0.6f, ParapetThickness = 0.25f;
        /// <summary>The stucco coping on parapets and garden walls: its height, and how far it overhangs each face.</summary>
        const float CopingHeight = 0.08f, CopingOverhang = 0.04f;
        /// <summary>
        /// Skylights on the roof (plan x, z of their middles, over the lobby, the ballroom and the kitchen): a curb this
        /// big and this tall, under a pane of lit glass, so from above the roof shows the warm rooms under it.
        /// </summary>
        static readonly Vector2[] Skylights = { new(22f, 6f), new(34f, 6f), new(8f, 21f), new(48f, 19f) };
        const float SkylightSize = 1.8f, SkylightCurb = 0.35f, SkylightCurbWidth = 0.15f, SkylightPane = 0.04f;
        /// <summary>
        /// Glazing bars over each skylight's pane, splitting it into this many lights each way: without them a skylight
        /// read from above as a flat beige square. The bars' width and how far they stand proud of the pane.
        /// </summary>
        const int SkylightLights = 3;
        const float SkylightBarWidth = 0.06f, SkylightBarProud = 0.04f;
        /// <summary>
        /// Plant on the roof over the back of house and the guest wing (plan x, z of their middles, and their footprint
        /// along x and z): boxy housings, each under a darker grille, so the roof is a working roof, not a slab.
        /// </summary>
        static readonly (Vector2 at, Vector2 size)[] RoofUnits = {
            (new(6f, 37.5f), new(2.2f, 1.4f)), (new(30f, 38f), new(1.6f, 1.6f)), (new(51f, 37f), new(2.4f, 1.5f)), (new(52f, 28f), new(1.4f, 1.4f)),
        };
        const float RoofUnitHeight = 1.1f, RoofUnitGrilleInset = 0.15f, RoofUnitGrilleHeight = 0.04f;
        /// <summary>
        /// A parked car's lamps (<see cref="AddCarLamps"/>): each lamp's size (across, up, and along the car), how far in from
        /// the car's side its middle is, its height as a share of the car's, and how much of its depth is set into the body.
        /// </summary>
        static readonly Vector3 CarLampSize = new(0.26f, 0.12f, 0.05f);
        const float CarLampInset = 0.32f, CarLampHeight = 0.42f, CarLampSink = 0.5f;
        /// <summary>Brick piers along the garden wall, about this far apart, with a stucco cap.</summary>
        const float PierSpacing = 8f, PierWidth = 0.8f, PierHeight = 3.6f, PierCapWidth = 0.9f, PierCapHeight = 0.1f;
        /// <summary>
        /// The dark meadow beyond the garden wall, so the night past it is ground, not a black void: how far it reaches
        /// out from the wall, and the band next to the wall (within reach of the garden's lamps) that is cut into
        /// lawn-sized tiles for the per-object light limit; past it, no light reaches and the field is a few big pieces.
        /// It reaches far enough that the fog (<see cref="MM_HotelLighting.FogDensity"/>) has fully hidden its edge, so the
        /// ground meets the sky's haze instead of ending in a hard line under it.
        /// </summary>
        const float FieldReach = 220f, FieldLitBand = 8f;
        /// <summary>The field's top (just under the lawn's, which meets it under the garden wall) and its thickness.</summary>
        const float FieldTop = -0.03f, FieldThickness = 0.04f;

        // ---- walls and joinery (plan metres)
        /// <summary>The brick skin on an outside wall's outer face.</summary>
        const float BrickSkin = 0.05f;
        /// <summary>A door, arch or window casing: its jambs' width, how far it stands proud of each face, and its head's height.</summary>
        const float CasingWidth = 0.1f, CasingProud = 0.03f, CasingHead = 0.12f;
        /// <summary>How far a casing's head runs past its jambs either side.</summary>
        const float CasingEar = 0.03f;
        /// <summary>How far a casing reaches into its opening, lining the wall's cut edge (which would otherwise flicker against it).</summary>
        const float CasingLining = 0.02f;
        /// <summary>A window sill's thickness, and how far it stands out from each face (beyond the casing, so it reads as a ledge).</summary>
        const float SillThickness = 0.05f, SillProud = 0.075f;
        /// <summary>
        /// The wooden cross over an outside window's pane: its bars' width, and their depth through the wall (they
        /// straddle the glass, <see cref="PaneThickness"/> thick, at the wall's centre line).
        /// </summary>
        const float MullionWidth = 0.04f, MullionDepth = 0.09f, PaneThickness = 0.05f;
        /// <summary>
        /// How the outside windows vary, so a front is not a row of identical cream panels: this share of them dark (an
        /// empty room: night glass, curtains open), the rest glowing at their own share of the lit glass's glow, with their
        /// curtains half-drawn (each curtain covering this share of the window's width). Each window's values are hashed
        /// from its place on the plan (<see cref="MM_HotelPlan.Jitter"/>, with these salts), so every build is the same.
        /// </summary>
        const float DarkWindowShare = 0.25f, WindowGlowMin = 0.6f, WindowGlowMax = 1f, CurtainShareMin = 0.18f, CurtainShareMax = 0.3f;
        const int WindowDarkSalt = 11, WindowGlowSalt = 12, CurtainSalt = 13;
        /// <summary>A prop with its back to a wall (<see cref="PropSpec.backed"/>) stands this far off the wall's face.</summary>
        const float BackedWallGap = 0.02f;
        /// <summary>
        /// The skirting board at the foot of every indoor face, and the dado rail (centre height) in rooms that have
        /// one (<see cref="RoomSpec.dado"/>). Each stands less proud than a casing, so the casing covers its ends.
        /// </summary>
        const float SkirtingHeight = 0.12f, SkirtingProud = 0.015f;
        /// <summary>
        /// The warm plaster skin (<see cref="Finish.CourtPlaster"/>) on every face that looks into the open pool court: how
        /// far it stands proud of the wall (less than a casing, so the casings cover its ends).
        /// </summary>
        const float CourtSkin = 0.01f;
        const float DadoHeight = 1f, DadoRailHeight = 0.06f, DadoProud = 0.02f;
        /// <summary>How many times a ceiling fixture is pushed off the columns (<see cref="ClearOfColumns"/>): one push can bring it near another.</summary>
        const int ColumnPushPasses = 4;
        /// <summary>How far past a face the room it looks into is looked up, and the shortest trim worth a box.</summary>
        const float FaceProbe = 0.05f, MinTrim = 0.01f;
        /// <summary>A wall's two faces: +1 its outward (brick) side, -1 the other.</summary>
        static readonly int[] Sides = { 1, -1 };

        readonly MM_HotelMaterials materials;
        /// <summary>The pines' dark green (<see cref="MM_HotelFoliage"/>), made once per build when the first pine is placed.</summary>
        Material pineMaterial;
        /// <summary>
        /// The re-covered pieces' material per cover and source material (<see cref="MM_HotelUpholstery"/>; a warmed copy
        /// depends on its pack's palette), made once per build when the first such piece is placed.
        /// </summary>
        readonly Dictionary<(Upholstery, Material), Material> covers = new();
        readonly float scale;
        readonly Transform root;
        Transform structure, glazing, furniture, lighting, grounds;
        // Unlit or decorative renderers the light-reach check skips (glass, water, roofs above the ceilings).
        readonly HashSet<Renderer> skipLightCheck = new();
        readonly List<Transform> notWalkable = new();
        // Garden piers already placed (in centimetres): a corner is the end of two walls.
        readonly HashSet<Vector2Int> piers = new();

        /// <param name="scale">World units per plan metre.</param>
        public MM_HotelBuilder(MM_HotelMaterials materials, float scale, string name) {
            this.materials = materials;
            this.scale = scale;
            root = new GameObject(name).transform;
        }

        public Transform Root => root;
        public Transform PoolBasin { get; private set; }

        /// <summary>
        /// Groups whose tops must never be NavMesh: the pool, the roof, every wall (garden walls and the pool rim
        /// included) and all furniture, desks and counters. Baked as walkable, each top becomes an island that
        /// NPCs, coins and spawns land on (a figure on the roof or a car).
        /// </summary>
        public IReadOnlyList<Transform> NotWalkable => notWalkable;

        public Transform Build() {
            // A plan that hangs the same scene twice in a room or in two rooms side by side fails here, before any work.
            MM_HotelPlan.CheckPaintings();
            structure = Group("Structure");
            glazing = Group("Windows");
            furniture = Group("Furniture");
            notWalkable.Add(furniture);
            lighting = Group("Lights");
            grounds = Group("Grounds");
            BuildGrounds();
            foreach (RoomSpec room in MM_HotelPlan.Rooms)
                BuildRoom(room);
            BuildRoof();
            BuildPool();
            foreach (WallSpec wall in MM_HotelPlan.Walls)
                BuildWall(wall);
            foreach (BlockSpec block in MM_HotelPlan.Blocks) {
                GameObject piece = !block.round ? Box(block.name, furniture, block.center, block.size, block.finish, collider: block.solid)
                    : block.standing ? Disc(block.name, furniture, block.center, block.size.x, block.size.y, block.finish)
                    : Dial(block.name, furniture, block.center, block.size.x, block.size.z, block.finish);
                piece.transform.localRotation = Quaternion.Euler(0f, block.yaw, 0f) * piece.transform.localRotation;
            }
            foreach (PropSpec prop in MM_HotelPlan.Props)
                PlaceProp(prop);
            foreach (PaintingSpec painting in MM_HotelPlan.Paintings)
                HangPainting(painting);
            foreach (Vector3 at in MM_HotelPlan.CounterLights())
                MM_HotelLighting.NewPointLight("Counter Light", lighting, at, MM_HotelLighting.CounterLightColor, MM_HotelLighting.CounterLightRange,
                    MM_HotelLighting.CounterLightIntensity);
            root.localScale = Vector3.one * scale;
            // Ranges grow with the map; intensities with its square (point lights fall off with distance squared).
            foreach (Light light in lighting.GetComponentsInChildren<Light>()) {
                light.range *= scale;
                light.intensity *= scale * scale;
            }
            return root;
        }

        Transform Group(string name, Transform parent = null) {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent != null ? parent : root, false);
            return group;
        }

        // ---------------------------------------------------------------- boxes

        /// <summary>A textured box in plan metres (centre and size), with a collider unless told otherwise.</summary>
        GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Finish finish, bool collider = true, bool shadows = true) =>
            Shape(PrimitiveType.Cube, name, parent, center, size, size, finish, collider, shadows);

        /// <summary>A flat round disc, <paramref name="depth"/> thick, with no collider and no shadow.</summary>
        GameObject Disc(string name, Transform parent, Vector3 center, float diameter, float depth, Finish finish) {
            // Unity's cylinder is 1 across and 2 tall.
            Vector3 scale = new(diameter, depth * 0.5f, diameter);
            return Shape(PrimitiveType.Cylinder, name, parent, center, scale, new Vector3(diameter, depth, diameter), finish, collider: false, shadows: false);
        }

        /// <summary>A round boss facing along z (a safe's dial), <paramref name="depth"/> deep, with no collider and no shadow.</summary>
        GameObject Dial(string name, Transform parent, Vector3 center, float diameter, float depth, Finish finish) {
            // Unity's cylinder is 1 across and 2 tall, standing along y: tipped onto its side, its face looks along z.
            Vector3 scale = new(diameter, depth * 0.5f, diameter);
            GameObject dial = Shape(PrimitiveType.Cylinder, name, parent, center, scale, new Vector3(diameter, diameter, depth), finish, collider: false, shadows: false);
            dial.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return dial;
        }

        /// <summary>A textured primitive scaled by <paramref name="scale"/>, its material tiled for an object <paramref name="size"/> big.</summary>
        GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 center, Vector3 scale, Vector3 size, Finish finish, bool collider, bool shadows) {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = center;
            shape.transform.localScale = scale;
            MeshRenderer renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.For(finish, size);
            if (!shadows)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            // Glass, water and what glows of its own (a window's curtains are lit from the room behind them).
            if (finish is Finish.Glass or Finish.FrostedGlass or Finish.LitGlass or Finish.NightGlass or Finish.Water or Finish.Glow
                or Finish.CarHeadlamp or Finish.CarTaillamp or Finish.Curtain)
                skipLightCheck.Add(renderer);
            if (!collider)
                Object.DestroyImmediate(shape.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(shape, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return shape;
        }

        /// <summary>A flat box cut into equal tiles no longer than <paramref name="maxTile"/>, for the per-object light limit.</summary>
        Transform Tiled(string name, Transform parent, Vector3 center, Vector3 size, Finish finish, bool collider = true, bool shadows = true,
            float maxTile = MM_HotelLighting.MaxTile) {
            int nx = Mathf.Max(1, Mathf.CeilToInt(size.x / maxTile - 0.01f));
            int nz = Mathf.Max(1, Mathf.CeilToInt(size.z / maxTile - 0.01f));
            if (nx * nz == 1)
                return Box(name, parent, center, size, finish, collider, shadows).transform;
            Transform group = Group(name, parent);
            group.localPosition = center;
            Vector3 tile = new(size.x / nx, size.y, size.z / nz);
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
                Box($"{name}_{ix}_{iz}", group, new Vector3(tile.x * (ix + 0.5f - nx * 0.5f), 0f, tile.z * (iz + 0.5f - nz * 0.5f)), tile, finish, collider, shadows);
            return group;
        }

        /// <summary>A slab whose top is at <paramref name="top"/>, covering <paramref name="area"/>.</summary>
        Transform Slab(string name, Transform parent, Rect area, float top, float thickness, Finish finish, bool collider = true, bool shadows = true,
            float maxTile = MM_HotelLighting.MaxTile) =>
            Tiled(name, parent, new Vector3(area.center.x, top - thickness * 0.5f, area.center.y), new Vector3(area.width, thickness, area.height), finish, collider, shadows, maxTile);

        /// <summary><paramref name="rect"/> grown by <paramref name="by"/> on every side.</summary>
        static Rect Grow(Rect rect, float by) => Rect.MinMaxRect(rect.xMin - by, rect.yMin - by, rect.xMax + by, rect.yMax + by);

        /// <summary>
        /// A band <paramref name="width"/> wide just inside <paramref name="edge"/>, as four rectangles: north and south
        /// full length, west and east between them, so no two overlap (and no faces flicker at the corners).
        /// </summary>
        static IEnumerable<Rect> Ring(Rect edge, float width) {
            yield return Rect.MinMaxRect(edge.xMin, edge.yMin, edge.xMax, edge.yMin + width);
            yield return Rect.MinMaxRect(edge.xMin, edge.yMax - width, edge.xMax, edge.yMax);
            yield return Rect.MinMaxRect(edge.xMin, edge.yMin + width, edge.xMin + width, edge.yMax - width);
            yield return Rect.MinMaxRect(edge.xMax - width, edge.yMin + width, edge.xMax, edge.yMax - width);
        }

        /// <summary><paramref name="outer"/> without <paramref name="hole"/> (which must lie inside it), as up to four rectangles.</summary>
        static IEnumerable<Rect> Around(Rect outer, Rect hole) {
            if (hole.yMin > outer.yMin) yield return Rect.MinMaxRect(outer.xMin, outer.yMin, outer.xMax, hole.yMin);
            if (hole.yMax < outer.yMax) yield return Rect.MinMaxRect(outer.xMin, hole.yMax, outer.xMax, outer.yMax);
            if (hole.xMin > outer.xMin) yield return Rect.MinMaxRect(outer.xMin, hole.yMin, hole.xMin, hole.yMax);
            if (hole.xMax < outer.xMax) yield return Rect.MinMaxRect(hole.xMax, hole.yMin, outer.xMax, hole.yMax);
        }

        // ---------------------------------------------------------------- ground, rooms, roof

        void BuildGrounds() {
            Rect house = MM_HotelPlan.House;
            int part = 0;
            // The lawn stops at the hotel (which has its own floors), a little lower so the two never fight.
            foreach (Rect lawn in Around(MM_HotelPlan.Grounds, house))
                Slab($"Lawn {++part}", grounds, lawn, -0.02f, 1f, Finish.Lawn, maxTile: MM_HotelLighting.MaxLawnTile);
            // A paved walk round the building and the cobbled drive from the gate to the front door.
            part = 0;
            foreach (Rect strip in Around(Grow(house, GardenWalk), house))
                Slab($"Garden Walk {++part}", grounds, strip, 0.02f, 0.04f, Finish.Paving, maxTile: MM_HotelLighting.MaxLawnTile);
            Slab("Drive", grounds, Rect.MinMaxRect(DriveWest, MM_HotelPlan.Grounds.yMin, DriveEast, house.yMin - GardenWalk), 0.025f, 0.05f, Finish.Cobbles, maxTile: MM_HotelLighting.MaxLawnTile);
            Slab("Turning Circle", grounds, Rect.MinMaxRect(16f, -14f, 40f, -6f), 0.03f, 0.06f, Finish.Cobbles, maxTile: MM_HotelLighting.MaxLawnTile);
            BuildField();
        }

        /// <summary>
        /// The meadow round the outside of the garden wall (<see cref="FieldReach"/>). It has no collider: nobody can
        /// get over the wall, and with nothing to rasterise the NavMesh bake (physics colliders only) never sees it.
        /// </summary>
        void BuildField() {
            Transform field = Group("Field", grounds);
            Rect wall = MM_HotelPlan.Grounds, lit = Grow(wall, FieldLitBand);
            int part = 0;
            foreach (Rect band in Around(lit, wall))
                Slab($"Field Edge {++part}", field, band, FieldTop, FieldThickness, Finish.Field, collider: false, shadows: false, maxTile: MM_HotelLighting.MaxLawnTile);
            part = 0;
            foreach (Rect far in Around(Grow(wall, FieldReach), lit))
                Box($"Field {++part}", field, new Vector3(far.center.x, FieldTop - FieldThickness * 0.5f, far.center.y), new Vector3(far.width, FieldThickness, far.height),
                    Finish.Field, collider: false, shadows: false);
        }

        void BuildRoom(RoomSpec room) {
            Transform group = Group(room.name, structure);
            if (room.area.Overlaps(MM_HotelPlan.Pool)) {
                int part = 0;
                foreach (Rect floor in Around(room.area, MM_HotelPlan.Pool))
                    Slab($"Floor {++part}", group, floor, 0f, MM_HotelPlan.SlabThickness, room.floor);
            } else {
                Slab("Floor", group, room.area, 0f, MM_HotelPlan.SlabThickness, room.floor);
            }
            if (!room.indoor)
                return;
            float ceiling = MM_HotelPlan.StoreyHeight;
            Transform ceilingTiles = Slab("Ceiling", group, room.area, ceiling + 0.02f, 0.04f, Finish.Stucco, collider: false, maxTile: MM_HotelLighting.MaxCeilingTile);
            foreach (Renderer renderer in ceilingTiles.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (room.fill > 0f)
                AddFills(room, group);
        }

        /// <summary>A grid of dim ceiling lights, so a big room has no black middle between its lamps, each under a fixture.</summary>
        void AddFills(RoomSpec room, Transform group) {
            Rect a = room.area;
            int nx = Mathf.Max(1, Mathf.RoundToInt(a.width / MM_HotelLighting.FillSpacing));
            int nz = Mathf.Max(1, Mathf.RoundToInt(a.height / MM_HotelLighting.FillSpacing));
            float y = MM_HotelPlan.StoreyHeight - MM_HotelLighting.FillDrop;
            float reach = room.chandeliers ? MM_Chandelier.Radius : MM_HotelLighting.FixtureRimDiameter * 0.5f;
            float clearance = room.chandeliers ? MM_HotelLighting.ChandelierColumnClearance : MM_HotelLighting.FixtureColumnClearance;
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++) {
                Vector2 spot = ClearOfColumns(new Vector2(a.xMin + a.width * (ix + 0.5f) / nx, a.yMin + a.height * (iz + 0.5f) / nz), reach + clearance);
                Vector3 at = new(spot.x, y, spot.y);
                PointLight($"{room.name} Fill", at, MM_HotelLighting.FillColor, MM_HotelLighting.FillRange, MM_HotelLighting.FillIntensity * room.fill);
                // A chandelier's bowl hangs just over the fill (MM_Chandelier.DefaultDrop), so its light has a source too.
                if (room.chandeliers)
                    MM_Chandelier.Hang(group, new Vector3(at.x, MM_HotelPlan.StoreyHeight, at.z), MM_Chandelier.DefaultDrop, 1f, materials);
                else
                    CeilingFixture(group, at.x, at.z);
            }
        }

        /// <summary>
        /// <paramref name="at"/> (plan x, z), moved straight away from any column (<see cref="MM_HotelPlan.Columns"/>) until
        /// it is <paramref name="need"/> (the fixture's reach plus its clearance) from the column's square footprint, capital
        /// included (its bounds, not its middle). Its fill light moves with it, so the light keeps its source.
        /// </summary>
        static Vector2 ClearOfColumns(Vector2 at, float need) {
            float half = MM_HotelPlan.ColumnHalfReach;
            for (int pass = 0; pass < ColumnPushPasses; pass++) {
                bool moved = false;
                foreach (Vector2 column in MM_HotelPlan.Columns) {
                    Vector2 off = at - column;
                    // How far the point is from the column's square footprint.
                    float gap = new Vector2(Mathf.Max(Mathf.Abs(off.x) - half, 0f), Mathf.Max(Mathf.Abs(off.y) - half, 0f)).magnitude;
                    if (gap >= need)
                        continue;
                    Vector2 away = off.sqrMagnitude > 1e-6f ? off.normalized : Vector2.right;
                    at += away * (need - gap);
                    moved = true;
                }
                if (!moved)
                    break;
            }
            return at;
        }

        /// <summary>A flush ceiling light: a glowing glass disc in a wooden rim, so a fill's light has a source.</summary>
        void CeilingFixture(Transform parent, float x, float z) {
            float ceiling = MM_HotelPlan.StoreyHeight;
            Disc("Fixture Rim", parent, new Vector3(x, ceiling - MM_HotelLighting.FixtureRimDepth * 0.5f, z),
                MM_HotelLighting.FixtureRimDiameter, MM_HotelLighting.FixtureRimDepth, Finish.Wood);
            Disc("Fixture", parent, new Vector3(x, ceiling - MM_HotelLighting.FixtureDepth * 0.5f, z),
                MM_HotelLighting.FixtureDiameter, MM_HotelLighting.FixtureDepth, Finish.Glow);
        }

        /// <summary>
        /// A flat roof over every indoor room (the court stays open to the sky), standing proud of the walls, with a
        /// capped brick parapet round its outer edge and round the court.
        /// </summary>
        void BuildRoof() {
            Rect court = MM_HotelPlan.Rooms.First(room => !room.indoor).area;
            Rect outer = Grow(MM_HotelPlan.House, RoofOverhang);
            Transform roof = Group("Roof", structure);
            notWalkable.Add(roof);
            float top = MM_HotelPlan.StoreyHeight + RoofRise;
            int part = 0;
            foreach (Rect piece in Around(outer, court))
                foreach (Renderer renderer in Slab($"Roof {++part}", roof, piece, top, RoofThickness, Finish.Roof, maxTile: MM_HotelLighting.MaxLawnTile)
                             .GetComponentsInChildren<Renderer>())
                    skipLightCheck.Add(renderer);
            Parapet("Parapet", roof, outer, top);
            // Round the court the parapet stands on the roof, its inner face flush with the roof's edge.
            Parapet("Court Parapet", roof, Grow(court, ParapetThickness), top);
            RoofFeatures(roof, top);
        }

        /// <summary>
        /// The glazing bars over a skylight's pane (<see cref="SkylightLights"/>): bars both ways across the
        /// <paramref name="pane"/>-wide pane centred on <paramref name="at"/>, standing on its top at <paramref name="paneTop"/>.
        /// </summary>
        void SkylightBars(Transform roof, Vector2 at, float pane, float paneTop) {
            float y = paneTop + SkylightBarProud * 0.5f, height = SkylightBarProud + SkylightPane;
            for (int i = 1; i < SkylightLights; i++) {
                float offset = pane * (i / (float)SkylightLights - 0.5f);
                skipLightCheck.Add(Box("Skylight Bar", roof, new Vector3(at.x + offset, y - SkylightPane * 0.5f, at.y), new Vector3(SkylightBarWidth, height, pane),
                    Finish.RoofUnit, collider: false, shadows: false).GetComponent<Renderer>());
                skipLightCheck.Add(Box("Skylight Bar", roof, new Vector3(at.x, y - SkylightPane * 0.5f, at.y + offset), new Vector3(pane, height, SkylightBarWidth),
                    Finish.RoofUnit, collider: false, shadows: false).GetComponent<Renderer>());
            }
        }

        /// <summary>The roof's skylights and plant housings (<see cref="Skylights"/>, <see cref="RoofUnits"/>) standing on <paramref name="top"/>. No colliders: nobody gets up there.</summary>
        void RoofFeatures(Transform roof, float top) {
            foreach (Vector2 at in Skylights) {
                // The curb as four sides round the pane, so its lit glass shows from above.
                Rect outer = new(at.x - SkylightSize * 0.5f, at.y - SkylightSize * 0.5f, SkylightSize, SkylightSize);
                foreach (Rect side in Ring(outer, SkylightCurbWidth))
                    skipLightCheck.Add(Box("Skylight Curb", roof, new Vector3(side.center.x, top + SkylightCurb * 0.5f, side.center.y),
                        new Vector3(side.width, SkylightCurb, side.height), Finish.RoofUnit, collider: false).GetComponent<Renderer>());
                float pane = SkylightSize - 2f * SkylightCurbWidth;
                Box("Skylight", roof, new Vector3(at.x, top + SkylightCurb - SkylightPane * 0.5f, at.y), new Vector3(pane, SkylightPane, pane), Finish.LitGlass, collider: false, shadows: false);
                SkylightBars(roof, at, pane, top + SkylightCurb);
            }
            foreach (var (at, size) in RoofUnits) {
                skipLightCheck.Add(Box("Roof Unit", roof, new Vector3(at.x, top + RoofUnitHeight * 0.5f, at.y), new Vector3(size.x, RoofUnitHeight, size.y), Finish.RoofUnit, collider: false)
                    .GetComponent<Renderer>());
                Vector2 grille = size - Vector2.one * (2f * RoofUnitGrilleInset);
                skipLightCheck.Add(Box("Roof Unit Grille", roof, new Vector3(at.x, top + RoofUnitHeight + RoofUnitGrilleHeight * 0.5f, at.y),
                    new Vector3(grille.x, RoofUnitGrilleHeight, grille.y), Finish.DarkPlanks, collider: false).GetComponent<Renderer>());
            }
        }

        /// <summary>A brick parapet standing on <paramref name="top"/> just inside <paramref name="edge"/>, under a stucco coping.</summary>
        void Parapet(string name, Transform parent, Rect edge, float top) {
            int part = 0;
            foreach (Rect run in Ring(edge, ParapetThickness))
                Slab($"{name} {++part}", parent, run, top + ParapetHeight, ParapetHeight, Finish.Brick);
            part = 0;
            foreach (Rect run in Ring(Grow(edge, CopingOverhang), ParapetThickness + 2f * CopingOverhang))
                Slab($"{name} Coping {++part}", parent, run, top + ParapetHeight + CopingHeight, CopingHeight, Finish.Stucco, collider: false);
        }

        /// <summary>A shallow pool sunk into the court: tiled sides and floor, lit from below, under a glassy surface.</summary>
        void BuildPool() {
            Rect pool = MM_HotelPlan.Pool;
            float depth = MM_HotelPlan.PoolDepth;
            PoolBasin = Group(PoolBasinName, structure);
            notWalkable.Add(PoolBasin);
            Slab("Pool Floor", PoolBasin, pool, -depth, 0.2f, Finish.PoolTile);
            const float side = 0.2f;
            float y = -depth * 0.5f;
            Box("Pool Side S", PoolBasin, new Vector3(pool.center.x, y, pool.yMin + side * 0.5f), new Vector3(pool.width, depth, side), Finish.PoolTile);
            Box("Pool Side N", PoolBasin, new Vector3(pool.center.x, y, pool.yMax - side * 0.5f), new Vector3(pool.width, depth, side), Finish.PoolTile);
            Box("Pool Side W", PoolBasin, new Vector3(pool.xMin + side * 0.5f, y, pool.center.y), new Vector3(side, depth, pool.height), Finish.PoolTile);
            Box("Pool Side E", PoolBasin, new Vector3(pool.xMax - side * 0.5f, y, pool.center.y), new Vector3(side, depth, pool.height), Finish.PoolTile);
            Box("Water", PoolBasin, new Vector3(pool.center.x, -0.08f, pool.center.y), new Vector3(pool.width - side * 2f, 0.02f, pool.height - side * 2f), Finish.Water, collider: false, shadows: false);
            float third = pool.width / 3f;
            for (int i = 0; i < 2; i++)
                PointLight("Pool Glow", new Vector3(pool.xMin + third * (i + 1), -depth + MM_HotelLighting.PoolGlowAboveFloor, pool.center.y),
                    MM_HotelLighting.PoolGlow, MM_HotelLighting.PoolGlowRange, MM_HotelLighting.PoolGlowIntensity);
        }

        // ---------------------------------------------------------------- walls

        /// <summary>A wall being built: its line, its outward side, how thick it is and the group its pieces go in.</summary>
        readonly struct WallFrame {
            public readonly WallSpec spec;
            public readonly Vector2 along;
            /// <summary>Points away from the hotel's middle: the side an outside wall wears its brick on.</summary>
            public readonly Vector2 normal;
            public readonly float thickness;
            public readonly bool skin;
            public readonly Transform group;

            public WallFrame(WallSpec spec, float thickness, bool skin, Transform group) {
                this.spec = spec; this.thickness = thickness; this.skin = skin; this.group = group;
                along = (spec.b - spec.a).normalized;
                Vector2 n = new(-along.y, along.x);
                normal = Vector2.Dot(n, MM_HotelPlan.House.center - (spec.a + spec.b) * 0.5f) > 0f ? -n : n;
            }

            public Vector2 At(float u) => spec.a + along * u;

            /// <summary>How far the face on <paramref name="side"/> (one of <see cref="Sides"/>) is from the centre line, brick skin included.</summary>
            public float Face(int side) => thickness * 0.5f + (skin && side > 0 ? BrickSkin : 0f);
        }

        void BuildWall(WallSpec wall) {
            (float thickness, float height, Finish finish) = wall.kind switch {
                WallKind.Exterior => (MM_HotelPlan.ExteriorThickness, MM_HotelPlan.StoreyHeight + 0.6f, Finish.Stucco),
                WallKind.Garden => (0.5f, MM_HotelPlan.GardenWallHeight, Finish.Brick),
                WallKind.PoolRim => (0.3f, MM_HotelPlan.PoolRimHeight, Finish.PoolTile),
                _ => (MM_HotelPlan.InteriorThickness, MM_HotelPlan.StoreyHeight, Finish.Stucco),
            };
            Transform group = Group($"{wall.kind} Wall", structure);
            notWalkable.Add(group);
            // Outside walls wear brick on the face away from the hotel's middle.
            WallFrame w = new(wall, thickness, wall.kind == WallKind.Exterior, group);
            bool joinery = wall.kind is WallKind.Exterior or WallKind.Interior;
            float length = wall.Length;

            // Cut the wall at every gap edge, then fill each strip round the gap that spans it.
            List<float> cuts = new() { 0f, length };
            foreach (Gap gap in wall.gaps) {
                cuts.Add(Mathf.Clamp(gap.at - gap.width * 0.5f, 0f, length));
                cuts.Add(Mathf.Clamp(gap.at + gap.width * 0.5f, 0f, length));
            }
            cuts = cuts.Distinct().OrderBy(cut => cut).ToList();
            for (int i = 0; i < cuts.Count - 1; i++) {
                float u0 = cuts[i], u1 = cuts[i + 1];
                if (u1 - u0 < 0.001f)
                    continue;
                Gap? hole = null;
                foreach (Gap gap in wall.gaps)
                    if (gap.at - gap.width * 0.5f <= u0 + 0.001f && gap.at + gap.width * 0.5f >= u1 - 0.001f)
                        hole = gap;
                if (hole == null) {
                    Strip(w, u0, u1, 0f, height, finish, joinery);
                    continue;
                }
                Gap g = hole.Value;
                if (g.bottom > 0f)
                    Strip(w, u0, u1, 0f, g.bottom, finish, joinery);
                float top = g.bottom + g.height;
                if (top < height)
                    Strip(w, u0, u1, top, height, finish, joinery);
                if (g.glazed)
                    Glaze(w, u0, u1, g);
            }
            if (joinery)
                foreach (Gap gap in wall.gaps)
                    Case(w, gap);
            if (wall.kind == WallKind.Garden)
                GardenWallTop(w, height);
        }

        /// <summary>
        /// The pane in a window from <paramref name="u0"/> to <paramref name="u1"/> along the wall. An outside window
        /// looks at the garden wall's brick a few metres off, so it is two leaves under a wooden cross: warm lit glass
        /// on the garden side (from outside, a lamp-lit room behind a blind) and dark night glass on the room side
        /// (from inside, the night beyond, with a faint reflection of the lamps, not a pane glowing like daylight).
        /// A window between rooms is frosted, so a body moving past still shows as a shape but the room behind does
        /// not read through.
        /// </summary>
        void Glaze(WallFrame w, float u0, float u1, Gap g) {
            Vector2 mid = w.At((u0 + u1) * 0.5f);
            float middle = g.bottom + g.height * 0.5f;
            if (w.spec.kind != WallKind.Exterior) {
                Box("Window", glazing, new Vector3(mid.x, middle, mid.y), Oriented(w.along, u1 - u0, g.height, PaneThickness), Finish.FrostedGlass, shadows: false);
                return;
            }
            // This window's own look (DarkWindowShare): dark, or lit at its own strength behind half-drawn curtains.
            bool dark = MM_HotelPlan.Jitter(mid.x, mid.y, WindowDarkSalt) < DarkWindowShare;
            float glow = Mathf.Lerp(WindowGlowMin, WindowGlowMax, MM_HotelPlan.Jitter(mid.x, mid.y, WindowGlowSalt));
            float curtain = dark ? 0f : (u1 - u0) * Mathf.Lerp(CurtainShareMin, CurtainShareMax, MM_HotelPlan.Jitter(mid.x, mid.y, CurtainSalt));
            float c0 = u0 + curtain, c1 = u1 - curtain;
            Vector2 paneMid = w.At((c0 + c1) * 0.5f);
            // The two leaves share the pane's depth, meeting at the wall's centre line, between the curtains.
            float leaf = PaneThickness * 0.5f;
            foreach ((int side, Finish finish) in new[] { (1, dark ? Finish.NightGlass : Finish.LitGlass), (-1, Finish.NightGlass) }) {
                Vector2 at = paneMid + w.normal * (side * leaf * 0.5f);
                GameObject pane = Box(side > 0 ? "Window" : "Window Inside", glazing, new Vector3(at.x, middle, at.y), Oriented(w.along, c1 - c0, g.height, leaf), finish, shadows: false);
                if (finish == Finish.LitGlass)
                    pane.GetComponent<MeshRenderer>().sharedMaterial = materials.LitGlass(glow);
            }
            // The curtains fill the pane's depth either side (solid, like the glass: a window blocks bodies and knives).
            if (curtain > 0f) {
                Run("Curtain", w, u0, c0, g.bottom, g.bottom + g.height, 0f, PaneThickness, Finish.Curtain, collider: true);
                Run("Curtain", w, c1, u1, g.bottom, g.bottom + g.height, 0f, PaneThickness, Finish.Curtain, collider: true);
            }
            // The cross: an upright the full height, and a transom either side of it (so no two bars overlap and flicker).
            float centre = (u0 + u1) * 0.5f, half = MullionWidth * 0.5f;
            Run("Mullion", w, centre - half, centre + half, g.bottom, g.bottom + g.height, 0f, MullionDepth, Finish.Wood);
            Run("Transom", w, u0, centre - half, middle - half, middle + half, 0f, MullionDepth, Finish.Wood);
            Run("Transom", w, centre + half, u1, middle - half, middle + half, 0f, MullionDepth, Finish.Wood);
        }

        /// <summary>
        /// One run of wall between <paramref name="u0"/> and <paramref name="u1"/> along it, from
        /// <paramref name="y0"/> to <paramref name="y1"/>, in pieces no longer than the light tile; an outside wall
        /// gets a thin brick skin on its outer face, and <paramref name="trims"/> adds skirting and dado rails.
        /// </summary>
        void Strip(WallFrame w, float u0, float u1, float y0, float y1, Finish finish, bool trims) {
            Run("Wall", w, u0, u1, y0, y1, 0f, w.thickness, finish, collider: true, shadows: true);
            foreach (int side in Sides)
            foreach (RoomSpec room in MM_HotelPlan.Rooms)
                if (!room.indoor && FaceSpan(w, side, room.area, u0, u1, out float s0, out float s1))
                    Run("Court Plaster", w, s0, s1, y0, y1, side * (w.Face(side) + CourtSkin * 0.5f), CourtSkin, Finish.CourtPlaster, shadows: true);
            if (w.skin)
                Run("Brick", w, u0, u1, y0, y1, w.Face(1) - BrickSkin * 0.5f, BrickSkin, Finish.Brick, shadows: true);
            if (trims)
                FaceTrims(w, u0, u1, y0, y1);
        }

        /// <summary>
        /// A box along the wall from <paramref name="u0"/> to <paramref name="u1"/> and from <paramref name="y0"/> to
        /// <paramref name="y1"/>, its middle <paramref name="offset"/> out from the centre line (towards the outward
        /// side) and <paramref name="depth"/> through, cut into pieces no longer than the light tile. Trim by default:
        /// no collider and no shadow.
        /// </summary>
        void Run(string name, WallFrame w, float u0, float u1, float y0, float y1, float offset, float depth, Finish finish,
            bool collider = false, bool shadows = false) {
            int pieces = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / MM_HotelLighting.MaxTile - 0.01f));
            float step = (u1 - u0) / pieces;
            for (int p = 0; p < pieces; p++) {
                float a = u0 + step * p, b = a + step;
                Vector2 mid = w.At((a + b) * 0.5f) + w.normal * offset;
                Box(name, w.group, new Vector3(mid.x, (y0 + y1) * 0.5f, mid.y), Oriented(w.along, b - a, y1 - y0, depth), finish, collider, shadows);
            }
        }

        /// <summary>
        /// A wooden casing round a door, arch or window: two jambs and a head through the wall's whole depth, proud
        /// of both faces, and a sill under a window. The jambs stand beside the opening, so it stays as wide as the plan says.
        /// </summary>
        void Case(WallFrame w, Gap g) {
            float u0 = g.at - g.width * 0.5f, u1 = g.at + g.width * 0.5f, top = g.bottom + g.height;
            // Centred between the two faces (the brick skin makes an outside wall deeper on its outward side).
            float offset = (w.Face(1) - w.Face(-1)) * 0.5f;
            float depth = w.Face(1) + w.Face(-1) + 2f * CasingProud;
            float outer0 = Mathf.Max(0f, u0 - CasingWidth), outer1 = Mathf.Min(w.spec.Length, u1 + CasingWidth);
            float ear0 = Mathf.Max(0f, outer0 - CasingEar), ear1 = Mathf.Min(w.spec.Length, outer1 + CasingEar);
            Run("Jamb", w, outer0, u0 + CasingLining, g.bottom, top, offset, depth, Finish.Wood);
            Run("Jamb", w, u1 - CasingLining, outer1, g.bottom, top, offset, depth, Finish.Wood);
            Run("Head", w, ear0, ear1, top - CasingLining, top + CasingHead, offset, depth, Finish.Wood);
            if (g.glazed)
                Run("Sill", w, ear0, ear1, g.bottom - SillThickness, g.bottom + CasingLining, offset, depth + 2f * SillProud, Finish.Wood);
        }

        /// <summary>
        /// Skirting along the foot of each face that looks into an indoor room, and a dado rail where that room has
        /// one, for the run of wall from <paramref name="y0"/> to <paramref name="y1"/> (a run under a window has
        /// skirting but stops below the rail).
        /// </summary>
        void FaceTrims(WallFrame w, float u0, float u1, float y0, float y1) {
            float railLow = DadoHeight - DadoRailHeight * 0.5f, railHigh = DadoHeight + DadoRailHeight * 0.5f;
            bool foot = y0 <= 0f, waist = y0 <= railLow && y1 >= railHigh;
            if (!foot && !waist)
                return;
            foreach (int side in Sides)
            foreach (RoomSpec room in MM_HotelPlan.Rooms) {
                if (!room.indoor || !FaceSpan(w, side, room.area, u0, u1, out float s0, out float s1))
                    continue;
                if (foot)
                    Run("Skirting", w, s0, s1, 0f, SkirtingHeight, side * (w.Face(side) + SkirtingProud * 0.5f), SkirtingProud, Finish.Wood);
                if (waist && room.dado)
                    Run("Dado Rail", w, s0, s1, railLow, railHigh, side * (w.Face(side) + DadoProud * 0.5f), DadoProud, Finish.Wood);
            }
        }

        /// <summary>
        /// The part of the wall from <paramref name="u0"/> to <paramref name="u1"/> whose face on
        /// <paramref name="side"/> looks into <paramref name="room"/>, if any. Walls run along x or z.
        /// </summary>
        static bool FaceSpan(WallFrame w, int side, Rect room, float u0, float u1, out float s0, out float s1) {
            Vector2 probe = w.At((u0 + u1) * 0.5f) + w.normal * (side * (w.Face(side) + FaceProbe));
            bool alongX = Mathf.Abs(w.along.x) > 0.5f;
            (float across, float acrossMin, float acrossMax) = alongX ? (probe.y, room.yMin, room.yMax) : (probe.x, room.xMin, room.xMax);
            (float min, float max, float start, float dir) = alongX
                ? (room.xMin, room.xMax, w.spec.a.x, w.along.x)
                : (room.yMin, room.yMax, w.spec.a.y, w.along.y);
            float ua = (min - start) / dir, ub = (max - start) / dir;
            s0 = Mathf.Max(u0, Mathf.Min(ua, ub));
            s1 = Mathf.Min(u1, Mathf.Max(ua, ub));
            return across > acrossMin && across < acrossMax && s1 - s0 > MinTrim;
        }

        /// <summary>A stucco coping along a garden wall's top, and brick piers evenly along it, about <see cref="PierSpacing"/> apart.</summary>
        void GardenWallTop(WallFrame w, float height) {
            Run("Coping", w, 0f, w.spec.Length, height, height + CopingHeight, 0f, w.thickness + 2f * CopingOverhang, Finish.Stucco, shadows: true);
            foreach ((float from, float to) in PierSpans(w)) {
                int bays = Mathf.Max(1, Mathf.RoundToInt((to - from) / PierSpacing));
                for (int i = 0; i <= bays; i++)
                    Pier(w.group, w.At(Mathf.Lerp(from, to, (float)i / bays)));
            }
        }

        /// <summary>
        /// The stretches of a garden wall that piers are spread along, end to end: the whole wall, or, on the wall the
        /// drive runs up to, from each corner to the pair of piers that frames the drive.
        /// </summary>
        static IEnumerable<(float from, float to)> PierSpans(WallFrame w) {
            float length = w.spec.Length;
            float gateLine = MM_HotelPlan.Grounds.yMin;
            bool gateWall = Mathf.Abs(w.spec.a.y - gateLine) < MinTrim && Mathf.Abs(w.spec.b.y - gateLine) < MinTrim;
            if (!gateWall) {
                yield return (0f, length);
                yield break;
            }
            float west = (DriveWest - PierWidth * 0.5f - w.spec.a.x) / w.along.x;
            float east = (DriveEast + PierWidth * 0.5f - w.spec.a.x) / w.along.x;
            yield return (0f, Mathf.Min(west, east));
            yield return (Mathf.Max(west, east), length);
        }

        /// <summary>A brick pier with a stucco cap, once per spot (two garden walls share each corner).</summary>
        void Pier(Transform group, Vector2 at) {
            if (!piers.Add(Vector2Int.RoundToInt(at * 100f)))
                return;
            Box("Pier", group, new Vector3(at.x, PierHeight * 0.5f, at.y), new Vector3(PierWidth, PierHeight, PierWidth), Finish.Brick);
            Box("Pier Cap", group, new Vector3(at.x, PierHeight + PierCapHeight * 0.5f, at.y), new Vector3(PierCapWidth, PierCapHeight, PierCapWidth), Finish.Stucco, collider: false);
        }

        /// <summary>A box size for a wall piece running along x or z.</summary>
        static Vector3 Oriented(Vector2 along, float length, float height, float thickness) =>
            Mathf.Abs(along.x) > 0.5f ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length);

        // ---------------------------------------------------------------- props and lights

        void PlaceProp(PropSpec spec) {
            GameObject source = MM_HotelProps.Load(spec.model);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, furniture);
            // A standing lamp never stands in a doorway: pushed along the wall clear of it (and logged, so the plan can follow).
            Vector3 at = spec.at;
            if (spec.lit && spec.at.y <= 0f) {
                at = MM_HotelPlan.ClearOfOpenings(spec.at);
                if (at != spec.at)
                    Debug.LogWarning($"[MM] Hotel: '{spec.model}' at ({spec.at.x}, {spec.at.z}) stood in a doorway; moved to ({at.x:0.##}, {at.z:0.##}).");
            }
            model.transform.localPosition = at;
            model.transform.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);
            model.transform.localScale = Vector3.one * (MM_HotelProps.PackScale(spec.model) * spec.scale);
            if (spec.height > 0f) {
                // Sized to stand spec.height tall: packs drawn at no fixed scale (the dungeon's bottles).
                model.transform.localScale = Vector3.one;
                float native = LocalBounds(model.transform, model.transform).size.y;
                model.transform.localScale = Vector3.one * (spec.height / Mathf.Max(native, 0.001f));
            } else if (MM_HotelProps.NeedsHeight(spec.model)) {
                throw new System.ArgumentException($"[MM] '{spec.model}' has no fixed scale: give it a height in the plan.");
            }
            foreach (Collider existing in model.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(existing);
            // A piece left in the pack's colours that reads cold in the warm rooms (blue cushions, a mint fridge) is warmed.
            Upholstery coverFor = spec.cover == Upholstery.Pack && MM_HotelUpholstery.NeedsWarming(spec.model) ? Upholstery.Warmed : spec.cover;
            if (coverFor != Upholstery.Pack)
                foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>()) {
                    if (!covers.TryGetValue((coverFor, renderer.sharedMaterial), out Material cover))
                        covers[(coverFor, renderer.sharedMaterial)] = cover = MM_HotelUpholstery.For(coverFor, MM_HotelAssets.MaterialFolder, renderer.sharedMaterial);
                    renderer.sharedMaterial = cover;
                }
            // A lamp's shade glows, so it reads as the light's source rather than a grey cone beside the pool it throws.
            if (MM_HotelProps.IsShadedLamp(spec.model))
                foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = materials.LampShade(renderer.sharedMaterial);
            if (MM_HotelFoliage.IsPine(spec.model))
                foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>()) {
                    pineMaterial ??= MM_HotelFoliage.PineMaterial(MM_HotelAssets.MaterialFolder, renderer.sharedMaterial);
                    renderer.sharedMaterial = pineMaterial;
                }
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            Bounds local = LocalBounds(model.transform, model.transform);
            if (spec.backed) {
                // The model faces +z: move it out along its facing until its back (scaled) is just off the wall.
                float back = local.min.z * model.transform.localScale.z;
                model.transform.localPosition += model.transform.localRotation * Vector3.forward * (BackedWallGap - back);
            }
            if (spec.solid) {
                BoxCollider box = model.AddComponent<BoxCollider>();
                box.center = local.center;
                box.size = local.size;
            }
            if (spec.lit)
                AddPropLight(spec, model.transform, local);
            if (MM_HotelProps.IsCar(spec.model))
                AddCarLamps(spec.model, model.transform, local);
        }

        /// <summary>
        /// A pair of headlamps on a car's front and tail lamps on its back (<see cref="CarLampSize"/>), set into its
        /// bounds' ends at <see cref="CarLampHeight"/> of its height, so a parked car reads as a car, not a box. The City
        /// pack's cars face +z (their length runs along z): a model that does not is left without lamps, and logged.
        /// </summary>
        void AddCarLamps(string modelName, Transform model, Bounds local) {
            if (local.size.z < local.size.x) {
                Debug.LogWarning($"[MM] Hotel: '{modelName}' does not run along +z; it gets no lamps.", model);
                return;
            }
            // The bounds are in the model's own units; the lamps are sized in plan metres in the furniture group.
            float unitsPerMetre = 1f / model.localScale.x;
            float across = local.extents.x - CarLampInset * unitsPerMetre;
            float height = local.min.y + local.size.y * CarLampHeight;
            float sink = CarLampSize.z * CarLampSink * unitsPerMetre;
            foreach (float side in new[] { -1f, 1f }) {
                CarLamp("Headlamp", model, new Vector3(local.center.x + side * across, height, local.max.z - sink), Finish.CarHeadlamp);
                CarLamp("Tail Lamp", model, new Vector3(local.center.x + side * across, height, local.min.z + sink), Finish.CarTaillamp);
            }
        }

        /// <summary>One car lamp at <paramref name="inModel"/> (the car's own units), turned with the car, in the furniture group.</summary>
        void CarLamp(string name, Transform model, Vector3 inModel, Finish finish) {
            Vector3 at = furniture.InverseTransformPoint(model.TransformPoint(inModel));
            GameObject lamp = Box(name, furniture, at, CarLampSize, finish, collider: false, shadows: false);
            lamp.transform.localRotation = model.localRotation;
        }

        /// <summary>A wooden frame flat on the wall with the painting's canvas just in front of it (plan metres; the root scales it).</summary>
        void HangPainting(PaintingSpec spec) =>
            MM_HotelPaintings.Hang(materials, spec.scene, spec.canvas, spec.mirrored, furniture, spec.at, spec.yaw, 1f);

        void AddPropLight(PropSpec spec, Transform model, Bounds local) {
            PropLight preset = MM_HotelLighting.PropLightFor(spec.model);
            Vector3 inModel = new(local.center.x, local.min.y + local.size.y * preset.height, local.center.z);
            Vector3 at = lighting.InverseTransformPoint(model.TransformPoint(inModel));
            string name = spec.model[(spec.model.IndexOf('/') + 1)..];
            PointLight(name + " Light", at, preset.color, preset.range, preset.intensity);
        }

        Light PointLight(string name, Vector3 at, Color color, float range, float intensity) =>
            MM_HotelLighting.NewPointLight(name, lighting, at, color, range, intensity);

        /// <summary>The bounds of every renderer under <paramref name="model"/>, in <paramref name="space"/>'s local frame.</summary>
        internal static Bounds LocalBounds(Transform model, Transform space) {
            Bounds bounds = default;
            bool any = false;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>()) {
                if (filter.sharedMesh == null)
                    continue;
                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) {
                    Vector3 corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 point = toSpace.MultiplyPoint3x4(corner);
                    if (!any) {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    } else {
                        bounds.Encapsulate(point);
                    }
                }
            }
            return any ? bounds : new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        /// <summary>
        /// The most point lights whose range reaches one lit renderer, and which renderer that is. URP drops
        /// lights past its per-object limit, which shows as lamp pools popping in and out.
        /// </summary>
        public (int count, string where) CheckLightReach() {
            Light[] lights = lighting.GetComponentsInChildren<Light>();
            int most = 0;
            string where = "";
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>()) {
                if (skipLightCheck.Contains(renderer))
                    continue;
                Bounds b = renderer.bounds;
                int n = lights.Count(light => b.SqrDistance(light.transform.position) <= light.range * light.range);
                if (n > most) {
                    most = n;
                    where = renderer.transform.parent != null ? $"{renderer.transform.parent.name}/{renderer.name}" : renderer.name;
                }
            }
            return (most, where);
        }

        public int LightCount => lighting.GetComponentsInChildren<Light>().Length;
    }
}
