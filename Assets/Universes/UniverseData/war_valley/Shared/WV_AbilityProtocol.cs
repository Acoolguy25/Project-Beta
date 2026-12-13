using FishNet.Broadcast;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    // The wire contract of the commander abilities. Append new fields at the end of a struct and new
    // broadcasts at the end of the file.

    /// <summary>A commander uses an ability. <see cref="position"/> is the ground point of a targeted one.</summary>
    public struct WV_AbilityRequest : IBroadcast {
        /// <summary><see cref="WV_AbilityId"/>.</summary>
        public byte ability;
        public Vector3 position;
    }

    /// <summary>Why the server did or did not run an ability.</summary>
    public enum WV_AbilityResultCode : byte {
        Ok = 0,
        Cooling = 1,
        NotEquipped = 2,
        BadTarget = 3,
        NoRound = 4,
        /// <summary>Reinforcements with every soldier slot already filled.</summary>
        NoRoom = 5,
    }

    /// <summary>The answer to a <see cref="WV_AbilityRequest"/>; on Ok the cooldown starts.</summary>
    public struct WV_AbilityResult : IBroadcast {
        public byte ability;
        public byte result;
        /// <summary>Seconds until the ability can be used again (also sent when it is still cooling).</summary>
        public float cooldown;
    }

    /// <summary>An ability happened: every client plays its effect.</summary>
    public struct WV_AbilityCast : IBroadcast {
        public int clientId;
        public byte ability;
        public byte rank;
        public Vector3 position;
        /// <summary>False when it was called, true when it lands (an air strike's bombs).</summary>
        public bool impact;
    }
}
