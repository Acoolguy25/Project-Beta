using System;
using FishNet;
using RyanAssets.GameFeel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Keys for the abilities the player bought: Dash and Overdrive. The server decides whether one is ready; this
    /// only asks, and skips the request while the wallet says the ability is not bought or still recharging.
    /// </summary>
    public sealed class TY_AbilityInput : MonoBehaviour {
        public Key dashKey = Key.Q, overdriveKey = Key.E;

        /// <summary>A bought ability's key was pressed: true when it was ready (and asked for), false while it recharges.</summary>
        public event Action<TY_AbilityId, bool> Pressed;

        public Key KeyOf(TY_AbilityId ability) => ability == TY_AbilityId.Dash ? dashKey : overdriveKey;

        TY_WalletBroadcast wallet;
        bool hasWallet;
        float walletAt;

        public void SetWallet(in TY_WalletBroadcast value) {
            wallet = value;
            hasWallet = true;
            walletAt = Time.unscaledTime;
        }

        /// <summary>Seconds until the ability is ready, from the last wallet (0 = ready, +infinity = not bought).</summary>
        public float Remaining(TY_AbilityId ability) {
            if (!hasWallet || wallet.abilities.Level(ability) <= 0) return float.PositiveInfinity;
            float left = ability == TY_AbilityId.Dash ? wallet.dashReady : wallet.overdriveReady;
            return Mathf.Max(0f, left - (Time.unscaledTime - walletAt));
        }

        void Update() {
            var keyboard = Keyboard.current;
            if (keyboard == null || InstanceFinder.ClientManager == null || !InstanceFinder.ClientManager.Started) return;
            if (UnityEngine.EventSystems.EventSystem.current != null) {
                var selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                if (selected != null && selected.GetComponent<TMPro.TMP_InputField>() != null) return;
            }
            if (keyboard[dashKey].wasPressedThisFrame) Use(TY_AbilityId.Dash);
            if (keyboard[overdriveKey].wasPressedThisFrame) Use(TY_AbilityId.Overdrive);
        }

        void Use(TY_AbilityId ability) {
            float remaining = Remaining(ability);
            if (float.IsPositiveInfinity(remaining)) return;
            bool ready = remaining <= 0f;
            if (ready) InstanceFinder.ClientManager.Broadcast(new TY_AbilityRequest { ability = ability });
            Pressed?.Invoke(ability, ready);
        }
    }
}
