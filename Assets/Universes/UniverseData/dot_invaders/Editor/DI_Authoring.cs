using RyanAssets.Retention.Client;
using RyanAssets.Retention.Editor;
using RyanAssets.Shop.Editor;
using RyanAssets.UI;
using RyanAssets.UI.Editor;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Universes.UniverseData.dot_invaders.Client;

namespace Universes.UniverseData.dot_invaders.Editor {
    /// <summary>
    /// Generates the Dot Invaders screen HUD (DI_HUD prefab) from the shared HudKit and the board's
    /// neon look (road and backdrop materials, bloom volume profile, emission on the base material),
    /// the base's role marks, range outline and outlined labels, then wires the HUD, look, effects and
    /// sounds into the board and road prefabs. Run from Ryan/Dot Invaders in a client (non-server)
    /// Editor, or batchmode <c>-executeMethod Universes.UniverseData.dot_invaders.Editor.DI_Authoring.BuildAll</c>;
    /// safe to re-run. A rebuild keeps tuning done in the Inspector; "Reset Board Tuning" puts the
    /// view components and generated materials back to their script and shader defaults.
    /// </summary>
    public static class DI_Authoring {
        const string Root = "Assets/Universes/UniverseData/dot_invaders";
        const string Prefabs = Root + "/Client/Prefabs";
        const string Audio = Root + "/Client/Audio";
        const string HudPath = Prefabs + "/DI_HUD.prefab";
        const string BoardPath = Prefabs + "/DI_Board.prefab";
        const string LinkPath = Prefabs + "/DI_Link.prefab";
        const string BasePath = Prefabs + "/DI_Base.prefab";
        const string DotPath = Prefabs + "/DI_Dot.prefab";
        const string TrailMaterialPath = Prefabs + "/DI_Trail.mat";
        const string TrailShader = "Sprites/Default";
        const string LabelMaterialPath = Prefabs + "/DI_Label.mat";
        const string RoleLabelMaterialPath = Prefabs + "/DI_RoleLabel.mat";
        const string BaseMaterialPath = Prefabs + "/DI_Base.mat";
        const string RoadMaterialPath = Prefabs + "/DI_Road.mat";
        const string BackdropMaterialPath = Prefabs + "/DI_Backdrop.mat";
        const string NeonProfilePath = Prefabs + "/DI_NeonProfile.asset";
        const string NeonLineShader = "Dot Invaders/Neon Line";
        const string BackdropShader = "Dot Invaders/Backdrop";
        const string NeonVolumeName = "NeonVolume";
        // Below the kit's moods (20), so a MoodVolume.Apply still takes over.
        const float NeonVolumePriority = 5f;
        static readonly Color Muted = new(0.71f, 0.74f, 0.78f);
        // Commander cluster (rank, perks, Overdrive), bottom right: clear of the kit's level chip
        // (bottom left), the controls hint (bottom centre) and the kit's toasts (top right).
        static readonly Vector2 CommanderAnchor = new(1f, 0f);
        static readonly Vector2 CommanderOffset = new(-16f, 16f);
        const float CommanderChipHeight = 40f;
        const float PerkPanelWidth = 380f;
        const float PerkStatusWidth = 104f;
        // Above the commander cluster: three chip rows (Overdrive, send amount, perks and rank) and their spacing.
        static readonly Vector2 PerkPanelOffset = new(-16f, 168f);
        const float PerkRowHeight = 48f;
        // Board vote: tile width (picture plus padding), and the card's place, a little above centre.
        const float BoardVoteTileWidth = 240f;
        static readonly Vector2 BoardVoteOffset = new(0f, 20f);
        static readonly Color PerkAccent = new(0.5f, 0.85f, 1f);
        static readonly Color OverdriveColor = new(1f, 0.82f, 0.25f);
        const float PowerShareFontSize = 17f;
        const float BaseInfoWidth = 300f;
        const float PowerBarWidth = 760f;
        const float EndScrimOpacity = 1f;

        // Role marks, in DI_Base local units (the body's radius is 2.25, its ring's 2.7).
        const int GearTeeth = 8;
        const float GearRadius = 3.2f;
        static readonly Vector3 GearToothSize = new(0.9f, 0.4f, 0.8f);
        const int GearBandSegments = 16;
        const float GearBandRadius = 2.75f;
        const float GearBandThickness = 0.32f;
        // Fortress: a closed octagonal wall round the disc (the old square with corner towers read as a
        // selection box), on the same rim radius as the other role marks.
        const int FortressSides = 8;
        const float FortressRadius = 3.3f;
        const float FortressWallThickness = 0.5f;
        const float FortressWallHeight = 0.35f;
        const float MarkHeight = 0.25f;
        // Speed base: one double chevron (">>") on top of the rim, same stroke as the other marks but a different
        // shape, so it never reads as the super base's charge arc. Chevrons further round the rim, seen through
        // the tilted camera, read as scribbles.
        const int SpeedChevronSpots = 1;
        const float SpeedChevronArm = 1.35f;
        const float SpeedChevronAngle = 42f;
        const float SpeedChevronStroke = 0.42f;
        const float SpeedChevronGap = 1.0f;
        // Super base: a charge meter of segments on an arc over the top of the base.
        const int SuperSegments = 8;
        const float SuperArcRadius = 3.3f;
        const float SuperArcDegrees = 240f;
        static readonly Vector3 SuperSegmentSize = new(1.25f, 0.35f, 0.34f);
        // Bounty: gold diamonds circling outside the fortress walls' reach.
        // Warp gate portals, one shape per pair (DI_WarpStyle.MarkShape): dashes, long and short in turn so
        // the spin reads, or a ring of diamonds.
        const int WarpDashes = 12;
        const float WarpRadius = 3.9f;
        static readonly Vector3 WarpLongDash = new(1.5f, 0.3f, 0.32f);
        static readonly Vector3 WarpShortDash = new(0.6f, 0.3f, 0.32f);
        const int WarpDiamonds = 6;
        static readonly Vector3 WarpDiamond = new(0.95f, 0.3f, 0.95f);
        const int BountyDiamonds = 10;
        const float BountyRadius = 4.4f;
        static readonly Vector3 BountyDiamondSize = new(0.6f, 0.3f, 0.6f);
        // End-of-match side columns: results card on the left, timeline on the right, tops level, both in
        // the space beside the board (about 470 canvas units at 16:9) and clear of the chat and player list.
        const float SideGutter = 16f;
        const float SideColumnTop = 150f;
        const float SummaryCardWidth = 440f;
        static readonly Vector2 TimelineAnchor = new(1f, 0.5f);
        static readonly Vector2 TimelineOffset = new(-SideGutter, SideColumnTop);
        static readonly Vector2 TimelineGraphSize = new(340f, 120f);
        // Standings: top right under the players button, where the shared player list sat.
        static readonly Vector2 StandingsOffset = new(-SideGutter, -64f);
        const float StandingsWidth = 300f;
        const float StandingsRowHeight = 30f;
        const float StandingsDotSize = 12f;
        static readonly Color TimelineAccent = new(0.5f, 0.85f, 1f);
        const int RangeEdgeSegments = 72;
        // Outlined, dark-backed board labels, so counts read over bloom and roads.
        const float LabelOutlineWidth = 0.22f;
        static readonly Color LabelOutlineColor = new(0.02f, 0.03f, 0.06f, 1f);
        static readonly Color LabelUnderlayColor = new(0f, 0f, 0f, 0.8f);
        const float LabelUnderlayDilate = 0.8f;
        const float LabelUnderlaySoftness = 0.25f;
        // Role labels sit where roads cross: a wider, near-opaque underlay reads as a soft dark plate behind the words.
        static readonly Color RoleLabelUnderlayColor = new(0.02f, 0.03f, 0.05f, 0.95f);
        const float RoleLabelUnderlayDilate = 1f;
        const float RoleLabelUnderlaySoftness = 0.6f;
        static readonly Color RolePlateColor = new(0.02f, 0.026f, 0.045f, 0.95f);
        const float RolePlateDepth = 0.05f;
        const int RolePlateSortingOrder = 2;
        const float CapacityLabelFontSize = 15f;
        // Amber, the colour of "full" in the HUD, so it reads on any team ring and through the end-of-match dim.
        static readonly Color CapacityLabelColor = new(1f, 0.84f, 0.45f);

