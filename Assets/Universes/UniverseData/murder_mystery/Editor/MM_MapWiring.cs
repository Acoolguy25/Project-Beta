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
            foreach (GameObject part in scene.GetRootGameObjects())
                if (MansionParts.Contains(part.name) || MansionLeftovers.Contains(part.name))
                    Undo.SetTransformParent(part.transform, root.transform, true, "Gather the mansion");
            // Every map is lit by the same moon: keep it out of the mansion's root, or the hotel would have none.
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional)
                    Undo.SetTransformParent(light.transform, null, true, "Moonlight to the scene root");
            return root.transform;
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
