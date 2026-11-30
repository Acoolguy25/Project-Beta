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
        /// <summary>The night sky's gradient, a half-float texture (so its dark blues have no 8-bit steps) the sky material maps round the world.</summary>
        const string NightSkyGradientPath = MM_Authoring.Root + "/Materials/MM_NightSkyGradient.asset";

        // ---- the night sky (sRGB colours): deep navy overhead, a lighter blue haze along the horizon, dark ground under it
        /// <summary>Straight up: deep navy, about #0B1226, not black.</summary>
        static readonly Color NightZenith = new(0.043f, 0.071f, 0.15f);
        /// <summary>At the horizon, over the roofs and garden walls: a hazy mid blue.</summary>
        static readonly Color NightHorizon = new(0.16f, 0.22f, 0.35f);
        /// <summary>Below the horizon (seen only past the edge of the ground).</summary>
        static readonly Color NightGround = new(0.03f, 0.03f, 0.04f);
        /// <summary>
        /// How the sky darkens with height: the blend from horizon to zenith follows the sine of the elevation to
        /// this power, so below 1 the haze stays low and most of the sky is the zenith's navy.
        /// </summary>
        const float NightSkyFalloff = 0.55f;
        /// <summary>The horizon fades into the ground over this many degrees below it, so there is no hard line.</summary>
        const float NightHorizonBlur = 4f;
        /// <summary>
        /// Rows from straight down to straight up (a fifth of a degree each), and columns round (the gradient is the
        /// same all round, so a few columns are enough to filter between).
        /// </summary>
        const int NightSkyRows = 1024, NightSkyColumns = 4;
        /// <summary>The panoramic sky shader doubles its tint (unity_ColorSpaceDouble): mid grey leaves the gradient's colours as drawn.</summary>
        static readonly Color PanoramicNeutralTint = new(0.5f, 0.5f, 0.5f, 0.5f);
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
        /// The night sky every map shares (made on first use, updated on every call): a smooth gradient from a hazy
        /// blue horizon to deep navy overhead, so an open court or a window shows night instead of a day sky or a void.
        /// <para>
        /// It used to be Unity's procedural sky, which works its colour out per vertex of a coarse sphere and draws it
        /// in 8 bits: across such dark blues that showed as about six hard, wavy steps (they read as posterised
        /// clouds). Now the gradient is worked out per row of a half-float lat-long texture, and the panoramic sky
        /// shader samples it per pixel, so it is smooth (the camera's dithering hides the last 8-bit step).
        /// </para>
        /// </summary>
        public static Material NightSky() {
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(NightSkyPath);
            Shader panoramic = Shader.Find("Skybox/Panoramic");
            if (sky == null) {
                sky = new Material(panoramic);
                AssetDatabase.CreateAsset(sky, NightSkyPath);
            }
            // The same asset (every map's site refers to it) changes shader in place.
            sky.shader = panoramic;
            sky.SetTexture("_MainTex", NightSkyGradient());
            // Latitude-longitude mapping over the whole sphere, as drawn.
            sky.SetFloat("_Mapping", 1f);
            sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            sky.SetFloat("_ImageType", 0f);
            sky.SetFloat("_MirrorOnBack", 0f);
            sky.SetFloat("_Layout", 0f);
            sky.SetFloat("_Rotation", 0f);
            sky.SetFloat("_Exposure", 1f);
            sky.SetColor("_Tint", PanoramicNeutralTint);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        /// <summary>The night sky's gradient texture (see <see cref="NightSky"/>), drawn again on every call; v 0 is straight down, 1 straight up.</summary>
        static Texture2D NightSkyGradient() {
            Texture2D gradient = AssetDatabase.LoadAssetAtPath<Texture2D>(NightSkyGradientPath);
            bool created = gradient == null;
            if (created)
                gradient = new Texture2D(NightSkyColumns, NightSkyRows, TextureFormat.RGBAHalf, false, true);
            else
                gradient.Reinitialize(NightSkyColumns, NightSkyRows, TextureFormat.RGBAHalf, false);
            gradient.name = "MM_NightSkyGradient";
            gradient.wrapModeU = TextureWrapMode.Repeat;
            gradient.wrapModeV = TextureWrapMode.Clamp;
            gradient.filterMode = FilterMode.Bilinear;
            var pixels = new Color[NightSkyColumns * NightSkyRows];
            for (int row = 0; row < NightSkyRows; row++) {
                float elevation = ((row + 0.5f) / NightSkyRows - 0.5f) * 180f;
                Color c;
                if (elevation >= 0f) {
                    float up = Mathf.Pow(Mathf.Sin(elevation * Mathf.Deg2Rad), NightSkyFalloff);
                    c = Color.Lerp(NightHorizon.linear, NightZenith.linear, up);
                } else {
                    c = Color.Lerp(NightHorizon.linear, NightGround.linear, Mathf.SmoothStep(0f, 1f, -elevation / NightHorizonBlur));
                }
                c.a = 1f;
                for (int column = 0; column < NightSkyColumns; column++)
                    pixels[row * NightSkyColumns + column] = c;
            }
            gradient.SetPixels(pixels);
            gradient.Apply(false);
            if (created)
                AssetDatabase.CreateAsset(gradient, NightSkyGradientPath);
            else
                EditorUtility.SetDirty(gradient);
            return gradient;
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
