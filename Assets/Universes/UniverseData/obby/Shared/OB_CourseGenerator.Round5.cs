using UnityEngine;

namespace Universes.UniverseData.obby {
    // Round-5 "sky tower" mechanics (2026-11-29): Spring Tower, Donut Stairs, Beat Stairs. They climb: every
    // one is built from pieces that already exist (springs, crumbling and beat blocks), so no new hazard logic
    // is needed and the existing fairness tests cover their jumps.
    public sealed partial class OB_CourseGenerator {
        // ---------------------------------------------------------------- spring tower
        /// <summary>
        /// Spring Tower: a spring onto a high ledge, another spring on that ledge onto the next, and so on
        /// up the tower. Each spring is judged as in Spring Climb: the ledge sits just past its arc.
        /// </summary>
        void SpringTower(float d) {
            var t = Tune.springTower;
            int floors = t.floors.Count(d);
            float width = t.ledgeWidth.At(d);
            Hop(Tune.springs.baseSize, HopRise(Tune.springs.baseUpChance), 0f, Tension(Tune.entryTension));
            Vector3 from = lastTop;
            for (int i = 0; i < floors; i++) {
                float rise = t.rise.At(d);
                Vector3 spring = from + Vector3.forward * t.springForward;
                float speed = Mathf.Sqrt(2f * m.gravity * (rise + t.overshoot));
                Add(new OB_Piece { kind = OB_PieceKind.Spring, position = World(spring), yaw = yaw, vector = new Vector3(0f, speed, 0f) });
                if (i == floors / 2) Coin(spring + Vector3.up * (rise * 0.8f));
                var ledge = new Vector3(Mathf.Clamp(from.x + Range(-t.jink, t.jink), -PathHalfWidth * 0.6f, PathHalfWidth * 0.6f), from.y + rise,
                    spring.z + t.padReach + t.ledgeDepth * 0.5f);
                Platform(ledge, new Vector3(width, 1f, t.ledgeDepth));
                Land(ledge, new Vector2(width, t.ledgeDepth));
                Par(t.parPerFloor);
                from = ledge;
            }
        }

        // ---------------------------------------------------------------- donut stairs
        /// <summary>Donut Stairs: a staircase of blocks that drop soon after you land; run up it without stopping.</summary>
        void DonutStairs(float d) {
            var t = Tune.donuts;
            int steps = t.steps.Count(d);
            float size = t.size.At(d), fuse = t.fuse.At(d), regrow = Tune.crumbleMix.regrow;
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.entryTension));
            for (int i = 0; i < steps; i++) {
                int index = Hop(new Vector2(size, size), Range(t.riseShare.x, t.riseShare.y) * MaxRise(), Range(-1f, 1f) * t.jink,
                    Tension(t.tension), OB_PieceKind.Crumble, t.thickness);
                Edit(index, p => { p.speed = fuse; p.period = regrow; return p; });
                if (i == steps / 2) Coin(lastTop + Vector3.up * CoinLift);
            }
        }

        // ---------------------------------------------------------------- beat stairs
        /// <summary>Beat Stairs: pink and blue blocks swap on the beat up a staircase; hop to the block that is solid next.</summary>
        void BeatStairs(float d) {
            var t = Tune.beatStairs;
            int steps = t.steps.Count(d);
            float size = t.size.At(d), period = t.period.At(d);
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.entryTension));
            int group = 0;
            for (int i = 0; i < steps; i++) {
                int index = Hop(new Vector2(size, size), Range(t.riseShare.x, t.riseShare.y) * MaxRise(), Range(-t.jink, t.jink),
                    Tension(t.tension), OB_PieceKind.Beat, t.thickness);
                int g = group;
                Edit(index, p => { p.group = g; p.period = period; p.phase = g == 0 ? 0f : period * 0.5f; return p; });
                group = 1 - group;
                Par(period * t.parShare);
                if (i == steps / 2) Coin(lastTop + Vector3.up * CoinLift);
            }
        }
    }
}
