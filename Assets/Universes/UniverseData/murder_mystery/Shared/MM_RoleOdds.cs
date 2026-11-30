using System;
using System.Collections.Generic;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// Who gets the big roles. Every character has a weight per role (NPCs 1, players more, and a player
    /// gains "luck" for every round they missed the role), murderers are drawn first and sheriffs from
    /// whoever is left. Pure rules (no Unity), so the server deals with them and the tests can prove the odds.
    /// </summary>
    public static class MM_RoleOdds {
        /// <summary>NPCs always weigh this much in the draw.</summary>
        public const float NpcWeight = 1f;

        /// <summary>
        /// One of the role, plus one more for every <paramref name="perRole"/> characters beyond the first,
        /// never so many that nobody is left to be innocent.
        /// </summary>
        public static int RoleCount(int characters, int perRole) {
            if (characters <= 1)
                return 0;
            if (perRole < 1)
                throw new ArgumentOutOfRangeException(nameof(perRole));
            return Math.Min(1 + (characters - 1) / perRole, characters - 1);
        }

        /// <summary>A character's weight in a role draw: NPCs <see cref="NpcWeight"/>, players their base plus luck.</summary>
        public static float Weight(bool isPlayer, int roundsWithoutRole, float playerWeight, float luckPerRound, int maxLuckRounds) {
            if (!isPlayer)
                return NpcWeight;
            int luck = Math.Clamp(roundsWithoutRole, 0, Math.Max(0, maxLuckRounds));
            return Math.Max(0.01f, playerWeight + luck * luckPerRound);
        }

        /// <summary>
        /// The weight each NPC gets so that <paramref name="players"/> players of base weight
        /// <paramref name="playerWeight"/> together hold at least <paramref name="playerShare"/> of a draw against
        /// <paramref name="npcs"/> NPCs. Never more than <see cref="NpcWeight"/>: a big lobby keeps the plain odds.
        /// </summary>
        public static float NpcWeightFor(int players, int npcs, float playerWeight, float playerShare) {
            if (players <= 0 || npcs <= 0 || playerShare <= 0f)
                return NpcWeight;
            playerShare = Math.Min(playerShare, 0.99f);
            float wanted = players * Math.Max(0f, playerWeight) * (1f - playerShare) / (playerShare * npcs);
            return Math.Max(0.01f, Math.Min(NpcWeight, wanted));
        }

        // Passes of CapPlayerWeights: lowering one player raises the others' share, so the caps settle over a few passes.
        const int CapPasses = 32;
        // A weight that moves less than this in a pass has settled.
        const float CapTolerance = 1e-6f;

        /// <summary>
        /// Lowers the weights of the first <paramref name="players"/> entries so that none of them is drawn for one of
        /// <paramref name="roles"/> places with a chance above <paramref name="maxChance"/>. The NPC weights after them
        /// stay as they are and take up the rest of the draw. <paramref name="drawnBefore"/> characters are drawn
        /// for another role first (the murderers, before the sheriffs) and cannot be drawn here; the cap assumes the
        /// heaviest of them went first, so it holds whoever that was. Does nothing without NPC weight to fall back on
        /// or when <paramref name="maxChance"/> is 1 or more.
        /// </summary>
        public static void CapPlayerWeights(IList<float> weights, int players, int roles, float maxChance, int drawnBefore = 0) {
            if (weights == null) throw new ArgumentNullException(nameof(weights));
            players = Math.Clamp(players, 0, weights.Count);
            if (players == 0 || roles <= 0 || maxChance >= 1f || roles <= maxChance)
                return;
            float npcTotal = 0f;
            for (int i = players; i < weights.Count; i++)
                npcTotal += Math.Max(0f, weights[i]);
            if (npcTotal <= 0f || maxChance <= 0f)
                return;
            for (int pass = 0; pass < CapPasses; pass++) {
                bool changed = false;
                for (int i = 0; i < players; i++) {
                    float total = 0f;
                    for (int j = 0; j < weights.Count; j++)
                        total += Math.Max(0f, weights[j]);
                    float others = total - Math.Max(0f, weights[i]) - HeaviestOthers(weights, i, drawnBefore);
                    if (others <= 0f)
                        continue;
                    // roles * w / (w + others) <= maxChance  <=>  w <= maxChance * others / (roles - maxChance).
                    float cap = maxChance * others / (roles - maxChance);
                    if (weights[i] > cap + CapTolerance) {
                        weights[i] = cap;
                        changed = true;
                    }
                }
                if (!changed)
                    return;
            }
        }

        /// <summary>The sum of the <paramref name="count"/> heaviest weights other than <paramref name="skip"/>.</summary>
        static float HeaviestOthers(IList<float> weights, int skip, int count) {
            float taken = 0f, ceiling = float.PositiveInfinity;
            int ceilingIndex = -1;
            for (int n = 0; n < count; n++) {
                int best = -1;
                for (int i = 0; i < weights.Count; i++) {
                    if (i == skip)
                        continue;
                    float w = Math.Max(0f, weights[i]);
                    // Strictly below the last one taken, or equal to it but later in the list, so ties are each taken once.
                    bool below = w < ceiling || (w == ceiling && i > ceilingIndex);
                    if (below && (best < 0 || w > Math.Max(0f, weights[best])))
                        best = i;
                }
                if (best < 0)
                    break;
                ceiling = Math.Max(0f, weights[best]);
                ceilingIndex = best;
                taken += ceiling;
            }
            return taken;
        }

        /// <summary>
        /// Every character's murderer and sheriff weight for a Classic round: the players first (their base weight plus
        /// the luck in <paramref name="murdererLuck"/> / <paramref name="sheriffLuck"/>, one entry per player), then
        /// <paramref name="npcCount"/> NPCs. A small lobby keeps <see cref="MM_ClassicTuning.playerShareOfBigRoles"/> of
        /// the draw, and no player's chance goes above <see cref="MM_ClassicTuning.maxPlayerRoleChance"/>.
        /// </summary>
        public static void BuildWeights(MM_ClassicTuning tuning, IReadOnlyList<int> murdererLuck, IReadOnlyList<int> sheriffLuck,
            int npcCount, List<float> murdererWeights, List<float> sheriffWeights) {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            if (murdererLuck == null) throw new ArgumentNullException(nameof(murdererLuck));
            if (sheriffLuck == null) throw new ArgumentNullException(nameof(sheriffLuck));
            if (murdererLuck.Count != sheriffLuck.Count)
                throw new ArgumentException("Both luck lists need one entry per player.");
            int players = murdererLuck.Count;
            npcCount = Math.Max(0, npcCount);
            murdererWeights.Clear();
            sheriffWeights.Clear();
            for (int i = 0; i < players; i++) {
                murdererWeights.Add(Weight(true, murdererLuck[i], tuning.playerRoleWeight, tuning.luckPerRound, tuning.maxLuckRounds));
                sheriffWeights.Add(Weight(true, sheriffLuck[i], tuning.playerRoleWeight, tuning.luckPerRound, tuning.maxLuckRounds));
            }
            // A small lobby filled up with NPCs keeps a fair share of the big roles for its players.
            float npcWeight = NpcWeightFor(players, npcCount, tuning.playerRoleWeight, tuning.playerShareOfBigRoles);
            for (int i = 0; i < npcCount; i++) {
                murdererWeights.Add(npcWeight);
                sheriffWeights.Add(npcWeight);
            }
            // ...but luck never makes one player the murderer (or the sheriff) most rounds.
            int characters = players + npcCount;
            int murderers = tuning.MurderersFor(characters);
            CapPlayerWeights(murdererWeights, players, murderers, tuning.maxPlayerRoleChance);
            CapPlayerWeights(sheriffWeights, players, tuning.SheriffsFor(characters), tuning.maxPlayerRoleChance, murderers);
        }

        /// <summary>
        /// Deals the roles. <paramref name="murdererWeights"/> and <paramref name="sheriffWeights"/> hold one
        /// weight per character (same order); <paramref name="random"/> returns a uniform value in [0, 1).
        /// Returns each character's role.
        /// </summary>
        public static MM_Role[] Deal(IReadOnlyList<float> murdererWeights, IReadOnlyList<float> sheriffWeights,
            int murderers, int sheriffs, Func<float> random) {
            if (murdererWeights == null) throw new ArgumentNullException(nameof(murdererWeights));
            if (sheriffWeights == null) throw new ArgumentNullException(nameof(sheriffWeights));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (murdererWeights.Count != sheriffWeights.Count)
                throw new ArgumentException("Both weight lists need one entry per character.");

            int count = murdererWeights.Count;
            MM_Role[] roles = new MM_Role[count];
            for (int i = 0; i < count; i++)
                roles[i] = MM_Role.Innocent;
            for (int n = 0; n < murderers; n++) {
                int pick = DrawOne(murdererWeights, roles, random());
                if (pick < 0) break;
                roles[pick] = MM_Role.Murderer;
            }
            for (int n = 0; n < sheriffs; n++) {
                int pick = DrawOne(sheriffWeights, roles, random());
                if (pick < 0) break;
                roles[pick] = MM_Role.Sheriff;
            }
            return roles;
        }

        /// <summary>A weighted pick among the characters that are still innocent, or -1 if there are none.</summary>
        static int DrawOne(IReadOnlyList<float> weights, MM_Role[] roles, float roll) {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
                if (roles[i] == MM_Role.Innocent)
                    total += Math.Max(0f, weights[i]);
            if (total <= 0f)
                return -1;
            float target = Math.Clamp(roll, 0f, 0.999999f) * total;
            int last = -1;
            for (int i = 0; i < weights.Count; i++) {
                if (roles[i] != MM_Role.Innocent)
                    continue;
                last = i;
                target -= Math.Max(0f, weights[i]);
                if (target < 0f)
                    return i;
            }
            return last;
        }

        /// <summary>
        /// Character <paramref name="index"/>'s chance (0..1) of being dealt murderer when
        /// <paramref name="murderers"/> are drawn: exact for one murderer, the expected share for more.
        /// </summary>
        public static float MurdererChance(IReadOnlyList<float> murdererWeights, int index, int murderers) {
            float total = Sum(murdererWeights);
            if (total <= 0f || murderers <= 0)
                return 0f;
            return Math.Min(1f, murderers * murdererWeights[index] / total);
        }

        /// <summary>
        /// Character <paramref name="index"/>'s chance (0..1) of being dealt sheriff, given that the murderer is
        /// drawn first and cannot also be the sheriff. Exact for one murderer and one sheriff.
        /// </summary>
        public static float SheriffChance(IReadOnlyList<float> murdererWeights, IReadOnlyList<float> sheriffWeights, int index,
            int murderers, int sheriffs) {
            float murdererTotal = Sum(murdererWeights);
            float sheriffTotal = Sum(sheriffWeights);
            if (sheriffs <= 0 || sheriffTotal <= 0f)
                return 0f;
            if (murderers <= 0 || murdererTotal <= 0f)
                return Math.Min(1f, sheriffs * sheriffWeights[index] / sheriffTotal);
            // Sum over who becomes the murderer: P(j is murderer) * P(i is sheriff among the rest).
            float chance = 0f;
            for (int j = 0; j < murdererWeights.Count; j++) {
                if (j == index)
                    continue;
                float rest = sheriffTotal - sheriffWeights[j];
                if (rest <= 0f)
                    continue;
                chance += murdererWeights[j] / murdererTotal * (sheriffWeights[index] / rest);
            }
            return Math.Min(1f, chance * sheriffs);
        }

        /// <summary>A chance as a whole percentage for the HUD (never shows 0 % for a real chance).</summary>
        public static byte Percent(float chance) {
            if (chance <= 0f)
                return 0;
            return (byte)Math.Clamp((int)Math.Round(chance * 100f), 1, 100);
        }

        static float Sum(IReadOnlyList<float> weights) {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++)
                total += Math.Max(0f, weights[i]);
            return total;
        }
    }
}
