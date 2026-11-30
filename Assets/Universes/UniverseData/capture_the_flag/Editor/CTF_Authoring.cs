using System.IO;
using TMPro;
using RyanAssets.Authoring;
using RyanAssets.Rounds;
using RyanAssets.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static RyanAssets.Authoring.UniverseAuthoringKit;
#if !UNITY_SERVER
using RyanAssets.UI.Editor;
#endif

namespace Universes.UniverseData.capture_the_flag.Editor {
    /// <summary>
    /// Builds Flag Wars: the three-lane arena (<see cref="CTF_ArenaAuthoring"/>) and its bot NavMesh
    /// (<see cref="CTF_NavMeshAuthoring"/>), flag and power-up prefabs, and the HUD
    /// (<see cref="CTF_HudAuthoring"/>, which nests the retention HUD). Safe to re-run. Server runner: run
    /// <c>Universes.UniverseData.capture_the_flag.Editor.CTF_Authoring.BuildServerAssets</c> in the Linux Server profile.
    /// </summary>
    public static class CTF_Authoring {
        public const string Universe = "capture_the_flag";
        public const string Root = "Assets/Universes/UniverseData/capture_the_flag";
        internal static readonly UniverseAuthoringKit Kit = new(Root);
        const string ServerPrefab = Root + "/Server/CTF_ServerRunner.prefab";
        static readonly Vector2 FlagLabelBox = new(8f, 2f);
        /// <summary>Largest share of the screen height the flag label may cover up close.</summary>
        const float FlagLabelMaxScreen = 0.08f;
        const string KayKitSpace = "Assets/ThirdParty/KayKit/SpaceBaseBits/Models/";

        /// <summary>
        /// Makes a world label face the camera plane (no skew near the screen edges), stay upright and
        /// shrink at close range so it never covers more than <paramref name="maxScreen"/> of the screen.
        /// </summary>
        internal static Billboard FacingLabel(TMPro.TMP_Text label, float boxHeight, float maxScreen) {
            var billboard = label.gameObject.AddComponent<Billboard>();
            billboard.facing = Billboard.Facing.CameraPlane;
            billboard.yawOnly = true;
            billboard.referenceHeight = boxHeight;
            billboard.maxScreenHeight = maxScreen;
            return billboard;
        }

        [MenuItem("Ryan/Flag Wars/Build Client Assets")]
        public static void BuildClientAssets() {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop play mode first.");
            Kit.EnsureFolders("Prefabs", "Materials", "Textures", "Server");
            BuildTextures();
            BuildStartScene();
            RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));
            AssetDatabase.SaveAssets();
            Debug.Log("[FlagWars] Client assets built.");
        }

        public static void BuildClientAssetsBatch() {
            BuildClientAssets();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) RenderPreviews();
        }

        [MenuItem("Ryan/Flag Wars/Build Server Assets (Linux Server profile)")]
        public static void BuildServerAssets() {
#if UNITY_SERVER
            Kit.EnsureFolders("Server");
            Kit.BuildServerRunner<Universes.UniverseData.capture_the_flag.Server.CTF_ServerRunner>(ServerPrefab, Kit.ServerScene(Universe));
            RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));
            Debug.Log("[FlagWars] Server assets built.");
#else
            throw new System.InvalidOperationException("Switch to the Linux Server build profile (UNITY_SERVER) to build the server runner prefab.");
