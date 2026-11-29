#if UNITY_SERVER
using System.Collections.Generic;
using FishNet.Connection;

namespace Universes.UniverseData.dot_invaders {
    // Troop skins: what each team's player equipped, locked in when they enter the match and sent to every client.
    public sealed partial class DI_ServerRunner {
        // Parallel arrays sent in every snapshot (empty when nobody wears a skin).
        int[] teamSkinTeams = System.Array.Empty<int>();
        string[] teamSkinTrails = System.Array.Empty<string>();
        string[] teamSkinShapes = System.Array.Empty<string>();
        readonly Dictionary<int, (string trail, string shape)> teamSkins = new();

        /// <summary>The skin the player wears in <paramref name="slot"/>, or empty for the default look.</summary>
        string EquippedSkin(NetworkConnection connection, DI_SkinSlot slot) {
            if (shop == null)
                return string.Empty;
            foreach (string id in shop.Equipped(connection, DI_Shop.SlotOf(slot)))
                if (DI_Skins.Find(id, slot) != null)
                    return id;
            return string.Empty;
        }

        /// <summary>Locks the player's skins in for their team this match.</summary>
        void ApplySkins(NetworkConnection connection, int teamId) {
            string trail = EquippedSkin(connection, DI_SkinSlot.Trail);
            string shape = EquippedSkin(connection, DI_SkinSlot.Shape);
            if (trail.Length == 0 && shape.Length == 0)
                teamSkins.Remove(teamId);
            else
                teamSkins[teamId] = (trail, shape);
            PublishSkins();
        }

        void ClearSkins() {
            teamSkins.Clear();
            PublishSkins();
        }

        void PublishSkins() {
            teamSkinTeams = new int[teamSkins.Count];
            teamSkinTrails = new string[teamSkins.Count];
            teamSkinShapes = new string[teamSkins.Count];
            int index = 0;
            foreach (KeyValuePair<int, (string trail, string shape)> entry in teamSkins) {
                teamSkinTeams[index] = entry.Key;
                teamSkinTrails[index] = entry.Value.trail;
                teamSkinShapes[index] = entry.Value.shape;
                index++;
            }
        }
    }
}
#endif
