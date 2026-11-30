using System.IO;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Editor {
    /// <summary>
    /// The rubble pile a fallen building leaves on its burn mark: the battlefield's own cobble rocks,
    /// charred, heaped into a one-metre pile that the client scales to the building's footprint.
    /// </summary>
    public static partial class WV_MapAuthoring {
        public const string RuinRubblePath = WV_Authoring.Root + "/Presentation/WV_RuinRubble.prefab";
        const string RuinRubbleMaterialPath = WreckMaterialFolder + "/WV_RuinRubble.mat";

        /// <summary>Charred brick and concrete: dark umber, never lighter than the hulks.</summary>
        static readonly Color RuinRubbleColor = new(0.23f, 0.18f, 0.15f, 1f);

        /// <summary>Where each chunk lies in the one-metre pile (x, z), its size and its tilt.</summary>
        static readonly (Vector2 spot, float size, float tilt)[] RubbleLayout = {
            (new Vector2(0f, 0f), 0.34f, 8f),
            (new Vector2(0.24f, 0.1f), 0.24f, 22f),
            (new Vector2(-0.2f, 0.18f), 0.22f, -18f),
            (new Vector2(-0.12f, -0.24f), 0.26f, 14f),
            (new Vector2(0.2f, -0.2f), 0.18f, -26f),
            (new Vector2(0.38f, -0.02f), 0.12f, 30f),
            (new Vector2(-0.36f, -0.04f), 0.14f, -32f),
            (new Vector2(0.02f, 0.36f), 0.13f, 20f)
        };

        [MenuItem("Ryan/War Valley/Rebuild Ruin Rubble")]
        public static GameObject RuinRubblePrefab() {
            Material material = RuinRubbleMaterial();
            var root = new GameObject("WV_RuinRubble");
            try {
                for (int i = 0; i < RubbleLayout.Length; i++) {
                    (Vector2 spot, float size, float tilt) = RubbleLayout[i];
                    var source = AssetDatabase.LoadAssetAtPath<GameObject>(Rubble.Prefabs[i % Rubble.Prefabs.Length]);
                    if (source == null)
                        continue;
                    var chunk = (GameObject)Object.Instantiate(source, root.transform);
                    chunk.name = $"Chunk {i + 1}";
                    StripToScenery(chunk, IgnoreRaycastLayer);
                    // Spawned at runtime, so the scenery's static flags would only mislead the inspector.
                    foreach (Transform part in chunk.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
                    foreach (MeshRenderer renderer in chunk.GetComponentsInChildren<MeshRenderer>(true)) {
                        Material[] materials = renderer.sharedMaterials;
                        for (int m = 0; m < materials.Length; m++)
                            materials[m] = material;
                        renderer.sharedMaterials = materials;
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    }
                    chunk.transform.localRotation = Quaternion.Euler(tilt, i * 47f, tilt * 0.5f);
                    // Normalise the chunk to its share of the pile, whatever the source rock's size.
                    chunk.transform.localScale = Vector3.one;
                    Bounds bounds = RendererBounds(chunk);
                    float largest = Mathf.Max(bounds.size.x, bounds.size.z, 0.001f);
                    chunk.transform.localScale = Vector3.one * (size / largest);
                    // The source rock's mesh need not sit on its pivot, so the chunk is placed by its
                    // drawn bounds: centred on its spot and sunk by a third of its height into the burn.
                    chunk.transform.localPosition = Vector3.zero;
                    bounds = RendererBounds(chunk);
                    Vector3 offset = bounds.center - chunk.transform.position;
                    float bottom = bounds.min.y - chunk.transform.position.y;
                    chunk.transform.localPosition = new Vector3(
                        spot.x - offset.x, -bottom - bounds.size.y * 0.35f, spot.y - offset.z);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, RuinRubblePath);
            } finally {
                Object.DestroyImmediate(root);
            }
        }

        static Material RuinRubbleMaterial() {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RuinRubbleMaterialPath);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Rubble.Prefabs[0]);
            Material cobble = source != null ? source.GetComponentInChildren<MeshRenderer>(true).sharedMaterial : null;
            if (material == null) {
                if (!AssetDatabase.IsValidFolder(WreckMaterialFolder)) {
                    Directory.CreateDirectory(WreckMaterialFolder);
                    AssetDatabase.Refresh();
                }
                // The cobble's own textures keep the chunks' grain; only the colour is burnt.
                material = cobble != null
                    ? new Material(cobble)
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.name = "WV_RuinRubble";
                AssetDatabase.CreateAsset(material, RuinRubbleMaterialPath);
            }
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", RuinRubbleColor);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", RuinRubbleColor);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.05f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
