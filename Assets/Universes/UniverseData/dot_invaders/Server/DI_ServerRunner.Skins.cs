#if UNITY_SERVER
using System.Collections.Generic;
using FishNet.Connection;

namespace Universes.UniverseData.dot_invaders {
    // Cosmetic skins: what each team's player equipped (trail, shape, capture flair), locked in when they
    // enter the match and sent to every client.
    public sealed partial class DI_ServerRunner {
        /// <summary>The skins one team wears; an empty id is the default look.</summary>
        readonly struct TeamSkins {
            public readonly string trail, shape, flair;

            public TeamSkins(string trail, string shape, string flair) {
                this.trail = trail;
                this.shape = shape;
                this.flair = flair;
            }

            public bool IsDefault => trail.Length == 0 && shape.Length == 0 && flair.Length == 0;
        }

        // Parallel arrays sent in every snapshot (empty when nobody wears a skin).
        int[] teamSkinTeams = System.Array.Empty<int>();
        string[] teamSkinTrails = System.Array.Empty<string>();
        string[] teamSkinShapes = System.Array.Empty<string>();
        string[] teamSkinFlairs = System.Array.Empty<string>();
        readonly Dictionary<int, TeamSkins> teamSkins = new();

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
            var skins = new TeamSkins(EquippedSkin(connection, DI_SkinSlot.Trail), EquippedSkin(connection, DI_SkinSlot.Shape),
                EquippedSkin(connection, DI_SkinSlot.Flair));
            if (skins.IsDefault)
                teamSkins.Remove(teamId);
            else
                teamSkins[teamId] = skins;
            PublishSkins();
        }

        void ClearSkins() {
            teamSkins.Clear();
            PublishSkins();
        }

        void PublishSkins() {
            int count = teamSkins.Count;
            teamSkinTeams = new int[count];
            teamSkinTrails = new string[count];
            teamSkinShapes = new string[count];
            teamSkinFlairs = new string[count];
            int index = 0;
            foreach (KeyValuePair<int, TeamSkins> entry in teamSkins) {
                teamSkinTeams[index] = entry.Key;
                teamSkinTrails[index] = entry.Value.trail;
                teamSkinShapes[index] = entry.Value.shape;
                teamSkinFlairs[index] = entry.Value.flair;
                index++;
            }
        }
    }
}
#endif
