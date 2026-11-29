using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.obby.Tests {
    /// <summary>Round 5: the sky towers (Spring Tower, Donut Stairs, Beat Stairs).</summary>
    public sealed class OB_Round5Tests {
        static readonly Vector3 Start = new(0f, 100f, 9f), Lobby = new(0f, 100f, -3f);
        static readonly OB_Movement Move = OB_Movement.Default;
        static readonly OB_CourseRules Rules = OB_CourseRules.Default;
        static readonly OB_StageKind[] Kinds = { OB_StageKind.SpringTower, OB_StageKind.DonutStairs, OB_StageKind.BeatStairs };

        static IEnumerable<(OB_CourseLayout c, List<OB_Piece> pieces, int stage)> Segments(OB_StageKind kind, int seeds) {
            for (int seed = 1; seed <= seeds; seed++)
                foreach (int n in new[] { 24, 30 }) {
                    var c = OB_CourseGenerator.Generate(seed * 7919 + n, n, Move, Start, 0f, Lobby, Rules);
                    foreach (var s in c.stages)
                        for (int i = 0; i < s.segments.Length; i++)
                            if (s.segments[i] == kind)
                                yield return (c, c.pieces.Where(p => p.stage == s.index && p.segment == i).ToList(), s.index);
                }
        }

        [Test] public void EveryTowerAppearsAndIsIntroducedByATier() {
            foreach (var kind in Kinds) {
                Assert.IsTrue(Rules.tiers.Any(t => t.introduces.Contains(kind)), $"{kind} is introduced by no tier");
                Assert.Greater(Segments(kind, 12).Count(), 5, $"{kind} is rarely generated");
            }
        }

        [Test] public void SpringTowersClimbOnSpringsThatMatchTheirLedges() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.SpringTower, 20)) {
                var springs = pieces.Where(p => p.kind == OB_PieceKind.Spring).ToList();
                Assert.GreaterOrEqual(springs.Count, 2, $"seed {c.seed} stage {stage}");
                // Each spring throws above the ledge it serves: the tower never asks for a rise the spring cannot give.
                foreach (var spring in springs) Assert.Greater(spring.vector.y, Mathf.Sqrt(2f * Move.gravity * 4f));
                for (int i = 1; i < springs.Count; i++) Assert.Greater(springs[i].position.y, springs[i - 1].position.y, "the tower climbs");
            }
        }

        [Test] public void DonutStairsAlwaysClimbAndKeepALongEnoughFuse() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.DonutStairs, 20)) {
                var blocks = pieces.Where(p => p.kind == OB_PieceKind.Crumble).ToList();
                Assert.GreaterOrEqual(blocks.Count, 6, $"seed {c.seed} stage {stage}");
                for (int i = 1; i < blocks.Count; i++) Assert.Greater(blocks[i].position.y, blocks[i - 1].position.y - 0.01f, "stairs go up");
                foreach (var b in blocks) {
                    float crossing = Mathf.Max(b.size.x, b.size.z) / Move.walkSpeed;
                    Assert.GreaterOrEqual(b.speed, crossing + Rules.crumbleCrossMargin - 0.01f, $"seed {c.seed} stage {stage}: fuse too short to cross");
                }
            }
        }

        [Test] public void BeatStairsAlternateTheirColoursAndClimb() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.BeatStairs, 20)) {
                var blocks = pieces.Where(p => p.kind == OB_PieceKind.Beat).ToList();
                Assert.GreaterOrEqual(blocks.Count, 5);
                for (int i = 1; i < blocks.Count; i++) {
                    Assert.AreNotEqual(blocks[i].group, blocks[i - 1].group, $"seed {c.seed} stage {stage}: neighbours share a colour");
                    Assert.Greater(blocks[i].position.y, blocks[i - 1].position.y - 0.01f);
                }
            }
        }

        [Test] public void EveryDefaultCourseHasEnoughTowersForTheirChallenge() {
            int target = OB_Retention.Challenges.Single(ch => ch.statKey == OB_Retention.TowersStat).target;
            for (int seed = 1; seed <= 40; seed++) {
                var c = OB_CourseGenerator.Generate(seed * 7919, OB_CourseGenerator.DefaultStageCount, Move, Start, 0f, Lobby, Rules);
                int stages = c.stages.Count(s => s.segments.Any(k => Kinds.Contains(k)));
                Assert.GreaterOrEqual(stages, target, $"seed {c.seed}: only {stages} tower stages");
            }
        }
    }
}
