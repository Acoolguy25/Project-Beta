#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// Snapshot-driven power shares: one rounded segment per team, sized by its share of all power,
    /// with a details card on hover, a marker under your own segment and, at the start of a match, the
    /// rule the bar decides. The bar, segment template and card are authored in the DI_HUD prefab
    /// (DI_Authoring); hover uses the same screen rectangles as the bar.
    /// </summary>
    public sealed class DI_PowerBar : MonoBehaviour {
        sealed class Segment {
            public RectTransform rect;
            public Image fill;
            public TextMeshProUGUI label;
            public GameObject youMarker;
            public Color color;
            public string title, details;
        }

        [Tooltip("Track the segments are laid out in.")]
        [SerializeField] RectTransform bar;
        [Tooltip("Inactive segment (Image with a TMP label child) copied once per team.")]
        [SerializeField] Image segmentTemplate;
        [Tooltip("Gap between neighbouring segments, in canvas units.")]
        [SerializeField, Min(0f)] float segmentGap = 3f;
        [Tooltip("Name of the child of the segment template shown only under your own team's segment.")]
        [SerializeField] string youMarkerName = "You";
        [Tooltip("Smallest share that gets a percentage label; the hover card covers the rest.")]
        [SerializeField, Range(0f, 0.3f)] float labelMinShare = 0.06f;
        [Tooltip("Pixels of air round your own segment's label when the segment is widened to fit it.")]
        [SerializeField, Min(0f)] float ownLabelPadding = 12f;
        [Tooltip("How far other teams' segments are dimmed toward the track, so yours stands out.")]
        [SerializeField, Range(0f, 1f)] float othersDim = 0.3f;
        [SerializeField] Color dimColor = new(0.1f, 0.12f, 0.16f);

        [Header("Rule")]
        [Tooltip("Caption under the bar at the start of a match: how the bar decides the match.")]
        [SerializeField] HudPopup ruleHint;
        [Tooltip("Seconds into a match the rule caption stays up.")]
        [SerializeField, Min(0f)] float ruleSeconds = 25f;
        [Tooltip("The caption comes back for the match's last this-many seconds, when the rule decides it.")]
        [SerializeField, Min(0f)] float ruleFinalSeconds = 60f;

        [Header("Details card")]
        [SerializeField] RectTransform tooltip;
        [SerializeField] Image tooltipSwatch;
        [SerializeField] TMP_Text tooltipTitle;
        [SerializeField] TMP_Text tooltipBody;
        [SerializeField] Color labelColor = new(0.6f, 0.64f, 0.69f);
        [SerializeField] Color noteColor = new(0.49f, 0.53f, 0.59f);
        [SerializeField] string youSuffix = "you";
        [Tooltip("Last line of the card. {0} power per base.")]
        [SerializeField] string footerFormat = "Power = troops + {0} per base. Most power when time runs out wins; a tie goes to most bases.";

        readonly Dictionary<int, Segment> segments = new();
        readonly List<int> removed = new();
        readonly List<float> percents = new();
        [Tooltip("Share text on every segment; dark, since every team colour is bright.")]
        [SerializeField] Color segmentTextColor = new(0.04f, 0.05f, 0.08f);

        void Awake() {
            segmentTemplate.gameObject.SetActive(false);
            tooltip.gameObject.SetActive(false);
            bar.gameObject.SetActive(false);
        }

        public void SetState(DI_StateBroadcast state, Func<int, Color> teamColor, Func<int, string> teamName) {
            var powers = DI_Rules.CalculatePower(state);
            long total = 0;
            foreach (DI_TeamPower power in powers.Values) total += power.Power;
            removed.Clear();
            foreach (int team in segments.Keys)
                if (!powers.ContainsKey(team)) removed.Add(team);
            foreach (int team in removed) {
                Destroy(segments[team].rect.gameObject);
                segments.Remove(team);
            }
            bar.gameObject.SetActive(total > 0);
            if (ruleHint != null)
                ruleHint.SetVisible(total > 0 && !state.matchEnded && state.matchElapsed > 0f
                    && (state.matchElapsed < ruleSeconds || state.secondsRemaining <= ruleFinalSeconds));
            string label = ColorUtility.ToHtmlStringRGB(labelColor), note = ColorUtility.ToHtmlStringRGB(noteColor);
            // One precision for the whole bar (and the standings, which use the same rule).
            percents.Clear();
            if (total > 0)
                foreach (var entry in powers) percents.Add((float)((double)entry.Value.Power / total) * 100f);
            int decimals = DI_Rules.ShareDecimals(percents);
            // Your segment always carries its label, so it never draws narrower than a label needs ("4.9%" in 27 px
            // read ".9%"); the others give up that width in proportion. The text still says the true share.
            float yourShare = total > 0 && powers.TryGetValue(state.yourTeamId, out DI_TeamPower own) ? (float)((double)own.Power / total) : 0f;
            float yourWidth = yourShare > 0f ? Mathf.Max(yourShare, labelMinShare, OwnLabelShare(state.yourTeamId, yourShare, decimals)) : 0f;
            float othersScale = yourShare < 1f ? (1f - yourWidth) / (1f - yourShare) : 1f;
            float start = 0f;
            // (yourWidth is a share of the bar; the others shrink to make room.)
            foreach (var entry in powers) {
                int team = entry.Key;
                DI_TeamPower power = entry.Value;
                if (!segments.TryGetValue(team, out Segment segment)) {
                    Image fill = Instantiate(segmentTemplate, segmentTemplate.transform.parent);
                    fill.name = $"Team {team}";
                    fill.gameObject.SetActive(true);
                    Color color = teamColor(team);
                    fill.color = color;
                    segment = new Segment {
                        rect = fill.rectTransform, fill = fill, color = color,
                        label = fill.GetComponentInChildren<TextMeshProUGUI>(true),
                        youMarker = fill.transform.Find(youMarkerName)?.gameObject,
                    };
                    // One text colour on every segment (light and dark ones mixed read as two kinds of label).
                    segment.label.color = segmentTextColor;
                    segments.Add(team, segment);
                }
                float share = total > 0 ? (float)((double)power.Power / total) : 0f;
                float width = team == state.yourTeamId ? yourWidth : share * othersScale;
                segment.rect.anchorMin = new Vector2(start, 0f);
                segment.rect.anchorMax = new Vector2(start + width, 1f);
                segment.rect.offsetMin = new Vector2(segmentGap * 0.5f, 0f);
                segment.rect.offsetMax = new Vector2(-segmentGap * 0.5f, 0f);
                bool yours = team == state.yourTeamId;
                // Only label shares wide enough to read (the hover card covers the rest), but always your own.
                segment.label.text = share >= labelMinShare || yours && share > 0f
                    ? DI_Rules.FormatShare(share * 100f, decimals) + "%" : string.Empty;
                segment.fill.color = yours ? segment.color : Color.Lerp(segment.color, dimColor, othersDim);
                if (segment.youMarker != null && segment.youMarker.activeSelf != yours)
                    segment.youMarker.SetActive(yours);
                int speedBases = 0;
                if (state.baseTeams != null && state.baseSpeedBases != null) {
                    int count = Mathf.Min(state.baseTeams.Length, state.baseSpeedBases.Length);
                    for (int i = 0; i < count; i++)
                        if (state.baseTeams[i] == team && state.baseSpeedBases[i]) speedBases++;
                }
                float teamSpeed = DI_Rules.TeamMoveSpeed(state.moveSpeed, speedBases, state.speedBaseBonus);
                segment.title = yours ? $"{teamName(team)}  <color=#{label}>· {youSuffix}</color>" : teamName(team);
                string speedNote = speedBases == 1 ? "1 speed base" : $"{speedBases} speed bases";
                segment.details =
                    $"<color=#{label}>Power</color><pos=46%>{power.Power:N0}  <color=#{note}>{DI_Rules.FormatShare(share * 100f, decimals)}%</color>\n" +
                    $"<color=#{label}>Troops</color><pos=46%>{power.troops:N0}\n" +
                    $"<color=#{label}>Bases</color><pos=46%>{power.bases}\n" +
                    $"<color=#{label}>Move speed</color><pos=46%>×{teamSpeed / Mathf.Max(0.01f, state.moveSpeed):0.##}  <color=#{note}>{speedNote}</color>\n" +
                    $"<size=85%><color=#{note}>{string.Format(footerFormat, DI_Rules.BasePower)}</color></size>";
                start += width;
            }
            UpdateHover();
        }

        public bool ContainsPointer(Vector2 position) => bar != null && bar.gameObject.activeInHierarchy &&
            (RectTransformUtility.RectangleContainsScreenPoint(bar, position) ||
             tooltip.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(tooltip, position));

        /// <summary>The share of the bar your segment needs to show its label in full, with a little air.</summary>
        float OwnLabelShare(int team, float share, int decimals) {
            float barWidth = bar != null ? bar.rect.width : 0f;
            TextMeshProUGUI label = segmentTemplate != null ? segmentTemplate.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            if (barWidth <= 0f || label == null) return 0f;
            float text = label.GetPreferredValues(DI_Rules.FormatShare(share * 100f, decimals) + "%").x;
            return (text + ownLabelPadding + segmentGap) / barWidth;
        }

        void Update() => UpdateHover();

        void UpdateHover() {
            if (tooltip == null) return;
            if (Mouse.current != null && Application.isFocused && bar.gameObject.activeInHierarchy) {
                Vector2 pointer = Mouse.current.position.ReadValue();
                foreach (Segment segment in segments.Values) {
                    if (!RectTransformUtility.RectangleContainsScreenPoint(segment.rect, pointer)) continue;
                    tooltipSwatch.color = segment.color;
                    tooltipTitle.text = segment.title;
                    tooltipBody.text = segment.details;
                    tooltip.gameObject.SetActive(true);
                    return;
                }
            }
            tooltip.gameObject.SetActive(false);
        }
    }
}
#endif
