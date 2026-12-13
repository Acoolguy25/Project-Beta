using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using UnityEngine;
using Channel = FishNet.Transporting.Channel;

namespace Universes.UniverseData.capture_the_flag.Server {
    // Q-key gadgets (bought in the shop, the Dash is free): the server decides every use and its recharge.
    public sealed partial class CTF_ServerRunner {
        [Header("Gadgets (Q)")]
        [SerializeField] CTF_GadgetTuning gadgets = new();

        readonly Dictionary<NetworkConnection, float> gadgetRequestTimes = new();
        readonly List<int> pulseScratch = new();

        /// <summary>The gadget the player's shop slot holds.</summary>
        CTF_Gadget GadgetOf(NetworkConnection connection) =>
            connection == null ? CTF_Gadget.None : CTF_ShopCatalog.GadgetOf(First(shop.Equipped(connection, CTF_ShopCatalog.SlotGadget)));

        float GadgetCooldown(CTF_Actor actor, CTF_Gadget gadget) =>
            CTF_Gadgets.Cooldown(gadgets.CooldownOf(gadget), loadoutTuning.GadgetCooldownScale(actor.LivePerk));

        void OnGadgetRequest(NetworkConnection connection, CTF_GadgetRequest request, Channel channel) {
            if (!connection.IsAuthenticated || !players.TryGetValue(connection, out var actor)) return;
            if (gadgetRequestTimes.TryGetValue(connection, out float previous) && Time.unscaledTime - previous < gadgets.requestInterval) return;
            gadgetRequestTimes[connection] = Time.unscaledTime;
            var gadget = GadgetOf(connection);
            var denial = Check(actor, gadget, request.gadget);
            if (denial != CTF_GadgetDenial.None) {
                SendGadget(actor, denial);
                return;
            }
            Use(actor, gadget);
        }

        /// <summary>Why <paramref name="actor"/> cannot use <paramref name="gadget"/> right now (None when it can).</summary>
        CTF_GadgetDenial Check(CTF_Actor actor, CTF_Gadget gadget, CTF_Gadget asked) {
            if (gadget == CTF_Gadget.None || gadget != asked) return CTF_GadgetDenial.NoGadget;
            // The lobby lets players try it; the countdown, the results and death do not.
            if (!actor.IsAlive || phase is CTF_Phase.Countdown or CTF_Phase.Results) return CTF_GadgetDenial.NotNow;
            if (Time.time < actor.GadgetReadyAt) return CTF_GadgetDenial.Recharging;
            if (gadget == CTF_Gadget.Dash && !gadgets.dashWithFlag && IsCarrying(actor)) return CTF_GadgetDenial.CarryingFlag;
            var body = actor.Character;
            if (gadget == CTF_Gadget.MedKit && CTF_Gadgets.Heal(body.Health.Value, body.MaxHealth.Value, gadgets.medKitHeal) <= 0) return CTF_GadgetDenial.FullHealth;
            return CTF_GadgetDenial.None;
        }

        void Use(CTF_Actor actor, CTF_Gadget gadget) {
            var body = actor.Character;
            var message = new CTF_GadgetBroadcast {
                actorId = actor.Id, team = actor.Team, gadget = gadget, position = body.transform.position, revealed = System.Array.Empty<int>(),
            };
            switch (gadget) {
                case CTF_Gadget.Dash:
                    // Movement is the owner's: its client launches itself on this broadcast.
                    message.dashSpeed = gadgets.dashSpeed;
                    message.dashLift = gadgets.dashLift;
                    break;
                case CTF_Gadget.MedKit: {
                    long heal = CTF_Gadgets.Heal(body.Health.Value, body.MaxHealth.Value, gadgets.medKitHeal);
                    body.HealHealth(heal);
                    message.amount = (int)heal;
                    break;
                }
                case CTF_Gadget.Pulse:
                    pulseScratch.Clear();
                    foreach (var other in actors) {
                        if (other.Team == actor.Team || !other.IsAlive) continue;
                        if ((other.Character.transform.position - message.position).sqrMagnitude > gadgets.pulseRadius * gadgets.pulseRadius) continue;
                        pulseScratch.Add(other.Id);
                    }
                    message.revealed = pulseScratch.ToArray();
                    message.amount = pulseScratch.Count;
                    message.seconds = gadgets.pulseSeconds;
                    message.radius = gadgets.pulseRadius;
                    break;
            }
            actor.GadgetReadyAt = Time.time + GadgetCooldown(actor, gadget);
            InstanceFinder.ServerManager.Broadcast(message);
            SendGadget(actor, CTF_GadgetDenial.None);
        }

        /// <summary>Tells the player what is on their Q and when it is ready (with the reason a press was refused).</summary>
        void SendGadget(CTF_Actor actor, CTF_GadgetDenial denial = CTF_GadgetDenial.None) {
            var connection = actor?.Connection;
            if (connection == null || !connection.IsActive) return;
            var gadget = GadgetOf(connection);
            InstanceFinder.ServerManager.Broadcast(connection, new CTF_GadgetStateBroadcast {
                gadget = gadget,
                secondsLeft = CTF_Gadgets.SecondsLeft(actor.GadgetReadyAt, Time.time),
                cooldown = gadget == CTF_Gadget.None ? 0f : GadgetCooldown(actor, gadget),
                denial = denial,
            });
        }

        /// <summary>Siphon: a hit heals the shooter by a share of the damage (players only; bots carry no perk).</summary>
        void ApplySiphon(CTF_Actor shooter, CTF_Actor victim, long damage) {
            if (shooter == victim || shooter.Team == victim.Team || !shooter.IsAlive) return;
            long heal = loadoutTuning.SiphonHeal(shooter.LivePerk, damage);
            var body = shooter.Character;
            heal = System.Math.Min(heal, body.MaxHealth.Value - body.Health.Value);
            if (heal > 0) body.HealHealth(heal);
        }
    }
}
