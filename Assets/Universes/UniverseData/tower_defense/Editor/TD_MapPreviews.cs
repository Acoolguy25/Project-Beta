using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Universes.UniverseData.tower_defense.Editor {
    /// <summary>
    /// Ryan > Tower Defense > Render Map Previews: renders each battlefield of the start scene from above into
    /// UI/MapPreviews and sets them as <see cref="TD_Map.mapPreviews"/>, the pictures on the map vote's cards
    /// (TD_MapVote, on the HUD's vote panel).
    /// Needs a GPU (a graphical Editor); <see cref="TD_Authoring.BuildClientAssets"/> reuses the saved pictures.
    /// </summary>
    public static class TD_MapPreviews {
        const string Folder = TD_Authoring.Root + "/UI/MapPreviews";
        /// <summary>The vote card shows the picture at 224 x 126 (16:9): twice that keeps it sharp on big screens.</summary>
        const int Width = 448, Height = 252;
        const float FieldOfView = 34f, Pitch = 60f;
        /// <summary>Room left around the road, as a share of its size.</summary>
        const float Margin = 1.06f;
        /// <summary>Footprint kept in the picture around the base (metres).</summary>
        const float BaseSize = 30f;

        static string PathOf(TD_MapId id) => $"{Folder}/map_{id.ToString().ToLowerInvariant()}.png";

        /// <summary>The saved pictures, index-aligned with <see cref="TD_MapId"/> (null where none was rendered yet).</summary>
        public static Sprite[] Load() {
            var sprites = new Sprite[TD_Rules.MapCount];
            for (int i = 0; i < sprites.Length; i++) sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(PathOf((TD_MapId)i));
            return sprites;
        }

        [MenuItem("Ryan/Tower Defense/Render Map Previews")]
        public static void RenderAll() {
            var map = Object.FindAnyObjectByType<TD_Map>();
            if (map == null) {
                Debug.LogWarning("[TowerDefense] Open tower_defense_start (or build the client assets) before rendering map previews.");
                return;
            }
            TD_MapId shown = TD_Rules.Map;
            // The clouds drift between the camera and the field (forceRenderingOff is not saved with the scene).
            var clouds = System.Array.FindAll(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude),
                r => HasCloudAncestor(r.transform));
            foreach (var cloud in clouds) cloud.forceRenderingOff = true;
            var camera = new GameObject("TD Preview Camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(Width, Height, 24);
            try {
                camera.fieldOfView = FieldOfView;
                camera.farClipPlane = 2000f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = RenderSettings.fogColor;
                camera.targetTexture = target;
                for (int i = 0; i < TD_Rules.MapCount; i++) {
                    var id = (TD_MapId)i;
                    map.ShowMap(id);
                    Frame(camera);
                    camera.Render();
                    Save(target, PathOf(id));
                }
            } finally {
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(camera.gameObject);
                foreach (var cloud in clouds) cloud.forceRenderingOff = false;
                map.ShowMap(shown);
            }
            map.mapPreviews = Load();
            EditorUtility.SetDirty(map);
            EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            EditorSceneManager.SaveScene(map.gameObject.scene);
        }

        static bool HasCloudAncestor(Transform t) {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith("cloud_", System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Looks down at the current map's road from the south, far enough back for all of it to fit.</summary>
        static void Frame(Camera camera) {
            var lane = TD_Rules.Lane;
            var bounds = new Bounds(lane[1], Vector3.zero); // lane[0] is deep in the tunnel, off the field
            for (int i = 2; i < lane.Length; i++) bounds.Encapsulate(lane[i]);
            bounds.Encapsulate(new Bounds(lane[^1], Vector3.one * BaseSize)); // the base at the road's end, whole
            var rotation = Quaternion.Euler(Pitch, 0f, 0f);
            float halfV = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfH = halfV * Width / Height;
            // The ground's depth shrinks by sin(pitch) on screen; its width does not.
            float distance = Mathf.Max(bounds.extents.x / halfH, bounds.extents.z * Mathf.Sin(Pitch * Mathf.Deg2Rad) / halfV) * Margin;
            camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * distance, rotation);
        }

        static void Save(RenderTexture source, string path) {
            var previous = RenderTexture.active;
            RenderTexture.active = source;
            var pixels = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = previous;
            pixels.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
