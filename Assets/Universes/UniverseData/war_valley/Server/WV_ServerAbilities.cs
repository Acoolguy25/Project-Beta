using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Connection;
using FishNet.Transporting;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Server {
    /// <summary>
    /// Runs the commander abilities bought in the shop. The client only asks (<see cref="WV_AbilityRequest"/>);
    /// the server checks that the ability is equipped, that it is not cooling down and that the target
    /// is sane, then applies the effect, starts the cooldown and tells every client so they can play it.
    /// Cooldowns last one round.
    /// </summary>
    public sealed class WV_ServerAbilities : MonoBehaviour {
        const int OverlapCapacity = 256;
        /// <summary>Abilities may be requested this often per commander, whatever their cooldown.</summary>
        const float RequestIntervalSeconds = 0.2f;

        readonly Dictionary<(int client, WV_AbilityId ability), float> readyAt = new();
        readonly Dictionary<int, float> nextRequest = new();
        readonly Collider[] overlap = new Collider[OverlapCapacity];
        readonly HashSet<EntityBase> seen = new();
        /// <summary>A commander's ability went off (for challenges and stats).</summary>
        public event Action<NetworkConnection, WV_AbilityDefinition> Used;

        WV_ServerShop shop;
        WV_ServerEconomy economy;
        WV_ServerTroops troops;
        Func<bool> roundLive;

        public void Initialize(WV_ServerShop serverShop, WV_ServerEconomy serverEconomy, WV_ServerTroops serverTroops,
            Func<bool> isRoundLive) {
            shop = serverShop;
            economy = serverEconomy;
            troops = serverTroops;
            roundLive = isRoundLive;
            InstanceFinder.ServerManager.RegisterBroadcast<WV_AbilityRequest>(OnRequest, true);
        }

        void OnDestroy() {
            if (InstanceFinder.ServerManager != null)
                InstanceFinder.ServerManager.UnregisterBroadcast<WV_AbilityRequest>(OnRequest);
        }

        /// <summary>A new round: every ability is ready again.</summary>
        public void ResetCooldowns() {
            readyAt.Clear();
            nextRequest.Clear();
        }

        // ---------------------------------------------------------------- requests

        void OnRequest(NetworkConnection sender, WV_AbilityRequest request, FishNet.Transporting.Channel channel) {
            if (sender == null || !sender.IsActive) return;
            float now = Time.time;
            if (nextRequest.TryGetValue(sender.ClientId, out float allowed) && now < allowed) return;
            nextRequest[sender.ClientId] = now + RequestIntervalSeconds;

            if (!Enum.IsDefined(typeof(WV_AbilityId), request.ability)) return;
            var id = (WV_AbilityId)request.ability;
            WV_AbilityDefinition ability = WV_Abilities.Get(id);
            WV_AbilityResultCode result = Check(sender, ability, request.position, out int rank);
            float cooldown = 0f;
            if (result == WV_AbilityResultCode.Ok) {
                cooldown = ability.CooldownAt(rank);
                readyAt[(sender.ClientId, id)] = now + cooldown;
                Used?.Invoke(sender, ability);
                Run(sender, ability, rank, request.position).Forget();
            } else if (result == WV_AbilityResultCode.Cooling) {
                cooldown = Mathf.Max(0f, readyAt[(sender.ClientId, id)] - now);
            } else if (result == WV_AbilityResultCode.NoRoom) {
                WV_ServerCommand.Notify(sender, "Soldier limit reached");
            }
            InstanceFinder.ServerManager.Broadcast(sender, new WV_AbilityResult {
                ability = request.ability, result = (byte)result, cooldown = cooldown
            }, true);
        }

        WV_AbilityResultCode Check(NetworkConnection sender, WV_AbilityDefinition ability, Vector3 position, out int rank) {
            rank = 0;
            if (roundLive == null || !roundLive()) return WV_AbilityResultCode.NoRound;
            if (!shop.Service.IsEquipped(sender, ability.ShopId)) return WV_AbilityResultCode.NotEquipped;
            rank = shop.Service.Rank(sender, ability.ShopId);
            if (rank <= 0) return WV_AbilityResultCode.NotEquipped;
            if (readyAt.TryGetValue((sender.ClientId, ability.Id), out float ready) && Time.time < ready)
                return WV_AbilityResultCode.Cooling;
            if (ability.Targeted && !IsSaneTarget(position)) return WV_AbilityResultCode.BadTarget;
            if (ability.Id == WV_AbilityId.Reinforcements && !troops.HasRoomForTroop(sender.ClientId))
                return WV_AbilityResultCode.NoRoom;
            return WV_AbilityResultCode.Ok;
        }

        /// <summary>A strike target must be a real point on the map.</summary>
        static bool IsSaneTarget(Vector3 position) {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)) return false;
            WV_PlayArea area = WV_PlayArea.Current;
            return area == null || area.MapArea.Contains(new Vector2(position.x, position.z));
        }

        // ---------------------------------------------------------------- effects

        async UniTaskVoid Run(NetworkConnection sender, WV_AbilityDefinition ability, int rank, Vector3 position) {
            int clientId = sender.ClientId;
            // Abilities without a target happen where the commander stands.
            if (!ability.Targeted) {
                LocalCharacter commander = shop.CharacterOf(clientId);
                position = commander != null ? commander.transform.position : Vector3.zero;
            }
            Broadcast(clientId, ability, rank, position, impact: false);
            switch (ability.Id) {
                case WV_AbilityId.AirStrike:
                    await UniTask.Delay(TimeSpan.FromSeconds(WV_Abilities.AirStrikeDelay), cancellationToken: destroyCancellationToken);
                    if (!roundLive()) return;
                    Broadcast(clientId, ability, rank, position, impact: true);
                    AirStrike(clientId, position, ability.RadiusAt(rank), ability.PowerAt(rank));
                    break;
                case WV_AbilityId.FieldRepair:
                    Repair(position, ability.RadiusAt(rank), ability.PowerAt(rank));
                    Broadcast(clientId, ability, rank, position, impact: true);
                    break;
                case WV_AbilityId.RallyCry:
                    troops.HealSquad(clientId, ability.PowerAt(rank));
                    Broadcast(clientId, ability, rank, position, impact: true);
                    break;
                case WV_AbilityId.SupplyDrop:
                    economy.Grant(clientId, (long)ability.PowerAt(rank), $"+{(long)ability.PowerAt(rank):N0}");
                    Broadcast(clientId, ability, rank, position, impact: true);
                    break;
                case WV_AbilityId.Barrage:
                    await Barrage(clientId, ability, rank, position);
                    break;
                case WV_AbilityId.Reinforcements:
                    Reinforce(sender, clientId, ability, rank);
                    break;
                case WV_AbilityId.ShockWave:
                    await UniTask.Delay(TimeSpan.FromSeconds(WV_Abilities.ShockWaveDelay), cancellationToken: destroyCancellationToken);
                    if (!roundLive()) return;
                    Stun(position, ability.RadiusAt(rank), ability.PowerAt(rank));
                    Broadcast(clientId, ability, rank, position, impact: true);
                    break;
            }
        }

        static void Broadcast(int clientId, WV_AbilityDefinition ability, int rank, Vector3 position, bool impact) {
            InstanceFinder.ServerManager.Broadcast(new WV_AbilityCast {
                clientId = clientId, ability = (byte)ability.Id, rank = (byte)rank, position = position, impact = impact
            }, true);
        }

        /// <summary>
        /// Salvo after salvo of shells over the circle. Each salvo's shells land on fixed points of the
        /// circle turned a little every salvo, so the whole circle is covered without random gaps; the
        /// clients get one impact per salvo and draw its shells on the same points.
        /// </summary>
        async UniTask Barrage(int clientId, WV_AbilityDefinition ability, int rank, Vector3 centre) {
            await UniTask.Delay(TimeSpan.FromSeconds(WV_Abilities.BarrageDelay), cancellationToken: destroyCancellationToken);
            for (int salvo = 0; salvo < WV_Abilities.BarrageSalvos; salvo++) {
                if (!roundLive()) return;
                Broadcast(clientId, ability, rank, centre, impact: true);
                foreach (Vector3 shell in WV_Abilities.BarrageShells(centre, ability.RadiusAt(rank), salvo))
                    AirStrike(clientId, shell, WV_Abilities.BarrageShellRadius, ability.PowerAt(rank));
                await UniTask.Delay(TimeSpan.FromSeconds(WV_Abilities.BarrageSalvoInterval), cancellationToken: destroyCancellationToken);
            }
        }

        /// <summary>Free soldiers beside the flag, within the commander's soldier limit.</summary>
        void Reinforce(NetworkConnection sender, int clientId, WV_AbilityDefinition ability, int rank) {
            WV_Flag flag = WV_Flag.Instance;
            Vector3 muster = flag != null ? flag.MusterPoint : WV_Battlefield.Active != null ? WV_Battlefield.Active.FlagPosition : Vector3.zero;
            int deployed = troops.DeployFreeTroops(clientId, WV_Abilities.ReinforcementKind, Mathf.RoundToInt(ability.PowerAt(rank)), muster);
            if (deployed > 0)
                WV_ServerCommand.Notify(sender, $"+{deployed} {WV_Rules.GetTroopDisplayName(WV_Abilities.ReinforcementKind)}");
            Broadcast(clientId, ability, rank, muster, impact: true);
        }

        /// <summary>Every wave enemy in range stops moving and fighting for <paramref name="seconds"/>.</summary>
        void Stun(Vector3 centre, float radius, float seconds) {
            foreach (EntityBase entity in EntitiesIn(centre, radius)) {
                if (entity.IsDead || !IsWave(entity) || !entity.TryGetComponent(out WV_NPC enemy)) continue;
                enemy.Stun(seconds);
            }
        }

        /// <summary>Every wave enemy in range takes <paramref name="damage"/>, less towards the edge.</summary>
        void AirStrike(int clientId, Vector3 centre, float radius, float damage) {
            IEntity source = shop.CharacterOf(clientId);
            foreach (EntityBase entity in EntitiesIn(centre, radius)) {
                if (entity.IsDead || !IsWave(entity)) continue;
                float closeness = 1f - Mathf.Clamp01(Vector3.Distance(Flat(entity.transform.position), Flat(centre)) / radius);
                long amount = (long)Mathf.Max(1f, damage * (0.55f + 0.45f * closeness));
                entity.TakeDamage(amount, DamageType.Explosion, source);
            }
        }

        /// <summary>Friendly buildings, vehicles, troops and the flag in range regain a share of their health.</summary>
        void Repair(Vector3 centre, float radius, float fraction) {
            foreach (EntityBase entity in EntitiesIn(centre, radius)) {
                if (entity.IsDead || IsWave(entity) || entity.IsFullHealth) continue;
                if (entity.TryGetComponent(out WV_Constructable site) && !site.IsOperational) continue;
                long max = entity.MaxHealth.Value;
                long heal = Math.Min(max - entity.Health.Value, (long)Mathf.Ceil(max * fraction));
                if (heal > 0) entity.HealHealth(heal);
            }
        }

        IEnumerable<EntityBase> EntitiesIn(Vector3 centre, float radius) {
            seen.Clear();
            int count = Physics.OverlapSphereNonAlloc(centre, radius, overlap, WV_Combat.TargetMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                EntityBase entity = overlap[i].GetComponentInParent<EntityBase>();
                if (entity != null && seen.Add(entity)) yield return entity;
            }
        }

        static bool IsWave(EntityBase entity) => entity.Team != null && entity.Team.realTeam == WV_Alliances.GetWaveSide();

        static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);
    }
}
