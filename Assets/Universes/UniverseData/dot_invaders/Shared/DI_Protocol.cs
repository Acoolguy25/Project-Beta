using FishNet.Broadcast;
using UnityEngine;
using RyanAssets.Shared.Declarations;

namespace Universes.UniverseData.dot_invaders {
    public static class DI_Rules {
        // Player colours the NPC teams never use come first, so up to PlayersWithOwnColour players
        // never share a colour with an NPC team.
        static readonly TeamColor[] TeamOrder = {
            TeamColor.Blue, TeamColor.Red, TeamColor.Green, TeamColor.Orange, TeamColor.Lime,
            TeamColor.Purple, TeamColor.Cyan, TeamColor.Pink
        };
        // No grey: a grey team could not be told from the white neutral bases.
        static readonly TeamColor[] NpcTeamOrder = {
            TeamColor.Purple, TeamColor.Cyan, TeamColor.Yellow, TeamColor.Pink
        };

        /// <summary>Players a match can hold before a player colour repeats an NPC team's colour.</summary>
        public const int PlayersWithOwnColour = 5;

        /// <summary>The faint rule chat gets between one match's lines and the next board's.</summary>
        public const string ChatDivider = "— — —";
        public static readonly Color32 ChatMutedColor = new(0x8C, 0x96, 0xAA, 0xFF);
        public const int NpcTeamIdStart = 100;

        public static TeamColor GetTeamColor(int teamId) =>
            teamId < 0 ? TeamColor.None : teamId >= NpcTeamIdStart
                ? NpcTeamOrder[(teamId - NpcTeamIdStart) % NpcTeamOrder.Length]
                : TeamOrder[teamId % TeamOrder.Length];

        /// <summary>
        /// The colour a team is drawn with in Dot Invaders. The shared <see cref="TeamConfig.TeamToColor"/>
        /// colours are raw primaries (blue is 0,0,255) and put purple and pink side by side; this board-game
        /// palette keeps the hues apart at matched brightness on the dark board. Other games keep theirs.
        /// </summary>
        public static Color TeamDisplayColor(int teamId) => DisplayColor(GetTeamColor(teamId));

        public static Color DisplayColor(TeamColor color) => color switch {
            TeamColor.Blue => new Color32(0x4C, 0x7D, 0xFF, 0xFF),
            TeamColor.Red => new Color32(0xE5, 0x39, 0x4F, 0xFF),
            TeamColor.Green => new Color32(0x3D, 0xD6, 0x8C, 0xFF),
            TeamColor.Orange => new Color32(0xFF, 0x9A, 0x3C, 0xFF),
            TeamColor.Lime => new Color32(0xB4, 0xE0, 0x3C, 0xFF),
            TeamColor.Purple => new Color32(0xA0, 0x66, 0xFF, 0xFF),
            TeamColor.Cyan => new Color32(0x22, 0xD8, 0xD0, 0xFF),
            TeamColor.Pink => new Color32(0xFF, 0x6F, 0x61, 0xFF),
            TeamColor.Yellow => new Color32(0xFF, 0xD2, 0x3F, 0xFF),
            _ => TeamConfig.TeamToColor(color),
        };

        /// <summary>The team's colour word ("Cyan"); pink is drawn coral here, so it is named that.</summary>
        public static string TeamColorName(int teamId) => GetTeamColor(teamId) switch {
            TeamColor.Pink => "Coral",
            var color => color.ToString(),
        };

        /// <summary>Lowest relative luminance a team colour is drawn with on the dark board (pure blue is about 0.07).</summary>
        public const float DefaultMinTeamLuminance = 0.3f;

        /// <summary>
        /// <paramref name="color"/> lifted toward white until its relative luminance reaches
        /// <paramref name="minLuminance"/>; lighter colours come back unchanged. Keeps the hue, so blue stays blue.
        /// </summary>
        public static Color Readable(Color color, float minLuminance) {
            float luminance = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
            if (luminance >= minLuminance || luminance >= 1f)
                return color;
            Color lifted = Color.Lerp(color, Color.white, (minLuminance - luminance) / (1f - luminance));
            lifted.a = color.a;
            return lifted;
        }

