using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Ryan > Murder Mystery > Wire Maps: gathers the mansion's pieces in murder_mystery_start (the map model,
    /// its lamps, backdrop and extra floor) under one root with an <see cref="MM_MapSite"/>, so the mansion can
    /// be switched off while another map is played. The moonlight moves out to the scene root, since every
    /// map shares it. Safe to run again: it only moves what is still loose.
    /// </summary>
    public static class MM_MapWiring {
        public const string MansionRootName = "Map Mansion";
        /// <summary>The scene roots that belong to the mansion: the model, the lamps and the backdrop the atmosphere pass adds, and a stray floor slab.</summary>
        static readonly string[] MansionParts = { "Map", "MM_Lamps", "MM_Backdrop", "Floor (1)" };
        /// <summary>Editor leftovers that were never part of a round (both are switched off): they go under the mansion too, out of the way.</summary>
        static readonly string[] MansionLeftovers = { "Capsule", "Camera" };

        const string NightSkyPath = MM_Authoring.Root + "/Materials/MM_NightSky.mat";
        // The night sky's look (Skybox/Procedural): a thin atmosphere with no sun, exposed enough to read as deep
        // blue over the roofs and garden walls rather than a black void.
        static readonly Color NightSkyTint = new(0.18f, 0.24f, 0.42f), NightGround = new(0.03f, 0.03f, 0.04f);
        // The atmosphere is thick enough that the zenith reads deep navy (about #0E1426) rather than black.
        const float NightAtmosphere = 0.8f, NightExposure = 0.5f;
        /// <summary>The mansion's vote picture is taken from here (world space; the mansion's root sits at the origin): the lamp-lit tiled hall by the distributor.</summary>
        static readonly Vector3 MansionViewFrom = new(990f, 28f, 1005f), MansionViewAt = new(1012f, 19f, 1050f);

        [MenuItem("Ryan/Murder Mystery/Wire Maps")]
        public static void Wire() {
            MM_Authoring.EditInStartScene(scene => {
                MansionRoot(scene);
                return true;
            });
        }

        /// <summary>The mansion's root, made and filled on first use (see the class summary).</summary>
        internal static Transform MansionRoot(Scene scene) {
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(o => o.name == MansionRootName);
            if (root == null) {
                root = new GameObject(MansionRootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                MM_MapSite site = root.AddComponent<MM_MapSite>();
                site.id = MM_MapId.Mansion;
                CopyNight(site, scene);
                Undo.RegisterCreatedObjectUndo(root, "Murder mystery mansion root");
            }
            MM_MapSite mansion = root.GetComponent<MM_MapSite>();
            if (mansion.sky == null)
                mansion.sky = NightSky();
            MM_MapPreviews.PlaceView(root.transform, root.transform.InverseTransformPoint(MansionViewFrom), root.transform.InverseTransformPoint(MansionViewAt));
            foreach (GameObject part in scene.GetRootGameObjects())
                if (MansionParts.Contains(part.name) || MansionLeftovers.Contains(part.name))
                    Undo.SetTransformParent(part.transform, root.transform, true, "Gather the mansion");
            // Every map is lit by the same moon: keep it out of the mansion's root, or the hotel would have none.
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional)
                    Undo.SetTransformParent(light.transform, null, true, "Moonlight to the scene root");
            return root.transform;
        }

        /// <summary>
        /// The night sky every map shares (made on first use): a procedural sky with no sun, dimmed to a deep
        /// blue at the horizon fading to black, so an open court or a window shows night instead of a day sky.
        /// </summary>
        public static Material NightSky() {
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(NightSkyPath);
            if (sky == null) {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, NightSkyPath);
            }
            sky.SetFloat("_SunDisk", 0f);
            sky.SetFloat("_SunSize", 0f);
            sky.SetFloat("_AtmosphereThickness", NightAtmosphere);
            sky.SetColor("_SkyTint", NightSkyTint);
            sky.SetColor("_GroundColor", NightGround);
            sky.SetFloat("_Exposure", NightExposure);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        /// <summary>Keeps the mansion's look as it is: its site takes the scene's fog, ambient light and moon.</summary>
        static void CopyNight(MM_MapSite site, Scene scene) {
            site.fogColor = RenderSettings.fogColor;
            site.fogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
            site.ambientSky = RenderSettings.ambientSkyColor;
            site.ambientEquator = RenderSettings.ambientEquatorColor;
            site.ambientGround = RenderSettings.ambientGroundColor;
            Light moon = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true))
                .FirstOrDefault(light => light.type == LightType.Directional);
            if (moon != null) {
                site.moonColor = moon.color;
                site.moonIntensity = moon.intensity;
            }
        }

        /// <summary>The mansion's MM_MapSite (made by <see cref="MansionRoot"/> when missing).</summary>
        internal static MM_MapSite MansionSite(Scene scene) => MansionRoot(scene).GetComponent<MM_MapSite>();

        /// <summary>The agent type the mansion's NavMesh is baked for: the NPC robot's. Another map must match it.</summary>
        public static int AgentTypeOfMansion(Scene scene) {
            NavMeshSurface surface = MansionRoot(scene).GetComponentInChildren<NavMeshSurface>(true)
                ?? throw new System.InvalidOperationException("[MM] The mansion has no NavMeshSurface to copy the agent type from.");
            return surface.agentTypeID;
        }
    }
}
