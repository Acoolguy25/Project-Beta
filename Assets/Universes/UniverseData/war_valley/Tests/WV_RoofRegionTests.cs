using NUnit.Framework;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>The roof split that lets a building's roofs carry its commander's colour.</summary>
    public sealed class WV_RoofRegionTests {
        static Mesh Cube() {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh mesh = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(cube);
            return mesh;
        }

        [Test]
        public void Cube_PutsOnlyItsTopFaceInTheRoofSubmesh() {
            Mesh cube = Cube();
            Assert.That(WV_RoofRegion.TrySplit(cube, Vector3.up, out Mesh split), Is.True);
            int roof = WV_RoofRegion.RoofSubmesh(split);
            Assert.That(roof, Is.EqualTo(cube.subMeshCount));
            int[] roofTriangles = split.GetTriangles(roof);
            Assert.That(roofTriangles.Length, Is.EqualTo(6), "one quad: two triangles");
            foreach (int index in roofTriangles)
                Assert.That(split.vertices[index].y, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(split.GetTriangles(0).Length + roofTriangles.Length, Is.EqualTo(cube.triangles.Length),
                "every face is kept exactly once");
        }

        [Test]
        public void TiltedModel_FindsTheFaceThatLooksUpInTheWorld() {
            // A model imported lying on its side: the world's up is the mesh's +z.
            Assert.That(WV_RoofRegion.TrySplit(Cube(), Vector3.forward, out Mesh split), Is.True);
            foreach (int index in split.GetTriangles(WV_RoofRegion.RoofSubmesh(split)))
                Assert.That(split.vertices[index].z, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void MeshWithoutRoofs_IsLeftAlone() {
            // A single wall quad standing upright has nothing facing the sky.
            var wall = new Mesh {
                vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0) },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
            Assert.That(WV_RoofRegion.TrySplit(wall, Vector3.up, out _), Is.False);
        }
    }
}
