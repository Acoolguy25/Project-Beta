using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.Retention.Client;
using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// Standing goals beside the challenges panel (J): wins, MVPs, best streak, captures and each gun's
    /// mastery, from the server's <see cref="CTF_CareerBroadcast"/>. Daily challenges run out for the
    /// day and the level track ends at 30; these never do, so a capped player always has a next number.
    /// Opens and closes with the panel.
    /// </summary>
    public sealed class CTF_CareerCard : MonoBehaviour {
        public HudPopup card;
        public TMP_Text header;
        [Tooltip("Goal slots (the authoring builds one per goal the card can list).")]
        public CTF_GoalRow[] rows;
        [Tooltip("Done goals and mastered guns.")]
        public Color doneColor = new(1f, 0.8f, 0.25f);
        [Tooltip("Open goals' bars: the challenges panel's colour, so the two cards read as one pair.")]
        public Color barColor = new(0.2f, 0.78f, 0.45f);
        public Color textColor = new(0.93f, 0.95f, 0.98f);
        [Tooltip("The card's top lines up with the challenges panel's beside it.")]
        public bool alignWithChallenges = true;

        ClientManager manager;
        RetentionHud retention;
        CTF_CareerBroadcast career;
        bool hasCareer;
        readonly List<CTF_Goal> goals = new();
        readonly Vector3[] corners = new Vector3[4];

        void OnDestroy() {
            if (manager != null) manager.UnregisterBroadcast<CTF_CareerBroadcast>(OnCareer);
        }

        void Update() {
            if (manager == null && InstanceFinder.ClientManager != null) {
                manager = InstanceFinder.ClientManager;
                manager.RegisterBroadcast<CTF_CareerBroadcast>(OnCareer);
            }
            if (retention == null) retention = GetComponentInChildren<RetentionHud>(true);
            if (card == null) return;
            bool show = hasCareer && retention != null && retention.ChallengesOpen && !retention.Hidden;
            if (show && alignWithChallenges) AlignTop();
            if (show == card.Visible) return;
            if (show) {
                Draw();
                card.Show();
            } else card.Hide();
        }

        void OnCareer(CTF_CareerBroadcast message, Channel channel) {
            career = message;
            hasCareer = true;
            if (card != null && card.Visible) Draw();
        }

        void Draw() {
            header.text = CTF_Goals.CardHeader(career);
            CTF_Goals.CardRows(career, goals);
            for (int i = 0; i < rows.Length; i++) {
                if (i < goals.Count) rows[i].Show(goals[i], barColor, doneColor, textColor);
                else rows[i].Hide();
            }
        }

        /// <summary>Puts the card's top level with the challenges panel's (the panel's height depends on its rows).</summary>
        void AlignTop() {
            RectTransform panel = retention.ChallengesPanelRect;
            var rect = (RectTransform)card.transform;
            if (panel == null || rect.parent == null) return;
            panel.GetWorldCorners(corners);
            float top = ((RectTransform)rect.parent).InverseTransformPoint(corners[1]).y;
            rect.pivot = new Vector2(rect.pivot.x, 1f);
            Vector3 local = rect.localPosition;
            if (Mathf.Abs(local.y - top) > 0.5f) rect.localPosition = new Vector3(local.x, top, local.z);
        }
    }
}