        public const float DefaultNPCIntelligence = 60f;
        // Only automatic training is capped. Incoming troops may stack without a cap.
        public const int DefaultMaxCapacity = 50;
        public const float DefaultTurretRange = 24f;
        public const float DefaultTurretFireRate = 0.7f;
        public const float DefaultMoveSpeed = 12f;
        public const float DefaultSpeedBaseBonus = 0.25f;
        public const float DefaultProductionSpeed = 1.25f;
        public const float DefaultSendInterval = 0.4f;
        public const float DefaultNpcAggression = 50f;
        public const int DefaultSuperMaxCapacity = 200;
        public const float DefaultSuperProductionSpeed = 12.5f;
        public const float DefaultSuperSpeedupSeconds = 12f;
        public const int BasePower = 25;

        /// <summary>
        /// What decides a match that runs out of time: the most power, exactly as the power bar shows it
        /// (<see cref="CalculatePower"/>: troops in bases and on the move, plus <see cref="BasePower"/> per base),
        /// then the most bases.
        /// </summary>
        public static long MatchScore(DI_TeamPower power) =>
            power.Power * MatchScoreTieBreak + Mathf.Clamp(power.bases, 0, (int)MatchScoreTieBreak - 1);

        const long MatchScoreTieBreak = 1_000_000;

        /// <summary>
        /// One precision for a whole set of shares (the power bar, the standings, the end banner): the fewest
        /// decimals (one to two) at which no two different shares print alike, so no list shows a tie the
        /// ranking breaks. Never fewer than one: switching between "24%" and "24.0%" every few ticks made the
        /// numbers jitter in width.
        /// </summary>
        public static int ShareDecimals(System.Collections.Generic.IReadOnlyList<float> percents) {
            for (int decimals = MinShareDecimals; decimals < MaxShareDecimals; decimals++)
                if (!SharesCollide(percents, decimals))
                    return decimals;
            return MaxShareDecimals;
        }

        const int MinShareDecimals = 1;
        const int MaxShareDecimals = 2;

        static bool SharesCollide(System.Collections.Generic.IReadOnlyList<float> percents, int decimals) {
            for (int i = 0; i < percents.Count; i++)
                for (int j = i + 1; j < percents.Count; j++)
                    if (System.Math.Round(percents[i], decimals) == System.Math.Round(percents[j], decimals)
                        && System.Math.Abs(percents[i] - percents[j]) > 1e-4f)
                        return true;
            return false;
        }

        /// <summary>A share in percent at the precision <see cref="ShareDecimals"/> chose.</summary>
        public static string FormatShare(float percent, int decimals) =>
            percent.ToString(decimals <= 0 ? "0" : decimals == 1 ? "0.0" : "0.00", System.Globalization.CultureInfo.InvariantCulture);

        // Special dots placed by the map generator, tuned live like every other rule
        // (FactoryMultiplier / FortressMultiplier commands). A factory trains this many times
        // faster than a normal base; a fortress needs this many attackers per defender.
        public const float DefaultFactoryMultiplier = 2f;
        public const float DefaultFortressMultiplier = 2f;
        public const float MinSpecialBaseMultiplier = 1f;
        public const float MaxSpecialBaseMultiplier = 5f;

        // MoveSpeed and SendInterval are tuned as multipliers of their defaults.
        public const float MinMoveSpeedMultiplier = 0.05f;
        public const float MaxMoveSpeedMultiplier = 10f;
        public const float MinSendIntervalMultiplier = 0.125f;
        public const float MaxSendIntervalMultiplier = 10f;

        /// <summary>The send amounts a player picks between (keys 1 to 4), as a share of each base's troops in percent.</summary>
        public static readonly int[] SendPercents = { 25, 50, 75, 100 };
        public const int FullSendPercent = 100;

        /// <summary>"3:07": whole seconds, rounded up, as minutes and seconds.</summary>
        public static string FormatClock(float seconds) {
            int whole = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }

        /// <summary>
        /// Troops an order of <paramref name="percent"/> takes from a garrison of <paramref name="troops"/>: at
        /// least one while any are there, rounded up. 0 or anything outside 1-99 sends them all (older clients send 0).
        /// </summary>
        public static int TroopsToSend(int troops, int percent) {
            if (troops <= 0)
                return 0;
            if (percent <= 0 || percent >= FullSendPercent)
                return troops;
            return Mathf.Clamp(Mathf.CeilToInt(troops * percent / (float)FullSendPercent), 1, troops);
        }

