using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>
    /// Splits a building mesh into its walls and its roofs: every face that looks up at the sky goes
    /// into a submesh of its own, so it can be painted in its commander's colour.
    /// <para>
    /// War Valley is played from a commander camera high above the field, so the roofs are what a
    /// player sees of a base. The Cartoon Military buildings are uniquely unwrapped and shaded in
    /// grey, with no colour atlas to pick a body out of, so the faces are told apart by which way they
    /// face instead. The split copy is made once per mesh and orientation and shared by every
    /// building of that kind, which keeps them on one material and one mesh.
    /// </para>
    /// </summary>
    public static class WV_RoofRegion {
        /// <summary>A face counts as roof when its normal is within about 40 degrees of straight up.</summary>
        public const float RoofMinUp = 0.76f;

        /// <summary>Below this share of the surface a mesh has no roof worth painting (a pole, a dish rim).</summary>
        public const float MinRoofShare = 0.04f;

        /// <summary>The roof submesh index of a split mesh: always after the source's own submeshes.</summary>
        public static int RoofSubmesh(Mesh split) => split.subMeshCount - 1;

        static readonly Dictionary<(Mesh, Vector3Int), Mesh> cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => cache.Clear();

        /// <summary>
        /// The copy of <paramref name="source"/> whose last submesh holds its roofs, with
        /// <paramref name="localUp"/> the world's up in the mesh's own space. False when the mesh
        /// cannot be read or has too little roof to paint.
        /// </summary>
        public static bool TrySplit(Mesh source, Vector3 localUp, out Mesh split) {
            split = null;
            if (source == null || !source.isReadable || localUp.sqrMagnitude < 1e-6f)
                return false;
            localUp.Normalize();
            // Orientation quantised to a few degrees so instances placed at the same rotation share a copy.
            var key = (source, Vector3Int.RoundToInt(localUp * 20f));
            if (cache.TryGetValue(key, out split))
                return split != null;
            split = Build(source, localUp);
            cache[key] = split;
            return split != null;
        }

        static Mesh Build(Mesh source, Vector3 up) {
            Vector3[] vertices = source.vertices;
            var keptBySubmesh = new List<int>[source.subMeshCount];
            var roofs = new List<int>();
            float totalArea = 0f, roofArea = 0f;
            for (int submesh = 0; submesh < source.subMeshCount; submesh++) {
                int[] triangles = source.GetTriangles(submesh);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i + 2 < triangles.Length; i += 3) {
                    Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    // Unity's winding: the face normal is (b - a) x (c - a).
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    float area = cross.magnitude * 0.5f;
                    totalArea += area;
                    bool roof = area > 0f && Vector3.Dot(cross / (area * 2f), up) >= RoofMinUp;
                    List<int> target = roof ? roofs : kept;
                    target.Add(triangles[i]);
                    target.Add(triangles[i + 1]);
                    target.Add(triangles[i + 2]);
                    if (roof)
                        roofArea += area;
                }
                keptBySubmesh[submesh] = kept;
            }
            if (totalArea <= 0f || roofArea / totalArea < MinRoofShare)
                return null;

            Mesh split = Object.Instantiate(source);
            split.name = source.name + " (roofs)";
            split.subMeshCount = source.subMeshCount + 1;
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
                split.SetTriangles(keptBySubmesh[submesh], submesh, false);
            split.SetTriangles(roofs, source.subMeshCount, false);
            split.RecalculateBounds();
            return split;
        }
    }
}
