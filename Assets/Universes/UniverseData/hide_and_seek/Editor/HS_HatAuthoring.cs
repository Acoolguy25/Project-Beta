#if !UNITY_SERVER
using System.Collections.Generic;
using System.IO;
using RyanAssets.Authoring;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Universes.UniverseData.hide_and_seek.Client;

namespace Universes.UniverseData.hide_and_seek.Editor {
    /// <summary>
    /// Builds the shop hats (<see cref="HS_Cosmetics.Hats"/>): one prefab per hat under Prefabs/Hats, made from the
    /// KayKit packs already in the manor (CC0), and a picture of each for its shop card (Textures/Hats, rendered in
    /// a preview scene). A hat prefab's origin is the robot's head bone and its units are the character root's own
    /// (the player robot is scaled up at its root), so <see cref="HS_Hats"/> only has to parent it. The crown's height
    /// above the head bone is measured from the robot prefab, so the table only says how each hat sits on it. Edit the
    /// placement table, then Ryan > Hide and Seek > Build Client Assets.
    /// </summary>
    public static class HS_HatAuthoring {
        const string KayKit = "Assets/ThirdParty/KayKit";
        const string PictureFolder = HS_Authoring.Root + "/Textures/Hats";
        const int PictureSize = 256;
        const float FieldOfView = 24f;
        /// <summary>Share of a hat picture's side its longest edge fills: a bounding sphere left the small hats tiny in the card.</summary>
        const float PictureFill = 0.88f;

        const string RobotPrefab = "Packages/com.ryan.gameframework/Runtime/Characters/RobotPlayer.prefab";

        /// <summary>
        /// How one hat sits: its model, its largest side and how far its base sinks below the top of the robot's head
        /// (both in world units on the player robot, which is <see cref="HS_Authoring.CharacterHeight"/> tall with a
        /// head about 1.5 wide), and a tilt/yaw so a model shows its best side forward (+Z, the way the robot looks).
        /// </summary>
        readonly struct Placement {
            public readonly string model;
            public readonly float size, sink, yaw, tilt;

            public Placement(string model, float size, float sink, float yaw = 0f, float tilt = 0f) {
                this.model = model;
                this.size = size;
                this.sink = sink;
                this.yaw = yaw;
                this.tilt = tilt;
            }
        }

        /// <summary>The player robot as the hats see it: its root scale and how high its crown is above the head bone (world units).</summary>
        readonly struct Head {
            public readonly float rootScale, crown;
            public readonly Vector3 centre;

            public Head(float rootScale, float crown, Vector3 centre) {
                this.rootScale = rootScale;
                this.crown = crown;
                this.centre = centre;
            }
        }

        static readonly Dictionary<string, Placement> Placements = new() {
            ["hat_pot"] = new($"{KayKit}/RestaurantBits/Models/pot_A.fbx", 1.3f, 0.3f, tilt: 180f),
            ["hat_cactus"] = new($"{KayKit}/FurnitureBits/Models/cactus_small_A.fbx", 1.1f, 0.18f),
            ["hat_skull"] = new($"{KayKit}/HalloweenBits/Models/skull.fbx", 0.85f, 0.12f),
            // The jack-o'-lanterns go over the whole head, like a pumpkin mask.
            ["hat_pumpkin"] = new($"{KayKit}/HalloweenBits/Models/pumpkin_orange_jackolantern.fbx", 1.5f, 0.72f),
            ["hat_harvest"] = new($"{KayKit}/HalloweenBits/Models/pumpkin_yellow_jackolantern.fbx", 1.5f, 0.72f),
            ["hat_candles"] = new($"{KayKit}/HalloweenBits/Models/candle_triple.fbx", 0.8f, 0.08f),
            // The lamp's round base swallows the head: from a distance the robot is a lamp on legs.
            ["hat_lampshade"] = new($"{KayKit}/FurnitureBits/Models/lamp_table.fbx", 1.8f, 0.75f),
            ["hat_skull_candle"] = new($"{KayKit}/HalloweenBits/Models/skull_candle.fbx", 1.15f, 0.12f),
        };

