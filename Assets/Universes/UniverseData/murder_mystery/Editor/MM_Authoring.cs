using System.Collections.Generic;
using System.IO;
using System.Linq;
using RyanAssets.GameFeel;
using RyanAssets.Shop;
using RyanAssets.Shop.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Universes.UniverseData.murder_mystery.Client;

namespace Universes.UniverseData.murder_mystery.Editor {
    /// <summary>
    /// Rebuilds the murder mystery presentation prefabs (HUD, thrown knife, knife-skin materials and the
    /// dropped gun's glow), makes sure the HUD is in the start scene, and applies the mansion's atmosphere
    /// (fog, ambient, warm lights) to that scene.
    /// Run from Ryan/Murder Mystery in a client (non-server) Editor.
    /// </summary>
    public static class MM_Authoring {
        public const string Root = "Assets/Universes/UniverseData/murder_mystery";
        const string HudPath = Root + "/Prefabs/MM_HUD.prefab";
        /// <summary>The role chip's divider: 2 units, so it survives the canvas scaling down to about 0.83 (1 unit rounded to no pixel).</summary>
        const float RoleChipDividerWidth = 2f, RoleChipDividerHeight = 32f;
        /// <summary>The smoke bomb's icon (a cloud: "visibility_off" already marks the Ninja perk).</summary>
        internal const string SmokeIcon = "cloud";
        /// <summary>The murderer's glyph everywhere it stands for the role; "dagger" is kept for the knife itself.</summary>
        internal const string MurdererIcon = "assassin";
        /// <summary>Results emblem; a plain trophy stays legible at small sizes.</summary>
        const string ResultsIcon = "trophy";
        /// <summary>The caption before the odds chips (the theme's caption style sets its case).</summary>
        const string OddsCaption = "Next round";
        const string NameTagMaterialPath = Root + "/Materials/MM_NameTag.mat";
        /// <summary>The name tags' soft dark backing: dark enough to lift white text off a lit window, soft enough not to read as a box.</summary>
        static readonly Color NameTagUnderlay = new(0f, 0f, 0f, 0.6f);
        /// <summary>How far the backing spreads past the glyphs, and how soft its edge is (TMP SDF units).</summary>
        const float NameTagUnderlayDilate = 0.85f, NameTagUnderlaySoftness = 0.6f;
        const string ThrownKnifePath = Root + "/Prefabs/MM_ThrownKnife.prefab";
        const string TrailMaterialPath = Root + "/Materials/MM_KnifeTrail.mat";
        // The dagger the murderers carry, as a standalone model (blade along +Y).
        const string KnifeModelPath = "Packages/com.ryan.gameframework/Runtime/Tools/Melees/One-Handed Melee Weapons Lite/Prefabs/RoughDagger02_Red.prefab";
        // Where the model's middle is along its blade (model units), so the flying knife spins round its centre.
        const float KnifeModelCentreY = 0.19f;
        // The model is 0.74 m long; next to the 5.6 m robots a thrown knife reads at about 2.2 m.
        const float ThrownKnifeScale = 4f;
        const float ThrownKnifeTrailSeconds = 0.25f;
        const float ThrownKnifeTrailWidth = 0.45f;
        // Knife skins: the plain knife's material, its texture (to find the blade in), and where the skins go.
        const string KnifeMaterialPath = "Packages/com.ryan.gameframework/Runtime/Tools/Melees/One-Handed Melee Weapons Lite/Materials/RoughDagger02_Red.mat";
        const string KnifeAlbedoPath = "Packages/com.ryan.gameframework/Runtime/Tools/Melees/One-Handed Melee Weapons Lite/Textures/RoughDagger02/RoughDagger2_Red_Albedo.png";
        const string KnifeSkinFolder = Root + "/Materials/KnifeSkins";
        const string BladeMaskPath = KnifeSkinFolder + "/MM_KnifeBladeMask.png";
        // The blade is the grey steel in the knife's texture: pixels this unsaturated and this bright.
        const float BladeMaxSaturation = 0.2f;
        const float BladeMinValue = 0.45f;
        const int BladeMaskSize = 512;
        // A skin tints the whole knife this much and makes the blade glow in its colour: a little for
        // every skin, more for the rarer ones (MM_KnifeSkins.glow).
        const float SkinBaseTint = 0.45f;
        const float SkinBladeGlow = 0.6f;
        const float SkinGlowPerLevel = 2.2f;
        // The dropped gun's light: sheriff blue, enough to pick the gun out of a dark room.
        const string GunGlowPath = Root + "/Prefabs/MM_GunGlow.prefab";
        const float GunGlowRange = 14f;
        const float GunGlowIntensity = 40f;
        // The floating gun's look while it lies on the floor: glowing sheriff blue.
        const string DroppedGunMaterialPath = Root + "/Materials/MM_DroppedGun.mat";
        const float DroppedGunGlow = 2.5f;
        // The coin every player chases (the shared coin prefab: only this game spawns coins). Its look is made
        // here so the emission keyword and the embossed face cannot drift from what the game needs.
        const string CoinFolder = "Packages/com.ryan.gameframework/Runtime/Items/Coin";
        const string CoinPrefabPath = CoinFolder + "/DefaultCoinItem.prefab";
        const string CoinAnimationPath = CoinFolder + "/CoinFloat.anim";
        const string CoinMaterialPath = CoinFolder + "/CoinGold.mat";
        const string CoinFaceMaterialPath = CoinFolder + "/CoinFace.mat";
        const string CoinFaceTexturePath = CoinFolder + "/CoinFace.png";
        const int CoinFaceSize = 256;
        static readonly Color CoinGold = new(1f, 0.74f, 0.2f);
        static readonly Color CoinBright = new(1f, 0.93f, 0.62f);
        static readonly Color CoinDark = new(0.42f, 0.25f, 0.04f);
        const float CoinGlow = 4f;
        const float CoinFaceGlow = 2.2f;
        // Root scale 70 makes the 0.02 m model about 1.4 m across, right beside 5.6 m robots.
        const float CoinScale = 70f;
        // Thickness of the coin relative to its diameter (the model's z scale), so it still shows edge-on.
        const float CoinThickness = 0.2f;
        // Gold per coin: 1, so the top bar's gold, the bag and the floating "+1" agree.
        const ulong CoinValue = 1;
        // The announcement headline may shrink to this share of its size to fit on one line.
        const float AnnouncementMinTitleScale = 0.7f;
        // Opacity of the bottom-left panels (role chip, perk card) over the lit rooms.
        const float CornerPanelOpacity = 0.88f;
        /// <summary>The perk badge's size in the role chip, in px.</summary>
        const float ActivePerkIconSize = 30f;
        /// <summary>The coin bag's icon in the role chip, in px.</summary>
        const float CoinBagIconSize = 24f;
        /// <summary>
        /// Gap between the screen's bottom corners and the HUD there: the role chip (or the next round's odds)
        /// bottom-left, the shop button bottom-right, on one baseline.
        /// </summary>
        const float CornerMargin = 24f;
        const float RoleChipHeight = 64f;
        // The role reveal and the announcements share one slot under the top bar, so they share one size too.
        const float TopBannerWidth = 370f;
        const float TopBannerEmblem = 64f;
        /// <summary>How far each card's top accent bar sits below the card's edge, so it lies on the flat body between the rounded corners.</summary>
        const float AccentStripeDrop = 3f;
        /// <summary>Gap between the role chip and the dropped-gun compass stacked above it.</summary>
        const float CornerStackGap = 16f;
        /// <summary>The E prompt's bottom edge above the screen's bottom (the hotbar takes the ~100 below it).</summary>
        const float ThrowPromptHeight = 116f;
        /// <summary>
        /// The win confetti's size (GameFx scale). At 0.6 it rose as a narrow column; at 1.8 its pieces were cards 40-80 px
        /// across on screen, a clump over the timer pill; at 0.8 it was a narrow column over the winner. At this it is
        /// paper-sized and spreads wider, from higher up (<see cref="WinConfettiHeight"/>), so it falls past the winner.
        /// </summary>
        const float WinConfettiScale = 1f;
        /// <summary>How high over the winner's feet it bursts (world units).</summary>
        const float WinConfettiHeight = 5f;
        /// <summary>
        /// The win confetti's colours: the house's gold (#D9B45A), ivory (#F2E8D0) and green (#3FBF7F). Tinting the shared
        /// rainbow (GameFeelParticles in the game framework, which every game shares) kept its green and pink, so the HUD
        /// gives its own copy of the effect these instead and the other games keep theirs.
        /// </summary>
        static readonly Color[] WinConfettiColors = {
            new(0.851f, 0.706f, 0.353f), new(0.949f, 0.91f, 0.816f), new(0.247f, 0.749f, 0.498f),
        };
        /// <summary>The disc the confetti is thrown up from (world units): at the shared 0.6 it rose as one column.</summary>
        const float WinConfettiSpreadRadius = 4f;
        /// <summary>Gravity on the pieces (the shared effect's is 0.5): lighter, so they flutter down past the winner.</summary>
        const float WinConfettiGravity = 0.3f;
        /// <summary>The results card is one name column wide: the row icon carries the role.</summary>
        const float ResultsCardWidth = 540f;
        const string StartScene = Root + "/murder_mystery_start.unity";
        /// <summary>The post-processing look the HUD applies in play (every map); the map previews are rendered under it too.</summary>
        internal const MoodPreset HudMood = MoodPreset.WarmIndoor;
        const string Sounds = "Assets/Universes/UniverseData/classic_horror/Flooded_Grounds/Content/Sounds/";
        const string OwnSounds = Root + "/Audio/";
        // Sixth Sense ping: a low chapel bell from the horror game's sounds.
        const string SenseSound = "Assets/Universes/UniverseData/classic_horror/Audio/chapel-bell-1.ogg";


