using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Universes.UniverseData.tycoon.Server {
    // Lucky bricks: every half minute or so one of a plot's droppers drops a Gold, Diamond or Cosmic brick. Every
    // player sees it ride the belt (TY_LuckyBrickBroadcast); the owner is paid seconds of income when it reaches the
    // furnace. Its value is fixed when it drops, so an Overdrive or rush hour running then is part of it.
    public sealed partial class TY_ServerRunner {
        [Header("Lucky bricks")]
        [Tooltip("Shining bricks that now and then ride a plot's belt and pay its owner seconds of income at the furnace.")]
        [SerializeField] TY_LuckyBricks luckyBricks = new();

        readonly TY_RidingBricks<NetworkConnection> ridingBricks = new();
        /// <summary>Bricks that reached the furnace this tick (reused).</summary>
        readonly List<TY_RidingBrick<NetworkConnection>> arrivedBricks = new();
        /// <summary>Owned droppers of the plot being rolled (reused).</summary>
        readonly List<int> dropperBuffer = new();

        /// <summary>The wait before a plot's next lucky brick, shortened by its owner's Lucky Charm.</summary>
        float LuckyWait(NetworkConnection owner) => luckyBricks.Wait(Random.value) * LuckyCharmFactorOf(owner);

        /// <summary>Drops a lucky brick on the plot when its time has come (called from the earning tick). A lucky storm drops them far more often, on every plot.</summary>
        void TickLuckyBrick(Plot plot, Tycooner t, float now) {
            if (now < plot.nextLucky) return;
            bool storm = StormActive(now);
            plot.nextLucky = now + (storm ? luckyStorm.BrickWait(Random.value) : LuckyWait(plot.owner));
            if (!storm && !luckyBricks.UnlockedAt(t.rebirths)) return;
            dropperBuffer.Clear();
            for (int i = 0; i < TY_Catalog.Count; i++)
                if (TY_Catalog.Items[i].kind == TY_ItemKind.Dropper && TY_Catalog.Owns(plot.purchased, i)) dropperBuffer.Add(i);
            if (dropperBuffer.Count == 0) return;

            int dropper = dropperBuffer[Random.Range(0, dropperBuffer.Count)];
            TY_LuckyTier tier = storm ? luckyStorm.Roll(Random.value) : luckyBricks.Roll(Random.value);
            if (storm) t.stormBricks++;
            long value = luckyBricks.Reward(IncomeOf(plot, t), tier);
            ridingBricks.Add(new TY_RidingBrick<NetworkConnection>(plot.owner, t.plot, tier, value, now + TY_LuckyBricks.TravelSeconds(dropper)));
            var message = new TY_LuckyBrickBroadcast { plot = (byte)t.plot, dropper = (byte)dropper, tier = tier, value = value };
            foreach (NetworkConnection listener in listeners)
                if (listener.IsActive) InstanceFinder.ServerManager.Broadcast(listener, message);
        }

        /// <summary>Drops the lucky bricks riding on plot <paramref name="plot"/>: their value came from a run that just ended (a rebirth).</summary>
        void DropRidingBricks(int plot) => ridingBricks.DropPlot(plot);

        /// <summary>Pays the lucky bricks that have reached the furnace. A brick whose owner has left is dropped.</summary>
        void PayArrivedLuckyBricks(float now) {
            if (ridingBricks.Count == 0) return;
            ridingBricks.TakeArrived(now, arrivedBricks);
            foreach (TY_RidingBrick<NetworkConnection> brick in arrivedBricks) {
                if (!players.TryGetValue(brick.owner, out Tycooner t) || !OwnsPlot(brick.owner, t) || t.plot != brick.plot) continue;
                Pay(brick.owner, t, brick.value);
                t.luckyBricks++;
                retention.Count(brick.owner, TY_Retention.StatLucky);
                Event(brick.owner, TY_EventKind.LuckyBrick, t.plot, (int)brick.tier, brick.value,
                    $"{TY_LuckyBricks.Name(brick.tier)}! +${TY_Catalog.Money(brick.value)}");
                SendWallet(brick.owner);
            }
        }
    }
}
