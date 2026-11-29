using System.Collections.Generic;

namespace Universes.UniverseData.tycoon {
    /// <summary>A lucky brick on its way to the furnace: whose it is, on which plot, its tier, what it pays and when it arrives.</summary>
    public readonly struct TY_RidingBrick<TOwner> {
        public readonly TOwner owner;
        public readonly int plot;
        public readonly TY_LuckyTier tier;
        public readonly long value;
        public readonly float arrivesAt;

        public TY_RidingBrick(TOwner owner, int plot, TY_LuckyTier tier, long value, float arrivesAt) {
            this.owner = owner; this.plot = plot; this.tier = tier; this.value = value; this.arrivesAt = arrivesAt;
        }
    }

    /// <summary>
    /// The lucky bricks riding the belts, kept by the server until each reaches its furnace. Generic over the owner
    /// (a network connection on the server) so the rules can be tested without a network.
    /// </summary>
    public sealed class TY_RidingBricks<TOwner> {
        readonly List<TY_RidingBrick<TOwner>> riding = new();

        public int Count => riding.Count;

        public void Add(in TY_RidingBrick<TOwner> brick) => riding.Add(brick);

        /// <summary>Drops every brick riding on <paramref name="plot"/>: its value came from a run that just ended (a rebirth).</summary>
        public void DropPlot(int plot) => riding.RemoveAll(brick => brick.plot == plot);

        /// <summary>Moves the bricks that have arrived by <paramref name="now"/> into <paramref name="arrived"/> (cleared first).</summary>
        public void TakeArrived(float now, List<TY_RidingBrick<TOwner>> arrived) {
            arrived.Clear();
            for (int i = riding.Count - 1; i >= 0; i--) {
                if (now < riding[i].arrivesAt) continue;
                arrived.Add(riding[i]);
                riding.RemoveAt(i);
            }
        }
    }
}
