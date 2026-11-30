using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Universes.UniverseData.murder_mystery.Editor.Hotel.MM_HotelPaintings;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>The furniture, lamps and garden of Hotel Aurora (see <see cref="MM_HotelPlan"/>).</summary>
    public static partial class MM_HotelPlan {
        // Declared before Props: static fields are set up in order, and Props is built from these.
        /// <summary>The guest rooms' door x along the corridor (room centres).</summary>
        static readonly float[] GuestRoomCentres = { 5.6f, 16.8f, 28f, 39.2f, 50.4f };
        /// <summary>Front-wall lanterns: between the windows (x 4, 11, 21, 35, 45, 52) and either side of the arch (x 28).</summary>
        static readonly float[] FrontSconces = { 7.5f, 16f, 24.5f, 31.5f, 40f, 48.5f };
        const float SconceHeight = 2.2f, SconceOut = 0.35f;
        /// <summary>The side paths' lantern posts stand this far in from the garden wall's centre line.</summary>
        const float SidePathLampIn = 1.4f;
        /// <summary>
        /// The drive's lantern posts: either side of the turning circle (clear of the parked cars), at the door end
        /// and the gate end. Lanterns light less far than the old street lamps, so they stand closer to the drive.
        /// </summary>
        static readonly float[] DriveLanternXs = { 17.5f, 38.5f }, DriveLanternZs = { -3f, -15f };
        /// <summary>Every guest room is this wide: the dividing walls sit half of it either side of a centre.</summary>
        const float GuestRoomWidth = 11.2f;
        /// <summary>How many guest rooms there are, side by side from x 0 (<see cref="GuestRoomCentres"/>).</summary>
        const int GuestRoomCount = 5;
        /// <summary>The wall between the corridor and the guest rooms, and the rooms' back (outside) wall, as plan z.</summary>
        const float CorridorNorthWall = 34f, GuestRoomBackWall = 42f;
        /// <summary>Each bed sits this far west of its room's centre, headboard to the back wall at <see cref="BedZ"/>.</summary>
        const float BedOffset = 2.6f, BedZ = 39.6f;
        /// <summary>A guest room's rug lies this far in front of the bed's middle.</summary>
        const float BedRugOut = 3f;
        /// <summary>The nightstands stand this far either side of the bed, against the back wall at <see cref="NightstandZ"/>.</summary>
        const float NightstandGap = 2.4f, NightstandZ = 41.4f, TableLampHeight = 0.8f;

        /// <summary>Canvas sizes, in plan metres: a corridor landscape between doors, a wider one over each bed.</summary>
        static readonly Vector2 CorridorCanvas = new(1.2f, 0.85f), BedCanvas = new(1.5f, 0.95f);
        /// <summary>Canvas centre heights: eye level in the corridor, above the headboard in the rooms.</summary>
        const float CorridorPaintingHeight = 1.7f, BedPaintingHeight = 1.9f;
        /// <summary>The public rooms' paintings: canvas size and centre height (over the band stage, this far above its top).</summary>
        static readonly Vector2 PublicCanvas = new(1.4f, 0.95f), StageCanvas = new(1.8f, 1.15f);
        const float PublicPaintingHeight = 1.8f, StageTop = 0.6f;
        /// <summary>How far an interior wall's and an outside wall's inner faces are from their centre lines.</summary>
        const float InteriorFace = InteriorThickness * 0.5f, ExteriorFace = ExteriorThickness * 0.5f;
        /// <summary>Yaws that turn a painting (or a lantern post's arm) to face north (+z), south, east (+x) or west.</summary>
        const float FacesNorth = 0f, FacesSouth = 180f, FacesEast = 90f, FacesWest = -90f;

        // ---- which scene hangs where. A scene hangs in one room only (CheckPaintings holds the plan to that), so a guest
        // walking through the hotel never meets the same picture twice. The five guest rooms, copies of one room, are the
        // one exception: they share a print, as a hotel's rooms do, and it hangs nowhere else.
        /// <summary>The corridor's one painting, on the wall between rooms 102 and 103 (index into <see cref="CorridorPaintingXs"/>); the other walls keep a plant.</summary>
        const int CorridorPaintingWall = 1;
        const Scene CorridorScene = Scene.AutumnWood;
        /// <summary>The print over each guest room's bed, 101 to 105, every second one reversed.</summary>
        const Scene GuestRoomScene = Scene.MoonlitLake;

        /// <summary>
        /// The public rooms' paintings, on walls clear of doors, arches, windows and lamps (plan x, z of the canvas
        /// centre on the wall's face, the way it faces, and its scene): two in the lounge (north wall, over the couch
        /// and by the bar), one in the lobby (behind the reception desk) and a still life on the restaurant's north
        /// wall. The ballroom's is over its band stage (<see cref="StageScene"/>), the office's over the desk.
        /// </summary>
        static readonly (float x, float z, float yaw, Scene scene)[] PublicPaintings = {
            (11f, 12f - InteriorFace, FacesSouth, Scene.Harbour), (3.6f, 12f - InteriorFace, FacesSouth, Scene.AlpineValley),
            (24.25f, 12f - InteriorFace, FacesSouth, Scene.WheatFields),
            (45f, 12f - InteriorFace, FacesSouth, Scene.StillLife),
        };
        /// <summary>The painting over the ballroom's band stage (north wall, stage centre).</summary>
        const float StagePaintingX = 6f;
        const Scene StageScene = Scene.SunsetHills;

        // ---- the manager's office (x 40..48, z 26..30; its door is at x 44 on the corridor wall, its window at z 28 on the west wall)
        /// <summary>
        /// The desk (KayKit's 1.5 m square table), and the manager's chair behind it on the east side, its back to the
        /// wall under the painting, facing the desk and the door: pulled out a little and turned a few degrees, as if
        /// just left.
        /// </summary>
        const float DeskX = 45.8f, DeskZ = 27.4f, DeskChairX = 47.1f, DeskChairZ = 27.25f, DeskChairTurn = 10f;
        /// <summary>The table lamp on the desk's far corner from the chair: the small one, at this share of its pack size, so the shade is not half the desk.</summary>
        const float DeskLampX = 45.4f, DeskLampZ = 27.85f, DeskLampScale = 0.6f;
        /// <summary>
        /// The plain cabinet's middle along the south wall (west of the desk, clear of the window and the way in). Not
        /// KayKit's decorated wall shelf: that one hangs on a wall, and on the floor its blank picture frame read as litter.
        /// </summary>
        const float OfficeCabinetX = 42.2f;
        /// <summary>A visitor's chair on the desk's west side (plan x), turned to face the manager across it, a little askew.</summary>
        const float VisitorChairX = 44.35f, VisitorChairTurn = -8f;
        /// <summary>
        /// The ledger (<see cref="LedgerBlocks"/>): a big closed account book lying on the desk near the chair (plan x, z),
        /// turned off square. KayKit's single book at table-ware size was a 70 px yellow block on screen; this one is built
        /// at a ledger's size, in leather covers with the cream pages showing between them.
        /// </summary>
        const float LedgerX = 46.1f, LedgerZ = 27.05f, LedgerTurn = 14f;
        /// <summary>The ledger's length (across the desk), width and full thickness (plan metres).</summary>
        const float LedgerLength = 0.34f, LedgerWidth = 0.26f, LedgerThickness = 0.055f;
        /// <summary>Each cover's thickness, how far the covers stand proud of the pages, and the spine's thickness (plan metres).</summary>
        const float LedgerCover = 0.008f, LedgerOverhang = 0.006f, LedgerSpine = 0.012f;
        /// <summary>
        /// The safe (<see cref="OfficeSafeBlocks"/>): a squat painted-steel box safe in the north-west corner, its back to
        /// the west wall north of the window (plan z of its middle; the window spans about z 27.2-28.8), its door, brass dial
        /// and handle facing east into the room and towards the door. Backed onto the north wall it faced south, and from
        /// the door and the desk only its side showed, its dial a sliver. (The dungeon pack's chest read as a treasure chest.)
        /// </summary>
        const float SafeZ = 29.4f, SafeYaw = FacesEast;
        /// <summary>
        /// The safe's body (width, height, depth) and its gap to the wall behind it (plan metres). Constants, not a Vector3:
        /// <see cref="Blocks"/> is built from them in the other half of this class, whose fields may be set up first.
        /// </summary>
        const float SafeWidth = 0.62f, SafeHeight = 0.8f, SafeDepth = 0.56f, SafeWallGap = 0.02f;
        /// <summary>The door: inset this far from the body's edges all round, and this proud of its face.</summary>
        const float SafeDoorInset = 0.05f, SafeDoorProud = 0.02f;
        /// <summary>The dark shadow line round the door (its width), so the door reads as a door, not a panel painted on.</summary>
        const float SafeDoorGap = 0.02f;
        /// <summary>The door's two hinge barrels, on its edge away from the handle: diameter, height, and their heights as shares of the body's.</summary>
        const float SafeHingeDiameter = 0.03f, SafeHingeTall = 0.09f, SafeHingeLow = 0.25f, SafeHingeHigh = 0.75f;
        /// <summary>The combination dial: its diameter and depth, and its centre's height as a share of the body's.</summary>
        const float SafeDialDiameter = 0.15f, SafeDialDepth = 0.035f, SafeDialHeight = 0.62f;
        /// <summary>The handle bar beside the dial (width, height, depth).</summary>
        const float SafeHandleWidth = 0.035f, SafeHandleTall = 0.17f, SafeHandleDepth = 0.045f;
        /// <summary>The handle's centre: this far to the safe's left (seen from the front), and at this share of the body's height.</summary>
        const float SafeHandleAcross = 0.17f, SafeHandleHeight = 0.42f;
        /// <summary>A bookcase in the north-east corner (plan x), in place of the decorated cabinet, whose potted cactus read wrong.</summary>
        const float OfficeBookcaseX = 47f;
        /// <summary>The painting on the east wall, over the desk: its canvas and its centre's height.</summary>
        static readonly Vector2 OfficeCanvas = new(1f, 0.7f);
        const float OfficePaintingHeight = 1.75f;
        const Scene OfficeScene = Scene.StormCoast;

        // ---- the bottles on the lounge's back bar (MM_HotelPlan.Blocks builds the shelves)
        /// <summary>The bottle models, in the order they stand along a shelf.</summary>
        static readonly string[] BottleModels = {
            "dungeon/bottle_A_brown", "dungeon/bottle_B_green", "dungeon/bottle_A_labeled_green", "dungeon/bottle_C_brown",
            "dungeon/bottle_A_green", "dungeon/bottle_B_brown", "dungeon/bottle_A_labeled_brown", "dungeon/bottle_C_green",
        };
        /// <summary>A bottle's height (it varies by up to <see cref="BottleHeightJitter"/> either way), their spacing along a shelf, and how far in from the wall they stand.</summary>
        const float BottleHeight = 0.3f, BottleHeightJitter = 0.04f, BottleSpacing = 0.4f, BottleIn = 0.18f;
        /// <summary>
        /// How far a bottle may stand off its spot along the shelf and in or out from the wall, either way (plan metres),
        /// so a shelf reads as stocked by hand, not a grid.
        /// </summary>
        const float BottleAlongJitter = 0.11f, BottleDepthJitter = 0.05f;
        /// <summary>Share of bottle spots left empty, so a shelf looks stocked by hand.</summary>
        const float BottleGapShare = 0.15f;

        // ---- trees: one style everywhere, KayKit's faceted pine, drawn dark green (MM_HotelFoliage recolours it)
        /// <summary>The pine in three sizes (the garden's big ones, the planter's, and small ones by the walls and in the court).</summary>
        const string PineLarge = "halloween/tree_pine_orange_large", PineMedium = "halloween/tree_pine_orange_medium", PineSmall = "halloween/tree_pine_orange_small";
        /// <summary>The small pines along the front walk and in the court's corners are drawn at this share of the pack's size (about 2 m).</summary>
        const float PineShrubScale = 0.75f;

        // ---- rugs: a bordered rectangle of two flat boxes (MM_HotelBuilder builds the blocks; see RugBlocks)
        /// <summary>A rug's border width, and the border's and the field's thickness (the field lies a little higher, so the two never flicker).</summary>
        const float RugBorder = 0.18f, RugBorderThickness = 0.012f, RugFieldThickness = 0.018f;
        /// <summary>The fringe off each end of a rug: how far it reaches, how thin it lies, and how far it stops short of the rug's sides.</summary>
        const float RugFringeLength = 0.1f, RugFringeThickness = 0.012f, RugFringeInset = 0.06f;

        // ---- the lobby's dressing (LobbyBlocks): blocks, not models, where KayKit has nothing that fits
        /// <summary>The reception desk (plan x, z of its middle, length and depth) and the return at its west end (x, width): the trim follows them.</summary>
        const float ReceptionX = 23f, ReceptionZ = 9.6f, ReceptionLength = 8f, ReceptionDepth = 1f, ReceptionReturnX = 19.5f, ReceptionReturnWidth = 1f;
        /// <summary>The desk's marble top's height: what stands on the desk stands here.</summary>
        const float ReceptionTop = DeskHeight + StoneTop;
        /// <summary>
        /// The desk's front panel trim: a dark plinth and a dark frieze under the top with a brass rail below it, and
        /// pilasters dividing the front into raised panels (plan metres: heights, how far each stands proud, the
        /// pilasters' width, how many panels, and each panel's margin inside its frame).
        /// </summary>
        const float DeskPlinthHeight = 0.12f, DeskFriezeHeight = 0.1f, DeskRailHeight = 0.025f;
        const float DeskPlinthProud = 0.03f, DeskFriezeProud = 0.02f, DeskRailProud = 0.028f, DeskPilasterProud = 0.025f, DeskPanelProud = 0.012f;
        const float DeskPilasterWidth = 0.1f, DeskPanelMargin = 0.08f;
        const int DeskPanels = 5;
        /// <summary>
        /// Small warm lights in front of the desk at counter height (count, height, how far out from its front, along the
        /// front's middle), so its trim reads: the front faces away from every lamp and rendered #060100. The builder hangs
        /// them (<see cref="CounterLights"/>); their range, colour and strength are <see cref="MM_HotelLighting"/>'s.
        /// </summary>
        const int CounterLightCount = 3;
        const float CounterLightHeight = 0.9f, CounterLightOut = 0.6f;

        /// <summary>Where the counter lights hang (plan metres): evenly along the desk's front east of the return.</summary>
        public static IEnumerable<Vector3> CounterLights() {
            float west = ReceptionReturnX + ReceptionReturnWidth * 0.5f, east = ReceptionX + ReceptionLength * 0.5f;
            float z = ReceptionZ - ReceptionDepth * 0.5f - CounterLightOut;
            for (int i = 0; i < CounterLightCount; i++)
                yield return P(Mathf.Lerp(west, east, (i + 0.5f) / CounterLightCount), CounterLightHeight, z);
        }

        /// <summary>The guests' register lying on the counter (plan x, z, turn), and the brass desk bell beside it (x, z).</summary>
        const float RegisterX = 24.3f, RegisterZ = 9.45f, RegisterTurn = -10f, DeskBellX = 25.4f, DeskBellZ = 9.4f;
        /// <summary>The bell: its base plate, dome and knob (diameter and height each).</summary>
        const float BellBaseDiameter = 0.11f, BellBaseHeight = 0.012f, BellDomeDiameter = 0.08f, BellDomeHeight = 0.05f, BellKnobDiameter = 0.018f, BellKnobHeight = 0.025f;
        /// <summary>
        /// The round table in the lobby's west half, on the round rug (plan x, z, and the rug's diameter): the checker
        /// floor between the desk and the door was 55% of the frame with nothing on it.
        /// </summary>
        const float LobbyTableX = 23.5f, LobbyTableZ = 5f, LobbyRugDiameter = 3f;
        /// <summary>
        /// The centre table, built rather than KayKit's: a light-oak top on a wooden pedestal and a dark foot (diameters and
        /// heights). KayKit's round table had a red cloth top (#390D02 on screen) and a slate stand that read navy (#13141F);
        /// its slate is too grey for the warming (MM_HotelUpholstery's ColdMinSaturation) to reach. A wooden plate hidden
        /// inside the top (<see cref="LobbyTablePlate"/> square, thinner than the top) is its collider.
        /// </summary>
        const float LobbyTableTopDiameter = 1.2f, LobbyTableTopThickness = 0.04f, LobbyTablePedestalDiameter = 0.16f;
        const float LobbyTableFootDiameter = 0.6f, LobbyTableFootHeight = 0.04f, LobbyTablePlate = 0.8f, LobbyTablePlateThickness = 0.02f;
        /// <summary>
        /// The brass urn on the table (body and neck: diameter and height) and the flowers in it (a ring of blooms round a
        /// taller middle one). At two thirds this size the flowers read as one 30 px bottle.
        /// </summary>
        const float UrnDiameter = 0.26f, UrnHeight = 0.38f, UrnNeckDiameter = 0.14f, UrnNeckHeight = 0.1f;
        /// <summary>The blooms: 0.14 m heads, standing this far above the urn's rim (a ring, and the middle one higher), so they show over it.</summary>
        const float BloomDiameter = 0.14f, BloomHeight = 0.12f, BloomRing = 0.1f, BloomLift = 0.04f, BloomMiddleLift = 0.1f;
        const int BloomCount = 5;
        /// <summary>
        /// The bellhop's luggage trolley just inside the front door, east of it (plan x, z, turn): a carpeted deck on four
        /// wheels, two brass uprights joined by a hanging rail, and a guest's luggage on board.
        /// </summary>
        const float TrolleyX = 32f, TrolleyZ = 1.5f, TrolleyTurn = 20f;
        const float TrolleyLength = 1f, TrolleyWidth = 0.6f, TrolleyDeckHeight = 0.16f, TrolleyDeckThickness = 0.05f, TrolleyHeight = 1.7f;
        const float TrolleyPost = 0.035f, TrolleyPostInset = 0.03f;
        const float TrolleyWheelDiameter = 0.14f, TrolleyWheelWidth = 0.04f, TrolleyWheelInset = 0.1f;
        /// <summary>
        /// The luggage: a suitcase lying flat, a carpet bag standing on its end (each: length along the trolley, height,
        /// width across it, and where along), and a hat box on the suitcase. Constants, not Vector3s: <see cref="Blocks"/>
        /// is built from them in the other half of this class, whose fields may be set up first.
        /// </summary>
        const float SuitcaseLength = 0.62f, SuitcaseHeight = 0.2f, SuitcaseWidth = 0.42f, SuitcaseAlong = -0.14f;
        const float CarpetBagLength = 0.2f, CarpetBagHeight = 0.5f, CarpetBagWidth = 0.4f, CarpetBagAlong = 0.32f;
        const float HatBoxDiameter = 0.3f, HatBoxHeight = 0.18f;

        /// <summary>
        /// Every rug (plan x, z of its middle, its size along x and z): under the lounge's two seating groups, between the
        /// lobby's couches and one at the foot of each guest bed. The ballroom has none: its dance floor is parquet
        /// (<see cref="DanceFloorBlocks"/>), and two rugs down it read as gym mats.
        /// </summary>
        static IEnumerable<(float x, float z, float width, float depth)> Rugs() {
            yield return (11f, 4f, 3f, 2.2f);
            yield return (11f, 9f, 3f, 2.2f);
            yield return (34f, 6f, 2.6f, 3.6f);
            // From constants (not GuestRoomCentres): the blocks may be set up before this part's arrays are.
            for (int room = 0; room < GuestRoomCount; room++)
                yield return ((room + 0.5f) * GuestRoomWidth - BedOffset, BedZ - BedRugOut, 2.4f, 1.6f);
        }

        // ---- the kitchen's counters along the north wall (left of the linen-room door), west to east
        /// <summary>The counters' modules: two worktop designs, a dressed one and the sink, so the run is not one module five times.</summary>
        static readonly string[] KitchenCounterRun = {
            "restaurant/kitchencounter_straight_A_backsplash", "restaurant/kitchencounter_straight_A_decorated", "restaurant/kitchencounter_straight_B_backsplash",
            "restaurant/kitchencounter_sink_backsplash", "restaurant/kitchencounter_straight_B_backsplash",
        };
        /// <summary>The first counter's middle (plan x), the step to the next, and the line of their middles (plan z).</summary>
        const float KitchenCounterX = 41.4f, KitchenCounterStep = 2f, KitchenCounterZ = 25.2f;
        /// <summary>The kitchen's north wall's inner face (the wall to the office and linen room, centre line z 26): the wall cupboards hang on it.</summary>
        const float KitchenNorthFace = 26f - InteriorFace;
        /// <summary>KayKit's counters' worktop height (plan metres): what stands on one stands here.</summary>
        const float CounterTop = 0.75f;
        /// <summary>Wall cupboards hung over these counters (indices into <see cref="KitchenCounterRun"/>), alternating the two widths.</summary>
        static readonly (int counter, string model)[] KitchenWallCupboards = { (0, "restaurant/kitchencabinet"), (3, "restaurant/kitchencabinet_half"), (4, "restaurant/kitchencabinet") };
        /// <summary>What stands on the plain worktops (counter index, model, how far along it from its middle): a rack of plates, jars, a paper-towel roll.</summary>
        static readonly (int counter, string model, float along)[] KitchenCounterClutter = {
            (0, "restaurant/jar_A_medium", -0.45f), (0, "restaurant/jar_B_small", -0.15f), (2, "restaurant/dishrack_plates", 0.2f), (4, "restaurant/papertowel", -0.4f),
            (4, "restaurant/jar_C_large", 0.35f),
        };
        /// <summary>Clutter on a worktop stands this far out from the counter's middle line, towards the room's back (the counters face south).</summary>
        const float ClutterBack = 0.2f;

        /// <summary>KayKit's tables (round, small round and kitchen) are 0.75 m tall: what is laid on one stands at this height.</summary>
        const float TableTop = 0.75f;
        /// <summary>
        /// KayKit's table-ware is chunky (a plate is 0.7 m across): plates, candles and menus are drawn at this share
        /// of it, so a table reads as laid rather than crowded.
        /// </summary>
        const float TableWareScale = 0.65f;
        /// <summary>From a round table's centre: where a place setting sits, and where its chair stands.</summary>
        const float PlaceOut = 0.55f, ChairOut = 1.15f;
        /// <summary>The same for the ballroom's small round tables.</summary>
        const float SmallChairOut = 0.75f;
        /// <summary>
        /// The ballroom's candlelit tables for two (plan x, z), round the dance floor and clear of its doors, the stage and
        /// the way in from the court; the north-east one stands in the open past the columns, in view from the middle.
        /// </summary>
        static readonly (float x, float z)[] BallroomTables = { (2f, 14.2f), (2f, 17.4f), (13.5f, 14.2f), (13.6f, 20.2f), (12.8f, 24.6f), (2f, 25f) };
        /// <summary>A chair left pushed back from a finished meal: this much further out, turned this far.</summary>
        const float ChairPushedBack = 0.3f, ChairTurned = 25f;
        /// <summary>Pots and boards on the kitchen islands are drawn at this share of KayKit's size (bigger than table-ware).</summary>
        const float CookwareScale = 0.8f;
        /// <summary>A cutting board's thickness at <see cref="CookwareScale"/> (plan metres): what sits on it stands on its top.</summary>
        const float BoardThickness = 0.09f;
        /// <summary>
        /// KayKit's extractor hood hangs 1.5 m to 3 m above its origin; lifted by this, it clears a head over the
        /// stove and stops short of the ceiling.
        /// </summary>
        const float HoodLift = 0.5f;

        /// <summary>Seeds the trees' turn and size (<see cref="Tree"/>): they vary, and every build is the same.</summary>
        const int TreeSeed = 1931;
        const float TreeScaleMin = 0.85f, TreeScaleMax = 1.2f;

        /// <summary>What is laid on a restaurant table.</summary>
        enum TableSetting {
            /// <summary>Dinner for two: a plate each side, a candle and a menu.</summary>
            Dinner,
            /// <summary>Not yet seated: a thin candle and a menu.</summary>
            Reserved,
            /// <summary>The guests have left: a dirty plate, a bowl, a burnt-down candle and a chair pushed back.</summary>
            Finished,
        }

        /// <summary>The restaurant's tables, two rows of three: two table designs, turned and laid differently.</summary>
        static readonly (float x, float z, float yaw, string model, TableSetting setting)[] DiningTables = {
            (44f, 3.5f, 0f, "restaurant/table_round_A", TableSetting.Dinner),
            (48.5f, 3.5f, 30f, "restaurant/table_round_B", TableSetting.Reserved),
            (53f, 3.5f, 15f, "restaurant/table_round_A", TableSetting.Finished),
            (44f, 8.2f, 45f, "restaurant/table_round_B", TableSetting.Finished),
            (48.5f, 8.2f, 10f, "restaurant/table_round_A", TableSetting.Dinner),
            (53f, 8.2f, 0f, "restaurant/table_round_B", TableSetting.Dinner),
        };

        public static readonly PropSpec[] Props = BuildProps();
        public static readonly PaintingSpec[] Paintings = BuildPaintings();

        static PropSpec Solid(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale);
        static PropSpec Flat(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale, solid: false);
        /// <summary>A light: solid when it stands on the floor, not when it sits on a table or hangs on a wall (<paramref name="y"/> above 0).</summary>
        static PropSpec Lamp(string model, float x, float z, float yaw = 0f, float y = 0f, float scale = 1f) => new(model, P(x, y, z), yaw, scale, solid: y <= 0f, lit: true);
        /// <summary>A solid piece with its back to the wall whose face is at (<paramref name="x"/>, <paramref name="z"/>), facing the way <paramref name="yaw"/> turns it.</summary>
        static PropSpec AgainstWall(string model, float x, float z, float yaw) => new(model, P(x, z), yaw, backed: true);
        /// <summary>Something small laid on a table top (no collider: the table's own covers it).</summary>
        static PropSpec OnTable(string model, float x, float z, float yaw = 0f, float y = TableTop) => Flat(model, x, z, yaw, TableWareScale, y);

        /// <summary>A tree turned and sized by its spot on the plan (<see cref="Jitter"/>), so no two look stamped out.</summary>
        static PropSpec Tree(string model, float x, float z, float y = 0f) =>
            Solid(model, x, z, Jitter(x, z, 1) * 360f, Mathf.Lerp(TreeScaleMin, TreeScaleMax, Jitter(x, z, 2)), y);

        /// <summary>A small pine (see <see cref="PineShrubScale"/>), turned and sized by its spot like <see cref="Tree"/>.</summary>
        static PropSpec Shrub(float x, float z) =>
            Solid(PineSmall, x, z, Jitter(x, z, 1) * 360f, PineShrubScale * Mathf.Lerp(TreeScaleMin, TreeScaleMax, Jitter(x, z, 2)));

        /// <summary>
        /// A repeatable 0..1 value for a spot on the plan and a salt (<see cref="TreeSeed"/>): moving one tree never reshuffles
        /// the others. The builder varies the outside windows by it too.
        /// </summary>
        internal static float Jitter(float x, float z, int salt) {
            unchecked {
                uint h = (uint)TreeSeed;
                h = h * 31u + (uint)Mathf.RoundToInt(x * 100f);
                h = h * 31u + (uint)Mathf.RoundToInt(z * 100f);
                h = h * 31u + (uint)salt;
                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h & 0xffffu) / 65535f;
            }
        }

        static PropSpec[] BuildProps() {
            var props = new List<PropSpec>();
            Lounge(props);
            Lobby(props);
            Restaurant(props);
            Ballroom(props);
            PoolCourt(props);
            Kitchen(props);
            BackOfHouse(props);
            GuestRooms(props);
            Garden(props);
            return props.ToArray();
        }

        /// <summary>Upholstered seating in <paramref name="cover"/> (see <see cref="Upholstery"/>).</summary>
        static PropSpec Covered(string model, float x, float z, float yaw, Upholstery cover) => new(model, P(x, z), yaw, cover: cover);

        /// <summary>The lounge's seating is oxblood leather: the lobby next door keeps KayKit's mustard, so the two rooms never read as one.</summary>
        const Upholstery LoungeCover = Upholstery.Oxblood;

        static void Lounge(List<PropSpec> p) {
            for (int i = 0; i < 4; i++) p.Add(Solid("furniture/chair_stool_wood", 5f, 3.4f + i * 1.8f));
            // Two leather armchairs round a low table, and a leather couch facing the room.
            // (The rugs under both groups are blocks: RugBlocks.)
            p.Add(Solid("furniture/table_low", 11f, 4f));
            p.Add(Covered("furniture/armchair_pillows", 9.2f, 4f, 90f, LoungeCover));
            p.Add(Covered("furniture/armchair_pillows", 12.8f, 4f, -90f, LoungeCover));
            p.Add(Covered("furniture/couch_pillows", 11f, 10.9f, 180f, LoungeCover));
            p.Add(Solid("furniture/table_low", 11f, 8.8f));
            p.Add(Lamp("furniture/lamp_standing", 15f, 1f));
            // West of the door to the ballroom (x 6.8-9.2), clear of it (ClearOfOpenings): at x 7.6 it stood in the doorway.
            p.Add(Lamp("furniture/lamp_standing", 5.8f, 11.2f));
            p.Add(Lamp("furniture/lamp_standing", 1.2f, 11f));
            p.Add(Lamp("furniture/lamp_standing", 1.2f, 1f));
            BackBarBottles(p);
        }

        /// <summary>Bottles along the back bar's cabinet top and both shelves, a few spots left empty, each a hashed model nudged off its spot.</summary>
        static void BackBarBottles(List<PropSpec> p) {
            int count = Mathf.FloorToInt(BackBarLength / BottleSpacing);
            float first = BackBarZ - (count - 1) * BottleSpacing * 0.5f;
            foreach (float top in new[] { BackBarCabinetHeight, BackBarShelfLow, BackBarShelfHigh })
                for (int i = 0; i < count; i++) {
                    float spot = first + i * BottleSpacing;
                    if (Jitter(spot, top, 3) < BottleGapShare)
                        continue;
                    float x = BackBarWall + BottleIn + (Jitter(spot, top, 6) * 2f - 1f) * BottleDepthJitter;
                    float z = spot + (Jitter(spot, top, 7) * 2f - 1f) * BottleAlongJitter;
                    float height = BottleHeight + (Jitter(spot, top, 4) * 2f - 1f) * BottleHeightJitter;
                    string model = BottleModels[Mathf.Min(Mathf.FloorToInt(Jitter(spot, top, 8) * BottleModels.Length), BottleModels.Length - 1)];
                    p.Add(new PropSpec(model, P(x, top, z), Jitter(spot, top, 5) * 360f, solid: false, height: height));
                }
        }

        static void Lobby(List<PropSpec> p) {
            // Waiting area east of the front door: two couches over a rug (RugBlocks).
            p.Add(Solid("furniture/couch_pillows", 34f, 3.4f));
            p.Add(Solid("furniture/couch_pillows", 34f, 8.6f, 180f));
            p.Add(Solid("furniture/table_low", 34f, 6f));
            p.Add(Solid("furniture/armchair", 37.8f, 6f, -90f));
            // (The centre table on its round rug, with an urn of flowers, is blocks: LobbyBlocks.)
            // Console tables against the front wall either side of the door (KayKit's only plants are cacti), and the desk lamp.
            p.Add(AgainstWall("furniture/cabinet_small", 25.4f, ExteriorFace, FacesNorth));
            p.Add(AgainstWall("furniture/cabinet_small", 30.6f, ExteriorFace, FacesNorth));
            p.Add(Lamp("furniture/lamp_table", 21f, ReceptionZ, 0f, ReceptionTop));
            p.Add(Lamp("furniture/lamp_standing", 17f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 39f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 39f, 11f));
        }

        static void Restaurant(List<PropSpec> p) {
            foreach (var (x, z, yaw, model, setting) in DiningTables) {
                p.Add(Solid(model, x, z, yaw));
                p.Add(Solid("restaurant/chair_A", x - ChairOut, z, 90f));
                p.Add(setting == TableSetting.Finished
                    ? Solid("restaurant/chair_A", x + ChairOut + ChairPushedBack, z, -90f + ChairTurned)
                    : Solid("restaurant/chair_A", x + ChairOut, z, -90f));
                LayTable(p, x, z, setting);
            }
            p.Add(Lamp("furniture/lamp_standing", 41f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 55f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 55f, 11f));
            p.Add(Lamp("furniture/lamp_standing", 41f, 11f));
        }

        /// <summary>Lays a restaurant table (its places face the chairs, west and east).</summary>
        static void LayTable(List<PropSpec> p, float x, float z, TableSetting setting) {
            switch (setting) {
                case TableSetting.Dinner:
                    p.Add(OnTable("restaurant/plate", x - PlaceOut, z));
                    p.Add(OnTable("restaurant/plate", x + PlaceOut, z));
                    p.Add(OnTable("halloween/candle", x, z));
                    p.Add(OnTable("restaurant/menu", x, z + PlaceOut, 90f));
                    break;
                case TableSetting.Reserved:
                    p.Add(OnTable("halloween/candle_thin", x, z));
                    p.Add(OnTable("restaurant/menu", x - PlaceOut, z, 90f));
                    break;
                case TableSetting.Finished:
                    p.Add(OnTable("restaurant/plate_dirty", x - PlaceOut, z));
                    p.Add(OnTable("restaurant/bowl", x + PlaceOut, z - PlaceOut * 0.5f));
                    p.Add(OnTable("halloween/candle_melted", x, z + PlaceOut * 0.5f));
                    break;
            }
        }

        static void Ballroom(List<PropSpec> p) {
            // A parquet dance floor round the columns (DanceFloorBlocks) under chandeliers (the room's fills), and
            // candlelit tables for two round it.
            foreach (var (x, z) in BallroomTables) {
                p.Add(Solid("restaurant/table_round_A_small", x, z));
                p.Add(OnTable("halloween/candle_triple", x, z));
                p.Add(Solid("restaurant/chair_A", x, z - SmallChairOut));
                p.Add(Solid("restaurant/chair_A", x, z + SmallChairOut, 180f));
            }
            // The band's chairs on the stage (its top is 0.6 m up).
            p.Add(Solid("furniture/chair_B_wood", 4.5f, 28f, 180f, 1f, 0.6f));
            p.Add(Solid("furniture/chair_B_wood", 7.5f, 28f, 180f, 1f, 0.6f));
            p.Add(Lamp("furniture/lamp_standing", 1f, 13f));
            p.Add(Lamp("furniture/lamp_standing", 15f, 13f));
            p.Add(Lamp("furniture/lamp_standing", 2.4f, 29.2f, 0f, 0.6f));
            p.Add(Lamp("furniture/lamp_standing", 9.6f, 29.2f, 0f, 0.6f));
            // East of the corridor door (x 12.1-14.7), clear of it.
            p.Add(Lamp("furniture/lamp_standing", 15.6f, 28.8f));
        }

        static void PoolCourt(List<PropSpec> p) {
            // Lantern posts in the corners, each arm reaching in towards the pool (street lamps read as a road).
            p.Add(Lamp("halloween/post_lantern", 18.5f, 14.5f, 45f));
            p.Add(Lamp("halloween/post_lantern", 37.5f, 14.5f, -45f));
            p.Add(Lamp("halloween/post_lantern", 18.5f, 27.5f, 135f));
            p.Add(Lamp("halloween/post_lantern", 37.5f, 27.5f, -135f));
            p.Add(Solid("city/bench", 28f, 14.4f, 0f));
            p.Add(Solid("city/bench", 28f, 27.6f, 180f));
            p.Add(Solid("city/bench", 18.3f, 21f, 90f));
            p.Add(Solid("city/bench", 37.7f, 21f, -90f));
            // A small pine in each corner. None stands mid-court: seen through the lobby's window, one looked as if it stood
            // on the reception desk.
            foreach (var (x, z) in new[] { (17.2f, 13.2f), (38.8f, 13.2f), (17.2f, 28.8f), (38.8f, 28.8f) })
                p.Add(Shrub(x, z));
            p.Add(Lamp("halloween/lantern_standing", 22.4f, 17.9f));
            p.Add(Lamp("halloween/lantern_standing", 33.6f, 24.1f));
        }

        /// <summary>
        /// The office safe (<see cref="SafeWidth"/>), its back to the office's west wall and turned <see cref="SafeYaw"/>: a
        /// painted-steel body, a door panel proud of its face, a brass combination dial and a brass handle bar. Each piece
        /// is placed in the safe's own frame (its front along +z) and turned with it.
        /// </summary>
        static void OfficeSafeBlocks(List<BlockSpec> blocks) {
            Quaternion turn = Quaternion.Euler(0f, SafeYaw, 0f);
            Vector3 body = P(40f + InteriorFace + SafeWallGap + SafeDepth * 0.5f, 0f, SafeZ);
            Vector3 At(float across, float up, float forward) => body + turn * new Vector3(across, up, forward);
            float front = SafeDepth * 0.5f, doorFront = front + SafeDoorProud;
            float doorWidth = SafeWidth - 2f * SafeDoorInset, doorHeight = SafeHeight - 2f * SafeDoorInset;
            blocks.Add(new("Safe", At(0f, SafeHeight * 0.5f, 0f), new Vector3(SafeWidth, SafeHeight, SafeDepth), Finish.SafeSteel, yaw: SafeYaw));
            // The shadow line: a dark frame round the door, half as proud as the door, so it shows only round its edges.
            blocks.Add(new("Safe Door Gap", At(0f, SafeHeight * 0.5f, front + SafeDoorProud * 0.25f),
                new Vector3(doorWidth + 2f * SafeDoorGap, doorHeight + 2f * SafeDoorGap, SafeDoorProud * 0.5f), Finish.NightGlass, solid: false, yaw: SafeYaw));
            blocks.Add(new("Safe Door", At(0f, SafeHeight * 0.5f, front + SafeDoorProud * 0.5f),
                new Vector3(doorWidth, doorHeight, SafeDoorProud), Finish.SafeSteel, solid: false, yaw: SafeYaw));
            // The hinges stand in the gap on the door's edge away from the handle.
            foreach (float share in new[] { SafeHingeLow, SafeHingeHigh })
                blocks.Add(BlockSpec.Drum("Safe Hinge", At((doorWidth + SafeDoorGap) * 0.5f, SafeHeight * share, front + SafeDoorProud * 0.5f),
                    SafeHingeDiameter, SafeHingeTall, Finish.Brass));
            blocks.Add(new("Safe Dial", At(0f, SafeHeight * SafeDialHeight, doorFront + SafeDialDepth * 0.5f),
                new Vector3(SafeDialDiameter, SafeDialDiameter, SafeDialDepth), Finish.Brass, yaw: SafeYaw, round: true));
            blocks.Add(new("Safe Handle", At(-SafeHandleAcross, SafeHeight * SafeHandleHeight, doorFront + SafeHandleDepth * 0.5f),
                new Vector3(SafeHandleWidth, SafeHandleTall, SafeHandleDepth), Finish.Brass, solid: false, yaw: SafeYaw));
        }

        /// <summary>
        /// A ledger (<see cref="LedgerLength"/>) lying on a desk at <paramref name="middle"/> (its underside), turned
        /// <paramref name="yaw"/>: two leather covers with the cream pages between them, set back from the covers' edges,
        /// and a leather spine between the covers down one long side. The office's account book and the lobby's register.
        /// </summary>
        static void LedgerBlocks(List<BlockSpec> blocks, Vector3 middle, float yaw) {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float across, float up) => middle + turn * new Vector3(0f, up, across);
            Vector3 cover = new(LedgerLength, LedgerCover, LedgerWidth);
            float pagesHeight = LedgerThickness - 2f * LedgerCover;
            blocks.Add(new("Ledger Cover", At(0f, LedgerCover * 0.5f), cover, Finish.Leather, solid: false, yaw: yaw));
            blocks.Add(new("Ledger Cover", At(0f, LedgerThickness - LedgerCover * 0.5f), cover, Finish.Leather, solid: false, yaw: yaw));
            // The pages stop short of the covers' three open edges; the spine closes the fourth (-z, before the turn).
            float pagesWidth = LedgerWidth - LedgerSpine - LedgerOverhang;
            blocks.Add(new("Ledger Pages", At((LedgerSpine - LedgerOverhang) * 0.5f, LedgerCover + pagesHeight * 0.5f),
                new Vector3(LedgerLength - 2f * LedgerOverhang, pagesHeight, pagesWidth), Finish.Stucco, solid: false, yaw: yaw));
            blocks.Add(new("Ledger Spine", At(-(LedgerWidth - LedgerSpine) * 0.5f, LedgerCover + pagesHeight * 0.5f),
                new Vector3(LedgerLength, pagesHeight, LedgerSpine), Finish.Leather, solid: false, yaw: yaw));
        }

        /// <summary>
        /// The lobby's dressing: the reception desk's front trim, the register and bell on its counter, the round rug
        /// under the centre table with a brass urn of flowers on it, and the luggage trolley by the door.
        /// </summary>
        static void LobbyBlocks(List<BlockSpec> blocks) {
            ReceptionTrim(blocks);
            LedgerBlocks(blocks, P(RegisterX, ReceptionTop, RegisterZ), RegisterTurn);
            float bellDome = ReceptionTop + BellBaseHeight, bellKnob = bellDome + BellDomeHeight;
            blocks.Add(BlockSpec.Drum("Desk Bell", P(DeskBellX, ReceptionTop + BellBaseHeight * 0.5f, DeskBellZ), BellBaseDiameter, BellBaseHeight, Finish.Brass));
            blocks.Add(BlockSpec.Drum("Desk Bell Dome", P(DeskBellX, bellDome + BellDomeHeight * 0.5f, DeskBellZ), BellDomeDiameter, BellDomeHeight, Finish.Brass));
            blocks.Add(BlockSpec.Drum("Desk Bell Knob", P(DeskBellX, bellKnob + BellKnobHeight * 0.5f, DeskBellZ), BellKnobDiameter, BellKnobHeight, Finish.Brass));

            // The round rug under the centre table: a wine field in the dark border.
            blocks.Add(BlockSpec.Drum("Round Rug Border", P(LobbyTableX, RugBorderThickness * 0.5f, LobbyTableZ), LobbyRugDiameter, RugBorderThickness, Finish.RugBorder));
            blocks.Add(BlockSpec.Drum("Round Rug", P(LobbyTableX, RugFieldThickness * 0.5f, LobbyTableZ), LobbyRugDiameter - 2f * RugBorder, RugFieldThickness, Finish.RugWine));
            // The table: foot, pedestal and top, with its collider plate inside the top; then the urn of flowers on it.
            float topBottom = TableTop - LobbyTableTopThickness, pedestal = topBottom - LobbyTableFootHeight;
            blocks.Add(BlockSpec.Drum("Lobby Table Foot", P(LobbyTableX, LobbyTableFootHeight * 0.5f, LobbyTableZ), LobbyTableFootDiameter, LobbyTableFootHeight, Finish.DarkPlanks));
            blocks.Add(BlockSpec.Drum("Lobby Table Pedestal", P(LobbyTableX, LobbyTableFootHeight + pedestal * 0.5f, LobbyTableZ), LobbyTablePedestalDiameter, pedestal, Finish.Wood));
            blocks.Add(BlockSpec.Drum("Lobby Table Top", P(LobbyTableX, topBottom + LobbyTableTopThickness * 0.5f, LobbyTableZ), LobbyTableTopDiameter, LobbyTableTopThickness,
                Finish.Parquet));
            blocks.Add(new("Lobby Table", P(LobbyTableX, topBottom + LobbyTableTopThickness * 0.5f, LobbyTableZ),
                new Vector3(LobbyTablePlate, LobbyTablePlateThickness, LobbyTablePlate), Finish.Wood));
            float urn = TableTop, neck = urn + UrnHeight, blooms = neck + UrnNeckHeight + BloomLift;
            blocks.Add(BlockSpec.Drum("Urn", P(LobbyTableX, urn + UrnHeight * 0.5f, LobbyTableZ), UrnDiameter, UrnHeight, Finish.Brass));
            blocks.Add(BlockSpec.Drum("Urn Neck", P(LobbyTableX, neck + UrnNeckHeight * 0.5f, LobbyTableZ), UrnNeckDiameter, UrnNeckHeight, Finish.Brass));
            for (int i = 0; i < BloomCount; i++) {
                Vector3 ring = Quaternion.Euler(0f, i * 360f / BloomCount, 0f) * Vector3.forward * BloomRing;
                blocks.Add(BlockSpec.Drum("Bloom", P(LobbyTableX + ring.x, blooms + BloomHeight * 0.5f, LobbyTableZ + ring.z), BloomDiameter, BloomHeight, BloomFinish(i)));
            }
            blocks.Add(BlockSpec.Drum("Bloom", P(LobbyTableX, blooms + BloomMiddleLift + BloomHeight * 0.5f, LobbyTableZ), BloomDiameter, BloomHeight, Finish.BloomRed));
            LuggageTrolleyBlocks(blocks);
        }

        /// <summary>The blooms round the urn's ring, in turn: red and cream roses.</summary>
        static Finish BloomFinish(int i) => i % 2 == 0 ? Finish.BloomRed : Finish.BloomCream;

        /// <summary>
        /// The reception desk's front panel (its south face, east of the return): a plinth, a frieze under the top with a
        /// brass rail below it, and pilasters framing <see cref="DeskPanels"/> raised panels. Trim: no colliders.
        /// </summary>
        static void ReceptionTrim(List<BlockSpec> blocks) {
            float west = ReceptionReturnX + ReceptionReturnWidth * 0.5f, east = ReceptionX + ReceptionLength * 0.5f, span = east - west, middle = (west + east) * 0.5f;
            float face = ReceptionZ - ReceptionDepth * 0.5f;
            float railTop = DeskHeight - DeskFriezeHeight, railBottom = railTop - DeskRailHeight;
            Vector3 Along(float x, float y, float proud) => P(x, y, face - proud * 0.5f);
            blocks.Add(new("Desk Plinth", Along(middle, DeskPlinthHeight * 0.5f, DeskPlinthProud), new Vector3(span, DeskPlinthHeight, DeskPlinthProud), Finish.DarkPlanks, solid: false));
            blocks.Add(new("Desk Frieze", Along(middle, DeskHeight - DeskFriezeHeight * 0.5f, DeskFriezeProud), new Vector3(span, DeskFriezeHeight, DeskFriezeProud), Finish.DarkPlanks, solid: false));
            blocks.Add(new("Desk Rail", Along(middle, railBottom + DeskRailHeight * 0.5f, DeskRailProud), new Vector3(span, DeskRailHeight, DeskRailProud), Finish.Brass, solid: false));
            float bottom = DeskPlinthHeight, height = railBottom - bottom, step = (span - DeskPilasterWidth) / DeskPanels;
            for (int i = 0; i <= DeskPanels; i++)
                blocks.Add(new("Desk Pilaster", Along(west + DeskPilasterWidth * 0.5f + i * step, bottom + height * 0.5f, DeskPilasterProud),
                    new Vector3(DeskPilasterWidth, height, DeskPilasterProud), Finish.DarkPlanks, solid: false));
            float panelWidth = step - DeskPilasterWidth - 2f * DeskPanelMargin, panelHeight = height - 2f * DeskPanelMargin;
            for (int i = 0; i < DeskPanels; i++)
                blocks.Add(new("Desk Panel", Along(west + DeskPilasterWidth * 0.5f + (i + 0.5f) * step, bottom + height * 0.5f, DeskPanelProud),
                    new Vector3(panelWidth, panelHeight, DeskPanelProud), Finish.Planks, solid: false));
        }

        /// <summary>
        /// The luggage trolley (<see cref="TrolleyLength"/>), each piece placed in its own frame (its length along x) and
        /// turned <see cref="TrolleyTurn"/> with it. The deck and the suitcase are solid; the rest is trim.
        /// </summary>
        static void LuggageTrolleyBlocks(List<BlockSpec> blocks) {
            Quaternion turn = Quaternion.Euler(0f, TrolleyTurn, 0f);
            Vector3 origin = P(TrolleyX, 0f, TrolleyZ);
            Vector3 At(float along, float up, float across) => origin + turn * new Vector3(along, up, across);
            float deckTop = TrolleyDeckHeight + TrolleyDeckThickness;
            blocks.Add(new("Trolley Deck", At(0f, TrolleyDeckHeight + TrolleyDeckThickness * 0.5f, 0f), new Vector3(TrolleyLength, TrolleyDeckThickness, TrolleyWidth),
                Finish.Runner, yaw: TrolleyTurn));
            // The wheels: discs facing across the trolley (a dial faces along its frame's z).
            float wheelAlong = TrolleyLength * 0.5f - TrolleyWheelInset, wheelAcross = TrolleyWidth * 0.5f - TrolleyWheelWidth * 0.5f;
            foreach (float along in new[] { -wheelAlong, wheelAlong })
            foreach (float across in new[] { -wheelAcross, wheelAcross })
                blocks.Add(new("Trolley Wheel", At(along, TrolleyWheelDiameter * 0.5f, across), new Vector3(TrolleyWheelDiameter, TrolleyWheelDiameter, TrolleyWheelWidth),
                    Finish.Leather, yaw: TrolleyTurn, round: true));
            // Two brass uprights at the ends, joined over the top by the hanging rail.
            float postAlong = TrolleyLength * 0.5f - TrolleyPostInset, postHeight = TrolleyHeight - TrolleyPost - deckTop;
            foreach (float along in new[] { -postAlong, postAlong })
                blocks.Add(new("Trolley Upright", At(along, deckTop + postHeight * 0.5f, 0f), new Vector3(TrolleyPost, postHeight, TrolleyPost), Finish.Brass, solid: false, yaw: TrolleyTurn));
            blocks.Add(new("Trolley Rail", At(0f, TrolleyHeight - TrolleyPost * 0.5f, 0f), new Vector3(2f * postAlong + TrolleyPost, TrolleyPost, TrolleyPost), Finish.Brass, solid: false, yaw: TrolleyTurn));
            // The luggage: a leather suitcase lying flat with a hat box on it, and a carpet bag standing on its end.
            blocks.Add(new("Suitcase", At(SuitcaseAlong, deckTop + SuitcaseHeight * 0.5f, 0f), new Vector3(SuitcaseLength, SuitcaseHeight, SuitcaseWidth), Finish.Leather,
                yaw: TrolleyTurn));
            blocks.Add(new("Carpet Bag", At(CarpetBagAlong, deckTop + CarpetBagHeight * 0.5f, 0f), new Vector3(CarpetBagLength, CarpetBagHeight, CarpetBagWidth), Finish.RugBorder,
                solid: false, yaw: TrolleyTurn));
            blocks.Add(BlockSpec.Drum("Hat Box", At(SuitcaseAlong, deckTop + SuitcaseHeight + HatBoxHeight * 0.5f, 0f), HatBoxDiameter, HatBoxHeight, Finish.RugField));
        }

        static void Kitchen(List<PropSpec> p) {
            // Counters along the north wall (left of the linen-room door), mixed modules with cupboards over some and
            // things left on the worktops; the cooking line on the east wall.
            for (int i = 0; i < KitchenCounterRun.Length; i++)
                p.Add(Solid(KitchenCounterRun[i], KitchenCounterX + i * KitchenCounterStep, KitchenCounterZ, FacesSouth));
            foreach (var (counter, model) in KitchenWallCupboards)
                p.Add(new PropSpec(model, P(KitchenCounterX + counter * KitchenCounterStep, KitchenNorthFace), FacesSouth, solid: false, backed: true));
            foreach (var (counter, model, along) in KitchenCounterClutter)
                p.Add(Flat(model, KitchenCounterX + counter * KitchenCounterStep + along, KitchenCounterZ + ClutterBack, FacesSouth, CookwareScale, CounterTop));
            p.Add(Solid("restaurant/stove_multi", 55.2f, 13.5f, -90f));
            p.Add(Solid("restaurant/oven", 55.2f, 15.6f, -90f));
            p.Add(Solid("restaurant/fridge_A", 55.2f, 22.6f, -90f));
            p.Add(Solid("restaurant/fridge_A_decorated", 55.2f, 24.6f, -90f));
            // The hood over the stove, its back to the east wall.
            p.Add(Flat("restaurant/extractorhood", HouseWidth - ExteriorThickness * 0.5f, 13.5f, -90f, 1f, HoodLift));
            // Four prep islands in the middle of the room, cover to dodge round: two dressed, two mid-prep.
            p.Add(Solid("restaurant/kitchentable_A_large_decorated", 45.5f, 17.6f, 90f));
            p.Add(Solid("restaurant/kitchentable_A_large_decorated", 50.5f, 20.4f, 90f));
            PrepIsland(p, 50.5f, 17.6f, "restaurant/pot_A_stew", knife: true);
            PrepIsland(p, 45.5f, 20.4f, "restaurant/pot_B_stew", knife: false);
            p.Add(Solid("restaurant/crate_tomatoes", 41f, 13f));
            p.Add(Solid("restaurant/crate_potatoes", 42.2f, 13f));
        }

        /// <summary>A plain kitchen island (its long side north-south) with a stew pot and a cutting board; one has a knife left standing in it.</summary>
        static void PrepIsland(List<PropSpec> p, float x, float z, string pot, bool knife) {
            p.Add(Solid("restaurant/kitchentable_A_large", x, z, 90f));
            p.Add(Flat(pot, x, z - PlaceOut, 90f, CookwareScale, TableTop));
            p.Add(Flat("restaurant/cuttingboard", x, z + PlaceOut, 90f, CookwareScale, TableTop));
            if (knife)
                p.Add(Flat("restaurant/knife", x, z + PlaceOut, 90f, TableWareScale, TableTop + BoardThickness));
        }

        static void BackOfHouse(List<PropSpec> p) {
            // The manager's office: a desk with a small lamp and the chair behind it, a visitor's chair across it, a cabinet
            // on the south wall and a bookcase in the north-east corner (the ledger on the desk and the safe west of the door
            // are blocks: LedgerBlocks and OfficeSafeBlocks; the painting over the desk: BuildPaintings). The desk stands east
            // of the door (x 44 on the corridor wall), the office's only way in, so the doorway and the way round the desk
            // stay clear. KayKit's chairs face +z: -90 turns one west, to the desk.
            p.Add(Solid("furniture/table_medium", DeskX, DeskZ));
            p.Add(Solid("furniture/chair_A_wood", DeskChairX, DeskChairZ, FacesWest + DeskChairTurn));
            p.Add(Solid("furniture/chair_A_wood", VisitorChairX, DeskZ, FacesEast + VisitorChairTurn));
            p.Add(Lamp("furniture/lamp_table", DeskLampX, DeskLampZ, 0f, TableTop, DeskLampScale));
            p.Add(AgainstWall("furniture/cabinet_medium", OfficeCabinetX, 26f + InteriorFace, FacesNorth));
            p.Add(AgainstWall("furniture/shelf_A_big", OfficeBookcaseX, 30f - InteriorFace, FacesSouth));
            // The corridor: a console table with a lamp at the west end, and a low cabinet between each pair of guest room
            // doors, one under the corridor's painting (BuildPaintings); KayKit's only plants are cacti.
            // Plain, not KayKit's decorated one: that carries a potted cactus, under the lamp.
            p.Add(Solid("furniture/cabinet_small", 0.6f, 32f, 90f));
            p.Add(Lamp("furniture/lamp_table", 0.6f, 32f, 0f, 0.8f));
            foreach (float wall in CorridorPaintingXs())
                p.Add(AgainstWall("furniture/cabinet_small", wall, CorridorNorthWall - InteriorFace, FacesSouth));
        }

        static void GuestRooms(List<PropSpec> p) {
            for (int i = 0; i < GuestRoomCentres.Length; i++) {
                float cx = GuestRoomCentres[i];
                float bed = cx - BedOffset;
                p.Add(Solid(i % 2 == 0 ? "furniture/bed_double_A" : "furniture/bed_double_B", bed, BedZ, 180f));
                // A painting over the bed (BuildPaintings) and a nightstand with a lamp either side of it.
                foreach (float side in new[] { -NightstandGap, NightstandGap }) {
                    p.Add(Solid("furniture/cabinet_small", bed + side, NightstandZ, 180f));
                    p.Add(Lamp("furniture/lamp_table", bed + side, NightstandZ, 0f, TableLampHeight));
                }
                p.Add(Solid("furniture/armchair", cx + 3.2f, 36.6f, -45f));
                p.Add(Solid("furniture/table_small", cx + 3.6f, 39.4f));
                p.Add(Solid("furniture/shelf_A_small", cx + 4.6f, 41.5f, 180f));
                p.Add(Lamp("furniture/lamp_standing", cx + 1.2f, 41.4f));
            }
        }

        /// <summary>
        /// The paintings: one in the corridor, the guest rooms' print over every bed, one or two in each public room
        /// and one in the manager's office, each scene where the constants above put it.
        /// </summary>
        static PaintingSpec[] BuildPaintings() {
            var paintings = new List<PaintingSpec> {
                new(CorridorScene, P(CorridorPaintingXs()[CorridorPaintingWall], CorridorPaintingHeight, CorridorNorthWall - InteriorFace), FacesSouth, CorridorCanvas),
            };
            for (int i = 0; i < GuestRoomCentres.Length; i++)
                paintings.Add(new PaintingSpec(GuestRoomScene, P(GuestRoomCentres[i] - BedOffset, BedPaintingHeight, GuestRoomBackWall - ExteriorFace), FacesSouth, BedCanvas, mirrored: i % 2 == 1));
            foreach (var (x, z, yaw, scene) in PublicPaintings)
                paintings.Add(new PaintingSpec(scene, P(x, PublicPaintingHeight, z), yaw, PublicCanvas));
            paintings.Add(new PaintingSpec(StageScene, P(StagePaintingX, StageTop + PublicPaintingHeight, 30f - InteriorFace), FacesSouth, StageCanvas));
            paintings.Add(new PaintingSpec(OfficeScene, P(48f - InteriorFace, OfficePaintingHeight, DeskZ), FacesWest, OfficeCanvas));
            return paintings.ToArray();
        }

        /// <summary>The guest rooms' names start with this: copies of one room, they count as one for <see cref="CheckPaintings"/>.</summary>
        const string GuestRoomPrefix = "Room ";

        /// <summary>
        /// Fails when a scene hangs twice in one room, or in two rooms (the guest rooms count as one, see the scene
        /// constants above): a guest walking through would meet the same picture again. Called by the builder (not
        /// while the plan's statics are set up: the rooms are in the other part of this class, and may not be yet).
        /// </summary>
        public static void CheckPaintings() {
            RoomSpec RoomOf(PaintingSpec painting) {
                Vector2 at = new(painting.at.x, painting.at.z);
                foreach (RoomSpec room in Rooms)
                    if (room.area.Contains(at))
                        return room;
                throw new System.InvalidOperationException($"[MM] The {painting.scene} painting at plan {at} hangs in no room.");
            }
            static string Suite(RoomSpec room) => room.name.StartsWith(GuestRoomPrefix, System.StringComparison.Ordinal) ? "guest rooms" : room.name;

            foreach (var scene in Paintings.Select(painting => (painting.scene, room: RoomOf(painting))).GroupBy(hung => hung.scene)) {
                string[] suites = scene.Select(hung => Suite(hung.room)).Distinct().ToArray();
                if (suites.Length > 1)
                    throw new System.InvalidOperationException($"[MM] The {scene.Key} painting hangs in the {string.Join(" and the ", suites)}: a scene hangs in one room only, give the others another.");
                string twice = scene.GroupBy(hung => hung.room.name).FirstOrDefault(room => room.Count() > 1)?.Key;
                if (twice != null)
                    throw new System.InvalidOperationException($"[MM] The {scene.Key} painting hangs twice in the {twice}: give the room another scene.");
            }
        }

        /// <summary>The corridor walls between neighbouring guest room doors: half a room either side of each centre.</summary>
        static float[] CorridorPaintingXs() {
            var xs = new float[GuestRoomCentres.Length - 1];
            for (int i = 0; i < xs.Length; i++)
                xs[i] = GuestRoomCentres[i] + GuestRoomWidth * 0.5f;
            return xs;
        }

        static void Garden(List<PropSpec> p) {
            // The drive: a taxi at the door, a car parked, lantern posts down to the gate, each arm reaching over the drive.
            p.Add(Solid("city/car_taxi", 21f, -5f, 90f));
            p.Add(Solid("city/car_sedan", 38f, -8f, -90f));
            p.Add(Tree(PineMedium, 28f, -14f, 0.9f));
            foreach (float x in DriveLanternXs)
            foreach (float z in DriveLanternZs)
                p.Add(Lamp("halloween/post_lantern", x, z, x < 28f ? FacesEast : FacesWest));
            // Lanterns on the front wall between the windows, along the front walk, and street lamps down both side
            // paths, so the outside is never dark.
            foreach (float x in FrontSconces)
                p.Add(Lamp("halloween/lantern_hanging", x, -SconceOut, 180f, SconceHeight));
            foreach (float x in new[] { 5f, 11f, 45f, 51f })
                p.Add(Lamp("halloween/lantern_standing", x, -2.4f));
            // The side paths' lantern posts stand against the garden wall, arms out over the path, so they never come
            // between the camera and a player on the path.
            foreach (float z in new[] { 6f, 22f, 38f }) {
                p.Add(Lamp("halloween/post_lantern", GroundsWest + SidePathLampIn, z, FacesEast));
                p.Add(Lamp("halloween/post_lantern", GroundsEast - SidePathLampIn, z, FacesWest));
            }
            // Small pines along the front, big ones round the gardens, lanterns along the back.
            foreach (float x in new[] { 2f, 8f, 14f, 42f, 48f, 54f })
                p.Add(Shrub(x, -1.2f));
            foreach (var (x, z) in new[] { (-8f, -10f), (64f, -10f), (-8f, 10f), (64f, 8f), (-8f, 34f), (64f, 40f), (8f, 49f), (30f, 49f), (50f, 49f) })
                p.Add(Tree(PineLarge, x, z));
            foreach (var (x, z) in new[] { (-7f, 0f), (-7f, 24f), (-7f, 46f), (63f, 0f), (63f, 26f), (63f, 46f), (20f, 47f), (40f, 47f) })
                p.Add(Lamp("halloween/lantern_standing", x, z));
            p.Add(Solid("city/bench", -9f, 21f, 90f));
            p.Add(Solid("city/bench", 28f, 50f, 180f));
            // The kitchen's service yard by the east door.
            p.Add(Solid("restaurant/crate_carrots", 58f, 15.5f));
            p.Add(Solid("restaurant/crate_onions", 58.4f, 23f));
            p.Add(Solid("city/dumpster", 60f, 13f, 90f));
        }
    }
}
