using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>The finishes a slab, wall or block can be built from (see <see cref="MM_HotelMaterials"/>).</summary>
    public enum Finish { Lawn, Paving, Cobbles, Marble, Parquet, Planks, DarkPlanks, KitchenTiles, Carpet, Stucco, Brick, Wood, Roof, Glass, Water, PoolTile }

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
        /// <summary>A glazed window: it blocks bodies and knives but not the view, so a window is a way to be seen.</summary>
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
    /// lamps alone would leave dark middles; 0 leaves the room to its lamps.
    /// </summary>
    public readonly struct RoomSpec {
        public readonly string name;
        public readonly Rect area;
        public readonly Finish floor;
        public readonly bool indoor;
        public readonly float fill;

        public RoomSpec(string name, float x0, float z0, float x1, float z1, Finish floor, bool indoor = true, float fill = 0f) {
            this.name = name; this.floor = floor; this.indoor = indoor; this.fill = fill;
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

        public PaintingSpec(MM_HotelPaintings.Scene scene, Vector3 at, float yaw, Vector2 canvas) {
            this.scene = scene; this.at = at; this.yaw = yaw; this.canvas = canvas;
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

        public PropSpec(string model, Vector3 at, float yaw = 0f, float scale = 1f, bool solid = true, bool lit = false) {
            this.model = model; this.at = at; this.yaw = yaw; this.scale = scale; this.solid = solid; this.lit = lit;
        }
    }

    /// <summary>Built-in joinery and set pieces made of boxes (the reception desk, the bar, the stage).</summary>
    public readonly struct BlockSpec {
        public readonly string name;
        public readonly Vector3 center, size;
        public readonly Finish finish;

        public BlockSpec(string name, Vector3 center, Vector3 size, Finish finish) {
            this.name = name; this.center = center; this.size = size; this.finish = finish;
        }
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
        /// <summary>The hotel's outer walls (centre lines).</summary>
        public static readonly Rect House = Rect.MinMaxRect(0f, 0f, 56f, 42f);
        /// <summary>The walled grounds.</summary>
        public static readonly Rect Grounds = Rect.MinMaxRect(-14f, -18f, 70f, 54f);
        /// <summary>The pool, sunk into the court: walkable round its rim only.</summary>
        public static readonly Rect Pool = Rect.MinMaxRect(22f, 17.5f, 34f, 24.5f);

        static Vector2 V(float x, float z) => new(x, z);
        static Vector3 P(float x, float z) => new(x, 0f, z);
        static Vector3 P(float x, float y, float z) => new(x, y, z);

        public static readonly RoomSpec[] Rooms = {
            new("Lounge", 0f, 0f, 16f, 12f, Finish.DarkPlanks, fill: 0.6f),
            new("Lobby", 16f, 0f, 40f, 12f, Finish.Marble, fill: 0.9f),
            new("Restaurant", 40f, 0f, 56f, 12f, Finish.Parquet, fill: 0.7f),
            new("Ballroom", 0f, 12f, 16f, 30f, Finish.Parquet, fill: 0.8f),
            new("Pool Court", 16f, 12f, 40f, 30f, Finish.Paving, indoor: false),
            new("Kitchen", 40f, 12f, 56f, 26f, Finish.KitchenTiles, fill: 1f),
            new("Manager's Office", 40f, 26f, 48f, 30f, Finish.Carpet, fill: 0.5f),
            new("Linen Room", 48f, 26f, 56f, 30f, Finish.Planks, fill: 0.5f),
            new("Guest Corridor", 0f, 30f, 56f, 34f, Finish.Carpet, fill: 0.85f),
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

        public static readonly BlockSpec[] Blocks = {
            // Reception desk across the back of the lobby, with a gap to walk round behind it.
            new("Reception Desk", P(23f, 0.55f, 9.6f), new Vector3(8f, 1.1f, 1f), Finish.Wood),
            new("Reception Desk Return", P(19.5f, 0.55f, 8.6f), new Vector3(1f, 1.1f, 3f), Finish.Wood),
            // The lounge bar along the west wall.
            new("Bar Counter", P(3.6f, 0.6f, 6f), new Vector3(1.2f, 1.2f, 7f), Finish.DarkPlanks),
            new("Bar Back Shelf", P(0.45f, 1.1f, 6f), new Vector3(0.6f, 2.2f, 7f), Finish.Wood),
            // The ballroom's band stage in the north-west corner (the corridor door is beside it).
            new("Stage", P(6f, 0.3f, 27.6f), new Vector3(8f, 0.6f, 4f), Finish.Parquet),
            // The ballroom's four columns, floor to ceiling, round the dance floor.
            new("Column", P(5f, StoreyHeight * 0.5f, 16f), new Vector3(0.8f, StoreyHeight, 0.8f), Finish.Stucco),
            new("Column", P(11f, StoreyHeight * 0.5f, 16f), new Vector3(0.8f, StoreyHeight, 0.8f), Finish.Stucco),
            new("Column", P(5f, StoreyHeight * 0.5f, 22f), new Vector3(0.8f, StoreyHeight, 0.8f), Finish.Stucco),
            new("Column", P(11f, StoreyHeight * 0.5f, 22f), new Vector3(0.8f, StoreyHeight, 0.8f), Finish.Stucco),
            // Linen shelves along the side walls, clear of the way through from the kitchen to the corridor.
            new("Linen Rack West", P(49f, 1.1f, 28f), new Vector3(0.7f, 2.2f, 3f), Finish.Wood),
            new("Linen Rack East", P(55.3f, 1.1f, 28f), new Vector3(0.7f, 2.2f, 3f), Finish.Wood),
            // A raised planter in the drive's turning circle (its tree is in the props).
            new("Planter", P(28f, 0.45f, -14f), new Vector3(3.2f, 0.9f, 3.2f), Finish.Brick),
        };
    }
}