        public static System.Collections.Generic.SortedDictionary<int, DI_TeamPower> CalculatePower(DI_StateBroadcast state) {
            var teams = new System.Collections.Generic.SortedDictionary<int, DI_TeamPower>();
            if (state.baseTeams != null && state.baseTroops != null) {
                for (int i = 0; i < Mathf.Min(state.baseTeams.Length, state.baseTroops.Length); i++) {
                    int team = state.baseTeams[i];
                    if (team < 0) continue;
                    teams.TryGetValue(team, out DI_TeamPower power);
                    power.bases++;
                    // Pending troops are still in the garrison; do not count them twice.
                    power.troops += state.baseTroops[i];
                    teams[team] = power;
                }
            }
            if (state.dotTeams != null) {
                foreach (int team in state.dotTeams) {
                    if (team < 0) continue;
                    teams.TryGetValue(team, out DI_TeamPower power);
                    power.troops++;
                    teams[team] = power;
                }
            }
            return teams;
        }

        // A team's troops move faster for every speed base it holds. Planning and
        // simulation must agree on this or an NPC mis-times every attack it makes.
        public static float TeamMoveSpeed(float moveSpeed, int speedBases, float speedBaseBonus) =>
            moveSpeed * (1f + Mathf.Max(0, speedBases) * Mathf.Max(0f, speedBaseBonus));

        /// <summary>Troops per second a normal (non-super) base trains; factories train faster.</summary>
        public static float BaseProductionRate(float productionSpeed, bool factory, float factoryMultiplier) =>
            productionSpeed * (factory ? factoryMultiplier : 1f);

        /// <summary>
        /// Attackers a garrison needs per defender: the fortress multiplier on a fortress, times any
        /// defence perk of the team holding it (<paramref name="perkDefence"/>, 1 = none).
        /// </summary>
        public static float DefenceMultiplier(bool fortress, float fortressMultiplier, float perkDefence = 1f) =>
            (fortress ? Mathf.Max(MinSpecialBaseMultiplier, fortressMultiplier) : 1f) * Mathf.Max(MinDefenceMultiplier, perkDefence);

        /// <summary>Lowest combined defence multiplier the rules accept (guards a division).</summary>
        public const float MinDefenceMultiplier = 0.01f;

        /// <summary>Garrison damage one arriving troop deals; a fortress shrugs off part of it.</summary>
        public static float ArrivalDamage(float attackDamage, bool fortress, float fortressMultiplier) =>
            ArrivalDamage(attackDamage, DefenceMultiplier(fortress, fortressMultiplier));

        /// <summary>Garrison damage one arriving troop deals to a garrison with <paramref name="defence"/> (see <see cref="DefenceMultiplier"/>).</summary>
        public static float ArrivalDamage(float attackDamage, float defence) =>
            attackDamage / Mathf.Max(MinDefenceMultiplier, defence);

        /// <summary>Attackers it takes to empty a garrison of <paramref name="defenders"/>.</summary>
        public static int AttackersToDefeat(int defenders, bool fortress, float fortressMultiplier) =>
            AttackersToDefeat(defenders, DefenceMultiplier(fortress, fortressMultiplier));

        public static int AttackersToDefeat(int defenders, float defence) =>
            Mathf.CeilToInt(Mathf.Max(0, defenders) * Mathf.Max(MinDefenceMultiplier, defence) - DefenceRounding);

        /// <summary>Defenders that <paramref name="attackers"/> plain troops are sure to defeat.</summary>
        public static int DefendersDefeatedBy(int attackers, bool fortress, float fortressMultiplier) =>
            DefendersDefeatedBy(attackers, DefenceMultiplier(fortress, fortressMultiplier));

        public static int DefendersDefeatedBy(int attackers, float defence) =>
            Mathf.FloorToInt(Mathf.Max(0, attackers) / Mathf.Max(MinDefenceMultiplier, defence) + DefenceRounding);

