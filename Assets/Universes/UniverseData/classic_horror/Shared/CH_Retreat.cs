using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// Where Father Crane goes after a catch: he carries the voice back to the choir and comes up again far from everyone,
    /// so a crew that just lost someone gets a breather instead of a priest standing on their respawn. Plain maths so the
    /// rule can be tested without a NavMesh.
    /// </summary>
    public static class CH_Retreat {
        /// <summary>
        /// The candidate furthest from its nearest investigator, as long as that is at least <paramref name="minimumDistance"/>
        /// from all of them; -1 when none is far enough (he then stays where he is, but still calms down).
        /// </summary>
        public static int Pick(IReadOnlyList<Vector3> candidates, IReadOnlyList<Vector3> investigators, float minimumDistance) {
            int best = -1;
            float bestNearest = minimumDistance;
            for (int i = 0; i < candidates.Count; i++) {
                float nearest = float.MaxValue;
                foreach (Vector3 investigator in investigators)
                    nearest = Mathf.Min(nearest, Vector3.Distance(candidates[i], investigator));
                // Ties keep the earlier spot, so the pick does not depend on float noise.
                if (best >= 0 ? nearest <= bestNearest : nearest < bestNearest) continue;
                bestNearest = nearest;
                best = i;
            }
            return best;
        }
    }
}
