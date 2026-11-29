using FishNet.Object;
using FishNet.Object.Synchronizing;
using RyanAssets.Shared.Declarations;
using UnityEngine;

namespace RyanAssets.Tools.Shared {
    /// <summary>Replicated utility light. Charge is intentionally unlimited; game
    /// modes can make visibility itself a cost without stranding a dark player.</summary>
    public sealed class ToolFlashlightShared : ToolBaseShared {
        public readonly SyncVar<bool> LightOn = new(false);
        public readonly SyncVar<Vector3> AimDirection = new(Vector3.forward);
        /// <summary>A game's tint for the beam (a lantern skin); alpha 0 keeps the prefab's own colour. Set on the server.</summary>
        public readonly SyncVar<Color> BeamColor = new(default(Color));
        [SerializeField] Light beam;
        [SerializeField] float toggleCooldown = 0.2f;
        float nextToggle, nextAim;
        Color defaultBeamColor = Color.white;
        public bool IsIlluminating => LightOn.Value && equipped;
        public Vector3 BeamDirection => AimDirection.Value.normalized;

        [ServerRpc]
        public void ToggleLightServerRpc() {
            if (Time.unscaledTime < nextToggle || !equipped || connectedCharacter == null
                || connectedCharacter.GetComponent<IEntity>()?.IsDead == true) return;
            nextToggle = Time.unscaledTime + toggleCooldown;
            LightOn.Value = !LightOn.Value;
            if (LightOn.Value)
                PlayAudioRpc(0);
            else
                PlayAudioRpc(1);
        }

        [ServerRpc]
        public void AimServerRpc(Vector3 direction) {
            if (Time.unscaledTime < nextAim || !equipped
                || !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z)
                || direction.sqrMagnitude < 0.5f || direction.sqrMagnitude > 1.5f) return;
            nextAim = Time.unscaledTime + 0.07f;
            AimDirection.Value = direction.normalized;
        }

        protected override void Awake() {
            base.Awake();
            if (beam != null) defaultBeamColor = beam.color;
        }

        void LateUpdate() {
            if (beam == null) return;
            beam.enabled = IsIlluminating;
            beam.color = BeamColor.Value.a > 0f ? BeamColor.Value : defaultBeamColor;
            if (connectedCharacter == null) return;
            // The owner sees a beam from their lens; observers see the same light
            // aimed from the character. Only direction is accepted over the wire.
            Camera camera = IsOwner ? Camera.main : null;
            if (camera != null) {
                beam.transform.SetPositionAndRotation(camera.transform.position + camera.transform.right * 0.12f, camera.transform.rotation);
            } else {
                Transform eye = connectedCharacter.transform.Find("CharacterCamera");
                beam.transform.position = eye != null ? eye.position : connectedCharacter.transform.position + Vector3.up * 1.6f;
                beam.transform.rotation = Quaternion.LookRotation(BeamDirection);
            }
        }
    }
}
