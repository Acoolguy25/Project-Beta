using UnityEngine;

namespace RyanAssets.Cameras {
    /// <summary>
    /// Where the death camera goes and which way it faces, kept apart from <see cref="DeathController"/> so
    /// it can be tested with plain colliders. The spot is a pull-back behind and above the body; the way
    /// there is checked both ways (a sphere cast out from the body, and a ray back from the chosen spot,
    /// which catches faces the cast starts behind), so the camera stops short of walls instead of ending
    /// up inside or behind them.
    /// </summary>
    public static class DeathCameraPlacement {
        /// <summary>The tunables <see cref="DeathController"/> serializes.</summary>
        public struct Settings {
            public float pullBack, rise, clearance, maxPitch, roomyShare;
            /// <summary>Lowest the placement starts above the ground under the body (a ragdoll's anchor can end up at or in the floor).</summary>
            public float minHeight;
            public LayerMask blockers;
        }

        /// <summary>Sides tried, in degrees from straight behind: nearest first, 45 degrees apart.</summary>
        static readonly float[] SearchTurns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
        const float Epsilon = 1e-4f;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>
        /// <paramref name="body"/>, raised to at least <see cref="Settings.minHeight"/> over the ground below it. A
        /// body lying on (or sunk into) the floor otherwise started every cast inside the floor, and the camera
        /// ended up at floor level staring across the planks.
        /// </summary>
        public static Vector3 Lifted(Vector3 body, Transform ignoreRoot, in Settings settings) {
            if (settings.minHeight <= 0f) return body;
            Vector3 from = body + Vector3.up * (settings.minHeight + settings.rise);
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, settings.minHeight * 2f + settings.rise, settings.blockers, QueryTriggerInteraction.Ignore);
            float ground = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
                if (!IsIgnored(hits[i], ignoreRoot) && hits[i].point.y <= body.y + settings.minHeight) ground = Mathf.Max(ground, hits[i].point.y);
            if (float.IsNegativeInfinity(ground)) return body;
            return new Vector3(body.x, Mathf.Max(body.y, ground + settings.minHeight), body.z);
        }

        /// <summary>
        /// The spot behind <paramref name="body"/> (opposite <paramref name="looking"/>). When something is in
        /// the way it tries the other sides and takes the first with room for <see cref="Settings.roomyShare"/>
        /// of the pull-back, or else the roomiest. Colliders under <paramref name="ignoreRoot"/> (the body) never block.
        /// </summary>
        public static Vector3 ClearSpotBehind(Vector3 body, Vector3 looking, Vector3 bodyForward, Transform ignoreRoot,
                                              in Settings settings, out Vector3 bestSide) {
            Vector3 back = Vector3.ProjectOnPlane(-looking, Vector3.up);
            if (back.sqrMagnitude < Epsilon) back = -Vector3.ProjectOnPlane(bodyForward, Vector3.up);
            if (back.sqrMagnitude < Epsilon) back = Vector3.back;
            back.Normalize();
            Vector3 best = body;
            bestSide = back;
            float bestShare = -1f;
            foreach (float turn in SearchTurns) {
                Vector3 side = Quaternion.AngleAxis(turn, Vector3.up) * back;
                Vector3 spot = ClearSpotAlong(body, side, ignoreRoot, settings, out float share);
                if (share >= settings.roomyShare) {
                    bestSide = side;
                    return spot;
                }
                if (share > bestShare) {
                    bestShare = share;
                    best = spot;
                    bestSide = side;
                }
            }
            return best;
        }

        /// <summary>The pull-back along <paramref name="side"/>, stopped short of the first thing in the way; <paramref name="share"/> is how much of it was free.</summary>
        public static Vector3 ClearSpotAlong(Vector3 body, Vector3 side, Transform ignoreRoot, in Settings settings, out float share) {
            Vector3 offset = side.normalized * settings.pullBack + Vector3.up * settings.rise;
            float distance = offset.magnitude;
            share = 1f;
            if (distance < Epsilon) return body;
            Vector3 direction = offset / distance;
            float free = distance;
            int count = Physics.SphereCastNonAlloc(body, settings.clearance, direction, hits, distance, settings.blockers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                // Skip the body itself, and anything the cast started inside (distance 0 says nothing useful).
                if (IsIgnored(hits[i], ignoreRoot) || hits[i].distance <= 0f) continue;
                free = Mathf.Min(free, hits[i].distance);
            }
            // Back from the spot to the body: a face the cast started behind (the body against a wall, or
            // inside a one-sided mesh collider) still blocks the view, so stop short of the nearest one.
            Vector3 spot = body + direction * free;
            count = Physics.RaycastNonAlloc(spot, -direction, hits, free, settings.blockers, QueryTriggerInteraction.Ignore);
            float nearest = free;
            for (int i = 0; i < count; i++)
                if (!IsIgnored(hits[i], ignoreRoot)) nearest = Mathf.Min(nearest, free - hits[i].distance);
            if (nearest < free) free = Mathf.Max(0f, nearest - settings.clearance);
            share = free / distance;
            return body + direction * free;
        }