#endif
        }

        /// <summary>Generated fallbacks and the textures no free pack covers (sandbags, base concrete).</summary>
        static void BuildTextures() {
            BuildGlowDisc();
            Kit.SaveTexture("Grass", (u, v) => {
                float n = Hash(Mathf.Floor(u * 64f), Mathf.Floor(v * 64f));
                float c = 0.82f + 0.18f * n;
                return new Color(0.45f * c, 0.66f * c, 0.3f * c);
            });
            Kit.SaveTexture("Concrete", (u, v) => {
                float n = 0.86f + 0.14f * Hash(Mathf.Floor(u * 32f), Mathf.Floor(v * 32f));
                bool seam = Mathf.Repeat(u * 2f, 1f) < 0.02f || Mathf.Repeat(v * 2f, 1f) < 0.02f;
                return seam ? new Color(0.45f, 0.46f, 0.48f) : new Color(0.72f, 0.72f, 0.7f) * n;
            });
            Kit.SaveTexture("Sandbag", (u, v) => {
                float row = Mathf.Floor(v * 4f);
                float x = Mathf.Repeat(u * 3f + row * 0.5f, 1f), y = Mathf.Repeat(v * 4f, 1f);
                float bag = Mathf.Clamp01(1f - (Mathf.Pow(x * 2f - 1f, 4f) + Mathf.Pow(y * 2f - 1f, 4f)));
                return new Color(0.66f, 0.58f, 0.4f) * (0.55f + 0.45f * bag);
            });
        }

        // ---------------------------------------------------------------- prefabs
        static GameObject BuildFlag(CTF_Team team) {
            var root = new GameObject($"{CTF_Rules.Name(team)}Flag");
            var view = root.AddComponent<CTF_FlagView>();
            // Brushed, mid-grey metal: a bright polished pole bloomed to a white bar up close.
            var pole = Kit.Mat("FlagPole", new Color(0.62f, 0.63f, 0.66f), smoothness: 0.4f, metallic: 0.6f);
            var cloth = Kit.Mat($"Flag{team}", CTF_Rules.Color(team), emission: 0.35f);
            var glow = GlowMat($"Glow{team}", CTF_Rules.Color(team), HomeGlowBrightness, GlowDiscAlpha);
            Primitive(PrimitiveType.Cylinder, "Pole", root.transform, new Vector3(0f, 2.2f, 0f), new Vector3(0.14f, 2.2f, 0.14f), pole, false);
            Primitive(PrimitiveType.Sphere, "Finial", root.transform, new Vector3(0f, 4.5f, 0f), Vector3.one * 0.32f, pole, false);
            var hinge = Empty("ClothHinge", root.transform, new Vector3(0f, 3.75f, 0f));
            BuildCloth(team, hinge.transform, cloth);
            view.cloth = hinge.transform;
            view.homeGlow = GlowDisc("HomeGlow", root.transform, new Vector3(0f, 0.04f, 0f), CTF_Rules.PickupRange * 2f, glow);
            view.label = ThemedWorldText("Label", root.transform, new Vector3(0f, 5.6f, 0f), CTF_Rules.Name(team) + " FLAG", 3f, Color.white, FlagLabelBox);
            FacingLabel(view.label, FlagLabelBox.y, FlagLabelMaxScreen);
            return Kit.Save(root, "", root.name);
        }

        /// <summary>
        /// World text in the HUD's typeface (Inter Bold) with a thin dark edge, instead of the kit's default
        /// TMP font with a heavy outline, which read as placeholder text.
        /// </summary>
        internal static TextMeshPro ThemedWorldText(string name, Transform parent, Vector3 position, string text, float size, Color color, Vector2 box, float yaw = 0f) {
            TextMeshPro label = WorldText(name, parent, position, text, size, color, box, yaw);
            TMP_FontAsset font = UITheme.Active != null ? UITheme.Active.boldFont : null;
            if (font != null) label.font = font;
            else Debug.LogWarning($"[FlagWars] No active UITheme bold font: '{name}' keeps the default TMP font.");
            label.outlineWidth = WorldTextOutline;
            label.outlineColor = WorldTextEdge;
            label.characterSpacing = WorldTextTracking;
            return label;
        }

        /// <summary>
        /// The soft ground glow under flags, power-ups and pads: a bright feathered rim over a faint fill that
        /// fades towards the middle and to nothing outside the circle. The flat-alpha cylinders it replaces read
        /// as hard neon pucks and octagons.
        /// </summary>
        static void BuildGlowDisc() {
            // Radii are in texture units (the disc's edge is at 0.5); the outer feather keeps the rim off the quad's edge.
            const float rim = 0.4f, rimWidth = 0.045f, fill = 0.22f, outerFeather = 0.08f;
            Kit.SaveTexture(GlowDiscTexture, (u, v) => {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                if (d >= 0.5f) return Color.clear;
                float ring = Mathf.Exp(-Mathf.Pow((d - rim) / rimWidth, 2f));
                float body = fill * Mathf.SmoothStep(0f, 1f, d / rim);
                float fade = Mathf.Clamp01((0.5f - d) / outerFeather);
                // Colour carries the mask too: the texture doubles as the emission map, which ignores alpha,
                // so a white square here glowed as a hard slab round the disc.
                float a = Mathf.Clamp01(ring + body) * fade;
                return new Color(a, a, a, a);
            }, 256);
            var importer = (TextureImporter)AssetImporter.GetAtPath($"{Root}/Textures/{GlowDiscTexture}.png");
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            glowDisc = null;
        }

        /// <summary>
        /// A glow material over <see cref="BuildGlowDisc"/>'s texture: unlit and alpha-blended, so only the disc
        /// shows. A Lit transparent material kept its specular and emission over the whole quad, which drew a hard
        /// pale square or octagon round every glow. <paramref name="brightness"/> lifts the colour
        /// over 1 so bloom catches the rim.
        /// </summary>
        static Material GlowMat(string name, Color color, float brightness, float alpha) {
            if (glowDisc == null) glowDisc = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{GlowDiscTexture}.png");
            Shader unlit = Shader.Find(GlowShader);
            if (unlit == null) {
                Debug.LogWarning($"[FlagWars] Shader '{GlowShader}' missing: {name} falls back to the kit's Lit material.");
                return Kit.Mat(name, color, glowDisc, alpha: alpha);
            }
            string path = $"{Root}/Materials/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) {
                mat = new Material(unlit);
                AssetDatabase.CreateAsset(mat, path);
            }
            // Start from a blank unlit material every build (same asset, so references hold): switching the shader
            // alone kept the old Lit material's emission map and keywords in the file.
            var blank = new Material(unlit);
            EditorUtility.CopySerialized(blank, mat);
            Object.DestroyImmediate(blank);
            mat.name = name;
            mat.SetTexture("_BaseMap", glowDisc);
            Color tint = color * Mathf.Max(1f, brightness);
            tint.a = alpha;
            mat.SetColor("_BaseColor", tint);
            AlphaBlended(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>URP's transparent, alpha-blended setup for a particle-family material (what its inspector writes).</summary>
        static void AlphaBlended(Material mat) {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        /// <summary>A flat soft glow on the ground, <paramref name="diameter"/> metres across.</summary>
        static GameObject GlowDisc(string name, Transform parent, Vector3 position, float diameter, Material glow) {
            var disc = Primitive(PrimitiveType.Quad, name, parent, position, new Vector3(diameter, diameter, 1f), glow, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            NoShadows(disc);
            return disc;
        }

        const string GlowDiscTexture = "GlowDisc";
        const string GlowShader = "Universal Render Pipeline/Particles/Unlit";
        static Texture2D glowDisc;
        /// <summary>Overall strength of the ground glows; the texture shapes them.</summary>
        const float GlowDiscAlpha = 0.85f;

        const float WorldTextOutline = 0.12f;
        /// <summary>The thin edge: the HUD's near-black, a little see-through so it reads as a rim, not a stroke.</summary>
        static readonly Color32 WorldTextEdge = new(10, 12, 18, 200);
        /// <summary>Letter spacing (TMP units): a touch open, as signage.</summary>
        const float WorldTextTracking = 2f;
        /// <summary>Colour lift of the flag stand glow over the team colour (enough for bloom to catch the rim, not to blow out the deck).</summary>
        const float HomeGlowBrightness = 1.4f;

        /// <summary>
        /// The cloth: strips set on a frozen wave (a flat slab read as a placeholder), a darker
        /// hem along the pole, and the flag icon on both faces.
        /// </summary>
        static void BuildCloth(CTF_Team team, Transform hinge, Material cloth) {
            Color teamColor = CTF_Rules.Color(team);
            var hem = Kit.Mat($"FlagHem{team}", new Color(teamColor.r * HemShade, teamColor.g * HemShade, teamColor.b * HemShade), emission: 0.15f);
            float strip = ClothSize.x / ClothStrips;
            for (int i = 0; i < ClothStrips; i++) {
                float along = (i + 0.5f) * strip;
                // Amplitude grows away from the pole, as cloth flaps more at its free edge.
                float wave = ClothWave * (along / ClothSize.x) * Mathf.Sin(along * ClothWaveFrequency);
                float slope = ClothWave * ClothWaveFrequency * (along / ClothSize.x) * Mathf.Cos(along * ClothWaveFrequency);
                var piece = Cube($"Cloth{i}", hinge, new Vector3(along, 0f, wave), new Vector3(strip * 1.04f, ClothSize.y, ClothThickness), i == 0 ? hem : cloth, false);
                piece.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan(slope) * Mathf.Rad2Deg, 0f);
            }
#if !UNITY_SERVER
            Sprite icon = UIThemeAssets.Icon("flying_flag");
            if (icon == null) return;
            // On the flattest strip near the middle, so the wave does not bury it.
            float middle = ClothSize.x * 0.55f;
            float z = ClothWave * 0.55f * Mathf.Sin(middle * ClothWaveFrequency);
            foreach (float side in new[] { 1f, -1f }) {
                var emblem = new GameObject(side > 0f ? "ClothEmblemBack" : "ClothEmblemFront", typeof(SpriteRenderer));
                emblem.transform.SetParent(hinge, false);
                emblem.transform.localPosition = new Vector3(middle, 0f, z + side * (ClothThickness * 0.5f + 0.02f));
                emblem.transform.localRotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
                var sprite = emblem.GetComponent<SpriteRenderer>();
                sprite.sprite = icon;
                sprite.color = new Color(1f, 1f, 1f, 0.92f);
                sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                emblem.transform.localScale = Vector3.one * (ClothSize.y * 0.6f / Mathf.Max(0.01f, icon.bounds.size.y));
            }
#endif
        }

        static readonly Vector2 ClothSize = new(1.9f, 1.2f);
        const int ClothStrips = 8;
        const float ClothThickness = 0.06f, ClothWave = 0.16f, ClothWaveFrequency = 4.2f, HemShade = 0.6f;

        /// <summary>Colour of each power-up's icon and ring (matches the HUD colours in CTF_ClientController).</summary>
        internal static Color PowerUpColor(CTF_PowerUpKind kind) => kind switch {
            CTF_PowerUpKind.Health => new Color(0.32f, 0.86f, 0.46f),
            CTF_PowerUpKind.Radar => new Color(0.4f, 0.88f, 1f),
            CTF_PowerUpKind.Overcharge => new Color(1f, 0.48f, 0.12f),
            _ => new Color(1f, 0.85f, 0.25f),
        };

        /// <summary>
        /// The pick-up itself, in metres (the robot is about 5.6 m tall): a lit canister in the power-up's
        /// colour with dark metal caps and its icon on two faces, hovering at chest height. It replaced a
        /// 3.4 m flat, unlit icon that filled the screen up close and read as clip-art.
        /// </summary>
        const float CanisterHeight = 1.5f, CanisterWidth = 1.05f, CapHeight = 0.2f, CapWidth = 1.3f, CanisterLift = 2.3f;
        const float EmblemSize = 0.56f, EmblemStandOff = 0.04f, CoreEmission = 0.3f;
        /// <summary>The metal cage round the core: four struts and a band, so it reads as a machined part rather than a glowing tube.</summary>
        const float StrutWidth = 0.12f, BandHeight = 0.1f, CageStandOff = 0.03f;
        const int StrutCount = 4;
        static readonly Color CapColor = new(0.17f, 0.18f, 0.22f);
        /// <summary>
        /// Ring glow: bright enough to read in daylight, low enough that bloom keeps its colour (at 1.3 the health ring
        /// bloomed to a neon green disc).
        /// </summary>
        const float PowerUpRingBrightness = 1f;

        internal static string PowerUpIcon(CTF_PowerUpKind kind) => kind switch {
            CTF_PowerUpKind.Health => "favorite",
            CTF_PowerUpKind.Radar => "visibility",
            CTF_PowerUpKind.Overcharge => "local_fire_department",
            _ => "bolt",
        };

        /// <summary>Jump pads: violet, a colour no team, flag or power-up uses.</summary>
        internal static readonly Color LaunchPadColor = new(0.58f, 0.32f, 1f);
        /// <summary>Pad size in metres: wide enough for the robot (about 2.4 m across) to hit while running.</summary>
        const float LaunchPadRadius = 1.9f, LaunchPadTriggerHeight = 2f;
        /// <summary>How far the pad's plate is tinted from <see cref="LaunchPadPlateBase"/> toward <see cref="LaunchPadColor"/>: a hint, the ring and chevrons carry the colour.</summary>
        const float LaunchPadPlateTint = 0.08f;
        /// <summary>The plate's dark metal before that tint.</summary>
        static readonly Color LaunchPadPlateBase = new(0.1f, 0.1f, 0.13f);

        /// <summary>
        /// A jump pad: a dark plinth, a glowing ring around it, a glowing plate that squashes when it fires and two chevrons pointing
        /// the way it throws. The arena turns each pad toward its landing spot and sets its velocity
        /// (<see cref="RyanAssets.Platformer.LaunchPad.Configure"/>). No solid collider: bots walk over it
        /// (they never launch: pads move only the local player's character).
        /// </summary>
        static GameObject BuildLaunchPad() {
            var root = new GameObject("LaunchPad");
            Color plinthColor = new(0.2f, 0.21f, 0.25f);
            var plinth = Kit.Mat("LaunchPadPlinth", plinthColor, smoothness: 0.5f, metallic: 0.5f);
            // A dark violet-tinted metal plate, so the bright chevrons and ring carry the colour; a plate of
            // solid violet read as a flat placeholder slab.
            var plate = Kit.Mat("LaunchPadPlate", Color.Lerp(LaunchPadPlateBase, LaunchPadColor, LaunchPadPlateTint), emission: 0.05f, smoothness: 0.45f, metallic: 0.5f);
            var glow = GlowMat("GlowLaunchPad", LaunchPadColor, PowerUpRingBrightness, GlowDiscAlpha);
            float d = LaunchPadRadius * 2f;
            Primitive(PrimitiveType.Cylinder, "Plinth", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(d, 0.08f, d), plinth, false);
            var visual = Empty("Visual", root.transform, new Vector3(0f, 0.16f, 0f));
            Primitive(PrimitiveType.Cylinder, "Plate", visual.transform, new Vector3(0f, 0.05f, 0f), new Vector3(d * 0.8f, 0.05f, d * 0.8f), plate, false);
            for (int i = 0; i < 2; i++) {
                var chevron = new GameObject($"Chevron{i}", typeof(SpriteRenderer));
                chevron.transform.SetParent(visual.transform, false);
                // Flat on the plate, pointing along the pad's +z (its launch direction).
                chevron.transform.localPosition = new Vector3(0f, 0.12f, -0.45f + i * 0.9f);
                chevron.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                chevron.transform.localScale = Vector3.one * 1.6f;
                var sprite = chevron.GetComponent<SpriteRenderer>();
                sprite.color = Color.Lerp(LaunchPadColor, Color.white, 0.55f);
                sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
#if !UNITY_SERVER
                sprite.sprite = UIThemeAssets.Icon("keyboard_arrow_up");
#endif
            }
            // A glowing ring on the ground, like the power-ups', a little wider than the pad.
            GlowDisc("Ring", root.transform, new Vector3(0f, 0.04f, 0f), d * 1.35f, glow);
            var trigger = Empty("Trigger", root.transform);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, LaunchPadTriggerHeight * 0.5f, 0f);
            box.size = new Vector3(d * 0.85f, LaunchPadTriggerHeight, d * 0.85f);
            var pad = trigger.AddComponent<RyanAssets.Platformer.LaunchPad>();
            pad.stretchVisual = visual.transform;
            pad.stretchAmount = 1.5f;
            pad.cooldown = 0.6f;
            return Kit.Save(root, "", root.name);
        }

        /// <summary>
        /// A power-up: a small landing pad, a glowing ring as wide as the pickup reach, and the
        /// spinning, bobbing icon that hides while it recharges.
        /// </summary>
        static GameObject BuildPowerUp(CTF_PowerUpKind kind) {
            var root = new GameObject($"{kind}PowerUp");
            var spot = root.AddComponent<CTF_PowerUp>();
            spot.kind = kind;
            Color color = PowerUpColor(kind);
            var pad = Model(KayKitSpace + "landingpad_small.fbx", root.transform, CTF_Rules.PowerUpRange * 1.6f);
            if (pad != null) {
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(KayKitSpace + "spacebits_texture.png");
                var padMat = Kit.Mat("KayKitSpace", Color.white, atlas, smoothness: 0.3f);
                foreach (var r in pad.GetComponentsInChildren<Renderer>()) r.sharedMaterial = padMat;
            } else {
                Debug.LogWarning("[FlagWars] KayKit Space Base Bits missing: power-up pads have no base model.");
            }
            var visual = Empty("Visual", root.transform);
            spot.visual = visual;
            GlowDisc("Ring", visual.transform, new Vector3(0f, 0.12f, 0f), CTF_Rules.PowerUpRange * 2f, GlowMat($"Glow{kind}", color, PowerUpRingBrightness, GlowDiscAlpha));
            var spinner = Empty("Spinner", visual.transform, new Vector3(0f, CanisterLift, 0f));
            spot.spinner = spinner.transform;
            BuildCanister(kind, color, spinner.transform);
            return Kit.Save(root, "", root.name);
        }

        /// <summary>The pick-up: core, caps and an emblem on the front and back (it spins, so both show).</summary>
        static void BuildCanister(CTF_PowerUpKind kind, Color color, Transform parent) {
            var core = Primitive(PrimitiveType.Cylinder, "Core", parent, Vector3.zero,
                new Vector3(CanisterWidth, CanisterHeight * 0.5f, CanisterWidth), Kit.Mat($"PowerUpCore{kind}", color, emission: CoreEmission, smoothness: 0.55f), false);
            NoShadows(core);
            var cap = Kit.Mat("PowerUpCap", CapColor, smoothness: 0.6f, metallic: 0.7f);
            foreach (float side in new[] { -1f, 1f }) {
                var end = Primitive(PrimitiveType.Cylinder, side > 0f ? "CapTop" : "CapBottom", parent,
                    new Vector3(0f, side * (CanisterHeight + CapHeight) * 0.5f, 0f), new Vector3(CapWidth, CapHeight * 0.5f, CapWidth), cap, false);
                NoShadows(end);
            }
            // Struts sit between the emblems (which face +-z), at 45 degrees round the core.
            float strutRadius = CanisterWidth * 0.5f + CageStandOff;
            for (int i = 0; i < StrutCount; i++) {
                float angle = (45f + i * 360f / StrutCount) * Mathf.Deg2Rad;
                var strut = Cube($"Strut{i}", parent, new Vector3(Mathf.Sin(angle) * strutRadius, 0f, Mathf.Cos(angle) * strutRadius),
                    new Vector3(StrutWidth, CanisterHeight, StrutWidth), cap, false);
                strut.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                NoShadows(strut);
            }
            var band = Primitive(PrimitiveType.Cylinder, "Band", parent, new Vector3(0f, -CanisterHeight * 0.32f, 0f),
                new Vector3(CanisterWidth + CageStandOff * 2f, BandHeight * 0.5f, CanisterWidth + CageStandOff * 2f), cap, false);
            NoShadows(band);
#if !UNITY_SERVER
            Sprite icon = UIThemeAssets.Icon(PowerUpIcon(kind));
            foreach (float side in new[] { 1f, -1f }) {
                var emblem = new GameObject(side > 0f ? "EmblemFront" : "EmblemBack", typeof(SpriteRenderer));
                emblem.transform.SetParent(parent, false);
                emblem.transform.localPosition = new Vector3(0f, 0f, side * (CanisterWidth * 0.5f + EmblemStandOff));
                emblem.transform.localRotation = Quaternion.Euler(0f, side > 0f ? 180f : 0f, 0f);
                var sprite = emblem.GetComponent<SpriteRenderer>();
                sprite.sprite = icon;
                sprite.color = Color.white;
                sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float pixels = icon.bounds.size.x;
                emblem.transform.localScale = Vector3.one * (EmblemSize / Mathf.Max(0.01f, pixels));
            }
#endif
        }

        // ---------------------------------------------------------------- scene
        static void BuildStartScene() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var hud = CTF_HudAuthoring.Build();
            var flags = new[] { BuildFlag(CTF_Team.Red), BuildFlag(CTF_Team.Blue) };
            // In CTF_PowerUpKind order: the arena indexes this array by kind.
            var kinds = (CTF_PowerUpKind[])System.Enum.GetValues(typeof(CTF_PowerUpKind));
            var powerUps = System.Array.ConvertAll(kinds, BuildPowerUp);
            var mapGo = CTF_ArenaAuthoring.Build(powerUps, BuildLaunchPad());
            var map = mapGo.GetComponent<CTF_Map>();
            map.flagPrefabs = flags;
            map.clientPrefab = hud;
            EditorUtility.SetDirty(map);
            if (!map.IsConfigured) throw new System.InvalidOperationException("[FlagWars] The generated CTF_Map is not configured; see CTF_ArenaAuthoring.");
            // Bots walk the arena on the shared robot's NavMesh.
            CTF_NavMeshAuthoring.Bake(mapGo, CTF_ArenaAuthoring.NavMeshVolume);
            Kit.SaveActiveScene(Kit.StartScene(Universe));
            // The minimap's picture is the arena just built, seen from above.
            CTF_MinimapAuthoring.RenderInto(map, CTF_HudAuthoring.PrefabPath);
        }

        [MenuItem("Ryan/Flag Wars/Register Scenes")]
        public static void RegisterScenesMenu() => RegisterScenes(Kit.StartScene(Universe), Kit.ServerScene(Universe));

        // ---------------------------------------------------------------- previews
        [MenuItem("Ryan/Flag Wars/Render Previews")]
        public static void RenderPreviews() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Kit.StartScene(Universe), OpenSceneMode.Single);
            var map = Object.FindAnyObjectByType<CTF_Map>();
            for (int i = 0; i < 2; i++) {
                var flag = (GameObject)PrefabUtility.InstantiatePrefab(map.flagPrefabs[i], map.transform);
                flag.transform.position = map.flagStands[i].position;
            }
            string dir = PreviewDir(Universe);
            var cam = PreviewCamera();
            Vector3 red = map.flagStands[0].position, blue = map.flagStands[1].position;
            Shoot(cam, new Vector3(0f, 150f, -165f), Vector3.zero, Path.Combine(dir, "overview.png"), 1600, 900);
            Shoot(cam, blue + new Vector3(-30f, 12f, -22f), blue + Vector3.up * 2f, Path.Combine(dir, "base.png"), 1600, 900);
            Shoot(cam, red + new Vector3(30f, 12f, 22f), red + Vector3.up * 2f, Path.Combine(dir, "base-red.png"), 1600, 900);
            Shoot(cam, new Vector3(-40f, 9f, -14f), new Vector3(10f, 3f, 4f), Path.Combine(dir, "midfield.png"), 1600, 900);
            Shoot(cam, new Vector3(-70f, 10f, 30f), new Vector3(0f, 2f, 48f), Path.Combine(dir, "north-lane.png"), 1600, 900);
            Shoot(cam, blue + new Vector3(-40f, 18f, -34f), blue + new Vector3(-10f, 0f, 0f), Path.Combine(dir, "thumbnail.png"), 640, 360);
            Object.DestroyImmediate(cam.gameObject);
            Kit.PublishThumbnail(Universe, Path.Combine(dir, "thumbnail.png"));
            EditorSceneManager.OpenScene(Kit.StartScene(Universe), OpenSceneMode.Single);
        }
    }
}
