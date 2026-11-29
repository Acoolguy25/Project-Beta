using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.tower_defense.Client {
    /// <summary>
    /// One ability button (Airstrike, EMP) on the right edge: key, name and its state (ready, waves to
    /// recharge, or a padlock and the level that unlocks it; a locked pill is dimmed). Display only; the keys are read by the controller.
    /// </summary>
    [Serializable]
    public sealed class TD_AbilityPill {
        public CanvasGroup group;
        public RectTransform punch;
        public Image back, icon;
        [Tooltip("The key chip's face (dimmed with the rest of the pill while the ability is locked).")]
        public Image keyBack;
        [Tooltip("Padlock in front of the unlock level, shown only while the ability is locked.")]
        public Image lockIcon;
        public TMP_Text keyLabel, nameLabel, stateLabel;
    }
}