        // Float slack so 10 defenders at 1.0 need exactly 10 attackers, not 11 after a rounding error.
        const float DefenceRounding = 0.0001f;

        public static float SuperProductionRate(float uninterruptedSeconds, float peakRate, float speedupSeconds) {
            float startRate = Mathf.Min(1.25f, peakRate);
            float progress = Mathf.Clamp01(uninterruptedSeconds / Mathf.Max(0.01f, speedupSeconds));
            return startRate * Mathf.Pow(peakRate / startRate, progress);
        }

        public static float SuperProductionOverInterval(float uninterruptedSeconds, float duration,
            float peakRate, float speedupSeconds) {
            if (duration <= 0f) return 0f;
            float rampDuration = Mathf.Max(0.01f, speedupSeconds);
            float startRate = Mathf.Min(1.25f, peakRate);
            float ratio = peakRate / startRate;
            float rampEnd = Mathf.Min(rampDuration, uninterruptedSeconds + duration);
            float rampStart = Mathf.Min(rampDuration, uninterruptedSeconds);
            float produced = ratio > 1f
                ? startRate * rampDuration / Mathf.Log(ratio) *
                    (Mathf.Pow(ratio, rampEnd / rampDuration) - Mathf.Pow(ratio, rampStart / rampDuration))
                : startRate * (rampEnd - rampStart);
            return produced + (duration - (rampEnd - rampStart)) * peakRate;
        }

        /// <summary>
        /// Board units a troop covers crossing a warp, whatever the gates' distance: at the default speed
        /// a crossing takes half a second, and route planning prices it the same way.
        /// </summary>
        public const float WarpLegLength = 6f;

        /// <summary>The gate troop <paramref name="dotIndex"/> stepped into, or -1 while it is on a road (or an older server sent none).</summary>
        public static int WarpGateOf(int[] dotWarpGates, int dotIndex) =>
            dotWarpGates != null && dotIndex >= 0 && dotIndex < dotWarpGates.Length ? dotWarpGates[dotIndex] : -1;

        /// <summary>True when bases <paramref name="a"/> and <paramref name="b"/> are the two gates of one warp.</summary>
        public static bool IsWarp(int[] warpPartners, int a, int b) =>
            warpPartners != null && a >= 0 && a < warpPartners.Length && b >= 0 && warpPartners[a] == b;

        /// <summary>
        /// Length of the leg from base <paramref name="a"/> to <paramref name="b"/> as troops travel it: the
        /// road's length, or <see cref="WarpLegLength"/> through a warp.
        /// </summary>
        public static float LegLength(Vector2[] positions, int[] warpPartners, int a, int b) =>
            LegLength(positions[a], positions[b], IsWarp(warpPartners, a, b));

        /// <summary>The one leg-length rule: <see cref="WarpLegLength"/> through a warp, else the straight distance.</summary>
        public static float LegLength(Vector2 from, Vector2 to, bool warp) =>
            warp ? WarpLegLength : Vector2.Distance(from, to);

        /// <summary>
        /// Which warp pair base <paramref name="baseId"/> belongs to, counted 0, 1, ... in the order of each
        /// pair's lower base id (so every client numbers them alike); -1 for a base that is not a gate.
        /// </summary>
        public static int WarpPairIndex(int[] warpPartners, int baseId) {
            if (warpPartners == null || baseId < 0 || baseId >= warpPartners.Length || warpPartners[baseId] < 0)
                return -1;
            int lower = Mathf.Min(baseId, warpPartners[baseId]);
            int index = 0;
            for (int i = 0; i < lower; i++)
                if (warpPartners[i] > i)
                    index++;
            return index;
        }

        public static int[] AppendRouteWaypoint(Vector2[] positions, int[] sources, int[] targets, int[] route, int waypoint,
            int[] warpPartners = null) {
            if (route == null || route.Length == 0 || positions == null || waypoint < 0 || waypoint >= positions.Length)
                return route ?? System.Array.Empty<int>();
            int existing = System.Array.IndexOf(route, waypoint);
            if (existing >= 0) {
                var shortened = new int[existing + 1];
                System.Array.Copy(route, shortened, shortened.Length);
                return shortened;
            }
            int[] leg = FindRoute(positions, sources, targets, route[route.Length - 1], waypoint, route, warpPartners);
            if (leg.Length < 2)
                return route;
            var extended = new int[route.Length + leg.Length - 1];
            System.Array.Copy(route, extended, route.Length);
            System.Array.Copy(leg, 1, extended, route.Length, leg.Length - 1);
            return extended;
        }

