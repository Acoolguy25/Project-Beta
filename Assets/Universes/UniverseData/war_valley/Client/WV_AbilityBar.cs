using System;
using System.Collections;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.Characters.Shared;
using RyanAssets.GameFeel;
using RyanAssets.Shop;
using RyanAssets.Shop.Client;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// The commander's ability keys: one slot per equipped ability (bought and equipped in the shop),
    /// Q and E by default. A slot shows the ability's icon, its key and a cooldown sweep. An ability
    /// with no target fires on the key; one with a target arms a ring that follows the cursor, a left
    /// click lands it, right click or Escape cancels. The server decides everything and tells every
    /// client when an ability happens, so the effects are played here for all of them.
    /// </summary>
    public sealed class WV_AbilityBar : MonoBehaviour {
        [Serializable]
        public sealed class Slot {
            public GameObject root;
            public Button button;
            public Image background;
            public Image icon;
            public Image cooldownFill;
            public TMP_Text cooldownLabel;
            public TMP_Text keyLabel;
            /// <summary>The slot's authored surface colour, shown whenever it is not armed.</summary>
            [NonSerialized] public Color readyColor;
        }

        [SerializeField] Slot[] slots = new Slot[WV_ShopCatalog.AbilitySlots];
        [SerializeField] InputAction firstInput = new("Ability 1", InputActionType.Button, "<Keyboard>/q");
        [SerializeField] InputAction secondInput = new("Ability 2", InputActionType.Button, "<Keyboard>/e");
        [Tooltip("The ring that follows the cursor while a targeted ability is armed (the range outline prefab).")]
        [SerializeField] WV_RangeIndicator ringPrefab;
        [Tooltip("Theme icons by name; shared with the shop panel.")]
        [SerializeField] ShopIcons icons;
        [SerializeField] Color coolingTint = new(0.55f, 0.58f, 0.66f);
        [Tooltip("Ring colour while armed.")]
        [SerializeField] Color armedTint = new(0.45f, 0.85f, 1f);

        readonly WV_AbilityDefinition[] equipped = new WV_AbilityDefinition[WV_ShopCatalog.AbilitySlots];
        readonly Dictionary<WV_AbilityId, float> readyAt = new();
        /// <summary>Salvos of each commander's current barrage seen so far, to draw each salvo where the server fired it.</summary>
        readonly Dictionary<int, int> barrageSalvos = new();
        readonly List<GameCharacter> stunnedScratch = new();
        const float StunSparkInterval = 0.5f;
        ClientManager manager;
        bool registered;
        WV_AbilityDefinition armed;
        WV_RangeIndicator ring;

        /// <summary>A targeted ability is waiting for a click: the world click belongs to it.</summary>
        public bool Armed => armed != null;

        /// <summary>A new round: every ability is ready again (the server resets its own cooldowns too).</summary>
        public void ResetCooldowns() {
            readyAt.Clear();
            barrageSalvos.Clear();
        }

        public void BindRing(WV_RangeIndicator prefab) {
            if (prefab != null) ringPrefab = prefab;
        }

        // ---------------------------------------------------------------- lifecycle

        void Awake() {
            for (int i = 0; i < slots.Length; i++) {
                int index = i;
                if (slots[i]?.button != null) slots[i].button.onClick.AddListener(() => Use(index));
                if (slots[i]?.background != null) slots[i].readyColor = slots[i].background.color;
            }
            if (slots.Length > 0 && slots[0].keyLabel != null) slots[0].keyLabel.text = firstInput.GetBindingDisplayString(0);
            if (slots.Length > 1 && slots[1].keyLabel != null) slots[1].keyLabel.text = secondInput.GetBindingDisplayString(0);
            Refresh();
        }

        void OnEnable() {
            firstInput.Enable();
            secondInput.Enable();
            ShopState.InventoryChanged += Refresh;
            Register();
            Refresh();
        }

        void OnDisable() {
            firstInput.Disable();
            secondInput.Disable();
            ShopState.InventoryChanged -= Refresh;
            Unregister();
            Disarm();
        }

        void Register() {
            if (registered) return;
            manager = InstanceFinder.ClientManager;
            if (manager == null) return;
            manager.RegisterBroadcast<WV_AbilityResult>(OnResult);
            manager.RegisterBroadcast<WV_AbilityCast>(OnCast);
            registered = true;
        }

        void Unregister() {
            if (!registered) return;
            registered = false;
            if (manager == null) return;
            manager.UnregisterBroadcast<WV_AbilityResult>(OnResult);
            manager.UnregisterBroadcast<WV_AbilityCast>(OnCast);
            manager = null;
        }

        void Update() {
            if (!registered) Register();
            if (firstInput.WasPressedThisFrame()) Use(0);
            if (secondInput.WasPressedThisFrame()) Use(1);
            DrawCooldowns();
        }

        // ---------------------------------------------------------------- slots

        /// <summary>Shows the abilities the player has equipped, in the order they equipped them.</summary>
        void Refresh() {
            Array.Clear(equipped, 0, equipped.Length);
            int next = 0;
            foreach (string id in ShopState.Equipped) {
                if (next < equipped.Length && WV_Abilities.TryGetByShopId(id, out WV_AbilityDefinition ability))
                    equipped[next++] = ability;
            }
            for (int i = 0; i < slots.Length; i++) {
                Slot slot = slots[i];
                if (slot?.root == null) continue;
                WV_AbilityDefinition ability = equipped[i];
                slot.root.SetActive(ability != null);
                if (ability == null) continue;
                slot.icon.sprite = Icon(ability.Icon);
                slot.icon.color = ability.Tint;
            }
            if (armed != null && Array.IndexOf(equipped, armed) < 0) Disarm();
        }

        Sprite Icon(string iconName) {
            return icons != null ? icons.Get(iconName) : null;
        }

        void DrawCooldowns() {
            for (int i = 0; i < slots.Length; i++) {
                WV_AbilityDefinition ability = equipped[i];
                Slot slot = slots[i];
                if (ability == null || slot?.root == null) continue;
                float left = readyAt.TryGetValue(ability.Id, out float ready) ? ready - Time.unscaledTime : 0f;
                bool cooling = left > 0f;
                float total = ability.CooldownAt(Mathf.Max(1, ShopState.RankOf(ability.ShopId)));
                slot.cooldownFill.enabled = cooling;
                if (cooling) slot.cooldownFill.fillAmount = Mathf.Clamp01(left / total);
                slot.cooldownLabel.text = cooling ? Mathf.CeilToInt(left).ToString() : string.Empty;
                slot.background.color = armed == ability ? armedTint : slot.readyColor;
                slot.icon.color = cooling ? coolingTint : ability.Tint;
            }
        }

        // ---------------------------------------------------------------- using

        void Use(int index) {
            if (index >= equipped.Length || equipped[index] == null) return;
            WV_AbilityDefinition ability = equipped[index];
            if (readyAt.TryGetValue(ability.Id, out float ready) && ready > Time.unscaledTime) {
                GameSfx.Play(SfxCue.Error);
                return;
            }
            if (armed == ability) {
                Disarm();
                return;
            }
            Disarm();
            if (!ability.Targeted) {
                Send(ability, Vector3.zero);
                return;
            }
            armed = ability;
            GameSfx.Play(SfxCue.UiClick);
            if (ringPrefab != null) {
                ring = Instantiate(ringPrefab);
                ring.SetRadius(ability.RadiusAt(Mathf.Max(1, ShopState.RankOf(ability.ShopId))));
                ring.SetSelected(true);
            }
        }

        void Disarm() {
            armed = null;
            if (ring != null) Destroy(ring.gameObject);
            ring = null;
        }

        /// <summary>
        /// While armed, follows the cursor with the ring and lands the ability on a left click. Call it
        /// every frame instead of the usual world click handling.
        /// </summary>
        public void HandlePointer(Camera camera, Mouse mouse, bool overHud) {
            if (armed == null || camera == null || mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame || Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) {
                Disarm();
                return;
            }
            if (overHud) return;
            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit ground, float.MaxValue, WV_Rules.OrderGroundMask, QueryTriggerInteraction.Ignore))
                return;
            if (ring != null) ring.transform.position = ground.point;
            if (!mouse.leftButton.wasPressedThisFrame) return;
            WV_AbilityDefinition ability = armed;
            Disarm();
            Send(ability, ground.point);
        }

        void Send(WV_AbilityDefinition ability, Vector3 position) {
            if (manager == null || !manager.Started) return;
            manager.Broadcast(new WV_AbilityRequest { ability = (byte)ability.Id, position = position });
        }

        // ---------------------------------------------------------------- answers and effects

        void OnResult(WV_AbilityResult result, Channel channel) {
            var id = (WV_AbilityId)result.ability;
            if (result.cooldown > 0f) readyAt[id] = Time.unscaledTime + result.cooldown;
            if ((WV_AbilityResultCode)result.result != WV_AbilityResultCode.Ok && (WV_AbilityResultCode)result.result != WV_AbilityResultCode.Cooling)
                GameSfx.Play(SfxCue.Error);
        }

        void OnCast(WV_AbilityCast cast, Channel channel) {
            var ability = WV_Abilities.Get((WV_AbilityId)cast.ability);
            float radius = ability.RadiusAt(cast.rank);
            switch (ability.Id) {
                case WV_AbilityId.AirStrike when !cast.impact:
                    GameSfx.PlayAt(SfxCue.Alarm, cast.position);
                    StartCoroutine(Warning(cast.position, radius, WV_Abilities.AirStrikeDelay));
                    break;
                case WV_AbilityId.AirStrike:
                    StartCoroutine(Barrage(cast.position, radius));
                    break;
                case WV_AbilityId.FieldRepair when cast.impact:
                    GameFx.Play(FxKind.Heal, cast.position, radius * 0.12f);
                    GameSfx.PlayAt(SfxCue.Build, cast.position);
                    break;
                case WV_AbilityId.RallyCry when cast.impact:
                    GameFx.Play(FxKind.Heal, cast.position, 3f);
                    GameSfx.PlayAt(SfxCue.Horn, cast.position);
                    break;
                case WV_AbilityId.SupplyDrop when cast.impact:
                    GameFx.Play(FxKind.CoinBurst, cast.position, 3f);
                    GameSfx.PlayAt(SfxCue.Coin, cast.position);
                    break;
                case WV_AbilityId.Barrage when !cast.impact:
                    barrageSalvos[cast.clientId] = 0;
                    GameSfx.PlayAt(SfxCue.Alarm, cast.position);
                    StartCoroutine(Warning(cast.position, radius, WV_Abilities.BarrageDelay
                        + WV_Abilities.BarrageSalvoInterval * (WV_Abilities.BarrageSalvos - 1)));
                    break;
                case WV_AbilityId.Barrage:
                    barrageSalvos.TryGetValue(cast.clientId, out int salvo);
                    barrageSalvos[cast.clientId] = salvo + 1;
                    StartCoroutine(Salvo(WV_Abilities.BarrageShells(cast.position, radius, salvo)));
                    break;
                case WV_AbilityId.Reinforcements when cast.impact:
                    GameFx.Play(FxKind.ShockwaveRing, cast.position, ability.Tint, 3f);
                    GameFx.Play(FxKind.DustPuff, cast.position, 4f);
                    GameSfx.PlayAt(SfxCue.Horn, cast.position);
                    break;
                case WV_AbilityId.ShockWave when !cast.impact:
                    StartCoroutine(Warning(cast.position, radius, WV_Abilities.ShockWaveDelay));
                    GameSfx.PlayAt(SfxCue.Whoosh, cast.position);
                    break;
                case WV_AbilityId.ShockWave:
                    GameFx.Play(FxKind.ShockwaveRing, cast.position, ability.Tint, radius * 0.25f);
                    GameFx.Play(FxKind.Sparks, cast.position + Vector3.up, ability.Tint, radius * 0.15f);
                    GameSfx.PlayAt(SfxCue.ExplosionLarge, cast.position, 0.5f);
                    StartCoroutine(Stunned(cast.position, radius, ability.PowerAt(cast.rank), ability.Tint));
                    break;
            }
        }

        /// <summary>One barrage salvo: its shells land a beat apart on the points the server hit.</summary>
        IEnumerator Salvo(Vector3[] shells) {
            foreach (Vector3 shell in shells) {
                GameFx.Explosion(shell, large: true, radius: WV_Abilities.BarrageShellRadius * 4f);
                GameSfx.PlayAt(SfxCue.ExplosionLarge, shell, 0.6f);
                yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.06f, 0.16f));
            }
        }

        /// <summary>
        /// Sparks crackle over every enemy the shock wave caught until the stun wears off, so the
        /// commander sees which ones are frozen. The server decides who is stunned; this mirrors it from
        /// the same circle.
        /// </summary>
        IEnumerator Stunned(Vector3 centre, float radius, float seconds, Color tint) {
            stunnedScratch.Clear();
            if (GameCharacter.TeamToCharacter.TryGetValue(WV_Alliances.GetWaveSide(), out List<GameCharacter> wave) && wave != null) {
                foreach (GameCharacter enemy in wave) {
                    if (enemy == null || enemy.IsDead) continue;
                    Vector3 offset = enemy.transform.position - centre;
                    offset.y = 0f;
                    if (offset.sqrMagnitude <= radius * radius) stunnedScratch.Add(enemy);
                }
            }
            var caught = new List<GameCharacter>(stunnedScratch);
            float until = Time.time + seconds;
            while (Time.time < until && caught.Count > 0) {
                foreach (GameCharacter enemy in caught) {
                    if (enemy == null || enemy.IsDead) continue;
                    Collider body = enemy.GetComponent<Collider>();
                    float height = body != null ? body.bounds.size.y : 5f;
                    GameFx.Play(FxKind.Sparks, enemy.transform.position + Vector3.up * height * 1.05f, tint, 0.9f);
                }
                yield return new WaitForSeconds(StunSparkInterval);
            }
        }

        IEnumerator Warning(Vector3 position, float radius, float seconds) {
            if (ringPrefab == null) yield break;
            WV_RangeIndicator marker = Instantiate(ringPrefab, position, Quaternion.identity);
            marker.SetRadius(radius);
            marker.SetSelected(true);
            yield return new WaitForSecondsRealtime(seconds);
            if (marker != null) Destroy(marker.gameObject);
        }

        IEnumerator Barrage(Vector3 centre, float radius) {
            for (int i = 0; i < WV_Abilities.AirStrikeBombs; i++) {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * radius * 0.8f;
                Vector3 point = centre + new Vector3(offset.x, 0f, offset.y);
                GameFx.Explosion(point, large: i % 2 == 0, radius: radius * 4f);
                GameSfx.PlayAt(SfxCue.ExplosionLarge, point, 0.7f);
                yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.05f, 0.14f));
            }
        }
    }
}
