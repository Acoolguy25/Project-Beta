using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Editor {
    /// <summary>
    /// One War Valley map as the generator sees it: which battlefield it is, where its root sits in the
    /// scene, where its assets live, its four roads, its ground colours, its weather and its
    /// <see cref="WV_MapRecipe"/>. Every map shares the generator; only this differs between them.
    /// <para>
    /// Positions inside a map are in terrain space (0..size from the terrain's corner), so every map
    /// has its flag at the middle of its terrain and the maps can sit far apart in one scene.
    /// </para>
    /// </summary>
    public sealed class WV_MapSite {
        public WV_BattlefieldId Id;
        public string DisplayName;
        public string Tagline;
        /// <summary>Name of the map's root object in the start scene.</summary>
        public string RootName;
        /// <summary>Where the root (the terrain's corner) sits in the world.</summary>
        public Vector3 WorldOrigin;
        /// <summary>Asset folder holding the map's terrain, ground layers, backdrop and navmesh.</summary>
        public string Folder;
        /// <summary>Prefix of the map's asset names ("WarValley" gives WarValleyTerrain.asset).</summary>
        public string AssetPrefix;

        /// <summary>
        /// Where each approach road ends: the enemy spawn points, in <see cref="WV_Approach"/> order West,
        /// North, South, East. Past them the roads carry straight on out through the backdrop.
        /// </summary>
        public Vector2[] ApproachEnds;
        /// <summary>Which way each road first swings, so the four do not bend in lockstep.</summary>
        public float[] BendSigns;

        [Header("Ground colours (multiplied into each layer's albedo)")]
        public Color MeadowTint;
        public Color DryMeadowTint;
        public Color DirtTint;
        public Color RockTint;
        /// <summary>Scales how likely a tree is to grow at any spot: below 1 for open, sparse country.</summary>
        public float TreeDensity = 1f;

        public WV_MapRecipe Recipe = new();
        public WV_BattlefieldMood Mood = new();

        public string TerrainDataPath => $"{Folder}/{AssetPrefix}Terrain.asset";
        public string BackdropFolder => $"{Folder}/Backdrop";
        public string BackdropDataPath(string tileName) => $"{BackdropFolder}/{AssetPrefix}Backdrop_{tileName}.asset";
        public string LayerPath(string layerName) => $"{Folder}/{AssetPrefix}{layerName}.terrainlayer";
        public string NavMeshPath => $"{Folder}/NavMesh-{AssetPrefix}.asset";

        /// <summary>The shipped map: a green valley, four gently winding roads from the four edges.</summary>
        public static WV_MapSite Valley() => new() {
            Id = WV_BattlefieldId.Valley,
            DisplayName = "War Valley",
            Tagline = "Four open roads to the flag",
            RootName = "War Valley Map",
            WorldOrigin = Vector3.zero,
            Folder = WV_Authoring.Root + "/start_map",
            AssetPrefix = "WarValley",
            ApproachEnds = new[] {
                new Vector2(34.47f, 752.17f), new Vector2(754.44f, 1458.77f),
                new Vector2(749.95f, 30.75f), new Vector2(1470.08f, 737.49f)
            },
            BendSigns = new[] { 1f, -1f, -1f, 1f },
            // Pull the olive albedo toward fresh green; the dry layer is lighter, not straw.
            MeadowTint = new Color(0.78f, 1.12f, 0.6f),
            DryMeadowTint = new Color(1f, 1.05f, 0.66f),
            DirtTint = new Color(1.08f, 1.02f, 0.92f),
            RockTint = new Color(1.08f, 1.02f, 0.94f),
            Recipe = new WV_MapRecipe(),
            Mood = MoodFrom(new WV_AtmosphereRecipe())
        };

        /// <summary>
        /// The second map: a dry red-rock highland far east of the valley. The basin is tighter, the
        /// roads are narrow canyons that swing hard and come in off-centre from each edge in a pinwheel,
        /// so every approach is longer, blind round its bends, and a choke point to hold.
        /// </summary>
        public static WV_MapSite Redrock() => new() {
            Id = WV_BattlefieldId.Redrock,
            DisplayName = "Redrock Pass",
            Tagline = "Narrow canyons, blind bends",
            RootName = "Redrock Pass Map",
            WorldOrigin = new Vector3(9000f, 0f, 0f),
            Folder = WV_Authoring.Root + "/redrock_map",
            AssetPrefix = "Redrock",
            ApproachEnds = new[] {
                new Vector2(34f, 1080f), new Vector2(1080f, 1466f),
                new Vector2(420f, 34f), new Vector2(1466f, 420f)
            },
            BendSigns = new[] { 1f, 1f, 1f, 1f },
            MeadowTint = new Color(1.02f, 0.96f, 0.56f),
            DryMeadowTint = new Color(1.16f, 0.92f, 0.52f),
            DirtTint = new Color(1.24f, 0.86f, 0.68f),
            RockTint = new Color(1.26f, 0.8f, 0.64f),
            TreeDensity = 0.45f,
            Recipe = new WV_MapRecipe {
                Seed = 5309,
                BasinRadius = 150f,
                BasinWobble = 36f,
                ValleyHalfWidth = 34f,
                ShoulderWidth = 90f,
                RoadBend = 72f,
                HillBase = 20f,
                HillRange = 70f,
                RimHeight = 125f,
                RimRidgeHeight = 75f,
                BackdropHeight = 55f,
                BackdropRidgeHeight = 140f,
                TrackHalfWidth = 13f,
                YardRadius = 44f,
                RockSlopeStart = 22f,
                RockSlopeFull = 33f,
                DryPatchStart = 0.2f,
                DryPatchEnd = 0.42f,
                TreeSpacing = 15f,
                BackdropTreeSpacing = 22f,
                TreeLine = 110f
            },
            Mood = new WV_BattlefieldMood {
                fogColor = new Color(0.86f, 0.74f, 0.6f, 1f),
                fogStart = 140f,
                fogEnd = 1250f,
                ambientSky = new Color(0.68f, 0.66f, 0.7f, 1f),
                ambientEquator = new Color(0.7f, 0.56f, 0.44f, 1f),
                ambientGround = new Color(0.46f, 0.36f, 0.28f, 1f),
                sunColor = new Color(1f, 0.8f, 0.6f, 1f),
                sunIntensity = 1.75f,
                sunEuler = new Vector3(30f, 58f, 0f)
            }
        };

        /// <summary>Every map, in <see cref="WV_BattlefieldId"/> order.</summary>
        public static WV_MapSite[] All() => new[] { Valley(), Redrock() };

        /// <summary>The valley's mood is the atmosphere pass's own sun, ambient and fog.</summary>
        static WV_BattlefieldMood MoodFrom(WV_AtmosphereRecipe atmosphere) => new() {
            fogColor = atmosphere.FogColor,
            fogStart = atmosphere.FogStart,
            fogEnd = atmosphere.FogEnd,
            ambientSky = atmosphere.AmbientSky,
            ambientEquator = atmosphere.AmbientEquator,
            ambientGround = atmosphere.AmbientGround,
            sunColor = atmosphere.SunColor,
            sunIntensity = atmosphere.SunIntensity,
            sunEuler = atmosphere.SunEuler
        };
    }
}
