using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// Ryan > Murder Mystery > Build Hotel: builds Hotel Aurora (<see cref="MM_HotelPlan"/>) into
    /// murder_mystery_start beside the mansion, bakes its NavMesh into an asset next to it and gives it its
    /// <see cref="MM_MapSite"/>. The map is saved as a prefab (map_hotel/MM_MapHotel.prefab) with one instance in
    /// the scene. The root is saved switched off: the server shows the map a round is played on.
    /// Run it in a client (non-server) Editor; the server clone loads the same scene and NavMesh asset.
    /// </summary>
    public static class MM_HotelAssets {
        public const string RootName = "Map Hotel";
        const string Folder = MM_Authoring.Root + "/map_hotel";
        const string MaterialFolder = Folder + "/Materials";
        const string NavMeshPath = Folder + "/NavMesh-Hotel.asset";
        /// <summary>The built map is a prefab: the scene holds one instance of it, so a rebuild changes the prefab, not the scene file.</summary>
        const string PrefabPath = Folder + "/MM_MapHotel.prefab";
        /// <summary>World units per plan metre: a 1.8 m person is the game's 5.6 m robot.</summary>
        public const float MapScale = 5.6f / 1.8f;
        /// <summary>Where the plan's origin (the hotel's south-west corner) sits in the world: north of the mansion, on its ground level.</summary>
        public static readonly Vector3 Origin = new(860f, 12f, 1500f);
        /// <summary>The NavMesh area the pool's basin is given, so NPCs, coins and spawns stay out of the water.</summary>
        const int NotWalkableArea = 1;

        [MenuItem("Ryan/Murder Mystery/Build Hotel")]
        public static void Build() {
            EnsureFolder(Folder);
            MM_Authoring.EditInStartScene(scene => {
                foreach (GameObject old in scene.GetRootGameObjects())
                    if (old.name == RootName)
                        Object.DestroyImmediate(old);
                MM_HotelBuilder builder = new(new MM_HotelMaterials(MaterialFolder), MapScale, RootName);
                Transform root = builder.Build();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root.gameObject, scene);
                root.position = Origin;

                MM_MapSite site = root.gameObject.AddComponent<MM_MapSite>();
                site.id = MM_MapId.Hotel;
                site.fogColor = MM_HotelLighting.FogColor;
                site.fogDensity = MM_HotelLighting.FogDensity;
                site.ambientSky = MM_HotelLighting.AmbientSky;
                site.ambientEquator = MM_HotelLighting.AmbientEquator;
                site.ambientGround = MM_HotelLighting.AmbientGround;
                site.moonColor = MM_HotelLighting.MoonColor;
                site.moonIntensity = MM_HotelLighting.MoonIntensity;

                NavMeshModifier pool = builder.PoolBasin.gameObject.AddComponent<NavMeshModifier>();
                pool.overrideArea = true;
                pool.area = NotWalkableArea;
                pool.applyToChildren = true;
                BakeNavMesh(root.gameObject, MM_MapWiring.AgentTypeOfMansion(scene));

                (int lights, string where) = builder.CheckLightReach();
                string reach = $"at most {lights} lights reach one surface ({where})";
                if (lights > MM_HotelLighting.MaxLightsPerObject)
                    Debug.LogWarning($"[MM] Hotel: {reach}, over URP's {MM_HotelLighting.MaxLightsPerObject} per object; lamp pools there will pop.");
                Debug.Log($"[MM] Built {MM_HotelPlan.MapName}: {MM_HotelPlan.Rooms.Length} rooms, {MM_HotelPlan.Props.Length} props, {builder.LightCount} lights, {reach}.");
                // Saved off: MM_MapSite.Show turns on the map being played.
                root.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction);
                return true;
            });
            AssetDatabase.SaveAssets();
        }

        /// <summary>Bakes the root's own NavMesh (its children's colliders only) and saves it as an asset next to the map.</summary>
        static void BakeNavMesh(GameObject root, int agentTypeId) {
            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.agentTypeID = agentTypeId;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
                throw new System.InvalidOperationException("[MM] The hotel's NavMesh bake produced no data: is it built with colliders?");
            if (AssetDatabase.LoadAssetAtPath<Object>(NavMeshPath) != null)
                AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            EditorUtility.SetDirty(surface);
        }

        public static void EnsureFolder(string folder) {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