        /// <summary>
        /// Shortest road route from <paramref name="start"/> to <paramref name="end"/> (warps priced by
        /// <see cref="LegLength"/>), never through <paramref name="excluded"/>; empty when there is none.
        /// </summary>
        public static int[] FindRoute(Vector2[] positions, int[] sources, int[] targets, int start, int end, int[] excluded = null,
            int[] warpPartners = null) {
            if (positions == null || sources == null || targets == null || start < 0 || end < 0 ||
                start >= positions.Length || end >= positions.Length || start == end)
                return System.Array.Empty<int>();
            int count = positions.Length;
            var distances = new float[count];
            var previous = new int[count];
            var visited = new bool[count];
            for (int i = 0; i < count; i++) {
                distances[i] = float.PositiveInfinity;
                previous[i] = -1;
            }
            distances[start] = 0f;
            if (excluded != null)
                foreach (int baseId in excluded)
                    if (baseId >= 0 && baseId < count && baseId != start)
                        visited[baseId] = true;
            for (int step = 0; step < count; step++) {
                int current = -1;
                for (int i = 0; i < count; i++)
                    if (!visited[i] && (current < 0 || distances[i] < distances[current]))
                        current = i;
                if (current < 0 || float.IsPositiveInfinity(distances[current]))
                    break;
                if (current == end) {
                    var path = new System.Collections.Generic.List<int>();
                    for (int at = end; at >= 0; at = previous[at])
                        path.Add(at);
                    path.Reverse();
                    return path.ToArray();
                }
                visited[current] = true;
                for (int i = 0; i < Mathf.Min(sources.Length, targets.Length); i++) {
                    int neighbor = sources[i] == current ? targets[i] : targets[i] == current ? sources[i] : -1;
                    if (neighbor < 0 || neighbor >= count || visited[neighbor])
                        continue;
                    float distance = distances[current] + LegLength(positions, warpPartners, current, neighbor);
                    if (distance < distances[neighbor]) {
                        distances[neighbor] = distance;
                        previous[neighbor] = current;
                    }
                }
            }
            return System.Array.Empty<int>();
        }
    }

    public struct DI_TeamPower {
        public int troops;
        public int bases;
        public long Power => (long)troops + (long)bases * DI_Rules.BasePower;
    }

    // Both builds must use the same protocol version and field order.
    public struct DI_SendRequest : IBroadcast {
        public int sourceBaseId;
        public int targetBaseId;
        public int[] route;
        // Appended: share of the garrison to send, in percent (see DI_Rules.TroopsToSend; 0 = all).
        public int percent;
    }

    public struct DI_Route {
        public int[] baseIds;
    }

