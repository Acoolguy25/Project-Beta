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
    /// hits with a ceiling over them and the mansion's NavMesh under them) and adds, against the walls, a lamp
    /// (standing, table or sconce) with a furniture set roughly every <see cref="LampSpacing"/>, and a warm ceiling fill under a
    /// flush fixture wherever a spot is still dark, about every <see cref="FillSpacing"/>. A light that would push
    /// a surface past the per-object limit is left out, and the worst surface is logged.
    /// </para>
    /// <para>
    /// The lamp groups must not look stamped from one template: each takes one of several <see cref="Sets"/> by a
    /// hash of where it stands, never one of the same <see cref="SetFamily"/> as a group (or an Apply Atmosphere corner)
    /// within <see cref="SetRepeatDistance"/>, since two sets built round the same piece read as one; its lamp is a
    /// standing lamp, a table lamp on the set's table or cabinet, or a lantern sconce on the wall (<see cref="LampKind"/>);
    /// its spacing varies, some slots are left empty on purpose, every piece is turned a few degrees off square, each
    /// hangs a painting from the hotel's (<see cref="MM_HotelPaintings"/>) flush on the wall behind it where that wall
    /// is flat and clear, and a soft up fill over it lights the plaster up to the ceiling (<see cref="AddUpFill"/>).
    /// </para>
    /// <para>
    /// The middle of each big hall gets a centrepiece (a rug, a table with chairs and a chandelier with its own light,
    /// <see cref="PlaceCentrepieces"/>), every wall a skirting board and a picture rail (<see cref="PlaceTrim"/>), and the
    /// mansion's vote picture is framed on what was furnished (<see cref="FramePreview"/>).
    /// </para>
    /// Everything it makes is under one root (<see cref="RootName"/>) in the mansion's root, and the tile meshes
    /// are one asset (<see cref="TileMeshPath"/>): running it again replaces both. Decoration has no colliders.
    /// Sizes are in a person's metres (as in the hotel's plan) and scaled by <see cref="Scale"/>. Run Apply
    /// Atmosphere first when you run both: this pass reads the mansion's lamps and fills to find the dark spots.
    /// </summary>
    public static class MM_MansionLighting {
        public const string RootName = "MM_MansionDressing";
        const string TilesName = "Surface Tiles", FillsName = "Fills", LampsName = "Lamp Groups", TrimName = "Wall Trim", HallsName = "Hall Centrepieces";
        const string CorridorsName = "Corridors";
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
        /// <summary>
        /// A fill's fixture keeps this clear (metres, past its rim) of a pillar, a beam or a wall: one that would cut
        /// into a column's top is left out, light and all, so no pool of light is left without a source.
        /// </summary>
        const float FixtureClearance = MM_HotelLighting.FixtureColumnClearance;
        /// <summary>
        /// How deep a band under the ceiling is checked for that clearance (metres), and how far under the ceiling the band
        /// starts so the ceiling itself does not count. A ball under the fixture (the old test) narrowed to nothing at the
        /// ceiling, just where a pillar's capital or a beam flares out, so a rim could still cut into one.
        /// </summary>
        const float FixtureCheckDepth = 1.2f, FixtureCeilingGap = 0.05f;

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
        /// <summary>
        /// Apply Atmosphere's standing lamps (<see cref="CheckAtmosphereLamps"/>) get the same wall test as a group: the wall
        /// behind must be unbroken and flat across the lamp and this much either side of its pole (plan metres), or across
        /// its corner furniture (<see cref="GroupHalfWidth"/>), and no further behind it than this. One stood in a doorway
        /// (frame 24) and two in front of niches (25, 26).
        /// </summary>
        const float LampOpeningClearance = 0.6f, LampPoleHalfWidth = 0.3f, AtmosphereLampWallReach = 1.4f;
        /// <summary>A lamp that fails is tried this far along its wall either way (plan metres, nearest first); with none clear it is taken out.</summary>
        static readonly float[] AtmosphereLampSlides = { 0.75f, -0.75f, 1.5f, -1.5f, 2.5f, -2.5f };
        /// <summary>The floor under the group may step by at most this (no lamp on a stair).</summary>
        const float MaxFloorStep = 0.15f;
        /// <summary>The footprint check starts this high over the floor, so the floor itself is not an obstacle.</summary>
        const float FootprintLift = 0.1f;
        /// <summary>Directions a wall is looked for in from a floor spot.</summary>
        const int WallProbeDirections = 8;
        /// <summary>A wall hit counts when its normal is this close to level.</summary>
        const float WallNormalMaxY = 0.2f;

        /// <summary>A vase for a cabinet's top: the kitchen's tall jar reads as one.</summary>
        const string VaseModel = "restaurant/jar_A_large";

        // ---- the lamps (see LampKind)
        const string StandingLampModel = "furniture/lamp_standing", TableLampModel = "furniture/lamp_table", SconceModel = "halloween/lantern_hanging";
        /// <summary>A table lamp is drawn at this share of KayKit's size, so its shade does not swamp a small cabinet's top.</summary>
        const float TableLampScale = 0.8f;
        /// <summary>A sconce hangs from this height on the wall (metres; KayKit's lantern hangs about a metre below its hook).</summary>
        const float SconceHeight = 2.4f;
        /// <summary>The footprint check only needs to know whether anything is there.</summary>
        static readonly Collider[] FootprintHits = new Collider[1];

        // ---- up fill: a soft light over each lamp group that lifts the wall above it and the ceiling (see AddUpFill)
        /// <summary>
        /// The up fill's strength as a share of its group's lamp. Away from a lamp the halls' ceilings read #0D0300 and the
        /// lit walls #2E1607; a quarter-strength fill over each group lights the plaster up to the ceiling without a pool of its own.
        /// </summary>
        const float UpFillShare = 0.28f;
        /// <summary>In a corridor (<see cref="CorridorAt"/>) the up fill is this much stronger: there its ceiling still read dark (#3E1D08).</summary>
        const float CorridorUpFillBoost = 1.3f;
        /// <summary>Its reach as a multiple of its lamp's, so it spreads over the wall and the ceiling rather than pooling.</summary>
        const float UpFillRangeScale = 1.8f;
        /// <summary>
        /// It hangs this far under the ceiling (metres), and never higher than this over the floor (a fill at the top of a
        /// shaft lights nothing). At most 6 m up it hung too far under the tall halls' ceilings to reach them (they still
        /// read #1B0901), so it may hang higher, closer under the ceiling it is there to light.
        /// </summary>
        const float UpFillDrop = 0.8f, UpFillMaxHeight = 8.5f;
        /// <summary>...and this far out from the wall (metres), so it washes the wall above the group instead of sitting in it.</summary>
        const float UpFillOut = 1.2f;

        // ---- variety: no two groups alike (every choice is a hash of where a group stands, so a rerun places the same)
        /// <summary>Seeds every choice below.</summary>
        const int DressingSeed = 4271;
        /// <summary>Each slot's spacing from its neighbours is <see cref="LampSpacing"/> times a share between these.</summary>
        const float SpacingMin = 0.8f, SpacingMax = 1.35f;
        /// <summary>Share of slots left empty on purpose (a ceiling fill lights the gap), so the rhythm along a wall breaks.</summary>
        const float SkipShare = 0.2f;
        /// <summary>Each piece is turned up to this many degrees either way off its set's angle, as furniture stands in a lived-in room.</summary>
        const float PieceYawJitter = 8f;
        /// <summary>No set, nor another of its family, is used again within this distance (metres, same storey) where another will do.</summary>
        const float SetRepeatDistance = 40f;
        /// <summary>
        /// How much a set already near weighs against choosing it again: one of the same family counts this much, the very
        /// same set this much more. The set with the least weight near it is taken.
        /// </summary>
        const int FamilyClash = 2, SetClash = 1;
        /// <summary>Marks a family entry that is an Apply Atmosphere corner rather than one of <see cref="Sets"/>.</summary>
        const int NoSet = -1;
        // Salts: one per choice, so the choices at one spot do not follow each other.
        const int SaltSpacing = 1, SaltSkip = 2, SaltSet = 3, SaltPainting = 4, SaltCanvas = 5, SaltScene = 6, SaltMirror = 7, SaltLamp = 8;
        /// <summary>The yaw salts of a group's pieces start here (one each).</summary>
        const int SaltPieceBase = 100;

        // ---- paintings over the groups (metres)
        /// <summary>
        /// Share of groups that hang a painting over their furniture (where the wall allows). Every group tries: at about
        /// half, and with the frame held inside the group's width, no painting showed in any of the halls.
        /// </summary>
        const float PaintingShare = 1f;
        /// <summary>The canvas's centre height over the floor: eye level, well under the picture rail (<see cref="PictureRailHeight"/>).</summary>
        const float PaintingHeight = 1.65f;
        /// <summary>
        /// How far along the wall from the lamp a frame's outer edge may reach (metres). Past the group's own width
        /// (<see cref="GroupHalfWidth"/>), since <see cref="FlushWall"/> and the overlap check vouch for the wall there;
        /// held to the group's width a standing lamp's clearance left room for none but the smallest canvas.
        /// </summary>
        const float PaintingMaxReach = 2.8f;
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

        /// <summary>
        /// One piece of a lamp group: a model, how far along the wall from the lamp (right is +), its turn (0 faces the
        /// room) and how high it stands (metres; a sconce hangs on the wall). A piece that stands <see cref="on"/> an
        /// earlier one of its set (books on a cabinet) stands on that piece's top instead, <see cref="along"/> then being a
        /// share of the piece's width from its middle.
        /// </summary>
        readonly struct Piece {
            public readonly string model;
            public readonly float along, yaw, height;
            public readonly int on;
            public Piece(string model, float along, float yaw = 0f, float height = 0f, int on = OnFloor) {
                this.model = model; this.along = along; this.yaw = yaw; this.height = height; this.on = on;
            }
        }

        /// <summary>A <see cref="Piece"/> that stands on the floor (or hangs on the wall), not on another piece.</summary>
        const int OnFloor = -1;

        /// <summary>
        /// What a set is built round, as the eye reads it from across a hall: two sets of one family (an armchair corner
        /// and a pair of armchairs; a sideboard and a console) look like the same group twice, so the repeat check treats
        /// them as one.
        /// </summary>
        enum SetFamily { Seating, Cabinet, Table, Chairs }

        /// <summary>The family of a placed model by its name (Apply Atmosphere's corners name their pieces by model); the more specific name comes first.</summary>
        static readonly (string prefix, SetFamily family)[] FamilyPrefixes = {
            ("armchair", SetFamily.Seating), ("couch", SetFamily.Seating), ("cabinet", SetFamily.Cabinet), ("table", SetFamily.Table), ("chair", SetFamily.Chairs),
        };

        /// <summary>The lamp a group stands round.</summary>
        enum LampKind {
            /// <summary>KayKit's standing lamp on the floor (the house's own lamps are these).</summary>
            Standing,
            /// <summary>A lantern on the wall over the set (<see cref="SconceHeight"/>).</summary>
            Sconce,
            /// <summary>KayKit's table lamp on the set's <see cref="FurnitureSet.surface"/> piece.</summary>
            Table,
        }

        /// <summary>
        /// A furniture set beside a lamp: its family, where along the wall (metres, right of the lamp is +) a painting over
        /// it hangs, and which of its pieces has a plain top a table lamp can stand on (<see cref="NoSurface"/> when none).
        /// </summary>
        readonly struct FurnitureSet {
            public readonly string name;
            public readonly SetFamily family;
            public readonly float paintingAlong;
            public readonly int surface;
            public readonly Piece[] pieces;
            public FurnitureSet(string name, SetFamily family, float paintingAlong, int surface, params Piece[] pieces) {
                this.name = name; this.family = family; this.paintingAlong = paintingAlong; this.surface = surface; this.pieces = pieces;
            }
        }

        /// <summary>A set with no piece a table lamp can stand on (decorated cabinets already carry their own clutter).</summary>
        const int NoSurface = -1;

        /// <summary>
        /// The sets a lamp group can be: shallow pieces with their backs to the wall, all within
        /// <see cref="GroupHalfWidth"/> of the lamp. No plants: KayKit's only ones are cacti, which read wrong in a house,
        /// and its decorated cabinets carry one, so the cabinets are plain ones dressed with books and a vase.
        /// </summary>
        static readonly FurnitureSet[] Sets = {
            new("Reading Corner", SetFamily.Seating, -1.15f, 1, new Piece("furniture/armchair", 1f, -20f), new Piece("furniture/table_small", -0.8f)),
            new("Armchairs", SetFamily.Seating, 1.15f, NoSurface, new Piece("furniture/armchair_pillows", 1f, -15f), new Piece("furniture/armchair_pillows", -1.05f, 15f)),
            new("Sideboard", SetFamily.Cabinet, -1.1f, NoSurface, new Piece("furniture/cabinet_medium", -1f),
                new Piece("furniture/book_set", -0.22f, 0f, 0f, 0), new Piece(VaseModel, 0.25f, 0f, 0f, 0)),
            // KayKit's shelf_B is a wall shelf: stood on the floor it read as litter (a blank frame at the skirting).
            new("Console", SetFamily.Cabinet, -1.15f, 0, new Piece("furniture/cabinet_small", -0.95f)),
            new("Writing Corner", SetFamily.Cabinet, -1.15f, NoSurface, new Piece("furniture/cabinet_small", -0.8f), new Piece("furniture/book_set", 0f, 8f, 0f, 0),
                new Piece("furniture/chair_A_wood", 0.9f, -15f)),
            new("Side Table", SetFamily.Table, -1.15f, 0, new Piece("furniture/table_small", 0.85f), new Piece("furniture/chair_B_wood", -0.9f, 12f)),
            new("Waiting Chairs", SetFamily.Chairs, -1.15f, NoSurface, new Piece("furniture/chair_B_wood", -0.8f, 12f), new Piece("furniture/chair_B_wood", -1.42f, -8f)),
        };

        /// <summary>A set (or an Apply Atmosphere corner, <see cref="NoSet"/>) already standing, for the repeat check.</summary>
        readonly struct PlacedSet {
            public readonly Vector3 at;
            public readonly SetFamily family;
            public readonly int set;
            public PlacedSet(Vector3 at, SetFamily family, int set) { this.at = at; this.family = family; this.set = set; }
        }

        // ---- hall centrepieces (metres; see PlaceCentrepieces)
        /// <summary>A floor spot is the middle of a big hall when nothing stands within this of it in any direction (at 5 m only the vote render's hall qualified).</summary>
        const float HallClearance = 4f;
        /// <summary>How far round a spot the hall is measured (up to this), to take the biggest halls first.</summary>
        const float HallProbeReach = 15f;
        /// <summary>No two centrepieces on one storey closer than this, and at most this many in the house.</summary>
        const float HallSpacing = 14f;
        const int MaxCentrepieces = 8;
        /// <summary>
        /// The second, smaller kind of centrepiece, for a hall that misses <see cref="HallClearance"/> (a column, a stair or a
        /// side room's doorway near its middle): a spot this clear all round, at least this far from any other centrepiece,
        /// at most this many in the house, with a smaller rug (<see cref="SmallHallRugSize"/>). The mansion hall in the
        /// critic's frames 06/07 read as an empty #1F140F floor without one; at 9 m spacing it got one, and its near half
        /// stayed empty, so small ones stand closer.
        /// </summary>
        const float SmallHallClearance = 3.2f, SmallHallSpacing = 7f;
        const int MaxSmallCentrepieces = 6;
        /// <summary>
        /// A hall counts as played in when the NavMesh joins it to at least this share of the lamp groups (sampled, at most
        /// <see cref="HallReachSamples"/>): a hall only the probes reach (a sealed shaft, a ledge) gets no centrepiece.
        /// </summary>
        const float HallReachShare = 0.5f;
        const int HallReachSamples = 6;
        /// <summary>The centrepiece's rug (along the hall's nearest wall, and across), its border's width, and the border's and field's thickness (the field a little higher, so the two never flicker).</summary>
        static readonly Vector2 HallRugSize = new(4.6f, 3.4f), SmallHallRugSize = new(3f, 2f);
        const float HallRugBorder = 0.25f, HallRugBorderThickness = 0.012f, HallRugFieldThickness = 0.02f;
        /// <summary>The fringe off each end of the rug's length: how far it reaches, how thin it lies, and how far it stops short of the rug's sides.</summary>
        const float HallRugFringeLength = 0.1f, HallRugFringeThickness = 0.012f, HallRugFringeInset = 0.06f;
        /// <summary>The table on the rug (KayKit's 1.5 m square one) and the chairs round it, this far from its middle along and across.</summary>
        const string HallTableModel = "furniture/table_medium", HallChairModel = "furniture/chair_A_wood";
        const float HallChairOutAlong = 1.15f, HallChairOutAcross = 1.15f;
        /// <summary>What stands on the table (model, and where from its middle, along and across): a vase and a candle stand.</summary>
        static readonly (string model, Vector2 at)[] HallTableTop = { (VaseModel, new Vector2(0.25f, 0.05f)), ("halloween/candle_triple", new Vector2(-0.3f, -0.1f)) };
        /// <summary>The chandelier's bowl hangs this high over the floor where the ceiling allows; its rod is never shorter than this.</summary>
        const float ChandelierBottom = 3.4f, MinChandelierDrop = 0.3f;
        /// <summary>A bowl never hangs lower than this (a head would brush it): under a lower ceiling the hall gets no chandelier.</summary>
        const float MinChandelierBottom = 2.5f;
        /// <summary>The chandelier's candlelight (range in metres, intensity before the scale): about a standing lamp's, reaching the table and the rug.</summary>
        static readonly Color ChandelierColor = new(1f, 0.78f, 0.5f);
        const float ChandelierRange = 8f, ChandelierIntensity = 3f;

        // ---- corridors (metres; see PlaceCorridors)
        /// <summary>A floor spot is in a corridor when the walls either side of it are at most this far apart and the run along it is at least this long.</summary>
        const float CorridorMaxWidth = 5f, CorridorMinLength = 12f;
        /// <summary>How far round a spot the corridor's walls are looked for.</summary>
        const float CorridorProbeReach = 40f;
        /// <summary>No two dressed stretches of corridor on one storey closer than this (nor this close to a hall centrepiece), and at most this many.</summary>
        const float CorridorSpacing = 14f;
        const int MaxCorridors = 12;
        /// <summary>Paintings tried on each side wall of a stretch, this far apart along it (centred on the stretch), their canvases' centres this high.</summary>
        const int CorridorPaintingsPerWall = 2;
        const float CorridorPaintingGap = 4f, CorridorPaintingHeight = 1.6f;
        /// <summary>The side walls' canvas.</summary>
        static readonly Vector2 CorridorCanvas = new(0.9f, 0.6f);
        /// <summary>A corridor painting keeps this far from any painting or lamp group already on the wall.</summary>
        const float CorridorPaintingKeepClear = 2.5f;
        /// <summary>The wall a corridor painting hangs on must face back along the probe at least this squarely.</summary>
        const float CorridorWallSquare = 0.9f;
        /// <summary>
        /// The runner down a stretch (a wine-brown field, <see cref="Finish.Runner"/>, in a gold border): its width, its
        /// longest length, how far it stops short of the corridor's ends and its walls, and its border's width.
        /// </summary>
        const float RunnerWidth = 1.1f, RunnerMaxLength = 10f, RunnerEndGap = 1.2f, RunnerSideGap = 0.5f, RunnerBorder = 0.1f;
        /// <summary>
        /// A corridor's end walls are probed from this far back for a gap above a door's height (a dark square in the
        /// map: a hole into an unbuilt room): on a grid this fine, from this high, a ray that runs this far past the wall
        /// is a gap. A gap open below that height is a doorway, and is left alone.
        /// </summary>
        const float EndProbeBack = 2f, EndProbeStep = 0.25f, EndHoleMinHeight = 2.2f, EndHoleDepth = 0.3f;
        /// <summary>
        /// The picture hung over an end wall's gap overlaps it by this much all round and is at most this big (a bigger gap
        /// is left); an end wall with no gap gets a picture of the second size at <see cref="CorridorPaintingHeight"/>.
        /// </summary>
        const float EndCoverMargin = 0.15f;
        static readonly Vector2 EndCoverMaxCanvas = new(1.6f, 1.2f), EndPictureCanvas = new(1.05f, 0.7f);
        const int SaltCorridorScene = 9, SaltCorridorMirror = 10;

        // ---- wall trim (metres; see PlaceTrim)
        /// <summary>The skirting board: its height and how far it stands off the wall.</summary>
        const float SkirtingHeight = 0.2f, SkirtingDepth = 0.025f;
        /// <summary>The skirting's run is traced this high (over the board, under any doorway's head), so a doorway breaks it.</summary>
        const float SkirtingTraceHeight = 0.4f;
        /// <summary>The picture rail: its centre's height over the floor (above the paintings and the lamps), its thickness and how far it stands off the wall.</summary>
        const float PictureRailHeight = 2.7f, PictureRailThickness = 0.05f, PictureRailDepth = 0.035f;
        /// <summary>A run is traced in steps this long, and its ends found to within this many halvings of a step.</summary>
        const float TrimStep = 0.25f;
        const int TrimEdgeIterations = 4;
        /// <summary>The wall under a run is probed from this far in front of it, and must be within this of the run's plane, facing the same way this squarely.</summary>
        const float TrimProbeOut = 0.3f, TrimPlaneTolerance = 0.03f, TrimWallSquare = 0.98f;
        /// <summary>Runs shorter than this are dropped; none is traced further than the longest.</summary>
        const float MinTrimRun = 0.5f, MaxTrimRun = 150f;
        /// <summary>Two wall hits within this of one plane are the same wall (traced once, and runs on it merged).</summary>
        const float TrimSameWall = 0.05f;
        /// <summary>
        /// The floor under a run may step by at most this (metres) from the floor it was snapped to: a stair or a ramp
        /// ends it. At the lamp groups' 0.15 m the trim followed ramps in staggered stubs.
        /// </summary>
        const float TrimMaxFloorStep = 0.05f;
        /// <summary>The floor under a run must be this level (its normal's y): a ramp gets no trim.</summary>
        const float TrimFloorLevel = 0.998f;
        /// <summary>Runs on one wall, at one floor, closer than this (metres) end to end are joined into one.</summary>
        const float TrimMergeGap = 0.1f;
        /// <summary>The trim is the hotel's oak, as its skirting and dado rails are.</summary>
        const Finish TrimFinish = Finish.Wood;

        // ---- the vote picture (metres; see FramePreview)
        /// <summary>The camera stands at a player's eye height (the third-person camera's), and aims this high.</summary>
        const float PreviewEye = 2.6f, PreviewAimHeight = 1.2f;
        /// <summary>Over a centrepiece: the camera stands this far behind it, looks at this share of the way to a lamp group, which must be within this distance.</summary>
        const float PreviewBack = 4.5f, PreviewAimShare = 0.45f, PreviewGroupReach = 22f;
        /// <summary>On a lamp group alone: the camera stands this far out into the room from it and this far to its right, for a three-quarter view.</summary>
        const float PreviewGroupBack = 5.5f, PreviewGroupSide = 1.8f;

        // ---- finishes (see the class summary): the hotel's materials, UV-mapped flat on each face in metres
        /// <summary>A tiled triangle whose normals point down at least this steeply is ceiling, whatever the map drew it in.</summary>
        const float CeilingNormalMin = 0.7f;
        /// <summary>
        /// The map's structural materials (by name prefix): a tiled face in one of these is floor when it looks up (more
        /// than <see cref="WallNormalMaxY"/>), ceiling when it looks down, and wall otherwise. "White" is the map's
        /// bare white wall paint, which read cold blue under the night light, so it takes the plaster too. Anything
        /// else (doors, wood, metal) keeps the map's material unless it is a ceiling.
        /// </summary>
        static readonly string[] StructuralMaterials = { "Floor", "Cement", "Stucco", "White", BackdropName };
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
            Transform trim = Group(TrimName, root), halls = Group(HallsName, root), corridors = Group(CorridorsName, root);
            var materials = new MM_HotelMaterials(MM_HotelAssets.MaterialFolder);

            int tiled = TileSurfaces(mansion, root, tiles, tiledBefore, materials, out int tileCount);
            Physics.SyncTransforms();
            PhysicsScene physics = scene.GetPhysicsScene();
            List<FloorSpot> spots = FindFloors(mansion, physics);

            (int lampsMoved, int lampsDropped) = CheckAtmosphereLamps(mansion, physics);
            Physics.SyncTransforms();
            var reach = new LightReach(mansion);
            var placedGroups = new List<(Transform group, bool painted)>();
            var paintings = new List<(Vector3 at, MM_HotelPaintings.Scene scene)>();
            GroupCounts groups = PlaceLampGroups(mansion, physics, spots, lampGroups, reach, materials, placedGroups, paintings);
            List<Centrepiece> centrepieces = PlaceCentrepieces(physics, spots, halls, reach, materials, placedGroups);
            CorridorCounts dressed = PlaceCorridors(mansion, physics, spots, corridors, reach, materials, placedGroups, paintings, centrepieces);
            int fillsAdded = PlaceFills(physics, spots, fills, reach, materials, out int fillsBlocked);
            int trimPieces = PlaceTrim(mansion, physics, spots, trim, reach, materials);
            string framed = FramePreview(mansion, physics, centrepieces, placedGroups);

            (int most, string where) = reach.Worst();
            string summary = $"at most {most} lights reach one surface ({where})";
            string halledAt = string.Join(", ", centrepieces.Select(c => $"({c.floor.x:0}, {c.floor.y:0}, {c.floor.z:0})"));
            Debug.Log($"[MM] Mansion lighting: {lampsMoved} of Apply Atmosphere's lamps moved and {lampsDropped} taken out of doorways and niches, "
                + $"{tiled} surfaces cut into {tileCount} tiles, {spots.Count} floor spots, {groups.placed} lamp groups "
                + $"({groups.painted} with a painting, {groups.upFills} with an up fill, {groups.skipped} slots left empty), {centrepieces.Count} hall centrepieces "
                + $"at {halledAt}, {dressed.corridors} corridors dressed ({dressed.paintings} paintings, {dressed.runners} runners, {dressed.endCovers} end-wall gaps covered), {fillsAdded} ceiling fills "
                + $"({groups.blocked + fillsBlocked} left out at the light limit or by a pillar), {trimPieces} pieces of skirting and picture rail, vote picture {framed}, {summary}.");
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

        /// <summary>What <see cref="PlaceLampGroups"/> did: groups placed, of them with a painting and with an up fill, slots left empty, and groups left out at the light limit.</summary>
        readonly struct GroupCounts {
            public readonly int placed, painted, upFills, skipped, blocked;
            public GroupCounts(int placed, int painted, int upFills, int skipped, int blocked) {
                this.placed = placed; this.painted = painted; this.upFills = upFills; this.skipped = skipped; this.blocked = blocked;
            }
        }

        /// <summary>
        /// A standing lamp and a furniture set against a wall near every probed spot that has no lamp (or empty slot)
        /// within its spacing, where the wall behind is unbroken (no doorway) and the floor in front is clear. See the
        /// class summary for how the groups vary.
        /// </summary>
        static GroupCounts PlaceLampGroups(Transform mansion, PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials,
            List<(Transform group, bool painted)> placedGroups, List<(Vector3 at, MM_HotelPaintings.Scene scene)> paintings) {
            // Every slot taken so far: Apply Atmosphere's lamps, our groups, and the slots left empty on purpose.
            var taken = new List<Vector3>();
            // Every family near each group: ours, and the furniture of Apply Atmosphere's corners.
            var sets = new List<PlacedSet>();
            Transform atmosphere = mansion.Find(AtmosphereLampsName);
            if (atmosphere != null)
                foreach (Transform lamp in atmosphere)
                    if (lamp.GetComponentInChildren<Light>() != null) {
                        taken.Add(lamp.position);
                        foreach (Transform piece in lamp)
                            if (TryFamilyOf(piece.name, out SetFamily family))
                                sets.Add(new PlacedSet(lamp.position, family, NoSet));
                    }
            Material glow = AssetDatabase.LoadAssetAtPath<Material>(LampGlowMaterialPath);
            int placed = 0, painted = 0, upFills = 0, skipped = 0, blocked = 0;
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
                int setIndex = ChooseSet(origin, sets);
                FurnitureSet set = Sets[setIndex];
                LampKind kind = ChooseLamp(origin, set);
                Transform group = new GameObject($"Lamp Group {placed + 1:00} ({set.name}, {kind} lamp)").transform;
                group.SetParent(parent, false);
                group.SetPositionAndRotation(origin, facing);
                var pieces = new Transform[set.pieces.Length];
                for (int i = 0; i < set.pieces.Length; i++) {
                    Piece piece = set.pieces[i];
                    float turn = (Hash01(origin, SaltPieceBase + i) * 2f - 1f) * PieceYawJitter;
                    pieces[i] = AddPiece(group, new Piece(piece.model, piece.along, piece.yaw + turn, piece.height, piece.on));
                    if (piece.on != OnFloor)
                        StandOn(pieces[i], pieces[piece.on], piece.along, group);
                }
                Transform lampModel = AddLamp(group, kind, set, pieces, glow);
                Bounds lampBounds = MM_HotelBuilder.LocalBounds(lampModel, group);
                PropLight bulb = MM_HotelLighting.PropLightFor(ModelOf(kind));
                Vector3 bulbAt = group.TransformPoint(new Vector3(lampBounds.center.x, lampBounds.min.y + lampBounds.size.y * bulb.height, lampBounds.center.z));
                float range = bulb.range * Scale;
                if (!reach.Fits(bulbAt, range)) {
                    Object.DestroyImmediate(group.gameObject);
                    blocked++;
                    continue;
                }
                Light light = MM_HotelLighting.NewPointLight("Lamp Light", group, group.InverseTransformPoint(bulbAt), bulb.color, range, bulb.intensity * Scale * Scale);
                reach.Add(light);
                if (AddUpFill(physics, group, bulb, reach))
                    upFills++;

                // A standing lamp or a sconce stands at the group's middle and the painting keeps clear of it sideways; a
                // table lamp is on a piece, which the painting already keeps clear of.
                float lampReach = kind == LampKind.Table ? 0f : Mathf.Max(-lampBounds.min.x, lampBounds.max.x) / Scale;
                bool hasPainting = Hash01(origin, SaltPainting) < PaintingShare && TryHangPainting(physics, mansion, group, set, lampReach, paintings, materials);
                if (hasPainting)
                    painted++;
                placedGroups.Add((group, hasPainting));
                foreach (MeshRenderer renderer in group.GetComponentsInChildren<MeshRenderer>())
                    reach.Track(renderer);
                taken.Add(origin);
                sets.Add(new PlacedSet(origin, set.family, setIndex));
                placed++;
            }
            return new GroupCounts(placed, painted, upFills, skipped, blocked);
        }

        /// <summary>
        /// Apply Atmosphere's standing lamps (under <see cref="AtmosphereLampsName"/>) checked like a group: each must have
        /// unbroken, flat wall behind it close by (<see cref="LampWallClear"/>). One that fails is slid along its wall to the
        /// nearest spot that passes (<see cref="AtmosphereLampSlides"/>), with level floor under it; failing that, it is
        /// taken out (the lamp groups and fills that follow cover the room). Returns how many moved and how many went.
        /// </summary>
        static (int moved, int dropped) CheckAtmosphereLamps(Transform mansion, PhysicsScene physics) {
            Transform atmosphere = mansion.Find(AtmosphereLampsName);
            if (atmosphere == null)
                return (0, 0);
            int moved = 0, dropped = 0;
            // Only the lamps: the extra fills there are bare lights, with nothing drawn.
            var lamps = atmosphere.Cast<Transform>().Where(t => t.GetComponentInChildren<Light>() != null && t.GetComponentInChildren<MeshRenderer>() != null).ToList();
            foreach (Transform lamp in lamps) {
                Vector3 toward = -Level(lamp.forward);
                if (toward == Vector3.zero)
                    continue;
                bool corner = lamp.Cast<Transform>().Any(piece => TryFamilyOf(piece.name, out _));
                float halfWidth = (corner ? GroupHalfWidth : LampPoleHalfWidth + LampOpeningClearance) * Scale;
                // The lamp's own pieces (its pole, its corner's chairs) must not count as the wall or as something in the way.
                Collider[] own = lamp.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
                foreach (Collider collider in own)
                    collider.enabled = false;
                bool clear = LampWallClear(physics, lamp.position, toward, halfWidth);
                if (!clear) {
                    Vector3 right = Vector3.Cross(Vector3.up, toward);
                    foreach (float slide in AtmosphereLampSlides) {
                        Vector3 spot = lamp.position + right * (slide * Scale);
                        float step = MaxFloorStep * Scale;
                        if (!physics.Raycast(spot + Vector3.up * step, Vector3.down, out RaycastHit ground, 2f * step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            || ground.normal.y < FloorNormalMin || !LampWallClear(physics, ground.point, toward, halfWidth))
                            continue;
                        lamp.position = ground.point;
                        clear = true;
                        moved++;
                        break;
                    }
                }
                if (clear) {
                    foreach (Collider collider in own)
                        collider.enabled = true;
                } else {
                    Debug.Log($"[MM] Mansion: '{lamp.name}' stood in a doorway or a niche with no clear wall beside it; taken out.", atmosphere);
                    Object.DestroyImmediate(lamp.gameObject);
                    dropped++;
                }
            }
            return (moved, dropped);
        }

        /// <summary>
        /// Whether the wall behind a lamp at <paramref name="foot"/> (looking along <paramref name="toward"/> at it) is near
        /// (<see cref="AtmosphereLampWallReach"/>), unbroken (no doorway: every ray hits it) and flat (no niche or pillar:
        /// every ray hits it at about the same distance) across <paramref name="halfWidth"/> either side, at every opening height.
        /// </summary>
        static bool LampWallClear(PhysicsScene physics, Vector3 foot, Vector3 toward, float halfWidth) {
            if (!physics.Raycast(foot + Vector3.up * (OpeningProbeHeights[1] * Scale), toward, out RaycastHit back, AtmosphereLampWallReach * Scale,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            float depth = back.distance, flat = WallFlatness * Scale;
            Vector3 right = Vector3.Cross(Vector3.up, toward);
            foreach (float height in OpeningProbeHeights)
                for (int i = 0; i < OpeningProbes; i++) {
                    Vector3 from = foot + right * Mathf.Lerp(-halfWidth, halfWidth, i / (OpeningProbes - 1f)) + Vector3.up * (height * Scale);
                    if (!physics.Raycast(from, toward, out RaycastHit wall, depth + flat, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        || Mathf.Abs(wall.distance - depth) > flat)
                        return false;
                }
            return true;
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

        /// <summary>
        /// The set for a group at <paramref name="at"/>: from a hashed start, the first with no set of its family (nor
        /// itself) within <see cref="SetRepeatDistance"/>; when every one has, the one with the least near it
        /// (<see cref="FamilyClash"/>, <see cref="SetClash"/>).
        /// </summary>
        static int ChooseSet(Vector3 at, List<PlacedSet> placed) {
            float distance = SetRepeatDistance * Scale;
            int start = Mathf.FloorToInt(Hash01(at, SaltSet) * Sets.Length), best = start, bestClash = int.MaxValue;
            for (int k = 0; k < Sets.Length && bestClash > 0; k++) {
                int choice = (start + k) % Sets.Length;
                int clash = 0;
                foreach (PlacedSet other in placed)
                    if (Near(other.at, at, distance)) {
                        if (other.family == Sets[choice].family)
                            clash += FamilyClash;
                        if (other.set == choice)
                            clash += SetClash;
                    }
                if (clash < bestClash) {
                    best = choice;
                    bestClash = clash;
                }
            }
            return best;
        }

        /// <summary>The family of a placed piece named <paramref name="name"/> (see <see cref="FamilyPrefixes"/>); false for a lamp or anything else.</summary>
        static bool TryFamilyOf(string name, out SetFamily family) {
            foreach (var (prefix, kind) in FamilyPrefixes)
                if (name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) {
                    family = kind;
                    return true;
                }
            family = default;
            return false;
        }

        /// <summary>The lamp for a group: hashed among a standing lamp, a sconce and (when the set has a top for it) a table lamp.</summary>
        static LampKind ChooseLamp(Vector3 at, FurnitureSet set) {
            int kinds = set.surface == NoSurface ? (int)LampKind.Table : (int)LampKind.Table + 1;
            return (LampKind)Mathf.Min(Mathf.FloorToInt(Hash01(at, SaltLamp) * kinds), kinds - 1);
        }

        static string ModelOf(LampKind kind) => kind switch {
            LampKind.Sconce => SconceModel,
            LampKind.Table => TableLampModel,
            _ => StandingLampModel,
        };

        /// <summary>
        /// The group's lamp (see <see cref="LampKind"/>): a standing lamp at the group's middle, a sconce on the wall over
        /// it, or a table lamp in the middle of the set's <see cref="FurnitureSet.surface"/> piece (one of
        /// <paramref name="pieces"/>). KayKit's lamps glow with <paramref name="glow"/>; the lantern keeps its own look.
        /// </summary>
        static Transform AddLamp(Transform group, LampKind kind, FurnitureSet set, Transform[] pieces, Material glow) {
            Transform lamp;
            switch (kind) {
                case LampKind.Sconce:
                    return AddPiece(group, new Piece(SconceModel, 0f, 0f, SconceHeight));
                case LampKind.Table:
                    Bounds top = MM_HotelBuilder.LocalBounds(pieces[set.surface], group);
                    lamp = AddPiece(group, new Piece(TableLampModel, 0f));
                    lamp.localScale *= TableLampScale;
                    // KayKit's lamp stands on its origin, in the middle of its base.
                    lamp.localPosition = new Vector3(top.center.x, top.max.y, top.center.z);
                    break;
                default:
                    lamp = AddPiece(group, new Piece(StandingLampModel, 0f));
                    break;
            }
            if (glow != null)
                foreach (MeshRenderer renderer in lamp.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = glow;
            return lamp;
        }

        /// <summary>
        /// A soft warm light over <paramref name="group"/> (<see cref="UpFillShare"/> of its lamp <paramref name="bulb"/>),
        /// <see cref="UpFillOut"/> out from the wall and <see cref="UpFillDrop"/> under the ceiling, so the plaster above the
        /// group and the ceiling over it are lit, not only the floor round the lamp. Left out at the light limit, or where
        /// no ceiling is over the group. Returns whether it was added.
        /// </summary>
        static bool AddUpFill(PhysicsScene physics, Transform group, PropLight bulb, LightReach reach) {
            Vector3 foot = group.position + group.forward * (UpFillOut * Scale);
            if (!physics.Raycast(foot + Vector3.up * (FootprintLift * Scale), Vector3.up, out RaycastHit ceiling, MaxCeilingHeight * Scale,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            float height = Mathf.Min(ceiling.point.y - group.position.y - UpFillDrop * Scale, UpFillMaxHeight * Scale);
            if (height < MinFillHeight * Scale)
                return false;
            Vector3 at = foot + Vector3.up * height;
            float range = bulb.range * UpFillRangeScale * Scale;
            if (!reach.Fits(at, range))
                return false;
            float share = UpFillShare * (CorridorAt(physics, foot, out _, out _, out _, out _, out _) ? CorridorUpFillBoost : 1f);
            reach.Add(MM_HotelLighting.NewPointLight("Up Fill", group, group.InverseTransformPoint(at), bulb.color, range, bulb.intensity * share * Scale * Scale));
            return true;
        }

        // ---------------------------------------------------------------- paintings

        /// <summary>
        /// Hangs a painting over <paramref name="set"/>'s furniture at <see cref="PaintingHeight"/>, flush on the wall
        /// the group backs onto, if a canvas fits there: <see cref="PaintingLampClearance"/> clear sideways of a lamp
        /// that reaches <paramref name="lampReach"/> (metres) either side of the group's middle, clear of every piece of the group and of the
        /// ceiling, inside the stretch of wall <see cref="CanStand"/> checked, on wall that is flat and square under
        /// the whole frame, with nothing of the map's in the way.
        /// </summary>
        static bool TryHangPainting(PhysicsScene physics, Transform mansion, Transform group, FurnitureSet set, float lampReach,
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
            int first = Mathf.FloorToInt(Hash01(origin, SaltCanvas) * PaintingCanvases.Length);
            // The set's side of the lamp first, then the other, each with every canvas.
            for (int k = 0; k < 2 * PaintingCanvases.Length; k++) {
                Vector2 canvas = PaintingCanvases[(first + k) % PaintingCanvases.Length];
                float side = k < PaintingCanvases.Length ? Mathf.Sign(set.paintingAlong) : -Mathf.Sign(set.paintingAlong);
                float halfWidth = canvas.x * 0.5f + MM_HotelPaintings.FrameBorder, halfHeight = canvas.y * 0.5f + MM_HotelPaintings.FrameBorder;
                // Moved further out if the frame would come within the clearance of the shade.
                float alongMetres = side * Mathf.Max(Mathf.Abs(set.paintingAlong), lampReach + PaintingLampClearance + halfWidth);
                if (PaintingHeight + halfHeight + PaintingClearance > headroom || Mathf.Abs(alongMetres) + halfWidth > PaintingMaxReach)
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

        /// <summary>
        /// Stands <paramref name="top"/> on <paramref name="host"/>'s top, <paramref name="across"/> (a share of the host's
        /// width) from its middle; KayKit's small pieces stand on their origin.
        /// </summary>
        static void StandOn(Transform top, Transform host, float across, Transform group) {
            Bounds b = MM_HotelBuilder.LocalBounds(host, group);
            top.localPosition = new Vector3(b.center.x + across * b.size.x, b.max.y, b.center.z);
        }

        /// <summary>A KayKit model in a group, turned and with its back to the wall, with no collider.</summary>
        static Transform AddPiece(Transform group, Piece piece) {
            Transform model = AddModel(group, piece.model, new Vector3(piece.along * Scale, piece.height * Scale, 0f), piece.yaw);
            // Push it back until its rearmost point is just off the wall.
            Bounds bounds = MM_HotelBuilder.LocalBounds(model, group);
            model.localPosition += Vector3.forward * (WallClearance * Scale - bounds.min.z);
            return model;
        }

        /// <summary>A KayKit model ("pack/name") at <paramref name="localPosition"/> in <paramref name="parent"/>, turned <paramref name="yaw"/>, at the plan's size, with no collider or shadow.</summary>
        static Transform AddModel(Transform parent, string modelName, Vector3 localPosition, float yaw) {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(MM_HotelProps.Load(modelName), parent);
            model.name = modelName[(modelName.IndexOf('/') + 1)..];
            model.transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(0f, yaw, 0f));
            model.transform.localScale = Vector3.one * (MM_HotelProps.PackScale(modelName) * Scale);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(collider);
            bool warm = MM_HotelUpholstery.NeedsWarming(modelName);
            foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>()) {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                // The pack's royal-blue cushions read teal in the warm halls: warmed to cream.
                if (warm)
                    renderer.sharedMaterial = MM_HotelUpholstery.Warmed(MM_HotelAssets.MaterialFolder, renderer.sharedMaterial);
            }
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return model.transform;
        }

        // ---------------------------------------------------------------- hall centrepieces

        /// <summary>A hall's centrepiece: where it stands (world space), which way its rug runs (along the nearest wall), and how open the hall is round it (metres).</summary>
        readonly struct Centrepiece {
            public readonly Vector3 floor;
            public readonly Quaternion facing;
            public readonly float clearance;
            public Centrepiece(Vector3 floor, Quaternion facing, float clearance) { this.floor = floor; this.facing = facing; this.clearance = clearance; }
        }

        /// <summary>
        /// A centrepiece in the middle of each big hall, biggest first (at most <see cref="MaxCentrepieces"/>, no two within
        /// <see cref="HallSpacing"/>): a bordered rug, a table with chairs round it and things on it, and a chandelier over it
        /// with its own candlelight (left out at the light limit). A hall 30 m deep with a lamp group at each wall read as an
        /// empty box; this gives its middle something to look at and a warm light under its ceiling. A hall not quite that
        /// open (<see cref="SmallHallClearance"/>) gets the same with a smaller rug.
        /// </summary>
        static List<Centrepiece> PlaceCentrepieces(PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials,
            List<(Transform group, bool painted)> groups) {
            List<Vector3> played = ReachSamples(groups);
            var candidates = new List<(FloorSpot spot, float clearance, Quaternion facing)>();
            foreach (FloorSpot spot in spots) {
                HallMiddle(physics, spot.floor, out float clearance, out Quaternion facing);
                if (clearance >= SmallHallClearance)
                    candidates.Add((spot, clearance, facing));
            }
            var placed = new List<Centrepiece>();
            int big = 0, small = 0;
            // Biggest halls first (so every full centrepiece is placed before a small one); among equals, grid order, so a
            // rerun places the same. Whether a spot is played in is asked last: it is the costly test.
            foreach (var (spot, clearance, facing) in candidates.OrderByDescending(c => c.clearance)) {
                bool full = clearance >= HallClearance;
                if (full ? big >= MaxCentrepieces : small >= MaxSmallCentrepieces)
                    continue;
                Vector2 rug = full ? HallRugSize : SmallHallRugSize;
                float spacing = full ? HallSpacing : SmallHallSpacing;
                if (placed.Any(c => Near(c.floor, spot.floor, spacing * Scale)) || !FlatUnder(physics, spot.floor, facing, rug * 0.5f) || !IsPlayed(spot.floor, played))
                    continue;
                if (full)
                    big++;
                else
                    small++;
                Transform group = BuildCentrepiece(parent, spot, facing, rug, reach, materials, placed.Count + 1);
                foreach (MeshRenderer renderer in group.GetComponentsInChildren<MeshRenderer>())
                    reach.Track(renderer);
                placed.Add(new Centrepiece(spot.floor, facing, clearance));
            }
            return placed;
        }

        /// <summary>Up to <see cref="HallReachSamples"/> lamp groups' spots on the NavMesh, spread through the placed groups: the rooms people play in.</summary>
        static List<Vector3> ReachSamples(List<(Transform group, bool painted)> groups) {
            var samples = new List<Vector3>();
            if (groups.Count == 0)
                return samples;
            int stride = Mathf.Max(1, groups.Count / HallReachSamples);
            for (int i = 0; i < groups.Count && samples.Count < HallReachSamples; i += stride) {
                Vector3 front = groups[i].group.position + groups[i].group.forward * (GroupDepth * Scale);
                if (NavMesh.SamplePosition(front, out NavMeshHit hit, NavMeshSnap * Scale, NavMesh.AllAreas))
                    samples.Add(hit.position);
            }
            return samples;
        }

        /// <summary>
        /// Whether the NavMesh joins <paramref name="floor"/> to at least <see cref="HallReachShare"/> of the
        /// <paramref name="played"/> spots (always, with no NavMesh or no samples to judge by).
        /// </summary>
        static bool IsPlayed(Vector3 floor, List<Vector3> played) {
            if (played.Count == 0 || !NavMesh.SamplePosition(floor, out NavMeshHit start, NavMeshSnap * Scale, NavMesh.AllAreas))
                return played.Count == 0;
            var path = new NavMeshPath();
            int joined = played.Count(target => NavMesh.CalculatePath(start.position, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete);
            return joined >= played.Count * HallReachShare;
        }

        /// <summary>
        /// Whether <paramref name="floor"/> is the middle of a big hall: nothing within <see cref="HallClearance"/> in any
        /// direction, at any of the opening probe heights. <paramref name="clearance"/> is how far the nearest thing is (up
        /// to <see cref="HallProbeReach"/>), and <paramref name="facing"/> looks away from it, so the rug runs along that wall.
        /// </summary>
        static bool HallMiddle(PhysicsScene physics, Vector3 floor, out float clearance, out Quaternion facing) {
            clearance = HallProbeReach;
            Vector3 nearest = Vector3.forward;
            foreach (float height in OpeningProbeHeights) {
                Vector3 from = floor + Vector3.up * (height * Scale);
                for (int i = 0; i < WallProbeDirections; i++) {
                    Vector3 direction = Quaternion.Euler(0f, i * 360f / WallProbeDirections, 0f) * Vector3.forward;
                    if (physics.Raycast(from, direction, out RaycastHit hit, HallProbeReach * Scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && hit.distance / Scale < clearance) {
                        clearance = hit.distance / Scale;
                        nearest = hit.normal;
                    }
                }
            }
            Vector3 level = Level(nearest);
            facing = Quaternion.LookRotation(level == Vector3.zero ? Vector3.forward : level, Vector3.up);
            return clearance >= HallClearance;
        }

        /// <summary>Whether the floor under a footprint <paramref name="halfSize"/> (metres, along and across) round <paramref name="centre"/> is level: no step, stair or drop.</summary>
        static bool FlatUnder(PhysicsScene physics, Vector3 centre, Quaternion facing, Vector2 halfSize) {
            float step = MaxFloorStep * Scale;
            foreach (float along in new[] { -halfSize.x, halfSize.x })
            foreach (float across in new[] { -halfSize.y, halfSize.y }) {
                Vector3 corner = centre + facing * new Vector3(along, 0f, across) * Scale;
                if (!physics.Raycast(corner + Vector3.up * step, Vector3.down, out RaycastHit ground, 2f * step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || ground.normal.y < FloorNormalMin)
                    return false;
            }
            return true;
        }

        /// <summary>One centrepiece (see <see cref="PlaceCentrepieces"/>) at <paramref name="spot"/>, its rug running along <paramref name="facing"/>'s right.</summary>
        static Transform BuildCentrepiece(Transform parent, FloorSpot spot, Quaternion facing, Vector2 rugSize, LightReach reach, MM_HotelMaterials materials, int number) {
            Transform group = new GameObject($"Centrepiece {number:00}").transform;
            group.SetParent(parent, false);
            group.SetPositionAndRotation(spot.floor, facing);
            // The rug: its border, with the field laid just above it, inset by the border's width.
            FlatBox("Rug Border", group, rugSize, HallRugBorderThickness, Finish.RugBorder, materials);
            FlatBox("Rug", group, rugSize - Vector2.one * (2f * HallRugBorder), HallRugFieldThickness, Finish.RugField, materials);
            Vector3 fringe = new(HallRugFringeLength, HallRugFringeThickness, rugSize.y - 2f * HallRugFringeInset);
            Material fringeMaterial = materials.For(Finish.RugFringe, fringe);
            foreach (float end in new[] { -1f, 1f })
                Block("Rug Fringe", group, new Vector3(end * (rugSize.x + HallRugFringeLength) * 0.5f, HallRugFringeThickness * 0.5f, 0f) * Scale, Quaternion.identity,
                    fringe, fringeMaterial);
            // The table, a chair at each side facing it (KayKit's chairs face +z), and what stands on it.
            Transform table = AddModel(group, HallTableModel, Vector3.zero, 0f);
            foreach (var (at, yaw) in new[] {
                         (new Vector2(0f, -HallChairOutAcross), 0f), (new Vector2(0f, HallChairOutAcross), 180f),
                         (new Vector2(-HallChairOutAlong, 0f), 90f), (new Vector2(HallChairOutAlong, 0f), -90f),
                     })
                AddModel(group, HallChairModel, new Vector3(at.x, 0f, at.y) * Scale, yaw + (Hash01(spot.floor, SaltPieceBase + (int)yaw) * 2f - 1f) * PieceYawJitter);
            Bounds top = MM_HotelBuilder.LocalBounds(table, group);
            foreach (var (model, at) in HallTableTop)
                AddModel(group, model, new Vector3(top.center.x + at.x * Scale, top.max.y, top.center.z + at.y * Scale), 0f);
            HangChandelier(group, spot, reach, materials);
            return group;
        }

        /// <summary>
        /// The centrepiece's chandelier (<see cref="MM_Chandelier"/>) from the ceiling over <paramref name="spot"/>, its bowl at
        /// <see cref="ChandelierBottom"/> where the ceiling allows; none under a ceiling too low for a head to pass under it.
        /// </summary>
        static void HangChandelier(Transform group, FloorSpot spot, LightReach reach, MM_HotelMaterials materials) {
            float height = (spot.ceiling - spot.floor.y) / Scale;
            float drop = Mathf.Max(MinChandelierDrop, height - ChandelierBottom - MM_Chandelier.Height(0f));
            if (height - MM_Chandelier.Height(drop) < MinChandelierBottom)
                return;
            Vector3 bowl = MM_Chandelier.Hang(group, Vector3.up * (spot.ceiling - spot.floor.y), drop, Scale, materials);
            Vector3 at = group.TransformPoint(bowl);
            if (!reach.Fits(at, ChandelierRange * Scale))
                return;
            reach.Add(MM_HotelLighting.NewPointLight("Chandelier Light", group, bowl, ChandelierColor, ChandelierRange * Scale, ChandelierIntensity * Scale * Scale));
        }

        /// <summary>A flat box on the floor (metres: its size along and across, and its thickness), with no collider or shadow.</summary>
        static void FlatBox(string name, Transform parent, Vector2 size, float thickness, Finish finish, MM_HotelMaterials materials) {
            Vector3 metres = new(size.x, thickness, size.y);
            Block(name, parent, Vector3.up * (thickness * 0.5f * Scale), Quaternion.identity, metres, materials.For(finish, metres));
        }

        /// <summary>A box (<paramref name="metres"/> big, placed in <paramref name="parent"/>'s space), with no collider or shadow.</summary>
        static void Block(string name, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 metres, Material material) {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            box.transform.localScale = metres * Scale;
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic);
        }

        static Vector3 Level(Vector3 v) {
            Vector3 level = new(v.x, 0f, v.z);
            return level.sqrMagnitude > 1e-6f ? level.normalized : Vector3.zero;
        }

        // ---------------------------------------------------------------- corridors

        /// <summary>What <see cref="PlaceCorridors"/> did: stretches dressed, paintings hung, runners laid and end-wall gaps covered.</summary>
        readonly struct CorridorCounts {
            public readonly int corridors, paintings, runners, endCovers;
            public CorridorCounts(int corridors, int paintings, int runners, int endCovers) {
                this.corridors = corridors; this.paintings = paintings; this.runners = runners; this.endCovers = endCovers;
            }
        }

        /// <summary>
        /// Dresses the long corridors (at most <see cref="MaxCorridors"/> stretches, <see cref="CorridorSpacing"/> apart), which
        /// read as bare tubes: a runner down the middle, <see cref="CorridorPaintingsPerWall"/> paintings on each side wall
        /// where the wall is flat and free, and a picture on each end wall, hung over the gap high in it when it has one.
        /// </summary>
        static CorridorCounts PlaceCorridors(Transform mansion, PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach,
            MM_HotelMaterials materials, List<(Transform group, bool painted)> groups, List<(Vector3 at, MM_HotelPaintings.Scene scene)> paintings,
            List<Centrepiece> centrepieces) {
            List<Vector3> played = ReachSamples(groups);
            var seeds = new List<Vector3>();
            int hung = 0, runners = 0, covers = 0;
            foreach (FloorSpot spot in spots) {
                if (seeds.Count >= MaxCorridors)
                    break;
                if (seeds.Any(seed => Near(seed, spot.floor, CorridorSpacing * Scale)) || centrepieces.Any(c => Near(c.floor, spot.floor, CorridorSpacing * Scale))
                    || !IsPlayed(spot.floor, played))
                    continue;
                if (!CorridorAt(physics, spot.floor, out Vector3 axis, out float width, out float back, out float ahead, out float lateral))
                    continue;
                seeds.Add(spot.floor);
                Vector3 across = Vector3.Cross(Vector3.up, axis);
                Transform corridor = Group($"Corridor {seeds.Count:00}", parent);
                // Local x runs along the corridor, local z across it.
                corridor.SetPositionAndRotation(spot.floor + across * lateral, Quaternion.LookRotation(Vector3.Cross(axis, Vector3.up)));
                float headroom = (spot.ceiling - spot.floor.y) / Scale;
                float middle = LayRunner(physics, corridor, width, back, ahead, materials, ref runners);
                for (int i = 0; i < CorridorPaintingsPerWall; i++) {
                    float along = Mathf.Clamp(middle + (i - (CorridorPaintingsPerWall - 1) * 0.5f) * CorridorPaintingGap * Scale, -back, ahead);
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector3 from = corridor.TransformPoint(new Vector3(along, CorridorPaintingHeight * Scale, 0f));
                        Vector3 toward = corridor.forward * side;
                        if (!physics.Raycast(from, toward, out RaycastHit wall, width, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            || Vector3.Dot(wall.normal, -toward) < CorridorWallSquare)
                            continue;
                        Vector3 foot = new(wall.point.x, spot.floor.y, wall.point.z);
                        if (TryHangOnWall(physics, mansion, corridor, foot, -toward, CorridorCanvas, CorridorPaintingHeight, headroom, true, groups, paintings, materials))
                            hung++;
                    }
                }
                foreach (float end in new[] { -1f, 1f }) {
                    float distance = end > 0f ? ahead : back;
                    if (DressEndWall(physics, mansion, corridor, axis * end, distance, width, headroom, groups, paintings, materials, out bool covered)) {
                        hung++;
                        if (covered)
                            covers++;
                    }
                }
                foreach (MeshRenderer renderer in corridor.GetComponentsInChildren<MeshRenderer>())
                    reach.Track(renderer);
            }
            return new CorridorCounts(seeds.Count, hung, runners, covers);
        }

        /// <summary>
        /// Whether <paramref name="floor"/> is in a corridor (<see cref="CorridorMaxWidth"/>, <see cref="CorridorMinLength"/>),
        /// probed along the world's axes at painting height: <paramref name="axis"/> runs along it, <paramref name="width"/>
        /// is wall to wall, <paramref name="back"/> and <paramref name="ahead"/> how far it runs each way (world units, the
        /// probe's reach where it stays open), and <paramref name="lateral"/> how far its middle is to the axis's right.
        /// </summary>
        static bool CorridorAt(PhysicsScene physics, Vector3 floor, out Vector3 axis, out float width, out float back, out float ahead, out float lateral) {
            Vector3 from = floor + Vector3.up * (CorridorPaintingHeight * Scale);
            float reach = CorridorProbeReach * Scale;
            float Distance(Vector3 direction) =>
                physics.Raycast(from, direction, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : reach;
            float east = Distance(Vector3.right), west = Distance(Vector3.left), north = Distance(Vector3.forward), south = Distance(Vector3.back);
            float maxWidth = CorridorMaxWidth * Scale, minLength = CorridorMinLength * Scale;
            if (east + west <= maxWidth && north + south >= minLength) {
                // Along +z the axis's right (up x z) is +x.
                axis = Vector3.forward; width = east + west; ahead = north; back = south; lateral = (east - west) * 0.5f;
                return true;
            }
            if (north + south <= maxWidth && east + west >= minLength) {
                // Along +x the axis's right (up x x) is -z.
                axis = Vector3.right; width = north + south; ahead = east; back = west; lateral = (south - north) * 0.5f;
                return true;
            }
            axis = default; width = back = ahead = lateral = 0f;
            return false;
        }

        /// <summary>
        /// The runner (<see cref="RunnerWidth"/>) down <paramref name="corridor"/>, as long as the run allows up to
        /// <see cref="RunnerMaxLength"/> and centred on the stretch where it can be, on flat floor only. Returns the middle
        /// of the stretch it covers (along the corridor, world units), where the side paintings centre.
        /// </summary>
        static float LayRunner(PhysicsScene physics, Transform corridor, float width, float back, float ahead, MM_HotelMaterials materials, ref int runners) {
            float endGap = RunnerEndGap * Scale;
            float length = Mathf.Min(RunnerMaxLength * Scale, back + ahead - 2f * endGap);
            float runnerWidth = Mathf.Min(RunnerWidth * Scale, width - 2f * RunnerSideGap * Scale);
            if (length <= 0f || runnerWidth <= 0f)
                return 0f;
            float middle = Mathf.Clamp(0f, -back + endGap + length * 0.5f, ahead - endGap - length * 0.5f);
            Transform runner = Group("Runner", corridor);
            runner.localPosition = new Vector3(middle, 0f, 0f);
            Vector2 metres = new Vector2(length, runnerWidth) / Scale;
            if (!FlatUnder(physics, runner.position, corridor.rotation, metres * 0.5f)) {
                Object.DestroyImmediate(runner.gameObject);
                return middle;
            }
            FlatBox("Runner Border", runner, metres, HallRugBorderThickness, Finish.RugField, materials);
            FlatBox("Runner", runner, metres - Vector2.one * (2f * RunnerBorder), HallRugFieldThickness, Finish.Runner, materials);
            runners++;
            return middle;
        }

        /// <summary>
        /// A picture on the corridor's end wall <paramref name="distance"/> away along <paramref name="toward"/>: over the gap
        /// high in it when it has one (<see cref="EndHoleMinHeight"/>; a doorway is left alone), otherwise a picture
        /// (<see cref="EndPictureCanvas"/>) at <see cref="CorridorPaintingHeight"/>. <paramref name="covered"/> says it hid a gap.
        /// </summary>
        static bool DressEndWall(PhysicsScene physics, Transform mansion, Transform corridor, Vector3 toward, float distance, float width, float headroom,
            List<(Transform group, bool painted)> groups, List<(Vector3 at, MM_HotelPaintings.Scene scene)> paintings, MM_HotelMaterials materials, out bool covered) {
            covered = false;
            float probeBack = EndProbeBack * Scale, probeLength = probeBack + EndHoleDepth * Scale * 2f;
            if (distance <= probeBack || distance >= CorridorProbeReach * Scale)
                return false;
            Vector3 across = Vector3.Cross(Vector3.up, toward);
            Vector3 probeFoot = corridor.position + toward * (distance - probeBack);
            bool Hit(float sideways, float up, out float hitDistance) {
                bool hit = physics.Raycast(probeFoot + across * sideways + Vector3.up * up, toward, out RaycastHit wall, probeLength,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                hitDistance = hit ? wall.distance : probeLength;
                return hit && Vector3.Dot(wall.normal, -toward) >= CorridorWallSquare;
            }
            if (!Hit(0f, CorridorPaintingHeight * Scale, out float wallDistance))
                return false;
            float step = EndProbeStep * Scale, holeDepth = EndHoleDepth * Scale;
            float minSide = float.PositiveInfinity, maxSide = float.NegativeInfinity, minHeight = float.PositiveInfinity, maxHeight = float.NegativeInfinity;
            for (float height = EndHoleMinHeight * Scale; height < (headroom - EndProbeStep) * Scale; height += step)
            for (float side = -width * 0.5f + step; side < width * 0.5f - step * 0.5f; side += step) {
                Hit(side, height, out float d);
                if (d <= wallDistance + holeDepth)
                    continue;
                minSide = Mathf.Min(minSide, side); maxSide = Mathf.Max(maxSide, side);
                minHeight = Mathf.Min(minHeight, height); maxHeight = Mathf.Max(maxHeight, height);
            }
            Vector3 wallFoot = probeFoot + toward * wallDistance;
            if (minSide > maxSide)
                return TryHangOnWall(physics, mansion, corridor, wallFoot, -toward, EndPictureCanvas, CorridorPaintingHeight, headroom, true, groups, paintings, materials);
            // Open under the gap too: a doorway, not a hole.
            float middleSide = (minSide + maxSide) * 0.5f;
            Hit(middleSide, minHeight - step, out float below);
            if (below > wallDistance + holeDepth)
                return false;
            float pad = (EndCoverMargin + EndProbeStep * 0.5f) * 2f;
            Vector2 canvas = new((maxSide - minSide) / Scale + pad, (maxHeight - minHeight) / Scale + pad);
            if (canvas.x > EndCoverMaxCanvas.x || canvas.y > EndCoverMaxCanvas.y)
                return false;
            float centreHeight = (minHeight + maxHeight) * 0.5f / Scale;
            covered = TryHangOnWall(physics, mansion, corridor, wallFoot + across * middleSide, -toward, canvas, centreHeight, headroom, false, groups, paintings, materials);
            return covered;
        }

        /// <summary>
        /// Hangs a painting with its back to the wall whose foot is <paramref name="foot"/> (world space), facing
        /// <paramref name="outward"/>, its canvas centred <paramref name="centreHeight"/> metres up: if it clears the ceiling,
        /// keeps <see cref="CorridorPaintingKeepClear"/> from the paintings and lamp groups there, has nothing of the map's in
        /// the way and (when <paramref name="flush"/>) the wall under it is flat (<see cref="FlushWall"/>). Over a gap the
        /// wall is not flat by definition, so a cover is hung at the wall's plane instead.
        /// </summary>
        static bool TryHangOnWall(PhysicsScene physics, Transform mansion, Transform parent, Vector3 foot, Vector3 outward, Vector2 canvas, float centreHeight,
            float headroom, bool flush, List<(Transform group, bool painted)> groups, List<(Vector3 at, MM_HotelPaintings.Scene scene)> paintings, MM_HotelMaterials materials) {
            float halfWidth = canvas.x * 0.5f + MM_HotelPaintings.FrameBorder, halfHeight = canvas.y * 0.5f + MM_HotelPaintings.FrameBorder;
            if (centreHeight + halfHeight + PaintingClearance > headroom)
                return false;
            float keepClear = CorridorPaintingKeepClear * Scale;
            if (paintings.Any(p => Near(p.at, foot, keepClear)) || groups.Any(g => g.group != null && Near(g.group.position, foot, keepClear)))
                return false;
            Transform frame = new GameObject("Corridor Painting").transform;
            frame.SetParent(parent, false);
            frame.SetPositionAndRotation(foot, Quaternion.LookRotation(Level(outward)));
            float centreY = centreHeight * Scale, wallZ = 0f;
            if (flush && !FlushWall(physics, mansion, frame, 0f, centreY, halfWidth * Scale, halfHeight * Scale, out wallZ)) {
                Object.DestroyImmediate(frame.gameObject);
                return false;
            }
            Vector3 frameCentre = frame.TransformPoint(new Vector3(0f, centreY, wallZ + (PaintingOverlapInset + MM_HotelPaintings.FrameDepth) * 0.5f * Scale));
            Vector3 frameHalf = new Vector3(halfWidth, halfHeight, (MM_HotelPaintings.FrameDepth - PaintingOverlapInset) * 0.5f) * Scale;
            if (physics.OverlapBox(frameCentre, frameHalf, FootprintHits, frame.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) > 0) {
                Object.DestroyImmediate(frame.gameObject);
                return false;
            }
            MM_HotelPaintings.Scene scene = MM_HotelPaintings.All[Pick(foot, SaltCorridorScene, MM_HotelPaintings.All.Length,
                i => paintings.Any(h => h.scene == MM_HotelPaintings.All[i] && Near(h.at, foot, PaintingRepeatDistance * Scale)))];
            MM_HotelPaintings.Hang(materials, scene, canvas, Hash01(foot, SaltCorridorMirror) < 0.5f, frame, new Vector3(0f, centreY, wallZ), 0f, Scale);
            paintings.Add((foot, scene));
            return true;
        }

        // ---------------------------------------------------------------- skirting and picture rail

        /// <summary>A straight run of trim along one wall: the wall's level normal and plane offset, the floor it stands on (world), and where it starts and ends along the wall.</summary>
        readonly struct TrimRun {
            public readonly Vector3 normal;
            public readonly float offset, floorY, from, to;
            public TrimRun(Vector3 normal, float offset, float floorY, float from, float to) {
                this.normal = normal; this.offset = offset; this.floorY = floorY; this.from = from; this.to = to;
            }
            /// <summary>Along the wall to the right of someone facing it (as the plaster's UVs run).</summary>
            public Vector3 Across => Vector3.Cross(normal, Vector3.up).normalized;
        }

        /// <summary>
        /// A skirting board along the foot of every wall and a picture rail near its top (<see cref="SkirtingHeight"/>,
        /// <see cref="PictureRailHeight"/>), as the hotel's rooms have: the bare plaster ran straight into the floor and the
        /// ceiling. Each run is traced along its wall from where a floor spot's probe met it, on the floor at the wall's own
        /// foot, and stops at a doorway, a corner, a step or a ramp in the floor or anything standing against the wall; runs
        /// on one wall are then merged (<see cref="MergeRuns"/>), so a wall gets one straight board, not staggered stubs. Cut
        /// into pieces no longer than a surface tile, for the per-object light limit, and counted with the lights already placed. Returns how many pieces.
        /// </summary>
        static int PlaceTrim(Transform mansion, PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials) {
            int pieces = 0;
            foreach (var (name, traceHeight, centreHeight, height, depth) in new[] {
                         ("Skirting", SkirtingTraceHeight, SkirtingHeight * 0.5f, SkirtingHeight, SkirtingDepth),
                         ("Picture Rail", PictureRailHeight, PictureRailHeight, PictureRailThickness, PictureRailDepth),
                     })
            foreach (TrimRun run in TraceTrim(mansion, physics, spots, traceHeight)) {
                Vector3 across = run.Across;
                Quaternion turn = Quaternion.LookRotation(run.normal, Vector3.up);
                float length = run.to - run.from;
                int count = Mathf.Max(1, Mathf.CeilToInt(length / (SurfaceTile * Scale) - 0.01f));
                float step = length / count;
                for (int i = 0; i < count; i++) {
                    float mid = run.from + step * (i + 0.5f);
                    Vector3 at = run.normal * (run.offset + depth * 0.5f * Scale) + across * mid + Vector3.up * (run.floorY + centreHeight * Scale);
                    Vector3 metres = new(step / Scale, height, depth);
                    Block(name, parent, parent.InverseTransformPoint(at), Quaternion.Inverse(parent.rotation) * turn, metres, materials.For(TrimFinish, metres));
                    pieces++;
                }
            }
            foreach (MeshRenderer renderer in parent.GetComponentsInChildren<MeshRenderer>())
                reach.Track(renderer);
            return pieces;
        }

        /// <summary>
        /// Every run of wall at <paramref name="height"/> (metres over its floor) that a floor spot's probe meets, each
        /// traced once from the floor at the wall's foot (<see cref="TrimFloor"/>; none where that floor is a stair or a
        /// ramp), then merged.
        /// </summary>
        static List<TrimRun> TraceTrim(Transform mansion, PhysicsScene physics, List<FloorSpot> spots, float height) {
            var runs = new List<TrimRun>();
            float reachOut = ProbeSpacing * Scale, keyOffset = TrimSameWall * Scale, keyFloor = TrimMaxFloorStep * Scale, probeOut = TrimProbeOut * Scale;
            foreach (FloorSpot spot in spots) {
                Vector3 eye = spot.floor + Vector3.up * (height * Scale);
                for (int i = 0; i < WallProbeDirections; i++) {
                    Vector3 direction = Quaternion.Euler(0f, i * 360f / WallProbeDirections, 0f) * Vector3.forward;
                    if (!physics.Raycast(eye, direction, out RaycastHit hit, reachOut, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !IsTrimWall(hit, mansion))
                        continue;
                    Vector3 normal = Level(hit.normal);
                    // The run stands on the floor at this wall's foot, not on the probing spot's (which may be a step away).
                    if (!TrimFloor(physics, hit.point + normal * probeOut, spot.floor.y, out float floorY))
                        continue;
                    float offset = Vector3.Dot(normal, hit.point);
                    var start = new TrimRun(normal, offset, floorY, 0f, 0f);
                    float along = Vector3.Dot(start.Across, hit.point);
                    // A wall already traced from another spot.
                    if (runs.Any(r => SameWall(r, normal, offset, floorY, keyOffset, keyFloor) && along >= r.from - keyOffset && along <= r.to + keyOffset))
                        continue;
                    float from = TraceEnd(mansion, physics, start, height, along, -1f), to = TraceEnd(mansion, physics, start, height, along, 1f);
                    if (to - from >= MinTrimRun * Scale)
                        runs.Add(new TrimRun(normal, offset, floorY, from, to));
                }
            }
            return MergeRuns(runs);
        }

        /// <summary>Whether <paramref name="run"/> is on the wall with this normal and plane offset, at this floor (within the tolerances, world units).</summary>
        static bool SameWall(TrimRun run, Vector3 normal, float offset, float floorY, float offsetTolerance, float floorTolerance) =>
            Vector3.Dot(run.normal, normal) >= TrimWallSquare && Mathf.Abs(run.offset - offset) <= offsetTolerance && Mathf.Abs(run.floorY - floorY) <= floorTolerance;

        /// <summary>
        /// Joins runs on one wall (same normal and plane, same floor) that overlap or meet within <see cref="TrimMergeGap"/>,
        /// so a wall traced from several spots gets one straight board at one height. The first run of each wall sets its plane.
        /// </summary>
        static List<TrimRun> MergeRuns(List<TrimRun> runs) {
            float keyOffset = TrimSameWall * Scale, keyFloor = TrimMaxFloorStep * Scale, gap = TrimMergeGap * Scale;
            var merged = new List<TrimRun>();
            foreach (TrimRun run in runs.OrderBy(r => r.from)) {
                int into = merged.FindIndex(m => SameWall(m, run.normal, run.offset, run.floorY, keyOffset, keyFloor) && run.from <= m.to + gap && run.to >= m.from - gap);
                if (into < 0) {
                    merged.Add(run);
                    continue;
                }
                TrimRun joined = merged[into];
                merged[into] = new TrimRun(joined.normal, joined.offset, joined.floorY, Mathf.Min(joined.from, run.from), Mathf.Max(joined.to, run.to));
            }
            return merged;
        }

        /// <summary>
        /// The floor under <paramref name="at"/> near <paramref name="nearY"/> (within <see cref="MaxFloorStep"/>):
        /// false when there is none, or it is not level enough for trim (<see cref="TrimFloorLevel"/>: a ramp or a stair's nosing).
        /// </summary>
        static bool TrimFloor(PhysicsScene physics, Vector3 at, float nearY, out float floorY) {
            floorY = nearY;
            float lift = MaxFloorStep * Scale;
            if (!physics.Raycast(new Vector3(at.x, nearY + lift, at.z), Vector3.down, out RaycastHit ground, 2f * lift, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || ground.normal.y < TrimFloorLevel)
                return false;
            floorY = ground.point.y;
            return true;
        }

        /// <summary>
        /// How far along its wall a run from <paramref name="along"/> goes in <paramref name="direction"/> (+1 or -1): in
        /// steps of <see cref="TrimStep"/> while the wall stays flush and the floor level under it and nothing stands in the
        /// way, then to within <see cref="TrimEdgeIterations"/> halvings of where it stops.
        /// </summary>
        static float TraceEnd(Transform mansion, PhysicsScene physics, TrimRun wall, float height, float along, float direction) {
            float step = TrimStep * Scale, good = along;
            for (float k = 1f; k * TrimStep <= MaxTrimRun; k++) {
                float next = along + direction * k * step;
                if (!TrimFits(mansion, physics, wall, height, good, next)) {
                    float bad = next;
                    for (int i = 0; i < TrimEdgeIterations; i++) {
                        float mid = (good + bad) * 0.5f;
                        if (TrimFits(mansion, physics, wall, height, good, mid))
                            good = mid;
                        else
                            bad = mid;
                    }
                    return good;
                }
                good = next;
            }
            return good;
        }

        /// <summary>Whether a run that is good at <paramref name="from"/> carries on to <paramref name="to"/> (see <see cref="TraceEnd"/>).</summary>
        static bool TrimFits(Transform mansion, PhysicsScene physics, TrimRun wall, float height, float from, float to) {
            float probeOut = TrimProbeOut * Scale, tolerance = TrimPlaneTolerance * Scale;
            Vector3 Origin(float along) => wall.normal * (wall.offset + probeOut) + wall.Across * along + Vector3.up * (wall.floorY + height * Scale);
            Vector3 a = Origin(from), b = Origin(to);
            // Nothing in the way along the wall (a corner's other wall, a pillar, the map's furniture).
            if (physics.Raycast(a, b - a, (b - a).magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            // The wall is there, flush with the run's (not a doorway, a niche or another wall).
            if (!physics.Raycast(b, -wall.normal, out RaycastHit hit, probeOut + tolerance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || !IsTrimWall(hit, mansion) || Mathf.Abs(hit.distance - probeOut) > tolerance || Vector3.Dot(Level(hit.normal), wall.normal) < TrimWallSquare)
                return false;
            // The floor in front of it is the run's, level and within a hair of its height (no step, stair or ramp).
            return TrimFloor(physics, b, wall.floorY, out float floorY) && Mathf.Abs(floorY - wall.floorY) <= TrimMaxFloorStep * Scale;
        }

        /// <summary>A hit on an upright face of the mansion's own walls (not its furniture: a collider drawn in no structural material).</summary>
        static bool IsTrimWall(RaycastHit hit, Transform mansion) =>
            Mathf.Abs(hit.normal.y) <= WallNormalMaxY && hit.collider.transform.IsChildOf(mansion)
            && (!hit.collider.TryGetComponent(out MeshRenderer renderer) || renderer.sharedMaterials.Any(IsStructural));

        // ---------------------------------------------------------------- the vote picture

        /// <summary>
        /// Frames the mansion's vote picture (<see cref="MM_MapPreviews"/>) on what this pass furnished: from behind a hall's
        /// centrepiece, at a player's eye height, looking over its table to the nearest lamp group (a painted one first), so
        /// the card shows a lit, furnished room rather than a hall's black depths; failing that, a lamp group seen from across
        /// its room. Every sight line must be clear. Leaves the view as it was when nothing frames well; says which it did.
        /// </summary>
        static string FramePreview(Transform mansion, PhysicsScene physics, List<Centrepiece> centrepieces, List<(Transform group, bool painted)> groups) {
            Vector3 eye = Vector3.up * (PreviewEye * Scale), aim = Vector3.up * (PreviewAimHeight * Scale);
            foreach (Centrepiece c in centrepieces) {
                var near = groups.Where(g => Near(g.group.position, c.floor, PreviewGroupReach * Scale))
                    .OrderByDescending(g => g.painted).ThenBy(g => (g.group.position - c.floor).sqrMagnitude);
                foreach (var (group, _) in near) {
                    Vector3 toward = Level(group.position - c.floor);
                    if (toward == Vector3.zero)
                        continue;
                    Vector3 from = c.floor - toward * (PreviewBack * Scale) + eye;
                    Vector3 at = Vector3.Lerp(c.floor, group.position, PreviewAimShare) + aim;
                    if (Clear(physics, c.floor + eye, from) && Clear(physics, from, at) && Clear(physics, from, group.position + group.forward * (GroupDepth * Scale) + aim)) {
                        MM_MapPreviews.PlaceView(mansion, mansion.InverseTransformPoint(from), mansion.InverseTransformPoint(at));
                        return $"over a hall's centrepiece to {group.name}";
                    }
                }
            }
            foreach (var (group, _) in groups.OrderByDescending(g => g.painted)) {
                Vector3 front = group.position + group.forward * (GroupDepth * Scale) + eye;
                Vector3 from = group.position + group.forward * (PreviewGroupBack * Scale) + group.right * (PreviewGroupSide * Scale) + eye;
                Vector3 at = group.position + aim;
                if (Clear(physics, front, from) && Clear(physics, from, group.position + group.forward * (GroupDepth * Scale) + aim)) {
                    MM_MapPreviews.PlaceView(mansion, mansion.InverseTransformPoint(from), mansion.InverseTransformPoint(at));
                    return $"on {group.name}";
                }
            }
            Debug.LogWarning("[MM] Mansion: no furnished spot with a clear view for the vote picture; its view is left where it was.");
            return "left where it was";
        }

        /// <summary>Whether nothing stands between <paramref name="a"/> and <paramref name="b"/>.</summary>
        static bool Clear(PhysicsScene physics, Vector3 a, Vector3 b) =>
            !physics.Raycast(a, b - a, (b - a).magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        // ---------------------------------------------------------------- ceiling fills

        /// <summary>
        /// A warm fill over every probed spot still dark, at least <see cref="FillSpacing"/> apart, each under a flush
        /// fixture on the ceiling straight over it (in a tall hall the fill hangs lower, but its light still has a source).
        /// A fill whose fixture would cut into a pillar or a wall (<see cref="FixtureClear"/>) is left out, light and all.
        /// </summary>
        static int PlaceFills(PhysicsScene physics, List<FloorSpot> spots, Transform parent, LightReach reach, MM_HotelMaterials materials, out int blocked) {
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
                if (!FixtureClear(physics, at, spot.ceiling)) {
                    blocked++;
                    continue;
                }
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

        /// <summary>
        /// Whether a fixture on the ceiling (at <paramref name="ceiling"/>) straight over <paramref name="at"/> keeps
        /// <see cref="FixtureClearance"/> past its rim clear of everything (a pillar, its capital, a beam or a wall meeting
        /// the ceiling): a box that far past the rim on every side, filling the band <see cref="FixtureCheckDepth"/> deep
        /// just under the ceiling, must touch nothing. Against the obstacle's own bounds, so a wide capital counts in full.
        /// </summary>
        static bool FixtureClear(PhysicsScene physics, Vector3 at, float ceiling) {
            float reach = (MM_HotelLighting.FixtureRimDiameter * 0.5f + FixtureClearance) * Scale;
            float top = ceiling - FixtureCeilingGap * Scale, bottom = ceiling - FixtureCheckDepth * Scale;
            Vector3 centre = new(at.x, (top + bottom) * 0.5f, at.z);
            Vector3 half = new(reach, (top - bottom) * 0.5f, reach);
            return physics.OverlapBox(centre, half, FootprintHits, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) == 0;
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
