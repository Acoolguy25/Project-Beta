using RyanAssets.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// One key of the tycoon's ability bar: the ability's icon, its key cap and level, a radial sweep that empties as it
    /// recharges (with the seconds left), and a ring that empties while it runs. Built by <c>TY_AbilityBarAuthoring</c>;
    /// <see cref="TY_AbilityBar"/> feeds it.
    /// </summary>
    public sealed class TY_AbilitySlotView : MonoBehaviour {
        [SerializeField] Image icon;
        [Tooltip("Radial overlay that empties as the ability recharges.")]
        [SerializeField] Image cooldownFill;
        [Tooltip("Shown while the ability runs; its fill empties with the time left.")]
        [SerializeField] Image activeRing;
        [SerializeField] TMP_Text keyLabel, levelLabel, timerLabel;
        [Tooltip("Scaled for the 'ready' and 'not yet' punches.")]
        [SerializeField] RectTransform punchTarget;

        [Header("Look")]
        [Tooltip("Icon opacity while recharging, so the seconds on top read clearly.")]
        [SerializeField, Range(0f, 1f)] float rechargingIconAlpha = 0.3f;
        [SerializeField, Range(0f, 0.5f)] float readyPunch = 0.18f;
        [SerializeField, Range(0f, 0.5f)] float deniedPunch = 0.12f;

        TY_AbilityId ability;
        int level;
        float readyIn, cooldown, receivedAt;
        int shownSeconds = -1;
        bool wasReady = true;
        Color iconColor = Color.white;

        /// <summary>From this many seconds the timer counts in minutes ("2m"): three digits would cover the icon.</summary>
        const int LongWait = 100;

        public TY_AbilityId Ability => ability;

        /// <summary>Shows <paramref name="id"/> at <paramref name="abilityLevel"/>, ready in <paramref name="secondsToReady"/> as of <paramref name="now"/> (unscaled).</summary>
        public void Bind(TY_AbilityId id, int abilityLevel, float secondsToReady, string key, float now) {
            bool sameAbility = ability == id && level == abilityLevel;
            ability = id;
            level = abilityLevel;
            readyIn = Mathf.Max(0f, secondsToReady);
            cooldown = TY_Abilities.Cooldown(id, abilityLevel);
            receivedAt = now;
            if (keyLabel.text != key) keyLabel.text = key;
            if (!sameAbility) levelLabel.text = $"Lv {abilityLevel}";
            shownSeconds = -1;
            // A newly shown ability starts quietly; the same one keeps its ready state, so a wallet refresh does not punch.
            if (!sameAbility) wasReady = ReadyIn(now) <= 0f;
            Refresh(now);
        }

        float ReadyIn(float now) => Mathf.Max(0f, readyIn - (now - receivedAt));

        /// <summary>Called every frame by the bar: sweeps the recharge, counts the seconds, and punches when ready.</summary>
        public void Refresh(float now) {
            float left = ReadyIn(now);
            float activeLeft = TY_Abilities.ActiveLeft(ability, level, left);
            bool ready = left <= 0f, active = activeLeft > 0f;
            float fill = !ready && !active && cooldown > 0f ? Mathf.Clamp01(left / cooldown) : 0f;
            if (cooldownFill.fillAmount != fill) cooldownFill.fillAmount = fill;
            if (activeRing.gameObject.activeSelf != active) activeRing.gameObject.SetActive(active);
            if (active) activeRing.fillAmount = activeLeft / TY_Abilities.ActiveSeconds(ability, level);
            iconColor.a = ready || active ? 1f : rechargingIconAlpha;
            if (icon.color != iconColor) icon.color = iconColor;
            int seconds = !ready && !active ? Mathf.CeilToInt(left) : 0;
            if (seconds != shownSeconds) {
                shownSeconds = seconds;
                timerLabel.text = seconds <= 0 ? "" : seconds < LongWait ? seconds.ToString() : $"{Mathf.CeilToInt(seconds / 60f)}m";
            }
            if (ready && !wasReady) Punch.Scale(punchTarget, readyPunch);
            wasReady = ready;
        }

        /// <summary>Starts the recharge the moment the player presses (the server's next wallet corrects it).</summary>
        public void Predict(float now) {
            readyIn = cooldown;
            receivedAt = now;
            wasReady = false;
            Punch.Scale(punchTarget, readyPunch);
        }

        public void Deny() => Punch.Squash(punchTarget, deniedPunch);
    }
}