        [MenuItem("Ryan/Murder Mystery/Rebuild HUD and Knife")]
        public static void BuildAll() {
            EnsureFolders();
            Material[] knifeSkins = BuildKnifeSkins();
            GameObject thrownKnife = BuildThrownKnife();
            GameObject gunGlow = BuildGunGlow();
            Material droppedGunMaterial = BuildDroppedGunMaterial();
            BuildCoin();
            BuildHud(thrownKnife, knifeSkins, gunGlow, droppedGunMaterial);
            AddHudToStartScene();
            AssetDatabase.SaveAssets();
        }

        // ---------- atmosphere ----------

        // A lamp-lit house at night rather than grey concrete under white light. Two hues: cool moonlight
        // (the directional "Global Visibility Fill", the ambient and the fog) for the shadows, and warm
        // tungsten from standing lamps spread through the rooms, so a warm source is in view from anywhere
        // in the house, with a pool of light around each and darker gaps between. The room fills stay a
        // dim, nearly white bounce with a short range, so they lift the corners without washing the pools out.
        // The post-processing look (MoodPreset.WarmIndoor; Night was tried and crushed the rooms to black) is
        // applied at runtime by MM_ClientHUD; judge all of this in Play mode. Values were tuned by eye in Play
        // mode from the camera spots in the README.
        //
        // Rendering limits (StarterAssetsURPAsset, the pipeline every game uses): Forward, 8 additional lights
        // per object and no additional-light shadows. So point lights cast no shadows (they are set to None
        // rather than claiming soft shadows that never render), the fill nearest each lamp is switched off
        // so a room does not stack lights on one floor mesh, and the only shadows come from the moonlight.
        // The fog was a near-black blue (#0B0D12) at 0.011: over the mansion's tall halls (3x scale) it swallowed
        // everything past a room, ceilings first, so the lamps hung under a black lid and the walls went blue-grey. It is
        // now a dark warm brown, and thinner, so the far end of a hall dims into the house rather than into night.
        static readonly Color FogColor = new(0.14f, 0.115f, 0.095f);
        const float FogDensity = 0.006f;
        // The ground term keeps the darkest walls a deep blue rather than black (black walls showed the
        // renderer's banding as blotches). The ambient is the only light most of a wall gets: the map's walls
        // and floors are a few huge meshes, and URP gives each object only its 8 most important lights, so a
        // wall far from those reads black (it looked like a hole in the house) unless the ambient lifts it.
        // Warm, not moonlit: a blue sky term (0.38, 0.42, 0.54) beat the taupe plaster, so the walls between lamps read
        // #393E53. Now a dusky mauve from above (the hue of #2A2430), lamp-brown at the horizon (#3A3028) and a warm ground
        // term, which is what lights the ceilings (they face down), so they read as plaster, not a void. Under the HUD's ACES
        // grade the halls between lamps still read murky (lit plaster #23150D, ceilings #030000), so the level and ground
        // terms (walls and ceilings) are lifted by about a third more; the lamp pools still stand out. Away from a lamp the
        // ceilings still read #0D0300-#1A0801 and the walls #2E1607 (targets #2A1C14 and #5A4636), so every term is lifted
        // about a quarter again and the sky term is warm too (its mauve tinted the ceilings' bounce); Light Mansion's up fills
        // over each lamp group do the rest.
        static readonly Color AmbientSky = new(0.5f, 0.42f, 0.38f);
        static readonly Color AmbientEquator = new(0.7f, 0.57f, 0.45f);
        static readonly Color AmbientGround = new(0.66f, 0.54f, 0.42f);
        static readonly Color TungstenLight = new(1f, 0.74f, 0.45f);
        // The fills are a bounce, not a source: almost white, so characters keep their own colours.
        static readonly Color FillLight = new(1f, 0.93f, 0.84f);
        const string FillLightPrefix = "Warm Fill";
        const string CeilingLightPrefix = "Ceiling Light";
        // Room lights authored in map-local coordinates. An earlier pass gave their containers a transform
        // that cancelled the Map's offset and scale, which parked every one of them near the world origin,
        // far outside the house; ApplyAtmosphere puts them back in the rooms.
        static readonly string[] RoomLightContainers = { "Dense Warm Fill Lights", "Additional Warm Lights" };
        // About one room across (the map is 3x scale, so a 4 m plan room is 12 m): the pools stay separate.
        const float RoomFillRange = 13f;
        const float RoomFillIntensity = 24f;
        // A fill this close to a wall paints a hard-edged disc on it; it is dimmed in proportion instead.
        const float FillWallClearance = 3f;
        // A fill right against a wall keeps this much of its intensity.
        const float MinWallFillFactor = 0.25f;
        // The ceiling lights were 80 / 50 m, one per room, flooding it; now a soft top light.
        const float CeilingLightRange = 24f;
        const float CeilingLightIntensity = 18f;
        const string VisibilityFillName = "Global Visibility Fill";
        // Moonlight: the one light that can cast shadows here (the main light). Past the shadow distance it reaches
        // indoor walls too, so it is a pale silver rather than blue, and softer than the hotel's open-air moon.
        static readonly Color VisibilityFillColor = new(0.76f, 0.78f, 0.88f);
        const float VisibilityFillIntensity = 0.55f;

        // Standing lamps, placed from the room lights: each ceiling light and room fill marks a spot inside
        // a room, and a lamp goes against the nearest wall there unless another lamp is already close.
        const string LampModelPath = "Assets/ThirdParty/KayKit/FurnitureBits/Models/lamp_standing.fbx";
        const string FurnitureModels = "Assets/ThirdParty/KayKit/FurnitureBits/Models/";
        const string LampPrefabPath = Root + "/Prefabs/MM_StandingLamp.prefab";
        /// <summary>The corner groups are saved one prefab per variant (<see cref="CornerVariants"/>), named with this and the variant's name.</summary>
        const string LampCornerPrefabPrefix = Root + "/Prefabs/MM_LampCorner_";
        /// <summary>The single corner prefab every lamp used to share (the same armchair, cabinet and oval rug each time): removed.</summary>
        const string LegacyLampCornerPrefabPath = Root + "/Prefabs/MM_LampCorner.prefab";
        const string LampGlowMaterialPath = Root + "/Materials/MM_LampGlow.mat";
        const string LampsRoot = "MM_Lamps";
        // The model is 2.5 m tall; the robots are 5.6 m, so furniture at 2.2x is in proportion.
        const float FurnitureScale = 2.2f;
        // The bulb sits inside the shade, near the top of the 2.5 m model (model units).
        const float LampBulbHeight = 2.15f;
        // At 90 the armchair, the rug and anyone beside the lamp clipped to flat yellow-white under the
        // WarmIndoor grade; at this intensity they keep their own colour and shading 2-3 m from the bulb.
        const float LampLightRange = 24f;
        const float LampLightIntensity = 50f;
        // A thin pole and base: characters walk round the lamp, not through it (metres, after scaling).
        const float LampColliderRadius = 0.55f;
        // The shade glows: emission is the model's own palette texture tinted tungsten, so the light shade
        // glows and the dark pole barely at all. At 3.5 the shades clipped to pure white under the grade (and with the
        // bulb inside them, and the nearby fills lighting the shade's cream albedo too, they still read #FBF3E3 at 1.2);
        // at this they stay under the grade's bloom threshold and hold a warm parchment, about #F0DEB8, still the
        // brightest thing in the room.
        const float LampGlowStrength = 0.6f;
        // Lamps stand this far from the wall they are put against, and look for one within this distance.
        const float LampWallGap = 2.5f;
        const float LampWallSearch = 60f;
        const float LampFloorSearch = 80f;
        // The wall is looked for in this many directions, from this fraction of the lamp's height.
        const int WallProbeDirections = 8;
        // A lamp's wall is at least this wide (metres): a pillar or a post in a hall does not count, so a lamp
        // does not end up in the middle of the floor next to one.
        const float LampWallMinWidth = 4f;
        const float WallProbeHeightFraction = 0.5f;
        // No two lamps on the same storey closer than this (metres), so each keeps its own pool.
        const float LampSpacing = 15f;
        // Lamps further apart in height than this are on different storeys.
        const float StoreyHeight = 6f;
        // The room fill nearest a new lamp, if this close, is switched off: the lamp replaces it.
        const float FillReplaceRadius = 10f;
        // Corner group: furniture either side of the lamp (CornerVariants), placed only where this box (lamp at
        // the origin, wall behind along -Z) is clear: the group itself plus about 5 m of floor in front of it, so
        // a group never narrows a corridor or a doorway.
        static readonly Vector3 CornerFootprintCentre = new(0f, 1.8f, 2f);
        static readonly Vector3 CornerFootprintHalfSize = new(4.6f, 1.4f, 4.5f);
        /// <summary>No corner variant is used again within this distance (world units, same storey), so two groups in one hall never match.</summary>
        const float CornerRepeatDistance = 45f;
        // Walkable spots with no room light above them (world positions, a little above the floor) and how far
        // from the wall that lamp stands: the landing at the top of the Secret Room stairs, whose room behind is
        // not built and has no lights, and the 30 m ramp corridor between Workshop 1 and the room south of it
        // (far end and middle; Lamp 01 stands at its north end). The corridor is 5 m wide, so its lamps stand
        // close to the side wall and come without the corner group.
        static readonly (Vector3 position, float wallGap)[] ExtraLampAnchors = {
            (new(969.5f, 43f, 1124f), LampWallGap),
            (new(959.2f, 30f, 924.5f), CorridorLampWallGap),
            (new(959.2f, 27.5f, 939.5f), CorridorLampWallGap),
        };
        const float CorridorLampWallGap = 1f;
        // After moving towards the wall there must be floor under the lamp within this height of the anchor's floor.
        const float MaxFloorStep = 1f;
        // Rooms the map has no light in at all: a room fill there (world position, range, intensity). The Secret
        // Room round the stair landing is a 27 x 14 m shaft, 30 m tall; without it its walls were black behind the
        // landing lamp. Its walls are part of one mesh that spans the house, which gets only 8 lights of its own,
        // so this fill is marked Important (picked before the others for that mesh).
        static readonly (Vector3 position, float range, float intensity)[] ExtraFills = { (new(966f, 38f, 1123f), 28f, 30f) };

