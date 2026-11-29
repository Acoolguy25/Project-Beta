using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Editor {
    /// <summary>
    /// Dresses the War Valley flag so it reads from the top-down commander camera: a gold cloth
    /// tilted toward the sky with a dark hoist and hem, a sturdier pole and a gold finial on a stone
    /// plinth. The flag is every defender's objective, so it wears the HUD's flag gold rather than a
    /// commander's colour (and never the waves' red). Idempotent: rerun it after tuning a value.
    /// </summary>
    static class WV_FlagAuthoring {
        const string FlagPrefabPath = "Assets/Universes/UniverseData/war_valley/war_valley_start/WarValleyFlag.prefab";
        const string MaterialFolder = "Assets/Universes/UniverseData/war_valley/start_map";
        const string ClothMaterialPath = MaterialFolder + "/CenterFlag.mat";
        const string TrimMaterialPath = MaterialFolder + "/FlagTrim.mat";
        const string FinialMaterialPath = MaterialFolder + "/FlagFinial.mat";

        /// <summary>The HUD's flag gold (WV_HealthBarLayer.flagColor), a touch deeper so it holds up in sunlight.</summary>
        static readonly Color ClothColor = new(0.96f, 0.68f, 0.14f, 1f);
        static readonly Color TrimColor = new(0.12f, 0.14f, 0.2f, 1f);
        static readonly Color FinialColor = new(1f, 0.82f, 0.3f, 1f);

        /// <summary>Degrees the cloth leans back from upright, so its face is seen from above.</summary>
        const float ClothTilt = 70f;
        static readonly Vector3 ClothPosition = new(2.9f, 8.6f, 0f);
        static readonly Vector3 ClothScale = new(5.8f, 3.4f, 0.16f);
        const float PoleThickness = 0.34f;
        const float FinialSize = 0.9f;

        [MenuItem("Ryan/War Valley/Dress Flag")]
        public static void DressFlag() {
            Material cloth = AssetDatabase.LoadAssetAtPath<Material>(ClothMaterialPath);
            if (cloth == null) {
                Debug.LogError($"WV_FlagAuthoring: no cloth material at {ClothMaterialPath}.");
                return;
            }
            SetColor(cloth, ClothColor);
            Material trim = EnsureMaterial(TrimMaterialPath, cloth, TrimColor);
            Material finialMaterial = EnsureMaterial(FinialMaterialPath, cloth, FinialColor);
            finialMaterial.SetFloat("_Metallic", 0.6f);
            finialMaterial.SetFloat("_Smoothness", 0.7f);

            GameObject root = PrefabUtility.LoadPrefabContents(FlagPrefabPath);
            try {
                Transform pole = Require(root, "Flag Pole");
                Transform finial = Require(root, "Pole Finial");
                Transform clothPart = Require(root, "Flag");
                if (pole == null || finial == null || clothPart == null)
                    return;

                Vector3 poleScale = pole.localScale;
                pole.localScale = new Vector3(PoleThickness, poleScale.y, PoleThickness);
                finial.localScale = Vector3.one * FinialSize;
                finial.GetComponent<Renderer>().sharedMaterial = finialMaterial;

                clothPart.localPosition = ClothPosition;
                clothPart.localRotation = Quaternion.Euler(-ClothTilt, 0f, 0f);
                clothPart.localScale = ClothScale;
                clothPart.GetComponent<Renderer>().sharedMaterial = cloth;

                // Bands are children of the cloth, so they follow its tilt; their thickness is a little
                // over the cloth's so they show on both faces. Positions are in the cloth's unit cube.
                Band(clothPart, "Hoist", trim, new Vector3(-0.44f, 0f, 0f), new Vector3(0.12f, 1.02f, 1.4f));
                Band(clothPart, "Hem", trim, new Vector3(0.05f, -0.42f, 0f), new Vector3(0.9f, 0.14f, 1.4f));
                Band(clothPart, "Emblem", trim, new Vector3(0.08f, 0.08f, 0f), new Vector3(0.22f, 0.36f, 1.4f));

                PrefabUtility.SaveAsPrefabAsset(root, FlagPrefabPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
        }

        static Transform Require(GameObject root, string name) {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) {
                if (child.name == name)
                    return child;
            }
            Debug.LogError($"WV_FlagAuthoring: the flag has no '{name}' part.");
            return null;
        }

        /// <summary>A flat cube child of <paramref name="parent"/>, created once and updated after.</summary>
        static void Band(Transform parent, string name, Material material, Vector3 position, Vector3 scale) {
            Transform band = parent.Find(name);
            if (band == null) {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                // Decoration only: the flag's own collider takes the hits.
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.name = name;
                band = cube.transform;
                band.SetParent(parent, false);
            }
            band.localPosition = position;
            band.localRotation = Quaternion.identity;
            band.localScale = scale;
            var renderer = band.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material EnsureMaterial(string path, Material template, Color color) {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(template);
                AssetDatabase.CreateAsset(material, path);
            }
            SetColor(material, color);
            return material;
        }

        static void SetColor(Material material, Color color) {
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
        }
    }
}