        /// <summary>Builds every hat prefab and picture; returns the models for <see cref="HS_Hats"/>.</summary>
        public static HS_HatModel[] Build() {
            Directory.CreateDirectory(HS_Authoring.Root + "/Prefabs/Hats");
            Directory.CreateDirectory(PictureFolder);
            AssetDatabase.Refresh();
            var models = new List<HS_HatModel>();
            var kit = new UniverseAuthoringKit(HS_Authoring.Root);
            Head head = MeasureHead();
            foreach (HS_HatInfo hat in HS_Cosmetics.Hats) {
                if (hat.Id == HS_Cosmetics.NoHat) continue;
                if (!Placements.TryGetValue(hat.Id, out Placement placement))
                    throw new KeyNotFoundException($"[HideAndSeek] Hat '{hat.Id}' has no placement in {nameof(HS_HatAuthoring)}.");
                models.Add(new HS_HatModel { id = hat.Id, prefab = kit.Save(BuildHat(hat.Id, placement, head), "Hats", hat.Id) });
            }
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) RenderPictures(models);
            else Debug.LogWarning("[HideAndSeek] No graphics device: hat pictures were not re-rendered (the shop keeps the last ones).");
            return models.ToArray();
        }

        /// <summary>
        /// Measures the player robot in its rest pose: the root's scale, and the top of its head above the head bone and
        /// the head's middle (relative to the bone, in the root's frame), so the hats sit on whatever robot ships.
        /// </summary>
        static Head MeasureHead() {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefab)
                ?? throw new FileNotFoundException($"[HideAndSeek] Missing {RobotPrefab}.");
            var robot = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try {
                Animator animator = robot.GetComponentInChildren<Animator>();
                Transform bone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                if (bone == null) throw new System.InvalidOperationException($"[HideAndSeek] {RobotPrefab} has no humanoid head bone for the hats.");
                // The head is the part of the body mesh above the bone: its top and its middle.
                var mesh = new Mesh();
                Bounds? above = null;
                foreach (SkinnedMeshRenderer skin in robot.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                    skin.BakeMesh(mesh, true);
                    foreach (Vector3 v in mesh.vertices) {
                        Vector3 world = skin.transform.TransformPoint(v);
                        if (world.y < bone.position.y) continue;
                        if (above is Bounds b) { b.Encapsulate(world); above = b; } else above = new Bounds(world, Vector3.zero);
                    }
                }
                Object.DestroyImmediate(mesh);
                if (above is not Bounds headBounds) throw new System.InvalidOperationException($"[HideAndSeek] No head mesh above the head bone in {RobotPrefab}.");
                float scale = robot.transform.lossyScale.y;
                Vector3 centre = robot.transform.InverseTransformVector(headBounds.center - bone.position);
                return new Head(scale, headBounds.max.y - bone.position.y, new Vector3(centre.x, 0f, centre.z));
            } finally {
                Object.DestroyImmediate(robot);
            }
        }

        static GameObject BuildHat(string id, Placement placement, Head head) {
            var root = new GameObject(id);
            var seat = new GameObject("Seat");
            seat.transform.SetParent(root.transform, false);
            // In the root's units: the crown less the sink, over the middle of the head.
            seat.transform.localPosition = head.centre + Vector3.up * ((head.crown - placement.sink) / head.rootScale);
            seat.transform.localRotation = Quaternion.Euler(placement.tilt, placement.yaw, 0f);
            GameObject model = UniverseAuthoringKit.Model(placement.model, seat.transform, placement.size / head.rootScale)
                ?? throw new FileNotFoundException($"[HideAndSeek] Missing hat model {placement.model} (run git lfs pull).");
            // A flipped model (the pot) has its rim on top after the tilt: sit its lowest point on the seat again.
            Bounds bounds = UniverseAuthoringKit.RendererBounds(model);
            model.transform.position += Vector3.up * (seat.transform.position.y - bounds.min.y);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) {
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            return root;
        }

        /// <summary>The name of a hat's shop picture, or null for an icon that is not a hat picture.</summary>
        public static Sprite Picture(string iconName) {
            if (iconName == null || !iconName.StartsWith("hs_hat_")) return null;
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{PictureFolder}/{iconName}.png");
        }

        /// <summary>
        /// Renders each hat three-quarter on, lit warm from the front, on a clear background (the shop card's tile shows
        /// through), into a preview scene so nothing in the open scene leaks into the shot.
        /// </summary>
        static void RenderPictures(List<HS_HatModel> models) {
            Scene preview = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(PictureSize, PictureSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            var camGo = new GameObject("HatCamera");
            SceneManager.MoveGameObjectToScene(camGo, preview);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = preview;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = FieldOfView;
            cam.targetTexture = target;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var key = NewLight(preview, "Key", new Vector3(35f, 150f, 0f), new Color(1f, 0.93f, 0.82f), 1.35f);
            var rim = NewLight(preview, "Rim", new Vector3(20f, -30f, 0f), new Color(0.7f, 0.8f, 1f), 0.6f);
            var ambient = (RenderSettings.ambientMode, RenderSettings.ambientLight);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.43f, 0.42f);
            try {
                foreach (HS_HatModel hat in models) {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(hat.prefab, preview);
                    // Seen from the front-left, a little above, like a hat on a shelf.
                    go.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
                    Bounds bounds = UniverseAuthoringKit.RendererBounds(go);
                    float radius = bounds.extents.magnitude;
                    float distance = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                    Vector3 dir = Quaternion.Euler(14f, 0f, 0f) * Vector3.back;
                    cam.transform.position = bounds.center + dir * distance;
                    cam.transform.LookAt(bounds.center);
                    cam.fieldOfView = FieldOfView;
                    Frame(cam, target, distance);
                    cam.Render();
                    SavePicture(target, $"{PictureFolder}/{HS_Shop.HatPicture(hat.id)}.png");
                    Object.DestroyImmediate(go);
                }
            } finally {
                (RenderSettings.ambientMode, RenderSettings.ambientLight) = ambient;
                cam.targetTexture = null;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(key.gameObject);
                Object.DestroyImmediate(rim.gameObject);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            AssetDatabase.Refresh();
            foreach (HS_HatModel hat in models) ImportAsSprite($"{PictureFolder}/{HS_Shop.HatPicture(hat.id)}.png");
        }

        static Light NewLight(Scene scene, string name, Vector3 euler, Color color, float intensity) {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>
        /// Test-renders the hat, finds its opaque pixels, then aims at their middle and narrows the lens so the longest
        /// edge fills <see cref="PictureFill"/> of the picture, whatever the model's shape.
        /// </summary>
        static void Frame(Camera cam, RenderTexture target, float distance) {
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var probe = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            probe.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
            Color32[] pixels = probe.GetPixels32();
            Object.DestroyImmediate(probe);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = 0; y < target.height; y++)
            for (int x = 0; x < target.width; x++) {
                if (pixels[y * target.width + x].a < 8) continue;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            if (maxX < 0) return;
            float share = Mathf.Max(maxX - minX + 1, maxY - minY + 1) / (float)target.width;
            Vector3 middle = cam.ScreenToWorldPoint(new Vector3((minX + maxX + 1) * 0.5f, (minY + maxY + 1) * 0.5f, distance));
            cam.transform.LookAt(middle);
            float halfTan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * share / PictureFill;
            cam.fieldOfView = 2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg;
        }

        static void SavePicture(RenderTexture source, string path) {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        static void ImportAsSprite(string path) {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = PictureSize;
            importer.SaveAndReimport();
        }
    }
}
#endif