        // Backdrop panels where the map shows the void: faces the map has only from the other side, so from a
        // playable spot the camera looks through them at nothing. The step down at the north end of the Lower
        // Hall (z 1192, 3 m high) is seen from behind from the lower floor and from the hall camera. Each is a
        // quad facing +Z after its yaw, in the map's own Cement2 look (MM_Backdrop.mat), with no collider (the
        // map's own collider is there).
        const string BackdropRoot = "MM_Backdrop";
        const string BackdropMaterialPath = Root + "/Materials/MM_Backdrop.mat";
        const string MapModelPath = Root + "/map1/Map.fbx";
        const string BackdropSourceMaterial = "Cement2";
        // Metres of wall per repeat of the Cement2 texture.
        const float BackdropTextureMetres = 3f;
        static readonly (Vector3 centre, Vector2 size, float yaw)[] BackdropPanels = {
            (new(1000.5f, 18.5f, 1192.2f), new(52f, 3.2f), 0f),
        };

        [MenuItem("Ryan/Murder Mystery/Apply Atmosphere")]
        public static void ApplyAtmosphere() {
            EnsureFolders();
            GameObject lampPrefab = BuildLampPrefab();
            GameObject[] cornerPrefabs = CornerVariants.Select(variant => BuildLampCornerPrefab(lampPrefab, variant)).ToArray();
            EditInStartScene(scene => {
                MM_MapWiring.ApplySharedNight();
                // The mansion's night travels with its root (MM_MapSite), since another map may be shown first.
                Transform mansion = MM_MapWiring.MansionRoot(scene);
                MM_MapSite site = mansion.GetComponent<MM_MapSite>();
                Undo.RecordObject(site, "Murder mystery mansion night");
                site.fogColor = FogColor;
                site.fogDensity = FogDensity;
                site.ambientSky = AmbientSky;
                site.ambientEquator = AmbientEquator;
                site.ambientGround = AmbientGround;
                site.moonColor = VisibilityFillColor;
                site.moonIntensity = VisibilityFillIntensity;
                bool mansionShown = mansion.gameObject.activeSelf;
                if (!mansionShown)
                    mansion.gameObject.SetActive(true);
                site.ApplyNight();
                Physics.SyncTransforms();
                PhysicsScene physics = scene.GetPhysicsScene();
                List<Light> fills = new();
                List<Light> ceilingLights = new();
                foreach (GameObject rootObject in scene.GetRootGameObjects()) {
                    foreach (Transform container in rootObject.GetComponentsInChildren<Transform>(true)) {
                        if (System.Array.IndexOf(RoomLightContainers, container.name) < 0)
                            continue;
                        Undo.RecordObject(container, "Move murder mystery room lights");
                        container.localPosition = Vector3.zero;
                        container.localRotation = Quaternion.identity;
                        container.localScale = Vector3.one;
                        fills.AddRange(container.GetComponentsInChildren<Light>(true));
                    }
                    foreach (Light light in rootObject.GetComponentsInChildren<Light>(true)) {
                        string name = light.gameObject.name;
                        if (name == VisibilityFillName) {
                            Undo.RecordObject(light, "Murder mystery moonlight");
                            light.color = VisibilityFillColor;
                            light.intensity = VisibilityFillIntensity;
                            // The main light is the one that can cast shadows: characters and lamps get one.
                            light.shadows = LightShadows.Soft;
                        } else if (name.StartsWith(CeilingLightPrefix)) {
                            Undo.RecordObject(light, "Murder mystery ceiling lights");
                            light.color = FillLight;
                            light.range = CeilingLightRange;
                            light.intensity = CeilingLightIntensity;
                            // Additional lights cannot cast shadows in this pipeline (see above).
                            light.shadows = LightShadows.None;
                            ceilingLights.Add(light);
                        }
                    }
                }
                Physics.SyncTransforms();
                foreach (Light fill in fills) {
                    Undo.RecordObject(fill, "Murder mystery room fills");
                    fill.enabled = true;
                    fill.range = RoomFillRange;
                    float clearance = NearestWall(physics, fill.transform.position, FillWallClearance, 0f, out _);
                    fill.intensity = RoomFillIntensity * Mathf.Lerp(MinWallFillFactor, 1f, clearance / FillWallClearance);
                    fill.color = FillLight;
                    fill.shadows = LightShadows.None;
                }
                List<Transform> lamps = PlaceLamps(mansion, physics, lampPrefab, cornerPrefabs, ceilingLights, fills);
                ReplaceNearestFills(lamps, fills);
                AddExtraFills(mansion.Find(LampsRoot));
                PlaceBackdrop(mansion);
                Debug.Log($"[MM] Atmosphere: {lamps.Count} lamps, {fills.Count(f => !f.enabled)} of {fills.Count} room fills replaced by a lamp.");
                if (!mansionShown)
                    mansion.gameObject.SetActive(false);
                return true;
            });
            // The scene's lamps were the last users of the old shared corner.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyLampCornerPrefabPath) != null)
                AssetDatabase.DeleteAsset(LegacyLampCornerPrefabPath);
        }

