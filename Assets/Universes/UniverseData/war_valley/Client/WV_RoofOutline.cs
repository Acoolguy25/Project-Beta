using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>
    /// A coarse outline of a building's roof: the highest point of its meshes in each cell of a grid laid
    /// over its footprint, kept in the building's own space. Projecting these few points finds where the
    /// building really ends on screen; its bounding box does not, as a box's empty upper corners (over a
    /// low wing, beside a tower) reach far past the model from the commander's steep camera.
    /// </summary>
    public static class WV_RoofOutline {
        /// <summary>Parts thinner than this on the ground (antennas, poles) are left out of the outline.</summary>
        const float MinPartWidth = 0.5f;

        /// <summary>
        /// The roof points of everything drawn under <paramref name="root"/>, in its local space, or null
        /// when no mesh can be read (a player build with meshes not marked readable): callers then fall
        /// back to the bounds.
        /// </summary>
        public static Vector3[] Sample(Transform root, int cells = 6) {
            var peaks = new Dictionary<int, Vector3>();
            Bounds? footprint = null;
            var parts = new List<(Mesh mesh, Matrix4x4 toRoot)>();
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>()) {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || !(mesh.isReadable || Application.isEditor))
                    continue;
                if (!filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
                    continue;
                Bounds world = renderer.bounds;
                if (world.size.x < MinPartWidth && world.size.z < MinPartWidth)
                    continue;
                Matrix4x4 toRoot = worldToRoot * filter.transform.localToWorldMatrix;
                parts.Add((mesh, toRoot));
                Bounds local = TransformBounds(mesh.bounds, toRoot);
                if (footprint is Bounds b) { b.Encapsulate(local); footprint = b; } else footprint = local;
            }
            if (footprint is not Bounds area || parts.Count == 0)
                return null;

            Vector3 min = area.min, size = area.size;
            foreach ((Mesh mesh, Matrix4x4 toRoot) in parts) {
                foreach (Vector3 vertex in mesh.vertices) {
                    Vector3 p = toRoot.MultiplyPoint3x4(vertex);
                    int x = Mathf.Clamp((int)((p.x - min.x) / Mathf.Max(size.x, 1e-3f) * cells), 0, cells - 1);
                    int z = Mathf.Clamp((int)((p.z - min.z) / Mathf.Max(size.z, 1e-3f) * cells), 0, cells - 1);
                    int key = z * cells + x;
                    if (!peaks.TryGetValue(key, out Vector3 peak) || p.y > peak.y)
                        peaks[key] = p;
                }
            }
            var points = new Vector3[peaks.Count];
            peaks.Values.CopyTo(points, 0);
            return points;
        }

        /// <summary>The highest screen y of <paramref name="points"/> (local to <paramref name="root"/>).</summary>
        public static float ScreenTop(Camera camera, Transform root, Vector3[] points) {
            float top = float.MinValue;
            foreach (Vector3 point in points)
                top = Mathf.Max(top, camera.WorldToScreenPoint(root.TransformPoint(point)).y);
            return top;
        }

        static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix) {
            var result = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
            Vector3 e = bounds.extents;
            for (int i = 0; i < 8; i++) {
                var corner = bounds.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                result.Encapsulate(matrix.MultiplyPoint3x4(corner));
            }
            return result;
        }
    }
}
