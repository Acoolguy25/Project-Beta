using System;
using UnityEngine;
#if !UNITY_SERVER
using RyanAssets.GameFeel;
using TMPro;
#endif

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// One base on the board: team-coloured neon body and ring, troop count, role mark and label
    /// (speed, factory, fortress), super-base meter, turret, its range and its shots. Presentation
    /// only; fed by <see cref="DI_ClientController"/> from each server snapshot. The role marks, the
    /// range outline and the outlined label material are authored onto DI_Base.prefab by DI_Authoring.
    /// </summary>
    public sealed class DI_BaseView : MonoBehaviour {
#if !UNITY_SERVER
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>How a special base labels itself and colours its role mark.</summary>
        [Serializable]
        public sealed class RoleStyle {
            [Tooltip("The label. {0} the live rule multiplier (\"×{0} troops\" reads ×2 troops), so a factory and a fortress never both just say x2.")]
            public string label = string.Empty;
            public Color labelColor = Color.white;
            [Tooltip("Colour of the role mark around the base (gear teeth, fortress walls); it stays the same whoever holds the base.")]
            public Color markColor = Color.white;
            [Tooltip("Mark brightness swing, 0 = steady.")]
            [Range(0f, 1f)] public float pulseAmount = 0.2f;
            [Min(0f)] public float pulseSpeed = 0.4f;
        }

        [Header("Glow")]
        [Tooltip("Body emission as a multiple of the team colour. Needs _EMISSION on DI_Base.mat (DI_Authoring).")]
        [SerializeField, Min(0f)] float bodyGlow = 0.9f;
        [Tooltip("Body emission of a neutral base, so held bases stand out.")]
        [SerializeField, Min(0f)] float neutralBodyGlow = 0.1f;
        [Tooltip("Body colour of a neutral base: a dim slate, so the bases nobody holds are never the brightest thing on the board.")]
        [SerializeField] Color neutralBodyColor = new(0.29f, 0.32f, 0.39f);
        [SerializeField] Color countColor = Color.white;
        [SerializeField] Color neutralCountColor = new(0.79f, 0.81f, 0.85f);
        [Tooltip("Ring brightness multiplier; above 1 blooms.")]
        [SerializeField, Min(0f)] float ringGlow = 2.2f;
        [Tooltip("Ring brightness while selected or hovered: kept low so the white ring never blooms over the count.")]
        [SerializeField, Min(0f)] float selectedRingGlow = 1.2f;
        [SerializeField] Color selectedRingColor = Color.white;
        [Tooltip("Ring of the bases you can send to while dragging. Kept a cool white so it never reads as the yellow team.")]
        [SerializeField] Color neighborRingColor = new(0.8f, 0.88f, 1f);

        [Header("Roles")]
        // Role colours stay out of the team palette: steel for the factory and speed base, periwinkle for the
        // fortress, gold only for bounties. A gold factory beside a yellow team read as yellow-owned.
        [SerializeField] RoleStyle speedStyle = new() {
            label = "+speed", labelColor = new Color(0.72f, 0.8f, 0.88f), markColor = new Color(0.62f, 0.71f, 0.78f),
            pulseAmount = 0f, pulseSpeed = 0f,
        };
        [SerializeField] RoleStyle factoryStyle = new() {
            label = "×{0} troops", labelColor = new Color(0.78f, 0.85f, 0.91f),
            markColor = new Color(0.46f, 0.54f, 0.62f), pulseAmount = 0.2f, pulseSpeed = 0.9f,
        };
        [SerializeField] RoleStyle fortressStyle = new() {
            label = "×{0} defence", labelColor = new Color(0.74f, 0.8f, 1f),
            markColor = new Color(0.46f, 0.54f, 0.84f), pulseAmount = 0f, pulseSpeed = 0f,
        };
        [Tooltip("Label of a super base (a plain base that charges); its meter sits on the other side of the count. Mint: gold is the bounty's and the yellow team's.")]
        [SerializeField] RoleStyle superStyle = new() {
            label = "super", labelColor = new Color(0.62f, 1f, 0.88f), pulseAmount = 0f, pulseSpeed = 0f,
        };

        [Header("Role marks")]
        [Tooltip("Gear teeth around a factory (children authored by DI_Authoring).")]
        [SerializeField] GameObject factoryMark;
        [Tooltip("Walls and towers around a fortress (children authored by DI_Authoring).")]
        [SerializeField] GameObject fortressMark;
        [Tooltip("Chevrons round a speed base (children authored by DI_Authoring).")]
        [SerializeField] GameObject speedMark;
        [Tooltip("Charge meter of a super base: arc segments over the base, lit left to right (children authored by DI_Authoring).")]
        [SerializeField] GameObject superMark;
        [Tooltip("Degrees per second a held speed base's chevrons turn round the base (0: the \">>\" stays on top, where it reads best from the tilted camera).")]
        [SerializeField] float speedMarkSpin = 0f;
        [Tooltip("Unlit segments of the super charge arc.")]
        [SerializeField] Color superDimColor = new(0.16f, 0.32f, 0.28f);
        [Tooltip("Brightness of lit super segments; above 1 blooms.")]
        [SerializeField, Min(0f)] float superSegmentGlow = 1.4f;
        [Tooltip("Brightness multiplier of the role marks; above 1 blooms.")]
        [SerializeField, Min(0f)] float markGlow = 0.9f;
        [Tooltip("How far a hovered or selected base's role mark lightens toward white.")]
        [SerializeField, Range(0f, 1f)] float highlightMarkWhiten = 0.6f;
        [Tooltip("Extra glow on a hovered or selected base's role mark.")]
        [SerializeField, Min(1f)] float highlightMarkGlow = 1.6f;
        [Tooltip("Degrees per second a held factory's gear turns; a neutral factory stands still.")]
        [SerializeField] float factoryGearSpin = 25f;

        [Header("Warp gate")]
        [Tooltip("Spinning portal around a warp gate, one per pair shape (DI_WarpStyle.MarkShape; authored by DI_Authoring).")]
        [SerializeField] GameObject[] warpMarks = System.Array.Empty<GameObject>();
        [Tooltip("Degrees per second the portal turns; a held gate turns faster.")]
        [SerializeField] float warpSpin = 55f;
        [SerializeField] float heldWarpSpin = 110f;
        [Tooltip("Brightness of the portal; above 1 blooms.")]
        [SerializeField, Min(0f)] float warpGlow = 0.9f;
        [SerializeField, Range(0f, 1f)] float warpPulseAmount = 0.3f;
        [SerializeField, Min(0f)] float warpPulseSpeed = 1.2f;

        [Header("Bounty")]
        [Tooltip("Gold diamonds circling a base with a bounty on it (authored by DI_Authoring).")]
        [SerializeField] GameObject bountyMark;
        [SerializeField] Color bountyColor = new(1f, 0.79f, 0.29f);
        [Tooltip("Brightness of the bounty mark; above 1 blooms.")]
        [SerializeField, Min(0f)] float bountyGlow = 2.4f;
        [Tooltip("Mark brightness swing, so the bounty catches the eye on a busy board.")]
        [SerializeField, Range(0f, 1f)] float bountyPulseAmount = 0.45f;
        [SerializeField, Min(0f)] float bountyPulseSpeed = 1.6f;
        [Tooltip("Degrees per second the diamonds circle the base.")]
        [SerializeField] float bountySpin = 40f;
        [Tooltip("Shown above the base in the role label's place (bounties only go on plain bases); the gold diamonds say it is a bounty. {0} time left.")]
        [SerializeField] string bountyLabelFormat = "{0}";
        [Tooltip("The bounty countdown is drawn this much larger than a role label, so it reads at board zoom.")]
        [SerializeField, Min(1f)] float bountyLabelScale = 1.3f;

        [Header("Labels")]
        [Tooltip("Font size of the role label (>>, x2); readable at the board's zoom.")]
        [SerializeField, Min(1f)] float roleLabelFontSize = 15f;
        [Tooltip("Font size of the super base's charge meter.")]
        [SerializeField, Min(1f)] float superLabelFontSize = 26f;
        [Tooltip("Role label box size in board units (width, height).")]
        [SerializeField] Vector2 labelBoxSize = new(16f, 3f);
        [Tooltip("Super meter box size in board units; two lines (meter, rate) must fit.")]
        [SerializeField] Vector2 superLabelBoxSize = new(18f, 6f);
        [Tooltip("Pips in the super meter.")]
        [SerializeField, Range(1, 10)] int superMeterSegments = 5;
        [Tooltip("Rich-text tag that dims the pips not yet charged.")]
        [SerializeField] string superPipDimTag = "<color=#FFFFFF60>";
        [Tooltip("Meter colour while charging; it whitens as the charge fills.")]
        [SerializeField] Color superChargingColor = new(0.45f, 0.95f, 0.8f);
        [Tooltip("Super meter colour while it is paused (the base is sending or under attack): a dim grey instead of a PAUSED word, which ran into neighbouring bases.")]
        [SerializeField] Color superPausedColor = new(0.55f, 0.58f, 0.64f);
        [Tooltip("Base units between the troop count and the role/meter labels above and below it; clears the role marks.")]
        [SerializeField, Min(0f)] float labelSpacing = 4.4f;
        [Tooltip("Room round the role label's text inside its dark plate, as a fraction of the text's height (x: each side, y: top and bottom).")]
        [SerializeField] Vector2 rolePlatePadding = new(0.45f, 0.22f);
        [Tooltip("Base units between the base's marks (or body) and a role label, on whichever side it is placed.")]
        [SerializeField, Min(0f)] float sideLabelGap = 0.9f;
        [Tooltip("Extra base units for a label below the count: the tilted camera draws the counts and labels above the board, which closes the gap below.")]
        [SerializeField, Min(0f)] float belowLabelExtra = 0.7f;
        [Tooltip("Size in base units the placement keeps clear for a label that is not shown yet (a bounty clock).")]
        [SerializeField] Vector2 reservedLabelSize = new(4f, 1.4f);
        [Tooltip("Base units under the count that the FULL tag sits, below the ring.")]
        [SerializeField, Min(0f)] float capacityLabelOffset = 3.3f;
        [Tooltip("Base units between the glow ring's outer edge and the FULL tag's centre (about half the tag's height plus air).")]
        [SerializeField, Min(0f)] float capacityRingGap = 1.1f;

        [Header("Troop count")]
        [Tooltip("Font scale for a three-digit count, so 100+ fits inside the body with the margin two digits have.")]
        [SerializeField, Range(0.3f, 1f)] float threeDigitCountScale = 0.64f;
        [Tooltip("Font scale for four digits and more (troops can stack past the capacity).")]
        [SerializeField, Range(0.3f, 1f)] float fourDigitCountScale = 0.5f;

        [Header("Super base")]
        [Tooltip("Scale swing of a super base (0.1 = between 1.0x and 1.2x).")]
        [SerializeField, Range(0f, 0.5f)] float superPulseScale = 0.1f;
        [SerializeField, Min(0f)] float superPulseSpeed = 2f;
        [SerializeField, Range(0f, 1f)] float superGlowSwing = 0.3f;
        [SerializeField, Min(0f)] float superGlowSpeed = 0.5f;

        [Header("Arrivals and captures")]
        [Tooltip("How much the count swells with the body on a landing; 0 keeps the number steady so it never smears.")]
        [SerializeField, Min(0f)] float labelPunchFactor = 0f;
        [Tooltip("Extra ring brightness at the top of a punch, as a share of the punch amount.")]
        [SerializeField, Min(0f)] float punchGlowBoost = 0.6f;

        [Header("Turret")]
        [SerializeField, Min(0f)] float shotSeconds = 0.16f;
        [Tooltip("Size of the sparks where a turret shot lands.")]
        [SerializeField, Min(0f)] float shotSparkScale = 0.8f;
        [Tooltip("Thin outline at the edge of the turret's reach (authored by DI_Authoring).")]
        [SerializeField] LineRenderer rangeEdge;
        [Tooltip("Opacity of the range disc's fill; 0 leaves the outline alone, which reads cleaner than a grey haze.")]
        [SerializeField, Range(0f, 1f)] float rangeFillAlpha = 0f;
        [Tooltip("Opacity of a neutral turret's range outline: quiet, so two neutral turrets never draw the loudest shape on the board.")]
        [SerializeField, Range(0f, 1f)] float rangeEdgeAlpha = 0.2f;
        [Tooltip("Opacity of a held turret's range outline, in its team colour.")]
        [SerializeField, Range(0f, 1f)] float heldRangeEdgeAlpha = 0.32f;
        [Tooltip("Turret icon brightness; at 1 or below it stays under the bloom threshold instead of a white blob.")]
        [SerializeField, Min(0f)] float turretIconGlow = 1f;
        [Tooltip("Turret, range and shot colour while nobody holds the turret (the neutral team colour is white, which bloomed).")]
        [SerializeField] Color neutralTurretColor = new(0.62f, 0.66f, 0.74f);
        [Tooltip("Width of the range outline in board units.")]
        [SerializeField, Min(0.01f)] float rangeEdgeWidth = 0.45f;
        [Tooltip("Height of the range outline above the board, under the roads.")]
        [SerializeField] float rangeEdgeHeight = 0.05f;
        [Tooltip("Shot colour: how far the team colour is lightened toward white.")]
        [SerializeField, Range(0f, 1f)] float shotWhiten = 0.65f;
        [Tooltip("Turret icon colour: how far the team colour is lightened toward white.")]
        [SerializeField, Range(0f, 1f)] float turretIconWhiten = 0.35f;

        Renderer bodyRenderer;
        // The dark disc under the count; it swells with the body so the count never sits on the bright body.
        Transform core;
        Renderer glowRenderer;
        TextMeshPro troopLabel;
        float countFontSize;
        int shownDigits;
        TextMeshPro productionLabel;
        TextMeshPro roleLabel;
        SpriteRenderer rolePlate;
        Color teamColor;
        bool neutral = true;
        int shownTroops = int.MinValue;
        bool selected;
        bool neighbor;
        bool hovered;
        Transform turret;
        Transform turretAim;
        Renderer turretRenderer;
        Renderer[] turretIconRenderers;
        Renderer rangeRenderer;
        Transform capacityIcon;
        TextMeshPro capacityLabel;
        // Where the role label sits from the count, in board units along the camera's right/up (see SetLabelOffset);
        // zero until the controller places it, which means straight above.
        Vector2 labelOffset;
        bool labelCrowded;
        LineRenderer shotLine;
        float shotUntil;
        int lastShotSequence = -1;
        MaterialPropertyBlock colorBlock;
        Renderer[] factoryMarkRenderers;
        Renderer[] fortressMarkRenderers;
        Renderer[] speedMarkRenderers;
        Renderer[] superSegments;
        Transform cameraTransform;
        Vector3[] edgePoints;
        float edgeRadius = -1f;
        Vector3 edgeCentre;
        float roleMultiplier = -1f;
        DI_BaseRole shownRole = (DI_BaseRole)(-1);
        DI_BaseRole role;
        bool isSuperBase;
        const int MeterCharging = 0, MeterFull = -1, MeterPaused = -2, MeterIdle = -3;
        readonly System.Text.StringBuilder meterText = new(32);
        int shownMeter = -1;
        int shownStatus = int.MinValue;
        // A punch is one swell and settle of the body, the ring and the count (not the whole base,
        // so the turret range and labels keep their size). Driven here so it cannot be lost to another animator.
        Vector3 bodyScale, coreScale, glowScale, labelScale;
        float punchAmount, punchSeconds, punchStart;
        bool punching;
        float punchSwell;
        // Share of a punch's time at which sin(pi * sqrt(t)) peaks.
        const float PunchPeakTime = 0.25f;
        float superBasePulseTimer;
        Renderer[] bountyMarkRenderers;
        Renderer[][] warpMarkRenderers;
        int warpShape;
        bool bounty;
        int bountyShownSeconds = -1;

        public float PickRadius => bodyRenderer != null
            ? Mathf.Max(bodyRenderer.bounds.extents.x, bodyRenderer.bounds.extents.z) : 3.7f;

        public int BaseId { get; private set; } = -1;

        void Awake() {
            bodyRenderer = transform.Find("Body")?.GetComponent<Renderer>();
            core = transform.Find("Core");
            glowRenderer = transform.Find("Glow")?.GetComponent<Renderer>();
            troopLabel = transform.Find("TroopLabel")?.GetComponent<TextMeshPro>();
            if (troopLabel != null)
                countFontSize = troopLabel.fontSize;
            turret = transform.Find("Turret");
            turretAim = turret != null ? turret.Find("Aim") : null;
            turretRenderer = turret != null ? turret.GetComponent<Renderer>() : null;
            turretIconRenderers = turret != null ? turret.GetComponentsInChildren<Renderer>(true) : null;
            rangeRenderer = transform.Find("TurretRange")?.GetComponent<Renderer>();
            capacityIcon = transform.Find("CapacityIcon");
            capacityLabel = transform.Find("CapacityLabel")?.GetComponent<TextMeshPro>();
            // The FULL tag replaced the two-bar icon, which read as "paused".
            if (capacityLabel != null && capacityIcon != null)
                capacityIcon.gameObject.SetActive(false);
            shotLine = transform.Find("TurretShot")?.GetComponent<LineRenderer>();
            roleLabel = transform.Find("SpeedLabel")?.GetComponent<TextMeshPro>();
            if (roleLabel != null) {
                roleLabel.fontSize = roleLabelFontSize;
                roleLabel.rectTransform.sizeDelta = labelBoxSize;
                rolePlate = roleLabel.transform.Find("Plate")?.GetComponent<SpriteRenderer>();
            }
            factoryMarkRenderers = factoryMark != null ? factoryMark.GetComponentsInChildren<Renderer>(true) : null;
            fortressMarkRenderers = fortressMark != null ? fortressMark.GetComponentsInChildren<Renderer>(true) : null;
            speedMarkRenderers = speedMark != null ? speedMark.GetComponentsInChildren<Renderer>(true) : null;
            superSegments = superMark != null ? superMark.GetComponentsInChildren<Renderer>(true) : null;
            bountyMarkRenderers = bountyMark != null ? bountyMark.GetComponentsInChildren<Renderer>(true) : null;
            warpMarkRenderers = new Renderer[warpMarks.Length][];
            for (int i = 0; i < warpMarks.Length; i++)
                warpMarkRenderers[i] = warpMarks[i] != null ? warpMarks[i].GetComponentsInChildren<Renderer>(true) : null;
            if (bountyMark != null)
                bountyMark.SetActive(false);
            if (rangeEdge != null)
                rangeEdge.widthMultiplier = rangeEdgeWidth;
            if (bodyRenderer != null)
                bodyScale = bodyRenderer.transform.localScale;
            if (core != null)
                coreScale = core.localScale;
            if (glowRenderer != null)
                glowScale = glowRenderer.transform.localScale;
            if (troopLabel != null)
                labelScale = troopLabel.transform.localScale;
        }

        /// <summary>The camera labels face; the controller hands it over so bases never look it up per frame.</summary>
        public void SetCamera(Camera boardCamera) => cameraTransform = boardCamera != null ? boardCamera.transform : null;

        /// <param name="multiplier">The live rule multiplier of the base's role (factory or fortress), shown on its label.</param>
        public void SetState(int baseId, Vector3 position, int troops, bool isNeutral, Color color,
            DI_BaseRole baseRole, float multiplier) {
            BaseId = baseId;
            transform.position = position;
            teamColor = color;
            role = baseRole;
            neutral = isNeutral;
            Color body = isNeutral ? neutralBodyColor : color;
            SetRendererColor(bodyRenderer, body, body * (isNeutral ? neutralBodyGlow : bodyGlow));

            if (troopLabel != null)
                troopLabel.color = isNeutral ? neutralCountColor : countColor;
            if (troopLabel != null && troops != shownTroops) {
                shownTroops = troops;
                troopLabel.SetText("{0}", troops);
                FitCount(troops);
            }

            RoleStyle style = Style(baseRole);
            // While a bounty is up the role label carries the bounty (see SetBounty).
            if (roleLabel != null && !bounty && (baseRole != shownRole || multiplier != roleMultiplier)) {
                shownRole = baseRole;
                roleMultiplier = multiplier;
                roleLabel.gameObject.SetActive(style != null && !labelCrowded && !labelsSuppressed);
                if (style != null) {
                    // Rebuilt only when the role or multiplier changes, so the format's allocation is rare.
                    roleLabel.SetText(string.Format(style.label, FormatMultiplier(multiplier)));
                    roleLabel.color = style.labelColor;
                    FitRolePlate();
                }
            }
            if (factoryMark != null)
                factoryMark.SetActive(baseRole == DI_BaseRole.Factory);
            if (fortressMark != null)
                fortressMark.SetActive(baseRole == DI_BaseRole.Fortress);
            if (speedMark != null)
                speedMark.SetActive(baseRole == DI_BaseRole.Speed);
            ShowWarpMark();

            RefreshGlow();
        }

        /// <summary>The mark shape of this gate's pair (both gates of a pair wear it); ignored on other bases.</summary>
        public void SetWarpShape(int shape) {
            if (warpShape == shape)
                return;
            warpShape = shape;
            ShowWarpMark();
            RefreshGlow();
        }

        void ShowWarpMark() {
            for (int i = 0; i < warpMarks.Length; i++)
                if (warpMarks[i] != null)
                    warpMarks[i].SetActive(role == DI_BaseRole.Warp && i == warpShape);
        }

        GameObject ActiveWarpMark => warpShape >= 0 && warpShape < warpMarks.Length ? warpMarks[warpShape] : null;


        /// <summary>"2", "2.5": one decimal at most.</summary>
        static string FormatMultiplier(float value) => (Mathf.Round(value * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Which side of the count the role label (and bounty clock) sits on, in camera right/up units: the
        /// controller picks the side with the most room once per board, so labels never sit under a neighbour.
        /// The super meter takes the opposite side.
        /// </summary>
        /// <param name="crowded">
        /// No side had room (a tight cluster): the role label stays hidden rather than sit on a neighbour; the
        /// role mark and the hover card still say what the base is. A bounty label shows regardless.
        /// </param>
        public void SetLabelOffset(Vector2 offset, bool crowded = false) {
            labelOffset = offset;
            if (crowded == labelCrowded)
                return;
            labelCrowded = crowded;
            RefreshLabelVisibility();
        }

        bool labelsSuppressed;

        /// <summary>
        /// Hides the role label and super meter while the match-end banner and cards are up: they sit over the
        /// board then, and a label cut in half at their edge ("fence") reads as a glitch.
        /// </summary>
        public void SuppressLabels(bool suppress) {
            if (suppress == labelsSuppressed)
                return;
            labelsSuppressed = suppress;
            RefreshLabelVisibility();
        }

        void RefreshLabelVisibility() {
            bool hidden = labelCrowded || labelsSuppressed;
            if (!bounty && roleLabel != null)
                roleLabel.gameObject.SetActive(Style(role) != null && !hidden);
            if (productionLabel != null)
                productionLabel.gameObject.SetActive(isSuperBase && !hidden);
        }

        /// <summary>Half the role label's size in board units (its current text, or room kept for a bounty clock).</summary>
        public Vector2 LabelHalfSize {
            get {
                float scale = transform.lossyScale.x;
                Vector2 size = reservedLabelSize;
                if (roleLabel != null && Style(role) != null && !string.IsNullOrEmpty(roleLabel.text))
                    size = Vector2.Max(size, roleLabel.GetPreferredValues(roleLabel.text));
                return size * (0.5f * scale);
            }
        }

        /// <summary>
        /// Where a label of <paramref name="halfSize"/> centres on <paramref name="side"/> of the count: a straight
        /// side (see <see cref="LabelReach"/>), or a corner, where the label's near corner meets the footprint's.
        /// </summary>
        public Vector2 LabelOffset(Vector2 side, Vector2 halfSize) {
            bool corner = Mathf.Abs(side.x) > 0.5f && Mathf.Abs(side.y) > 0.5f;
            if (!corner)
                return side * LabelReach(side, halfSize);
            float gap = sideLabelGap * transform.lossyScale.x;
            Rect footprint = Footprint;
            float x = side.x > 0f ? footprint.xMax + gap + halfSize.x : footprint.xMin - gap - halfSize.x;
            float y = side.y > 0f ? footprint.yMax + halfSize.y : footprint.yMin - halfSize.y;
            return new Vector2(x, y);
        }

        /// <summary>
        /// Board units from the count to the centre of a role label of <paramref name="halfSize"/> on
        /// <paramref name="side"/>: the tuned spacing above or below, and always clear of this base's own
        /// <see cref="Footprint"/> (a fortress's walls, a turret beside it).
        /// </summary>
        public float LabelReach(Vector2 side, Vector2 halfSize) {
            float scale = transform.lossyScale.x;
            float vertical = labelSpacing * scale;
            float gap = sideLabelGap * scale;
            Rect footprint = Footprint;
            if (Mathf.Abs(side.x) > 0.5f)
                return (side.x > 0f ? footprint.xMax : -footprint.xMin) + gap + halfSize.x;
            return side.y > 0f
                ? Mathf.Max(vertical, footprint.yMax + gap + halfSize.y)
                : Mathf.Max(vertical, -footprint.yMin + gap + halfSize.y) + belowLabelExtra * scale;
        }

        /// <summary>Board units between this base's marks and its own labels; anything else must stay further away.</summary>
        public float LabelGap => sideLabelGap * transform.lossyScale.x;

        /// <summary>True while the super meter is on (shown unless its labels were crowded out).</summary>
        public bool HasMeter => isSuperBase && productionLabel != null;

        /// <summary>Half the super meter's size in board units.</summary>
        public Vector2 MeterHalfSize => productionLabel != null
            ? productionLabel.GetPreferredValues(productionLabel.text) * (0.5f * transform.lossyScale.x)
            : Vector2.zero;

        /// <summary>Board units from the count to the super meter's centre, up or down (the meter's side).</summary>
        public float MeterReach => labelSpacing * transform.lossyScale.x;

        /// <summary>
        /// What the base draws around its centre (body, role mark, turret), in board units relative to the
        /// centre, so labels can keep off it. Read once per board by the controller's label placement.
        /// </summary>
        public Rect Footprint {
            get {
                float radius = PickRadius;
                var footprint = Rect.MinMaxRect(-radius, -radius, radius, radius);
                Vector3 centre = transform.position;
                void Grow(Renderer part) {
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy)
                        return;
                    Bounds bounds = part.bounds;
                    footprint = Rect.MinMaxRect(
                        Mathf.Min(footprint.xMin, bounds.min.x - centre.x), Mathf.Min(footprint.yMin, bounds.min.z - centre.z),
                        Mathf.Max(footprint.xMax, bounds.max.x - centre.x), Mathf.Max(footprint.yMax, bounds.max.z - centre.z));
                }
                foreach (Renderer[] parts in new[] { factoryMarkRenderers, fortressMarkRenderers, speedMarkRenderers, superSegments, turretIconRenderers,
                             warpShape >= 0 && warpMarkRenderers != null && warpShape < warpMarkRenderers.Length ? warpMarkRenderers[warpShape] : null })
                    if (parts != null)
                        foreach (Renderer part in parts)
                            Grow(part);
                Grow(turretRenderer);
                return footprint;
            }
        }

        /// <summary>
        /// Marks the base while a bounty is up on it: circling gold diamonds and a countdown label above the count.
        /// Bounties only go on plain bases, so the label takes the role label's place.
        /// </summary>
        public void SetBounty(bool active, int bonusTroops, float secondsLeft) {
            if (!active && !bounty)
                return;
            if (bountyMark != null && bountyMark.activeSelf != active)
                bountyMark.SetActive(active);
            if (!active) {
                bounty = false;
                bountyShownSeconds = -1;
                if (roleLabel != null)
                    roleLabel.fontSize = roleLabelFontSize;
                // Let the next SetState put the role label back (or hide it on a plain base).
                shownRole = (DI_BaseRole)(-1);
                if (roleLabel != null && Style(role) == null)
                    roleLabel.gameObject.SetActive(false);
                return;
            }
            bounty = true;
            if (roleLabel == null)
                return;
            roleLabel.gameObject.SetActive(true);
            roleLabel.color = bountyColor;
            roleLabel.fontSize = roleLabelFontSize * bountyLabelScale;
            int whole = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            if (whole != bountyShownSeconds) {
                bountyShownSeconds = whole;
                roleLabel.SetText(string.Format(bountyLabelFormat, DI_Rules.FormatClock(whole)));
                FitRolePlate();
            }
        }

        /// <summary>
        /// Sizes the dark plate to the role label's text: a road or troop stream behind a label passes under
        /// the plate instead of striking through the words (a glyph underlay only reaches the atlas padding).
        /// </summary>
        void FitRolePlate() {
            if (rolePlate == null) return;
            roleLabel.ForceMeshUpdate();
            Bounds text = roleLabel.textBounds;
            float height = Mathf.Max(text.size.y, 0.01f);
            rolePlate.size = new Vector2(text.size.x + 2f * rolePlatePadding.x * height, height * (1f + 2f * rolePlatePadding.y));
            rolePlate.transform.localPosition = new Vector3(text.center.x, text.center.y, rolePlate.transform.localPosition.z);
        }

        /// <summary>The role label's world bounds, plate included, when it shows (the hover card keeps clear of it).</summary>
        public bool TryGetRoleLabelBounds(out Bounds bounds) {
            bool shown = roleLabel != null && roleLabel.gameObject.activeInHierarchy;
            bounds = default;
            if (!shown) return false;
            bounds = rolePlate != null ? rolePlate.bounds : roleLabel.GetComponent<Renderer>().bounds;
            return true;
        }

        public void SetSelected(bool value) {
            selected = value;
            RefreshGlow();
        }

        /// <summary>Steps the count's font down for three and four digits; only touches TMP when the digit count changes.</summary>
        void FitCount(int troops) {
            int digits = troops >= 1000 ? 4 : troops >= 100 ? 3 : 2;
            if (digits == shownDigits)
                return;
            shownDigits = digits;
            troopLabel.fontSize = countFontSize * (digits >= 4 ? fourDigitCountScale : digits == 3 ? threeDigitCountScale : 1f);
        }

        /// <summary>
        /// A short swell of the body, core, ring and count (the count by <see cref="labelPunchFactor"/> more) for
        /// arrivals and captures. A new punch restarts from rest, so a stream never compounds.
        /// </summary>
        public void PlayPunch(float amount, float seconds) {
            punchAmount = amount;
            punchSeconds = Mathf.Max(0.01f, seconds);
            // Start at the peak, so the frame that shows the landing shows the full swell. Starting from rest
            // let a short punch begin and end between two frames whenever a frame took longer than the punch
            // (the Editor here renders at about 3 fps), and it was never seen.
            punchStart = Time.unscaledTime - punchSeconds * PunchPeakTime;
            punching = true;
        }

        void UpdatePunch() {
            if (!punching)
                return;
            float t = (Time.unscaledTime - punchStart) / punchSeconds;
            // One swell, peaking at PunchPeakTime and settling over the rest of the time.
            punchSwell = t >= 1f ? 0f : punchAmount * Mathf.Sin(Mathf.PI * Mathf.Sqrt(Mathf.Clamp01(t)));
            punching = t < 1f;
            // The disc parts widen on the board plane only: growing in height lifted the body's top past the core
            // and through the count.
            var widen = new Vector3(1f + punchSwell, 1f, 1f + punchSwell);
            if (bodyRenderer != null)
                bodyRenderer.transform.localScale = Vector3.Scale(bodyScale, widen);
            if (core != null)
                core.localScale = Vector3.Scale(coreScale, widen);
            if (glowRenderer != null)
                glowRenderer.transform.localScale = Vector3.Scale(glowScale, widen);
            if (troopLabel != null)
                troopLabel.transform.localScale = labelScale * (1f + punchSwell * labelPunchFactor);
            RefreshGlow();
        }

        public void SetProduction(bool isSuperProducer, float charge, float rate, bool active, bool full) {
            if (isSuperBase != isSuperProducer)
                shownRole = (DI_BaseRole)(-1); // the role label switches to or from "super" on the next SetState
            isSuperBase = isSuperProducer;

            if (superMark != null) {
                SetSuperArc(isSuperProducer, charge, rate, active, full);
                return;
            }
            // Fallback for a prefab without the arc: a row of pips beside the count.
            if (isSuperProducer && productionLabel == null && troopLabel != null) {
                productionLabel = Instantiate(troopLabel, transform);
                productionLabel.name = "SuperProductionIndicator";
                productionLabel.fontSize = superLabelFontSize;
                productionLabel.enableAutoSizing = false;
                productionLabel.textWrappingMode = TextWrappingModes.NoWrap;
                productionLabel.overflowMode = TextOverflowModes.Overflow;
                productionLabel.rectTransform.sizeDelta = superLabelBoxSize;
                productionLabel.alignment = TextAlignmentOptions.Center;
            }
            if (productionLabel == null) return;
            productionLabel.gameObject.SetActive(isSuperProducer && !labelCrowded && !labelsSuppressed);
            if (!isSuperProducer) return;
            int filled = active ? Mathf.RoundToInt(Mathf.Clamp01(charge) * superMeterSegments) : 0;
            // The text only rebuilds when it would read differently.
            int status = !active ? MeterIdle : full ? MeterFull : rate > 0f ? MeterCharging : MeterPaused;
            if (filled != shownMeter || status != shownStatus) {
                shownMeter = filled;
                shownStatus = status;
                BuildSuperText(filled);
                productionLabel.SetText(meterText);
            }
            productionLabel.color = status == MeterPaused ? superPausedColor : Color.Lerp(superChargingColor, Color.white, charge);
        }

        /// <summary>Lights the arc's segments up to the charge; a paused meter dims its lit segments.</summary>
        void SetSuperArc(bool isSuperProducer, float charge, float rate, bool active, bool full) {
            if (superMark.activeSelf != isSuperProducer)
                superMark.SetActive(isSuperProducer);
            if (!isSuperProducer || superSegments == null)
                return;
            int filled = active ? Mathf.RoundToInt(Mathf.Clamp01(charge) * superSegments.Length) : 0;
            int status = !active ? MeterIdle : full ? MeterFull : rate > 0f ? MeterCharging : MeterPaused;
            if (filled == shownMeter && status == shownStatus)
                return;
            shownMeter = filled;
            shownStatus = status;
            Color lit = status == MeterPaused ? superPausedColor : Color.Lerp(superChargingColor, Color.white, Mathf.Clamp01(charge));
            for (int i = 0; i < superSegments.Length; i++) {
                Color color = i < filled ? lit : superDimColor;
                SetRendererColor(superSegments[i], color, i < filled ? color * superSegmentGlow : superDimColor * 0.3f);
            }
        }

        void BuildSuperText(int filled) {
            // A row of pips (the label font has the bullet glyph), lit up to the charge; the rest are dimmed.
            // A paused meter is shown by colour alone (see superPausedColor).
            meterText.Clear();
            for (int i = 0; i < superMeterSegments; i++) {
                if (i == filled)
                    meterText.Append(superPipDimTag);
                meterText.Append(SuperPip);
            }
            if (filled < superMeterSegments)
                meterText.Append("</color>");
        }

        const char SuperPip = '\u2022';

        public void SetInteraction(bool isSelected, bool isNeighbor, bool isHovered) {
            if (selected == isSelected && neighbor == isNeighbor && hovered == isHovered)
                return;
            selected = isSelected;
            neighbor = isNeighbor;
            hovered = isHovered;
            RefreshGlow();
        }

        public void SetDefense(bool isTurret, int troops, int shotSequence, Vector3 shotPosition,
            float turretRange, int maxCapacity) {
            bool full = !isTurret && troops >= maxCapacity;
            if (capacityLabel != null)
                capacityLabel.gameObject.SetActive(full);
            else if (capacityIcon != null)
                capacityIcon.gameObject.SetActive(full);
            if (turret != null)
                turret.gameObject.SetActive(isTurret);
            Color turretColor = neutral ? neutralTurretColor : teamColor;
            if (rangeRenderer != null) {
                rangeRenderer.gameObject.SetActive(isTurret);
                // The range is measured in board units, independent of base art scale.
                rangeRenderer.transform.localScale = new Vector3(
                    turretRange * 2f / transform.lossyScale.x, 0.01f,
                    turretRange * 2f / transform.lossyScale.z);
                Color fill = turretColor;
                fill.a = rangeFillAlpha;
                SetRendererColor(rangeRenderer, fill);
            }
            if (rangeEdge != null) {
                rangeEdge.gameObject.SetActive(isTurret);
                if (isTurret) {
                    PlaceRangeEdge(turretRange);
                    Color edge = turretColor;
                    edge.a = neutral ? rangeEdgeAlpha : heldRangeEdgeAlpha;
                    SetRendererColor(rangeEdge, edge);
                }
            }
            SetRendererColor(turretRenderer, turretColor * turretIconGlow);
            if (turretIconRenderers != null)
                foreach (Renderer icon in turretIconRenderers)
                    SetRendererColor(icon, Color.Lerp(turretColor, Color.white, turretIconWhiten) * turretIconGlow);
            // A newly joined client must not replay a historical shot.
            if (isTurret && lastShotSequence >= 0 && shotSequence > lastShotSequence)
                PlayShot(shotPosition);
            lastShotSequence = shotSequence;
        }

        /// <summary>
        /// The outline is drawn in world space, so its width is exact board units whatever the base's
        /// scale; its points move only when the base or the range changes (bases never move mid-match).
        /// </summary>
        void PlaceRangeEdge(float radius) {
            Vector3 centre = transform.position;
            if (radius == edgeRadius && centre == edgeCentre)
                return;
            edgeRadius = radius;
            edgeCentre = centre;
            int count = rangeEdge.positionCount;
            edgePoints ??= new Vector3[count];
            if (edgePoints.Length != count)
                edgePoints = new Vector3[count];
            for (int i = 0; i < count; i++) {
                float angle = Mathf.PI * 2f * i / count;
                edgePoints[i] = centre + new Vector3(Mathf.Cos(angle) * radius, rangeEdgeHeight, Mathf.Sin(angle) * radius);
            }
            rangeEdge.SetPositions(edgePoints);
        }

        void PlayShot(Vector3 shotPosition) {
            Vector3 start = turret != null ? turret.position : transform.position + Vector3.up * 2f;
            Vector3 direction = shotPosition - start;
            direction.y = 0f;
            if (turretAim != null && direction.sqrMagnitude > 0.001f)
                turretAim.rotation = Quaternion.LookRotation(direction);
            Color shotColor = Color.Lerp(teamColor, Color.white, shotWhiten);
            if (shotLine != null) {
                shotLine.gameObject.SetActive(true);
                shotLine.SetPosition(0, start);
                shotLine.SetPosition(1, shotPosition);
                shotLine.startColor = shotLine.endColor = shotColor;
                SetRendererColor(shotLine, shotColor * ringGlow);
                shotUntil = Time.unscaledTime + shotSeconds;
            }
            GameFx.Play(FxKind.Sparks, shotPosition, Vector3.up, shotColor, shotSparkScale);
        }

        RoleStyle Style(DI_BaseRole baseRole) => baseRole switch {
            DI_BaseRole.Speed => speedStyle,
            DI_BaseRole.Factory => factoryStyle,
            DI_BaseRole.Fortress => fortressStyle,
            DI_BaseRole.Plain when isSuperBase => superStyle,
            _ => null,
        };

        /// <summary>
        /// The ring shows the base's team (any team, not only yours), white while selected or hovered and
        /// gold as a neighbour of the order you drag; the role mark keeps the role's own colour.
        /// </summary>
        void RefreshGlow() {
            RoleStyle style = Style(role);
            float markPulse = style != null && style.pulseAmount > 0f
                ? 1f - style.pulseAmount + Mathf.PingPong(Time.unscaledTime * style.pulseSpeed, style.pulseAmount) : 1f;
            Renderer[] marks = role == DI_BaseRole.Factory ? factoryMarkRenderers
                : role == DI_BaseRole.Fortress ? fortressMarkRenderers
                : role == DI_BaseRole.Speed ? speedMarkRenderers : null;
            if (marks != null && style != null) {
                // Hovered or selected, the mark lightens toward white: the fortress wall covers the ring, so the
                // mark itself has to show which base the card is about.
                Color markColor = selected || hovered ? Color.Lerp(style.markColor, Color.white, highlightMarkWhiten) : style.markColor;
                foreach (Renderer mark in marks)
                    SetRendererColor(mark, markColor, markColor * (markPulse * markGlow * (selected || hovered ? highlightMarkGlow : 1f)));
            }
            if (role == DI_BaseRole.Warp && warpShape < warpMarkRenderers.Length && warpMarkRenderers[warpShape] != null) {
                float pulse = 1f - warpPulseAmount + Mathf.PingPong(Time.unscaledTime * warpPulseSpeed, warpPulseAmount);
                Color portal = DI_WarpStyle.PortalColor;
                foreach (Renderer mark in warpMarkRenderers[warpShape])
                    SetRendererColor(mark, portal, portal * (pulse * warpGlow));
            }
            if (bounty && bountyMarkRenderers != null) {
                float pulse = 1f - bountyPulseAmount + Mathf.PingPong(Time.unscaledTime * bountyPulseSpeed, bountyPulseAmount);
                foreach (Renderer mark in bountyMarkRenderers)
                    SetRendererColor(mark, bountyColor, bountyColor * (pulse * bountyGlow));
            }

            if (glowRenderer == null)
                return;
            glowRenderer.gameObject.SetActive(!neutral || selected || neighbor || hovered || bounty);
            bool highlighted = selected || hovered;
            // A neutral bounty base wears a gold ring; a held one keeps its team's ring and the gold diamonds say the rest.
            Color ring = highlighted ? selectedRingColor : neighbor ? neighborRingColor
                : neutral && bounty ? bountyColor : teamColor;
            float intensity = isSuperBase
                ? 1f - superGlowSwing + Mathf.PingPong(Time.unscaledTime * superGlowSpeed, superGlowSwing) : 1f;
            intensity *= 1f + punchSwell * punchGlowBoost;
            SetRendererColor(glowRenderer, ring * (intensity * (highlighted ? selectedRingGlow : ringGlow)));
        }

        bool Pulsing => isSuperBase || bounty || role == DI_BaseRole.Warp || Style(role) is { pulseAmount: > 0f };

        void LateUpdate() {
            if (cameraTransform != null) {
                Quaternion facing = cameraTransform.rotation;
                float scale = transform.lossyScale.x;
                Vector2 offset = labelOffset == Vector2.zero ? new Vector2(0f, labelSpacing * scale) : labelOffset;
                // Offsets run along the board (the controller places labels in board units): along the tilted
                // camera's up, a label below the count would sink into the board.
                Vector3 boardUp = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
                boardUp = boardUp.sqrMagnitude > 1e-4f ? boardUp.normalized : Vector3.forward;
                Vector3 boardRight = Vector3.Cross(Vector3.up, boardUp);
                Vector3 role = boardRight * offset.x + boardUp * offset.y;
                // The super meter goes under the count, or over it when the role label took the bottom.
                Vector3 meter = boardUp * (labelSpacing * scale * (offset.y < -0.01f ? 1f : -1f));
                if (troopLabel != null)
                    troopLabel.transform.rotation = facing;
                if (productionLabel != null && troopLabel != null) {
                    productionLabel.transform.rotation = facing;
                    productionLabel.transform.position = troopLabel.transform.position + meter;
                }
                if (roleLabel != null && troopLabel != null) {
                    roleLabel.transform.rotation = facing;
                    roleLabel.transform.position = troopLabel.transform.position + role;
                }
                if (capacityLabel != null && troopLabel != null && capacityLabel.gameObject.activeSelf) {
                    capacityLabel.transform.rotation = facing;
                    // Below the ring whatever the base's size (a capital's ring is wider than a plain base's).
                    float ring = glowRenderer != null && glowRenderer.gameObject.activeInHierarchy
                        ? Mathf.Max(glowRenderer.bounds.extents.x, glowRenderer.bounds.extents.z) : PickRadius;
                    float below = Mathf.Max(capacityLabelOffset * scale, ring + capacityRingGap * scale);
                    capacityLabel.transform.position = troopLabel.transform.position - boardUp * below;
                }
            }
            // Glow pulses run per frame (snapshots arrive only about ten times a second).
            if (punching)
                UpdatePunch();
            else if (Pulsing)
                RefreshGlow();
            if (bounty && bountyMark != null)
                bountyMark.transform.Rotate(0f, bountySpin * Time.unscaledDeltaTime, 0f, Space.Self);
            if (role == DI_BaseRole.Warp && ActiveWarpMark is { } portal)
                portal.transform.Rotate(0f, (neutral ? warpSpin : heldWarpSpin) * Time.unscaledDeltaTime, 0f, Space.Self);
            if (factoryMark != null && role == DI_BaseRole.Factory && !neutral)
                factoryMark.transform.Rotate(0f, factoryGearSpin * Time.unscaledDeltaTime, 0f, Space.Self);
            if (speedMark != null && role == DI_BaseRole.Speed && !neutral)
                speedMark.transform.Rotate(0f, speedMarkSpin * Time.unscaledDeltaTime, 0f, Space.Self);
            if (shotLine != null && Time.unscaledTime >= shotUntil)
                shotLine.gameObject.SetActive(false);

            // A super base's ring breathes between 1.0x and 1.0x + 2 * superPulseScale. Only the ring: pulsing the
            // whole base moved its labels and turret with it.
            if (isSuperBase && !punching && glowRenderer != null) {
                superBasePulseTimer += Time.unscaledDeltaTime;
                float pulseFactor = Mathf.Sin(superBasePulseTimer * superPulseSpeed) * superPulseScale + 1f + superPulseScale;
                glowRenderer.transform.localScale = glowScale * pulseFactor;
            }
        }

        void SetRendererColor(Renderer target, Color color) => SetRendererColor(target, color, null);

        void SetRendererColor(Renderer target, Color color, Color? emission) {
            if (target == null)
                return;

            colorBlock ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorId, color);
            colorBlock.SetColor(ColorId, color);
            if (emission.HasValue)
                colorBlock.SetColor(EmissionColorId, emission.Value);
            target.SetPropertyBlock(colorBlock);
        }
#endif
    }
}
