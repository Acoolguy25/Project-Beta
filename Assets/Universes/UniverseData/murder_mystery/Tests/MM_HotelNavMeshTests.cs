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
    }
}
