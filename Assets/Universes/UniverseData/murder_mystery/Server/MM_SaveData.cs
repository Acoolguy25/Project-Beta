using System;
using Newtonsoft.Json.Linq;
using RyanAssets.DataService;
using RyanAssets.Progress;
using RyanAssets.Server.ServerCore;
using RyanAssets.Shop;
using Universes.UniverseData.murder_mystery;

namespace Universes.murder_mystery.Server {
    /// <summary>What murder mystery remembers about a player between sessions. Written only by the server.</summary>
    public sealed class MM_SaveData : ProgressData {
        public const string Universe = "murder_mystery";
        // 2: MM2-style rounds. Coins, knife-throw kills, survivals and role luck were added; the meeting
        // vote counter went with the meetings. 3: Classic win streaks. 4: smoke bombs (spending coins).
        // 5: perks picked for each slot. 6: the shop owns skins and perks (gold), see Migrate.
        public override int LatestVersion => 6;

        /// <summary>Rounds of any mode the player was in when they started.</summary>
        public int roundsPlayed;
        /// <summary>Classic rounds won, by the role the player had (a hero counts as a sheriff).</summary>
        public int innocentWins, sheriffWins, murdererWins;
        /// <summary>Classic rounds the player was still alive at the end of.</summary>
        public int survivals;
        /// <summary>Classic kills made as a murderer, and how many of them were thrown knives.</summary>
        public int murders, throwKills;
        /// <summary>Classic murderers shot as the sheriff or hero.</summary>
        public int murderersShot;
        /// <summary>Times a dead sheriff's gun was picked up, making this player the hero.</summary>
        public int gunsPickedUp;
        /// <summary>Coins collected in murder mystery, ever (round coins also pay account gold, which the shop spends).</summary>
        public int coinsCollected;
        /// <summary>Smoke bombs thrown as an innocent.</summary>
        public int smokeBombs;
        /// <summary>Rounds in a row without being dealt murderer / sheriff; each one raises the odds (<see cref="MM_RoleOdds"/>).</summary>
        public int murdererLuck, sheriffLuck;
        /// <summary>Classic rounds won and survived in a row (any role; anything else resets it), and the best streak ever.</summary>
        public int winStreak, bestWinStreak;
        /// <summary>What the player owns and wears in the shop (<see cref="MM_ShopCatalog"/>): skins, smoke colours, perks.</summary>
        public ShopInventorySave shop = new();
        /// <summary>Milestones already paid, as a bitmask of <see cref="MM_Milestones"/> indexes.</summary>
        public ulong milestonesClaimed;

        public override void Migrate(int fromVersion, JObject stored) {
            // Older fields carry over by name; counters added since start at zero.
            if (fromVersion < 6)
                GrandfatherShop(stored);
        }

        /// <summary>
        /// Before the shop, coins unlocked knife skins and rounds played unlocked perks, and the picks were saved
        /// in two fields. A player keeps what they had: owned and still worn.
        /// </summary>
        void GrandfatherShop(JObject stored) {
            shop ??= new ShopInventorySave();
            int best = 0;
            for (int i = 1; i < MM_KnifeSkins.All.Length; i++) {
                if (coinsCollected < MM_KnifeSkins.All[i].price)
                    continue;
                shop.items.Add(new ShopEntry(MM_ShopCatalog.KnifeId(i), 1));
                best = i;
            }
            if (best > 0)
                shop.equipped.Add(MM_ShopCatalog.KnifeId(best));
            foreach (MM_Perks.Definition perk in MM_Perks.All) {
                if (perk.perk == MM_Perk.None || roundsPlayed < LegacyUnlockRounds(perk.perk))
                    continue;
                shop.items.Add(new ShopEntry(MM_ShopCatalog.PerkId(perk.perk), 1));
            }
            foreach (string field in new[] { "murdererPerk", "innocentPerk" }) {
                MM_Perk picked = ReadLegacyPerk(stored[field]);
                string id = picked == MM_Perk.None ? null : MM_ShopCatalog.PerkId(picked);
                if (id != null && shop.items.Exists(entry => entry.id == id))
                    shop.equipped.Add(id);
            }
        }

