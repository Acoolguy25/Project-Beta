using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Editor {
    /// <summary>
    /// Dresses the War Valley flag so it reads from the top-down commander camera: a waving gold
    /// cloth (a grid mesh moved by <see cref="WV_FlagCloth"/>) tilted toward the sky, printed with a
    /// dark hoist, hem and star, a sturdier pole and a gold finial on a stone plinth. The flag is every defender's objective, so it wears the HUD's flag gold rather than a
    /// commander's colour (and never the waves' red). Idempotent: rerun it after tuning a value.
    /// </summary>
    static class WV_FlagAuthoring {
        const string FlagPrefabPath = "Assets/Universes/UniverseData/war_valley/war_valley_start/WarValleyFlag.prefab";
        const string MaterialFolder = "Assets/Universes/UniverseData/war_valley/start_map";
        const string ClothMaterialPath = MaterialFolder + "/CenterFlag.mat";
        const string FinialMaterialPath = MaterialFolder + "/FlagFinial.mat";
        const string ClothMeshPath = MaterialFolder + "/FlagCloth.asset";
        const string ClothTexturePath = MaterialFolder + "/Textures/FlagCloth.png";
        /// <summary>Old cube bands laid over the cube cloth; the printed texture replaces them.</summary>
        static readonly string[] RetiredBands = { "Hoist", "Hem", "Emblem" };

        /// <summary>The HUD's flag gold (WV_HealthBarLayer.flagColor), a touch deeper so it holds up in sunlight.</summary>
        static readonly Color ClothColor = new(0.96f, 0.68f, 0.14f, 1f);
        static readonly Color TrimColor = new(0.12f, 0.14f, 0.2f, 1f);
        static readonly Color FinialColor = new(1f, 0.82f, 0.3f, 1f);

        /// <summary>Degrees the cloth leans back from upright, so its face is seen from above.</summary>
        const float ClothTilt = 70f;
        /// <summary>Where the cloth's hoist edge meets the pole, local to the flag.</summary>
        static readonly Vector3 ClothPosition = new(0.1f, 8.6f, 0f);
        /// <summary>Cloth size in metres (fly length, drop).</summary>
        static readonly Vector2 ClothSize = new(5.8f, 3.4f);
        const int ClothColumns = 18;
        const int ClothRows = 8;
        const int TextureWidth = 256;
        const int TextureHeight = 150;
        const float PoleThickness = 0.34f;
        const float FinialSize = 0.9f;

        [MenuItem("Ryan/War Valley/Dress Flag")]
        public static void DressFlag() {
            Material cloth = AssetDatabase.LoadAssetAtPath<Material>(ClothMaterialPath);
            if (cloth == null) {
                Debug.LogError($"WV_FlagAuthoring: no cloth material at {ClothMaterialPath}.");
                return;
            }
            // The colours are printed into the texture, so the material itself stays white.
            SetColor(cloth, Color.white);
            cloth.SetTexture("_BaseMap", EnsureClothTexture());
            if (cloth.HasProperty("_Cull"))
                cloth.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            cloth.doubleSidedGI = true;
            Material finialMaterial = EnsureMaterial(FinialMaterialPath, cloth, FinialColor);
            finialMaterial.SetTexture("_BaseMap", null);
            finialMaterial.SetFloat("_Metallic", 0.6f);
            finialMaterial.SetFloat("_Smoothness", 0.7f);
            Mesh clothMesh = EnsureClothMesh();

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

                foreach (string band in RetiredBands) {
                    Transform old = clothPart.Find(band);
                    if (old != null)
                        Object.DestroyImmediate(old.gameObject);
                }
                clothPart.localPosition = ClothPosition;
                clothPart.localRotation = Quaternion.Euler(-ClothTilt, 0f, 0f);
                clothPart.localScale = Vector3.one;
                clothPart.GetComponent<MeshFilter>().sharedMesh = clothMesh;
                clothPart.GetComponent<Renderer>().sharedMaterial = cloth;
                if (clothPart.TryGetComponent(out BoxCollider box)) {
                    box.center = clothMesh.bounds.center;
                    box.size = clothMesh.bounds.size + new Vector3(0f, 0f, 0.6f);
                }
                if (!clothPart.TryGetComponent(out Shared.WV_FlagCloth _))
                    clothPart.gameObject.AddComponent<Shared.WV_FlagCloth>();

                PrefabUtility.SaveAsPrefabAsset(root, FlagPrefabPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// A flat grid in the cloth's plane, hoist edge at x = 0 so it hangs from the pole, centred
        /// vertically. Enough columns for the ripple to read as a curve, not a fold.
        /// </summary>
        static Mesh EnsureClothMesh() {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ClothMeshPath);
            if (mesh == null) {
                mesh = new Mesh { name = "FlagCloth" };
                AssetDatabase.CreateAsset(mesh, ClothMeshPath);
            }
            mesh.Clear();
            var vertices = new Vector3[(ClothColumns + 1) * (ClothRows + 1)];
            var uvs = new Vector2[vertices.Length];
            for (int row = 0; row <= ClothRows; row++)
            for (int column = 0; column <= ClothColumns; column++) {
                int i = row * (ClothColumns + 1) + column;
                var uv = new Vector2(column / (float)ClothColumns, row / (float)ClothRows);
                uvs[i] = uv;
                vertices[i] = new Vector3(uv.x * ClothSize.x, (uv.y - 0.5f) * ClothSize.y, 0f);
            }
            var triangles = new int[ClothColumns * ClothRows * 6];
            int t = 0;
            for (int row = 0; row < ClothRows; row++)
            for (int column = 0; column < ClothColumns; column++) {
                int a = row * (ClothColumns + 1) + column;
                int b = a + ClothColumns + 1;
                // Wound so the face (and its normal) points along +z, which the tilt turns to the sky.
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                triangles[t++] = a + 1; triangles[t++] = b + 1; triangles[t++] = b;
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// The printed cloth: gold field, a dark band at the hoist and along the hem, and a dark
        /// five-point star, so the flag reads as a flag (and not a slab) from the commander camera.
        /// </summary>
        static Texture2D EnsureClothTexture() {
            var texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false);
            var star = new Vector2(TextureWidth * 0.55f, TextureHeight * 0.56f);
            float starRadius = TextureHeight * 0.26f;
            for (int y = 0; y < TextureHeight; y++)
            for (int x = 0; x < TextureWidth; x++) {
                float u = x / (float)TextureWidth, v = y / (float)TextureHeight;
                bool dark = u < 0.1f || v < 0.12f || InStar(new Vector2(x, y) - star, starRadius);
                // A thin gold seam between the hoist band and the field reads as stitching.
                bool seam = !dark && u < 0.12f;
                Color colour = dark ? TrimColor : seam ? FinialColor : ClothColor;
                // A soft vertical shade so the field is not one flat swatch.
                colour *= Mathf.Lerp(0.9f, 1.05f, v);
                colour.a = 1f;
                texture.SetPixel(x, y, colour);
            }
            texture.Apply();
            System.IO.File.WriteAllBytes(ClothTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(ClothTexturePath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ClothTexturePath);
        }

        /// <summary>Whether <paramref name="p"/>, relative to the star's centre, lies inside a five-point star.</summary>
        static bool InStar(Vector2 p, float radius) {
            float angle = Mathf.Atan2(p.x, p.y);
            float sector = Mathf.Repeat(angle, 2f * Mathf.PI / 5f) - Mathf.PI / 5f;
            // Linear blend between the inner and outer radius across each point's sector.
            float edge = Mathf.Lerp(radius, radius * 0.42f, Mathf.Abs(sector) / (Mathf.PI / 5f));
            return p.magnitude < edge;
        }

        static Transform Require(GameObject root, string name) {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) {
                if (child.name == name)
                    return child;
            }
            Debug.LogError($"WV_FlagAuthoring: the flag has no '{name}' part.");
            return null;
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
