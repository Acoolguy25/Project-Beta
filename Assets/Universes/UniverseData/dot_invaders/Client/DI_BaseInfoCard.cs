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
        public void Show(int baseId, Vector2 pointer, in DI_StateBroadcast state, DI_BaseRole role,
            System.Func<int, Color> teamColor, System.Func<int, string> teamName) {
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
            Place(pointer);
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

        /// <summary>Beside the pointer, flipped to the other side near the screen's right or bottom edge.</summary>
        void Place(Vector2 pointer) {
            var parent = (RectTransform)card.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer, null, out Vector2 local))
                return;
            Rect bounds = parent.rect;
            Vector2 size = card.rect.size;
            bool flipX = local.x + pointerOffset.x + size.x > bounds.xMax;
            bool flipY = local.y + pointerOffset.y - size.y < bounds.yMin;
            card.pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
            card.anchoredPosition = local - parent.rect.center + new Vector2(flipX ? -pointerOffset.x : pointerOffset.x,
                flipY ? -pointerOffset.y : pointerOffset.y);
        }
    }
}
#endif
