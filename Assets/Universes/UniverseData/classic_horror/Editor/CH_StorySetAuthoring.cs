using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Shot = Universes.UniverseData.classic_horror.CH_CutsceneSet.Shot;
using ActorPose = Universes.UniverseData.classic_horror.CH_CutsceneSet.ActorPose;

namespace Universes.UniverseData.classic_horror.Editor {
    /// <summary>
    /// <b>Ryan > Classic Horror > Build Story Set</b>: lays The Drowned Choir over the Flooded Grounds map and wires
    /// <see cref="CH_Map"/>. It moors the ferry at a jetty on the village's south shore, chooses five graves in the chapel
    /// graveyard and names them, raises Lily's marker by the water, sets the bell's altar before the pulpit, turns the
    /// village's wardrobes into hiding places, picks where the music box can hide, and places every cutscene's camera
    /// marks. Everything lives under one "Story Set" object, which is rebuilt from scratch each run.
    /// </summary>
    public static class CH_StorySetAuthoring {
        const string ScenePath = CH_Authoring.Root + "/Scenes/classic_horror_start.unity";
        const string Pack = CH_Authoring.Root + "/Flooded_Grounds/Prefabs/";
        const string BoatPrefab = Pack + "Props/Prop_Boat_A.prefab";
        // The pack boat's red and blue are fresh paint; the ferry has sat on the lake since 1962.
        static readonly Color FerryWeathering = new(0.68f, 0.66f, 0.62f);
        const float FerrySmoothness = 0.12f;
        const string JettyPrefab = Pack + "Buildings/Structures1/Struct_Docking_A.prefab";
        const string WardrobePrefab = Pack + "Props/Prop_Cabinet_A.prefab";
        const string CupboardPrefab = Pack + "Props/Prop_Cabinet_B.prefab";
        /// <summary>Outdoor cover: a wooden outhouse, the pack's own, rather than an indoor wardrobe standing in the grass.</summary>
        const string OuthousePrefab = Pack + "Buildings/Cabins/Outhouse_A.prefab";
        static readonly Vector3 OuthouseHalfExtents = new(0.95f, 0.95f, 1.05f), WardrobeHalfExtents = new(0.7f, 0.95f, 0.6f);
        // The pack's dark refectory table, cut down to an altar's size (it is 5 x 1.2 x 2 m) and dressed (CH_Authoring.DressAltar).
        const string AltarPrefab = Pack + "Props/Prop_LargeTable_A.prefab";
        static readonly Vector3 AltarSize = new(1.5f, 1.0f, 0.75f);
        const string MarkerStonePrefab = Pack + "Props/Prop_Gravestone_E.prefab";
        const string SetName = "Story Set";

        // The chapel (Church1 in the pack) stands with its doors to the south; the graveyard lies west of it.
        static readonly Vector3 ChapelDoor = new(648.5f, 17.5f, 477f);
        /// <summary>How far out along the jetty from the bank the survivors start (metres).</summary>
        const float ArrivalOnJetty = 1.2f;
        static readonly Vector3 PulpitHint = new(648.5f, 17.5f, 512.5f);
        static readonly Rect Graveyard = new(588f, 425f, 58f, 100f);
        // Extra wardrobes in the vestry end of the chapel, so Act III has somewhere to hide.
        // Hiding places in the village, by prop: what the prompt calls each ("Hide in the cupboard").
        static readonly (string prop, string label)[] HidingProps = { ("Prop_Cabinet_A", "wardrobe"), ("Prop_Cabinet_B", "cupboard") };
        // Where you work a minigame you cannot hide, so cover is put close by: a hiding place within this many metres of each station.
        const float CoverMinimumDistance = 7f, CoverMaximumDistance = 17f, CoverGroundClearance = 0.12f;
        /// <summary>
        /// Cover is kept this far from the jetty's boarding point, where the arrival and prologue cutscenes are filmed, so a
        /// cabinet never stands in a shot. The locker beside the engine (which is on the ferry) is allowed closer.
        /// </summary>
        const float CutsceneStageClearance = 11f, EngineCoverStageClearance = 3f, EngineCoverMaximumDistance = 30f;
        static readonly (Vector3 position, float yaw)[] ChapelWardrobes = { (new(641.2f, 17.5f, 509.6f), 90f), (new(655.8f, 17.5f, 509.6f), -90f) };
        // Bedrooms where Lily's music box can turn up, off the routes the acts send you along.
        static readonly (Vector3 position, string label)[] MusicBoxHints = {
            (new(531.04f, 26.51f, 537.48f), "upstairs bedroom, manor"),
            (new(456.68f, 24.02f, 439.12f), "attic bedroom, western cottages"),
            (new(406.5f, 17.5f, 530f), "dormitory, flooded arcade"),
            (new(507.39f, 21f, 363.16f), "bedroom, south row"),
            (new(475.58f, 26.51f, 517.58f), "nursery, garden house")
        };
        static readonly string[] SingerDates = { "1903 \u2013 1962", "1898 \u2013 1962", "1931 \u2013 1962", "1940 \u2013 1962", "1912 \u2013 1962" };
        static readonly Color EngravingColour = new(0.15f, 0.14f, 0.12f), DarkStoneEngraving = new(0.07f, 0.065f, 0.06f);
        /// <summary>The engraving fills this much of its stone's width and height, raised this far above the stone's middle.</summary>
        const float EngravingWidth = 0.78f, EngravingHeight = 0.34f, EngravingRaise = 0.12f;
        /// <summary>The engraving floats this far (metres) off the face, just clear of it.</summary>
        const float EngravingStandOff = 0.01f;

        static int mask;
        static float waterLevel;
        // The lake's visible surface by the harbour (the pack's water planes sit half a metre under the map's drowning level).
        static float lakeSurface;

