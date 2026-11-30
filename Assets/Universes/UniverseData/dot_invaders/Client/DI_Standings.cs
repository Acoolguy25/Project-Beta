using System;
using System.Collections.Generic;
using RyanAssets.UI;
using RyanAssets.UI.GameHud;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// Every team in the match, bots included, ranked the way the match is decided (power, then bases).
    /// It takes the shared player list's place in Dot Invaders: that list only knows connected players,
    /// so a match of one player and four bots showed a single row and "1st of 5" had nothing to point at.
    /// </summary>
    public sealed class DI_Standings : MonoBehaviour {
        [SerializeField] HudPopup popup;
        [SerializeField] HudRows rows;
        [Tooltip("Rows shown at most; teams past it are folded away (the power bar still shows them).")]
        [SerializeField, Min(1)] int maxRows = 8;
        [Tooltip("Row name for your own team ({0} = team name).")]
        [SerializeField] string youFormat = "You";
        [Tooltip("Shade over your own row.")]
        [SerializeField] Color ownRowColor = new(0.4f, 0.65f, 1f, 0.1f);
        [SerializeField] Color textColor = new(0.93f, 0.95f, 0.98f);
        [SerializeField] Color mutedColor = new(0.62f, 0.67f, 0.74f);

        readonly List<KeyValuePair<int, DI_TeamPower>> ranked = new();
        readonly List<float> percents = new();
        Color stripeColor;
        bool hasStripeColor;

        bool closed, hasState;

        /// <summary>Whether the card is on screen now (the hover card docks under it).</summary>
        public bool IsShown => popup != null && popup.Visible;

        void OnEnable() => HudPanel.VisibilityChanged += OnPanel;

        void OnDisable() => HudPanel.VisibilityChanged -= OnPanel;

        void Update() {
            // The shared list opens with the HUD; this board stands in for it here.
            if (HudPanel.IsVisible(HudPanelId.PlayerList))
                HudPanel.Hide(HudPanelId.PlayerList, true);
        }

        /// <summary>Tab or the top bar's players button opened the shared list: toggle this board instead.</summary>
        void OnPanel(HudPanelId id, bool visible) {
            if (id != HudPanelId.PlayerList || !visible) return;
            HudPanel.Hide(HudPanelId.PlayerList, true);
            // The HUD opens the list by itself as it loads, before the first snapshot: that is not a click.
            if (!hasState) return;
            closed = !closed;
            if (popup != null) popup.SetVisible(!closed && rows != null && rows.Count > 0);
        }

        public void SetState(in DI_StateBroadcast state, Func<int, Color> teamColor, Func<int, string> teamName) {
            if (rows == null || popup == null) return;
            hasState = true;
            SortedDictionary<int, DI_TeamPower> powers = DI_Rules.CalculatePower(state);
            long total = 0;
            ranked.Clear();
            foreach (var entry in powers) {
                total += entry.Value.Power;
                ranked.Add(entry);
            }
            // Ties keep team order, so equal rows never swap places between snapshots.
            ranked.Sort((a, b) => {
                int byScore = DI_Rules.MatchScore(b.Value).CompareTo(DI_Rules.MatchScore(a.Value));
                return byScore != 0 ? byScore : a.Key.CompareTo(b.Key);
            });
            popup.SetVisible(ranked.Count > 0 && !closed);
            if (ranked.Count == 0) return;

            percents.Clear();
            foreach (var entry in ranked) percents.Add(total > 0 ? (float)((double)entry.Value.Power / total) * 100f : 0f);
            int decimals = DI_Rules.ShareDecimals(percents);

            int count = Mathf.Min(ranked.Count, maxRows);
            rows.SetCount(count);
            int place = 0;
            for (int i = 0; i < count; i++) {
                int team = ranked[i].Key;
                DI_TeamPower power = ranked[i].Value;
                bool yours = team == state.yourTeamId;
                HudRow row = rows.Row(i);
                string name = ShortName(teamName(team));
                // Teams level on the match score share a place, as the result would rank them.
                if (i == 0 || DI_Rules.MatchScore(power) != DI_Rules.MatchScore(ranked[i - 1].Value))
                    place = i + 1;
                row.Set(0, place.ToString(), mutedColor);
                row.Set(1, yours ? string.Format(youFormat, name) : name, textColor);
                row.Set(2, power.bases.ToString(), textColor);
                row.Set(3, DI_Rules.FormatShare(percents[i], decimals) + "%", textColor);
                row.SetIcon(row.icon != null ? row.icon.sprite : null, teamColor(team));
                if (row.stripe != null) {
                    if (!hasStripeColor) {
                        stripeColor = row.stripe.color;
                        hasStripeColor = true;
                    }
                    // Your row is always shaded; the others keep the zebra rows.SetCount gave them.
                    if (yours) row.stripe.enabled = true;
                    row.stripe.color = yours ? ownRowColor : stripeColor;
                }
            }
        }

        /// <summary>"Purple bot · Veteran" is too long for a row; the tier lives in the power bar's card.</summary>
        static string ShortName(string name) {
            int cut = name.IndexOf("  ·", StringComparison.Ordinal);
            return cut > 0 ? name[..cut] : name;
        }
    }
}
