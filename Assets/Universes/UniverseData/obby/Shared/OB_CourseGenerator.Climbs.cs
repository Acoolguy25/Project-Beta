using UnityEngine;

namespace Universes.UniverseData.obby {
    // Sky climbs: Shroom Tower, Cannon Relay, Ghost Stairs and Ice Slide. Like the sky towers, each reuses pieces
    // that already exist (mushroom caps, cannons, ghost blocks, ice), so their hazards and fairness checks are the
    // ones those pieces already pass; only the route they make is new. Tunables: OB_ClimbRules.cs.
    public sealed partial class OB_CourseGenerator {
        // ---------------------------------------------------------------- shroom tower
        /// <summary>
        /// Shroom Tower: giant mushroom caps stacked up a column. Every cap throws you higher than the one before,
        /// so the route climbs on bounces alone; steer in the air onto the next, smaller cap.
        /// </summary>
        void ShroomTower(float d) {
            var t = Tune.shroomTower;
            int count = t.caps.Count(d);
            float cap = t.cap.At(d), bounce = t.bounce.At(d);
            float launch = Mathf.Sqrt(2f * m.gravity * bounce);
            // A plain first step, so the checkpoint pad keeps room for its arch and the first cap is a normal jump.
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.entryTension));
            for (int i = 0; i < count; i++) {
                Vector2 size = new(cap, cap);
                bool first = i == 0;
                float from = first ? 0f : launch;
                float rise = first ? 0.3f * MaxRise() : Range(t.riseShare.x, t.riseShare.y) * bounce;
                Vector3 top = NextHop(size, rise, Range(-1f, 1f) * t.jink, Tension(t.tension), 1f, from);
                Add(new OB_Piece {
                    kind = OB_PieceKind.Mushroom, position = World(top), yaw = yaw,
                    size = new Vector3(cap, Mathf.Max(2f, top.y + KillDepth * 0.5f), cap), vector = new Vector3(0f, launch, 0f)
                });
                minTop = Mathf.Min(minTop, World(top).y);
                CheckJump(EdgeGap(top, size), rise, 1f, false, from);
                Land(top, size);
                Par(m.LandTime(rise, 1f, launch) * t.parShare);
                if (i == count / 2) Coin(top + Vector3.up * (bounce * 0.8f));
            }
            // The landing at the top: a little above the last cap, reached from its bounce.
            Vector2 landing = new(NeutralSize, NeutralSize);
            float landRise = Range(t.riseShare.x, t.riseShare.y) * bounce;
            Vector3 end = NextHop(landing, landRise, 0f, Tension(Tune.entryTension), 1f, launch);
            Platform(end, new Vector3(landing.x, 1f, landing.y));
            CheckJump(EdgeGap(end, landing), landRise, 1f, false, launch);
            Land(end, landing);
        }

        // ---------------------------------------------------------------- cannon relay
        /// <summary>Cannon Relay: three or four cannon shots in a row, each onto a smaller island further off the line.</summary>
        void CannonRelay(float d) {
            var t = Tune.cannonRelay;
            CannonChain(d, t.shots.Count(d), t.targetShare, t.offsetShare);
        }

        // ---------------------------------------------------------------- ghost stairs
        /// <summary>
        /// Ghost Stairs: a staircase of ghost blocks that fade in one after another, each a step higher. Jump as the
        /// next one appears; a step you wait on too long vanishes under you.
        /// </summary>
        void GhostStairs(float d) {
            var t = Tune.ghostStairs;
            int steps = t.steps.Count(d);
            float window = t.window.At(d);
            float overlap = Mathf.Min(t.overlap.At(d), window * 0.9f);
            float period = Mathf.Max(window, t.period.At(d));
            float stride = window - overlap, size = t.size.At(d);
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.entryTension));
            for (int i = 0; i < steps; i++) {
                int index = Hop(new Vector2(size, size), Range(t.riseShare.x, t.riseShare.y) * MaxRise(), Range(-t.jink, t.jink),
                    Tension(t.tension), OB_PieceKind.Ghost, t.thickness);
                float phase = i * stride;
                Edit(index, p => { p.period = period; p.speed = window / period; p.phase = phase; return p; });
                Par(stride * t.parShare);
                if (i == steps / 2) Coin(lastTop + Vector3.up * CoinLift);
            }
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.entryTension));
        }

        // ---------------------------------------------------------------- ice slide
        /// <summary>
        /// Ice Slide: long icy sheets stepping down the mountain, jinking side to side. You build speed on every
        /// sheet and must turn early to make the next one. Every jump is still sized for the speed a player who
        /// stopped on the sheet can build back up (as on the Ice Rink), so a respawn never strands anyone.
        /// </summary>
        void IceSlide(float d) {
            var t = Tune.iceSlide;
            int sheets = t.sheets.Count(d);
            float width = t.width.At(d), traction = t.traction.At(d);
            for (int i = 0; i < sheets; i++) {
                float length = Range(t.length.x, t.length.y);
                float side = i % 2 == 0 ? 1f : -1f;
                int index = Hop(new Vector2(width, length), -Range(t.drop.x, t.drop.y), side * Range(t.jink.x, t.jink.y) - lastTop.x * t.centering,
                    Tension(t.tension), OB_PieceKind.Ice, t.thickness);
                Edit(index, p => { p.speed = traction; return p; });
                Par(length / m.walkSpeed * t.parShare);
                if (i == sheets / 2) Coin(lastTop + new Vector3(-side * (width * 0.5f - 0.6f), CoinLift, length * 0.25f));
                reachCap = m.SpeedFromRest(traction, length - Tune.ice.runUpMargin);
            }
            // Solid ground to stop on at the bottom.
            Hop(new Vector2(NeutralSize, NeutralSize), 0f, 0f, Tension(Tune.restTension));
            reachCap = float.PositiveInfinity;
        }
    }
}
