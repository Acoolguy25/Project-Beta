using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Universes.UniverseData.murder_mystery.Tests {
    /// <summary>
    /// The hotel's baked NavMesh (map_hotel/NavMesh-Hotel.asset) must only cover floors: an island on the roof,
    /// a car or a counter puts NPCs, coins and spawns where nobody can reach them.
    /// </summary>
    public class MM_HotelNavMeshTests {
        const string NavMeshPath = "Assets/Universes/UniverseData/murder_mystery/map_hotel/NavMesh-Hotel.asset";
        /// <summary>Nothing walkable stands higher than this above the ground (plan metres): the pool rim and every top are not walkable.</summary>
        const float HighestFloor = 0.5f;
        /// <summary>
        /// NavMesh triangles at least this big (square plan metres) must all be reachable from each other. Smaller
        /// slivers beside furniture may be cut off without anyone noticing, so they are not checked.
        /// </summary>
        const float CheckedTriangleArea = 1.5f;
        /// <summary>At most this many areas are path-checked (spread evenly over the list), to keep the test quick.</summary>
        const int MaxCheckedAreas = 120;
        /// <summary>How many cut-off areas the failure message lists.</summary>
        const int ReportedAreas = 8;

        [Test]
        public void TheHotelNavMeshOnlyCoversTheFloors() {
            NavMeshData data = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            Assert.That(data, Is.Not.Null, $"{NavMeshPath} is missing: run Ryan > Murder Mystery > Build Hotel.");
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            try {
                Bounds hotel = data.sourceBounds;
                Vector3 centre = data.position + data.rotation * hotel.center;
                hotel = new Bounds(centre, hotel.size + Vector3.one);
                float ground = data.position.y;
                float highest = float.NegativeInfinity;
                foreach (Vector3 vertex in NavMesh.CalculateTriangulation().vertices)
                    if (hotel.Contains(vertex))
                        highest = Mathf.Max(highest, vertex.y - ground);
                Assert.That(highest, Is.GreaterThan(float.NegativeInfinity), "The hotel's NavMesh has no triangles.");
                Assert.That(highest / MM_Maps.HotelPlanScale, Is.LessThan(HighestFloor), "Walkable NavMesh above the floors (a roof, wall or furniture top).");
            } finally {
                instance.Remove();
            }
        }

        [Test]
        public void EveryPartOfTheHotelIsReachable() {
            NavMeshData data = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            Assert.That(data, Is.Not.Null, $"{NavMeshPath} is missing: run Ryan > Murder Mystery > Build Hotel.");
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            try {
                // Only the hotel's own triangles: an open scene can hold other maps' NavMeshes too.
                Bounds hotel = data.sourceBounds;
                hotel = new Bounds(data.position + data.rotation * hotel.center, hotel.size + Vector3.one);
                NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
                float minArea = CheckedTriangleArea * MM_Maps.HotelPlanScale * MM_Maps.HotelPlanScale;
                var centres = new System.Collections.Generic.List<Vector3>();
                float largest = 0f;
                Vector3 start = default;
                for (int i = 0; i < mesh.indices.Length; i += 3) {
                    Vector3 a = mesh.vertices[mesh.indices[i]], b = mesh.vertices[mesh.indices[i + 1]], c = mesh.vertices[mesh.indices[i + 2]];
                    float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                    if (area < minArea)
                        continue;
                    Vector3 centre = (a + b + c) / 3f;
                    if (!hotel.Contains(centre))
                        continue;
                    centres.Add(centre);
                    if (area > largest) {
                        largest = area;
                        start = centre;
                    }
                }
                Assert.That(centres, Is.Not.Empty, "The hotel's NavMesh has no triangles to check.");

                var path = new NavMeshPath();
                int cutOff = 0;
                var cut = new System.Collections.Generic.List<string>();
                int step = Mathf.Max(1, centres.Count / MaxCheckedAreas);
                for (int i = 0; i < centres.Count; i += step) {
                    Vector3 centre = centres[i];
                    if (NavMesh.CalculatePath(start, centre, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                        continue;
                    cutOff++;
                    if (cut.Count < ReportedAreas)
                        cut.Add(((centre - data.position) / MM_Maps.HotelPlanScale).ToString("F1"));
                }
                Assert.That(cutOff, Is.Zero, $"{cutOff} of {(centres.Count + step - 1) / step} floor areas cannot be reached from the rest (at plan {string.Join(", ", cut)}).");
            } finally {
                instance.Remove();
            }
        }
    }
}
