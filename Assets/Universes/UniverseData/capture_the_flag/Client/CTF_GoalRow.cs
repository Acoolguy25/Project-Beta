using RyanAssets.UI.GameHud;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>One line of the career card: the goal, a slim progress bar and "34 / 50" in a right-aligned column.</summary>
    public sealed class CTF_GoalRow : MonoBehaviour {
        public TMP_Text label, value;
        public HudBar bar;

        public void Show(in CTF_Goal goal, Color barColor, Color doneColor, Color textColor) {
            gameObject.SetActive(true);
            label.text = goal.label;
            value.SetText("{0} / {1}", (float)goal.value, goal.target); // float: two ints are ambiguous with TMP's (span, start, length) overload
            bar.Value = goal.Progress;
            bar.SetColor(goal.Done ? doneColor : barColor);
            label.color = value.color = goal.Done ? doneColor : textColor;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
