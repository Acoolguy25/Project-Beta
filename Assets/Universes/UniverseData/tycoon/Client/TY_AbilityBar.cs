using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// The keys of the triggered abilities the player bought in the shop (Dash on Q, Overdrive on E), so they can see
    /// they have them, which key fires each and when each is ready again. A slot shows only once its ability is bought,
    /// and the bar hides while none is. Fed from the wallet by <see cref="TY_Hud"/> and from key presses by
    /// <see cref="TY_AbilityInput"/>.
    /// </summary>
    public sealed class TY_AbilityBar : MonoBehaviour {
        [Tooltip("One slot per triggered ability, in this order: Dash, Overdrive.")]
        [SerializeField] TY_AbilitySlotView[] slots = new TY_AbilitySlotView[0];

        static readonly TY_AbilityId[] Triggered = { TY_AbilityId.Dash, TY_AbilityId.Overdrive };

        TY_AbilityInput input;
        /// <summary>Key cap text per triggered ability, read once when the keys are bound.</summary>
        readonly string[] keyNames = { "Q", "E" };

        void Awake() {
            foreach (TY_AbilitySlotView slot in slots) slot.gameObject.SetActive(false);
        }

        /// <summary>Connects the bar to the ability keys (for key caps, and to react the moment a key is pressed).</summary>
        public void Bind(TY_AbilityInput abilityInput) {
            if (input != null) input.Pressed -= OnPressed;
            input = abilityInput;
            if (input != null) input.Pressed += OnPressed;
            for (int i = 0; i < Triggered.Length; i++)
                if (input != null) keyNames[i] = input.KeyOf(Triggered[i]).ToString().ToUpperInvariant();
        }

        void OnDestroy() {
            if (input != null) input.Pressed -= OnPressed;
        }

        /// <summary>Shows the bought abilities from the player's latest wallet.</summary>
        public void Show(in TY_WalletBroadcast wallet) {
            float now = Time.unscaledTime;
            for (int i = 0; i < slots.Length && i < Triggered.Length; i++) {
                TY_AbilityId id = Triggered[i];
                int level = wallet.abilities.Level(id);
                bool owned = level > 0;
                if (slots[i].gameObject.activeSelf != owned) slots[i].gameObject.SetActive(owned);
                if (!owned) continue;
                float readyIn = id == TY_AbilityId.Dash ? wallet.dashReady : wallet.overdriveReady;
                slots[i].Bind(id, level, readyIn, keyNames[i], now);
            }
        }

        void Update() {
            float now = Time.unscaledTime;
            foreach (TY_AbilitySlotView slot in slots)
                if (slot.gameObject.activeSelf) slot.Refresh(now);
        }

        void OnPressed(TY_AbilityId id, bool ready) {
            int index = System.Array.IndexOf(Triggered, id);
            if (index < 0 || index >= slots.Length || !slots[index].gameObject.activeSelf) return;
            if (ready) slots[index].Predict(Time.unscaledTime);
            else slots[index].Deny();
        }
    }
}
