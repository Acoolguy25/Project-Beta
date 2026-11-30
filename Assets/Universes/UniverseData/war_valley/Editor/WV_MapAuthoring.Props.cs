using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Universes.UniverseData.war_valley.Editor {
    /// <summary>
    /// Battlefield dressing: rock outcrops, copses and the burnt-out hulks of an earlier fight, set on
    /// the open ground round the base so the commander camera looks down on a place, not a bare
    /// texture. The pieces are pure scenery: no colliders, nothing on the navmesh, nothing a click can
    /// hit, so they never block a road, a build or a troop.
    /// </summary>
    public static partial class WV_MapAuthoring {
        const string PropsName = "Battlefield Props";
        const string WreckMaterialFolder = WV_Authoring.Root + "/Presentation/Materials/Wrecks";
        const string MilitaryPrefabs = "Assets/CartoonMilitaryModelPack/Prefebs";

        /// <summary>A burnt hulk's colour: soot over the pack's grey shading, with a little rust in it.</summary>
        static readonly Color WreckColor = new(0.46f, 0.4f, 0.35f, 1f);

        /// <summary>One kind of cluster: what it is made of and how big its pieces are.</summary>
        sealed class PropKind {
            public string Name;
            public string[] Prefabs;
            public Vector2 PieceCount;
            public Vector2 Scale;
            /// <summary>How far the extra pieces scatter round the cluster's centre (m).</summary>
            public float Scatter;
            /// <summary>How far the pieces sink, as a share of their height, so none floats on a slope.</summary>
            public float Sink;
            public bool Wreck;
        }

        static readonly PropKind Outcrop = new() {
            Name = "Outcrop",
            Prefabs = new[] { NaturePrefabs + "/Rocks/Rock_A.prefab", NaturePrefabs + "/Rocks/Rock_B.prefab" },
            PieceCount = new Vector2(2, 3), Scale = new Vector2(0.9f, 1.5f), Scatter = 5f, Sink = 0.3f
        };

        static readonly PropKind Rubble = new() {
            Name = "Rubble",
            Prefabs = new[] {
                NaturePrefabs + "/Rocks/CobbleRock_A.prefab", NaturePrefabs + "/Rocks/CobbleRock_B.prefab",
                NaturePrefabs + "/Rocks/CobbleRock_C.prefab", NaturePrefabs + "/Rocks/CobbleRock_D.prefab",
                NaturePrefabs + "/Rocks/CobbleRock_E.prefab", NaturePrefabs + "/Rocks/CobbleRock_F.prefab"
            },
            PieceCount = new Vector2(4, 7), Scale = new Vector2(2.2f, 3.4f), Scatter = 6f, Sink = 0.2f
        };

        static readonly PropKind Copse = new() {
            Name = "Copse",
            Prefabs = new[] {
                NaturePrefabs + "/Trees/TreeCreator_Small_A.prefab", NaturePrefabs + "/Trees/TreeCreator_Small_B.prefab",
                NaturePrefabs + "/Trees/TreeCreator_Bush_A.prefab"
            },
            PieceCount = new Vector2(2, 4), Scale = new Vector2(1.2f, 1.7f), Scatter = 6f, Sink = 0.02f
        };

        static readonly PropKind Hulk = new() {
            Name = "Hulk",
            Prefabs = new[] {
                MilitaryPrefabs + "/Tank_Prefebs/Tank_02_Prefeb.prefab",
                MilitaryPrefabs + "/APC_Prefebs/APC_01_Prefeb.prefab",
                MilitaryPrefabs + "/Tank_Prefebs/Tank_04_Prefeb.prefab"
            },
            PieceCount = new Vector2(1, 1), Scale = new Vector2(1f, 1f), Scatter = 0f, Sink = 0.15f, Wreck = true
        };

        /// <summary>Where on a map dressing goes, and how much.</summary>
        sealed class PropPlan {
            /// <summary>Nearest a cluster stands to the flag (m): the yard round it is the player's to build on.</summary>
            public float InnerRadius = 52f;
            /// <summary>Furthest a cluster stands from the flag (m): past this the camera rarely looks.</summary>
            public float OuterRadius = 140f;
            /// <summary>Clear ground kept either side of a road's centre (m).</summary>
            public float RoadClearance = 9f;
            /// <summary>Clusters keep at least this far apart (m), so they read as landmarks, not noise.</summary>
            public float ClusterSpacing = 17f;
            public (PropKind kind, int count)[] Clusters = {
                (Outcrop, 10), (Rubble, 10), (Copse, 12), (Hulk, 4)
            };
        }

        [MenuItem("Ryan/War Valley/Dress Battlefields")]
        public static void DressBattlefields() {
            Scene scene = OpenStartScene();
            foreach (WV_MapSite site in WV_MapSite.All()) {
                GameObject map = FindRootOrNull(scene, site.RootName);
                if (map == null) {
                    Debug.LogWarning($"War Valley: {site.RootName} is not in the scene yet; run its Rebuild menu.");
                    continue;
                }
                Terrain terrain = map.GetComponentInChildren<Terrain>(true);
                int placed = Dress(map, terrain, site, new PropPlan());
                Debug.Log($"War Valley: dressed {site.DisplayName} with {placed} props.");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        static int Dress(GameObject map, Terrain terrain, WV_MapSite site, PropPlan plan) {
            Transform old = map.transform.Find(PropsName);
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(PropsName).transform;
            root.SetParent(map.transform, false);

            TerrainData data = terrain.terrainData;
            var shape = new MapShape(site, data.size);
            var random = new System.Random(site.Recipe.Seed * 17 + 3);
            var taken = new List<Vector2>();
            int placed = 0;
            int ignoreRaycast = IgnoreRaycastLayer;

            foreach ((PropKind kind, int count) in plan.Clusters) {
                for (int n = 0, attempts = 0; n < count && attempts < count * 60; attempts++) {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float radius = Mathf.Lerp(plan.InnerRadius, plan.OuterRadius, Mathf.Sqrt((float)random.NextDouble()));
                    var spot = new Vector2(Centre.x + Mathf.Cos(angle) * radius, Centre.y + Mathf.Sin(angle) * radius);
                    // A hulk sits beside a road, where the last fight stalled; everything else keeps off them.
                    float road = shape.RoadDistance(spot.x, spot.y);
                    bool besideRoad = road > plan.RoadClearance + 2f && road < plan.RoadClearance + 9f;
                    if (kind.Wreck ? !besideRoad : road < plan.RoadClearance + kind.Scatter)
                        continue;
                    if (shape.Floor(spot.x, spot.y, out _, out _) < 0.85f)
                        continue;
                    if (taken.Exists(other => (other - spot).sqrMagnitude < plan.ClusterSpacing * plan.ClusterSpacing))
                        continue;
                    taken.Add(spot);
                    var cluster = new GameObject($"{kind.Name} {n + 1}").transform;
                    cluster.SetParent(root, false);
                    cluster.localPosition = new Vector3(spot.x, 0f, spot.y);
                    placed += PlaceCluster(cluster, kind, terrain, random, ignoreRaycast);
                    n++;
                }
            }
            return placed;
        }

        static int PlaceCluster(Transform cluster, PropKind kind, Terrain terrain, System.Random random, int layer) {
            int pieces = Mathf.RoundToInt(Mathf.Lerp(kind.PieceCount.x, kind.PieceCount.y, (float)random.NextDouble()));
            int placed = 0;
            for (int i = 0; i < pieces; i++) {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(kind.Prefabs[random.Next(kind.Prefabs.Length)]);
                if (prefab == null)
                    continue;
                // The first piece is the cluster's anchor; the rest gather round it, smaller.
                Vector2 offset = i == 0 ? Vector2.zero : RandomInCircle(random) * kind.Scatter;
                float scale = Mathf.Lerp(kind.Scale.x, kind.Scale.y, (float)random.NextDouble()) * (i == 0 ? 1f : 0.7f);

                var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cluster);
                PrefabUtility.UnpackPrefabInstance(piece, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                StripToScenery(piece, layer);
                if (kind.Wreck)
                    Burn(piece);
                piece.transform.localScale = prefab.transform.localScale * scale;
                piece.transform.localRotation = Quaternion.Euler(
                    kind.Wreck ? (float)random.NextDouble() * 6f - 3f : 0f,
                    (float)random.NextDouble() * 360f,
                    kind.Wreck ? (float)random.NextDouble() * 8f - 4f : 0f);

                Vector3 world = cluster.TransformPoint(new Vector3(offset.x, 0f, offset.y));
                world.y = terrain.SampleHeight(world) + terrain.transform.position.y;
                piece.transform.position = world;
                Bounds bounds = RendererBounds(piece);
                piece.transform.position += Vector3.down * (bounds.min.y - world.y + bounds.size.y * kind.Sink);
                if (kind.Wreck)
                    AddScorch(cluster, world, Mathf.Max(bounds.size.x, bounds.size.z) * ScorchScale, random, terrain);
                placed++;
            }
            return placed;
        }

        const string ScorchTexturePath = WV_Authoring.Root + "/Presentation/Textures/WV_Scorch.png";
        const string ScorchMaterialPath = WreckMaterialFolder + "/WV_Scorch.mat";
        /// <summary>A scorch mark's width as a multiple of its hulk's length.</summary>
        const float ScorchScale = 1.4f;

        /// <summary>
        /// A soft, ragged black burn on the ground round a hulk, so it reads as burnt out where it stopped
        /// rather than parked. A flat quad just above the terrain, tilted to its slope.
        /// </summary>
        static void AddScorch(Transform cluster, Vector3 centre, float width, System.Random random, Terrain terrain) {
            var scorch = new GameObject("Scorch");
            scorch.transform.SetParent(cluster, false);
            scorch.layer = IgnoreRaycastLayer;
            GameObjectUtility.SetStaticEditorFlags(scorch, StaticEditorFlags.BatchingStatic);
            scorch.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = scorch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ScorchMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Vector3 terrainSpace = centre - terrain.transform.position;
            Vector3 normal = terrain.terrainData.GetInterpolatedNormal(
                terrainSpace.x / terrain.terrainData.size.x, terrainSpace.z / terrain.terrainData.size.z);
            float spin = (float)random.NextDouble() * 360f;
            scorch.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(90f, spin, 0f);
            scorch.transform.position = centre + normal * 0.12f;
            scorch.transform.localScale = new Vector3(width, width * 0.8f, 1f);
        }

        [MenuItem("Ryan/War Valley/Rewrite Scorch Texture")]
        static void RewriteScorchTexture() => ScorchTexture(rewrite: true);

        static Material ScorchMaterial() {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ScorchMaterialPath);
            if (material != null)
                return material;
            if (!AssetDatabase.IsValidFolder(WreckMaterialFolder)) {
                Directory.CreateDirectory(WreckMaterialFolder);
                AssetDatabase.Refresh();
            }
            // Sprites/Default ships with every build, is unlit and alpha-blended: a burn needs no lighting.
            material = new Material(Shader.Find("Sprites/Default")) { name = "WV_Scorch", mainTexture = ScorchTexture() };
            material.color = new Color(1f, 1f, 1f, 0.88f);
            AssetDatabase.CreateAsset(material, ScorchMaterialPath);
            return material;
        }

        /// <summary>
        /// A black blot with a noisy, feathered edge, written once as a PNG asset; <paramref name="rewrite"/>
        /// writes it again in place (same asset, so materials keep it).
        /// </summary>
        static Texture2D ScorchTexture(bool rewrite = false) {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(ScorchTexturePath);
            if (existing != null && !rewrite)
                return existing;
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float angle = Mathf.Atan2(v, u);
                    // A ragged outline: two octaves of noise round the rim, so it reads as a burn, not a disc.
                    // Three octaves, the coarse one strong enough to throw tongues of burn out from the
                    // centre, so no two rotations of the mark read as the same round blot.
                    // Kept inside 0.9 of the texture's half-width, so the square's edge never clips it.
                    float edge = 0.34f
                        + 0.32f * Mathf.PerlinNoise(Mathf.Cos(angle) * 1.6f + 5f, Mathf.Sin(angle) * 1.6f + 5f)
                        + 0.14f * Mathf.PerlinNoise(Mathf.Cos(angle) * 5f + 11f, Mathf.Sin(angle) * 5f + 11f)
                        + 0.05f * Mathf.PerlinNoise(Mathf.Cos(angle) * 14f + 23f, Mathf.Sin(angle) * 14f + 23f);
                    float r = Mathf.Sqrt(u * u + v * v) / edge;
                    float grain = Mathf.PerlinNoise(x * 0.045f, y * 0.045f);
                    // Mathf.SmoothStep interpolates between its first two arguments, so the edge falloff
                    // is eased over 0..1 of the band between 0.6 and 1 of the radius: a solid core.
                    float falloff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, r));
                    // Ash flecks scattered past the rim, thinning outwards.
                    float fleck = Mathf.PerlinNoise(x * 0.14f + 3f, y * 0.14f + 7f);
                    float flecks = r > 0.9f && fleck > 0.68f && u * u + v * v < 0.92f ? Mathf.Clamp01(1.6f - r) * 0.8f : 0f;
                    float alpha = Mathf.Max((1f - falloff) * Mathf.Lerp(0.75f, 1f, grain), flecks);
                    // Charred black at the rim, a little lighter ash in the middle where it burned out.
                    // A hard charred core: the inner half is solid soot, then grey ash streaks toward the rim.
                    float core = r < 0.5f ? 1f : 0f;
                    float streak = Mathf.PerlinNoise(Mathf.Cos(angle) * 9f + 31f, r * 6f) > 0.62f ? 1f : 0f;
                    float shade = Mathf.Lerp(Mathf.Lerp(10f, 22f, grain), 46f, streak * (1f - core) * 0.7f);
                    if (core > 0f)
                        alpha = 1f;
                    pixels[y * size + x] = new Color32((byte)shade, (byte)(shade * 0.9f), (byte)(shade * 0.8f), (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            string folder = Path.GetDirectoryName(ScorchTexturePath);
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllBytes(ScorchTexturePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(ScorchTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ScorchTexturePath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ScorchTexturePath);
        }

        /// <summary>Keeps only what draws: no colliders, scripts, lights, audio or rigidbodies.</summary>
        static void StripToScenery(GameObject piece, int layer) {
            foreach (Component component in piece.GetComponentsInChildren<Component>(true)) {
                if (component is Transform or MeshFilter or MeshRenderer or LODGroup)
                    continue;
                UnityEngine.Object.DestroyImmediate(component);
            }
            foreach (Transform child in piece.GetComponentsInChildren<Transform>(true)) {
                child.gameObject.layer = layer;
                GameObjectUtility.SetStaticEditorFlags(child.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
            foreach (MeshRenderer renderer in piece.GetComponentsInChildren<MeshRenderer>(true))
                renderer.receiveShadows = true;
        }

        /// <summary>Gives a vehicle the soot-black materials of a hulk that burned out long ago.</summary>
        static void Burn(GameObject piece) {
            foreach (MeshRenderer renderer in piece.GetComponentsInChildren<MeshRenderer>(true)) {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = WreckMaterial(materials[i]);
                renderer.sharedMaterials = materials;
            }
        }

        static Material WreckMaterial(Material source) {
            if (source == null)
                return null;
            string path = $"{WreckMaterialFolder}/WV_Wreck_{source.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            if (!AssetDatabase.IsValidFolder(WreckMaterialFolder)) {
                Directory.CreateDirectory(WreckMaterialFolder);
                AssetDatabase.Refresh();
            }
            var wreck = new Material(source) { name = $"WV_Wreck_{source.name}" };
            if (wreck.HasProperty("_BaseColor"))
                wreck.SetColor("_BaseColor", WreckColor);
            if (wreck.HasProperty("_Color"))
                wreck.SetColor("_Color", WreckColor);
            if (wreck.HasProperty("_Smoothness"))
                wreck.SetFloat("_Smoothness", 0.1f);
            if (wreck.HasProperty("_Metallic"))
                wreck.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(wreck, path);
            return wreck;
        }

        static Bounds RendererBounds(GameObject piece) {
            Renderer[] renderers = piece.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(piece.transform.position, Vector3.zero);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static Vector2 RandomInCircle(System.Random random) {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Sqrt((float)random.NextDouble());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
    }
}
