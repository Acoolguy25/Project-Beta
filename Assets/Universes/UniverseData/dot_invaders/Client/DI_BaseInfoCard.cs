#if !UNITY_SERVER
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// The card beside the pointer that says what a base is and does ("Fortress · attackers need ×2 troops"),
    /// who holds it and with how many troops. Shown after the pointer rests on a base, so a quick sweep across
    /// the board stays clean. Authored (inactive) into DI_HUD.prefab by DI_Authoring and sits on the card itself;
    /// fed by <see cref="DI_ClientController"/>.
    /// </summary>
    public sealed class DI_BaseInfoCard : MonoBehaviour {
        [SerializeField] RectTransform card;
        [SerializeField] Image swatch;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text body;
        [Tooltip("Seconds the pointer rests on a base before the card shows.")]
        [SerializeField, Min(0f)] float showDelay = 0.35f;
        [Tooltip("Canvas units from the pointer to the card's corner.")]
        [SerializeField] Vector2 pointerOffset = new(22f, -18f);
        [Tooltip("Canvas units round a base's centre the card avoids covering (about a base disc and its label).")]
        [SerializeField, Min(0f)] float baseRadius = 30f;
        [Tooltip("Gap between the board's frame and the card when it docks beside the board.")]
        [SerializeField, Min(0f)] float dockGap = 16f;
        [SerializeField] Color neutralColor = new(0.55f, 0.6f, 0.68f);
        [SerializeField] Color labelColor = new(0.6f, 0.64f, 0.69f);

        [Header("Text")]
        [SerializeField] string plainName = "Base";
        [SerializeField] string plainText = "Trains troops up to {0}.";
        [SerializeField] string factoryName = "Factory";
        [SerializeField] string factoryText = "Trains troops ×{0} faster.";
        [SerializeField] string fortressName = "Fortress";
        [SerializeField] string fortressText = "Attackers need ×{0} troops to take it.";
        [SerializeField] string speedName = "Speed base";
        [SerializeField] string speedText = "Your troops move {0}% faster while you hold it.";
        [SerializeField] string warpName = "Warp gate";
        [SerializeField] string warpText = "Troops step in and come out at the gate with the same mark.";
        [SerializeField] string turretName = "Turret";
        [SerializeField] string turretText = "Shoots enemy troops inside its ring.";
        [SerializeField] string superName = "Super base";
        [SerializeField] string superText = "Trains faster the longer it is left alone, up to {0}. Sending or being attacked slows it again.";
        [Tooltip("{0} the troops paid, {1} time left.")]
        [SerializeField] string bountyText = "Bounty: +{0} troops to whoever takes it ({1} left).";
        [Tooltip("{0} the holder's name.")]
        [SerializeField] string heldFormat = "Held by {0}";
        [SerializeField] string neutralText = "Nobody holds it";
        [SerializeField] string troopsLabel = "Troops";

        int shownBase = -1;
        float restingSince;
        string shownKey;

        /// <summary>Hides the card (no base under the pointer, a drag running, or a panel in the way).</summary>
        public void Hide() {
            shownBase = -1;
            if (card.gameObject.activeSelf)
                card.gameObject.SetActive(false);
        }

        /// <summary>Shows or refreshes the card for <paramref name="baseId"/>, beside the pointer.</summary>
        /// <param name="basesOnScreen">Screen positions of the board's bases: the card takes the corner
        /// of the pointer that covers fewest of them.</param>
        public void Show(int baseId, Vector2 pointer, in DI_StateBroadcast state, DI_BaseRole role,
            System.Func<int, Color> teamColor, System.Func<int, string> teamName, System.Collections.Generic.IReadOnlyList<Vector2> basesOnScreen = null,
            Rect? keepClear = null, Rect? boardFrame = null, System.Collections.Generic.IReadOnlyList<Rect> labelsOnScreen = null) {
            if (baseId != shownBase) {
                shownBase = baseId;
                restingSince = Time.unscaledTime;
                shownKey = null;
                card.gameObject.SetActive(false);
            }
            if (Time.unscaledTime - restingSince < showDelay)
                return;

            int team = state.baseTeams[baseId];
            int troops = state.baseTroops[baseId];
            bool turret = Flag(state.baseTurrets, baseId);
            bool super = Flag(state.baseSuperProducers, baseId);
            bool bounty = state.bountyActive && state.bountyBaseId == baseId;
            int bountySeconds = bounty ? Mathf.CeilToInt(state.bountySeconds) : -1;
            // Rebuilt only when what it says changes.
            string key = $"{baseId}|{team}|{troops}|{bountySeconds}";
            if (key != shownKey) {
                shownKey = key;
                Build(state, baseId, role, turret, super, bounty, team, troops, teamColor, teamName);
            }
            if (!card.gameObject.activeSelf)
                card.gameObject.SetActive(true);
            // The text may just have changed: place by this frame's size, not last frame's.
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            Place(pointer, basesOnScreen, keepClear, boardFrame, labelsOnScreen);
        }

        void Build(in DI_StateBroadcast state, int baseId, DI_BaseRole role, bool turret, bool super, bool bounty,
            int team, int troops, System.Func<int, Color> teamColor, System.Func<int, string> teamName) {
            string name, text;
            if (turret) {
                name = turretName;
                text = turretText;
            } else if (super) {
                name = superName;
                text = string.Format(superText, state.superMaxCapacity > 0 ? state.superMaxCapacity : DI_Rules.DefaultSuperMaxCapacity);
            } else {
                (name, text) = role switch {
                    DI_BaseRole.Factory => (factoryName, string.Format(factoryText, Multiplier(state.factoryMultiplier, DI_Rules.DefaultFactoryMultiplier))),
                    DI_BaseRole.Fortress => (fortressName, string.Format(fortressText, Multiplier(state.fortressMultiplier, DI_Rules.DefaultFortressMultiplier))),
                    DI_BaseRole.Speed => (speedName, string.Format(speedText,
                        Mathf.RoundToInt(100f * (state.speedBaseBonus > 0f ? state.speedBaseBonus : DI_Rules.DefaultSpeedBaseBonus)))),
                    DI_BaseRole.Warp => (warpName, warpText),
                    _ => (plainName, string.Format(plainText, state.maxCapacity > 0 ? state.maxCapacity : DI_Rules.DefaultMaxCapacity)),
                };
            }
            if (bounty)
                text += "\n" + string.Format(bountyText, state.bountyTroops, DI_Rules.FormatClock(Mathf.CeilToInt(state.bountySeconds)));

            Color color = team >= 0 ? teamColor(team) : neutralColor;
            swatch.color = color;
            title.text = name;
            string label = ColorUtility.ToHtmlStringRGB(labelColor);
            string holder = team >= 0 ? string.Format(heldFormat, $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{teamName(team)}</color>") : neutralText;
            body.text = $"{text}\n<size=90%><color=#{label}>{holder}  ·  {troopsLabel}</color> {troops:N0}</size>";
        }

        static string Multiplier(float value, float fallback) =>
            (value > 0f ? value : fallback).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        static bool Flag(bool[] flags, int index) => flags != null && index >= 0 && index < flags.Length && flags[index];

        /// <summary>
        /// In one of the pointer's four corners when one stays inside the board and covers no other base and
        /// not the hovered base's own label (an opaque card over a base hides the very thing being read), right
        /// and below first. Otherwise docked in the margin beside the board on the pointer's side, level with it,
        /// so the card never sits on the board at all.
        /// </summary>
        void Place(Vector2 pointer, System.Collections.Generic.IReadOnlyList<Vector2> basesOnScreen, Rect? keepClear, Rect? boardFrame,
            System.Collections.Generic.IReadOnlyList<Rect> labelsOnScreen) {
            var parent = (RectTransform)card.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer, null, out Vector2 local))
                return;
            Rect bounds = parent.rect;
            if (boardFrame is Rect frameOnScreen &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, frameOnScreen.min, null, out Vector2 frameMin) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, frameOnScreen.max, null, out Vector2 frameMax))
                bounds = Rect.MinMaxRect(frameMin.x, frameMin.y, frameMax.x, frameMax.y);
            Vector2 size = card.rect.size;
            int bestCorner = 0, bestCost = int.MaxValue;
            for (int corner = 0; corner < 4; corner++) {
                bool flipX = (corner & 1) != 0, flipY = (corner & 2) != 0;
                Rect rect = CornerRect(local, size, flipX, flipY);
                bool fits = rect.xMin >= bounds.xMin && rect.xMax <= bounds.xMax && rect.yMin >= bounds.yMin && rect.yMax <= bounds.yMax;
                int cost = (fits ? 0 : OffBoardCost) + (Overlaps(parent, rect, keepClear) ? OwnLabelCost : 0) + (Covered(parent, rect, basesOnScreen) + CoveredLabels(parent, rect, labelsOnScreen)) * CoveredBaseCost + corner;
                if (cost < bestCost) {
                    bestCost = cost;
                    bestCorner = corner;
                }
            }
            // Every corner hides something (cost past the corner tie-break): dock beside the board instead.
            if (bestCost >= CoveredBaseCost && boardFrame != null && Dock(parent, local, bounds, size))
                return;
            bool x = (bestCorner & 1) != 0, y = (bestCorner & 2) != 0;
            card.pivot = new Vector2(x ? 1f : 0f, y ? 0f : 1f);
            card.anchoredPosition = local - parent.rect.center + new Vector2(x ? -pointerOffset.x : pointerOffset.x,
                y ? -pointerOffset.y : pointerOffset.y);
        }

        // Placement costs: a corner off the board or over the hovered base's own label is never taken while
        // another fits; covering other bases is next worst; the corner index only breaks ties.
        const int OffBoardCost = 10000, OwnLabelCost = 5000, CoveredBaseCost = 100;

        DI_Standings standings;
        readonly Vector3[] standingsCorners = new Vector3[4];

        /// <summary>In the margin beside <paramref name="board"/> on the pointer's side, top level with the pointer.</summary>
        bool Dock(RectTransform parent, Vector2 local, Rect board, Vector2 size) {
            Rect screen = parent.rect;
            bool right = local.x >= board.center.x;
            float x = right ? board.xMax + dockGap : board.xMin - dockGap - size.x;
            if (x < screen.xMin || x + size.x > screen.xMax)
                return false;
            float top = Mathf.Clamp(local.y + size.y * 0.5f, board.yMin + size.y, board.yMax);
            // On the right it takes a fixed slot under the standings card, on its left edge, so it reads as part
            // of that column rather than a card floating in the margin.
            if (standings == null) standings = FindAnyObjectByType<DI_Standings>(FindObjectsInactive.Include);
            if (right && standings != null && standings.isActiveAndEnabled) {
                ((RectTransform)standings.transform).GetWorldCorners(standingsCorners);
                Vector2 bottomLeft = parent.InverseTransformPoint(standingsCorners[0]);
                Vector2 topRight = parent.InverseTransformPoint(standingsCorners[2]);
                // A closed standings card (Tab) leaves its rect behind: dock level with the board's top then.
                bool shown = standings.IsShown;
                x = bottomLeft.x;
                top = shown ? bottomLeft.y - dockGap : Mathf.Min(board.yMax, topRight.y);
                if (x + size.x > screen.xMax)
                    x = screen.xMax - size.x;
            }
            card.pivot = new Vector2(0f, 1f);
            card.anchoredPosition = new Vector2(x, top) - parent.rect.center;
            return true;
        }

        Rect CornerRect(Vector2 local, Vector2 size, bool flipX, bool flipY) {
            float left = flipX ? local.x - pointerOffset.x - size.x : local.x + pointerOffset.x;
            float top = flipY ? local.y - pointerOffset.y + size.y : local.y + pointerOffset.y;
            return new Rect(left, top - size.y, size.x, size.y);
        }

        /// <summary>Whether the card's rect (parent space) overlaps <paramref name="screen"/> (screen space).</summary>
        static bool Overlaps(RectTransform parent, Rect rect, Rect? screen) {
            if (screen == null) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen.Value.min, null, out Vector2 min) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen.Value.max, null, out Vector2 max))
                return false;
            return rect.Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }

        static int CoveredLabels(RectTransform parent, Rect rect, System.Collections.Generic.IReadOnlyList<Rect> labels) {
            if (labels == null) return 0;
            int count = 0;
            foreach (Rect label in labels)
                if (Overlaps(parent, rect, label))
                    count++;
            return count;
        }

        int Covered(RectTransform parent, Rect rect, System.Collections.Generic.IReadOnlyList<Vector2> basesOnScreen) {
            if (basesOnScreen == null) return 0;
            // A base under the card's edge is half hidden too: test against the card grown by a base's radius.
            rect = new Rect(rect.x - baseRadius, rect.y - baseRadius, rect.width + 2f * baseRadius, rect.height + 2f * baseRadius);
            int count = 0;
            foreach (Vector2 screen in basesOnScreen)
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out Vector2 point) && rect.Contains(point))
                    count++;
            return count;
        }
    }
}
#endif