        [MenuItem("Ryan/Classic Horror/Build Story Set")]
        public static void Build() {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop play mode before building the story set.");
            EditMapScene(map => {
                mask = CH_Reach.Mask;
                waterLevel = map.waterLevel;
                lakeSurface = WaterSurface(ShoreHint);
                Transform old = map.transform.Find(SetName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                Physics.SyncTransforms();
                var set = new GameObject(SetName).transform;
                set.SetParent(map.transform, false);

                Harbour harbour = BuildHarbour(set, map);
                map.boatSlots = harbour.slots;
                map.boardingPoint = harbour.boarding;
                map.arrival = harbour.arrival;
                map.lilyMarker = BuildLilyMarker(set, harbour);
                map.graves = BuildGraves(set);
                map.altar = BuildAltar(set);
                BuildStations(set, map, harbour);
                map.hidingSpots = BuildHidingSpots(set, map);
                map.musicBoxSpots = BuildMusicBoxSpots(set);
                map.cutscenes = BuildCutscenes(set, map, harbour);
                BuildLakeMist(set, harbour);

                map.voices = AssetDatabase.LoadAssetAtPath<CH_VoiceBank>(CH_VoiceAuthoring.BankPath) ?? CH_VoiceAuthoring.Build();
                WireItemPrefabs(map);
                map.slotMarkerPrefab = Load(CH_Authoring.SlotMarkerPath);
                map.graveCandlesPrefab = Load(CH_Authoring.GraveCandlesPath);
                map.priestActorPrefab = Load(CH_Authoring.PriestActorPath);
                map.maraActorPrefab = Load(CH_Authoring.MaraActorPath);
                if (!map.IsConfigured) throw new System.InvalidOperationException("The story set is incomplete; see the warnings above.");
                Debug.Log($"Classic Horror: story set built. Boat at {harbour.hull.position}, {map.hidingSpots.Length} hiding places, "
                    + $"{map.musicBoxSpots.Length} music box spots.");
            });
        }

        /// <summary>
        /// Points the map at every item's prefab without rebuilding the set (whose cover and NavMesh would move): run after
        /// adding an item kind and Rebuild Item Prefabs. Build Story Set does the same as part of its run.
        /// </summary>
        [MenuItem("Ryan/Classic Horror/Wire Item Prefabs")]
        public static void WireItemPrefabsInScene() {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop play mode before wiring the item prefabs.");
            EditMapScene(map => Debug.Log($"Classic Horror: map wired to {WireItemPrefabs(map)} item prefabs."));
        }

        /// <summary>One prefab per <see cref="CH_ItemKind"/>, in its order. Returns how many were wired.</summary>
        static int WireItemPrefabs(CH_Map map) {
            var prefabs = new GameObject[System.Enum.GetValues(typeof(CH_ItemKind)).Length];
            for (int i = 0; i < prefabs.Length; i++) prefabs[i] = Load(CH_Authoring.ItemPrefabPath((CH_ItemKind)i));
            map.itemPrefabs = prefabs;
            return prefabs.Length;
        }

        /// <summary>Opens the horror scene (if it is not open already), lets <paramref name="edit"/> change its map, then saves it.</summary>
        static void EditMapScene(System.Action<CH_Map> edit) {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try {
                SceneManager.SetActiveScene(scene);
                CH_Map map = FindMap(scene);
                edit(map);
                EditorUtility.SetDirty(map);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            } finally {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static CH_Map FindMap(Scene scene) {
            foreach (GameObject root in scene.GetRootGameObjects()) {
                CH_Map found = root.GetComponentInChildren<CH_Map>(true);
                if (found != null) return found;
            }
            throw new System.InvalidOperationException("The horror scene has no CH_Map.");
        }

        static GameObject Load(string path) {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.InvalidOperationException($"{path} is missing: run Ryan > Classic Horror > Rebuild Presentation Prefabs first.");
            return asset;
        }

        // ---- The harbour -------------------------------------------------------------------------------------------------

        struct Harbour {
            /// <summary>The middle of the moored boat, on the water line.</summary>
            public Transform hull;
            public Transform boarding, shore, stern, arrival;
            /// <summary>Where Mara holds the tiller extension, facing up the pole (a child of the ferry).</summary>
            public Transform tillerGrip;
            public Transform[] slots;
            /// <summary>The ferry itself, which the departure sails away.</summary>
            public Transform ferry;
            /// <summary>Out over the water, and along the jetty's side, towards the boat, on the horizontal plane.</summary>
            public Vector3 outward, side;
            /// <summary>The middle of the jetty's last plank, on the planks.</summary>
            public Vector3 jettyEnd;
            public float boatLength, boatWidth;
        }

        /// <summary>
        /// Runs a jetty out from Hollowmere's south shore into the open lake, beside the fishing dock and in sight of the
        /// wreck, and moors the ferry alongside. The boat's four places (fuel at the engine, the toolbox, the lantern at
        /// the bow, the bell) sit on the hull's boards on the jetty side, within reach of someone standing on it.
        /// </summary>
        static Harbour BuildHarbour(Transform set, CH_Map map) {
            Transform group = Group(set, "Harbour");
            if (!FindShore(ShoreHint, out Vector3 shore, out Vector3 outward))
                throw new System.InvalidOperationException($"No open water within {MaxShoreDistance} m of {ShoreHint} for the ferry. " + DescribeShore(ShoreHint));
            Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
            float water = lakeSurface;

            GameObject jetty = Instance(JettyPrefab, group, "Ferry jetty");
            Vector2 jettySize = AlignLongAxis(jetty, outward, out Bounds jettyBounds);
            Vector3 jettyCentre = shore + outward * (jettySize.x * 0.5f - 1.2f);
            PlaceBounds(jetty, jettyBounds, jettyCentre, lakeSurface);
            // Lift the planks (not the posts, which stand proud of them) above the map's drowning line: the scene's
            // deep-water NavMesh exclusion removes everything under it, and Crane must be able to follow anyone out
            // along the jetty.
            Physics.SyncTransforms();
            float deck = Mathf.Max(GroundHeight(shore) + 0.05f, waterLevel + JettyFreeboard);
            if (SolidBelow(new Vector3(jettyCentre.x, lakeSurface + 4f, jettyCentre.z), 8f, out RaycastHit plank))
                jetty.transform.position += Vector3.up * (deck - plank.point.y);
            Physics.SyncTransforms();

            GameObject boat = Instance(BoatPrefab, group, "Ferry");
            CH_Authoring.Weather(boat, "FerryWeathered", FerryWeathering, FerrySmoothness);
            // Mirrored across its keel so the pack's own outboard (modelled on one side of the transom) is on the jetty's
            // side, where the engine minigame is worked from.
            boat.transform.localScale = new Vector3(1f, 1f, -1f);
            // Its box collider's flat top would bake into an island of NavMesh Crane could rise onto.
            boat.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            Vector2 boatSize = AlignLongAxis(boat, outward, out Bounds boatBounds);
            float boatLength = boatSize.x, boatWidth = boatSize.y;
            Vector3 boatCentre = shore + outward * Mathf.Max(jettySize.x * 0.55f, boatLength * 0.6f) + side * (jettySize.y * 0.5f + boatWidth * 0.5f + 0.15f);
            // Settled by its floorboards, not its bounds (which run from the outboard's skeg to its cowl): low enough that
            // the hull sits in the lake, high enough that the lake stays outside it.
            PlaceBounds(boat, boatBounds, boatCentre, water + boatBounds.size.y * RoughDraught);
            Physics.SyncTransforms();
            Bounds hull = WorldBounds(boat);
            float floor = CH_Ferry.Floorboards(boat, boatCentre, outward, boatLength, hull);
            if (floor < float.MaxValue) {
                boat.transform.position += Vector3.up * (water + CH_Ferry.Freeboard - floor);
                Physics.SyncTransforms();
                hull = WorldBounds(boat);
            } else Debug.LogWarning("Classic Horror: no floorboards found in the ferry; left at its rough draught.");
            if (TerrainHeight(boatCentre) > hull.min.y + 0.2f) Debug.LogWarning($"Classic Horror: the lake bed comes up through the ferry's hull at {boatCentre}; check the harbour.");

            // The places on the boat, nearest the jetty: the stern (engine) out on the lake, the bow towards the shore.
            Vector3 jettySide = boatCentre - side * (boatWidth * 0.22f);
            Vector3 Along(float t, float outboard = 0f) {
                Vector3 spot = jettySide + outward * (boatLength * t) + side * (boatWidth * outboard);
                return new Vector3(spot.x, CH_Ferry.HullFloor(boat, spot, hull, water + 0.25f), spot.z);
            }
            var slots = new Transform[4];
            slots[0] = Mark(group, "Boat: fuel (engine)", Along(0.3f), outward);
            slots[1] = Mark(group, "Boat: toolbox", Along(0.05f), outward);
            slots[2] = Mark(group, "Boat: lantern (bow)", Along(-0.28f), outward);
            slots[3] = Mark(group, "Boat: the bell", Along(0.17f, 0.18f), outward);
            Transform boarding = Mark(group, "Boarding point", new Vector3(jettyCentre.x, deck, jettyCentre.z), outward);
            Transform shoreMark = Mark(group, "Shore", shore, outward);
            // On the stern's boards (a ray straight down there would land on the outboard's tiller, not the deck).
            Vector3 sternSpot = Along(0.4f);
            Transform stern = Mark(group, "Engine", new Vector3(sternSpot.x, slots[0].position.y, sternSpot.z) + Vector3.up * 0.2f, outward);
            // The outboard's tiller grip, on the boat so it sails with her: Mara's hand at the helm.
            MeshFilter hullMesh = System.Array.Find(boat.GetComponentsInChildren<MeshFilter>(), filter => filter.sharedMesh != null && filter.name.EndsWith("LOD0"));
            if (hullMesh == null) throw new System.InvalidOperationException("The ferry has no LOD0 hull mesh to find the tiller on.");
            Vector3 tillerEnd = hullMesh.transform.TransformPoint(CH_Authoring.TillerGrip(hullMesh.sharedMesh)), bow = -outward;
            var (gripAt, gripAlong) = CH_Authoring.BuildTillerExtension(boat.transform, tillerEnd, bow, Vector3.Cross(Vector3.up, bow));
            Transform tillerGrip = Mark(group, "Tiller grip", gripAt, gripAlong);
            tillerGrip.SetParent(boat.transform, true);
            // The survivors of the wreck start on the jetty's planks (the bank at its foot is shoulder-high reeds), turned to
            // the chapel, so the first thing they see is where the night ends.
            Vector3 arrivalSpot = shore + outward * ArrivalOnJetty;
            Vector3 toChapel = ChapelDoor - arrivalSpot;
            toChapel.y = 0f;
            Transform arrival = Mark(group, "Arrival", new Vector3(arrivalSpot.x, deck, arrivalSpot.z), toChapel.sqrMagnitude > 1f ? toChapel.normalized : -outward);
            if (!NavMesh.SamplePosition(arrival.position, out _, 1.5f, NavMesh.AllAreas))
                Debug.LogWarning($"Classic Horror: the arrival at {arrival.position} is off the NavMesh; rebake it after building the set.");
            Debug.Log($"Classic Horror: ferry moored at {boatCentre} ({boatLength:0.0} x {boatWidth:0.0} m), jetty {jettySize.x:0.0} m from {shore} "
                + $"heading {outward}, water {water:0.00}.");
            Transform hullMark = Mark(group, "Hull centre", new Vector3(boatCentre.x, water, boatCentre.z), outward);
            Vector3 jettyEnd = jettyCentre + outward * (jettySize.x * 0.5f - 0.6f);
            return new Harbour {
                hull = hullMark, boarding = boarding, shore = shoreMark, stern = stern, tillerGrip = tillerGrip, slots = slots, arrival = arrival, ferry = boat.transform,
                outward = outward, side = side, jettyEnd = new Vector3(jettyEnd.x, deck, jettyEnd.z), boatLength = boatLength, boatWidth = boatWidth
            };
        }

        // The village's south-west shore, a few steps west of the fishing dock: the open lake and the wreck lie west of it.
        static readonly Vector3 ShoreHint = new(597f, 16.5f, 365f);
        const float MaxShoreDistance = 30f;
        /// <summary>Where the ferry's bounds' middle first goes, as a fraction of its height above the lake, before it is settled by its floorboards.</summary>
        const float RoughDraught = 0.65f;
        /// <summary>Height of the jetty's planks above the map's drowning line (<see cref="CH_Map.waterLevel"/>).</summary>
        const float JettyFreeboard = 0.15f;

        /// <summary>The closest dry, open point to <paramref name="from"/> with deep water starting just beyond it.</summary>
        static bool FindShore(Vector3 from, out Vector3 shore, out Vector3 outward) {
            shore = default;
            outward = default;
            float best = float.MaxValue;
            for (int angle = 0; angle < 360; angle += 6) {
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                for (float distance = 2f; distance < MaxShoreDistance; distance += 1f) {
                    Vector3 point = from + direction * distance;
                    if (!IsWater(point)) continue;
                    Vector3 edge = from + direction * (distance - 1.5f);
                    // Room for the jetty and the hull beyond the edge, and dry, unbuilt land to step off from.
                    bool open = IsWater(point + direction * 6f) && IsWater(point + direction * 10f) && IsWater(point + direction * 14f)
                        && IsWater(point + direction * 6f + Vector3.Cross(Vector3.up, direction) * 3f)
                        && ClearForHarbour(edge, direction)
                        && GroundHeight(edge) > lakeSurface - 0.3f && !Blocked(edge) // the marshy bank may sit a hand under the surface
                        && NavMesh.SamplePosition(edge, out _, 2f, NavMesh.AllAreas); // players have to walk there
                    // A channel or puddle on the way is not the shore: keep looking further along this bearing.
                    if (!open) continue;
                    if (distance < best) {
                        best = distance;
                        shore = new Vector3(edge.x, GroundHeight(edge), edge.z);
                        outward = direction;
                    }
                    break;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// Nothing solid (a tree trunk, a post, a wall) stands where the jetty and the moored boat would go: a box from
        /// the water line to head height, 16 m out from <paramref name="edge"/> and wide enough for both.
        /// </summary>
        static bool ClearForHarbour(Vector3 edge, Vector3 direction) {
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            Vector3 centre = new Vector3(edge.x, lakeSurface + 1.6f, edge.z) + direction * 7.5f + side * 1.5f;
            var halfExtents = new Vector3(3.6f, 1.5f, 8.5f);
            foreach (Collider hit in Physics.OverlapBox(centre, halfExtents, Quaternion.LookRotation(direction), mask, QueryTriggerInteraction.Ignore))
                if (hit is not TerrainCollider && !hit.name.StartsWith("WaterPlane")) return false;
            return true;
        }

        /// <summary>What the shore search saw around <paramref name="from"/>, for the error when it finds nowhere to moor.</summary>
        static string DescribeShore(Vector3 from) {
            float lowest = float.MaxValue;
            Vector3 lowestAt = from;
            var blockers = new HashSet<string>();
            for (int angle = 0; angle < 360; angle += 6) {
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                for (float distance = 2f; distance < MaxShoreDistance; distance += 1f) {
                    Vector3 point = from + direction * distance;
                    float height = TerrainHeight(point);
                    if (height < lowest) { lowest = height; lowestAt = point; }
                    Vector3 top = new(point.x, lakeSurface + 12f, point.z);
                    if (height < lakeSurface - LakeDraught && Physics.Raycast(top, Vector3.down, out RaycastHit hit, 11.85f, mask, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponent<TerrainCollider>() == null && blockers.Count < 8) blockers.Add(hit.collider.name);
                }
            }
            return $"Terrains: {Terrain.activeTerrains.Length}; lowest terrain {lowest:0.0} m at {lowestAt} (lake surface {lakeSurface:0.0}, needs below {lakeSurface - LakeDraught:0.0}); "
                + $"water blocked by: {(blockers.Count > 0 ? string.Join(", ", blockers) : "nothing")}.";
        }

        /// <summary>The lake's visible surface under <paramref name="point"/> (the pack's water planes), or the map's water level.</summary>
        static float WaterSurface(Vector3 point) {
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!renderer.name.StartsWith("WaterPlane")) continue;
                Bounds bounds = renderer.bounds;
                if (point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z) return bounds.max.y;
            }
            return waterLevel;
        }

        /// <summary>Lily's marker by the water, a few steps from the jetty: a small stone and her name.</summary>
        static Transform BuildLilyMarker(Transform set, Harbour harbour) {
            Transform group = Group(set, "Lily's marker");
            Vector3 spot = harbour.shore.position - harbour.side * 3.2f - harbour.outward * 1.5f;
            // Up the bank until the stone stands on dry ground rather than in the reeds.
            for (int step = 0; step < 8 && GroundHeight(spot) < lakeSurface + 0.2f; step++) spot -= harbour.outward;
            spot = new Vector3(spot.x, GroundHeight(spot), spot.z);
            Vector3 facing = harbour.shore.position - spot;
            facing.y = 0f;
            GameObject stone = Instance(MarkerStonePrefab, group, "Lily's stone");
            stone.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-facing.normalized));
            Physics.SyncTransforms();
            Engrave(group, "LILY CRANE\n1954 \u2013 1962\n<size=75%>she waited\nfor the ferry</size>", stone.transform, facing.normalized, DarkStoneEngraving);
            return Mark(group, "Lily's marker (slot)", spot + facing.normalized * 0.7f, facing);
        }

        // ---- The graveyard -----------------------------------------------------------------------------------------------

        /// <summary>
        /// The graveyard's obelisk: a narrow shaft on a wider plinth, so no face is flat and wide enough for a name. Singers'
        /// graves are only ever the slab headstones.
        /// </summary>
        const string ObeliskStone = "Prop_Gravestone_E";

        /// <summary>How far out in front of a singer's stone must be clear for its name to be read, and half how wide.</summary>
        const float ReadingDistance = 2.4f, ReadingHalfWidth = 0.45f;

        /// <summary>
        /// Where a singer's storm lantern is set down: at the foot of the stone, off to one side (alternating, so the five
        /// graves are not one marker copied), close enough to light the engraving from below; and how bright each burns.
        /// </summary>
        const float GraveLanternSide = 0.55f, GraveLanternForward = 0.4f;
        static readonly float[] GraveLanternBrightness = { 1f, 0.75f, 0.9f, 0.65f, 1.1f };

        /// <summary>Five gravestones spread across the chapel graveyard, one per singer, each engraved with their name.</summary>
        static Transform[] BuildGraves(Transform set) {
            Transform group = Group(set, "Singers' graves");
            var stones = new List<Transform>();
            MeshRenderer[] scenery = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!candidate.name.StartsWith("Prop_Gravestone") || candidate.name.StartsWith(ObeliskStone)
                    || PrefabUtility.GetNearestPrefabInstanceRoot(candidate) != candidate.gameObject) continue;
                Vector3 p = candidate.position;
                if (!Graveyard.Contains(new Vector2(p.x, p.z)) || p.y <= waterLevel - 0.2f) continue;
                if (FaceIsClear(candidate, StoneFront(candidate), scenery)) stones.Add(candidate);
            }
            if (stones.Count < CH_Story.SingerCount) throw new System.InvalidOperationException($"Only {stones.Count} gravestones in the chapel graveyard.");
            List<Transform> chosen = Spread(stones, CH_Story.SingerCount, ChapelDoor);
            var graves = new Transform[CH_Story.SingerCount];
            for (int singer = 0; singer < graves.Length; singer++) {
                Transform stone = chosen[singer];
                Vector3 front = StoneFront(stone);
                Vector3 foot = stone.position + front * 0.75f;
                foot.y = GroundHeight(foot);
                string name = CH_Story.Singers[singer];
                Engrave(group, $"{name.ToUpperInvariant()}\n{SingerDates[singer]}", stone, front);
                graves[singer] = Mark(group, $"{name}'s grave", foot, -front);
                Vector3 side = Vector3.Cross(Vector3.up, front).normalized;
                float sideSign = singer % 2 == 0 ? 1f : -1f;
                Vector3 lantern = stone.position + side * (GraveLanternSide * sideSign) + front * GraveLanternForward;
                lantern.y = GroundHeight(lantern);
                CH_Authoring.PlaceGroundLantern(group, $"{name}'s lantern", lantern, Quaternion.Euler(0f, 25f * sideSign, 0f) * -front,
                    GraveLanternBrightness[singer % GraveLanternBrightness.Length]);
            }
            return graves;
        }

        /// <summary>The side of a stone with the most room in front of it, where its name is carved and its slot lies.</summary>
        static Vector3 StoneFront(Transform stone) => OpenSide(stone.position + Vector3.up * 0.4f, stone.forward, stone.right);

        /// <summary>
        /// Nothing stands between a reader and the stone's face, no trunk and no other stone, from just off the face to
        /// <see cref="ReadingDistance"/> out. Checked on the meshes themselves between knee and head height, because the
        /// graveyard's trees have no colliders.
        /// </summary>
        static bool FaceIsClear(Transform stone, Vector3 front, MeshRenderer[] scenery) {
            Vector3 across = Vector3.Cross(Vector3.up, front), start = stone.position + front * 0.3f;
            float low = stone.position.y + 0.6f, high = stone.position.y + 1.8f;
            var corridor = new Bounds(start, Vector3.zero);
            foreach (float along in new[] { 0f, ReadingDistance })
                foreach (float side in new[] { -ReadingHalfWidth, ReadingHalfWidth })
                    corridor.Encapsulate(start + front * along + across * side);
            corridor.min = new Vector3(corridor.min.x, low, corridor.min.z);
            corridor.max = new Vector3(corridor.max.x, high, corridor.max.z);
            foreach (MeshRenderer scenic in scenery) {
                if (scenic.transform.IsChildOf(stone) || !scenic.bounds.Intersects(corridor)) continue;
                Mesh mesh = scenic.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                Matrix4x4 toWorld = scenic.localToWorldMatrix;
                foreach (Vector3 vertex in mesh.vertices) {
                    Vector3 world = toWorld.MultiplyPoint3x4(vertex);
                    if (world.y < low || world.y > high) continue;
                    Vector3 offset = world - start;
                    float along = Vector3.Dot(offset, front);
                    if (along > 0f && along < ReadingDistance && Mathf.Abs(Vector3.Dot(offset, across)) < ReadingHalfWidth) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Carved lettering on the face of a stone, sized to that stone (the graveyard's stones differ in width): dark, so it
        /// reads as cut into a stone lit by a flashlight and fades into it in the dark.
        /// </summary>
        static void Engrave(Transform parent, string text, Transform stone, Vector3 front) => Engrave(parent, text, stone, front, EngravingColour);

        /// <summary>
        /// The engraving is unlit text, so on a dark stone it is drawn darker still (the night grade lifts it):
        /// unlit letters at the usual colour read pale and floating on a black stone.
        /// </summary>
        static void Engrave(Transform parent, string text, Transform stone, Vector3 front, Color colour) {
            // Measured in the stone's own axes, which the face direction is one of: a turned stone's world box is wider.
            Bounds local = LocalBounds(stone);
            Vector3 size = Vector3.Scale(local.size, stone.lossyScale), centre = stone.TransformPoint(local.center);
            Vector3 across = Vector3.Cross(Vector3.up, front).normalized;
            // Measured where the words sit, not over the whole stone: a plinth is wider and deeper than the shaft above it,
            // and an obelisk or a rounded top narrows, so the text is centred on and laid against the face it is cut into.
            float height = centre.y + size.y * EngravingRaise;
            Face face = FaceAt(stone, height, size.y * EngravingHeight, across, front);
            float width = face.width;
            Vector3 at = new Vector3(centre.x, height, centre.z);
            at += across * (face.middle - Vector3.Dot(at, across)) + front * (face.front - Vector3.Dot(at, front) + EngravingStandOff);
            var label = new GameObject("Engraving");
            label.transform.SetParent(parent, false);
            label.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-front));
            var tmp = label.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = colour;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.characterSpacing = 6f;
            tmp.rectTransform.sizeDelta = new Vector2(width * EngravingWidth, size.y * EngravingHeight);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.2f;
            tmp.fontSizeMax = 1.1f;
        }

        /// <summary>A stone's face at one height: how wide it is, where its middle is (along the face) and how far forward it stands.</summary>
        struct Face { public float width, middle, front; }

        /// <summary>
        /// <paramref name="stone"/>'s face over the band <paramref name="height"/> tall centred at world height
        /// <paramref name="y"/>, measured on its vertices: the narrowest slice's width and middle along
        /// <paramref name="across"/>, and the frontmost point along <paramref name="front"/>.
        /// </summary>
        static Face FaceAt(Transform stone, float y, float height, Vector3 across, Vector3 front) {
            const int Slices = 4;
            var points = new List<Vector3>();
            foreach (MeshFilter part in stone.GetComponentsInChildren<MeshFilter>()) {
                if (part.sharedMesh == null) continue;
                foreach (Vector3 vertex in part.sharedMesh.vertices) points.Add(part.transform.TransformPoint(vertex));
            }
            var face = new Face { width = float.MaxValue, front = float.MinValue };
            for (int slice = 0; slice < Slices; slice++) {
                float at = y - height * 0.5f + height * (slice + 0.5f) / Slices, low = float.MaxValue, high = float.MinValue;
                foreach (Vector3 point in points) {
                    if (Mathf.Abs(point.y - at) > height / Slices) continue;
                    float along = Vector3.Dot(point, across);
                    low = Mathf.Min(low, along);
                    high = Mathf.Max(high, along);
                    face.front = Mathf.Max(face.front, Vector3.Dot(point, front));
                }
                if (high > low && high - low < face.width) { face.width = high - low; face.middle = (high + low) * 0.5f; }
            }
            if (face.width == float.MaxValue) {
                // Too few vertices near the words (a plain box): the stone's own box will do.
                Bounds local = LocalBounds(stone);
                Vector3 size = Vector3.Scale(local.size, stone.lossyScale), centre = stone.TransformPoint(local.center);
                face.width = AlongAxes(stone, size, across);
                face.middle = Vector3.Dot(centre, across);
                face.front = Vector3.Dot(centre, front) + AlongAxes(stone, size, front) * 0.5f;
            }
            return face;
        }

        /// <summary>The box round every mesh under <paramref name="root"/>, in its own (unscaled) space.</summary>
        static Bounds LocalBounds(Transform root) {
            Bounds bounds = default;
            bool any = false;
            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>()) {
                if (part.sharedMesh == null) continue;
                Bounds mesh = part.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++) {
                    Vector3 point = mesh.center + Vector3.Scale(mesh.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = root.InverseTransformPoint(part.transform.TransformPoint(point));
                    if (!any) { bounds = new Bounds(point, Vector3.zero); any = true; } else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        /// <summary>How long a box of <paramref name="size"/> on <paramref name="root"/>'s axes is along <paramref name="direction"/>.</summary>
        static float AlongAxes(Transform root, Vector3 size, Vector3 direction) =>
            Mathf.Abs(Vector3.Dot(direction, root.right)) * size.x + Mathf.Abs(Vector3.Dot(direction, root.up)) * size.y + Mathf.Abs(Vector3.Dot(direction, root.forward)) * size.z;

        // ---- The chapel ----------------------------------------------------------------------------------------------------

        /// <summary>The altar before the pulpit, where the bell waits, dressed in its frontal. Its forward points down the nave, to the doors.</summary>
        static Transform BuildAltar(Transform set) {
            Transform group = Group(set, "Altar");
            Transform pulpit = Nearest("Prop_Pulpit_A", PulpitHint, 6f);
            Vector3 origin = pulpit != null ? pulpit.position : PulpitHint;
            Vector3 nave = ChapelDoor - origin;
            nave.y = 0f;
            nave.Normalize();
            Vector3 spot = origin + nave * 1.7f;
            spot.y = GroundHeight(spot);
            GameObject table = Instance(AltarPrefab, group, "Altar table");
            FitTo(table, spot, AltarSize, nave);
            AddObstacle(table);
            // The top of the table itself: a ray from above could stop on a beam or the chapel's ceiling instead.
            float top = TopOf(table, spot.y);
            CH_Authoring.DressAltar(group, spot, nave, top - spot.y, AltarSize.x, AltarSize.z);
            return Mark(group, "Altar (the bell)", new Vector3(spot.x, top + CH_Authoring.AltarClothThickness, spot.z), nave);
        }

        /// <summary>
        /// Stands <paramref name="instance"/> on <paramref name="foot"/> facing <paramref name="facing"/>, scaled to
        /// <paramref name="size"/> (width across the facing, height, depth along it), its long side across the facing
        /// whichever local axis the model has it on.
        /// </summary>
        static void FitTo(GameObject instance, Vector3 foot, Vector3 size, Vector3 facing) {
            instance.transform.SetPositionAndRotation(foot, Quaternion.identity);
            Bounds model = RendererBounds(instance);
            bool longSideX = model.size.x >= model.size.z;
            Vector3 scale = instance.transform.localScale;
            instance.transform.localScale = Vector3.Scale(scale, longSideX
                ? new Vector3(size.x / model.size.x, size.y / model.size.y, size.z / model.size.z)
                : new Vector3(size.z / model.size.x, size.y / model.size.y, size.x / model.size.z));
            instance.transform.rotation = Quaternion.LookRotation(facing) * (longSideX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));
            // Centred over the foot and standing on the floor, wherever the model's pivot is.
            Bounds placed = RendererBounds(instance);
            instance.transform.position += new Vector3(foot.x - placed.center.x, foot.y - placed.min.y, foot.z - placed.center.z);
        }

        static Bounds RendererBounds(GameObject instance) {
            Renderer[] parts = instance.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) throw new System.InvalidOperationException(instance.name + " has nothing to measure.");
            Bounds bounds = parts[0].bounds;
            foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        static float TopOf(GameObject instance, float fallback) {
            float top = fallback;
            foreach (Renderer part in instance.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, part.bounds.max.y);
            return top;
        }

        // ---- The minigame stations ------------------------------------------------------------------------------------------

        /// <summary>
        /// The ferry's engine (the boat's own outboard, given a starter cord; its parts are fitted beside it) and the chains and padlocks that
        /// hold the bell to the altar. The hymn stations are the graves themselves.
        /// </summary>
        static void BuildStations(Transform set, CH_Map map, Harbour harbour) {
            Transform group = Group(set, "Minigames");
            map.engineStation = Mark(group, "Engine station", map.boatSlots[0].position, harbour.outward);
            CH_Authoring.BuildPullCord(harbour.ferry);
            Vector3 nave = map.altar.forward;
            map.bellLockStation = Mark(group, "Bell lock station", map.altar.position, nave);
            GameObject chains = CH_Authoring.BuildBellChains(group, map.altar.position, nave);
            map.bellChains = chains;
        }

        // ---- Hiding places -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Every ground-floor wardrobe in the village that a person can stand in front of, plus two in the chapel vestry.
        /// The investigator stands just inside the doors; the priest opens them from where they stepped in.
        /// </summary>
        static CH_HidingSpot[] BuildHidingSpots(Transform set, CH_Map map) {
            Transform group = Group(set, "Hiding places");
            var furniture = new List<(Transform body, string label)>();
            foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (PrefabUtility.GetNearestPrefabInstanceRoot(candidate) != candidate.gameObject) continue;
                string label = null;
                foreach (var (prop, name) in HidingProps) if (candidate.name.StartsWith(prop)) label = name;
                if (label == null) continue;
                if (candidate.position.y < waterLevel - 0.2f || candidate.position.y > waterLevel + 4.5f) continue;
                if (Vector3.Distance(candidate.position, map.arrival.position) > 260f) continue;
                furniture.Add((candidate, label));
            }
            foreach (var (position, yaw) in ChapelWardrobes) {
                GameObject added = Instance(WardrobePrefab, group, "Vestry wardrobe");
                added.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                AddObstacle(added);
                furniture.Add((added.transform, "vestry cabinet"));
            }
            // Cover beside each minigame: the engine at the jetty, the hymns in the graveyard, the locks in the chapel. The
            // NavMesh is baked again first, without the last build's cover in it: the old outhouses cut holes just where the
            // new ones look for ground at their doors, and a rebuild would otherwise lose one every other time.
            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface != null) surface.BuildNavMesh();
            PlaceCover(group, furniture, map.arrival.position, OuthousePrefab, "outhouse", 1, map.boardingPoint.position, CutsceneStageClearance);
            PlaceCover(group, furniture, map.engineStation.position, OuthousePrefab, "outhouse", 1, map.boardingPoint.position, EngineCoverStageClearance, EngineCoverMaximumDistance);
            // Kept out of the whole graves shot, from where its camera starts (further back) to the stone.
            GravesShot(map, out _, out Vector3 gravesStart, out Vector3 gravesLook);
            foreach (Transform grave in map.graves) PlaceCover(group, furniture, grave.position, OuthousePrefab, "outhouse", 1, shot: (gravesStart, gravesLook));
            PlaceCover(group, furniture, map.bellLockStation.position, CupboardPrefab, "choir cupboard", 1);
            Physics.SyncTransforms();
            var spots = new List<CH_HidingSpot>();
            foreach (var (wardrobe, label) in furniture) {
                Bounds body = WorldBounds(wardrobe.gameObject);
                Vector3 centre = new(body.center.x, body.min.y, body.center.z);
                Vector3 front = OpenSide(centre + Vector3.up * 1f, wardrobe.forward, wardrobe.right, out float clearance);
                if (clearance < 1.3f) continue;
                Vector3 exit = centre + front * (Extent(body, front) + CH_HidingSpot.ExitOutside);
                if (!NavMesh.SamplePosition(exit, out _, CH_HidingSpot.ExitStandSearch, NavMesh.AllAreas)) continue;
                var spot = new GameObject("Hide: " + wardrobe.name).AddComponent<CH_HidingSpot>();
                spot.transform.SetParent(group, false);
                spot.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(front));
                spot.inside = Mark(spot.transform, "Inside", centre + front * (Extent(body, front) - 0.15f), -front);
                spot.exit = Mark(spot.transform, "Exit", exit, -front);
                spot.label = label;
                spots.Add(spot);
            }
            if (spots.Count < 4) Debug.LogWarning($"Classic Horror: only {spots.Count} hiding places were usable.");
            foreach (CH_PuzzleKind kind in System.Enum.GetValues(typeof(CH_PuzzleKind))) {
                Transform station = kind == CH_PuzzleKind.Engine ? map.engineStation : kind == CH_PuzzleKind.BellLock ? map.bellLockStation : null;
                Vector3[] places = station != null ? new[] { station.position } : System.Array.ConvertAll(map.graves, grave => grave.position);
                foreach (Vector3 place in places) {
                    float nearest = float.MaxValue;
                    foreach (CH_HidingSpot spot in spots) nearest = Mathf.Min(nearest, Vector3.Distance(place, spot.Exit));
                    if (nearest > CoverMaximumDistance + 10f) Debug.LogWarning($"Classic Horror: the nearest hiding place to the {kind} at {place} is {nearest:0} m away.");
                }
            }
            return spots.ToArray();
        }

        /// <summary>Whether a cabinet at <paramref name="spot"/> would stand in a shot filmed from <paramref name="eye"/> towards <paramref name="look"/>.</summary>
        static bool InShot(Vector3 spot, Vector3 eye, Vector3 look) {
            Vector3 direction = Vector3.ProjectOnPlane(look - eye, Vector3.up), to = Vector3.ProjectOnPlane(spot - eye, Vector3.up);
            return to.magnitude < direction.magnitude + ShotKeepOutBeyond && Vector3.Angle(direction, to) < ShotKeepOutAngle;
        }

        /// <summary>A shot's keep-out: half its width (degrees, wider than the lens so nothing pokes in at the edge) and how far past its subject (metres).</summary>
        const float ShotKeepOutAngle = 40f, ShotKeepOutBeyond = 8f;

        /// <summary>
        /// The Taking's last shot: the most central singer's grave and its lantern, filmed from in front of it, the camera
        /// drawing in from <paramref name="start"/> to <paramref name="eye"/>.
        /// </summary>
        static void GravesShot(CH_Map map, out Vector3 eye, out Vector3 start, out Vector3 look) {
            Vector3 centre = Vector3.zero;
            foreach (Transform grave in map.graves) centre += grave.position / map.graves.Length;
            Transform subject = map.graves[0];
            foreach (Transform grave in map.graves)
                if ((grave.position - centre).sqrMagnitude < (subject.position - centre).sqrMagnitude) subject = grave;
            Vector3 facing = Vector3.ProjectOnPlane(subject.forward, Vector3.up).normalized;
            eye = subject.position - facing * GravesShotBack + Vector3.up * GravesShotRise;
            look = subject.position + facing * GravesShotStone + Vector3.up * GravesShotLookUp;
            start = eye - facing * GravesShotPull + Vector3.up * GravesShotPullRise;
        }

        /// <summary>Where the graves shot ends (back from and up over the grave's foot), and how far further back and up it starts.</summary>
        const float GravesShotBack = 4.5f, GravesShotRise = 1.5f, GravesShotPull = 3f, GravesShotPullRise = 1f;
        /// <summary>The graves shot looks at the stone (this far past the grave's foot mark) at this height.</summary>
        const float GravesShotStone = 0.75f, GravesShotLookUp = 0.7f;

        /// <summary>
        /// Stands <paramref name="count"/> cabinets in the open ground between <see cref="CoverMinimumDistance"/> and
        /// <see cref="CoverMaximumDistance"/> of <paramref name="around"/>, doors facing it, each on the NavMesh with room to
        /// stand in front of it, so there is somewhere to run to from a station. Positions are tried in a fixed spiral, so a
        /// rebuild puts them in the same places.
        /// </summary>
        static void PlaceCover(Transform group, List<(Transform body, string label)> furniture, Vector3 around, string prefab, string label, int count, Vector3? stage = null, float stageClearance = 0f,
            float maximumDistance = CoverMaximumDistance, (Vector3 eye, Vector3 look)? shot = null) {
            Vector3 room = prefab == OuthousePrefab ? OuthouseHalfExtents : WardrobeHalfExtents;
            int placed = 0;
            for (int attempt = 0; attempt < 90 && placed < count; attempt++) {
                float angle = attempt * 137.5f * Mathf.Deg2Rad;
                float distance = Mathf.Lerp(CoverMinimumDistance, maximumDistance, (attempt % 7) / 6f);
                Vector3 spot = around + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                spot.y = GroundHeight(spot);
                if (spot.y < waterLevel + 0.1f || !NavMesh.SamplePosition(spot, out NavMeshHit onMesh, 0.6f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(onMesh.position.y - spot.y) > 0.4f) continue;
                // And ground to stand on in front of its door, where the hiding place's exit will be.
                Vector3 door = spot + (around - spot).normalized * (room.z + CH_HidingSpot.ExitOutside);
                if (!NavMesh.SamplePosition(door, out NavMeshHit atDoor, CH_HidingSpot.ExitStandSearch, NavMesh.AllAreas) || atDoor.position.y < waterLevel + 0.1f) continue;
                if (stage.HasValue && Vector3.ProjectOnPlane(spot - stage.Value, Vector3.up).magnitude < stageClearance) continue;
                if (shot.HasValue && InShot(spot, shot.Value.eye, shot.Value.look)) continue;
                Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(around - spot, Vector3.up));
                // Room for the body, with nothing standing in it (lifted a hand's width, so uneven ground does not count).
                if (Physics.CheckBox(spot + Vector3.up * (room.y + CoverGroundClearance), room, facing, mask, QueryTriggerInteraction.Ignore)) continue;
                bool crowded = false;
                foreach (var (other, _) in furniture) if (Vector3.Distance(other.position, spot) < 3.5f) { crowded = true; break; }
                if (crowded) continue;
                GameObject added = Instance(prefab, group, label);
                added.transform.SetPositionAndRotation(spot, facing);
                AddObstacle(added);
                furniture.Add((added.transform, label));
                placed++;
            }
            if (placed < count) Debug.LogWarning($"Classic Horror: only {placed} of {count} \"{label}\" hiding places fitted near {around}.");
        }

        // ---- The music box -------------------------------------------------------------------------------------------------

        static Transform[] BuildMusicBoxSpots(Transform set) {
            Transform group = Group(set, "Music box spots");
            var spots = new List<Transform>();
            foreach (var (position, label) in MusicBoxHints) {
                if (!Physics.Raycast(position + Vector3.up * 1.6f, Vector3.down, out RaycastHit surface, 3f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!NavMesh.SamplePosition(surface.point, out _, 2.5f, NavMesh.AllAreas)) continue;
                if (!CanBeTakenFrom(surface.point)) { Debug.LogWarning($"Classic Horror: the music box spot \"{label}\" cannot be seen from anywhere a player can stand; skipped."); continue; }
                spots.Add(Mark(group, "Music box: " + label, surface.point, Vector3.forward));
            }
            if (spots.Count == 0) Debug.LogWarning("Classic Horror: no music box spot was reachable; it will use a search location.");
            return spots.ToArray();
        }

        /// <summary>
        /// A player can stand within arm's reach of <paramref name="point"/> and see the box there, as the client's pick-up
        /// check does (eye to a point just above the box, nothing in between): not tucked behind a bed or under a shelf.
        /// </summary>
        static bool CanBeTakenFrom(Vector3 point) {
            Vector3 box = point + Vector3.up * 0.3f;
            for (int step = 0; step < 8; step++) {
                Vector3 direction = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward;
                foreach (float distance in new[] { 0.9f, 1.4f }) {
                    if (!NavMesh.SamplePosition(point + direction * distance, out NavMeshHit stand, 0.35f, NavMesh.AllAreas)) continue;
                    // The NavMesh is his, and runs under beds and tables: nothing may hang over where a player would stand.
                    if (Physics.Raycast(stand.position + Vector3.up * 0.25f, Vector3.up, PlayerEyeHeight, mask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 eye = stand.position + Vector3.up * PlayerEyeHeight, toBox = box - eye;
                    if (!Physics.Raycast(eye, toBox.normalized, Mathf.Max(0f, toBox.magnitude - 0.2f), mask, QueryTriggerInteraction.Ignore)) return true;
                }
            }
            return false;
        }

        /// <summary>A standing player's eye above the NavMesh.</summary>
        const float PlayerEyeHeight = 1.45f;

        // ---- Cutscenes -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The camera marks for each scene, placed from the harbour, the chapel and the graveyard so they follow the set if
        /// it moves. Shot lengths match the voice cues in <see cref="CH_Story.CutsceneLines"/>.
        /// </summary>
        static CH_CutsceneSet BuildCutscenes(Transform set, CH_Map map, Harbour harbour) {
            Transform group = Group(set, "Cutscenes");
            var cutscenes = group.gameObject.AddComponent<CH_CutsceneSet>();
            Vector3 up = Vector3.up, outward = harbour.outward, side = harbour.side;
            Vector3 boat = harbour.hull.position, shore = harbour.shore.position, deck = harbour.boarding.position;
            // Diagonally away from the jetty, past the boat: the widest stretch of open lake, where the ferry leaves.
            Vector3 open = (outward + side).normalized;
            Vector3 village = Grounded(shore - outward * 38f);
            // Crane watches from out on the lake, waist deep, where nothing on the shore hides him.
            Vector3 watcher = new Vector3(deck.x, lakeSurface - 0.9f, deck.z) + outward * 18f + side * 14f;
            Vector3 chapel = ChapelDoor, altar = map.altar.position;
            GravesShot(map, out Vector3 gravesEye, out Vector3 gravesStart, out Vector3 gravesLook);
            Vector3 boatWater = new(boat.x, lakeSurface, boat.z);
            // Mara stands at the jetty's end looking out. He rises waist deep from the open lake straight off the end, where
            // the water is deep and nothing grows (beside the jetty the bed is reeds and grass), and climbs onto the end.
            Vector3 edge = harbour.jettyEnd;
            Vector3 riseTo = new Vector3(edge.x, lakeSurface - 0.8f, edge.z) + outward * TakingRiseOffEnd, riseFrom = riseTo - up * 2.2f;
            if (!IsWater(riseTo)) Debug.LogWarning($"[Drowned Choir] the Taking: the lake off the jetty's end at {riseTo} is shallow; Crane will rise from its bed.");
            // He lands an arm's length in front of her, not inside her coat.
            Vector3 onEdge = edge + outward * TakingGrabReach;
            // Once he has her, she is held at his side, never inside him: the cut to the drag-under puts her there.
            Vector3 heldBeside = side * TakingHeldBeside;
            Vector3 struggle = (edge + riseTo) * 0.5f;
            // Filmed from behind Mara's shoulder on the open side, so the lake and its mist are behind him and both are in frame.
            Vector3 overShoulder = (-outward - side).normalized;

            // A stand-in priest's mark faces the way he looks; camera marks are aimed by their shot's look-at instead.
            Transform M(string scene, string name, Vector3 position, Vector3? facing = null) => Mark(group, scene + ": " + name, position, facing ?? Vector3.forward);

            // Mara: at the tiller by the engine (right hand on its grip), on the jetty planks, at the jetty's open edge.
            Vector3 helm = HelmStand(harbour);

            cutscenes.scenes = new[] {
                new CH_CutsceneSet.Scene {
                    phase = CH_Phase.Prologue,
                    titleCard = "THE DROWNED CHOIR\nHollowmere, the night of the flood",
                    shots = new[] {
                        Take(M("Prologue", "1 from", boatWater + open * 26f + up * 3f), M("Prologue", "1 to", boatWater + open * 14f + up * 2.2f), M("Prologue", "1 look", village + up * 5f), 8.2f, 50f,
                            maraMark: M("Prologue", "1 mara", helm, -outward), maraTarget: harbour.tillerGrip, maraPose: ActorPose.Helm),
                        Take(M("Prologue", "2 from", deck + up * 1.8f + side * 2.2f + outward * 1.5f), M("Prologue", "2 to", deck + up * 1.7f + side * 1.4f - outward * 0.5f), M("Prologue", "2 look", village + up * 3f), 7.2f, 55f,
                            maraMark: M("Prologue", "2 mara from", deck - outward * 1.8f + side * 0.3f), maraTarget: M("Prologue", "2 mara to", deck - outward * 3.6f + side * 0.3f), maraPose: ActorPose.Walk),
                        Take(M("Prologue", "3 from", harbour.stern.position + up * 1.1f - side * 1.6f + outward * 0.8f), null, harbour.stern, 6.2f, 45f, shake: 0.7f, cue: "thud"),
                        Take(M("Prologue", "4 from", deck + up * 1.7f + outward * 1f), M("Prologue", "4 to", deck + up * 1.7f - outward * 2f), M("Prologue", "4 look", watcher + up * 1.6f), 6.2f, 28f,
                            actorMark: M("Prologue", "4 priest", watcher, deck - watcher), actorPose: ActorPose.Stand, cue: "bell"),
                        Take(M("Prologue", "5 from", deck + up * 2.2f + side * 3f + outward * 2f), M("Prologue", "5 to", deck + up * 7f + side * 6f + outward * 9f), M("Prologue", "5 look", deck + up * 1f), 9.2f, 55f,
                            maraMark: M("Prologue", "5 mara", deck - outward * 1.2f + side * 0.4f, -outward), maraPose: ActorPose.Stand)
                    }
                },
                // The returning crew's prologue: the crash, his face on the lake, and Mara's orders (CH_Story.CutsceneLines).
                new CH_CutsceneSet.Scene {
                    phase = CH_Phase.Arrival,
                    titleCard = "THE DROWNED CHOIR\nBack at Hollowmere",
                    shots = new[] {
                        Take(M("Arrival", "1 from", harbour.stern.position + up * 1.1f - side * 1.6f + outward * 0.8f), null, harbour.stern, 5.8f, 45f, shake: 0.7f, cue: "thud"),
                        Take(M("Arrival", "2 from", deck + up * 1.7f + outward * 1f), M("Arrival", "2 to", deck + up * 1.7f - outward * 1f), M("Arrival", "2 look", watcher + up * 1.6f), 3.4f, 28f,
                            actorMark: M("Arrival", "2 priest", watcher, deck - watcher), actorPose: ActorPose.Stand, cue: "bell"),
                        Take(M("Arrival", "3 from", deck + up * 2.2f + side * 3f + outward * 2f), M("Arrival", "3 to", deck + up * 7f + side * 6f + outward * 9f), M("Arrival", "3 look", deck + up * 1f), 9.4f, 55f,
                            maraMark: M("Arrival", "3 mara", deck - outward * 1.2f + side * 0.4f, -outward), maraPose: ActorPose.Stand)
                    }
                },
                new CH_CutsceneSet.Scene {
                    phase = CH_Phase.Taking,
                    shots = new[] {
                        Take(M("Taking", "1 from", boat + side * 4f + up * 2f), M("Taking", "1 to", boat + side * 3.4f + up * 1.8f + outward * 1f), M("Taking", "1 look", boat + up * 0.8f), 6f, 50f, shake: 0.35f, cue: "engine",
                            maraMark: M("Taking", "1 mara", helm, -outward), maraTarget: harbour.tillerGrip, maraPose: ActorPose.Helm),
                        Take(M("Taking", "2 from", edge + overShoulder * 3.6f + up * 1.8f), M("Taking", "2 to", edge + overShoulder * 3.0f + up * 1.7f), M("Taking", "2 look", struggle + up * 1.25f), 5.2f, 50f,
                            actorMark: M("Taking", "2 priest from", riseFrom), actorTarget: M("Taking", "2 priest to", riseTo), actorPose: ActorPose.Rise, shake: 0.5f, cue: "splash",
                            maraMark: M("Taking", "2 mara", edge, riseTo - edge), maraPose: ActorPose.Stand),
                        // He lunges onto the jetty's edge, where Mara stands, and drags her under at his side.
                        Take(M("Taking", "3 from", edge + overShoulder * 2.8f + up * 1.6f), null, M("Taking", "3 look", onEdge + up * 1.2f), 2f, 48f,
                            actorMark: M("Taking", "3 priest from", riseTo), actorTarget: M("Taking", "3 priest to", onEdge), actorPose: ActorPose.Lunge, shake: 0.8f, cue: "scream",
                            maraMark: M("Taking", "3 mara", edge, riseTo - edge), maraPose: ActorPose.Stand),
                        // Framed on the pair as he takes her, so they sink down through the shot rather than start with their heads cut off.
                        Take(M("Taking", "3b from", edge + overShoulder * 4.2f + up * 1.9f), null, M("Taking", "3b look", Vector3.Lerp(onEdge, riseTo, 0.5f) + up * 1.4f), 1.8f, 50f,
                            actorMark: M("Taking", "3b priest from", onEdge), actorTarget: M("Taking", "3b priest to", riseTo), actorPose: ActorPose.Sink, shake: 0.5f, cue: "splash",
                            maraMark: M("Taking", "3b mara from", onEdge + heldBeside, -side), maraTarget: M("Taking", "3b mara to", riseTo + heldBeside), maraPose: ActorPose.Sink),
                        Take(M("Taking", "4 from", chapel - Vector3.forward * 20f + up * 3f), M("Taking", "4 to", chapel - Vector3.forward * 12f + up * 2.5f), M("Taking", "4 look", chapel + up * 4f), 6f, 50f, cue: "bell", fill: 0.5f),
                        Take(M("Taking", "5 from", gravesStart), M("Taking", "5 to", gravesEye), M("Taking", "5 look", gravesLook), 8f, 50f, fill: 1f)
                    }
                },
                new CH_CutsceneSet.Scene {
                    phase = CH_Phase.ChapelOpens,
                    shots = new[] {
                        Take(M("Chapel", "from", chapel - Vector3.forward * 6f + up * 1.8f), M("Chapel", "to", chapel + Vector3.forward * 9f + up * 1.8f), M("Chapel", "look", altar + up * 0.6f), 10f, 55f, shake: 0.25f, cue: "doors")
                    }
                },
                BuildDeparture(harbour, M)
            };
            cutscenes.ferry = harbour.ferry;
            cutscenes.ferryWake = BuildFerryWake(harbour);
            return cutscenes;
        }

        /// <summary>Where Mara stands at the helm: beside the tiller extension, facing the bow, its grip at her right hand, on the stern's boards.</summary>
        static Vector3 HelmStand(Harbour harbour) {
            Vector3 bow = -harbour.outward, right = Vector3.Cross(Vector3.up, bow);
            Vector3 stand = harbour.tillerGrip.position - right * HelmBeside - bow * HelmBehind;
            return new Vector3(stand.x, harbour.stern.position.y - 0.2f, stand.z);
        }

        /// <summary>Mara's stance at the helm: how far to the left of the extension's grip she stands, and how far behind it (metres).</summary>
        const float HelmBeside = 0.32f, HelmBehind = 0.1f;

        /// <summary>
        /// The ferry turns her bow to the open lake and sails, Mara at the tiller; from the bow we look back past her at
        /// Father Crane, standing at the end of the jetty, watching his bell leave. Marks for Mara and the bow camera are
        /// parented to the ferry so they travel with it.
        /// </summary>
        static CH_CutsceneSet.Scene BuildDeparture(Harbour harbour, System.Func<string, string, Vector3, Vector3?, Transform> M) {
            Vector3 up = Vector3.up, outward = harbour.outward, side = harbour.side;
            Vector3 centre = harbour.hull.position, bow = -outward;
            Vector3 open = (outward + side).normalized, across = Vector3.Cross(up, open).normalized;
            Quaternion turn = Quaternion.FromToRotation(bow, open);
            Transform ferry = harbour.ferry;
            // The ferry's pose with its hull centre at centreAt, turned by rotation from its mooring.
            Transform Leg(string name, Vector3 centreAt, Quaternion rotation) {
                Transform mark = M("Departure", name, centreAt + rotation * (ferry.position - centre), null);
                mark.rotation = rotation * ferry.rotation;
                return mark;
            }
            Transform Aboard(string name, Vector3 position, Vector3 facing) {
                Transform mark = M("Departure", name, position, facing);
                mark.SetParent(ferry, true);
                return mark;
            }
            Vector3 turned = centre + open * DepartureTurnOut;
            // Then out into the lake down a lane the hull fits: the wreck lies off this shore.
            Vector3 lane = ClearLane(turned, open, ferry, harbour.boatLength, harbour.boatWidth, out float run);
            Vector3 away = turned + lane * run;
            Quaternion sailing = Quaternion.FromToRotation(bow, lane);
            Transform tiller = Aboard("mara (tiller)", HelmStand(harbour), bow);
            Transform hullLook = Aboard("hull look", centre + up * 1f, bow);
            Transform bowCamera = Aboard("bow camera", centre + bow * (harbour.boatLength * 0.42f) + up * 1.9f, -bow);
            return new CH_CutsceneSet.Scene {
                phase = CH_Phase.Departure,
                shots = new[] {
                    // Off the bow quarter and high enough to see the wake open behind the stern as she turns out.
                    Take(M("Departure", "1 from", turned + open * 9f + across * 6f + up * 3.2f, null), M("Departure", "1 to", turned + open * 11f + across * 7f + up * 3.6f, null), hullLook, 7f, 50f,
                        shake: 0.2f, cue: "engine", maraMark: tiller, maraTarget: harbour.tillerGrip, maraPose: ActorPose.Helm, ferryTarget: Leg("1 ferry", turned, turn)),
                    Take(bowCamera, null, M("Departure", "2 look", harbour.jettyEnd + up * 1.3f, null), 9f, 32f,
                        actorMark: M("Departure", "2 priest", harbour.jettyEnd, open), actorPose: ActorPose.Stand, cue: "bell",
                        maraMark: tiller, maraTarget: harbour.tillerGrip, maraPose: ActorPose.Helm, ferryTarget: Leg("2 ferry", away, sailing))
                }
            };
        }

        const float DepartureTurnOut = 9f, DepartureRun = 30f, DepartureMinRun = 18f, LaneClearance = 2f, LaneHullHeight = 2.5f;
        // Bigger than this is the lake, the terrain's skirts or the sky, not something a boat could hit.
        const float MaxObstacleSize = 100f;
        static readonly float[] LaneTurns = { 0f, -12f, 12f, -24f, 24f, -36f, 36f, -48f, 48f };

        /// <summary>
        /// The way out from <paramref name="start"/>, turned from <paramref name="open"/> by the smallest angle that works,
        /// and how far (<paramref name="run"/>, up to <see cref="DepartureRun"/>) the hull can sail down it, bow first,
        /// without passing through anything in the scene. Anything the moored-out hull already overlaps is not in the way.
        /// </summary>
        static Vector3 ClearLane(Vector3 start, Vector3 open, Transform ferry, float hullLength, float hullWidth, out float run) {
            // The hull's footprint sailing along direction, as a world box: what it sweeps through the water.
            Bounds Hull(Vector3 centre, Vector3 direction) {
                Vector3 along = direction * (hullLength * 0.5f), across = Vector3.Cross(Vector3.up, direction) * (hullWidth * 0.5f);
                var box = new Bounds(centre + along + across, Vector3.zero);
                box.Encapsulate(centre + along - across);
                box.Encapsulate(centre - along + across);
                box.Encapsulate(centre - along - across);
                box.Encapsulate(centre + Vector3.up * LaneHullHeight);
                return box;
            }
            var obstacles = new List<Bounds>();
            Bounds moored = Hull(start, open);
            foreach (Renderer part in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) {
                if (!part.enabled || part is ParticleSystemRenderer || part.transform.IsChildOf(ferry)) continue;
                Bounds box = part.bounds;
                if (box.size.x > MaxObstacleSize || box.size.z > MaxObstacleSize || moored.Intersects(box)) continue;
                obstacles.Add(box);
            }
            float ClearRun(Vector3 direction) {
                for (float distance = 1f; distance <= DepartureRun; distance += 1f) {
                    Bounds at = Hull(start + direction * distance, direction);
                    foreach (Bounds box in obstacles) if (at.Intersects(box)) return distance - 1f;
                }
                return float.MaxValue;
            }
            Vector3 best = open;
            float longest = -1f;
            foreach (float angle in LaneTurns) {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * open;
                float clear = ClearRun(direction);
                if (clear >= DepartureRun) { run = DepartureRun; return direction; }
                if (clear > longest) { longest = clear; best = direction; }
            }
            run = Mathf.Max(0f, longest - LaneClearance);
            if (run < DepartureMinRun) Debug.LogWarning($"Classic Horror: the ferry only has {run:0} m of clear water to sail out from {start}; check the harbour.");
            return best;
        }

        static Shot Take(Transform from, Transform to, Transform lookAt, float seconds, float fieldOfView, Transform actorMark = null,
            Transform actorTarget = null, ActorPose actorPose = ActorPose.Hidden, float shake = 0f, string cue = null,
            Transform maraMark = null, Transform maraTarget = null, ActorPose maraPose = ActorPose.Hidden, Transform ferryTarget = null, float fill = 0f) => new() {
            from = from, to = to, lookAt = lookAt, seconds = seconds, fieldOfView = fieldOfView, actorMark = actorMark,
            actorTarget = actorTarget, actorPose = actorMark != null ? actorPose : ActorPose.Hidden, shake = shake, cue = cue ?? string.Empty,
            maraMark = maraMark, maraTarget = maraTarget, maraPose = maraMark != null ? maraPose : ActorPose.Hidden, ferryTarget = ferryTarget, fill = fill
        };

        // ---- Helpers -------------------------------------------------------------------------------------------------------

        static Transform Group(Transform parent, string name) {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static Transform Mark(Transform parent, string name, Vector3 position, Vector3 forward) {
            var mark = new GameObject(name).transform;
            mark.SetParent(parent, false);
            forward.y = 0f;
            mark.SetPositionAndRotation(position, forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward) : Quaternion.identity);
            return mark;
        }

        static GameObject Instance(string path, Transform parent, string name) {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load(path), parent);
            instance.name = name;
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        /// <summary>A carving NavMeshObstacle, so the priest walks round furniture added after the bake.</summary>
        static void AddObstacle(GameObject target) {
            Bounds body = WorldBounds(target);
            var obstacle = target.AddComponent<NavMeshObstacle>();
            obstacle.carving = true;
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = target.transform.InverseTransformPoint(body.center);
            obstacle.size = target.transform.InverseTransformVector(body.size);
            obstacle.size = new Vector3(Mathf.Abs(obstacle.size.x), Mathf.Abs(obstacle.size.y), Mathf.Abs(obstacle.size.z));
        }

        /// <summary>
        /// Turns <paramref name="target"/> so its longest horizontal side runs along <paramref name="axis"/>. Returns its
        /// length and width (measured unrotated, so a diagonal heading does not inflate them) and its bounds at the origin.
        /// </summary>
        static Vector2 AlignLongAxis(GameObject target, Vector3 axis, out Bounds atOrigin) {
            target.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds local = WorldBounds(target);
            bool longX = local.size.x > local.size.z;
            float yaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg + (longX ? -90f : 0f);
            target.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            atOrigin = WorldBounds(target);
            return longX ? new Vector2(local.size.x, local.size.z) : new Vector2(local.size.z, local.size.x);
        }

        /// <summary>Moves <paramref name="target"/> so its bounds are centred on <paramref name="centre"/> with their top at <paramref name="top"/>.</summary>
        static void PlaceBounds(GameObject target, Bounds atOrigin, Vector3 centre, float top) {
            Vector3 offset = atOrigin.center - target.transform.position;
            target.transform.position = new Vector3(centre.x - offset.x, top - atOrigin.max.y + target.transform.position.y, centre.z - offset.z);
        }

        static Bounds WorldBounds(GameObject root) {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer part in renderers) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        static float Extent(Bounds bounds, Vector3 direction) =>
            Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;

        /// <summary>Of the four horizontal sides along <paramref name="forward"/> and <paramref name="right"/>, the one with the most open space.</summary>
        static Vector3 OpenSide(Vector3 from, Vector3 forward, Vector3 right) => OpenSide(from, forward, right, out _);

        static Vector3 OpenSide(Vector3 from, Vector3 forward, Vector3 right, out float clearance) {
            Vector3 best = forward;
            clearance = -1f;
            foreach (Vector3 direction in new[] { forward, -forward, right, -right }) {
                Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;
                // Start a little outside the furniture itself.
                Vector3 start = from + flat * 0.6f;
                float free = Physics.Raycast(start, flat, out RaycastHit hit, 3f, mask, QueryTriggerInteraction.Ignore) ? hit.distance : 3f;
                if (free <= clearance) continue;
                clearance = free;
                best = flat;
            }
            clearance += 0.6f;
            return best;
        }

        static Transform Nearest(string prefix, Vector3 near, float radius) {
            Transform best = null;
            float bestDistance = radius;
            foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (!candidate.name.StartsWith(prefix)) continue;
                float distance = Vector3.Distance(candidate.position, near);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = candidate;
            }
            return best;
        }

        /// <summary><paramref name="count"/> of <paramref name="candidates"/>, each as far as possible from those already taken, starting nearest <paramref name="start"/>.</summary>
        static List<Transform> Spread(List<Transform> candidates, int count, Vector3 start) {
            var chosen = new List<Transform>();
            Transform first = candidates[0];
            foreach (Transform candidate in candidates)
                if (Vector3.Distance(candidate.position, start) < Vector3.Distance(first.position, start)) first = candidate;
            chosen.Add(first);
            while (chosen.Count < count) {
                Transform best = null;
                float bestScore = -1f;
                foreach (Transform candidate in candidates) {
                    if (chosen.Contains(candidate)) continue;
                    float nearest = float.MaxValue;
                    foreach (Transform taken in chosen) nearest = Mathf.Min(nearest, Vector3.Distance(candidate.position, taken.position));
                    if (nearest <= bestScore) continue;
                    bestScore = nearest;
                    best = candidate;
                }
                chosen.Add(best);
            }
            return chosen;
        }

        /// <summary>
        /// A thin mist lying on the open lake around the harbour, drifting slowly. At night the dark water and the dark
        /// shore read alike from the jetty; the mist on the water (and a little over the reeds) tells them apart.
        /// </summary>
        static void BuildLakeMist(Transform set, Harbour harbour) {
            Vector3 open = (harbour.outward + harbour.side).normalized;
            var mist = new GameObject("Lake Mist");
            mist.transform.SetParent(set, false);
            mist.transform.position = new Vector3(harbour.boarding.position.x, lakeSurface + LakeMistHeight, harbour.boarding.position.z) + open * LakeMistReach * 0.4f;
            var particles = mist.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 30f;
            main.startLifetime = 36f;
            main.startSpeed = 0.12f;
            // Many small, faint, ragged puffs rather than a few big discs: no single one reads, and they overlap into a layer.
            main.startSize = new ParticleSystem.MinMaxCurve(LakeMistPuffSize * 0.6f, LakeMistPuffSize * 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, LakeMistAlpha);
            main.maxParticles = LakeMistPuffs;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = LakeMistPuffs / main.startLifetime.constant;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(LakeMistReach, 0.3f, LakeMistReach);
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = mist.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = CH_Authoring.LakeMistMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>The lake mist: its height above the water and the width of open lake it covers (metres), and its puffs.</summary>
        const float LakeMistHeight = 0.35f, LakeMistReach = 70f, LakeMistPuffSize = 4.5f, LakeMistAlpha = 0.05f;
        const int LakeMistPuffs = 700;

        /// <summary>
        /// The ferry's wake: foam puffs per metre sailed, how long each lasts, how wide it starts and spreads, and how fast
        /// the two arms of the V drift outward from the hull (metres per second).
        /// </summary>
        const float WakePerMetre = 18f, WakeSeconds = 9f, WakeStartSize = 1.5f, WakeSpreadSize = 2.4f, WakeAlpha = 0.035f, WakeArmSpeed = 2.4f;
        /// <summary>Puffs a second the propeller churns up at the stern whatever the speed, so the slow turn out from the jetty foams too.</summary>
        const float WakeChurnPerSecond = 14f;
        /// <summary>Enough foam for the longest run at <see cref="WakePerMetre"/> over <see cref="WakeSeconds"/>.</summary>
        const int WakeMaxParticles = 1500;

        /// <summary>
        /// Foam that the ferry leaves behind when a scene sails it: emitted at the stern by distance travelled (so a moored
        /// boat leaves none; the propeller's churn adds a steady trickle while a scene runs the engine), in world space so the trail stays on the water, widening and fading as it falls behind. A
        /// centre trail and two arms drifting out to either side make a V that lasts several boat lengths.
        /// </summary>
        static ParticleSystem BuildFerryWake(Harbour harbour) {
            var wake = new GameObject("Ferry Wake");
            wake.transform.SetParent(harbour.ferry, false);
            Vector3 stern = harbour.stern.position;
            wake.transform.position = new Vector3(stern.x, lakeSurface + 0.04f, stern.z) + harbour.outward * 0.4f;
            ParticleSystem centre = ConfigureWake(wake, 0f, 0.35f);
            var churn = centre.emission;
            churn.rateOverTime = WakeChurnPerSecond;
            foreach (float side in new[] { -1f, 1f }) {
                var arm = new GameObject(side < 0f ? "Wake port arm" : "Wake starboard arm");
                arm.transform.SetParent(wake.transform, false);
                arm.transform.localPosition = new Vector3(0f, 0f, side * 0.5f); // the hull is long along its local x, so its beam is z
                ConfigureWake(arm, side * WakeArmSpeed, 1f);
            }
            return centre;
        }

        /// <summary>One trail of foam on <paramref name="holder"/>, drifting across the beam (the hull's local z) at <paramref name="drift"/> m/s.</summary>
        static ParticleSystem ConfigureWake(GameObject holder, float drift, float alphaScale) {
            var particles = holder.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = WakeSeconds;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(WakeStartSize * 0.7f, WakeStartSize * 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.66f, 0.72f, WakeAlpha * alphaScale * 2f);
            main.maxParticles = WakeMaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = WakePerMetre;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.3f, 0f, drift == 0f ? 1.2f : 0.4f);
            if (drift != 0f) {
                var spread = particles.velocityOverLifetime;
                spread.enabled = true;
                spread.space = ParticleSystemSimulationSpace.Local;
                // Across the beam (local z). Unity ignores the velocity unless all three axes use the same curve mode.
                spread.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                spread.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                spread.z = new ParticleSystem.MinMaxCurve(drift * 0.7f, drift * 1.3f);
            }
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(WakeSpreadSize / WakeStartSize, AnimationCurve.EaseInOut(0f, 1f / (WakeSpreadSize / WakeStartSize), 1f, 1f));
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.25f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = CH_Authoring.FerryWakeMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }

        /// <summary>
        /// The Taking: how far off the jetty's end (past Mara's mark) he rises, how far in front of her he lands, and how
        /// far to his side she is held as he drags her under (half his width and half hers, so the two never overlap).
        /// </summary>
        const float TakingRiseOffEnd = 1.6f, TakingGrabReach = 0.55f, TakingHeldBeside = 0.62f;

        /// <summary>The lake bed is deeper than this under open water, so a hull floats clear of it.</summary>
        const float LakeDraught = 1f;

        /// <summary>The terrain under <paramref name="point"/> is below the lake by more than a hull's draught.</summary>
        static bool IsWater(Vector3 point) => TerrainHeight(point) < lakeSurface - LakeDraught && !Blocked(point);

        /// <summary>Something built (a pier, a wall, a house) stands at <paramref name="point"/> above the water line.</summary>
        static bool Blocked(Vector3 point) {
            Vector3 top = new(point.x, lakeSurface + 12f, point.z);
            return SolidBelow(top, 12f - 0.15f, out RaycastHit hit) && hit.collider.GetComponent<TerrainCollider>() == null;
        }

        static float TerrainHeight(Vector3 point) {
            foreach (Terrain terrain in Terrain.activeTerrains) {
                Vector3 local = point - terrain.transform.position;
                Vector3 size = terrain.terrainData.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                return terrain.SampleHeight(point) + terrain.transform.position.y;
            }
            return float.MinValue;
        }

        /// <summary>The first surface below <paramref name="point"/> (from 3 m above it), or the terrain.</summary>
        static float GroundHeight(Vector3 point) =>
            SolidBelow(point + Vector3.up * 3f, 12f, out RaycastHit hit) ? hit.point.y : TerrainHeight(point);

        /// <summary>The first hit straight down from <paramref name="origin"/> that is not the lake's surface (its planes have colliders).</summary>
        static bool SolidBelow(Vector3 origin, float distance, out RaycastHit solid) {
            solid = default;
            float nearest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, distance, mask, QueryTriggerInteraction.Ignore)) {
                if (hit.collider.name.StartsWith("WaterPlane") || hit.distance >= nearest) continue;
                nearest = hit.distance;
                solid = hit;
            }
            return nearest < float.MaxValue;
        }

        static Vector3 Grounded(Vector3 point) {
            float top = Mathf.Max(TerrainHeight(point), waterLevel) + 30f;
            return Physics.Raycast(new Vector3(point.x, top, point.z), Vector3.down, out RaycastHit hit, 60f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point : new Vector3(point.x, Mathf.Max(TerrainHeight(point), waterLevel), point.z);
        }
    }
}
