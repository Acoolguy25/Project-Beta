using System.Collections.Generic;
using FishNet;
using RyanAssets.Cameras;
using RyanAssets.Characters.Shared;
using RyanAssets.Shop.Client;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>
    /// Puts every player's shop hat (<see cref="HS_Shop.HatSlot"/>) on their robot's head, as the shop kit reports
    /// loadouts (<see cref="ShopState"/>). A hat rides the head bone, so it nods and turns with the walk.
    /// It is drawn for everyone except where a body is not: the wearer's own first-person view (it would cover the
    /// lens) and a seeker's view of a blended hider (it would give them away); its shadow always stays, like the body's.
    /// </summary>
    public sealed class HS_Hats : MonoBehaviour {
        [SerializeField] HS_HatModel[] models = System.Array.Empty<HS_HatModel>();
        [Tooltip("Hides hats of blended hiders the same way their bodies are hidden.")]
        [SerializeField] HS_AbilityFeel abilityFeel;
        [Tooltip("How often (seconds) loadouts and characters are checked. Hat changes are rare, so this can be slow.")]
        [SerializeField, Min(0.05f)] float refreshSeconds = 0.25f;

        readonly Dictionary<LocalCharacter, HS_WornHat> worn = new();
        readonly List<LocalCharacter> scratch = new();
        float nextRefresh;

        public void Configure(HS_HatModel[] hatModels, HS_AbilityFeel feel) {
            models = hatModels;
            abilityFeel = feel;
        }

        void OnEnable() => ShopState.LoadoutChanged += OnLoadoutChanged;

        void OnDisable() {
            ShopState.LoadoutChanged -= OnLoadoutChanged;
            foreach (HS_WornHat hat in worn.Values)
                if (hat != null) Destroy(hat.gameObject);
            worn.Clear();
        }

        void OnLoadoutChanged(int clientId) => nextRefresh = 0f;

        void LateUpdate() {
            if (Time.unscaledTime >= nextRefresh) {
                nextRefresh = Time.unscaledTime + refreshSeconds;
                Refresh();
            }
            // Visibility follows the camera every frame, so switching to first person never flashes the hat over the lens.
            foreach (var pair in worn)
                if (pair.Key != null && pair.Value != null) pair.Value.SetDrawn(Drawn(pair.Key));
        }

        void Refresh() {
            scratch.Clear();
            foreach (var pair in worn)
                if (pair.Key == null || pair.Key.IsDead || pair.Value == null) scratch.Add(pair.Key);
            foreach (LocalCharacter gone in scratch) Remove(gone);

            foreach (List<GameCharacter> team in GameCharacter.TeamToCharacter.Values)
                foreach (GameCharacter character in team)
                    if (character is LocalCharacter local && local != null && !local.IsDead && local.OwnerId >= 0)
                        Wear(local, ShopState.EquippedIn(HS_Shop.Catalog, local.OwnerId, HS_Shop.HatSlot));
        }

        void Wear(LocalCharacter character, string hatId) {
            worn.TryGetValue(character, out HS_WornHat current);
            string want = hatId == HS_Cosmetics.NoHat ? null : hatId;
            if (current != null && current.HatId == want) return;
            if (current == null && want == null) return;
            Remove(character);
            GameObject prefab = PrefabOf(want);
            Transform head = HeadOf(character);
            if (prefab == null || head == null) return;
            GameObject hat = Instantiate(prefab, head);
            hat.name = "Hat (" + want + ")";
            // Upright on the robot whatever pose the head bone is in right now, and in the character's own units.
            hat.transform.SetPositionAndRotation(head.position, character.transform.rotation);
            float headScale = Mathf.Max(1e-4f, head.lossyScale.y);
            hat.transform.localScale = Vector3.one * (character.transform.lossyScale.y / headScale);
            var marker = hat.AddComponent<HS_WornHat>();
            marker.Init(want);
            marker.SetDrawn(Drawn(character));
            worn[character] = marker;
        }

        void Remove(LocalCharacter character) {
            if (character is null || !worn.Remove(character, out HS_WornHat hat)) return;
            if (hat != null) Destroy(hat.gameObject);
        }

        GameObject PrefabOf(string hatId) {
            if (hatId == null) return null;
            foreach (HS_HatModel model in models)
                if (model.id == hatId) return model.prefab;
            return null;
        }

        static Transform HeadOf(LocalCharacter character) {
            Animator animator = character.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head : character.CharacterCamera;
        }

        bool Drawn(LocalCharacter character) {
            CameraController cameras = CameraController.Instance;
            bool ownLens = cameras != null && cameras.activeCamera is FirstPersonController && CameraController.targetCharacter == character;
            bool blended = abilityFeel != null && abilityFeel.IsHiddenByBlend(character.OwnerId);
            return !ownLens && !blended;
        }
    }
}
