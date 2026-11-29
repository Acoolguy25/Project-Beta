using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// How the ferry sits in the lake, shared by the story set's builder and the scene tests: settled by its floorboards
    /// (found by looking down into the hull's own mesh), not by its bounds, which run from the outboard's skeg to its cowl.
    /// </summary>
    public static class CH_Ferry {
        /// <summary>How far (m) the floorboards sit above the lake surface: low enough that the hull sits in the lake, high enough that the lake stays out of it.</summary>
        public const float Freeboard = 0.1f;
        /// <summary>The floorboards are looked for this far either side of the hull's middle (fraction of its length), in <see cref="FloorSamples"/> steps a side.</summary>
        public const float FloorSampleSpan = 0.3f;
        public const int FloorSamples = 3;

        /// <summary>
        /// The lowest boards along the boat's middle, from <paramref name="centre"/> along <paramref name="lengthwise"/>
        /// (seats and thwarts are higher), or <see cref="float.MaxValue"/> if the hull has none.
        /// </summary>
        public static float Floorboards(GameObject boat, Vector3 centre, Vector3 lengthwise, float length, Bounds bounds) {
            float floor = float.MaxValue;
            for (int i = -FloorSamples; i <= FloorSamples; i++)
                floor = Mathf.Min(floor, HullFloor(boat, centre + lengthwise.normalized * (length * FloorSampleSpan * i / FloorSamples), bounds, float.MaxValue));
            return floor;
        }

        /// <summary>
        /// The boards inside the hull under <paramref name="spot"/> (its most detailed mesh, ray cast through a temporary mesh
        /// collider), or <paramref name="fallback"/> if the ray misses.
        /// </summary>
        public static float HullFloor(GameObject boat, Vector3 spot, Bounds bounds, float fallback) {
            MeshFilter detail = null;
            foreach (MeshFilter part in boat.GetComponentsInChildren<MeshFilter>())
                if (part.sharedMesh != null && (detail == null || part.sharedMesh.vertexCount > detail.sharedMesh.vertexCount)) detail = part;
            if (detail == null) return fallback;
            var probe = detail.gameObject.AddComponent<MeshCollider>();
            try {
                probe.sharedMesh = detail.sharedMesh;
                Physics.SyncTransforms();
                var ray = new Ray(new Vector3(spot.x, bounds.max.y + 1f, spot.z), Vector3.down);
                return probe.Raycast(ray, out RaycastHit hit, bounds.size.y + 2f) ? hit.point.y : fallback;
            } finally {
                Object.DestroyImmediate(probe);
            }
        }
    }
}