        [MenuItem("Ryan/Dot Invaders/Rebuild HUD and Board")]
        public static void BuildAll() {
            DI_HUD hud = BuildHud();
            EnableBaseEmission();
            Material road = BuildMaterial(RoadMaterialPath, NeonLineShader);
            Material backdrop = BuildMaterial(BackdropMaterialPath, BackdropShader);
            VolumeProfile neon = BuildNeonProfile();
            ConfigureLink(road);
            ConfigureBase(road);
            ConfigureDotSkins();

            GameObject board = PrefabUtility.LoadPrefabContents(BoardPath);
            try {
                DI_ClientController controller = board.GetComponent<DI_ClientController>();
                Set(controller, "hudPrefab", hud);
                Set(controller, "backdrop", ConfigureBackdrop(board, backdrop));
                Set(controller, "boardFx", ConfigureEffects(board));
                ConfigureNeonLook(board, neon);
                PrefabUtility.SaveAsPrefabAsset(board, BoardPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(board);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Dot Invaders: rebuilt the HUD and the board's look.");
        }

        // --- Troop skins --------------------------------------------------------------------

        /// <summary>
        /// Gives the troop prefab what the shop skins need: a trail (off until a skin turns it on) and
        /// one mesh variant per shape skin. Safe to re-run.
        /// </summary>
        static void ConfigureDotSkins() {
            Material trailMaterial = BuildMaterial(TrailMaterialPath, TrailShader);
            EditPrefab(DotPath, dot => {
                var view = dot.GetComponent<DI_DotView>();
                var body = dot.GetComponentInChildren<MeshFilter>();
                TrailRenderer trail = dot.GetComponent<TrailRenderer>();
                if (trail == null) {
                    trail = dot.AddComponent<TrailRenderer>();
                    trail.emitting = false;
                    trail.minVertexDistance = 0.4f;
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    trail.receiveShadows = false;
                    trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                }
                // The board lies flat under a top-down camera: a ribbon aligned to the troop's Z axis stands on edge
                // and reads as a hairline, so the ribbon faces the camera.
                trail.alignment = LineAlignment.View;
                trail.sharedMaterial = trailMaterial;
                Set(view, "body", body);
                Set(view, "trail", trail);
                var serialized = new SerializedObject(view);
                SerializedProperty shapes = serialized.FindProperty("shapes");
                shapes.ClearArray();
                foreach (DI_SkinDefinition skin in DI_Skins.All) {
                    if (skin.Slot != DI_SkinSlot.Shape)
                        continue;
                    (string mesh, Vector3 scale, Vector3 euler) = ShapeOf(skin.Id);
                    shapes.InsertArrayElementAtIndex(shapes.arraySize);
                    SerializedProperty entry = shapes.GetArrayElementAtIndex(shapes.arraySize - 1);
                    entry.FindPropertyRelative("id").stringValue = skin.Id;
                    entry.FindPropertyRelative("mesh").objectReferenceValue = Resources.GetBuiltinResource<Mesh>(mesh);
                    entry.FindPropertyRelative("scale").vector3Value = scale;
                    entry.FindPropertyRelative("euler").vector3Value = euler;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        /// <summary>The built-in mesh, scale and rotation that draw each shape skin (the default troop is a 1.6 sphere).</summary>
        static (string mesh, Vector3 scale, Vector3 euler) ShapeOf(string id) => id switch {
            DI_Skins.Cube => ("Cube.fbx", Vector3.one * 1.3f, new Vector3(0f, 20f, 0f)),
            DI_Skins.Diamond => ("Cube.fbx", Vector3.one * 1.25f, new Vector3(45f, 45f, 0f)),
            DI_Skins.Pill => ("Capsule.fbx", new Vector3(1.1f, 1.1f, 1.1f), new Vector3(90f, 0f, 0f)),
            DI_Skins.Coin => ("Cylinder.fbx", new Vector3(1.9f, 0.14f, 1.9f), Vector3.zero),
            _ => throw new System.ArgumentOutOfRangeException(nameof(id), id, "No mesh is defined for this shape skin."),
        };

        // --- Board look ---------------------------------------------------------------------

        /// <summary>
        /// The material's own emission, kept just above black so it is never flagged EmissiveIsBlack.
        /// Renderers set the real glow through property blocks.
        /// </summary>
        static readonly Color BaseMaterialEmission = new(1f / 128f, 1f / 128f, 1f / 128f, 1f);

        /// <summary>Bases, troops and the border share DI_Base.mat; their views drive emission per renderer.</summary>
        static void EnableBaseEmission() {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath)
                ?? throw new System.IO.FileNotFoundException("Dot Invaders base material is missing.", BaseMaterialPath);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", BaseMaterialEmission);
            // URP re-derives _EMISSION from these flags whenever it validates the material (reimport,
            // batchmode test runs, Editor quit) and strips the keyword unless a GI emissive flag is set.
            // The board is dynamic, so the realtime flag only keeps the keyword; it bakes nothing.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Creates a generated material from its shader the first time; later rebuilds keep its tuned values.</summary>
        static Material BuildMaterial(string path, string shaderName) {
            Shader shader = FindShader(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            } else {
                material.shader = shader;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Shader FindShader(string shaderName) => Shader.Find(shaderName)
            ?? throw new System.InvalidOperationException($"Shader '{shaderName}' was not found; check its compile errors.");

        /// <summary>
        /// Puts the board's view components (controller, effects, backdrop, road, base) and the generated materials
        /// back to their script and shader defaults, then rebuilds. Use after changing those defaults in code.
        /// </summary>
        [MenuItem("Ryan/Dot Invaders/Reset Board Tuning to Defaults")]
        public static void ResetTuningToDefaults() {
            ResetMaterial(RoadMaterialPath, NeonLineShader);
            ResetMaterial(BackdropMaterialPath, BackdropShader);
            EditPrefab(BoardPath, board => {
                ResetComponent(board.GetComponent<DI_ClientController>());
                ResetComponent(board.GetComponent<DI_BoardFx>());
                ResetComponent(board.GetComponent<DI_BoardBackdrop>());
            });
            EditPrefab(LinkPath, link => ResetComponent(link.GetComponent<DI_LinkView>()));
            EditPrefab(BasePath, view => ResetComponent(view.GetComponent<DI_BaseView>()));
            BuildAll();
        }

        static void ResetMaterial(string path, string shaderName) {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                return;
            var defaults = new Material(FindShader(shaderName)) { name = material.name };
            EditorUtility.CopySerialized(defaults, material);
            Object.DestroyImmediate(defaults);
            EditorUtility.SetDirty(material);
        }

        /// <summary>
        /// Copies a fresh instance's tuning defaults over the component. Fields that hold (or contain)
        /// object references keep their current wiring.
        /// </summary>
        static void ResetComponent<T>(T component) where T : MonoBehaviour {
            if (component == null)
                return;
            var holder = new GameObject("Defaults") { hideFlags = HideFlags.HideAndDontSave };
            try {
                var defaults = new SerializedObject(holder.AddComponent<T>());
                var target = new SerializedObject(component);
                SerializedProperty property = defaults.GetIterator();
                for (bool more = property.NextVisible(true); more; more = property.NextVisible(false))
                    if (property.name != "m_Script" && !HoldsReference(property))
                        target.CopyFromSerializedProperty(property);
                target.ApplyModifiedPropertiesWithoutUndo();
            } finally {
                Object.DestroyImmediate(holder);
            }
        }

        static bool HoldsReference(SerializedProperty property) {
            if (property.propertyType == SerializedPropertyType.ObjectReference)
                return true;
            if (!property.hasVisibleChildren)
                return false;
            SerializedProperty child = property.Copy(), end = property.GetEndProperty();
            for (bool more = child.NextVisible(true); more && !SerializedProperty.EqualContents(child, end); more = child.NextVisible(false))
                if (HoldsReference(child))
                    return true;
            return false;
        }

        static void EditPrefab(string path, System.Action<GameObject> edit) {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try {
                edit(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            } finally {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // --- Base ---------------------------------------------------------------------------

        /// <summary>
        /// Role marks (factory gear teeth, fortress walls and towers, speed chevrons, super charge arc, warp gate portal), the turret range outline and the
        /// outlined label material on DI_Base.prefab, wired into DI_BaseView. Rebuilt from scratch each run.
        /// </summary>
        static void ConfigureBase(Material road) {
            Material body = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath);
            EditPrefab(BasePath, root => {
                TextMeshPro troops = root.transform.Find("TroopLabel")?.GetComponent<TextMeshPro>()
                    ?? throw new MissingReferenceException("DI_Base has no TroopLabel.");
                Material label = BuildLabelMaterial(LabelMaterialPath, troops.fontSharedMaterial, LabelUnderlayColor, LabelUnderlayDilate, LabelUnderlaySoftness);
                troops.fontSharedMaterial = label;
                if (root.transform.Find("SpeedLabel")?.GetComponent<TextMeshPro>() is { } role) {
                    role.fontSharedMaterial = BuildLabelMaterial(RoleLabelMaterialPath, troops.fontSharedMaterial,
                        RoleLabelUnderlayColor, RoleLabelUnderlayDilate, RoleLabelUnderlaySoftness);
                    // A rounded dark plate behind the words, sized to the text by DI_BaseView; drawn after the
                    // roads and before the label (sorting order), so roads pass under it.
                    GameObject plateObject = Rebuild(role.transform, "Plate");
                    plateObject.SetActive(true);
                    plateObject.transform.localPosition = new Vector3(0f, 0f, RolePlateDepth);
                    var plate = plateObject.AddComponent<SpriteRenderer>();
                    plate.sprite = UIKit.Theme.roundedSprite;
                    plate.drawMode = SpriteDrawMode.Sliced;
                    plate.color = RolePlateColor;
                    plate.sortingOrder = RolePlateSortingOrder;
                    plate.size = Vector2.one;
                    role.GetComponent<Renderer>().sortingOrder = RolePlateSortingOrder + 1;
                    // "FULL" under a base at its cap; "MAX" beside 395 read as the cap itself, and the two-bar icon before it as "paused".
                    if (root.transform.Find("CapacityLabel") is { } oldCapacity)
                        Object.DestroyImmediate(oldCapacity.gameObject);
                    TextMeshPro capacity = Object.Instantiate(role, root.transform);
                    capacity.name = "CapacityLabel";
                    if (capacity.transform.Find("Plate") is { } capacityPlate)
                        Object.DestroyImmediate(capacityPlate.gameObject);
                    capacity.text = "FULL";
                    capacity.fontSize = CapacityLabelFontSize;
                    capacity.fontStyle = FontStyles.Bold;
                    capacity.characterSpacing = 1f;
                    capacity.color = CapacityLabelColor;
                    capacity.rectTransform.sizeDelta = new Vector2(8f, 2f);
                    capacity.gameObject.SetActive(false);
                }

                // Factory: one cog, a closed band with teeth standing out of it (loose teeth read as a spinner).
                GameObject gear = Rebuild(root.transform, "FactoryMark");
                float bandLength = 2f * GearBandRadius * Mathf.Tan(Mathf.PI / GearBandSegments) + GearBandThickness * 0.42f;
                for (int i = 0; i < GearBandSegments; i++) {
                    Quaternion turn = Quaternion.Euler(0f, 360f * i / GearBandSegments, 0f);
                    MarkPart(gear.transform, body, turn * new Vector3(0f, MarkHeight, GearBandRadius), turn,
                        new Vector3(bandLength, GearToothSize.y, GearBandThickness));
                }
                for (int i = 0; i < GearTeeth; i++) {
                    float angle = 360f * i / GearTeeth;
                    Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                    MarkPart(gear.transform, body, turn * new Vector3(0f, MarkHeight, GearRadius), turn, GearToothSize);
                }

                GameObject fortress = Rebuild(root.transform, "FortressMark");
                // Each side runs to the octagon's corners (plus the wall's thickness, so the corners close).
                float wallLength = 2f * FortressRadius * Mathf.Tan(Mathf.PI / FortressSides) + FortressWallThickness * 0.42f;
                for (int side = 0; side < FortressSides; side++) {
                    Quaternion turn = Quaternion.Euler(0f, 360f * side / FortressSides + 180f / FortressSides, 0f);
                    MarkPart(fortress.transform, body, turn * new Vector3(0f, MarkHeight, FortressRadius), turn,
                        new Vector3(wallLength, FortressWallHeight, FortressWallThickness));
                }

                // Speed: double chevrons (">>") riding the rim and pointing the way it spins, unlike the super
                // base's arc of meter segments.
                GameObject speed = Rebuild(root.transform, "SpeedMark");
                float armAlong = SpeedChevronArm * 0.5f * Mathf.Cos(SpeedChevronAngle * Mathf.Deg2Rad);
                float armAcross = SpeedChevronArm * 0.5f * Mathf.Sin(SpeedChevronAngle * Mathf.Deg2Rad);
                for (int spot = 0; spot < SpeedChevronSpots; spot++) {
                    Quaternion turn = Quaternion.Euler(0f, 360f * spot / SpeedChevronSpots, 0f);
                    for (int chevron = 0; chevron < 2; chevron++) {
                        float tip = SpeedChevronGap * (chevron - 0.5f) + armAlong;
                        for (int arm = -1; arm <= 1; arm += 2)
                            MarkPart(speed.transform, body,
                                turn * new Vector3(tip - armAlong, MarkHeight, SuperArcRadius + arm * armAcross),
                                turn * Quaternion.Euler(0f, arm * SpeedChevronAngle, 0f),
                                new Vector3(SpeedChevronArm, SuperSegmentSize.y, SpeedChevronStroke));
                    }
                }

                // Segments ordered left to right as seen from the camera (board -x to +x), lit in that order.
                GameObject super = Rebuild(root.transform, "SuperMark");
                for (int i = 0; i < SuperSegments; i++) {
                    float angle = -SuperArcDegrees * 0.5f + SuperArcDegrees * i / (SuperSegments - 1);
                    Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                    MarkPart(super.transform, body, turn * new Vector3(0f, MarkHeight, SuperArcRadius), turn, SuperSegmentSize);
                }

                // The single-shape portal of the first warp build.
                if (root.transform.Find("WarpMark") is { } oldWarp)
                    Object.DestroyImmediate(oldWarp.gameObject);
                GameObject dashes = Rebuild(root.transform, "WarpMarkDashes");
                for (int i = 0; i < WarpDashes; i++) {
                    Quaternion turn = Quaternion.Euler(0f, 360f * i / WarpDashes, 0f);
                    MarkPart(dashes.transform, body, turn * new Vector3(0f, MarkHeight, WarpRadius), turn,
                        i % 2 == 0 ? WarpLongDash : WarpShortDash);
                }
                GameObject diamonds = Rebuild(root.transform, "WarpMarkDiamonds");
                for (int i = 0; i < WarpDiamonds; i++) {
                    Quaternion turn = Quaternion.Euler(0f, 360f * i / WarpDiamonds, 0f);
                    MarkPart(diamonds.transform, body, turn * new Vector3(0f, MarkHeight, WarpRadius),
                        turn * Quaternion.Euler(0f, 45f, 0f), WarpDiamond);
                }

                GameObject bounty = Rebuild(root.transform, "BountyMark");
                for (int i = 0; i < BountyDiamonds; i++) {
                    float angle = 360f * i / BountyDiamonds;
                    Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                    // Turned 45 degrees on their own axis, so each block reads as a diamond from above.
                    MarkPart(bounty.transform, body, turn * new Vector3(0f, MarkHeight, BountyRadius),
                        turn * Quaternion.Euler(0f, 45f, 0f), BountyDiamondSize);
                }

                LineRenderer edge = BuildRangeEdge(root.transform, road);

                var view = new SerializedObject(root.GetComponent<DI_BaseView>());
                view.FindProperty("factoryMark").objectReferenceValue = gear;
                view.FindProperty("fortressMark").objectReferenceValue = fortress;
                view.FindProperty("speedMark").objectReferenceValue = speed;
                view.FindProperty("superMark").objectReferenceValue = super;
                view.FindProperty("bountyMark").objectReferenceValue = bounty;
                SerializedProperty warpMarks = view.FindProperty("warpMarks");
                warpMarks.arraySize = DI_WarpStyle.MarkShapes;
                warpMarks.GetArrayElementAtIndex(0).objectReferenceValue = dashes;
                warpMarks.GetArrayElementAtIndex(1).objectReferenceValue = diamonds;
                view.FindProperty("rangeEdge").objectReferenceValue = edge;
                view.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        static Material BuildLabelMaterial(string path, Material font, Color underlay, float underlayDilate, float underlaySoftness) {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(font);
                AssetDatabase.CreateAsset(material, path);
            }
            // Same font atlas, plus a dark outline and a soft dark underlay behind every glyph.
            material.shader = font.shader;
            material.SetTexture(ShaderUtilities.ID_MainTex, font.GetTexture(ShaderUtilities.ID_MainTex));
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, LabelOutlineWidth);
            material.SetColor(ShaderUtilities.ID_OutlineColor, LabelOutlineColor);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, underlay);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, underlayDilate);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, underlaySoftness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Rebuild(Transform parent, string name) {
            Transform old = parent.Find(name);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var mark = new GameObject(name);
            mark.transform.SetParent(parent, false);
            mark.SetActive(false);
            return mark;
        }

        /// <summary>One flat block of a role mark, on the base's emissive material (the view sets its colour).</summary>
        static void MarkPart(Transform parent, Material material, Vector3 position, Quaternion rotation, Vector3 size) {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = "Part";
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = size;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>A closed world-space line; DI_BaseView places its points on the turret's reach.</summary>
        static LineRenderer BuildRangeEdge(Transform root, Material road) {
            Transform oldEdge = root.Find("TurretRange/Edge");
            if (oldEdge != null)
                Object.DestroyImmediate(oldEdge.gameObject);
            GameObject edgeObject = Rebuild(root, "TurretRangeEdge");
            var edge = edgeObject.AddComponent<LineRenderer>();
            edge.useWorldSpace = true;
            edge.loop = true;
            edge.positionCount = RangeEdgeSegments;
            edge.alignment = LineAlignment.View;
            edge.textureMode = LineTextureMode.Stretch;
            edge.sharedMaterial = road;
            edge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            edge.receiveShadows = false;
            return edge;
        }

        /// <summary>
        /// The game's own post-processing: a dark board with bright HDR lines wants far more bloom
        /// intensity than the kit's general moods (Night is the closest), and neutral tonemapping
        /// so team colours stay saturated instead of washing to white.
        /// </summary>
        static VolumeProfile BuildNeonProfile() {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(NeonProfilePath);
            if (profile == null) {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, NeonProfilePath);
            }
            SetOverride<Bloom>(profile, b => {
                // Above 1 plain white (troop counts, labels) stays crisp; only HDR neon blooms.
                b.threshold.Override(1.1f);
                b.intensity.Override(1.3f);
                // A tight glow: wide scatter turned every white base into a grey haze.
                b.scatter.Override(0.55f);
                b.highQualityFiltering.Override(true);
            });
            SetOverride<Tonemapping>(profile, t => t.mode.Override(TonemappingMode.Neutral));
            SetOverride<ColorAdjustments>(profile, c => {
                c.contrast.Override(8f);
                c.saturation.Override(12f);
            });
            SetOverride<Vignette>(profile, v => {
                v.intensity.Override(0.28f);
                v.smoothness.Override(0.5f);
            });
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void SetOverride<T>(VolumeProfile profile, System.Action<T> edit) where T : VolumeComponent {
            if (!profile.TryGet(out T component)) {
                component = profile.Add<T>();
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            edit(component);
            EditorUtility.SetDirty(component);
        }

        /// <summary>Roads, routes and the order arrow draw with the neon line shader (uv.x along the whole line).</summary>
        static void ConfigureLink(Material road) {
            GameObject link = PrefabUtility.LoadPrefabContents(LinkPath);
            try {
                LineRenderer line = link.GetComponent<LineRenderer>()
                    ?? throw new MissingComponentException("DI_Link has no LineRenderer.");
                line.sharedMaterial = road;
                line.textureMode = LineTextureMode.Stretch;
                line.numCapVertices = 4;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                PrefabUtility.SaveAsPrefabAsset(link, LinkPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(link);
            }
        }

        static DI_BoardBackdrop ConfigureBackdrop(GameObject board, Material backdrop) {
            Transform surface = board.transform.Find("Surface")
                ?? throw new MissingReferenceException("DI_Board has no Surface child.");
            surface.GetComponent<Renderer>().sharedMaterial = backdrop;

            var borders = new System.Collections.Generic.List<Renderer>();
            foreach (Transform child in board.transform)
                if (child.name.StartsWith("Border_") && child.TryGetComponent(out Renderer border))
                    borders.Add(border);

            DI_BoardBackdrop component = GetOrAdd<DI_BoardBackdrop>(board);
            var serialized = new SerializedObject(component);
            SerializedProperty list = serialized.FindProperty("borders");
            list.arraySize = borders.Count;
            for (int i = 0; i < borders.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = borders[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        static void ConfigureNeonLook(GameObject board, VolumeProfile profile) {
            Transform child = board.transform.Find(NeonVolumeName);
            if (child == null) {
                child = new GameObject(NeonVolumeName).transform;
                child.SetParent(board.transform, false);
            }
            Volume volume = GetOrAdd<Volume>(child.gameObject);
            volume.isGlobal = true;
            volume.priority = NeonVolumePriority;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            Set(GetOrAdd<DI_NeonLook>(board), "volume", volume);
        }

        /// <summary>Game sounds (Kenney Digital Audio, CC0; see CREDITS.md) on the board's effects component.</summary>
        static DI_BoardFx ConfigureEffects(GameObject board) {
            DI_BoardFx fx = GetOrAdd<DI_BoardFx>(board);
            var serialized = new SerializedObject(fx);
            Sound(serialized, "sendSound", 0.55f, 0.3f, 0.05f, "di_send_1", "di_send_2", "di_send_3");
            Sound(serialized, "captureSound", 0.8f, 0.5f, 0.08f, "di_capture");
            Sound(serialized, "baseLostSound", 0.85f, 0.3f, 0.15f, "di_base_lost");
            // A long minimum interval: a brawl across the board must not zap ten times a second.
            Sound(serialized, "clashSound", 0.5f, 1.5f, 0.2f, "di_clash_1", "di_clash_2");
            Sound(serialized, "eliminationSound", 0.9f, 0.3f, 0.3f, "di_elimination");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return fx;
        }

        static void Sound(SerializedObject owner, string field, float volume, float pitchJitterSemitones,
            float minInterval, params string[] clipNames) {
            SerializedProperty sound = owner.FindProperty(field)
                ?? throw new System.MissingFieldException(owner.targetObject.GetType().Name, field);
            SerializedProperty clips = sound.FindPropertyRelative("clips");
            clips.arraySize = clipNames.Length;
            for (int i = 0; i < clipNames.Length; i++) {
                string path = $"{Audio}/{clipNames[i]}.ogg";
                clips.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path)
                    ?? throw new System.IO.FileNotFoundException("Dot Invaders sound is missing.", path);
            }
            sound.FindPropertyRelative("volume").floatValue = volume;
            sound.FindPropertyRelative("pitchJitterSemitones").floatValue = pitchJitterSemitones;
            sound.FindPropertyRelative("minInterval").floatValue = minInterval;
        }

        static T GetOrAdd<T>(GameObject target) where T : Component =>
            target.TryGetComponent(out T existing) ? existing : target.AddComponent<T>();


        // --- HUD ----------------------------------------------------------------------------

        static DI_HUD BuildHud() {
            // Below the shared top bar (50); the board is the game, so the HUD stays thin.
            RectTransform root = HudKit.Canvas("DI_HUD", 15);
            DI_HUD hud = root.gameObject.AddComponent<DI_HUD>();

            // Between matches the board dims behind the banner, results, vote and timeline (first child, so
            // every HUD piece draws over it).
            RectTransform scrim = UIKit.Fill(root, "EndScrim");
            UIKit.Paint(scrim.gameObject.AddComponent<Image>(), UIColorRole.Scrim, EndScrimOpacity).raycastTarget = false;
            Set(hud, "endScrim", HudKit.Popup(scrim, false));

            // Status strip under the top bar: team, clock, bases, troops.
            RectTransform strip = UIKit.Pinned(root, "Status", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(560f, 44f));
            HudKit.Glass(strip, 22f);
            UIKit.Row(strip.gameObject, 4f, new RectOffset(6, 10, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(strip.gameObject, true, false);
            HudKit.Emblem(strip, "Team", "hub", 34f, Color.cyan, out Image teamDisc, out _);
            TextMeshProUGUI teamName = UIKit.Text(strip, "TeamName", "Cyan team", UIText.Strong);
            UIKit.Size(teamName, 110f, -1f);
            Divider(strip);
            HudChip clock = Bare(HudKit.Chip(strip, "Clock", "timer", "3:00", Muted, 34f));
            GameObject clockDivider = Divider(strip);
            HudChip bases = Bare(HudKit.Chip(strip, "Bases", "castle", "0", Muted, 34f));
            HudChip troops = Bare(HudKit.Chip(strip, "Troops", "meeple_army", "0", Muted, 34f));
            // The board's name is in the shared top bar, so the strip does not repeat it.

            DI_PowerBar power = BuildPowerBar(root);
            Set(hud, "baseInfo", BuildBaseInfo(root));

            // Controls reminder, bottom centre, quiet.
            RectTransform controls = UIKit.Pinned(root, "Controls", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(200f, 36f));
            HudKit.Glass(controls, 18f, 0.8f);
            UIKit.Row(controls.gameObject, 14f, new RectOffset(12, 16, 0, 0), TextAnchor.MiddleLeft);
            UIKit.FitContent(controls.gameObject, true, false);
            // Two hints only: the base hover card explains the bases, the perk chip shows its own key, and Esc/box select are found by playing.
            // Key caps hold keys and buttons only; the verb goes in the action text.
            Hint(controls, "LMB", "Drag to send troops");
            Hint(controls, "RMB", "Stop a base sending");
            HudPopup controlsPopup = HudKit.Popup(controls, true);

            HudBanner banner = HudKit.Banner(root, "MatchEnd", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), 540f, "laurels_trophy", Color.cyan, 64f);  // no kicker line: the icon and VICTORY/DEFEAT say it all

            BuildCommander(root, hud);
            Set(hud, "perkPanel", BuildPerkPanel(root));
            Set(hud, "shopPanel", ShopPanelAuthoring.AddTo(root, DI_Shop.Catalog));
            Set(hud, "timeline", BuildTimeline(root));
            Set(hud, "standings", BuildStandings(root));
            BuildBoardVote(root, banner);
            // The kit's level chip, challenges, toasts and summary card, at the kit's default placements.
            RetentionHud retention = RetentionHudAuthoring.AddTo(root);
            // The results card stays up through the vote (the HUD hides it when the next board starts); timing
            // out after 9 s left a defeat with no results on screen.
            var retentionSettings = new SerializedObject(retention);
            retentionSettings.FindProperty("feel.autoHideSeconds").floatValue = 0f;
            retentionSettings.ApplyModifiedPropertiesWithoutUndo();
            Set(hud, "retention", retention);
            RetentionSummaryCard summaryCard = retention.GetComponentInChildren<RetentionSummaryCard>(true);
            // The banner is gone before the card opens, so the card carries the placement ("3rd of 5") and the
            // rating change; both are left out by default in the kit.
            summaryCard.showTitle = true;
            summaryCard.showInfoLines = true;
            summaryCard.nextUnlockFormat = "Next: {1} at Level {0}";
            // The left column, beside the board (not over its edge bases), its top level with the timeline's.
            var summaryRect = (RectTransform)summaryCard.transform;
            summaryRect.anchorMin = summaryRect.anchorMax = new Vector2(0f, 0.5f);
            summaryRect.pivot = new Vector2(0f, 1f);
            summaryRect.anchoredPosition = new Vector2(SideGutter, SideColumnTop);
            summaryRect.sizeDelta = new Vector2(SummaryCardWidth, summaryRect.sizeDelta.y);
            Set(hud, "summaryCard", summaryCard);
            // Timeline first: the results card and the vote line their tops up with it.
            var aligned = new SerializedObject(hud);
            SerializedProperty tops = aligned.FindProperty("alignedTops");
            RectTransform[] topCards = {
                (RectTransform)hud.GetComponentInChildren<DI_MatchTimeline>(true).transform, summaryRect,
                (RectTransform)root.Find("BoardVote"),
            };
            tops.arraySize = topCards.Length;
            for (int i = 0; i < topCards.Length; i++) tops.GetArrayElementAtIndex(i).objectReferenceValue = topCards[i];
            aligned.ApplyModifiedPropertiesWithoutUndo();

            Set(hud, "teamDisc", teamDisc);
            Set(hud, "teamName", teamName);
            Set(hud, "clock", clock);
            Set(hud, "clockDivider", clockDivider);
            Set(hud, "bases", bases);
            Set(hud, "troops", troops);
            Set(hud, "powerBar", power);
            Set(hud, "controls", controlsPopup);
            Set(hud, "banner", banner);
            Set(hud, "victoryIcon", HudKit.Icon("laurels_trophy"));
            Set(hud, "defeatIcon", HudKit.Icon("tombstone"));
            Set(hud, "drawIcon", HudKit.Icon("crossed_swords"));
            UseTruncateOverflow(root);
            return UIKit.SavePrefab(root.gameObject, HudPath).GetComponent<DI_HUD>();
        }

        /// <summary>
        /// The Overdrive key cap's charge display: a bolt that stands in for the key letter while Overdrive
        /// charges or runs, and a radial shade over both for the share of the wait (or boost) left.
        /// </summary>
        /// <summary>The icon of the perk that grants <paramref name="kind"/>, so the cap shows what the shop card showed.</summary>
        static string AbilityPerkIcon(DI_AbilityKind kind) {
            foreach (DI_PerkDefinition perk in DI_Perks.All)
                if (perk.Effects.ability == kind)
                    return perk.Icon;
            throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "No perk grants this ability.");
        }

        static void AddAbilitySweep(Image face, out TMP_Text letter, out Image icon, out Image sweep) {
            RectTransform cap = face.rectTransform;
            letter = cap.Find("Letter").GetComponent<TMP_Text>();
            float size = cap.GetComponent<LayoutElement>().preferredWidth;

            icon = UIKit.Icon(cap, "bolt", Mathf.Round(size * 0.9f), UIColorRole.OnAccent);
            UIKit.Center(icon.rectTransform);
            icon.gameObject.SetActive(false);

            // The rounded sprite drawn Filled is a disc, so it is drawn past the cap and clipped to the cap's own shape.
            cap.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            RectTransform shade = UIKit.Node(cap, "Sweep");
            UIKit.Center(shade);
            shade.sizeDelta = Vector2.one * Mathf.Ceil(size * 1.5f);
            sweep = shade.gameObject.AddComponent<Image>();
            sweep.sprite = face.sprite;
            sweep.type = Image.Type.Filled;
            sweep.fillMethod = Image.FillMethod.Radial360;
            sweep.fillOrigin = (int)Image.Origin360.Top;
            sweep.fillClockwise = true;
            sweep.fillAmount = 1f;
            sweep.color = new Color(0.03f, 0.04f, 0.07f, 0.7f);
            sweep.raycastTarget = false;
            shade.gameObject.SetActive(false);
        }

        /// <summary>Bottom right: the ability prompt over the perks button and the rank chip.</summary>
        static void BuildCommander(RectTransform root, DI_HUD hud) {
            RectTransform commander = UIKit.Pinned(root, "Commander", CommanderAnchor, CommanderOffset, new Vector2(320f, 90f));
            UIKit.Column(commander.gameObject, 8f, null, TextAnchor.LowerRight).childForceExpandWidth = false;
            UIKit.FitContent(commander.gameObject, true, true);

            RectTransform ability = HudKit.KeyPrompt(commander, "Overdrive", DI_HudKeys.Ability, "Overdrive ready", OverdriveColor,
                out TMP_Text abilityLabel, out Image abilityKey, CommanderChipHeight);
            ability.GetComponent<Image>().raycastTarget = true;
            Button abilityButton = UIKit.Clickable(ability, CommanderChipHeight * 0.5f);
            HudPopup abilityPopup = HudKit.Popup(ability, false);
            AddAbilitySweep(abilityKey, out TMP_Text abilityLetter, out Image abilityIcon, out Image abilitySweep);

            // The send amount gets its own row: beside the perks and rank it ran into the controls hint.
            HudChip send = HudKit.Chip(commander, "SendAmount", "rally_troops", "Send all", PerkAccent, CommanderChipHeight);
            send.background.raycastTarget = true;
            HudKit.KeyCap(send.transform, DI_HudKeys.SendAmounts);
            Button sendButton = UIKit.Clickable((RectTransform)send.transform, CommanderChipHeight * 0.5f);

            RectTransform profile = UIKit.Node(commander, "Profile");
            UIKit.Row(profile.gameObject, 8f, null, TextAnchor.MiddleRight);
            UIKit.FitContent(profile.gameObject, true, false);
            HudChip perks = HudKit.Chip(profile, "Perks", "star", "Perks 0/1", PerkAccent, CommanderChipHeight);
            perks.background.raycastTarget = true;
            HudKit.KeyCap(perks.transform, DI_HudKeys.Perks);
            Button perksButton = UIKit.Clickable((RectTransform)perks.transform, CommanderChipHeight * 0.5f);
            HudChip rank = HudKit.Chip(profile, "Rank", "military_tech", "Bronze III  1000", Color.white, CommanderChipHeight);
            rank.label.richText = true;

            Set(hud, "commander", commander);
            Set(hud, "ability", abilityPopup);
            Set(hud, "abilityButton", abilityButton);
            Set(hud, "abilityKey", abilityKey);
            Set(hud, "abilityLabel", abilityLabel);
            Set(hud, "abilityKeyLetter", abilityLetter);
            Set(hud, "abilityIcon", abilityIcon);
            Set(hud, "overdriveIcon", HudKit.Icon(AbilityPerkIcon(DI_AbilityKind.Overdrive)));
            Set(hud, "rallyIcon", HudKit.Icon(AbilityPerkIcon(DI_AbilityKind.RallyCry)));
            Set(hud, "bulwarkIcon", HudKit.Icon(AbilityPerkIcon(DI_AbilityKind.Bulwark)));
            Set(hud, "blitzIcon", HudKit.Icon(AbilityPerkIcon(DI_AbilityKind.Blitz)));
            Set(hud, "abilitySweep", abilitySweep);
            Set(hud, "perks", perks);
            Set(hud, "perksButton", perksButton);
            Set(hud, "rank", rank);
            Set(hud, "sendAmount", send);
            Set(hud, "sendAmountButton", sendButton);
        }

        /// <summary>
        /// Top right, where the shared player list sat: every team ranked by match power, bots included.
        /// See-through like the other in-play cards; it stays up between matches.
        /// </summary>
        static DI_Standings BuildStandings(RectTransform root) {
            RectTransform card = HudKit.Card(root, "Standings", Vector2.one, StandingsOffset, new Vector2(StandingsWidth, 200f), seeThrough: true);
            card.pivot = Vector2.one;
            UIKit.Column(card.gameObject, 2f, new RectOffset(8, 8, 8, 8));
            UIKit.FitContent(card.gameObject, false, true);
            HudRows rows = HudKit.Table(card, "Rows", new[] {
                new HudKit.Column("#", 16f, TextAlignmentOptions.MidlineRight),
                new HudKit.Column("Standings"),
                new HudKit.Column("Bases", 44f, TextAlignmentOptions.MidlineRight),
                new HudKit.Column("Power", 48f, TextAlignmentOptions.MidlineRight),
            }, StandingsRowHeight);
            // A plain team-coloured dot leads each row (players and bots alike).
            Image dot = rows.template.icon;
            dot.sprite = UIKit.Theme.roundedSprite;
            dot.type = Image.Type.Sliced;
            dot.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / (StandingsDotSize * 0.5f);
            HudKit.Fixed(dot.rectTransform, StandingsDotSize, StandingsDotSize);
            foreach (TMP_Text cell in rows.template.cells) cell.fontSize = UIKit.Theme.smallFontSize + 1f;

            DI_Standings standings = card.gameObject.AddComponent<DI_Standings>();
            Set(standings, "popup", card.GetComponent<HudPopup>());
            Set(standings, "rows", rows);
            return standings;
        }

        /// <summary>The end-of-match timeline: a card with each team's power share over the match.</summary>
        static DI_MatchTimeline BuildTimeline(RectTransform root) {
            RectTransform card = HudKit.Card(root, "MatchTimeline", TimelineAnchor, TimelineOffset,
                new Vector2(TimelineGraphSize.x + 36f, 220f));
            card.pivot = new Vector2(1f, 1f);
            UIKit.Column(card.gameObject, 8f, new RectOffset(18, 18, 14, 16));
            UIKit.FitContent(card.gameObject, false, true);
            HudKit.AccentStripe(card, TimelineAccent);

            RectTransform header = UIKit.Node(card, "Header");
            UIKit.Row(header.gameObject, 10f, null, TextAnchor.MiddleLeft);
            HudKit.Icon(header, "trending_up", 22f, TimelineAccent);
            TextMeshProUGUI title = UIKit.Text(header, "Title", "Power over time", UIText.Strong);
            UIKit.Size(title, -1f, -1f, 1f);

            RectTransform plot = UIKit.Node(card, "Graph");
            HudKit.Fixed(plot, TimelineGraphSize.x, TimelineGraphSize.y);
            UIKit.Rounded(plot, UIColorRole.SurfaceInset, 6f, raycast: false);
            RectTransform area = UIKit.Fill(plot, "Area", 2f, 2f, 2f, 2f);
            DI_PowerGraph graph = area.gameObject.AddComponent<DI_PowerGraph>();
            graph.raycastTarget = false;

            RectTransform axis = UIKit.Node(card, "Axis");
            UIKit.Row(axis.gameObject, 0f, null, TextAnchor.MiddleLeft);
            TextMeshProUGUI start = UIKit.Text(axis, "Start", "0:00", UIText.Caption, UIColorRole.TextMuted);
            UIKit.Size(start, -1f, -1f, 1f);
            TextMeshProUGUI end = UIKit.Text(axis, "End", "8:00", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);
            UIKit.Size(end, -1f, -1f, 1f);

            TextMeshProUGUI summary = UIKit.Text(card, "Summary", "Peak 40%", UIText.Small, UIColorRole.TextSecondary);
            summary.richText = true;
            summary.textWrappingMode = TextWrappingModes.Normal;

            DI_MatchTimeline timeline = card.gameObject.AddComponent<DI_MatchTimeline>();
            Set(timeline, "popup", card.GetComponent<HudPopup>());
            Set(timeline, "graph", graph);
            Set(timeline, "endLabel", end);
            Set(timeline, "summary", summary);
            return timeline;
        }

        /// <summary>The perk picker: a card above the commander cluster with one template row, cloned per perk at runtime.</summary>
        // --- Board vote -----------------------------------------------------------------------

        /// <summary>
        /// The between-match board vote: a centred card with one tile per board (picture, name,
        /// numbers, votes). DI_BoardVote sits on the HUD root, which stays active while the card is hidden.
        /// </summary>
        static void BuildBoardVote(RectTransform root, HudBanner banner) {
            RectTransform card = HudKit.Card(root, "BoardVote", new Vector2(0.5f, 0.5f), BoardVoteOffset, new Vector2(BoardVoteTileWidth * 3f, 420f));
            UIKit.Column(card.gameObject, 12f, new RectOffset(18, 18, 14, 16));
            UIKit.FitContent(card.gameObject, true, true);
            HudKit.AccentStripe(card, PerkAccent);

            RectTransform header = UIKit.Node(card, "Header");
            UIKit.Row(header.gameObject, 10f, null, TextAnchor.MiddleLeft);
            HudKit.Icon(header, "explore", 26f, PerkAccent);
            TextMeshProUGUI title = UIKit.Text(header, "Title", DI_BoardLayouts.VoteTitle, UIText.Title);
            UIKit.Size(title, -1f, -1f, 1f);
            HudChip timer = HudKit.Chip(header, "Timer", "timer", "12s", PerkAccent);

            RectTransform tiles = UIKit.Node(card, "Tiles");
            UIKit.Row(tiles.gameObject, 12f, null, TextAnchor.UpperCenter);
            DI_BoardVoteTile template = BuildBoardVoteTile(tiles);

            TextMeshProUGUI hint = UIKit.Text(card, "Hint", "Click a board to vote", UIText.Small, UIColorRole.TextSecondary, TextAlignmentOptions.Center);

            DI_BoardVote vote = root.gameObject.AddComponent<DI_BoardVote>();
            Set(vote, "popup", card.GetComponent<HudPopup>());
            Set(vote, "tileTemplate", template);
            Set(vote, "timerText", timer.label);
            Set(vote, "hintText", hint);
            Set(vote, "resultBanner", banner);
        }

        const string RingSpritePath = Root + "/Client/Sprites/DI_Ring.png";
        // DI_Ring.png: 64 px, corner radius 24 px, 4 px stroke (2 px at the 12 px radius tiles use).
        const float RingSpriteRadius = 24f;
        const int RingSpriteBorder = 28;

        /// <summary>The rounded outline sprite, imported as a sliced sprite on first use.</summary>
        static Sprite RingSprite() {
            var importer = (TextureImporter)AssetImporter.GetAtPath(RingSpritePath);
            if (importer == null)
                throw new System.IO.FileNotFoundException("Missing ring sprite", RingSpritePath);
            var border = Vector4.one * RingSpriteBorder;
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != border || importer.mipmapEnabled) {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(RingSpritePath);
        }

        static DI_BoardVoteTile BuildBoardVoteTile(RectTransform parent) {
            RectTransform rect = UIKit.Node(parent, "BoardTemplate");
            UIKit.Size(rect, BoardVoteTileWidth);
            UIKit.Rounded(rect, UIColorRole.SurfaceInset, 12f);
            UIKit.Column(rect.gameObject, 4f, new RectOffset(8, 8, 8, 10), TextAnchor.UpperLeft);

            // Your vote: an accent outline round the tile (a ring sprite, so the corners stay round) over a faint
            // tint, both behind the picture and text. A tint strong enough to read on its own washed the text out.
            RectTransform frame = UIKit.Fill(rect, "Selected");
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Image selected = frame.gameObject.AddComponent<Image>();
            selected.sprite = RingSprite();
            selected.type = Image.Type.Sliced;
            selected.fillCenter = false;
            selected.pixelsPerUnitMultiplier = RingSpriteRadius / 12f;
            selected.raycastTarget = false;
            selected.color = PerkAccent;
            Image tint = UIKit.Rounded(UIKit.Fill(frame, "Tint"), UIColorRole.Accent, 12f, raycast: false);
            Object.DestroyImmediate(tint.GetComponent<UIThemeColor>());
            tint.color = new Color(PerkAccent.r, PerkAccent.g, PerkAccent.b, 0.08f);
            frame.gameObject.SetActive(false);
            Image leader = HudKit.AccentStripe(rect, PerkAccent);

            RectTransform picture = UIKit.Node(rect, "Preview");
            float pictureWidth = BoardVoteTileWidth - 16f;
            HudKit.Fixed(picture, pictureWidth, Mathf.Round(pictureWidth * DI_Arena.HalfHeight / DI_Arena.HalfWidth));
            RawImage preview = picture.gameObject.AddComponent<RawImage>();
            preview.raycastTarget = false;

            TextMeshProUGUI name = UIKit.Text(rect, "Title", "Board", UIText.Strong);
            // The tagline is the one line that says how the board plays.
            TextMeshProUGUI tagline = UIKit.Text(rect, "Tagline", "Hold the bridges.", UIText.Small, UIColorRole.TextSecondary);
            TextMeshProUGUI stats = UIKit.Text(rect, "Stats", "32 bases  ·  8 min  ·  4 bots", UIText.Small, UIColorRole.TextMuted);
            TextMeshProUGUI votes = UIKit.Text(rect, "Votes", "0 votes", UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.MidlineRight);
            Object.DestroyImmediate(votes.GetComponent<UIThemeColor>());
            votes.color = PerkAccent;
            Button button = UIKit.Clickable(rect, 12f);

            DI_BoardVoteTile tile = rect.gameObject.AddComponent<DI_BoardVoteTile>();
            Set(tile, "button", button);
            Set(tile, "preview", preview);
            Set(tile, "title", name);
            Set(tile, "tagline", tagline);
            Set(tile, "stats", stats);
            Set(tile, "votes", votes);
            Set(tile, "selectedFrame", selected);
            Set(tile, "leaderMark", leader);
            return tile;
        }

        static DI_PerkPanel BuildPerkPanel(RectTransform root) {
            RectTransform card = HudKit.Card(root, "PerkPanel", CommanderAnchor, PerkPanelOffset, new Vector2(PerkPanelWidth, 480f));
            UIKit.Column(card.gameObject, 8f, new RectOffset(18, 18, 14, 16));
            UIKit.FitContent(card.gameObject, false, true);
            HudKit.AccentStripe(card, PerkAccent);

            RectTransform header = UIKit.Node(card, "Header");
            UIKit.Row(header.gameObject, 10f, null, TextAnchor.MiddleLeft);
            HudKit.Icon(header, "star", 24f, PerkAccent);
            TextMeshProUGUI title = UIKit.Text(header, "Title", "Perks", UIText.Title);
            UIKit.Size(title, -1f, -1f, 1f);
            HudKit.KeyCap(header, DI_HudKeys.Perks);
            TextMeshProUGUI slots = UIKit.Text(card, "Slots", "1 / 1 slots", UIText.Small, UIColorRole.TextSecondary);
            slots.textWrappingMode = TextWrappingModes.Normal;

            RectTransform rows = UIKit.Node(card, "Rows");
            UIKit.Column(rows.gameObject, 6f);
            DI_PerkRow template = BuildPerkRow(rows);

            DI_PerkPanel panel = card.gameObject.AddComponent<DI_PerkPanel>();
            Set(panel, "popup", card.GetComponent<HudPopup>());
            Set(panel, "frame", card);
            Set(panel, "rowTemplate", template);
            Set(panel, "slotsText", slots);
            var serialized = new SerializedObject(panel);
            SerializedProperty icons = serialized.FindProperty("icons");
            icons.ClearArray();
            foreach (DI_PerkDefinition perk in DI_Perks.All) {
                if (perk.IsShopPerk)
                    continue;
                icons.InsertArrayElementAtIndex(icons.arraySize);
                SerializedProperty entry = icons.GetArrayElementAtIndex(icons.arraySize - 1);
                entry.FindPropertyRelative("id").stringValue = perk.Id;
                entry.FindPropertyRelative("sprite").objectReferenceValue = HudKit.Icon(perk.Icon);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        static DI_PerkRow BuildPerkRow(RectTransform parent) {
            RectTransform rect = UIKit.Node(parent, "PerkTemplate");
            // A minimum height only: a long description wraps and the row grows with it.
            rect.gameObject.AddComponent<LayoutElement>().minHeight = PerkRowHeight;
            UIKit.Rounded(rect, UIColorRole.SurfaceInset, 10f);
            UIKit.Row(rect.gameObject, 12f, new RectOffset(14, 12, 6, 6), TextAnchor.MiddleLeft);
            CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
            Image mark = HudKit.AccentStripe(rect, PerkAccent, 4f, left: true);

            Image icon = HudKit.Icon(rect, "bolt", 30f, PerkAccent);
            RectTransform text = UIKit.Node(rect, "Text");
            UIKit.Column(text.gameObject, 2f, null, TextAnchor.MiddleLeft);
            UIKit.Size(text, -1f, -1f, 1f);
            TextMeshProUGUI title = UIKit.Text(text, "Title", "Perk", UIText.Strong);
            TextMeshProUGUI description = UIKit.Text(text, "Description", "What it does.", UIText.Small, UIColorRole.TextSecondary);
            description.textWrappingMode = TextWrappingModes.Normal;
            TextMeshProUGUI status = UIKit.Text(rect, "Status", "Level 2", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);
            Object.DestroyImmediate(status.GetComponent<UIThemeColor>());
            UIKit.Size(status, PerkStatusWidth);
            Button button = UIKit.Clickable(rect, 10f);

            DI_PerkRow row = rect.gameObject.AddComponent<DI_PerkRow>();
            Set(row, "button", button);
            Set(row, "icon", icon);
            Set(row, "title", title);
            Set(row, "description", description);
            Set(row, "status", status);
            Set(row, "equippedMark", mark);
            Set(row, "group", group);
            return row;
        }

        /// <summary>
        /// The HUD font has no ellipsis glyph, so TMP fell back to Truncate at runtime with a console warning
        /// for every ellipsis label. Truncate is set up front instead.
        /// </summary>
        static void UseTruncateOverflow(Component root) {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                if (text.overflowMode == TextOverflowModes.Ellipsis)
                    text.overflowMode = TextOverflowModes.Truncate;
        }

        /// <summary>Power shares under the status strip, with the hover card under the bar.</summary>
        static DI_PowerBar BuildPowerBar(RectTransform root) {
            RectTransform frame = UIKit.Pinned(root, "Power", new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(PowerBarWidth, 30f));
            DI_PowerBar power = frame.gameObject.AddComponent<DI_PowerBar>();
            // A word, not a lone bolt: the bar is the score, and says so.
            TextMeshProUGUI name = UIKit.Text(frame, "Label", "POWER", UIText.Caption, UIColorRole.TextMuted, TextAlignmentOptions.MidlineRight);
            name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            name.rectTransform.pivot = new Vector2(1f, 0.5f);
            name.rectTransform.sizeDelta = new Vector2(80f, 20f);
            name.rectTransform.anchoredPosition = new Vector2(-12f, 0f);

            RectTransform track = UIKit.Fill(frame, "Track");
            HudKit.Glass(track, 15f);
            RectTransform lanes = UIKit.Fill(track, "Segments", 3f, 3f, 3f, 3f);
            RectTransform template = UIKit.Fill(lanes, "SegmentTemplate");
            Image fill = UIKit.Rounded(template, UIColorRole.Accent, 12f, raycast: false);
            Object.DestroyImmediate(fill.GetComponent<UIThemeColor>());
            TextMeshProUGUI percent = UIKit.Text(template, "Percent", "50%", UIText.Caption, UIColorRole.OnAccent, TextAlignmentOptions.Center);
            Object.DestroyImmediate(percent.GetComponent<UIThemeColor>());
            percent.characterSpacing = 0f;
            // Caption size was ~8 px on screen at 1x; the shares are the bar's whole point.
            percent.fontSize = PowerShareFontSize;
            percent.fontStyle = FontStyles.Bold;
            percent.overflowMode = TextOverflowModes.Masking;
            UIKit.Stretch(percent.rectTransform);
            // Your segment: a white bar just under it (inside, it struck through the percentage), shown by
            // DI_PowerBar for your team only.
            RectTransform you = UIKit.Node(template, "You");
            you.anchorMin = new Vector2(0f, 0f);
            you.anchorMax = new Vector2(1f, 0f);
            you.pivot = new Vector2(0.5f, 1f);
            you.sizeDelta = new Vector2(-8f, 3f);
            you.anchoredPosition = new Vector2(0f, -3f);
            Image youBar = UIKit.Rounded(you, UIColorRole.TextPrimary, 1.5f, raycast: false);
            youBar.raycastTarget = false;
            you.gameObject.SetActive(false);

            // How the bar decides the match, at its right end for the first seconds of a match (under it, it hid
            // the board's top row).
            RectTransform rule = UIKit.Pinned(root, "PowerRule", new Vector2(0.5f, 1f), new Vector2(PowerBarWidth * 0.5f + 12f, -113f), new Vector2(360f, 28f));
            rule.pivot = new Vector2(0f, 1f);
            HudKit.Glass(rule, 14f, 0.85f);
            UIKit.Row(rule.gameObject, 8f, new RectOffset(14, 14, 0, 0), TextAnchor.MiddleCenter);
            UIKit.FitContent(rule.gameObject, true, false);
            UIKit.Icon(rule, "emoji_events", 16f, UIColorRole.TextSecondary);
            UIKit.Text(rule, "Text", "Most power wins · Ties: most bases", UIText.Small, UIColorRole.TextSecondary);
            HudPopup rulePopup = HudKit.Popup(rule, false);

            RectTransform card = HudKit.Card(root, "PowerDetails", new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(380f, 170f), popup: false);
            UIKit.Column(card.gameObject, 8f, new RectOffset(18, 18, 14, 16));
            UIKit.FitContent(card.gameObject, false, true);
            RectTransform header = UIKit.Node(card, "Header");
            UIKit.Row(header.gameObject, 10f, null, TextAnchor.MiddleLeft);
            RectTransform swatch = UIKit.Node(header, "Swatch");
            UIKit.Size(swatch, 14f, 14f);
            Image swatchImage = UIKit.Rounded(swatch, UIColorRole.Accent, 7f, raycast: false);
            Object.DestroyImmediate(swatchImage.GetComponent<UIThemeColor>());
            TextMeshProUGUI title = UIKit.Text(header, "Team", "Cyan team", UIText.Strong);
            title.richText = true;
            TextMeshProUGUI body = UIKit.Text(card, "Details", string.Empty, UIText.Body);
            body.richText = true;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 6f;

            Set(power, "bar", frame);
            Set(power, "segmentTemplate", fill);
            Set(power, "tooltip", card);
            Set(power, "tooltipSwatch", swatchImage);
            Set(power, "tooltipTitle", title);
            Set(power, "tooltipBody", body);
            Set(power, "ruleHint", rulePopup);
            return power;
        }

        /// <summary>The base card that follows the pointer: swatch and name, then what the base does and who holds it.</summary>
        const float BaseInfoTitleHeight = 22f;

        static DI_BaseInfoCard BuildBaseInfo(RectTransform root) {
            RectTransform card = HudKit.Card(root, "BaseInfo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BaseInfoWidth, 120f), popup: false);
            UIKit.Column(card.gameObject, 6f, new RectOffset(16, 16, 12, 14));
            UIKit.FitContent(card.gameObject, false, true);
            RectTransform header = UIKit.Node(card, "Header");
            UIKit.Row(header.gameObject, 10f, null, TextAnchor.MiddleLeft);
            RectTransform swatch = UIKit.Node(header, "Swatch");
            UIKit.Size(swatch, 12f, 12f);
            Image swatchImage = UIKit.Rounded(swatch, UIColorRole.Accent, 6f, raycast: false);
            Object.DestroyImmediate(swatchImage.GetComponent<UIThemeColor>());
            TextMeshProUGUI title = UIKit.Text(header, "Name", "Fortress", UIText.Strong);
            // A fixed height: the row's max height would otherwise be the 12 px swatch's, clipping the title away.
            UIKit.Size(title, -1f, BaseInfoTitleHeight, 1f);
            TextMeshProUGUI body = UIKit.Text(card, "Details", "Attackers need ×2 troops to take it.", UIText.Small, UIColorRole.TextSecondary);
            body.richText = true;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 4f;
            foreach (Graphic graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

            DI_BaseInfoCard info = card.gameObject.AddComponent<DI_BaseInfoCard>();
            Set(info, "card", card);
            Set(info, "swatch", swatchImage);
            Set(info, "title", title);
            Set(info, "body", body);
            card.gameObject.SetActive(false);
            return info;
        }

        static void Hint(Transform parent, string key, string action) {
            RectTransform hint = UIKit.Node(parent, key);
            UIKit.Row(hint.gameObject, 6f, null, TextAnchor.MiddleLeft);
            HudKit.KeyCap(hint, key);
            UIKit.Text(hint, "Action", action, UIText.Small, UIColorRole.TextSecondary);
        }

        static GameObject Divider(Transform parent) {
            RectTransform line = UIKit.Node(parent, "Divider");
            UIKit.Size(line, 1f, 24f);
            UIKit.Paint(line.gameObject.AddComponent<Image>(), UIColorRole.Stroke).raycastTarget = false;
            return line.gameObject;
        }

        /// <summary>A chip without its own background, for use inside a strip that already has one.</summary>
        static HudChip Bare(HudChip chip) {
            chip.background.enabled = false;
            return chip;
        }

        static void Set(Object target, string field, Object value) {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
                throw new System.MissingFieldException(target.GetType().Name, field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
