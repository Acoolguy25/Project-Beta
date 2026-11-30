using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.capture_the_flag.Client {
    /// <summary>
    /// One line of the roster board: name, flags, eliminations and deaths in fixed right-aligned columns
    /// on a striped backing. Your own line gets a tinted backing and the highlight colour.
    /// </summary>
    public sealed class CTF_BoardRow : MonoBehaviour {
        public Image background;
        public TMP_Text nameLabel, flags, kills, deaths;

        /// <param name="stripe">Every other row gets the stripe backing, so the eye can follow a line across.</param>
        public void Show(in CTF_BotView row, int myId, bool stripe, CTF_RosterBoard.Look look) {
            gameObject.SetActive(true);
            bool me = row.actorId == myId;
            nameLabel.text = CTF_Board.NameOf(row, myId);
            flags.SetText("{0}", row.captures);
            kills.SetText("{0}", row.kills);
            deaths.SetText("{0}", row.deaths);
            Color text = me ? look.highlight : look.text;
            nameLabel.color = flags.color = kills.color = deaths.color = text;
            nameLabel.fontStyle = me ? FontStyles.Bold : FontStyles.Normal;
            background.color = me ? look.ownRow : stripe ? look.stripe : Color.clear;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
