using System;
using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>The fixed playing field every board is generated inside, in board units centred on 0.</summary>
    public static class DI_Arena {
        public const float HalfWidth = 100f;
        public const float HalfHeight = 74f;
        /// <summary>
        /// Keeps whole base visuals inside the border, not just their centres: the widest role mark
        /// (a factory's gear teeth) reaches about 7 board units from a base's centre.
        /// </summary>
        public const float EdgeClearance = 8f;
        /// <summary>Most bases a board may hold: the backdrop shader's territory array (DI_MAX_TERRITORY).</summary>
        public const int MaxBases = 64;
        /// <summary>Most NPC teams a board may hold: one per NPC colour.</summary>
        public const int MaxNpcTeams = 4;

        public static float InnerHalfWidth => HalfWidth - EdgeClearance;
        public static float InnerHalfHeight => HalfHeight - EdgeClearance;

        public static bool Contains(Vector2 point) =>
            Mathf.Abs(point.x) <= InnerHalfWidth + 0.001f && Mathf.Abs(point.y) <= InnerHalfHeight + 0.001f;
    }

    /// <summary>How a board's bases are laid out and wired.</summary>
    public enum DI_BoardShape {
        /// <summary>Bases scattered over the whole field, each linked to its nearest neighbours.</summary>
        Scatter = 0,
        /// <summary>Clusters of bases joined only by a few long bridges: the bridges are choke points.</summary>
        Islands = 1,
        /// <summary>A rich core inside two rings, joined by spokes.</summary>
        Rings = 2,
        /// <summary>Long parallel lanes with crossings every few bases.</summary>
        Lanes = 3,
        /// <summary>A jittered hex grid: every base has up to six roads.</summary>
        Honeycomb = 4,
    }

    /// <summary>A base's special role on the board (a base has at most one).</summary>
    [Flags]
    public enum DI_BaseKind {
        Plain = 0,
        Turret = 1,
        Super = 2,
        Speed = 4,
        Factory = 8,
        Fortress = 16,
        /// <summary>One end of a warp gate pair: troops step through to the other gate almost at once.</summary>
        Warp = 32,
    }

    /// <summary>
    /// One board a match can be played on: its shape, size, special bases, NPC teams and match length.
    /// The built-in boards are <see cref="DI_BoardLayouts.All"/>; <see cref="DI_BoardGenerator"/> turns a
    /// layout and a seed into a concrete board, so the same board name still plays differently every match.
    /// </summary>
    [Serializable]
    public sealed class DI_BoardLayout {
        [Tooltip("Stable id sent to clients and used in votes; never rename a shipped id.")]
        public string id;
        public string title;
        [Tooltip("One line for the board vote and the HUD.")]
        public string tagline;
        [Tooltip("Theme icon name (Tools/UIIcons/icons.json).")]
        public string icon;
        public DI_BoardShape shape;
        [Range(8, DI_Arena.MaxBases)] public int baseCount = 32;
        [Range(1, DI_Arena.MaxNpcTeams)] public int npcTeams = 4;
        [Tooltip("Match length on this board, before the runner's time limit caps it.")]
        [Min(30)] public int matchSeconds = 480;
        [Tooltip("Closest two base centres may be (board units).")]
        [Min(8f)] public float minSpacing = 12f;

        [Header("Roads (Scatter, Islands, Honeycomb)")]
        [Tooltip("Nearest bases each base gets a road to (within its region).")]
        [Range(1, 8)] public int linksPerBase = 6;
        [Tooltip("Longest local road.")]
        [Min(12f)] public float maxLinkLength = 65f;

        [Header("Shape")]
        [Tooltip("Islands: island count (5 or more puts one in the middle). Lanes: lane count.")]
        [Range(1, 8)] public int regions = 1;
        [Tooltip("Islands: island radius. Honeycomb: smallest distance between neighbouring cells (the grid widens to fill the arena).")]
        [Min(8f)] public float regionSize = 20f;
        [Tooltip("Islands: outer islands further apart than this get no bridge of their own.")]
        [Min(0f)] public float maxBridgeLength = 110f;
        [Tooltip("Rings: bases in the core. Lanes: a crossing every this many bases.")]
        [Min(1)] public int shapeDetail = 3;

        [Header("Special bases")]
        [Range(0, 2)] public int turrets = 2;
        [Range(0, 2)] public int superBases = 2;
        [Range(0, 6)] public int speedBases = 4;
        [Range(0, DI_BoardGenerator.MaxObjectives)] public int factories = 2;
        [Range(0, DI_BoardGenerator.MaxObjectives)] public int fortresses = 2;
        [Tooltip("Warp gate pairs: two far-apart bases joined by a warp, crossed in a blink (see DI_Rules.WarpLegLength).")]
        [Range(0, DI_BoardGenerator.MaxWarpPairs)] public int warpPairs;
        [Tooltip("Super bases sit this far above and below the centre (share of the half height); 0 puts them in the middle.")]
        [Range(0f, 1f)] public float superSpread = 0.47f;

        public int SpecialCount => turrets + superBases + speedBases + factories + fortresses + warpPairs * 2;

        /// <summary>The numbers that matter, as one short line: "32 bases · 8 min · 4 bots".</summary>
        public string Stats =>
            $"{baseCount} bases  ·  {Mathf.CeilToInt(matchSeconds / 60f)} min  ·  {npcTeams} bot{(npcTeams == 1 ? "" : "s")}";

        /// <summary>The vote line: tagline plus <see cref="Stats"/>.</summary>
        public string Describe() => $"{tagline} {Stats}.";

        public override string ToString() => id;
    }

    /// <summary>The built-in boards, in rotation order.</summary>
    public static class DI_BoardLayouts {
        public const string OpenFieldId = "open_field";
        /// <summary>Title of the next-board vote; the client draws its own board vote panel for it.</summary>
        public const string VoteTitle = "Next board";
        public const string VoteDescription = "Most votes wins.";

        static readonly DI_BoardLayout[] all = {
            new() {
                id = OpenFieldId, title = "Open Field", icon = "explore", shape = DI_BoardShape.Scatter,
                tagline = "Classic scatter.",
                baseCount = 32, npcTeams = 4, matchSeconds = 480,
            },
            new() {
                id = "archipelago", title = "Archipelago", icon = "mountains", shape = DI_BoardShape.Islands,
                tagline = "Hold the bridges.",
                baseCount = 32, npcTeams = 4, matchSeconds = 480, minSpacing = 11f,
                linksPerBase = 3, maxLinkLength = 32f, regions = 5, regionSize = 21f, maxBridgeLength = 110f,
                superSpread = 0f,
            },
            new() {
                id = "halo", title = "Halo", icon = "hub", shape = DI_BoardShape.Rings,
                tagline = "Fight for the core.",
                baseCount = 34, npcTeams = 4, matchSeconds = 480, shapeDetail = 4, superSpread = 0f,
            },
            new() {
                id = "three_lanes", title = "Three Lanes", icon = "trending_up", shape = DI_BoardShape.Lanes,
                tagline = "Push and flank.",
                baseCount = 33, npcTeams = 4, matchSeconds = 480, regions = 3, shapeDetail = 3, speedBases = 3,
            },
            new() {
                id = "honeycomb", title = "Honeycomb", icon = "castle", shape = DI_BoardShape.Honeycomb,
                tagline = "Fronts everywhere.",
                baseCount = 36, npcTeams = 4, matchSeconds = 480, regionSize = 25f,
                linksPerBase = 6, maxLinkLength = 45f,
            },
            new() {
                id = "skirmish", title = "Skirmish", icon = "crossed_swords", shape = DI_BoardShape.Scatter,
                tagline = "Small and fast.",
                baseCount = 22, npcTeams = 2, matchSeconds = 300, minSpacing = 14f, linksPerBase = 4, maxLinkLength = 55f,
                superBases = 1, speedBases = 2, factories = 1, fortresses = 1,
            },
            new() {
                id = "grand_frontier", title = "Grand Frontier", icon = "flag_objective", shape = DI_BoardShape.Scatter,
                tagline = "Huge and rich.",
                baseCount = 46, npcTeams = 4, matchSeconds = 720, minSpacing = 11f, linksPerBase = 5, maxLinkLength = 50f,
                factories = 4, fortresses = 4, warpPairs = 1,
            },
            new() {
                id = "gauntlet", title = "Gauntlet", icon = "trending_up", shape = DI_BoardShape.Lanes,
                tagline = "Five lanes, no rest.",
                baseCount = 40, npcTeams = 4, matchSeconds = 540, regions = 5, shapeDetail = 4, speedBases = 5,
                turrets = 1, superBases = 1,
            },
            new() {
                id = "stronghold", title = "Stronghold", icon = "castle", shape = DI_BoardShape.Islands,
                tagline = "Every island a fortress.",
                baseCount = 36, npcTeams = 3, matchSeconds = 540, minSpacing = 11f,
                linksPerBase = 3, maxLinkLength = 32f, regions = 6, regionSize = 19f, maxBridgeLength = 120f,
                superSpread = 0f, fortresses = 4, factories = 1, turrets = 2,
            },
            new() {
                id = "foundry", title = "Foundry", icon = "barracks", shape = DI_BoardShape.Honeycomb,
                tagline = "Factories feed the war.",
                baseCount = 38, npcTeams = 4, matchSeconds = 540, regionSize = 24f,
                linksPerBase = 6, maxLinkLength = 45f, factories = 4, fortresses = 1,
            },
            new() {
                id = "duel", title = "Duel", icon = "crossed_swords", shape = DI_BoardShape.Rings,
                tagline = "One rival, one core.",
                baseCount = 24, npcTeams = 1, matchSeconds = 240, shapeDetail = 3, superSpread = 0f,
                turrets = 1, superBases = 1, speedBases = 2, factories = 1, fortresses = 1,
            },
            new() {
                id = "wormhole", title = "Wormhole", icon = "compass", shape = DI_BoardShape.Islands,
                tagline = "Warp across the void.",
                baseCount = 32, npcTeams = 3, matchSeconds = 480, minSpacing = 11f,
                linksPerBase = 3, maxLinkLength = 32f, regions = 4, regionSize = 23f, maxBridgeLength = 150f,
                superSpread = 0f, superBases = 1, speedBases = 2, warpPairs = 2,
            },
            new() {
                id = "nexus", title = "Nexus", icon = "radar_sweep", shape = DI_BoardShape.Rings,
                tagline = "Warp past the rings.",
                baseCount = 30, npcTeams = 3, matchSeconds = 420, shapeDetail = 3, superSpread = 0f,
                superBases = 1, speedBases = 2, factories = 2, fortresses = 0, warpPairs = 1,
            },
            new() {
                id = "badlands", title = "Badlands", icon = "crosshair", shape = DI_BoardShape.Honeycomb,
                tagline = "Turrets hold the middle.",
                baseCount = 30, npcTeams = 2, matchSeconds = 360, regionSize = 26f,
                linksPerBase = 6, maxLinkLength = 48f, turrets = 2, superBases = 0, speedBases = 4,
                factories = 0, fortresses = 2,
            },
        };

        public static IReadOnlyList<DI_BoardLayout> All => all;

        /// <summary>The layout with <paramref name="id"/>, or null.</summary>
        public static DI_BoardLayout Find(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (DI_BoardLayout layout in all)
                if (layout.id == id) return layout;
            return null;
        }

        /// <summary>The layout titled <paramref name="title"/> (vote options carry titles), or null.</summary>
        public static DI_BoardLayout FindByTitle(string title) {
            if (string.IsNullOrEmpty(title)) return null;
            foreach (DI_BoardLayout layout in all)
                if (layout.title == title) return layout;
            return null;
        }

        public static int IndexOf(string id) {
            for (int i = 0; i < all.Length; i++)
                if (all[i].id == id) return i;
            return -1;
        }

        /// <summary>
        /// Up to <paramref name="count"/> distinct board indexes for a vote, never the one just played
        /// (unless nothing else exists), in a random order from <paramref name="random"/>.
        /// </summary>
        public static int[] VoteOptions(int count, int lastPlayed, System.Random random) {
            var pool = new List<int>(all.Length);
            for (int i = 0; i < all.Length; i++)
                if (i != lastPlayed) pool.Add(i);
            if (pool.Count == 0 && all.Length > 0) pool.Add(Mathf.Clamp(lastPlayed, 0, all.Length - 1));
            for (int i = pool.Count - 1; i > 0; i--) {
                int j = random.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            int take = Mathf.Clamp(count, 0, pool.Count);
            return pool.GetRange(0, take).ToArray();
        }
    }

    /// <summary>A generated board: base positions, roads, special roles and where teams may start.</summary>
    public sealed class DI_BoardPlan {
        public Vector2[] positions;
        /// <summary>Roads as (lower index, higher index) pairs, each once.</summary>
        public Vector2Int[] links;
        public DI_BaseKind[] kinds;
        /// <summary>False for bases no team may start on (cores, the middle island).</summary>
        public bool[] spawnable;
        /// <summary>
        /// The other gate of each warp gate (-1 for every other base). Each pair's warp is also in
        /// <see cref="links"/>, so everything that walks roads can cross it.
        /// </summary>
        public int[] warpPartners;

        public int Count => positions.Length;
    }

    /// <summary>
    /// Builds a <see cref="DI_BoardPlan"/> from a <see cref="DI_BoardLayout"/> and a seed. Pure and
    /// deterministic (a seed always gives the same board), so the rules can be tested without a server.
    /// Every board is guaranteed to be connected, inside the arena and at the layout's spacing (save
    /// for the rare top-up base placed at a slightly smaller spacing when a shape cannot fit them all).
    /// </summary>
    public static class DI_BoardGenerator {
        /// <summary>Factory and fortress objectives per board.</summary>
        public const int MaxObjectives = 4;
        /// <summary>Warp gate pairs per board: one per diagonal.</summary>
        public const int MaxWarpPairs = 2;
        /// <summary>A road may not pass closer than this to another base's centre.</summary>
        public const float RoadClearance = 4.5f;
        const int PlacementAttempts = 4000;
        // Top-up bases relax the spacing by this factor at each try, so a crowded board still gets every base.
        const float SpacingRelaxation = 0.9f;
        const int SpacingRelaxSteps = 4;

        // Special-base objectives as shares of the inner half-extents. Factories take one diagonal's
        // corners first, fortresses the other, then the edge midpoints, so no two specials share a point.
        const float TurretSpread = 0.35f;
        const float SpeedEdgeInset = 20f;
        const float ObjectiveCornerX = 0.62f;
        const float ObjectiveCornerY = 0.57f;
        const float ObjectiveEdge = 0.8f;
        static readonly Vector2[] FactoryObjectives = {
            Objective(-ObjectiveCornerX, ObjectiveCornerY), Objective(ObjectiveCornerX, -ObjectiveCornerY),
            Objective(-ObjectiveEdge, 0f), Objective(ObjectiveEdge, 0f),
        };
        static readonly Vector2[] FortressObjectives = {
            Objective(-ObjectiveCornerX, -ObjectiveCornerY), Objective(ObjectiveCornerX, ObjectiveCornerY),
            Objective(0f, ObjectiveEdge), Objective(0f, -ObjectiveEdge),
        };

        // Rings: radii as shares of the inner half-extents, the core's radius in board units, and how
        // much each ring base may wander off its slot.
        const float InnerRingRadius = 0.48f;
        const float OuterRingRadius = 0.9f;
        const float InnerRingShare = 0.4f;
        const float CoreRadius = 9f;
        const float RingAngleJitter = 0.15f;
        const float RingRadiusJitter = 2f;
        // Lanes: the outer lanes' distance from the middle (share of the inner half height) and jitter.
        const float LaneSpread = 0.7f;
        const float LaneJitterX = 3f;
        const float LaneJitterY = 5f;
        // Honeycomb jitter (board units).
        const float CellJitter = 1.5f;
        const float HexRowFactor = 0.8660254f;
        // A honeycomb road reaches the six neighbours but not the next ring out.
        const float HexLinkReach = 1.2f;
        // Honeycomb cells widen in steps of this factor until one more step would leave too few cells.
        const float HoneycombGrowth = 1.01f;

        // Warp gates sit near opposite corners, one pair per diagonal, so every warp crosses the board.
        const float WarpCornerX = 0.9f;
        const float WarpCornerY = 0.85f;
        // Gates are picked among this many bases nearest each corner, for the clearest line between them.
        const int WarpCandidates = 12;
        /// <summary>A warp's line keeps at least this far from every other base's centre when the board allows it.</summary>
        public const float WarpClearance = 7f;
        // Board units of objective distance one unit of clearance is worth when picking gates.
        const float WarpClearanceWeight = 3f;
        // Penalties when picking gates, largest first: a line through a base, a warp too short to cross the board,
        // a gate inside a turret's range, a line over a base's drawn rim. Each outweighs every smaller concern put together.
        const float BlockedWarpPenalty = 10000f;
        const float ShortWarpPenalty = 7500f;
        const float CoveredGatePenalty = 6000f;
        const float RimWarpPenalty = 5000f;
        /// <summary>Clearance from a base's centre that keeps a warp line off its drawn rim.</summary>
        public const float WarpRimClearance = 7f;
        /// <summary>A warp is at least this long when the board allows it (most of a board's width).</summary>
        public const float MinWarpLength = DI_Arena.HalfWidth;
        // Board units of objective distance one unit of turret-circle crossing costs.
        const float WarpTurretWeight = 1.5f;
        static readonly Vector2[][] WarpObjectives = {
            new[] { Objective(-WarpCornerX, WarpCornerY), Objective(WarpCornerX, -WarpCornerY) },
            new[] { Objective(-WarpCornerX, -WarpCornerY), Objective(WarpCornerX, WarpCornerY) },
        };

        static Vector2 Objective(float x, float y) => new(x * DI_Arena.HalfWidth, y * DI_Arena.HalfHeight);

        public static DI_BoardPlan Generate(DI_BoardLayout layout, int seed) {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var random = new System.Random(seed);
            var board = new Builder(layout, random);
            switch (layout.shape) {
                case DI_BoardShape.Islands: board.BuildIslands(); break;
                case DI_BoardShape.Rings: board.BuildRings(); break;
                case DI_BoardShape.Lanes: board.BuildLanes(); break;
                case DI_BoardShape.Honeycomb: board.BuildHoneycomb(); break;
                default: board.BuildScatter(); break;
            }
            board.TopUp();
            board.Connect();
            return board.Finish();
        }

        sealed class Builder {
            readonly DI_BoardLayout layout;
            readonly System.Random random;
            readonly List<Vector2> points = new();
            readonly List<int> regions = new();
            readonly List<bool> spawnable = new();
            readonly List<Vector2Int> links = new();
            readonly HashSet<long> linkKeys = new();

            public Builder(DI_BoardLayout layout, System.Random random) {
                this.layout = layout;
                this.random = random;
            }

            float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            int Target => Mathf.Clamp(layout.baseCount, 1, DI_Arena.MaxBases);

            // ---------------------------------------------------------------- shapes

            public void BuildScatter() {
                Scatter(Target, 0, Vector2.zero, DI_Arena.InnerHalfWidth, DI_Arena.InnerHalfHeight, layout.minSpacing);
                LinkSpanningTree();
                LinkNearest(layout.linksPerBase, layout.maxLinkLength);
            }

            public void BuildIslands() {
                int islands = Mathf.Max(1, layout.regions);
                bool middle = islands >= 5;
                int outer = middle ? islands - 1 : islands;
                float radius = layout.regionSize;
                var centres = new List<Vector2>();
                if (middle) centres.Add(Vector2.zero);
                float reachX = DI_Arena.InnerHalfWidth - radius, reachY = DI_Arena.InnerHalfHeight - radius;
                for (int i = 0; i < outer; i++) {
                    // Spread round the rectangle, starting on the diagonals: four islands sit in the corners.
                    float angle = Mathf.PI * 0.25f + Mathf.PI * 2f * i / outer;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    direction /= Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                    centres.Add(new Vector2(direction.x * reachX, direction.y * reachY));
                }

                int share = Target / centres.Count, extra = Target % centres.Count;
                for (int island = 0; island < centres.Count; island++) {
                    int count = share + (island < extra ? 1 : 0);
                    // The middle island is the prize, not a start.
                    Disc(count, island, centres[island], radius, layout.minSpacing, !(middle && island == 0));
                }

                LinkNearest(layout.linksPerBase, layout.maxLinkLength, sameRegion: true);
                for (int a = 0; a < centres.Count; a++)
                    for (int b = a + 1; b < centres.Count; b++) {
                        bool hub = middle && a == 0;
                        if (hub || Vector2.Distance(centres[a], centres[b]) <= layout.maxBridgeLength)
                            Bridge(a, b);
                    }
            }

            public void BuildRings() {
                int core = Mathf.Clamp(layout.shapeDetail, 1, Target);
                int inner = Mathf.RoundToInt((Target - core) * InnerRingShare);
                int outer = Target - core - inner;
                for (int i = 0; i < core; i++) {
                    float angle = Mathf.PI * 2f * i / core + Mathf.PI * 0.25f;
                    Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (core == 1 ? 0f : CoreRadius), 0, false);
                }
                Ring(inner, 1, InnerRingRadius);
                Ring(outer, 2, OuterRingRadius);

                LinkNearest(2, layout.maxLinkLength, sameRegion: true, region: 0);
                Chain(1, true);
                Chain(2, true);
                Spokes(0, 1, 1, true);
                Spokes(1, 2, 2, true);
            }

            public void BuildLanes() {
                int lanes = Mathf.Max(1, layout.regions);
                int share = Target / lanes, extra = Target % lanes;
                for (int lane = 0; lane < lanes; lane++) {
                    int count = share + (lane < extra ? 1 : 0);
                    float y = lanes == 1 ? 0f : Mathf.Lerp(-LaneSpread, LaneSpread, (float)lane / (lanes - 1)) * DI_Arena.InnerHalfHeight;
                    for (int i = 0; i < count; i++) {
                        float x = count == 1 ? 0f : Mathf.Lerp(-DI_Arena.InnerHalfWidth, DI_Arena.InnerHalfWidth, (float)i / (count - 1));
                        Vector2 candidate = Clamp(new Vector2(x + Next(-LaneJitterX, LaneJitterX), y + Next(-LaneJitterY, LaneJitterY)));
                        if (Clear(candidate, layout.minSpacing))
                            Add(candidate, lane, true);
                    }
                }
                for (int lane = 0; lane < lanes; lane++)
                    Chain(lane, false);
                for (int lane = 0; lane + 1 < lanes; lane++)
                    Spokes(lane, lane + 1, Mathf.Max(1, layout.shapeDetail), false);
            }

            public void BuildHoneycomb() {
                float cell = HoneycombCell(Target, Mathf.Max(layout.minSpacing, layout.regionSize));
                List<Vector2> cells = HexCells(cell);
                ThinOut(cells, cells.Count - Target, cell * HexLinkReach);
                foreach (Vector2 centre in cells) {
                    Vector2 candidate = Clamp(centre + new Vector2(Next(-CellJitter, CellJitter), Next(-CellJitter, CellJitter)));
                    if (Clear(candidate, layout.minSpacing))
                        Add(candidate, 0, true);
                }
                LinkNearest(layout.linksPerBase, Mathf.Min(layout.maxLinkLength, cell * HexLinkReach));
            }

            /// <summary>
            /// The widest cell whose grid still holds <paramref name="target"/> bases, so the honeycomb fills
            /// the whole arena with as few gaps as possible (never tighter than <paramref name="minCell"/>).
            /// </summary>
            static float HoneycombCell(int target, float minCell) {
                float cell = minCell;
                while (HexCells(cell * HoneycombGrowth).Count >= target)
                    cell *= HoneycombGrowth;
                return cell;
            }

            /// <summary>Hex grid cell centres inside the arena; every row is centred, odd rows offset by half a cell.</summary>
            static List<Vector2> HexCells(float cell) {
                float row = cell * HexRowFactor;
                int rows = Mathf.FloorToInt(2f * DI_Arena.InnerHalfHeight / row) + 1;
                float top = (rows - 1) * row * 0.5f;
                var cells = new List<Vector2>();
                for (int r = 0; r < rows; r++) {
                    float width = 2f * DI_Arena.InnerHalfWidth - (r % 2 == 0 ? 0f : cell);
                    int columns = Mathf.FloorToInt(width / cell) + 1;
                    float left = -(columns - 1) * cell * 0.5f;
                    for (int c = 0; c < columns; c++)
                        cells.Add(new Vector2(left + c * cell, top - r * row));
                }
                return cells;
            }

            /// <summary>
            /// Removes <paramref name="count"/> random cells, never two within <paramref name="reach"/> of each
            /// other while that is possible, so each gap is a short detour rather than a hole in the board.
            /// </summary>
            void ThinOut(List<Vector2> cells, int count, float reach) {
                if (count <= 0) return;
                var order = new List<int>(cells.Count);
                for (int i = 0; i < cells.Count; i++) order.Add(i);
                for (int i = order.Count - 1; i > 0; i--) {
                    int j = random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                var removed = new List<int>();
                float reachSquared = reach * reach;
                foreach (int index in order) {
                    if (removed.Count >= count) break;
                    bool nextToGap = false;
                    foreach (int gap in removed)
                        if ((cells[gap] - cells[index]).sqrMagnitude <= reachSquared) { nextToGap = true; break; }
                    if (!nextToGap) removed.Add(index);
                }
                foreach (int index in order) {
                    if (removed.Count >= count) break;
                    if (!removed.Contains(index)) removed.Add(index);
                }
                removed.Sort();
                for (int i = removed.Count - 1; i >= 0; i--)
                    cells.RemoveAt(removed[i]);
            }

            // ---------------------------------------------------------------- placement

            void Add(Vector2 point, int region, bool canSpawn) {
                points.Add(point);
                regions.Add(region);
                spawnable.Add(canSpawn);
            }

            bool Clear(Vector2 candidate, float spacing) {
                float squared = spacing * spacing;
                foreach (Vector2 point in points)
                    if ((point - candidate).sqrMagnitude < squared)
                        return false;
                return true;
            }

            static Vector2 Clamp(Vector2 point) => new(
                Mathf.Clamp(point.x, -DI_Arena.InnerHalfWidth, DI_Arena.InnerHalfWidth),
                Mathf.Clamp(point.y, -DI_Arena.InnerHalfHeight, DI_Arena.InnerHalfHeight));

            void Scatter(int count, int region, Vector2 centre, float halfWidth, float halfHeight, float spacing, bool canSpawn = true) {
                int placed = 0;
                for (int attempt = 0; placed < count && attempt < PlacementAttempts; attempt++) {
                    Vector2 candidate = Clamp(centre + new Vector2(Next(-halfWidth, halfWidth), Next(-halfHeight, halfHeight)));
                    if (!Clear(candidate, spacing))
                        continue;
                    Add(candidate, region, canSpawn);
                    placed++;
                }
            }

            void Disc(int count, int region, Vector2 centre, float radius, float spacing, bool canSpawn) {
                int placed = 0;
                for (int attempt = 0; placed < count && attempt < PlacementAttempts; attempt++) {
                    float angle = Next(0f, Mathf.PI * 2f);
                    // sqrt keeps the density even across the disc.
                    float distance = radius * Mathf.Sqrt((float)random.NextDouble());
                    Vector2 candidate = Clamp(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance);
                    if (!Clear(candidate, spacing))
                        continue;
                    Add(candidate, region, canSpawn);
                    placed++;
                }
            }

            void Ring(int count, int region, float share) {
                float startAngle = Next(0f, Mathf.PI * 2f);
                for (int i = 0; i < count; i++) {
                    float angle = startAngle + Mathf.PI * 2f * (i + Next(-RingAngleJitter, RingAngleJitter)) / count;
                    float jitter = Next(-RingRadiusJitter, RingRadiusJitter);
                    var candidate = new Vector2(
                        Mathf.Cos(angle) * (share * DI_Arena.InnerHalfWidth + jitter),
                        Mathf.Sin(angle) * (share * DI_Arena.InnerHalfHeight + jitter));
                    candidate = Clamp(candidate);
                    if (Clear(candidate, layout.minSpacing))
                        Add(candidate, region, true);
                }
            }

            /// <summary>Places any bases a shape could not fit anywhere on the field, relaxing the spacing a little if it must.</summary>
            public void TopUp() {
                float spacing = layout.minSpacing;
                for (int step = 0; step <= SpacingRelaxSteps && points.Count < Target; step++) {
                    Scatter(Target - points.Count, -1, Vector2.zero, DI_Arena.InnerHalfWidth, DI_Arena.InnerHalfHeight, spacing);
                    spacing *= SpacingRelaxation;
                }
            }

            // ---------------------------------------------------------------- roads

            bool AddLink(int a, int b) {
                if (a == b) return false;
                int low = Mathf.Min(a, b), high = Mathf.Max(a, b);
                if (!linkKeys.Add(((long)low << 32) | (uint)high)) return false;
                links.Add(new Vector2Int(low, high));
                return true;
            }

            /// <summary>True when the road from <paramref name="a"/> to <paramref name="b"/> would run through another base.</summary>
            bool Blocked(int a, int b) => PassesThroughBase(points, a, b);

            /// <summary>Prim's minimum spanning tree: connected without long roads crossing the board.</summary>
            void LinkSpanningTree() {
                if (points.Count == 0) return;
                var connected = new HashSet<int> { 0 };
                while (connected.Count < points.Count) {
                    int source = -1, target = -1;
                    float shortest = float.MaxValue;
                    foreach (int i in connected)
                        for (int j = 0; j < points.Count; j++) {
                            if (connected.Contains(j)) continue;
                            float distance = (points[i] - points[j]).sqrMagnitude;
                            if (distance < shortest) {
                                shortest = distance;
                                source = i;
                                target = j;
                            }
                        }
                    if (target < 0) break;
                    AddLink(source, target);
                    connected.Add(target);
                }
            }

            /// <summary>Each base's nearest neighbours within reach, skipping roads that would run through a base.</summary>
            void LinkNearest(int perBase, float maxLength, bool sameRegion = false, int region = int.MinValue) {
                var neighbours = new List<int>();
                for (int i = 0; i < points.Count; i++) {
                    if (region != int.MinValue && regions[i] != region) continue;
                    neighbours.Clear();
                    for (int j = 0; j < points.Count; j++)
                        if (i != j && (!sameRegion || regions[j] == regions[i]))
                            neighbours.Add(j);
                    Vector2 from = points[i];
                    neighbours.Sort((a, b) => (from - points[a]).sqrMagnitude.CompareTo((from - points[b]).sqrMagnitude));
                    for (int n = 0; n < Mathf.Min(perBase, neighbours.Count); n++) {
                        int j = neighbours[n];
                        if (Vector2.Distance(from, points[j]) <= maxLength && !Blocked(i, j))
                            AddLink(i, j);
                    }
                }
            }

            List<int> Members(int region) {
                var members = new List<int>();
                for (int i = 0; i < points.Count; i++)
                    if (regions[i] == region) members.Add(i);
                return members;
            }

            /// <summary>Links a region's bases one after another: by angle round the centre (a ring) or left to right (a lane).</summary>
            void Chain(int region, bool loop) {
                List<int> members = Members(region);
                SortMembers(members, loop);
                for (int i = 0; i + 1 < members.Count; i++)
                    AddLink(members[i], members[i + 1]);
                if (loop && members.Count > 2)
                    AddLink(members[members.Count - 1], members[0]);
            }

            /// <summary>
            /// Every <paramref name="stride"/>-th base of <paramref name="from"/> (in ring or lane order) gets
            /// a road to its nearest clear base in <paramref name="to"/>.
            /// </summary>
            void Spokes(int from, int to, int stride, bool byAngle) {
                List<int> sources = Members(from), targets = Members(to);
                if (targets.Count == 0) return;
                SortMembers(sources, byAngle);
                for (int i = 0; i < sources.Count; i += Mathf.Max(1, stride)) {
                    int source = sources[i];
                    int best = NearestClear(source, targets);
                    if (best >= 0) AddLink(source, best);
                }
            }

            void SortMembers(List<int> members, bool byAngle) {
                if (byAngle)
                    members.Sort((a, b) => Mathf.Atan2(points[a].y, points[a].x).CompareTo(Mathf.Atan2(points[b].y, points[b].x)));
                else
                    members.Sort((a, b) => points[a].x.CompareTo(points[b].x));
            }

            int NearestClear(int source, List<int> candidates) {
                int best = -1;
                float shortest = float.MaxValue;
                foreach (int candidate in candidates) {
                    float distance = (points[source] - points[candidate]).sqrMagnitude;
                    if (distance < shortest && !Blocked(source, candidate)) {
                        shortest = distance;
                        best = candidate;
                    }
                }
                return best;
            }

            /// <summary>The shortest clear road between two regions.</summary>
            void Bridge(int regionA, int regionB) {
                List<int> a = Members(regionA), b = Members(regionB);
                int bestA = -1, bestB = -1;
                float shortest = float.MaxValue;
                foreach (int i in a)
                    foreach (int j in b) {
                        float distance = (points[i] - points[j]).sqrMagnitude;
                        if (distance < shortest && !Blocked(i, j)) {
                            shortest = distance;
                            bestA = i;
                            bestB = j;
                        }
                    }
                if (bestA >= 0) AddLink(bestA, bestB);
            }

            /// <summary>
            /// Joins any separate pieces with the shortest road between them (a clear road when one
            /// exists), so every base can reach every other whatever the shape produced.
            /// </summary>
            public void Connect() {
                int count = points.Count;
                var parent = new int[count];
                for (int i = 0; i < count; i++) parent[i] = i;
                int Find(int x) {
                    while (parent[x] != x) x = parent[x] = parent[parent[x]];
                    return x;
                }
                int pieces = count;
                foreach (Vector2Int link in links) {
                    int a = Find(link.x), b = Find(link.y);
                    if (a == b) continue;
                    parent[a] = b;
                    pieces--;
                }
                while (pieces > 1) {
                    int bestA = -1, bestB = -1;
                    float shortest = float.MaxValue;
                    bool bestClear = false;
                    for (int i = 0; i < count; i++)
                        for (int j = i + 1; j < count; j++) {
                            if (Find(i) == Find(j)) continue;
                            bool clear = !Blocked(i, j);
                            float distance = (points[i] - points[j]).sqrMagnitude;
                            // A clear road always beats one through a base; then the shorter one wins.
                            if (clear && !bestClear || clear == bestClear && distance < shortest) {
                                shortest = distance;
                                bestA = i;
                                bestB = j;
                                bestClear = clear;
                            }
                        }
                    if (bestA < 0) break;
                    AddLink(bestA, bestB);
                    parent[Find(bestA)] = Find(bestB);
                    pieces--;
                }
            }

            // ---------------------------------------------------------------- specials

            public DI_BoardPlan Finish() {
                var kinds = new DI_BaseKind[points.Count];
                float turretX = TurretSpread * DI_Arena.HalfWidth;
                for (int t = 0; t < layout.turrets; t++)
                    Assign(kinds, DI_BaseKind.Turret, new Vector2(layout.turrets == 1 ? 0f : (t == 0 ? -turretX : turretX), 0f));
                float superY = layout.superSpread * DI_Arena.HalfHeight;
                for (int s = 0; s < layout.superBases; s++)
                    Assign(kinds, DI_BaseKind.Super, new Vector2(0f, layout.superBases == 1 ? 0f : (s == 0 ? -superY : superY)));
                float speedReach = DI_Arena.HalfWidth - SpeedEdgeInset;
                for (int s = 0; s < layout.speedBases; s++)
                    Assign(kinds, DI_BaseKind.Speed, new Vector2(
                        layout.speedBases > 1 ? Mathf.Lerp(-speedReach, speedReach, (float)s / (layout.speedBases - 1)) : 0f, 0f));
                for (int f = 0; f < Mathf.Min(layout.factories, FactoryObjectives.Length); f++)
                    Assign(kinds, DI_BaseKind.Factory, FactoryObjectives[f]);
                for (int f = 0; f < Mathf.Min(layout.fortresses, FortressObjectives.Length); f++)
                    Assign(kinds, DI_BaseKind.Fortress, FortressObjectives[f]);
                int[] partners = AssignWarps(kinds);

                return new DI_BoardPlan {
                    positions = points.ToArray(),
                    links = links.ToArray(),
                    kinds = kinds,
                    spawnable = spawnable.ToArray(),
                    warpPartners = partners,
                };
            }

            /// <summary>
            /// Turns a base near each end of a corner-to-corner diagonal into a gate and joins the two with a warp;
            /// each warp takes whichever unused diagonal has the clearest line. Runs after <see cref="Connect"/>,
            /// so a board never relies on a warp to be connected.
            /// </summary>
            int[] AssignWarps(DI_BaseKind[] kinds) {
                var partners = new int[points.Count];
                for (int i = 0; i < partners.Length; i++) partners[i] = -1;
                var usedDiagonals = new bool[WarpObjectives.Length];
                for (int pair = 0; pair < Mathf.Min(layout.warpPairs, WarpObjectives.Length); pair++) {
                    int a = -1, b = -1, diagonal = -1;
                    float bestScore = float.NegativeInfinity;
                    for (int d = 0; d < WarpObjectives.Length; d++) {
                        if (usedDiagonals[d] ||
                            !PickWarpEnds(kinds, WarpObjectives[d][0], WarpObjectives[d][1], out int da, out int db, out float score) ||
                            score <= bestScore)
                            continue;
                        (a, b, diagonal, bestScore) = (da, db, d, score);
                    }
                    if (diagonal < 0)
                        break; // Too few plain bases left for both ends: a lone gate would lead nowhere.
                    usedDiagonals[diagonal] = true;
                    kinds[a] = kinds[b] = DI_BaseKind.Warp;
                    partners[a] = b;
                    partners[b] = a;
                    AddLink(a, b);
                }
                return partners;
            }

            /// <summary>
            /// The two gates of a warp: among the plain bases nearest each objective, a pair whose line keeps
            /// <see cref="RoadClearance"/> from every other base, preferring more clearance (up to
            /// <see cref="WarpClearance"/>) and then the pair nearest the objectives.
            /// A warp is drawn as a line across the board and must not look like it runs through a base.
            /// </summary>
            bool PickWarpEnds(DI_BaseKind[] kinds, Vector2 objectiveA, Vector2 objectiveB,
                out int bestA, out int bestB, out float bestScore) {
                List<int> nearA = NearestPlain(kinds, objectiveA), nearB = NearestPlain(kinds, objectiveB);
                bestA = bestB = -1;
                bestScore = float.NegativeInfinity;
                foreach (int a in nearA)
                    foreach (int b in nearB) {
                        if (a == b) continue;
                        float clearance = Clearance(points, a, b);
                        // A line through a base reads as a road into it: any clear pair beats every blocked one,
                        // and a line clear of the drawn base rims beats one that only misses their centres.
                        float score = Mathf.Min(WarpClearance, clearance) * WarpClearanceWeight -
                            Vector2.Distance(points[a], objectiveA) - Vector2.Distance(points[b], objectiveB) -
                            TurretCrossing(kinds, a, b) * WarpTurretWeight -
                            (clearance < RoadClearance ? BlockedWarpPenalty : 0f) -
                            (clearance < WarpRimClearance ? RimWarpPenalty : 0f) -
                            // A gate under a turret would have its arrivals shot the moment they land.
                            (InTurretRange(kinds, a) || InTurretRange(kinds, b) ? CoveredGatePenalty : 0f) -
                            // A warp is a shortcut across the board; a short one is just a road with a gate on it.
                            (Vector2.Distance(points[a], points[b]) < MinWarpLength ? ShortWarpPenalty : 0f);
                        if (score > bestScore) {
                            bestScore = score;
                            bestA = a;
                            bestB = b;
                        }
                    }
                return bestA >= 0;
            }

            /// <summary>
            /// How deep the line from <paramref name="a"/> to <paramref name="b"/> cuts into turret circles, summed
            /// over turrets: a warp drawn across a turret's ring reads as running through its fire.
            /// </summary>
            float TurretCrossing(DI_BaseKind[] kinds, int a, int b) {
                Vector2 start = points[a], direction = points[b] - start;
                float depth = 0f;
                for (int i = 0; i < points.Count; i++) {
                    if (kinds[i] != DI_BaseKind.Turret)
                        continue;
                    float along = Mathf.Clamp01(Vector2.Dot(points[i] - start, direction) / Mathf.Max(0.001f, direction.sqrMagnitude));
                    depth += Mathf.Max(0f, DI_Rules.DefaultTurretRange - Vector2.Distance(points[i], start + direction * along));
                }
                return depth;
            }

            /// <summary>Up to <see cref="WarpCandidates"/> plain bases, nearest <paramref name="objective"/> first.</summary>
            List<int> NearestPlain(DI_BaseKind[] kinds, Vector2 objective) {
                var plain = new List<int>();
                for (int i = 0; i < points.Count; i++)
                    if (kinds[i] == DI_BaseKind.Plain)
                        plain.Add(i);
                plain.Sort((x, y) => (points[x] - objective).sqrMagnitude.CompareTo((points[y] - objective).sqrMagnitude));
                if (plain.Count > WarpCandidates)
                    plain.RemoveRange(WarpCandidates, plain.Count - WarpCandidates);
                return plain;
            }

            bool InTurretRange(DI_BaseKind[] kinds, int baseId) {
                for (int i = 0; i < points.Count; i++)
                    if (kinds[i] == DI_BaseKind.Turret && Vector2.Distance(points[i], points[baseId]) <= DI_Rules.DefaultTurretRange)
                        return true;
                return false;
            }

            /// <summary>Gives the plain base nearest <paramref name="objective"/> a role; its index, or -1 when none is left.</summary>
            int Assign(DI_BaseKind[] kinds, DI_BaseKind kind, Vector2 objective) {
                int best = -1;
                float shortest = float.MaxValue;
                for (int i = 0; i < points.Count; i++) {
                    float distance = (points[i] - objective).sqrMagnitude;
                    if (kinds[i] == DI_BaseKind.Plain && distance < shortest) {
                        shortest = distance;
                        best = i;
                    }
                }
                if (best >= 0) kinds[best] = kind;
                return best;
            }
        }

        /// <summary>True when the road from base <paramref name="a"/> to base <paramref name="b"/> passes within <see cref="RoadClearance"/> of another base.</summary>
        public static bool PassesThroughBase(IReadOnlyList<Vector2> positions, int a, int b) =>
            Clearance(positions, a, b) < RoadClearance;

        /// <summary>How close the straight line from base <paramref name="a"/> to base <paramref name="b"/> comes to any other base's centre.</summary>
        public static float Clearance(IReadOnlyList<Vector2> positions, int a, int b) {
            Vector2 start = positions[a], end = positions[b];
            Vector2 direction = end - start;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < positions.Count; i++) {
                if (i == a || i == b) continue;
                float along = Mathf.Clamp01(Vector2.Dot(positions[i] - start, direction) / Mathf.Max(0.001f, direction.sqrMagnitude));
                closest = Mathf.Min(closest, (positions[i] - (start + direction * along)).sqrMagnitude);
            }
            return Mathf.Sqrt(closest);
        }
    }
}