        /// <summary>
        /// Boxed in: the clear spot ended up closer than <paramref name="crampedDistance"/> to the body along the
        /// ground, so a pull-back would only show the wall beside it and the camera should rise over it instead.
        /// </summary>
        public static bool IsCramped(Vector3 body, Vector3 spot, float crampedDistance) =>
            Vector3.ProjectOnPlane(body - spot, Vector3.up).magnitude < crampedDistance;

        /// <summary>
        /// Faces <paramref name="target"/> from <paramref name="spot"/>, tipped down no more than
        /// <paramref name="maxPitch"/> degrees (and never up), so the view keeps the horizon instead of a
        /// close-up of the floor. Straight above the target, it faces along <paramref name="fallback"/>.
        /// </summary>
        public static Quaternion ViewOver(Vector3 spot, Vector3 target, Vector3 fallback, float maxPitch) {
            Vector3 toTarget = target - spot;
            Vector3 flat = Vector3.ProjectOnPlane(toTarget, Vector3.up);
            if (flat.sqrMagnitude < Epsilon) flat = Vector3.ProjectOnPlane(fallback, Vector3.up);
            if (flat.sqrMagnitude < Epsilon) flat = Vector3.forward;
            return Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(Mathf.Clamp(PitchTo(spot, target), 0f, maxPitch), 0f, 0f);
        }

        /// <summary>Degrees the view from <paramref name="spot"/> must tip down to look straight at <paramref name="target"/> (negative: up).</summary>
        public static float PitchTo(Vector3 spot, Vector3 target) {
            Vector3 toTarget = target - spot;
            return Mathf.Atan2(-toTarget.y, Mathf.Max(1e-3f, Vector3.ProjectOnPlane(toTarget, Vector3.up).magnitude)) * Mathf.Rad2Deg;
        }

        /// <summary>What the death camera does with a body that moved since the last frame.</summary>
        public enum Follow {
            /// <summary>Stay put and turn after the body.</summary>
            Turn,
            /// <summary>The body came to rest out of range or out of frame (a slide, a fall, or under the camera): place the camera again over it.</summary>
            Replace,
            /// <summary>The character is alive again, or its body jumped faster than anything falls (a respawn): stop following, the camera is about to switch.</summary>
            Stop,
        }

        /// <summary>
        /// The death camera's next step for a body at <paramref name="now"/> that was at <paramref name="previous"/> one frame
        /// (<paramref name="deltaTime"/> seconds) ago, with the camera placed for a body at <paramref name="placedFor"/>.
        /// A <paramref name="revived"/> character, or a step faster than <paramref name="teleportSpeed"/>, is a respawn, not a
        /// fall: the alive check is the one to trust (a respawn on a slow frame can look like a fall); the speed check
        /// covers a body moved before the revive arrives. A body further than
        /// <paramref name="followRange"/> from where the camera was placed gets it placed again only once it moves slower
        /// than <paramref name="settleSpeed"/>, so a long fall is one cut when it lands, not one every few frames. A body the
        /// view cannot tip down far enough to frame (<paramref name="outOfFrame"/>, e.g. one that slid under the camera) is
        /// placed again the same way.
        /// </summary>
        public static Follow NextFollow(Vector3 placedFor, Vector3 previous, Vector3 now, float deltaTime, bool revived, bool outOfFrame,
            float followRange, float teleportSpeed, float settleSpeed) {
            if (revived) return Follow.Stop;
            float step = Vector3.Distance(previous, now);
            float speed = deltaTime > 0f ? step / deltaTime : 0f;
            if (speed > teleportSpeed) return Follow.Stop;
            bool outOfRange = (now - placedFor).sqrMagnitude > followRange * followRange;
            return (outOfRange || outOfFrame) && speed < settleSpeed ? Follow.Replace : Follow.Turn;
        }

        static bool IsIgnored(in RaycastHit hit, Transform ignoreRoot) => ignoreRoot != null && hit.transform.root == ignoreRoot;
    }
}