    public struct DI_StateBroadcast : IBroadcast {
        public int revision;
        public int yourClientId;
        public int yourTeamId;
        public int secondsRemaining;
        public bool matchEnded;
        public int winningTeamId;
        public float npcIntelligence;
        public float turretRange;
        public float turretFireRate;
        public int maxCapacity;
        public float moveSpeed;
        public Vector2[] basePositions;
        public int[] baseTroops;
        public int[] baseOwners;
        public int[] baseTeams;
        public int[] basePendingTroops;
        public int[] linkSources;
        public int[] linkTargets;
        public int[] dotIds;
        public Vector2[] dotPositions;
        public int[] dotTeams;
        public bool[] baseTurrets;
        public int[] turretShotSequences;
        public Vector2[] turretShotPositions;
        public DI_Route[] baseRoutes;
        public bool[] baseSuperProducers;
        public bool[] baseSpeedBases;
        public float[] baseProductionCharge;
        public float[] baseProductionRates;
        public float superProductionSpeed;
        public float superSpeedupSeconds;
        public int superMaxCapacity;
        // Appended so older field order stays intact for existing readers.
        public float productionSpeed;
        public float sendInterval;
        public float speedBaseBonus;
        public float npcAggression;
        // Appended: special dots, and where troops clashed since the previous snapshot.
        public bool[] baseFactories;
        public bool[] baseFortresses;
        public Vector2[] clashPositions;
        // Appended: the live Factory/Fortress multipliers, so labels show the tuned value.
        public float factoryMultiplier;
        public float fortressMultiplier;
        // Appended: the receiving player's saved progress, filled once the match is over.
        public DI_MatchSummary yourSummary;
        // Appended (retention pass): the board being played (DI_BoardLayouts id), the NPC tier's name,
        // the teams in Overdrive right now, and the receiving player's Overdrive and rated status.
        public string layoutId;
        public string npcTierName;
        public int[] overdriveTeams;
        /// <summary>A <see cref="DI_AbilityState"/>.</summary>
        public int yourAbilityState;
        /// <summary>Active: seconds of Overdrive left. Locked: seconds until it can be used.</summary>
        public float yourAbilitySeconds;
        public bool yourMatchRated;
        // Appended: the bounty on the board, if one is up (DI_BountyTuning).
        public bool bountyActive;
        public int bountyBaseId;
        public float bountySeconds;
        public int bountyTroops;
        // Appended: the teams whose Rally Cry or Bulwark runs right now, and which ability you carry
        // (a DI_AbilityKind).
        public int[] rallyTeams;
        public int[] bulwarkTeams;
        public int yourAbilityKind;
        // Appended: the troop skins of the teams in the match, as parallel arrays (team id, trail id,
        // shape id; an empty id is the default look).
        public int[] skinTeams;
        public string[] skinTrails;
        public string[] skinShapes;
        // Appended: the other gate of every warp gate (-1 for every other base; each warp is also in the
        // links), and, parallel to dotIds, the gate each troop crossing a warp stepped into (-1 for troops on
        // a road). Troops inside a warp are drawn hidden.
        public int[] baseWarpPartners;
        public int[] dotWarpGates;
        // Appended: seconds since this board started, so a client that joins can tell a fresh board from one
        // under way whatever the match length was set to.
        public float matchElapsed;
        // Appended: the teams whose Blitz runs right now, and the capture flair (DI_Skins) each team in
        // skinTeams wears (parallel to skinTeams; an empty id is the default capture ring).
        public int[] blitzTeams;
        public string[] skinFlairs;
    }

    /// <summary>One player's captures and most bases held, this match and over all saved matches.</summary>
    public struct DI_MatchSummary {
        public bool saved;
        public int matchCaptures;
        public int totalCaptures;
        public int matchMostHeld;
        public int bestMostHeld;
        // Appended (retention pass): where the player finished and what it did to their rating.
        public bool rated;
        public int ratingBefore;
        public int ratingAfter;
        /// <summary>1-based finishing place among <see cref="teamCount"/> teams (0 = not placed).</summary>
        public int placement;
        public int teamCount;
        /// <summary>Why the match was not rated ("Joined late"), when it was not.</summary>
        public string unratedReason;
        // Appended: bounties the player's troops claimed, this match and over all saved matches.
        public int matchBounties;
        public int totalBounties;
    }

    /// <summary>
    /// The receiving player's Dot Invaders profile: rating, record and equipped perks. Sent by the server
    /// when their save loads and whenever it changes (a match ends, a perk is equipped).
    /// </summary>
    public struct DI_ProfileBroadcast : IBroadcast {
        /// <summary>False while their progress cannot be saved (defaults this session).</summary>
        public bool saved;
        public int rating;
        public int peakRating;
        public int ratedMatches;
        public int matches;
        public int wins;
        /// <summary>Equipped perk ids (DI_Perks), in slot order.</summary>
        public string[] perks;
    }

    /// <summary>Client asks to equip exactly these perks; the server checks them against the player's level.</summary>
    public struct DI_PerkRequest : IBroadcast {
        public string[] perks;
    }

    /// <summary>Client asks to use the ability its perks gave it (whichever it is; <see cref="Overdrive"/> is the only value sent).</summary>
    public struct DI_AbilityRequest : IBroadcast {
        public const int Overdrive = 0;
        public int ability;
    }
}