        /// <summary>Rounds the pre-shop picker needed before each perk could be picked.</summary>
        static int LegacyUnlockRounds(MM_Perk perk) => perk switch {
            MM_Perk.Lucky => 1,
            MM_Perk.Haste => 2,
            MM_Perk.LightFeet => 5,
            MM_Perk.Ninja => 8,
            MM_Perk.Heartbeat => 12,
            MM_Perk.SixthSense => 16,
            _ => int.MaxValue,
        };

        static MM_Perk ReadLegacyPerk(JToken token) {
            if (token == null)
                return MM_Perk.None;
            if (token.Type == JTokenType.Integer)
                return Enum.IsDefined(typeof(MM_Perk), (int)token) ? (MM_Perk)(int)token : MM_Perk.None;
            return Enum.TryParse(token.ToString(), true, out MM_Perk perk) ? perk : MM_Perk.None;
        }

        /// <summary>A Classic round ended for this player, who played <paramref name="role"/>.</summary>
        public void RecordRound(MM_Role role, bool won, bool survived) {
            if (won) {
                switch (role) {
                    case MM_Role.Innocent: innocentWins++; break;
                    case MM_Role.Sheriff: sheriffWins++; break;
                    case MM_Role.Murderer: murdererWins++; break;
                }
            }
            if (!MM_RoundRules.ExtendsStreak(won, survived)) {
                winStreak = 0;
                return;
            }
            winStreak++;
            bestWinStreak = Math.Max(bestWinStreak, winStreak);
        }

        /// <summary>Was dealt <paramref name="role"/> this round: the luck for that role resets, the other grows.</summary>
        public void RecordDealt(MM_Role role) {
            murdererLuck = role == MM_Role.Murderer ? 0 : murdererLuck + 1;
            sheriffLuck = role == MM_Role.Sheriff ? 0 : sheriffLuck + 1;
        }

        public override void Validate() {
            roundsPlayed = Math.Max(0, roundsPlayed);
            innocentWins = Math.Max(0, innocentWins);
            sheriffWins = Math.Max(0, sheriffWins);
            murdererWins = Math.Max(0, murdererWins);
            survivals = Math.Max(0, survivals);
            murders = Math.Max(0, murders);
            throwKills = Math.Clamp(throwKills, 0, murders);
            murderersShot = Math.Max(0, murderersShot);
            gunsPickedUp = Math.Max(0, gunsPickedUp);
            coinsCollected = Math.Max(0, coinsCollected);
            smokeBombs = Math.Max(0, smokeBombs);
            murdererLuck = Math.Max(0, murdererLuck);
            sheriffLuck = Math.Max(0, sheriffLuck);
            winStreak = Math.Max(0, winStreak);
            bestWinStreak = Math.Max(winStreak, bestWinStreak);
            milestonesClaimed = MM_Milestones.Sanitize(milestonesClaimed);
            shop ??= new ShopInventorySave();
            ShopRules.Repair(MM_ShopCatalog.Catalog, shop);
        }

        /// <summary>The player's lifetime counter behind a milestone.</summary>
        public int Stat(MM_Stat stat) => stat switch {
            MM_Stat.RoundsPlayed => roundsPlayed,
            MM_Stat.Wins => innocentWins + sheriffWins + murdererWins,
            MM_Stat.Survivals => survivals,
            MM_Stat.Murders => murders,
            MM_Stat.ThrowKills => throwKills,
            MM_Stat.MurderersShot => murderersShot,
            MM_Stat.GunsPickedUp => gunsPickedUp,
            MM_Stat.SmokeBombs => smokeBombs,
            MM_Stat.CoinsCollected => coinsCollected,
            MM_Stat.BestWinStreak => bestWinStreak,
            _ => 0,
        };

        /// <summary>Marks every milestone reached since last time as paid and returns the gold they pay.</summary>
        public int ClaimMilestones() {
            MM_Milestones.ClaimDone(ref milestonesClaimed, Stat, out int gold);
            return gold;
        }

        // ---------------------------------------------------------------- reading (server)

        /// <summary>The player's saved progress, or defaults while it loads or if it failed to.</summary>
        public static MM_SaveData Of(PlayerData player) =>
            player != null && PlayerProgress.TryGet(player, out MM_SaveData data) ? data : Defaults;

        static readonly MM_SaveData Defaults = new();
    }
}
