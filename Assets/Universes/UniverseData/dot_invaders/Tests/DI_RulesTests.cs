using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Tests {
    public class DI_RulesTests {
        [Test]
        public void ManualRouteRetainsWaypointsBacktracksAndCannotLoop() {
            Vector2[] positions = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            int[] sources = { 0, 1, 2, 3 };
            int[] targets = { 1, 2, 3, 0 };
            int[] route = DI_Rules.AppendRouteWaypoint(positions, sources, targets, new[] { 0 }, 1);
            route = DI_Rules.AppendRouteWaypoint(positions, sources, targets, route, 3);
            Assert.That(route, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(DI_Rules.AppendRouteWaypoint(positions, sources, targets, route, -1), Is.EqualTo(route));
            Assert.That(DI_Rules.AppendRouteWaypoint(positions, sources, targets, route, 1), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(DI_Rules.AppendRouteWaypoint(positions, sources, targets, route, 0), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void ManualRouteKeepsItsPrefixWhenOnlyConnectionWouldLoop() {
            Vector2[] positions = { Vector2.zero, Vector2.right, Vector2.up };
            int[] route = { 0, 1 };
            Assert.That(DI_Rules.AppendRouteWaypoint(positions, new[] { 0, 0 }, new[] { 1, 2 }, route, 2),
                Is.EqualTo(route));
        }

        [Test]
        public void RoutesTakeAWarpWhenItIsTheShortcut() {
            // 0 -road- 1 -road- 2 -road- 3, and a warp from 0 to 3.
            var positions = new[] { Vector2.zero, new Vector2(50f, 0f), new Vector2(100f, 0f), new Vector2(150f, 0f) };
            var sources = new[] { 0, 1, 2, 0 };
            var targets = new[] { 1, 2, 3, 3 };
            var partners = new[] { 3, -1, -1, 0 };
            Assert.That(DI_Rules.FindRoute(positions, sources, targets, 1, 3, warpPartners: partners), Is.EqualTo(new[] { 1, 0, 3 }),
                "Back to the gate and through the warp beats 100 units of road.");
            Assert.That(DI_Rules.FindRoute(positions, sources, targets, 1, 3), Is.EqualTo(new[] { 1, 2, 3 }),
                "Without warps the link is priced as a road.");
            Assert.That(DI_Rules.LegLength(positions, partners, 3, 0), Is.EqualTo(DI_Rules.WarpLegLength));
            Assert.That(DI_Rules.LegLength(positions, partners, 1, 2), Is.EqualTo(50f).Within(0.001f));
        }

        [Test]
        public void WarpPairsAreNumberedByTheirLowerGate() {
            var partners = new[] { -1, 4, 5, -1, 1, 2 };
            Assert.That(DI_Rules.WarpPairIndex(partners, 1), Is.EqualTo(0));
            Assert.That(DI_Rules.WarpPairIndex(partners, 4), Is.EqualTo(0));
            Assert.That(DI_Rules.WarpPairIndex(partners, 2), Is.EqualTo(1));
            Assert.That(DI_Rules.WarpPairIndex(partners, 5), Is.EqualTo(1));
            Assert.That(DI_Rules.WarpPairIndex(partners, 0), Is.EqualTo(-1));
            Assert.That(DI_Rules.WarpPairIndex(null, 0), Is.EqualTo(-1));
            Assert.That(DI_Rules.IsWarp(partners, 1, 4) && DI_Rules.IsWarp(partners, 4, 1) && !DI_Rules.IsWarp(partners, 1, 2), Is.True);
        }

        [Test]
        public void ProductionRampsFromNormalSpeedAndStopsAtConfiguredPeak() {
            Assert.That(DI_Rules.SuperProductionRate(0f, 12.5f, 20f), Is.EqualTo(1.25f));
            Assert.That(DI_Rules.SuperProductionRate(10f, 12.5f, 20f), Is.EqualTo(Mathf.Sqrt(1.25f * 12.5f)).Within(0.001f));
            Assert.That(DI_Rules.SuperProductionRate(40f, 12.5f, 20f), Is.EqualTo(12.5f));
            Assert.That(DI_Rules.SuperProductionRate(0f, 0.5f, 20f), Is.EqualTo(0.5f));
            Assert.That(DI_Rules.SuperProductionOverInterval(0f, 20f, 12.5f, 20f),
                Is.EqualTo(DI_Rules.SuperProductionOverInterval(0f, 10f, 12.5f, 20f) +
                    DI_Rules.SuperProductionOverInterval(10f, 10f, 12.5f, 20f)).Within(0.001f));
            Assert.That(DI_Rules.SuperProductionOverInterval(20f, 2f, 12.5f, 20f), Is.EqualTo(25f).Within(0.001f));
        }

        [Test]
        public void PowerIncludesMovingTroopsAndBasesWithoutCountingQueuedTroopsTwice() {
            var state = new DI_StateBroadcast {
                baseTeams = new[] { 0, 0, 100, -1 },
                baseTroops = new[] { 12, 8, 30, 200 },
                basePendingTroops = new[] { 10, 0, 0, 0 },
                dotTeams = new[] { 0, 100, 100, 101 }
            };
            var powers = DI_Rules.CalculatePower(state);
            Assert.That(powers.Count, Is.EqualTo(3));
            Assert.That(powers[0].troops, Is.EqualTo(21));
            Assert.That(powers[0].bases, Is.EqualTo(2));
            Assert.That(powers[0].Power, Is.EqualTo(71));
            Assert.That(powers[100].Power, Is.EqualTo(57));
            Assert.That(powers[101].Power, Is.EqualTo(1));
            Assert.That(powers.ContainsKey(-1), Is.False);
        }

        [Test]
        public void EmptyMatchHasNoPowerShares() {
            Assert.That(DI_Rules.CalculatePower(default), Is.Empty);
        }

        [Test]
        public void TheMatchGoesToTheMostPowerAsTheBarShowsItThenTheMostBases() {
            // One base with 80 troops (105) beats three empty bases (75), as on the power bar.
            var tall = new DI_TeamPower { bases = 1, troops = 80 };
            var wide = new DI_TeamPower { bases = 3, troops = 0 };
            Assert.That(DI_Rules.MatchScore(tall), Is.GreaterThan(DI_Rules.MatchScore(wide)));
            // The bar's own numbers decide it: the team with the larger share wins.
            var state = new DI_StateBroadcast {
                baseTeams = new[] { 0, 1, 1 }, baseTroops = new[] { 60, 10, 10 }, dotTeams = new[] { 1, 1, 1, 1, 1 },
            };
            var powers = DI_Rules.CalculatePower(state);
            Assert.That(DI_Rules.MatchScore(powers[0]) > DI_Rules.MatchScore(powers[1]), Is.EqualTo(powers[0].Power > powers[1].Power));
            // Equal power: more bases wins.
            var a = new DI_TeamPower { bases = 2, troops = 25 };
            var b = new DI_TeamPower { bases = 1, troops = 50 };
            Assert.That(DI_Rules.MatchScore(a), Is.GreaterThan(DI_Rules.MatchScore(b)));
        }

        [Test]
        public void OneListOfSharesUsesTheFewestDecimalsThatKeepThemApart() {
            Assert.That(DI_Rules.ShareDecimals(new[] { 40f, 22.3f, 17f }), Is.EqualTo(1), "Always one decimal, so live numbers keep their width.");
            Assert.That(DI_Rules.ShareDecimals(new[] { 40f, 30f, 30f }), Is.EqualTo(1), "Equal shares are a real tie.");
            Assert.That(DI_Rules.ShareDecimals(new[] { 40f, 20.4f, 19.8f }), Is.EqualTo(1));
            Assert.That(DI_Rules.ShareDecimals(new[] { 40f, 19.12f, 19.14f }), Is.EqualTo(2));
            Assert.That(DI_Rules.FormatShare(40f, 1), Is.EqualTo("40.0"));
            Assert.That(DI_Rules.FormatShare(19.14f, 2), Is.EqualTo("19.14"));
            Assert.That(DI_Rules.FormatShare(40f, 0), Is.EqualTo("40"));
        }

        [Test]
        public void FactoriesDoubleTrainingAndFortressesDoubleDefence() {
            const float x2 = 2f, x3 = 3f;
            Assert.That(DI_Rules.BaseProductionRate(1.25f, false, x2), Is.EqualTo(1.25f));
            Assert.That(DI_Rules.BaseProductionRate(1.25f, true, x2), Is.EqualTo(2.5f));
            Assert.That(DI_Rules.BaseProductionRate(1.25f, true, x3), Is.EqualTo(3.75f));
            Assert.That(DI_Rules.ArrivalDamage(1f, false, x2), Is.EqualTo(1f));
            Assert.That(DI_Rules.ArrivalDamage(1.5f, true, x2), Is.EqualTo(0.75f));
            Assert.That(DI_Rules.AttackersToDefeat(10, false, x2), Is.EqualTo(10));
            Assert.That(DI_Rules.AttackersToDefeat(10, true, x2), Is.EqualTo(20));
            Assert.That(DI_Rules.AttackersToDefeat(10, true, x3), Is.EqualTo(30));
            Assert.That(DI_Rules.AttackersToDefeat(-3, true, x2), Is.Zero);
            Assert.That(DI_Rules.DefendersDefeatedBy(7, false, x2), Is.EqualTo(7));
            Assert.That(DI_Rules.DefendersDefeatedBy(7, true, x2), Is.EqualTo(3));
        }

        static DI_StateBroadcast Snapshot(int revision, int[] baseTeams, int[] dotIds = null, int[] dotTeams = null) {
            var positions = new Vector2[baseTeams.Length];
            for (int i = 0; i < positions.Length; i++) positions[i] = new Vector2(i * 10f, 0f);
            dotIds ??= System.Array.Empty<int>();
            return new DI_StateBroadcast {
                revision = revision,
                basePositions = positions,
                baseTeams = baseTeams,
                baseTroops = new int[baseTeams.Length],
                dotIds = dotIds,
                dotTeams = dotTeams ?? new int[dotIds.Length],
                dotPositions = new Vector2[dotIds.Length]
            };
        }

        [Test]
        public void CapturesAreBasesThatChangedToANewTeamOnTheSameBoard() {
            var captures = new List<DI_Capture>();
            DI_StateBroadcast before = Snapshot(1, new[] { 0, -1, 100, 0 });
            DI_StateBroadcast after = Snapshot(2, new[] { 0, 0, 0, -1 });
            DI_SnapshotEvents.FindCaptures(before, after, captures);
            Assert.That(captures.Count, Is.EqualTo(2));
            Assert.That(captures[0].baseId, Is.EqualTo(1));
            Assert.That(captures[0].previousTeamId, Is.EqualTo(-1));
            Assert.That(captures[1].baseId, Is.EqualTo(2));
            Assert.That(captures[1].previousTeamId, Is.EqualTo(100));

            // A rerolled board or an out-of-order snapshot is not a capture.
            after.basePositions[3] = new Vector2(-5f, 3f);
            DI_SnapshotEvents.FindCaptures(before, after, captures);
            Assert.That(captures, Is.Empty);
            DI_SnapshotEvents.FindCaptures(after, before, captures);
            Assert.That(captures, Is.Empty);
        }

        [Test]
        public void TeamsWithNoBaseAndNoTroopLeftAreEliminated() {
            var eliminated = new List<int>();
            var scratch = new HashSet<int>();
            DI_StateBroadcast before = Snapshot(1, new[] { 0, 1, 100 }, new[] { 5 }, new[] { 2 });
            DI_StateBroadcast after = Snapshot(2, new[] { 0, 0, 100 }, new[] { 6 }, new[] { 1 });
            DI_SnapshotEvents.FindEliminatedTeams(before, after, scratch, eliminated);
            Assert.That(eliminated, Is.EqualTo(new[] { 2 }));
            Assert.That(DI_SnapshotEvents.HasPresence(after, 1), Is.True);
            Assert.That(DI_SnapshotEvents.HasPresence(after, -1), Is.False);
        }

        [Test]
        public void VanishedDotsAreThoseMissingFromTheNextSnapshot() {
            var vanished = new List<int>();
            var scratch = new HashSet<int>();
            DI_StateBroadcast before = Snapshot(1, new[] { 0 }, new[] { 4, 5, 6 });
            DI_StateBroadcast after = Snapshot(2, new[] { 0 }, new[] { 5, 7 });
            DI_SnapshotEvents.FindVanishedDots(before, after, scratch, vanished);
            Assert.That(vanished, Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void NearestBaseHonoursTheRadius() {
            DI_StateBroadcast state = Snapshot(1, new[] { 0, 0, 0 });
            Assert.That(DI_SnapshotEvents.NearestBase(state, new Vector2(11f, 1f), 3f), Is.EqualTo(1));
            Assert.That(DI_SnapshotEvents.NearestBase(state, new Vector2(15f, 0f), 3f), Is.EqualTo(-1));
        }
    }
}
