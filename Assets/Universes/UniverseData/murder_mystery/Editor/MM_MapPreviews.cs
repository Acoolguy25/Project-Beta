using System.IO;
using System.Linq;
using RyanAssets.GameFeel;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Ryan > Murder Mystery > Render Map Previews: renders each map from its "Preview View" child (a camera
    /// pose authored in the scene, or by the hotel's builder) into a sprite in Materials/MapPreviews and sets
    /// it as the map's <see cref="MM_MapSite.preview"/>, the picture on the map vote. The map is drawn as a player
    /// sees it: under its own night and sky, with the HUD's post-processing look (<see cref="MM_Authoring.HudMood"/>)
    /// and dithering. Run it from a client (non-server) Editor after moving a view or changing a map (Light Mansion
    /// renders the mansion's again itself).
    /// <para>
    /// The mansion's picture used to come out bright, with white walls, though the map plays dark: the start scene has
    /// no baked lighting, so outside Play mode Unity shades with its default ambient probe and reflection (a daytime
    /// sky), whatever the map's night says. The night's trilight ambient is now put into the ambient probe for the
    /// render (<see cref="TrilightProbe"/>), and the shared night (<see cref="MM_MapWiring.ApplySharedNight"/>) keeps the
    /// default reflection faint, so the picture is lit as the map is in play.
    /// </para>
    /// </summary>
    public static class MM_MapPreviews {
        public const string ViewName = "Preview View";
        const string Folder = MM_Authoring.Root + "/Materials/MapPreviews";
        /// <summary>The vote card shows the picture at about 216 x 122 above the map's name: twice that keeps it sharp on big screens.</summary>
        const int Width = 480, Height = 270;
        const float FieldOfView = 60f;
        const float FarClip = 3000f;
        /// <summary>The look's volume wins over any other global volume in the scene while a preview is drawn.</summary>
        const float MoodPriority = 100f;
        /// <summary>Where the ambient probe is matched to the trilight: straight up (sky), level (equator) and straight down (ground).</summary>
        static readonly Vector3[] TrilightDirections = { Vector3.up, Vector3.forward, Vector3.down };

        [MenuItem("Ryan/Murder Mystery/Render Map Previews")]
        public static void RenderAll() {
            MM_Authoring.EditInStartScene(scene => {
                foreach (MM_MapSite site in Sites(scene)) {
                    Render(scene, site);
                    // The hotel is a prefab instance: keep its picture in the prefab, not as a scene override.
                    if (PrefabUtility.IsPartOfPrefabInstance(site))
                        PrefabUtility.ApplyObjectOverride(site, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(site), InteractionMode.AutomatedAction);
                }
                return true;
            });
        }

        /// <summary>Places (or moves) a map's preview camera pose: <paramref name="from"/> and <paramref name="at"/> are in the map root's local space.</summary>
        public static Transform PlaceView(Transform mapRoot, Vector3 from, Vector3 at) {
            Transform view = mapRoot.Find(ViewName);
            if (view == null) {
                view = new GameObject(ViewName).transform;
                view.SetParent(mapRoot, false);
            }
            view.localPosition = from;
            view.localRotation = Quaternion.LookRotation(at - from, Vector3.up);
            return view;
        }

        /// <summary>Renders <paramref name="site"/> alone, under its own night, and sets the result as its preview.</summary>
        public static void Render(Scene scene, MM_MapSite site) {
            Transform view = site.transform.Find(ViewName);
            if (view == null) {
                Debug.LogWarning($"[MM] {site.name} has no '{ViewName}' child; its map vote card stays without a picture.", site);
                return;
            }
            MM_MapSite[] sites = Sites(scene);
            bool[] wasActive = sites.Select(s => s.gameObject.activeSelf).ToArray();
            GameObject cameraObject = new("MM Preview Camera") { hideFlags = HideFlags.HideAndDontSave };
            GameObject moodObject = new("MM Preview Mood") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture target = RenderTexture.GetTemporary(Width, Height, 24);
            SphericalHarmonicsL2 ambientBefore = RenderSettings.ambientProbe;
            try {
                foreach (MM_MapSite other in sites)
                    other.gameObject.SetActive(other == site);
                site.ApplyNight();
                MM_MapWiring.ApplySharedNight();
                RenderSettings.ambientProbe = TrilightProbe(site.ambientSky, site.ambientEquator, site.ambientGround);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.transform.SetPositionAndRotation(view.position, view.rotation);
                camera.fieldOfView = FieldOfView;
                camera.farClipPlane = FarClip;
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.allowHDR = true;
                camera.targetTexture = target;
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.dithering = true;
                VolumeProfile mood = GameFeelSettings.Active != null ? GameFeelSettings.Active.Mood(MM_Authoring.HudMood) : null;
                if (mood != null) {
                    Volume volume = moodObject.AddComponent<Volume>();
                    volume.isGlobal = true;
                    volume.priority = MoodPriority;
                    volume.sharedProfile = mood;
                } else {
                    Debug.LogWarning($"[MM] No {MM_Authoring.HudMood} mood profile (Ryan > Game Feel > Rebuild): {site.name}'s preview is drawn without the game's look.", site);
                }
                camera.Render();
                site.preview = SaveSprite(target, $"{Folder}/{site.id}.png");
                EditorUtility.SetDirty(site);
            } finally {
                RenderSettings.ambientProbe = ambientBefore;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(moodObject);
                for (int i = 0; i < sites.Length; i++)
                    sites[i].gameObject.SetActive(wasActive[i]);
                MM_MapSite shown = sites.FirstOrDefault(s => s.gameObject.activeSelf);
                if (shown != null)
                    shown.ApplyNight();
            }
        }

        /// <summary>
        /// The ambient probe of a trilight night (sRGB colours, as <see cref="MM_MapSite"/> keeps them): a flat ambient and
        /// a light from straight above and one from straight below, mixed so the probe gives exactly
        /// <paramref name="sky"/> facing up, <paramref name="equator"/> facing level and <paramref name="ground"/> facing
        /// down. The mix is solved from Unity's own evaluation of each part, so it holds whatever scale and direction
        /// convention <see cref="SphericalHarmonicsL2"/> uses.
        /// </summary>
        static SphericalHarmonicsL2 TrilightProbe(Color sky, Color equator, Color ground) {
            var parts = new SphericalHarmonicsL2[3];
            parts[0].AddAmbientLight(Color.white);
            parts[1].AddDirectionalLight(Vector3.up, Color.white, 1f);
            parts[2].AddDirectionalLight(Vector3.down, Color.white, 1f);
            // m[d, p]: what part p gives facing direction d.
            var m = new float[TrilightDirections.Length, parts.Length];
            var results = new Color[TrilightDirections.Length];
            for (int p = 0; p < parts.Length; p++) {
                parts[p].Evaluate(TrilightDirections, results);
                for (int d = 0; d < results.Length; d++)
                    m[d, p] = results[d].r;
            }
            Color[] wanted = { sky.linear, equator.linear, ground.linear };
            var probe = new SphericalHarmonicsL2();
            for (int channel = 0; channel < 3; channel++) {
                Vector3 weights = Solve(m, new Vector3(wanted[0][channel], wanted[1][channel], wanted[2][channel]));
                for (int coefficient = 0; coefficient < 9; coefficient++)
                    probe[channel, coefficient] = weights.x * parts[0][channel, coefficient] + weights.y * parts[1][channel, coefficient]
                        + weights.z * parts[2][channel, coefficient];
            }
            return probe;
        }

        /// <summary>The x solving m x = b for a 3 x 3 <paramref name="m"/> (Cramer's rule).</summary>
        static Vector3 Solve(float[,] m, Vector3 b) {
            float Det(float a, float bb, float c, float d, float e, float f, float g, float h, float i) =>
                a * (e * i - f * h) - bb * (d * i - f * g) + c * (d * h - e * g);
            float det = Det(m[0, 0], m[0, 1], m[0, 2], m[1, 0], m[1, 1], m[1, 2], m[2, 0], m[2, 1], m[2, 2]);
            return new Vector3(
                Det(b.x, m[0, 1], m[0, 2], b.y, m[1, 1], m[1, 2], b.z, m[2, 1], m[2, 2]) / det,
                Det(m[0, 0], b.x, m[0, 2], m[1, 0], b.y, m[1, 2], m[2, 0], b.z, m[2, 2]) / det,
                Det(m[0, 0], m[0, 1], b.x, m[1, 0], m[1, 1], b.y, m[2, 0], m[2, 1], b.z) / det);
        }

        static MM_MapSite[] Sites(Scene scene) =>
            scene.GetRootGameObjects().Select(root => root.GetComponent<MM_MapSite>()).Where(site => site != null).ToArray();

        static Sprite SaveSprite(RenderTexture source, string path) {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            Texture2D pixels = new(source.width, source.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
