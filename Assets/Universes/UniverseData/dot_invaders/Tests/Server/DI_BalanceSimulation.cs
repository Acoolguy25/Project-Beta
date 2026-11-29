using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Tests {
    /// <summary>
    /// Balance harness, run on demand: plays whole NPC-only matches on freshly generated boards with
    /// the real map generator, NPC planner and simulation (no networking), and logs who held each
    /// factory and fortress over time, who won and how long the match ran. Compare multiplier 1
    /// (specials act as plain bases) with the shipped default:
    /// <c>-testFilter Universes.UniverseData.dot_invaders.Tests.DI_BalanceSimulation</c>.
    /// </summary>
    [Explicit("Balance harness: plays full simulated matches; run on demand.")]
    public class DI_BalanceSimulation {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // The live server scene caps matches at 20 minutes (dot_invaders_server.unity overrides the prefab);
        // the harness plays to that cap so a slow board still finishes.
        const int MatchSeconds = 1200;
        const int MatchesPerCase = 5;
        const int WormholeSeeds = 16;
        const int WormholeTimeoutMs = 30 * 60 * 1000;
        const int SampleEverySeconds = 60;
        // Who held the factories this early is the cleaner signal: by the late minutes the leader holds everything.
        const int EarlyHolderMinute = 2;

        GameObject root;
        DI_ServerRunner runner;

        [SetUp]
        public void SetUp() {
            root = UnityEditor.PrefabUtility.LoadPrefabContents(
                "Assets/Universes/UniverseData/dot_invaders/Server/DI_ServerRunner.prefab");
            runner = root.GetComponent<DI_ServerRunner>();
        }

        [TearDown]
        public void TearDown() => UnityEditor.PrefabUtility.UnloadPrefabContents(root);

        [TestCase(1f)]
        [TestCase(DI_Rules.DefaultFactoryMultiplier)]
        public void NpcOnlyMatches(float multiplier) {
            Set("factoryMultiplier", multiplier);
            Set("fortressMultiplier", multiplier);
            float step = (float)typeof(DI_ServerRunner).GetField("SimulationStep", Members).GetValue(null);
            int stepsPerSample = Mathf.RoundToInt(SampleEverySeconds / step);
            var report = new StringBuilder($"Factory/Fortress multiplier {multiplier}x, {MatchesPerCase} NPC-only matches\n");
            int factoryHolderWon = 0, sampled = 0, decided = 0;

            for (int match = 1; match <= MatchesPerCase; match++) {
                // Each match on the next board in the table, so the harness covers every layout.
                DI_BoardLayout layout = DI_BoardLayouts.All[(match - 1) % DI_BoardLayouts.All.Count];
                StartBoard(layout, match);
                IList bases = (IList)Get("bases");
                List<int> factories = Indexes(bases, "isFactory"), fortresses = Indexes(bases, "isFortress");
                var timeline = new StringBuilder();
                int elapsedSteps = 0, survivor = -2, maxSteps = Mathf.RoundToInt(MatchSeconds / step);
                while (elapsedSteps < maxSteps && survivor == -2) {
                    Call("RefreshTeamSpeedBases");
                    Call("UpdateNpcTeams", step);
                    Call("UpdateBases", step);
                    Call("UpdateDots", step);
                    elapsedSteps++;
                    survivor = (int)Call("FindSoleSurvivingTeam");
                    if (elapsedSteps % stepsPerSample == 0)
                        timeline.Append($"  {elapsedSteps * step / 60f:0}m F[{Holders(bases, factories)}] W[{Holders(bases, fortresses)}]\n");
                }
                bool eliminated = survivor != -2;
                int winner = eliminated ? survivor : (int)Call("DetermineLeadingTeam");
                // Who held the factories early on, against the eventual winner; a match that ended
                // before the sample does not count either way.
                string earlyHolders = HoldersAt(timeline, EarlyHolderMinute);
                if (winner >= 0) {
                    decided++;
                    if (earlyHolders.Length > 0) {
                        sampled++;
                        if (earlyHolders.Contains(winner.ToString()))
                            factoryHolderWon++;
                    }
                }
                report.Append($"Match {match} on {layout.id}: winner team {winner} by {(eliminated ? "elimination" : "time")} after " +
                              $"{elapsedSteps * step / 60f:0.0} min; factories {Join(factories)}, fortresses {Join(fortresses)}\n")
                      .Append(timeline);
            }
            report.Append($"Winner held a factory at {EarlyHolderMinute} min in {factoryHolderWon} of {sampled} decided matches that reached it.\n");
            TestContext.WriteLine(report.ToString());
            Assert.That(decided, Is.GreaterThan(0), "No match produced a winner.");
        }

        /// <summary>
        /// The Wormhole board only, at its real match length over many seeds: which corner each winner started in,
        /// whether holding gates early predicts the win, and how many troops warped. A corner that wins far more
        /// than its share, or gates nobody uses, need retuning.
        /// </summary>
        [Test, Timeout(WormholeTimeoutMs)]
        public void WormholeMatches() {
            DI_BoardLayout layout = DI_BoardLayouts.Find("wormhole");
            float step = (float)typeof(DI_ServerRunner).GetField("SimulationStep", Members).GetValue(null);
            int stepsPerSample = Mathf.RoundToInt(SampleEverySeconds / step);
            var report = new StringBuilder($"Wormhole, {WormholeSeeds} NPC-only matches of {layout.matchSeconds} s\n");
            var cornerWins = new Dictionary<string, int>();
            int decided = 0, totalWarped = 0, gateLeaderWon = 0, gateLeaderMatches = 0, gateTies = 0;
            int captures = 0, warpCaptures = 0;

            for (int match = 1; match <= WormholeSeeds; match++) {
                StartBoard(layout, match, layout.matchSeconds);
                IList bases = (IList)Get("bases");
                IList dots = (IList)Get("dots");
                var gates = new List<int>();
                for (int i = 0; i < bases.Count; i++)
                    if ((int)Field(bases[i], "warpPartner") >= 0)
                        gates.Add(i);
                var starts = new Dictionary<int, string>();
                for (int i = 0; i < bases.Count; i++) {
                    int team = (int)Field(bases[i], "teamId");
                    if (team >= 0 && !starts.ContainsKey(team))
                        starts[team] = Corner((Vector2)Field(bases[i], "position"));
                }
                var warped = new HashSet<object>();
                var owners = new int[bases.Count];
                var warpingInto = new HashSet<(int target, int team)>();
                var timeline = new StringBuilder();
                int elapsedSteps = 0, survivor = -2, maxSteps = Mathf.RoundToInt(layout.matchSeconds / step);
                string earlyGates = string.Empty;
                while (elapsedSteps < maxSteps && survivor == -2) {
                    Call("RefreshTeamSpeedBases");
                    Call("UpdateNpcTeams", step);
                    Call("UpdateBases", step);
                    // Before moving: who holds each base, and which teams have troops inside a warp landing where.
                    warpingInto.Clear();
                    foreach (object dot in dots)
                        if ((bool)Call("IsWarping", dot))
                            warpingInto.Add(((int)Field(dot, "targetBaseId"), (int)Field(dot, "teamId")));
                    for (int i = 0; i < bases.Count; i++)
                        owners[i] = (int)Field(bases[i], "teamId");
                    Call("UpdateDots", step);
                    for (int i = 0; i < bases.Count; i++) {
                        int owner = (int)Field(bases[i], "teamId");
                        if (owner == owners[i] || owner < 0)
                            continue;
                        captures++;
                        if (warpingInto.Contains((i, owner)))
                            warpCaptures++;
                    }
                    if (elapsedSteps == Mathf.RoundToInt(EarlyHolderMinute * 60f / step))
                        earlyGates = Holders(bases, gates);
                    foreach (object dot in dots)
                        if ((bool)Call("IsWarping", dot))
                            warped.Add(dot);
                    elapsedSteps++;
                    survivor = (int)Call("FindSoleSurvivingTeam");
                    if (elapsedSteps % stepsPerSample == 0)
                        timeline.Append($"  {elapsedSteps * step / 60f:0}m gates[{Holders(bases, gates)}]\n");
                }
                bool eliminated = survivor != -2;
                int winner = eliminated ? survivor : (int)Call("DetermineLeadingTeam");
                string corner = starts.TryGetValue(winner, out string c) ? c : "?";
                if (winner >= 0) {
                    decided++;
                    cornerWins.TryGetValue(corner, out int wins);
                    cornerWins[corner] = wins + 1;
                    int leader = MostCommon(earlyGates);
                    if (leader == Tie)
                        gateTies++;
                    if (leader >= 0) {
                        gateLeaderMatches++;
                        if (leader == winner)
                            gateLeaderWon++;
                    }
                }
                totalWarped += warped.Count;
                var occupied = new List<string>(starts.Values);
                occupied.Sort();
                report.Append($"Match {match} (teams in {string.Join(", ", occupied)}): winner team {winner} from {corner} by {(eliminated ? "elimination" : "time")} after " +
                              $"{elapsedSteps * step / 60f:0.0} min; gates {Join(gates)}; {warped.Count} warp crossings\n")
                      .Append(timeline);
            }
            foreach (var pair in cornerWins)
                report.Append($"{pair.Key}: {pair.Value} wins\n");
            report.Append($"A team holding more gates than any other at {EarlyHolderMinute} min won {gateLeaderWon} of " +
                          $"{gateLeaderMatches} such matches; {gateTies} matches were tied for gates then.\n");
            report.Append($"{warpCaptures} of {captures} captures were made by troops landing from a warp.\n");
            report.Append($"{totalWarped} warp crossings in {WormholeSeeds} matches.\n");
            TestContext.WriteLine(report.ToString());
            Assert.That(decided, Is.GreaterThan(0), "No match produced a winner.");
            Assert.That(totalWarped, Is.GreaterThan(0), "Bots never used a warp.");
        }

        const int Tie = -2;

        /// <summary>
        /// The team id appearing most often in a comma list of holders: -1 when no team holds any, <see cref="Tie"/>
        /// when two teams hold the most alike.
        /// </summary>
        static int MostCommon(string holders) {
            var counts = new Dictionary<int, int>();
            int best = -1, bestCount = 0;
            bool tied = false;
            foreach (string part in holders.Split(',')) {
                if (!int.TryParse(part, out int team) || team < 0)
                    continue;
                counts.TryGetValue(team, out int count);
                counts[team] = ++count;
                if (count > bestCount) {
                    best = team;
                    bestCount = count;
                    tied = false;
                } else if (count == bestCount && team != best) {
                    tied = true;
                }
            }
            return tied ? Tie : best;
        }

        static string Corner(Vector2 position) => (position.y >= 0f ? "top" : "bottom") + (position.x >= 0f ? "-right" : "-left");

        static object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);

        void StartBoard(DI_BoardLayout layout, int seed, int seconds = MatchSeconds) {
            Set("matchDurationSeconds", seconds);
            foreach (string list in new[] { "bases", "links", "dots", "npcTeams", "dotInvadersTeams", "clashPositions" })
                Get(list).GetType().GetMethod("Clear").Invoke(Get(list), null);
            Set("nextTeamId", 0);
            Set("winningTeamId", -1);
            Call("BuildBoard", layout, seed);
            Call("SpawnNpcTeams", layout.npcTeams);
            Set("initialized", true);
            Set("matchInProgress", true);
        }

        static List<int> Indexes(IList bases, string flag) {
            var found = new List<int>();
            for (int i = 0; i < bases.Count; i++)
                if ((bool)bases[i].GetType().GetField(flag, Members).GetValue(bases[i]))
                    found.Add(i);
            return found;
        }

        static string Holders(IList bases, List<int> ids) {
            var text = new StringBuilder();
            foreach (int id in ids) {
                if (text.Length > 0) text.Append(',');
                text.Append((int)bases[id].GetType().GetField("teamId", Members).GetValue(bases[id]));
            }
            return text.ToString();
        }

        static string HoldersAt(StringBuilder timeline, int minute) {
            foreach (string line in timeline.ToString().Split('\n'))
                if (line.TrimStart().StartsWith($"{minute}m "))
                    return line.Substring(line.IndexOf("F[") + 2, line.IndexOf(']') - line.IndexOf("F[") - 2);
            return string.Empty;
        }

        static string Join(List<int> ids) => ids.Count == 0 ? "none" : string.Join(",", ids);

        object Get(string name) => typeof(DI_ServerRunner).GetField(name, Members).GetValue(runner);
        void Set(string name, object value) => typeof(DI_ServerRunner).GetField(name, Members).SetValue(runner, value);
        object Call(string method, params object[] args) => typeof(DI_ServerRunner).GetMethod(method, Members).Invoke(runner, args);
    }
}
