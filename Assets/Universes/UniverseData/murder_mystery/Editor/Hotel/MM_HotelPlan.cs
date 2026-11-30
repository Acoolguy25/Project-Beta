using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// The finishes a slab, wall or block can be built from (see <see cref="MM_HotelMaterials"/>). Glow is the
    /// warm glass of a ceiling fixture: it emits, so a fill light has a visible source. LitGlass is the outside
    /// windows' pane seen from the garden, glowing like a lamp-lit room behind it, and NightGlass the same pane seen
    /// from inside (the dark night beyond it); FrostedGlass is the windows between rooms. Field is the dark meadow
    /// beyond the garden wall. DarkPlaster, MansionFloor and MansionPlaster are the mansion's ceilings, floors and walls
    /// (<see cref="MM_MansionLighting"/>). RugBorder and RugField are a rug's edge and middle (<see cref="MM_HotelPlan"/>'s rugs).
    /// CourtPlaster is the warm skin on the walls round the open pool court; RoofUnit the roof's plant housings and skylight curbs.
    /// SafeSteel, Brass and Leather dress the manager's office: the safe's painted steel and its brass dial, and the ledger's cover.
    /// CarHeadlamp and CarTaillamp are the parked cars' lamp glass, glowing faintly so the cars read as cars at night.
    /// Runner is the field of the mansion corridors' runner rugs (<see cref="MM_MansionLighting"/>). RugFringe is the cream
    /// fringe at a rug's ends; Curtain the velvet half-drawn behind each outside window. RugWine is the lobby's round rug's
    /// field; BloomRed and BloomCream the flowers in its urn.
    /// </summary>
    public enum Finish {
        Lawn, Paving, Cobbles, Marble, Parquet, Planks, DarkPlanks, KitchenTiles, Carpet, Stucco, Brick, Wood, Roof, Glass, Water, PoolTile, Glow,
        FrostedGlass, LitGlass, NightGlass, Field, DarkPlaster, MansionFloor, MansionPlaster, RugBorder, RugField, CourtPlaster, RoofUnit,
        SafeSteel, Brass, Leather, CarHeadlamp, CarTaillamp, Runner, RugFringe, Curtain, RugWine, BloomRed, BloomCream,
    }

    /// <summary>What a piece of upholstered furniture is covered in (<see cref="MM_HotelUpholstery"/>).</summary>
    public enum Upholstery {
        /// <summary>KayKit's own: mustard with royal-blue cushions.</summary>
        Pack,
        /// <summary>Oxblood leather with brass-gold cushions, so one room's seating is not another's.</summary>
        Oxblood,
        /// <summary>
        /// The pack's own colours with its cold blues, teals and mints turned to a warm cream (<see cref="MM_HotelUpholstery.Warmed"/>):
        /// what the builder gives any piece <see cref="MM_HotelUpholstery.NeedsWarming"/> names that keeps the pack's colours.
        /// </summary>
        Warmed,
    }

    /// <summary>A hole in a wall, measured along the wall from its start point (plan metres).</summary>
    public readonly struct Gap {
        public readonly float at, width, bottom, height;
        public readonly bool glazed;

        Gap(float at, float width, float bottom, float height, bool glazed) {
            this.at = at; this.width = width; this.bottom = bottom; this.height = height; this.glazed = glazed;
        }

        /// <summary>A doorway (no leaf: doors would only block the chase).</summary>
        public static Gap Door(float at, float width = MM_HotelPlan.DoorWidth) => new(at, width, 0f, MM_HotelPlan.DoorHeight, false);
        /// <summary>A wide opening between two big rooms.</summary>
        public static Gap Arch(float at, float width = 3.2f) => new(at, width, 0f, MM_HotelPlan.DoorHeight + 0.4f, false);
        /// <summary>
        /// A glazed window: it blocks bodies and knives. Outside, its pane is lit glass under a wooden cross; between
        /// rooms it is frosted, still a way to be seen (a body behind it shows as a moving shape).
        /// </summary>
        public static Gap Window(float at, float width = 1.8f, float bottom = 0.9f, float height = 1.6f) => new(at, width, bottom, height, true);
    }

    public enum WallKind {
        /// <summary>Brick outside, stucco inside.</summary>
        Exterior,
        /// <summary>Stucco both sides.</summary>
        Interior,
        /// <summary>The garden wall round the grounds: brick, too high to jump.</summary>
        Garden,
        /// <summary>Knee-high rim round the pool.</summary>
        PoolRim,
    }

    public readonly struct WallSpec {
        public readonly WallKind kind;
        public readonly Vector2 a, b;
        public readonly Gap[] gaps;

        public WallSpec(WallKind kind, Vector2 a, Vector2 b, params Gap[] gaps) {
            this.kind = kind; this.a = a; this.b = b; this.gaps = gaps;
        }

        public float Length => Vector2.Distance(a, b);
    }

    /// <summary>
    /// A floor area. Indoor rooms get a ceiling. <see cref="fill"/> hangs a grid of dim ceiling lights
    /// (one per <see cref="MM_HotelLighting.FillSpacing"/>) as a multiple of the fill strength, for rooms whose
    /// lamps alone would leave dark middles; 0 leaves the room to its lamps. Every indoor room gets a skirting
    /// board round its walls; <see cref="dado"/> adds a dado rail at waist height too. With <see cref="chandeliers"/>, each
    /// fill hangs in a chandelier (<see cref="MM_Chandelier"/>) instead of a flush fixture.
    /// </summary>
    public readonly struct RoomSpec {
        public readonly string name;
        public readonly Rect area;
        public readonly Finish floor;
        public readonly bool indoor;
        public readonly float fill;
        public readonly bool dado;
        public readonly bool chandeliers;

        public RoomSpec(string name, float x0, float z0, float x1, float z1, Finish floor, bool indoor = true, float fill = 0f, bool dado = false, bool chandeliers = false) {
            this.name = name; this.floor = floor; this.indoor = indoor; this.fill = fill; this.dado = dado; this.chandeliers = chandeliers;
            area = Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1));
        }
    }

    /// <summary>A framed painting (<see cref="MM_HotelPaintings"/>) hung flat against a wall.</summary>
    public readonly struct PaintingSpec {
        public readonly MM_HotelPaintings.Scene scene;
        /// <summary>The middle of the canvas, on the wall's face.</summary>
        public readonly Vector3 at;
        /// <summary>0 faces +z (north); 180 faces -z.</summary>
        public readonly float yaw;
        /// <summary>The canvas's width and height in plan metres (the frame goes round it).</summary>
        public readonly Vector2 canvas;
        /// <summary>Painted left to right reversed, so a scene used again elsewhere does not read as a copy.</summary>
        public readonly bool mirrored;

        public PaintingSpec(MM_HotelPaintings.Scene scene, Vector3 at, float yaw, Vector2 canvas, bool mirrored = false) {
            this.scene = scene; this.at = at; this.yaw = yaw; this.canvas = canvas; this.mirrored = mirrored;
        }
    }

    /// <summary>One model ("pack/name", see <see cref="MM_HotelProps"/>) at a point on the floor.</summary>
    public readonly struct PropSpec {
        public readonly string model;
        public readonly Vector3 at;
        public readonly float yaw, scale;
        /// <summary>Gets a box collider (and so carves the NavMesh). Rugs, pictures and table-top clutter do not.</summary>
        public readonly bool solid;
        /// <summary>Gives off light (<see cref="MM_HotelLighting.PropLightFor"/>).</summary>
        public readonly bool lit;
        /// <summary>Above 0, the model is sized to stand this tall (plan metres) instead of by its pack's scale (<see cref="MM_HotelProps.NeedsHeight"/>).</summary>
        public readonly float height;
        /// <summary>
        /// Stands with its back to a wall: <see cref="at"/> is on the wall's face, and the builder moves the model
        /// out along its facing until its rearmost point is just off it (models differ in where their origin is).
        /// </summary>
        public readonly bool backed;
        /// <summary>What an upholstered piece is covered in (<see cref="Upholstery.Pack"/> keeps the model's own).</summary>
        public readonly Upholstery cover;

        public PropSpec(string model, Vector3 at, float yaw = 0f, float scale = 1f, bool solid = true, bool lit = false, float height = 0f, bool backed = false,
            Upholstery cover = Upholstery.Pack) {
            this.model = model; this.at = at; this.yaw = yaw; this.scale = scale; this.solid = solid; this.lit = lit; this.height = height; this.backed = backed;
            this.cover = cover;
        }
    }

    /// <summary>Built-in joinery and set pieces made of boxes (the reception desk, the bar, the stage, the office's safe and ledger).</summary>
    public readonly struct BlockSpec {
        public readonly string name;
        public readonly Vector3 center, size;
        public readonly Finish finish;
        /// <summary>Gets a collider. Trim (shelves, mouldings) does not, so it never snags a player or changes the NavMesh.</summary>
        public readonly bool solid;
        /// <summary>Turned this many degrees about the vertical (a book left off square on a desk).</summary>
        public readonly float yaw;
        /// <summary>
        /// A round boss facing along z (a safe's dial) instead of a box: <see cref="size"/>.x is its diameter and .z its
        /// depth. Trim only: no collider.
        /// </summary>
        public readonly bool round;
        /// <summary>
        /// With <see cref="round"/>: a drum standing up along y instead (a round rug, a desk bell, a hinge's barrel):
        /// <see cref="size"/>.x is its diameter and .y its height.
        /// </summary>
        public readonly bool standing;

        public BlockSpec(string name, Vector3 center, Vector3 size, Finish finish, bool solid = true, float yaw = 0f, bool round = false, bool standing = false) {
            this.name = name; this.center = center; this.size = size; this.finish = finish; this.solid = solid && !round; this.yaw = yaw; this.round = round;
            this.standing = standing;
        }

        /// <summary>A drum standing up along y (see <see cref="standing"/>): trim, with no collider and no shadow.</summary>
        public static BlockSpec Drum(string name, Vector3 center, float diameter, float height, Finish finish) =>
            new(name, center, new Vector3(diameter, height, diameter), finish, round: true, standing: true);
    }

    /// <summary>
    /// "Hotel Aurora", murder mystery's second map, as data. Plan metres (a person is about 1.8 m tall;
    /// <see cref="MM_HotelBuilder"/> scales the plan to the game's 5.6 m robots), x runs west to east and z
    /// south to north; the front door faces south.
    /// <para>
    /// One storey round an open pool court, so every room has two ways out and the chase can loop:
    /// lounge, lobby and restaurant along the front; the ballroom west of the court and the kitchen east of
    /// it; a long guest corridor behind with five guest rooms (two pairs joined by inner doors), the
    /// manager's office and the linen room. Side doors from the ballroom, the kitchen and the corridor's end
    /// lead out into the walled gardens, which run all the way round.
    /// </para>
    /// Change the layout here and run Ryan > Murder Mystery > Build Hotel.
    /// </summary>
    public static partial class MM_HotelPlan {
        public const string MapName = "Hotel Aurora";

        // ---- dimensions (plan metres)
        public const float StoreyHeight = 3.8f;
        public const float SlabThickness = 0.2f;
        public const float DoorWidth = 1.8f;
        public const float DoorHeight = 2.6f;
        public const float ExteriorThickness = 0.3f;
        public const float InteriorThickness = 0.18f;
        public const float GardenWallHeight = 3.2f;
        public const float PoolRimHeight = 0.45f;
        /// <summary>How deep the pool's floor lies below the court (a wading pool: a player who jumps in can walk out).</summary>
        public const float PoolDepth = 0.35f;
        // Constants as well as rects: Props (in the other part of this class) may be set up before the rects are.
        const float HouseWidth = 56f, HouseDepth = 42f;
        const float GroundsWest = -14f, GroundsSouth = -18f, GroundsEast = 70f, GroundsNorth = 54f;
        /// <summary>The hotel's outer walls (centre lines).</summary>
        public static readonly Rect House = Rect.MinMaxRect(0f, 0f, HouseWidth, HouseDepth);
        /// <summary>The walled grounds.</summary>
        public static readonly Rect Grounds = Rect.MinMaxRect(GroundsWest, GroundsSouth, GroundsEast, GroundsNorth);
        /// <summary>The reception desk's and the lounge bar's heights, and the marble slab laid on both.</summary>
        const float DeskHeight = 1.1f, BarHeight = 1.2f, StoneTop = 0.06f;
        /// <summary>The pool, sunk into the court: walkable round its rim only.</summary>
        public static readonly Rect Pool = Rect.MinMaxRect(22f, 17.5f, 34f, 24.5f);

        static Vector2 V(float x, float z) => new(x, z);
        static Vector3 P(float x, float z) => new(x, 0f, z);
        static Vector3 P(float x, float y, float z) => new(x, y, z);

        public static readonly RoomSpec[] Rooms = {
            new("Lounge", 0f, 0f, 16f, 12f, Finish.DarkPlanks, fill: 0.6f),
            new("Lobby", 16f, 0f, 40f, 12f, Finish.Marble, fill: 0.9f),
            // Carpeted, like the guest rooms: the parquet read black under its tables.
            new("Restaurant", 40f, 0f, 56f, 12f, Finish.Carpet, fill: 0.7f),
            // Wine carpet round a parquet dance floor (DanceFloorBlocks), under chandeliers.
            new("Ballroom", 0f, 12f, 16f, 30f, Finish.Carpet, fill: 0.8f, chandeliers: true),
            new("Pool Court", 16f, 12f, 40f, 30f, Finish.Paving, indoor: false),
            new("Kitchen", 40f, 12f, 56f, 26f, Finish.KitchenTiles, fill: 1f),
            new("Manager's Office", 40f, 26f, 48f, 30f, Finish.Carpet, fill: 0.5f),
            new("Linen Room", 48f, 26f, 56f, 30f, Finish.Planks, fill: 0.5f),
            new("Guest Corridor", 0f, 30f, 56f, 34f, Finish.Carpet, fill: 0.85f, dado: true),
            new("Room 101", 0f, 34f, 11.2f, 42f, Finish.Carpet, fill: 0.75f),
            new("Room 102", 11.2f, 34f, 22.4f, 42f, Finish.Carpet, fill: 0.75f),
            new("Room 103", 22.4f, 34f, 33.6f, 42f, Finish.Carpet, fill: 0.75f),
            new("Room 104", 33.6f, 34f, 44.8f, 42f, Finish.Carpet, fill: 0.75f),
            new("Room 105", 44.8f, 34f, 56f, 42f, Finish.Carpet, fill: 0.75f),
        };

        public static readonly WallSpec[] Walls = {
            // ---- outside: front (south), back (north), west and east
            new(WallKind.Exterior, V(0f, 0f), V(56f, 0f),
                Gap.Window(4f), Gap.Window(11f), Gap.Window(21f), Gap.Arch(28f, 4.2f), Gap.Window(35f), Gap.Window(45f), Gap.Window(52f)),
            new(WallKind.Exterior, V(0f, 42f), V(56f, 42f),
                Gap.Window(5.6f), Gap.Window(16.8f), Gap.Window(28f), Gap.Window(39.2f), Gap.Window(50.4f)),
            new(WallKind.Exterior, V(0f, 0f), V(0f, 42f),
                Gap.Window(16f), Gap.Door(21f, 2.4f), Gap.Window(26f), Gap.Window(38f)),
            new(WallKind.Exterior, V(56f, 0f), V(56f, 42f),
                Gap.Window(4f), Gap.Window(9f), Gap.Door(19f, 2.2f), Gap.Door(32f), Gap.Window(38f)),

            // ---- front rooms and the court
            new(WallKind.Interior, V(16f, 0f), V(16f, 12f), Gap.Arch(6f, 3.4f)),
            new(WallKind.Interior, V(40f, 0f), V(40f, 12f), Gap.Arch(6f, 3.4f)),
            new(WallKind.Interior, V(0f, 12f), V(16f, 12f), Gap.Door(8f, 2.4f)),
            new(WallKind.Interior, V(16f, 12f), V(40f, 12f), Gap.Window(5f, 3f), Gap.Arch(12f, 4f), Gap.Window(19f, 3f)),
            new(WallKind.Interior, V(40f, 12f), V(56f, 12f), Gap.Door(10f, 2.2f)),
            new(WallKind.Interior, V(16f, 12f), V(16f, 30f), Gap.Door(4.5f, 2.4f), Gap.Window(9f, 2.4f), Gap.Door(13.5f, 2.4f)),
            new(WallKind.Interior, V(40f, 12f), V(40f, 26f), Gap.Window(4f, 2.4f), Gap.Door(9f, 2.2f)),
            new(WallKind.Interior, V(40f, 26f), V(40f, 30f), Gap.Window(2f, 1.6f)),
            new(WallKind.Interior, V(40f, 26f), V(56f, 26f), Gap.Door(12f)),
            new(WallKind.Interior, V(48f, 26f), V(48f, 30f)),

            // ---- the guest corridor and its rooms
            new(WallKind.Interior, V(0f, 30f), V(16f, 30f), Gap.Door(13.4f, 2.6f)),
            new(WallKind.Interior, V(16f, 30f), V(40f, 30f), Gap.Arch(5f, 3f), Gap.Window(12f, 3f), Gap.Arch(19f, 3f)),
            new(WallKind.Interior, V(40f, 30f), V(56f, 30f), Gap.Door(4f), Gap.Door(12f)),
            new(WallKind.Interior, V(0f, 34f), V(56f, 34f),
                Gap.Door(5.6f), Gap.Door(16.8f), Gap.Door(28f), Gap.Door(39.2f), Gap.Door(50.4f)),
            // Rooms 101-102 and 104-105 are suites with a door between them: a second way out.
            new(WallKind.Interior, V(11.2f, 34f), V(11.2f, 42f), Gap.Door(5.5f)),
            new(WallKind.Interior, V(22.4f, 34f), V(22.4f, 42f)),
            new(WallKind.Interior, V(33.6f, 34f), V(33.6f, 42f)),
            new(WallKind.Interior, V(44.8f, 34f), V(44.8f, 42f), Gap.Door(5.5f)),

            // ---- the pool's rim
            new(WallKind.PoolRim, V(22f, 17.5f), V(34f, 17.5f)),
            new(WallKind.PoolRim, V(22f, 24.5f), V(34f, 24.5f)),
            new(WallKind.PoolRim, V(22f, 17.5f), V(22f, 24.5f)),
            new(WallKind.PoolRim, V(34f, 17.5f), V(34f, 24.5f)),

            // ---- the garden wall, with the gate on the drive
            new(WallKind.Garden, V(-14f, -18f), V(70f, -18f)),
            new(WallKind.Garden, V(-14f, 54f), V(70f, 54f)),
            new(WallKind.Garden, V(-14f, -18f), V(-14f, 54f)),
            new(WallKind.Garden, V(70f, -18f), V(70f, 54f)),
        };

        // ---- the lounge's back bar on its west wall (x from the wall's inner face; declared before Blocks, which uses them)
        /// <summary>The wall's inner face, and the back bar's middle along it and its length.</summary>
        const float BackBarWall = ExteriorThickness * 0.5f, BackBarZ = 6f, BackBarLength = 7f;
        /// <summary>The cabinet under the shelves: how deep and how tall (bottles stand on its top).</summary>
        const float BackBarCabinetDepth = 0.6f, BackBarCabinetHeight = 1f;
        /// <summary>The two open shelves over the cabinet: their tops' heights, depth and thickness.</summary>
        const float BackBarShelfLow = 1.5f, BackBarShelfHigh = 1.95f, BackBarShelfDepth = 0.35f, BackBarShelfThickness = 0.04f;
        /// <summary>The dark panel behind the shelves: its top and thickness (it stands just off the wall, so the two never flicker).</summary>
        const float BackBarPanelTop = 2.4f, BackBarPanelThickness = 0.04f, BackBarPanelGap = 0.005f;

        // ---- the ballroom's columns
        /// <summary>The four columns round the dance floor (plan x, z), floor to ceiling.</summary>
        static readonly Vector2[] BallroomColumns = { V(5f, 16f), V(11f, 16f), V(5f, 22f), V(11f, 22f) };
        const float ColumnWidth = 0.8f;
        /// <summary>Each column's wooden plinth and capital: this tall, and this far proud of the shaft all round.</summary>
        const float ColumnTrimHeight = 0.15f, ColumnTrimProud = 0.1f;
        /// <summary>The columns (plan x, z), for what must keep clear of them (the ceiling fixtures and chandeliers).</summary>
        public static IReadOnlyList<Vector2> Columns => BallroomColumns;
        /// <summary>How far a column reaches from its middle each way (plan metres), its capital included.</summary>
        public const float ColumnHalfReach = ColumnWidth * 0.5f + ColumnTrimProud;

        static BlockSpec[] BuildBlocks() {
            var blocks = new List<BlockSpec>(FixedBlocks);
            float trim = ColumnWidth + 2f * ColumnTrimProud;
            foreach (Vector2 c in BallroomColumns) {
                blocks.Add(new("Column", P(c.x, StoreyHeight * 0.5f, c.y), new Vector3(ColumnWidth, StoreyHeight, ColumnWidth), Finish.Stucco));
                blocks.Add(new("Column Plinth", P(c.x, ColumnTrimHeight * 0.5f, c.y), new Vector3(trim, ColumnTrimHeight, trim), Finish.Wood, solid: false));
                blocks.Add(new("Column Capital", P(c.x, StoreyHeight - ColumnTrimHeight * 0.5f, c.y), new Vector3(trim, ColumnTrimHeight, trim), Finish.Wood, solid: false));
            }
            // The back bar: a cabinet, a dark panel up the wall, and two open shelves (BackBarBottles stocks them).
            float cabinetX = BackBarWall + BackBarCabinetDepth * 0.5f, shelfX = BackBarWall + BackBarShelfDepth * 0.5f;
            blocks.Add(new("Back Bar Cabinet", P(cabinetX, BackBarCabinetHeight * 0.5f, BackBarZ), new Vector3(BackBarCabinetDepth, BackBarCabinetHeight, BackBarLength), Finish.Wood));
            float panelHeight = BackBarPanelTop - BackBarCabinetHeight;
            blocks.Add(new("Back Bar Panel", P(BackBarWall + BackBarPanelGap + BackBarPanelThickness * 0.5f, BackBarCabinetHeight + panelHeight * 0.5f, BackBarZ),
                new Vector3(BackBarPanelThickness, panelHeight, BackBarLength), Finish.DarkPlanks, solid: false));
            foreach (float top in new[] { BackBarShelfLow, BackBarShelfHigh })
                blocks.Add(new("Back Bar Shelf", P(shelfX, top - BackBarShelfThickness * 0.5f, BackBarZ), new Vector3(BackBarShelfDepth, BackBarShelfThickness, BackBarLength), Finish.Wood, solid: false));
            RugBlocks(blocks);
            DanceFloorBlocks(blocks);
            OfficeSafeBlocks(blocks);
            LedgerBlocks(blocks, P(LedgerX, TableTop, LedgerZ), LedgerTurn);
            LobbyBlocks(blocks);
            return blocks.ToArray();
        }

        // ---- the ballroom's dance floor: parquet laid on the carpet round the columns, in an oak border
        /// <summary>The dance floor's outer edge (plan x, z): the columns stand on it, a metre in from its corners.</summary>
        static readonly Rect DanceFloor = Rect.MinMaxRect(4f, 15f, 12f, 23f);
        /// <summary>The oak border's width, and the border's and the parquet's thickness (the parquet a little higher, so the two never flicker).</summary>
        const float DanceFloorBorder = 0.25f, DanceFloorBorderThickness = 0.015f, DanceFloorThickness = 0.02f;

        /// <summary>
        /// The dance floor (<see cref="DanceFloor"/>): an oak border with the parquet just above it, inset by the border.
        /// Both are cut into tiles (<see cref="MM_HotelLighting.MaxTile"/>) for the per-object light limit under the
        /// chandeliers. No colliders: it is walked over and never changes the NavMesh.
        /// </summary>
        static void DanceFloorBlocks(List<BlockSpec> blocks) {
            Rect d = DanceFloor;
            Rect field = Rect.MinMaxRect(d.xMin + DanceFloorBorder, d.yMin + DanceFloorBorder, d.xMax - DanceFloorBorder, d.yMax - DanceFloorBorder);
            // The border as four strips round the field: south and north full length, west and east between them.
            Rect[] border = {
                Rect.MinMaxRect(d.xMin, d.yMin, d.xMax, field.yMin), Rect.MinMaxRect(d.xMin, field.yMax, d.xMax, d.yMax),
                Rect.MinMaxRect(d.xMin, field.yMin, field.xMin, field.yMax), Rect.MinMaxRect(field.xMax, field.yMin, d.xMax, field.yMax),
            };
            foreach (Rect strip in border)
                TiledFlat(blocks, "Dance Floor Border", strip, DanceFloorBorderThickness, Finish.Wood);
            TiledFlat(blocks, "Dance Floor", field, DanceFloorThickness, Finish.Parquet);
        }

        /// <summary>
        /// Every rug (<see cref="Rugs"/>) as a bordered rectangle: a dark border with a lighter field laid just above it,
        /// and a fringe (<see cref="RugFringeLength"/>) off each short end.
        /// </summary>
        static void RugBlocks(List<BlockSpec> blocks) {
            foreach (var (x, z, width, depth) in Rugs()) {
                blocks.Add(new("Rug Border", P(x, RugBorderThickness * 0.5f, z), new Vector3(width, RugBorderThickness, depth), Finish.RugBorder, solid: false));
                blocks.Add(new("Rug", P(x, RugFieldThickness * 0.5f, z), new Vector3(width - 2f * RugBorder, RugFieldThickness, depth - 2f * RugBorder), Finish.RugField, solid: false));
                // The fringe hangs off the two ends of the rug's length.
                bool alongX = width >= depth;
                float length = alongX ? width : depth, across = (alongX ? depth : width) - 2f * RugFringeInset;
                foreach (float end in new[] { -1f, 1f }) {
                    float offset = end * (length + RugFringeLength) * 0.5f;
                    Vector3 at = alongX ? P(x + offset, RugFringeThickness * 0.5f, z) : P(x, RugFringeThickness * 0.5f, z + offset);
                    Vector3 size = alongX ? new Vector3(RugFringeLength, RugFringeThickness, across) : new Vector3(across, RugFringeThickness, RugFringeLength);
                    blocks.Add(new("Rug Fringe", at, size, Finish.RugFringe, solid: false));
                }
            }
        }

        /// <summary>A flat, walk-over block on the floor covering <paramref name="area"/>, in tiles no longer than <see cref="MM_HotelLighting.MaxTile"/>.</summary>
        static void TiledFlat(List<BlockSpec> blocks, string name, Rect area, float thickness, Finish finish) {
            int nx = Mathf.Max(1, Mathf.CeilToInt(area.width / MM_HotelLighting.MaxTile)), nz = Mathf.Max(1, Mathf.CeilToInt(area.height / MM_HotelLighting.MaxTile));
            float w = area.width / nx, h = area.height / nz;
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
                blocks.Add(new(name, P(area.xMin + w * (ix + 0.5f), thickness * 0.5f, area.yMin + h * (iz + 0.5f)), new Vector3(w, thickness, h), finish, solid: false));
        }

        static readonly BlockSpec[] FixedBlocks = {
            // Reception desk across the back of the lobby, with a gap to walk round behind it.
            // (Its front is trimmed and its counter dressed by LobbyBlocks, from the Reception constants.)
            new("Reception Desk", P(ReceptionX, DeskHeight * 0.5f, ReceptionZ), new Vector3(ReceptionLength, DeskHeight, ReceptionDepth), Finish.Wood),
            new("Reception Desk Return", P(ReceptionReturnX, DeskHeight * 0.5f, 8.6f), new Vector3(ReceptionReturnWidth, DeskHeight, 3f), Finish.Wood),
            // Marble tops a little proud of the desk; the return's stops where the desk's begins, so they never overlap.
            new("Reception Desk Top", P(ReceptionX, DeskHeight + StoneTop * 0.5f, ReceptionZ), new Vector3(8.2f, StoneTop, 1.2f), Finish.Marble),
            new("Reception Return Top", P(ReceptionReturnX, DeskHeight + StoneTop * 0.5f, 8f), new Vector3(1.2f, StoneTop, 2f), Finish.Marble),
            // The lounge bar along the west wall, with a marble top.
            new("Bar Counter", P(3.6f, BarHeight * 0.5f, 6f), new Vector3(1.2f, BarHeight, 7f), Finish.DarkPlanks),
            new("Bar Top", P(3.6f, BarHeight + StoneTop * 0.5f, 6f), new Vector3(1.4f, StoneTop, 7.2f), Finish.Marble),
            // The ballroom's band stage in the north-west corner (the corridor door is beside it). Built as two
            // halves so each keeps within URP's 8 lights per object under the ballroom's chandeliers.
            new("Stage West", P(4f, 0.3f, 27.6f), new Vector3(4f, 0.6f, 4f), Finish.Parquet),
            new("Stage East", P(8f, 0.3f, 27.6f), new Vector3(4f, 0.6f, 4f), Finish.Parquet),
            // Linen shelves along the side walls, clear of the way through from the kitchen to the corridor.
            new("Linen Rack West", P(49f, 1.1f, 28f), new Vector3(0.7f, 2.2f, 3f), Finish.Wood),
            new("Linen Rack East", P(55.3f, 1.1f, 28f), new Vector3(0.7f, 2.2f, 3f), Finish.Wood),
            // A raised planter in the drive's turning circle (its tree is in the props).
            new("Planter", P(28f, 0.45f, -14f), new Vector3(3.2f, 0.9f, 3.2f), Finish.Brick),
        };

        // ---- doorways: no standing lamp in one
        /// <summary>
        /// A standing lamp's foot keeps this clear (plan metres, edge to edge) of every doorway and arch, and its pole is
        /// about this far across from its middle; a lamp counts as in a doorway when it is within this of the wall's
        /// centre line across the opening. A lamp stood 0.8 m in front of the lounge's door to the ballroom (frame 12).
        /// </summary>
        const float LampOpeningClearance = 0.6f, LampFootRadius = 0.3f, DoorwayDepth = 1.2f;
        /// <summary>How many times a lamp is pushed clear: one push can bring it to another opening.</summary>
        const int LampClearancePasses = 3;

        /// <summary>
        /// <paramref name="at"/> (a standing lamp's foot) pushed along the wall until it is <see cref="LampOpeningClearance"/>
        /// clear of every door and arch (glazed windows do not count) it would stand in front of; unchanged when it already is.
        /// Read at build time (by <see cref="MM_HotelBuilder"/>), when every static here is set up.
        /// </summary>
        public static Vector3 ClearOfOpenings(Vector3 at) {
            float reach = LampOpeningClearance + LampFootRadius;
            for (int pass = 0; pass < LampClearancePasses; pass++) {
                bool moved = false;
                foreach (WallSpec wall in Walls) {
                    Vector2 along = (wall.b - wall.a).normalized, offset = new Vector2(at.x, at.z) - wall.a;
                    float u = Vector2.Dot(offset, along), across = Mathf.Abs(offset.x * along.y - offset.y * along.x);
                    if (across > DoorwayDepth)
                        continue;
                    foreach (Gap gap in wall.gaps) {
                        float lo = gap.at - gap.width * 0.5f - reach, hi = gap.at + gap.width * 0.5f + reach;
                        if (gap.glazed || u <= lo || u >= hi)
                            continue;
                        float to = u - lo < hi - u ? lo : hi;
                        Vector2 shift = along * (to - u);
                        at += new Vector3(shift.x, 0f, shift.y);
                        u = to;
                        moved = true;
                    }
                }
                if (!moved)
                    break;
            }
            return at;
        }

        /// <summary>Every block in the plan. Declared after the pieces it is made from: static fields are set up in order.</summary>
        public static readonly BlockSpec[] Blocks = BuildBlocks();
    }
}
