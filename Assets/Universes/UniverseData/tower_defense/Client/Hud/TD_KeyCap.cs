using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tower_defense.Client {
    /// <summary>
    /// A key cap authored into a HUD line (the same white chip the hotbar, ability pills and votes use), so every
    /// key hint on screen has one look. Holds the letter, set from the controller's bindings.
    /// </summary>
    [System.Serializable]
    public sealed class TD_KeyCap {
        public GameObject root;
        public TMP_Text letter;

        public void Set(string key, bool show = true) {
            if (root == null) return;
            if (root.activeSelf != show) root.SetActive(show);
            if (show && letter != null && letter.text != key) letter.text = key;
        }
    }
}
