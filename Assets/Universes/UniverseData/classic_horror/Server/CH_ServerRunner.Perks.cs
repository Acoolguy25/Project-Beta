using System.Collections.Generic;
using FishNet.Connection;
using RyanAssets.Characters.Shared;
using RyanAssets.DataService;
using RyanAssets.Tools.Shared;

namespace Universes.UniverseData.classic_horror.Server {
    public sealed partial class CH_ServerRunner {
        /// <summary>The perk each investigator brought into the night, by their connection.</summary>
        readonly Dictionary<NetworkConnection, CH_PerkEffects> perks = new();

        /// <summary>Sets the perk an investigator carries (an empty id clears it) and applies the parts that last all night.</summary>
        public void SetPerk(NetworkConnection connection, string perkId) {
            if (connection == null) return;
            perks[connection] = CH_PerkEffects.Of(perkId);
            if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) PreparePlayer(player);
        }

        readonly Dictionary<NetworkConnection, string> lanternSkinOf = new();
        readonly Dictionary<NetworkConnection, ToolFlashlightShared> flashlights = new();

        /// <summary>Sets the colour of an investigator's beam; it takes effect now and on each flashlight they are given later.</summary>
        public void SetLanternSkin(NetworkConnection connection, string skinId) {
            if (connection == null) return;
            lanternSkinOf[connection] = skinId;
            if (flashlights.TryGetValue(connection, out ToolFlashlightShared flashlight) && flashlight != null)
                flashlight.BeamColor.Value = CH_LanternSkins.BeamOf(skinId);
        }

        CH_PerkEffects PerkOf(NetworkConnection connection) =>
            connection != null && perks.TryGetValue(connection, out CH_PerkEffects effects) ? effects : CH_PerkEffects.Neutral;

        /// <summary>How far he hears <paramref name="character"/>'s footsteps compared with an investigator without a perk.</summary>
        public float HearingScaleOf(LocalCharacter character) => character == null ? 1f : PerkOf(character.Owner).HearingScale;

        /// <summary>The lives an investigator starts a night with, perk included.</summary>
        int StartingLivesFor(NetworkConnection connection) => StartingLives + PerkOf(connection).ExtraLives;
    }
}
