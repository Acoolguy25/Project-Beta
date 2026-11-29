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

        /// <summary>A lucky brick on its way to the furnace.</summary>
        readonly struct RidingBrick {
            public readonly NetworkConnection owner;
            public readonly int plot;
            public readonly TY_LuckyTier tier;
            public readonly long value;
            public readonly float arrivesAt;

            public RidingBrick(NetworkConnection owner, int plot, TY_LuckyTier tier, long value, float arrivesAt) {
                this.owner = owner; this.plot = plot; this.tier = tier; this.value = value; this.arrivesAt = arrivesAt;
            }
        }

        readonly List<RidingBrick> ridingBricks = new();
        /// <summary>Owned droppers of the plot being rolled (reused).</summary>
        readonly List<int> dropperBuffer = new();

        float LuckyWait() => luckyBricks.Wait(Random.value);

        /// <summary>Drops a lucky brick on the plot when its time has come (called from the earning tick).</summary>
        void TickLuckyBrick(Plot plot, Tycooner t, float now) {
            if (now < plot.nextLucky) return;
            plot.nextLucky = now + LuckyWait();
            if (!luckyBricks.UnlockedAt(t.rebirths)) return;
            dropperBuffer.Clear();
            for (int i = 0; i < TY_Catalog.Count; i++)
                if (TY_Catalog.Items[i].kind == TY_ItemKind.Dropper && TY_Catalog.Owns(plot.purchased, i)) dropperBuffer.Add(i);
            if (dropperBuffer.Count == 0) return;

            int dropper = dropperBuffer[Random.Range(0, dropperBuffer.Count)];
            TY_LuckyTier tier = luckyBricks.Roll(Random.value);
            long value = luckyBricks.Reward(IncomeOf(plot, t), tier);
            ridingBricks.Add(new RidingBrick(plot.owner, t.plot, tier, value, now + TY_LuckyBricks.TravelSeconds(dropper)));
            var message = new TY_LuckyBrickBroadcast { plot = (byte)t.plot, dropper = (byte)dropper, tier = tier, value = value };
            foreach (NetworkConnection listener in listeners)
                if (listener.IsActive) InstanceFinder.ServerManager.Broadcast(listener, message);
        }

        /// <summary>Drops the lucky bricks riding on plot <paramref name="plot"/>: their value came from a run that just ended (a rebirth).</summary>
        void DropRidingBricks(int plot) => ridingBricks.RemoveAll(brick => brick.plot == plot);

        /// <summary>Pays the lucky bricks that have reached the furnace. A brick whose owner has left is dropped.</summary>
        void PayArrivedLuckyBricks(float now) {
            for (int i = ridingBricks.Count - 1; i >= 0; i--) {
                RidingBrick brick = ridingBricks[i];
                if (now < brick.arrivesAt) continue;
                ridingBricks.RemoveAt(i);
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