        /// <summary>The standing lamp: KayKit model with a glowing shade, its tungsten bulb and a thin collider.</summary>
        static GameObject BuildLampPrefab() {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(LampModelPath);
            if (model == null)
                throw new System.InvalidOperationException("Missing lamp model: " + LampModelPath);
            Material glow = BuildLampGlowMaterial(model.GetComponentInChildren<MeshRenderer>().sharedMaterial);

            GameObject root = new("MM_StandingLamp");
            try {
                GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                body.name = "Model";
                body.transform.localScale = Vector3.one * FurnitureScale;
                foreach (MeshRenderer renderer in body.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = glow;

                GameObject bulb = new("Bulb");
                bulb.transform.SetParent(root.transform, false);
                bulb.transform.localPosition = Vector3.up * (LampBulbHeight * FurnitureScale);
                Light light = bulb.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = TungstenLight;
                light.range = LampLightRange;
                light.intensity = LampLightIntensity;
                light.shadows = LightShadows.None;

                float height = LampBulbHeight * FurnitureScale;
                CapsuleCollider pole = root.AddComponent<CapsuleCollider>();
                pole.radius = LampColliderRadius;
                pole.height = height;
                pole.center = Vector3.up * (height * 0.5f);
                AddObstacle(root, pole.center, new Vector3(LampColliderRadius * 2f, height, LampColliderRadius * 2f), NavMeshObstacleShape.Capsule);
                return PrefabUtility.SaveAsPrefabAsset(root, LampPrefabPath);
            } finally {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// The shade's material: the model's palette texture as the emission map, tinted tungsten. URP's
        /// material validation turns _EMISSION off again (on import, in Play, on Editor stop) for a material
        /// without an emissive GI flag, so the flag is what keeps the glow; MM_LampGlowTests checks the asset.
        /// </summary>
        static Material BuildLampGlowMaterial(Material source) {
            Material glow = AssetDatabase.LoadAssetAtPath<Material>(LampGlowMaterialPath);
            if (glow == null) {
                glow = new Material(source);
                AssetDatabase.CreateAsset(glow, LampGlowMaterialPath);
            } else {
                glow.CopyPropertiesFromMaterial(source);
            }
            glow.SetTexture("_EmissionMap", source.mainTexture);
            glow.SetColor("_EmissionColor", TungstenLight * LampGlowStrength);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            glow.SetKeyword(new UnityEngine.Rendering.LocalKeyword(glow.shader, "_EMISSION"), true);
            EditorUtility.SetDirty(glow);
            AssetDatabase.SaveAssetIfDirty(glow);
            return glow;
        }

        /// <summary>One piece of the corner group: KayKit model name, position next to the lamp (local +Z faces into
        /// the room, the wall is LampWallGap behind the lamp), yaw in degrees, and whether it gets a collider.</summary>
        readonly struct CornerPiece {
            public readonly string model;
            public readonly Vector3 position;
            public readonly float yaw;
            public readonly bool solid;
            public CornerPiece(string model, Vector3 position, float yaw, bool solid) {
                this.model = model; this.position = position; this.yaw = yaw; this.solid = solid;
            }
        }

        /// <summary>
        /// Something small stood on one of a corner's pieces (books, a picture frame): KayKit model name, which piece
        /// (index into its variant's pieces) it stands on, where across that piece's top (a share of its width from the
        /// middle, right is +) and its yaw. No collider: its host's covers it.
        /// </summary>
        readonly struct CornerTop {
            public readonly string model;
            public readonly int host;
            public readonly float across, yaw;
            public CornerTop(string model, int host, float across, float yaw) { this.model = model; this.host = host; this.across = across; this.yaw = yaw; }
        }

        /// <summary>One way to furnish a lamp's corner: its name (and prefab's), its pieces and what stands on them.</summary>
        readonly struct CornerVariant {
            public readonly string name;
            public readonly CornerPiece[] pieces;
            public readonly CornerTop[] tops;
            public CornerVariant(string name, CornerPiece[] pieces, params CornerTop[] tops) { this.name = name; this.pieces = pieces; this.tops = tops; }
        }

        // Each variant keeps the wall (LampWallGap behind the lamp) at its back and stays inside the corner footprint.
        // No rug: KayKit's flat yellow ovals read as yoga mats on the stone. No decorated cabinet: KayKit dresses those
        // with a potted cactus, which reads wrong in a house; the plain ones carry books and a frame instead. Light
        // Mansion reads the pieces' names to keep its own groups from matching a corner nearby (MM_MansionLighting.TryFamilyOf).
        static readonly CornerVariant[] CornerVariants = {
            // An armchair to the lamp's right, turned a little towards the room; a cabinet to its left, back to the wall,
            // with books and a standing photograph on it.
            new("Lounge", new[] {
                    new CornerPiece("armchair_pillows", new Vector3(2.7f, 0f, -0.6f), -25f, true),
                    new CornerPiece("cabinet_medium", new Vector3(-2.9f, 0f, -1.4f), 0f, true),
                },
                new CornerTop("book_set", 1, -0.22f, 0f), new CornerTop("pictureframe_standing_A", 1, 0.25f, -12f)),
            // A plain armchair to the lamp's left and a side table to its right, a book left on it.
            new("Reading", new[] {
                    new CornerPiece("armchair", new Vector3(-2.7f, 0f, -0.7f), 20f, true),
                    new CornerPiece("table_small", new Vector3(2.3f, 0f, -1.3f), 8f, true),
                },
                new CornerTop("book_single", 1, 0f, 30f)),
            // A low cabinet with a wooden chair beside it, as if someone writes letters there: books stacked on it.
            new("Writing", new[] {
                    new CornerPiece("cabinet_small", new Vector3(2.4f, 0f, -1.4f), 0f, true),
                    new CornerPiece("chair_A_wood", new Vector3(-2.4f, 0f, -1.2f), 15f, true),
                },
                new CornerTop("book_set", 0, 0f, 6f)),
        };

        /// <summary>A lamp with one variant's furniture round it: a lived-in corner of a room.</summary>
        static GameObject BuildLampCornerPrefab(GameObject lampPrefab, CornerVariant variant) {
            GameObject root = new($"MM_LampCorner_{variant.name}");
            try {
                PrefabUtility.InstantiatePrefab(lampPrefab, root.transform);
                Transform[] pieces = variant.pieces.Select(piece => AddFurniture(root.transform, piece.model, piece.position, piece.yaw, piece.solid)).ToArray();
                foreach (CornerTop top in variant.tops) {
                    // On the host's top, across its width (KayKit's small pieces stand on their origin).
                    Bounds host = Hotel.MM_HotelBuilder.LocalBounds(pieces[top.host], root.transform);
                    AddFurniture(root.transform, top.model, new Vector3(host.center.x + top.across * host.size.x, host.max.y, host.center.z), top.yaw, false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, LampCornerPrefabPrefix + variant.name + ".prefab");
            } finally {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// The corner variant for a lamp at <paramref name="spot"/>: the next in turn after the last one placed, stepping
        /// past any variant already used within <see cref="CornerRepeatDistance"/> on the same storey (or, when every
        /// one is, the one used furthest away).
        /// </summary>
        static int PickCorner(Vector3 spot, List<(Vector3 at, int variant)> placed) {
            int start = placed.Count % CornerVariants.Length, best = start;
            float bestDistance = -1f;
            for (int k = 0; k < CornerVariants.Length; k++) {
                int variant = (start + k) % CornerVariants.Length;
                float nearest = float.MaxValue;
                foreach (var (at, used) in placed)
                    if (used == variant && SameStorey(at, spot))
                        nearest = Mathf.Min(nearest, HorizontalDistance(at, spot));
                if (nearest >= CornerRepeatDistance)
                    return variant;
                if (nearest > bestDistance) {
                    bestDistance = nearest;
                    best = variant;
                }
            }
            return best;
        }

        static Transform AddFurniture(Transform parent, string model, Vector3 position, float yaw, bool solid) {
            string path = FurnitureModels + model + ".fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
                throw new System.InvalidOperationException("Missing furniture model: " + path);
            GameObject piece = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            piece.name = model;
            piece.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            piece.transform.localScale = Vector3.one * FurnitureScale;
            // The pack's royal-blue cushions read teal in the warm house: warmed to cream, as the hotel's and Light Mansion's are.
            if (Hotel.MM_HotelUpholstery.NeedsWarming(model))
                foreach (MeshRenderer renderer in piece.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = Hotel.MM_HotelUpholstery.Warmed(Hotel.MM_HotelAssets.MaterialFolder, renderer.sharedMaterial);
            if (!solid)
                return piece.transform;
            // A box round the model (its own axes), so nobody walks through the furniture.
            Bounds bounds = new();
            bool first = true;
            foreach (MeshFilter filter in piece.GetComponentsInChildren<MeshFilter>()) {
                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 toPiece = piece.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 corner in Corners(mesh)) {
                    Vector3 local = toPiece.MultiplyPoint3x4(corner);
                    if (first) { bounds = new Bounds(local, Vector3.zero); first = false; }
                    else bounds.Encapsulate(local);
                }
            }
            BoxCollider box = piece.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            AddObstacle(piece, bounds.center, bounds.size, NavMeshObstacleShape.Box);
            return piece.transform;
        }

        static IEnumerable<Vector3> Corners(Bounds b) {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        /// <summary>
        /// NPCs steer round the furniture: an avoidance obstacle the size of its collider. Not carving: a hole
        /// cut in the NavMesh at runtime can split it (a corner in a passage cut the Control Room off).
        /// </summary>
        static void AddObstacle(GameObject target, Vector3 centre, Vector3 size, NavMeshObstacleShape shape) {
            NavMeshObstacle obstacle = target.AddComponent<NavMeshObstacle>();
            obstacle.shape = shape;
            obstacle.center = centre;
            obstacle.size = size;
            if (shape == NavMeshObstacleShape.Capsule) {
                obstacle.radius = size.x * 0.5f;
                obstacle.height = size.y;
            }
            obstacle.carving = false;
        }

        /// <summary>
        /// Lamps from the room lights, ceiling lights first: straight down to the floor (from the nearest fill
        /// when a ceiling light has none under it), then against the nearest wall, so a lamp stands at the edge
        /// of the room rather than in the walkway. Skips spots too close to a lamp already placed. Where there
        /// is room, the lamp comes with its corner furniture. Re-running replaces the set.
        /// </summary>
        static List<Transform> PlaceLamps(Transform mansion, PhysicsScene physics, GameObject lampPrefab,
            GameObject[] cornerPrefabs, List<Light> ceilingLights, List<Light> fills) {
            Transform oldLamps = mansion.Find(LampsRoot);
            if (oldLamps != null)
                Undo.DestroyObjectImmediate(oldLamps.gameObject);
            GameObject lampsRoot = new(LampsRoot);
            lampsRoot.transform.SetParent(mansion, false);
            Physics.SyncTransforms();

            List<Transform> lamps = new();
            Collider[] footprintHits = new Collider[1];
            var corners = new List<(Vector3 at, int variant)>();
            var anchors = ceilingLights.Concat(fills).Select(l => (name: l.name, position: l.transform.position, wallGap: LampWallGap, context: (Object)l))
                .Concat(ExtraLampAnchors.Select(a => (name: $"Anchor {a.position}", a.position, a.wallGap, context: (Object)null)));
            int skipped = 0;
            foreach (var anchor in anchors) {
                Vector3 from = anchor.position;
                if (!physics.Raycast(from, Vector3.down, out RaycastHit floor, LampFloorSearch)) {
                    Light nearestFill = fills.OrderBy(f => (f.transform.position - from).sqrMagnitude).FirstOrDefault();
                    if (nearestFill == null || !physics.Raycast(nearestFill.transform.position, Vector3.down, out floor, LampFloorSearch)) {
                        Debug.LogWarning($"[MM] No floor under {anchor.name} or its nearest fill; no lamp there.", anchor.context);
                        continue;
                    }
                }
                float probeHeight = LampBulbHeight * FurnitureScale * WallProbeHeightFraction;
                // Closer than the lamp gap is the lamp's own spot against a pillar or doorframe: not a wall to use.
                float wallDistance = NearestWall(physics, floor.point + Vector3.up * probeHeight, LampWallSearch, anchor.wallGap, out Vector3 towardWall, LampWallMinWidth);
                Vector3 spot = floor.point + towardWall * (wallDistance - anchor.wallGap);
                // No wall in reach with floor under the lamp (a hall centre, a stair): a lamp there would stand in
                // the walkway, so there is none; the neighbouring lamps and the room's own lights cover the spot.
                // Moving to the wall must not walk the lamp off a landing or onto a step.
                if (towardWall == Vector3.zero || !physics.Raycast(spot + Vector3.up * MaxFloorStep, Vector3.down, 2f * MaxFloorStep)) {
                    Debug.Log($"[MM] No wall with floor in reach of {anchor.name}; no lamp there.", anchor.context);
                    skipped++;
                    continue;
                }
                if (lamps.Any(l => SameStorey(l.position, spot) && HorizontalDistance(l.position, spot) < LampSpacing))
                    continue;

                Quaternion facing = Quaternion.LookRotation(-towardWall);
                bool roomForCorner = anchor.wallGap >= LampWallGap
                    && physics.OverlapBox(spot + facing * CornerFootprintCentre, CornerFootprintHalfSize, footprintHits, facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) == 0;
                int variant = roomForCorner ? PickCorner(spot, corners) : -1;
                GameObject lamp = (GameObject)PrefabUtility.InstantiatePrefab(roomForCorner ? cornerPrefabs[variant] : lampPrefab, lampsRoot.transform);
                lamp.name = roomForCorner ? $"Lamp {lamps.Count + 1:00} ({CornerVariants[variant].name}) - {anchor.name}" : $"Lamp {lamps.Count + 1:00} - {anchor.name}";
                lamp.transform.SetPositionAndRotation(spot, facing);
                lamps.Add(lamp.transform);
                if (roomForCorner)
                    corners.Add((spot, variant));
                // Later footprint checks see this group.
                Physics.SyncTransforms();
            }
            Undo.RegisterCreatedObjectUndo(lampsRoot, "Place murder mystery lamps");
            Debug.Log($"[MM] {lamps.Count} lamps placed, {corners.Count} with corner furniture; {skipped} spots without a wall skipped.");
            return lamps;
        }

        static void AddExtraFills(Transform lampsRoot) {
            foreach (var extra in ExtraFills) {
                GameObject fill = new($"Extra Fill {extra.position}");
                fill.transform.SetParent(lampsRoot, false);
                fill.transform.position = extra.position;
                Light light = fill.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = FillLight;
                light.range = extra.range;
                light.intensity = extra.intensity;
                light.renderMode = LightRenderMode.ForcePixel;
                light.shadows = LightShadows.None;
            }
        }

        static void PlaceBackdrop(Transform mansion) {
            Transform oldBackdrop = mansion.Find(BackdropRoot);
            if (oldBackdrop != null)
                Undo.DestroyObjectImmediate(oldBackdrop.gameObject);
            GameObject root = new(BackdropRoot);
            root.transform.SetParent(mansion, false);
            Material material = BuildBackdropMaterial();
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            foreach (var panel in BackdropPanels) {
                GameObject piece = new($"Backdrop {panel.centre}");
                piece.transform.SetParent(root.transform, false);
                // The built-in quad faces -Z; turn it round so it faces +Z before the panel's own yaw.
                piece.transform.SetPositionAndRotation(panel.centre, Quaternion.Euler(0f, panel.yaw + 180f, 0f));
                piece.transform.localScale = new Vector3(panel.size.x, panel.size.y, 1f);
                piece.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Undo.RegisterCreatedObjectUndo(root, "Murder mystery backdrop");
        }

        /// <summary>The map's Cement2 wall material, tiled for the first backdrop panel (there is one; a panel of
        /// another size would want its own material).</summary>
        /// <summary>
        /// The name tags' material for <paramref name="font"/>: its outline plus a soft dark underlay, so a white name
        /// still reads over a lit window or lamp. Saved as an asset so the HUD prefab can reference it.
        /// </summary>
        static Material BuildNameTagMaterial(TMP_FontAsset font, float outlineWidth, Color outlineColor) {
            if (font == null)
                return null;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(NameTagMaterialPath);
            if (material == null) {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, NameTagMaterialPath);
            } else {
                material.shader = font.material.shader;
                material.CopyPropertiesFromMaterial(font.material);
            }
            material.shaderKeywords = font.material.shaderKeywords;
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            material.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
            // The outline eats into the face; dilating keeps thin letters from turning into smudges.
            material.SetFloat(ShaderUtilities.ID_FaceDilate, outlineWidth * 0.8f);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, NameTagUnderlay);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, NameTagUnderlayDilate);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, NameTagUnderlaySoftness);
            ShaderUtilities.UpdateShaderRatios(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material BuildBackdropMaterial() {
            Material source = AssetDatabase.LoadAllAssetsAtPath(MapModelPath).OfType<Material>().FirstOrDefault(m => m.name == BackdropSourceMaterial);
            if (source == null)
                throw new System.InvalidOperationException($"Missing material {BackdropSourceMaterial} in {MapModelPath}");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(BackdropMaterialPath);
            if (material == null) {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, BackdropMaterialPath);
            } else {
                material.CopyPropertiesFromMaterial(source);
            }
            Vector2 size = BackdropPanels[0].size;
            material.SetTextureScale("_BaseMap", size / BackdropTextureMetres);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        /// <summary>Switches off the room fill nearest each lamp, so the lamp is that spot's light instead of another one on top.</summary>
        static void ReplaceNearestFills(List<Transform> lamps, List<Light> fills) {
            foreach (Transform lamp in lamps) {
                Vector3 bulb = lamp.position + Vector3.up * (LampBulbHeight * FurnitureScale);
                Light nearest = fills.Where(f => f.enabled)
                    .OrderBy(f => (f.transform.position - bulb).sqrMagnitude)
                    .FirstOrDefault();
                if (nearest != null && (nearest.transform.position - bulb).sqrMagnitude <= FillReplaceRadius * FillReplaceRadius)
                    nearest.enabled = false;
            }
        }

        /// <summary>
        /// Distance to the nearest wall around <paramref name="from"/> (at most <paramref name="search"/>), and its
        /// direction (zero if none). Hits closer than <paramref name="ignoreCloserThan"/> are skipped, and with
        /// <paramref name="minWidth"/> so is anything narrower than that (two rays that far apart, either side of
        /// the first, must hit it at about the same distance).
        /// </summary>
        static float NearestWall(PhysicsScene physics, Vector3 from, float search, float ignoreCloserThan, out Vector3 direction, float minWidth = 0f) {
            float nearest = search;
            direction = Vector3.zero;
            for (int i = 0; i < WallProbeDirections; i++) {
                Vector3 probe = Quaternion.Euler(0f, i * 360f / WallProbeDirections, 0f) * Vector3.forward;
                if (physics.Raycast(from, probe, out RaycastHit wall, nearest) && wall.distance > ignoreCloserThan
                    && (minWidth <= 0f || IsWide(physics, from, probe, wall.distance, minWidth))) {
                    nearest = wall.distance;
                    direction = probe;
                }
            }
            return nearest;
        }

        static bool IsWide(PhysicsScene physics, Vector3 from, Vector3 probe, float distance, float width) {
            Vector3 side = Vector3.Cross(Vector3.up, probe) * (width * 0.5f);
            float tolerance = width * 0.5f;
            return physics.Raycast(from + side, probe, out RaycastHit right, distance + tolerance) && Mathf.Abs(right.distance - distance) <= tolerance
                && physics.Raycast(from - side, probe, out RaycastHit left, distance + tolerance) && Mathf.Abs(left.distance - distance) <= tolerance;
        }

        static bool SameStorey(Vector3 a, Vector3 b) => Mathf.Abs(a.y - b.y) < StoreyHeight;

        static float HorizontalDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>Runs <paramref name="edit"/> on the start scene (opening it if needed) and saves it when the edit says so.</summary>
        internal static void EditInStartScene(System.Func<UnityEngine.SceneManagement.Scene, bool> edit) {
            var scene = EditorSceneManager.GetSceneByPath(StartScene);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(StartScene, OpenSceneMode.Additive);
            var previousActive = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            try {
                // RenderSettings belong to the active scene.
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                if (edit(scene)) {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            } finally {
                if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene)
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previousActive);
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void EnsureFolders() {
            foreach (string folder in new[] { "Prefabs", "Materials" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + folder))
                    AssetDatabase.CreateFolder(Root, folder);
            if (!AssetDatabase.IsValidFolder(KnifeSkinFolder))
                AssetDatabase.CreateFolder(Root + "/Materials", "KnifeSkins");
        }

        // ---------- knife skins ----------

        /// <summary>
        /// One material per <see cref="MM_KnifeSkins"/> entry (index 0 is the plain knife's own material). A skin
        /// tints the knife a little and makes only the blade glow in its colour, through a mask of the blade
        /// made from the knife's texture.
        /// </summary>
        static Material[] BuildKnifeSkins() {
            Material plain = AssetDatabase.LoadAssetAtPath<Material>(KnifeMaterialPath);
            if (plain == null)
                throw new System.InvalidOperationException("Missing knife material: " + KnifeMaterialPath);
            Texture2D mask = BuildBladeMask();
            Material[] materials = new Material[MM_KnifeSkins.All.Length];
            materials[0] = plain;
            for (int i = 1; i < materials.Length; i++) {
                MM_KnifeSkins.Skin skin = MM_KnifeSkins.All[i];
                string path = $"{KnifeSkinFolder}/MM_KnifeSkin_{skin.name}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) {
                    material = new Material(plain);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.CopyPropertiesFromMaterial(plain);
                material.name = "MM_KnifeSkin_" + skin.name;
                material.SetColor("_BaseColor", Color.Lerp(Color.white, skin.tint, SkinBaseTint));
                material.EnableKeyword("_EMISSION");
                // URP's material validation strips _EMISSION from a material whose GI flags say it does not emit.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetTexture("_EmissionMap", mask);
                material.SetColor("_EmissionColor", skin.tint.linear * (SkinBladeGlow + skin.glow * SkinGlowPerLevel));
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                materials[i] = material;
            }
            return materials;
        }

        /// <summary>White where the knife's texture is grey steel (the blade), black elsewhere (guard, grip).</summary>
        static Texture2D BuildBladeMask() {
            Texture2D albedo = new(2, 2);
            if (!albedo.LoadImage(File.ReadAllBytes(KnifeAlbedoPath)))
                throw new System.InvalidOperationException("Could not read the knife texture: " + KnifeAlbedoPath);
            try {
                Texture2D mask = new(BladeMaskSize, BladeMaskSize, TextureFormat.RGB24, false);
                Color[] pixels = new Color[BladeMaskSize * BladeMaskSize];
                for (int y = 0; y < BladeMaskSize; y++)
                    for (int x = 0; x < BladeMaskSize; x++) {
                        Color c = albedo.GetPixelBilinear((x + 0.5f) / BladeMaskSize, (y + 0.5f) / BladeMaskSize);
                        Color.RGBToHSV(c, out _, out float saturation, out float value);
                        pixels[y * BladeMaskSize + x] = saturation <= BladeMaxSaturation && value >= BladeMinValue ? Color.white : Color.black;
                    }
                mask.SetPixels(pixels);
                File.WriteAllBytes(BladeMaskPath, mask.EncodeToPNG());
                Object.DestroyImmediate(mask);
            } finally {
                Object.DestroyImmediate(albedo);
            }
            AssetDatabase.ImportAsset(BladeMaskPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BladeMaskPath);
        }

        // ---------- materials ----------

        /// <summary>
        /// A URP Lit material at <paramref name="path"/>, created from the knife's own Lit material so it carries
        /// URP's material version (a material made from the bare shader loses keywords such as _EMISSION when
        /// URP upgrades it on import). Every texture and keyword is cleared for the caller to set.
        /// </summary>
        static Material LitMaterial(string path, string name) {
            Material template = AssetDatabase.LoadAssetAtPath<Material>(KnifeMaterialPath);
            if (template == null)
                throw new System.InvalidOperationException("Missing knife material: " + KnifeMaterialPath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(template);
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(template);
            material.name = name;
            foreach (string texture in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" })
                if (material.HasProperty(texture))
                    material.SetTexture(texture, null);
            material.shaderKeywords = System.Array.Empty<string>();
            // URP's material validation strips _EMISSION from a material whose GI flags say it does not emit.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return material;
        }

        static void Emissive(Material material, Color emission, Texture map = null) {
            material.EnableKeyword("_EMISSION");
            // URP's material validation strips _EMISSION from a material whose GI flags say it does not emit.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetTexture("_EmissionMap", map);
            material.SetColor("_EmissionColor", emission);
        }

        static void Save(Material material) {
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        /// <summary>The dropped gun's floor look (MM_ClientHUD swaps it onto the floating gun): bright sheriff blue.</summary>
        static Material BuildDroppedGunMaterial() {
            Material material = LitMaterial(DroppedGunMaterialPath, "MM_DroppedGun");
            Color blue = RoleColor(MM_Role.Sheriff);
            material.SetColor("_BaseColor", Color.Lerp(blue, Color.white, 0.35f));
            material.SetFloat("_Metallic", 0.4f);
            material.SetFloat("_Smoothness", 0.7f);
            Emissive(material, blue.linear * DroppedGunGlow);
            Save(material);
            return material;
        }

        // ---------- coin ----------

        /// <summary>
        /// The coin: a glowing gold body, an embossed star face on both sides (alpha-cut quads with their own
        /// glow, brighter than the body), thick enough to read edge-on, a slow spin added to the float animation,
        /// and a value of 1 so the gold counter, the bag and the "+1" agree.
        /// </summary>
        static void BuildCoin() {
            Material body = LitMaterial(CoinMaterialPath, "CoinGold");
            body.SetColor("_BaseColor", CoinGold);
            body.SetFloat("_Metallic", 0.55f);
            body.SetFloat("_Smoothness", 0.65f);
            Emissive(body, CoinGold.linear * CoinGlow);
            Save(body);

            Texture2D faceTexture = BuildCoinFaceTexture();
            Material face = LitMaterial(CoinFaceMaterialPath, "CoinFace");
            face.SetTexture("_BaseMap", faceTexture);
            face.SetColor("_BaseColor", Color.white);
            face.SetFloat("_Metallic", 0.5f);
            face.SetFloat("_Smoothness", 0.7f);
            face.SetFloat("_AlphaClip", 1f);
            face.SetFloat("_Cutoff", 0.5f);
            face.EnableKeyword("_ALPHATEST_ON");
            face.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            Emissive(face, Color.white * CoinFaceGlow, faceTexture);
            Save(face);

            AddCoinSpin();

            GameObject root = PrefabUtility.LoadPrefabContents(CoinPrefabPath);
            try {
                root.transform.localScale = Vector3.one * CoinScale;
                MeshRenderer renderer = root.GetComponentInChildren<MeshRenderer>();
                Transform model = renderer.transform;
                renderer.sharedMaterial = body;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                model.localScale = new Vector3(1f, 1f, CoinThickness);

                // The model is a cylinder along local z, 0.02 across: a face on each cap, just proud of it.
                Vector3 extents = model.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                // Unity's quad faces -z; the back one is turned round. Existing faces are updated in place so a
                // rebuild does not churn the prefab's object ids.
                SetCoinFace(model, "FaceFront", -extents.z * 1.04f, 0f, extents.x, face);
                SetCoinFace(model, "FaceBack", extents.z * 1.04f, 180f, extents.x, face);

                // CoinShared by name: the editor assembly does not reference the networking assemblies under it.
                MonoBehaviour coinBehaviour = root.GetComponentsInChildren<MonoBehaviour>().First(behaviour => behaviour.GetType().Name == "CoinShared");
                SerializedObject coin = new(coinBehaviour);
                coin.FindProperty("coinValue").ulongValue = CoinValue;
                coin.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, CoinPrefabPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void SetCoinFace(Transform model, string name, float z, float yaw, float radius, Material material) {
            Transform existing = model.Find(name);
            GameObject quad = existing != null ? existing.gameObject : new GameObject(name);
            quad.transform.SetParent(model, false);
            quad.transform.localPosition = new Vector3(0f, 0f, z);
            quad.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // The quad mesh is 1 across; the face fills the coin inside a thin outer edge.
            quad.transform.localScale = new Vector3(radius * 1.9f, radius * 1.9f, 1f);
            MeshFilter filter = quad.TryGetComponent(out MeshFilter oldFilter) ? oldFilter : quad.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer renderer = quad.TryGetComponent(out MeshRenderer oldRenderer) ? oldRenderer : quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// The coin's face, drawn in code (no third-party art): a raised rim and a five-pointed star in bright
        /// gold, each with a dark drop shadow so they read as embossed. Elsewhere it is cut away (alpha 0) and the
        /// coin's own gold shows through.
        /// </summary>
        static Texture2D BuildCoinFaceTexture() {
            const float RimOuter = 0.98f, RimInner = 0.84f, GrooveInner = 0.79f;
            const float StarOuter = 0.6f, StarInner = 0.25f;
            Vector2 shadow = new(0.045f, -0.045f);
            Texture2D texture = new(CoinFaceSize, CoinFaceSize, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[CoinFaceSize * CoinFaceSize];
            Color clear = new(CoinGold.r, CoinGold.g, CoinGold.b, 0f);
            for (int y = 0; y < CoinFaceSize; y++)
                for (int x = 0; x < CoinFaceSize; x++) {
                    // -1..1 across the face.
                    Vector2 p = new((x + 0.5f) / CoinFaceSize * 2f - 1f, (y + 0.5f) / CoinFaceSize * 2f - 1f);
                    float r = p.magnitude;
                    Color c = clear;
                    if (r <= RimOuter && r >= RimInner)
                        c = CoinBright;
                    else if (r < RimInner && r >= GrooveInner)
                        c = CoinDark;
                    else if (InStar(p, StarOuter, StarInner))
                        c = CoinBright;
                    else if (InStar(p - shadow, StarOuter, StarInner))
                        c = CoinDark;
                    pixels[y * CoinFaceSize + x] = c;
                }
            texture.SetPixels(pixels);
            File.WriteAllBytes(CoinFaceTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CoinFaceTexturePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(CoinFaceTexturePath);
            if (!importer.alphaIsTransparency) {
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CoinFaceTexturePath);
        }

        /// <summary>Inside a five-pointed star with one point up, of the given tip and notch radii.</summary>
        static bool InStar(Vector2 p, float outer, float inner) {
            float r = p.magnitude;
            if (r > outer)
                return false;
            // Angle from straight up, folded into one point's half-sector (36 degrees).
            float angle = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
            float sector = Mathf.Repeat(angle, 72f);
            float fold = Mathf.Abs(sector - 36f);
            // The edge runs straight from a notch (fold 0) to a tip (fold 36): test against that line.
            Vector2 tip = new(Mathf.Sin(36f * Mathf.Deg2Rad) * outer, Mathf.Cos(36f * Mathf.Deg2Rad) * outer);
            Vector2 notch = new(0f, inner);
            Vector2 q = new(Mathf.Sin(fold * Mathf.Deg2Rad) * r, Mathf.Cos(fold * Mathf.Deg2Rad) * r);
            // Inside when q is on the centre's side of the notch-to-tip edge.
            Vector2 edge = tip - notch;
            float side = edge.x * (q.y - notch.y) - edge.y * (q.x - notch.x);
            return side <= 0f;
        }

        /// <summary>Adds a steady turn about the vertical axis to the coin's float animation (kept if already there).</summary>
        static void AddCoinSpin() {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CoinAnimationPath);
            if (clip == null)
                throw new System.InvalidOperationException("Missing coin animation: " + CoinAnimationPath);
            float length = clip.length > 0f ? clip.length : 3.6f;
            EditorCurveBinding spin = EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw.y");
            AnimationCurve turn = AnimationCurve.Linear(0f, 0f, length, 360f);
            AnimationUtility.SetEditorCurve(clip, spin, turn);
            foreach (string axis in new[] { "x", "z" })
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw." + axis),
                    AnimationCurve.Constant(0f, length, 0f));
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
        }

        // ---------- dropped gun ----------

        /// <summary>A light in the sheriff's blue that MM_ClientHUD puts on a dropped gun, so it stands out in a dark room.</summary>
        static GameObject BuildGunGlow() {
            GameObject root = new("MM_GunGlow");
            try {
                GameObject bulb = new("Light");
                bulb.transform.SetParent(root.transform, false);
                bulb.transform.localPosition = Vector3.up * 1.5f;
                Light light = bulb.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = RoleColor(MM_Role.Sheriff);
                light.range = GunGlowRange;
                light.intensity = GunGlowIntensity;
                light.shadows = LightShadows.None;
                return PrefabUtility.SaveAsPrefabAsset(root, GunGlowPath);
            } finally {
                Object.DestroyImmediate(root);
            }
        }

        // ---------- thrown knife ----------

        /// <summary>
        /// The knife that flies when a murderer throws (drawn by MM_KnifeFx): the dagger model turned so its tip
        /// points along +Z, sized to the 5.6 m robots, with a short trail and no collider (the server does the hits).
        /// </summary>
        static GameObject BuildThrownKnife() {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(KnifeModelPath);
            if (source == null)
                throw new System.InvalidOperationException("Missing knife model: " + KnifeModelPath);
            MeshFilter sourceMesh = source.GetComponentInChildren<MeshFilter>();
            MeshRenderer sourceRenderer = source.GetComponentInChildren<MeshRenderer>();

            GameObject root = new("MM_ThrownKnife");
            try {
                GameObject model = new("Model");
                model.transform.SetParent(root.transform, false);
                // The model's blade runs along +Y with its centre KnifeModelCentreY up the handle; centre it on the flight line.
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                model.transform.localScale = Vector3.one * ThrownKnifeScale;
                model.transform.localPosition = model.transform.localRotation * (Vector3.down * (KnifeModelCentreY * ThrownKnifeScale));
                model.AddComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
                MeshRenderer renderer = model.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                TrailRenderer trail = root.AddComponent<TrailRenderer>();
                trail.time = ThrownKnifeTrailSeconds;
                trail.minVertexDistance = 0.2f;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, ThrownKnifeTrailWidth), new Keyframe(1f, 0f));
                trail.material = BuildTrailMaterial();
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.startColor = new Color(1f, 1f, 1f, 0.55f);
                trail.endColor = new Color(1f, 1f, 1f, 0f);
                return PrefabUtility.SaveAsPrefabAsset(root, ThrownKnifePath);
            } finally {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>An additive URP particle material for the knife's trail; the trail's own colours tint it per skin.</summary>
        static Material BuildTrailMaterial() {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                throw new System.InvalidOperationException("URP particle shader is missing.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (material == null) {
                material = new Material(shader) { name = "MM_KnifeTrail" };
                AssetDatabase.CreateAsset(material, TrailMaterialPath);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        // ---------- HUD ----------

        // Role colours mirror MM_Text.RoleColor, so the HUD, name tags and results agree.
        static Color RoleColor(MM_Role role) => MM_Text.RoleColor(role);
        static readonly Color Alarm = new(0.95f, 0.3f, 0.25f);
        static readonly Color Gold = new(1f, 0.82f, 0.3f);

        /// <summary>
        /// The HUD is made from the shared HudKit pieces so it matches the top bar and menus: a quiet role chip
        /// with the coin bag in the corner, the murderer's throw prompt, and cards that pop in only when
        /// something happens (role reveal, announcements, results).
        /// </summary>
        static void BuildHud(GameObject thrownKnife, Material[] knifeSkins, GameObject gunGlow, Material droppedGunMaterial) {
            // Above the spectate bar (5), below the top bar (50).
            RectTransform root = HudKit.Canvas("MM_HUD", 30);
            MM_ClientHUD hud = root.gameObject.AddComponent<MM_ClientHUD>();
            hud.innocentIcon = HudKit.Icon("innocent");
            hud.sheriffIcon = HudKit.Icon("sheriff");
            hud.heroIcon = HudKit.Icon("star_medal");
            hud.murdererIcon = HudKit.Icon(MurdererIcon);
            hud.spectatorIcon = HudKit.Icon("visibility");
            hud.diedIcon = HudKit.Icon("skull");
            hud.winConfettiScale = WinConfettiScale;
            hud.winConfettiHeight = WinConfettiHeight;
            hud.winConfettiColors = (Color[])WinConfettiColors.Clone();
            hud.winConfettiSpreadRadius = WinConfettiSpreadRadius;
            hud.winConfettiGravity = WinConfettiGravity;
            hud.tagFont = UIThemeAssets.Theme.boldFont;
            hud.tagMaterial = BuildNameTagMaterial(hud.tagFont, hud.tagNameOutline, hud.tagOutlineColor);
            hud.gunIcon = HudKit.Icon("pistol");
            hud.survivorIcon = HudKit.Icon("person");
            hud.mistakeIcon = HudKit.Icon("warning");
            hud.endgameIcon = HudKit.Icon("hourglass_bottom");
            hud.blackoutIcon = HudKit.Icon("power");
            hud.powerIcon = HudKit.Icon("bolt");
            hud.smokeIcon = HudKit.Icon(SmokeIcon);
            hud.innocentsWinIcon = HudKit.Icon(ResultsIcon);
            hud.murdererWinsIcon = HudKit.Icon("crowned_skull");
            hud.victoryIcon = HudKit.Icon("trophy");
            hud.defeatIcon = HudKit.Icon("tombstone");

            // Role reveal, top centre under the top bar (where announcements go during the hunt), so the
            // player's own character stays in view below it: who you are and what to do.
            hud.roleReveal = HudKit.Banner(root, "RoleReveal", new Vector2(0.5f, 1f), new Vector2(0f, -76f), TopBannerWidth,
                "innocent", RoleColor(MM_Role.Innocent), TopBannerEmblem);

            BuildSenseMarkers(root);
            BuildRoleChip(root, hud);
            BuildThrowPrompt(root, hud);
            BuildPerks(root);

            // Between rounds, where the role chip sits during a round: your odds for the next one.
            RectTransform odds = UIKit.Pinned(root, "Odds", Vector2.zero, new Vector2(CornerMargin, CornerMargin), new Vector2(200f, 40f));
            UIKit.Row(odds.gameObject, 8f, null, TextAnchor.MiddleLeft);
            UIKit.FitContent(odds.gameObject, true, false);
            OddsChips(odds, 40f, out hud.oddsMurderer, out hud.oddsSheriff);
            hud.oddsRow = odds.gameObject;

            // Bottom left, above the role chip and clear of your own character: which way the dropped gun is,
            // and how far. 
            hud.gunCompass = HudKit.Chip(root, "GunCompass", "pistol", "0 m", RoleColor(MM_Role.Sheriff), 44f);
            RectTransform compass = (RectTransform)hud.gunCompass.transform;
            compass.anchorMin = compass.anchorMax = compass.pivot = Vector2.zero;
            compass.anchoredPosition = new Vector2(CornerMargin, CornerMargin + RoleChipHeight + CornerStackGap);
            // A full arrow with a shaft (an arrowhead alone was misread when tilted). The glyph points right at
            // rest; MM_ClientHUD.gunCompassArrowRest turns it up before adding the bearing to the gun.
            hud.gunCompassArrow = (RectTransform)HudKit.Icon(compass, "arrow_forward", 36f, RoleColor(MM_Role.Sheriff)).transform;
            hud.gunCompassArrowRest = 90f;
            hud.gunCompassArrow.name = "Arrow";
            hud.droppedGunGlowPrefab = gunGlow;
            hud.droppedGunMaterial = droppedGunMaterial;

            // Announcements, top centre under the top bar: the moments everyone hears about. Kept compact so
            // it does not hide the room while the murderer may be close.
            hud.announcement = HudKit.Banner(root, "Announcement", new Vector2(0.5f, 1f), new Vector2(0f, -76f), TopBannerWidth,
                "pistol", RoleColor(MM_Role.Sheriff), TopBannerEmblem);
            RectTransform card = (RectTransform)hud.announcement.transform;
            card.pivot = new Vector2(0.5f, 1f);
            // Headlines stay on one line in the narrow card: the longest ones shrink a little instead of wrapping.
            TMP_Text headline = hud.announcement.title;
            headline.textWrappingMode = TextWrappingModes.NoWrap;
            headline.enableAutoSizing = true;
            headline.fontSizeMax = headline.fontSize;
            headline.fontSizeMin = Mathf.Round(headline.fontSize * AnnouncementMinTitleScale);

            BuildResults(root, hud);
            SeatAccentStripes(root);
            hud.shop = ShopPanelAuthoring.AddTo(root, MM_ShopCatalog.Catalog);
            // Bottom right is free of the chat (left), the player list (top right) and the E prompt (centre).
            hud.shop.SetOpenButtonPlacement(new Vector2(1f, 0f), new Vector2(-CornerMargin, CornerMargin));

            hud.mood = HudMood;
            AssignSounds(hud);

            MM_KnifeFx knives = root.gameObject.AddComponent<MM_KnifeFx>();
            knives.thrownKnifePrefab = thrownKnife;
            knives.knifeSkinMaterials = knifeSkins;

            // Inter has no ellipsis glyph: clip long labels instead of logging a warning for every one.
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                if (text.overflowMode == TextOverflowModes.Ellipsis)
                    text.overflowMode = TextOverflowModes.Truncate;

            UIKit.SavePrefab(root.gameObject, HudPath);
        }

        /// <summary>The round's sounds (Kenney CC0 and the horror kit's horn, see CREDITS.md) played through the shared GameSfx kit.</summary>
        static void AssignSounds(MM_ClientHUD hud) {
            hud.roleRevealSound = Sound(0.8f, OwnSounds + "role_reveal.ogg");
            hud.killSting = Sound(0.75f, OwnSounds + "kill_sting.ogg");
            hud.killSting.minDistance = 8f;
            hud.killSting.maxDistance = 55f;
            hud.gunDroppedSound = Sound(0.55f, Sounds + "Horn.mp3");
            hud.blackout.powerDownSound = Sound(0.7f, OwnSounds + "power_down.ogg");
            hud.blackout.powerUpSound = Sound(0.6f, OwnSounds + "power_up.ogg");
        }

        static SfxSound Sound(float volume, params string[] paths) {
            AudioClip[] clips = new AudioClip[paths.Length];
            for (int i = 0; i < paths.Length; i++) {
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (clips[i] == null)
                    throw new System.InvalidOperationException("Missing murder mystery sound: " + paths[i]);
            }
            return new SfxSound { clips = clips, volume = volume };
        }

        /// <summary>Bottom-left: your role as a small emblem and name, and your coin bag (the throw prompt counts a murderer's cooldowns).</summary>
        static void BuildRoleChip(RectTransform root, MM_ClientHUD hud) {
            RectTransform chip = UIKit.Pinned(root, "RoleChip", Vector2.zero, new Vector2(CornerMargin, CornerMargin), new Vector2(260f, RoleChipHeight));
            // Near-opaque, not glass: the chip often sits over a lamp-lit rug where a red name would wash out.
            UIKit.Rounded(chip, UIColorRole.SurfaceRaised, 16f, CornerPanelOpacity, false);
            UIKit.Row(chip.gameObject, 12f, new RectOffset(10, 16, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(chip.gameObject, true, false);
            HudKit.Emblem(chip, "Emblem", "innocent", 46f, RoleColor(MM_Role.Innocent), out hud.roleChipDisc, out hud.roleChipIcon);

            RectTransform text = UIKit.Node(chip, "Text");
            UIKit.Column(text.gameObject, 0f, null, TextAnchor.MiddleLeft);
            hud.roleChipName = UIKit.Text(text, "Role", "Innocent", UIText.Title);
            hud.roleChipName.fontSize = 20f;
            hud.roleChipName.richText = true;

            RectTransform divider = UIKit.Node(chip, "Divider");
            UIKit.Size(divider, RoleChipDividerWidth, RoleChipDividerHeight);
            UIKit.Paint(divider.gameObject.AddComponent<Image>(), UIColorRole.Stroke).raycastTarget = false;

            hud.coinChip = HudKit.Chip(chip, "Coins", "coins", "0/40", Gold, 30f);
            hud.coinChip.background.enabled = false;
            // The chip's default 56% made the coins glyph a speck beside the role name.
            UIKit.Size(hud.coinChip.icon, CoinBagIconSize, CoinBagIconSize);
            hud.roleChip = HudKit.Popup(chip, false);
        }

        /// <summary>
        /// Perks (MM_PerkHud): a chip in the role chip that names the perk in play during the hunt. Perks are
        /// bought and worn in the shop.
        /// </summary>
        static void BuildPerks(RectTransform root) {
            MM_PerkHud perks = root.gameObject.AddComponent<MM_PerkHud>();
            // The perk in play: a small badge inside the role chip after the coin count (a countdown only for
            // Sixth Sense), so the corner stays one chip and nothing stacks over your own character.
            Transform roleChip = root.Find("RoleChip");
            perks.activeChip = HudKit.Chip(roleChip != null ? roleChip : root, "ActivePerk", "eye", string.Empty,
                RoleColor(MM_Role.Murderer), 40f, UIText.Small); // taller than the coin chip: perk glyphs have more padding
            perks.activeChip.background.enabled = false;
            // Perk glyphs carry wide padding: at the chip's default 56% the badge read as a dot next to the coins.
            UIKit.Size(perks.activeChip.icon, ActivePerkIconSize, ActivePerkIconSize);
            perks.activeChip.label.richText = true;

            perks.perkIcons = new Sprite[MM_Perks.All.Length];
            for (int i = 0; i < perks.perkIcons.Length; i++)
                perks.perkIcons[i] = HudKit.Icon(MM_Perks.All[i].icon);
            perks.senseMarkerTemplate = (RectTransform)root.Find("SenseMarkers/SenseMarker");
            perks.heartbeatSound = Sound(0.9f, OwnSounds + "heartbeat.ogg");
            perks.heartbeatSound.pitchJitterSemitones = 0f;
            perks.senseSound = Sound(0.5f, SenseSound);
            perks.senseSound.pitch = 0.8f;
        }

        /// <summary>
        /// Sixth Sense markers: a full-screen layer under the rest of the HUD with one authored marker (a red disc with a
        /// person on it) that MM_PerkHud clones for each character a ping shows.
        /// </summary>
        static void BuildSenseMarkers(RectTransform root) {
            RectTransform layer = UIKit.Fill(root, "SenseMarkers");
            layer.SetAsFirstSibling();
            RectTransform marker = HudKit.Emblem(layer, "SenseMarker", "person", 40f, RoleColor(MM_Role.Murderer), out Image disc, out _);
            marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f);
            marker.anchoredPosition = Vector2.zero;
            disc.color = new Color(disc.color.r, disc.color.g, disc.color.b, 0.85f);
            CanvasGroup group = marker.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            foreach (Graphic graphic in marker.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            marker.gameObject.SetActive(false);
        }

        /// <summary>
        /// Lower centre: the E action. Murderers: [E] Throw your knife (or when it will be ready); innocents: the
        /// smoke bomb (MM_ClientHUD swaps the dagger icon for <see cref="MM_ClientHUD.smokeIcon"/>).
        /// </summary>
        static void BuildThrowPrompt(RectTransform root, MM_ClientHUD hud) {
            RectTransform prompt = HudKit.KeyPrompt(root, "ThrowPrompt", "E", "Throw", RoleColor(MM_Role.Murderer), out hud.throwText, out hud.throwKey, 48f);
            prompt.anchorMin = prompt.anchorMax = prompt.pivot = new Vector2(0.5f, 0f);
            // Just above the hotbar, below the player's character (higher, it sat across the robot's legs).
            prompt.anchoredPosition = new Vector2(0f, ThrowPromptHeight);
            HudKit.Icon(prompt, "dagger", 26f, new Color(1f, 1f, 1f, 0.7f)).transform.SetSiblingIndex(prompt.childCount - 2);
            hud.throwPrompt = HudKit.Popup(prompt, false);
        }

        /// <summary>
        /// The end-of-round reveal: who won and how, who played the big parts, what this round earned you and how
        /// close your next knife skin is, everyone's role and fate, and your odds for the next round.
        /// </summary>
        /// <summary>Moves every top accent bar under <paramref name="root"/> down onto its card's flat body.</summary>
        static void SeatAccentStripes(Transform root) {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
                if (rect.name == "Accent" && rect.anchorMin.y >= 1f && rect.anchorMax.x > rect.anchorMin.x)
                    rect.anchoredPosition = new Vector2(0f, -AccentStripeDrop);
        }

        static void BuildResults(RectTransform root, MM_ClientHUD hud) {
            RectTransform card = HudKit.Card(root, "Results", new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(ResultsCardWidth, 700f));
            hud.resultsStripe = HudKit.AccentStripe(card, RoleColor(MM_Role.Innocent), 5f);
            UIKit.Column(card.gameObject, 8f, new RectOffset(36, 36, 24, 22), TextAnchor.UpperCenter);
            UIKit.FitContent(card.gameObject, false, true);

            HudKit.Emblem(card, "Emblem", ResultsIcon, 76f, RoleColor(MM_Role.Innocent), out hud.resultsDisc, out hud.resultsIcon);
            hud.resultsTitle = UIKit.Text(card, "Winner", "Innocents win", UIText.Display, UIColorRole.TextPrimary, TextAlignmentOptions.Center);
            Object.DestroyImmediate(hud.resultsTitle.GetComponent<UIThemeColor>());
            hud.resultsSummary = UIKit.Text(card, "Summary", string.Empty, UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
            hud.resultsSummary.textWrappingMode = TextWrappingModes.Normal;

            // Your round: win or loss, coins bagged, XP earned.
            RectTransform you = UIKit.Node(card, "You");
            UIKit.Row(you.gameObject, 10f, new RectOffset(0, 0, 6, 0), TextAnchor.MiddleCenter);
            hud.resultsOutcome = HudKit.Chip(you, "Outcome", "trophy", "Victory", Gold, 36f);
            hud.resultsCoins = HudKit.Chip(you, "Coins", "coins", "+0", Gold, 36f);
            hud.resultsXp = HudKit.Chip(you, "Xp", "trending_up", "+0 XP", RoleColor(MM_Role.Innocent), 36f);
            hud.resultsStreak = HudKit.Chip(you, "Streak", "local_fire_department", "Streak 1", new Color(1f, 0.71f, 0.28f), 36f);

            RectTransform gap = UIKit.Node(card, "Gap");
            UIKit.Size(gap, -1f, 4f);
            hud.resultsRows = HudKit.Table(card, "Table", new[] {
                new HudKit.Column("Name"),
            }, 34f);
            // One column needs no "Name" caption over it.
            Transform tableHeader = hud.resultsRows.transform.Find("Header");
            if (tableHeader != null)
                tableHeader.gameObject.SetActive(false);
            hud.resultsMore = UIKit.Text(card, "More", string.Empty, UIText.Body, UIColorRole.TextSecondary, TextAlignmentOptions.Center);

            RectTransform footer = UIKit.Node(card, "Footer");
            UIKit.Row(footer.gameObject, 10f, new RectOffset(0, 0, 6, 0), TextAnchor.MiddleCenter);
            OddsChips(footer, 32f, out hud.resultsOddsMurderer, out hud.resultsOddsSheriff);
            hud.results = card.GetComponent<HudPopup>();
        }

        /// <summary>
        /// Next round's odds as two icon chips in a row after a short caption: a dagger with the murderer chance and a
        /// badge with the sheriff chance, each number in its role's colour.
        /// <paramref name="parent"/> lays them out (a row).
        /// </summary>
        static void OddsChips(RectTransform parent, float height, out HudChip murderer, out HudChip sheriff) {
            // A quiet caption first, so the two percentages never read as unlabelled numbers.
            TextMeshProUGUI caption = UIKit.Text(parent, "Caption", OddsCaption, UIText.Caption, UIColorRole.TextMuted);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            murderer = OddsChip(parent, "Murderer", MurdererIcon, RoleColor(MM_Role.Murderer), height);
            sheriff = OddsChip(parent, "Sheriff", "sheriff", RoleColor(MM_Role.Sheriff), height);
        }

        static HudChip OddsChip(RectTransform parent, string name, string icon, Color color, float height) {
            HudChip chip = HudKit.Chip(parent, name, icon, "0%", color, height, UIText.Small);
            chip.label.font = UIKit.Theme.semiBoldFont;
            // A fixed role colour: the theme must not repaint it.
            Object.DestroyImmediate(chip.label.GetComponent<UIThemeColor>());
            chip.SetTint(color, Color.Lerp(color, Color.white, 0.2f));
            return chip;
        }

        static void AddHudToStartScene() {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            EditInStartScene(scene => {
                foreach (GameObject rootObject in scene.GetRootGameObjects())
                    if (PrefabUtility.GetCorrespondingObjectFromSource(rootObject) == prefab)
                        return false;
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = "MM_HUD";
                return true;
            });
        }
    }
}
