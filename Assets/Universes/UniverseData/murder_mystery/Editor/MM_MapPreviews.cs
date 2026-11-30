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
            try {
                foreach (MM_MapSite other in sites)
                    other.gameObject.SetActive(other == site);
                site.ApplyNight();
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
