using FishNet.Broadcast;

namespace RyanAssets.Shop {
    // The wire contract of the shop kit. Append new fields at the end of a struct.

    public enum ShopAction : byte { Sync = 0, Buy = 1, Equip = 2, Unequip = 3 }

    /// <summary>A player's request. The server checks everything; the client only asks.</summary>
    public struct ShopRequest : IBroadcast {
        public byte action;
        public string itemId;
    }

    /// <summary>The player's own inventory, sent on Sync and after every change.</summary>
    public struct ShopInventoryBroadcast : IBroadcast {
        public string[] ids;
        public byte[] ranks;
        public string[] equipped;
    }

    /// <summary>The answer to a Buy / Equip / Unequip (<see cref="ShopResult"/> as a byte).</summary>
    public struct ShopResultBroadcast : IBroadcast {
        public byte action;
        public string itemId;
        public byte result;
    }

    /// <summary>
    /// What a player has equipped, sent to everyone when it changes (and to a newcomer for everyone
    /// already there), so skins can be seen on other players. <see cref="left"/> forgets the player.
    /// </summary>
    public struct ShopLoadoutBroadcast : IBroadcast {
        public int clientId;
        public string[] equipped;
        public bool left;
    }
}
