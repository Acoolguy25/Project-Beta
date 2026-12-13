using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.obby.Tests {
    /// <summary>The sky climbs (Shroom Tower, Cannon Relay, Ghost Stairs, Ice Slide).</summary>
    public sealed class OB_ClimbTests {
        static readonly Vector3 Start = new(0f, 100f, 9f), Lobby = new(0f, 100f, -3f);
        static readonly OB_Movement Move = OB_Movement.Default;
        static readonly OB_CourseRules Rules = OB_CourseRules.Default;
        static readonly OB_StageKind[] Kinds = { OB_StageKind.ShroomTower, OB_StageKind.CannonRelay, OB_StageKind.GhostStairs, OB_StageKind.IceSlide };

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

        [Test] public void EveryClimbAppearsAndIsIntroducedByATier() {
            foreach (var kind in Kinds) {
                Assert.IsTrue(Rules.tiers.Any(t => t.introduces.Contains(kind)), $"{kind} is introduced by no tier");
                Assert.Greater(Segments(kind, 12).Count(), 5, $"{kind} is rarely generated");
            }
        }

        [Test] public void ShroomTowersClimbOnBouncesTheyCanReach() {
            var t = Rules.mechanics.shroomTower;
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.ShroomTower, 20)) {
                var caps = pieces.Where(p => p.kind == OB_PieceKind.Mushroom).ToList();
                Assert.GreaterOrEqual(caps.Count, 4, $"seed {c.seed} stage {stage}");
                for (int i = 1; i < caps.Count; i++) {
                    float bounce = caps[i - 1].vector.y * caps[i - 1].vector.y / (2f * Move.gravity);
                    float rise = caps[i].position.y - caps[i - 1].position.y;
                    Assert.Greater(rise, 0f, $"seed {c.seed} stage {stage}: the tower climbs");
                    Assert.LessOrEqual(rise, bounce * t.riseShare.y + 0.01f, $"seed {c.seed} stage {stage}: cap {i} is above the bounce");
                }
            }
        }

        [Test] public void CannonRelaysFireMoreShotsThanCannonShot() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.CannonRelay, 20)) {
                int cannons = pieces.Count(p => p.kind == OB_PieceKind.Cannon);
                Assert.GreaterOrEqual(cannons, 3, $"seed {c.seed} stage {stage}");
            }
        }

        [Test] public void GhostStairsClimbAndOverlapTheirWindows() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.GhostStairs, 20)) {
                var blocks = pieces.Where(p => p.kind == OB_PieceKind.Ghost).ToList();
                Assert.GreaterOrEqual(blocks.Count, 5, $"seed {c.seed} stage {stage}");
                for (int i = 1; i < blocks.Count; i++) {
                    Assert.Greater(blocks[i].position.y, blocks[i - 1].position.y, "stairs go up");
                    // The next ghost appears before the one under you fades: window = speed x period.
                    float window = blocks[i - 1].speed * blocks[i - 1].period;
                    Assert.Less(blocks[i].phase, blocks[i - 1].phase + window, $"seed {c.seed} stage {stage}: no overlap at step {i}");
                }
            }
        }

        [Test] public void IceSlidesStepDownOnIce() {
            foreach (var (c, pieces, stage) in Segments(OB_StageKind.IceSlide, 20)) {
                var sheets = pieces.Where(p => p.kind == OB_PieceKind.Ice).ToList();
                Assert.GreaterOrEqual(sheets.Count, 4, $"seed {c.seed} stage {stage}");
                for (int i = 1; i < sheets.Count; i++)
                    Assert.Less(sheets[i].position.y, sheets[i - 1].position.y, $"seed {c.seed} stage {stage}: the slide goes down");
                foreach (var s in sheets) Assert.That(s.speed, Is.InRange(0.01f, 1f));
            }
        }
    }
}
