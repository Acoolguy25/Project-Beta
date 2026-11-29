using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>
    /// The authored harbour as the game will use it: the ferry sits in the lake on every mark it sails to, and everything
    /// an investigator works on the boat or in the chapel can be reached from NavMesh, after the hull's mirror.
    /// </summary>
    public sealed class CH_SceneTests {
        const string ScenePath = "Assets/Universes/UniverseData/classic_horror/Scenes/classic_horror_start.unity";
        Scene scene;
        bool opened;
        CH_Map map;

        [OneTimeSetUp] public void Open() {
            scene = SceneManager.GetSceneByPath(ScenePath);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            Physics.SyncTransforms();
            map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CH_Map>(true)).Single();
        }

        [OneTimeTearDown] public void Close() {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        IEnumerable<Transform> Named(string prefix) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith(prefix));

        [Test] public void TheFerrySitsInTheLakeMooredAndOnEveryDepartureMark() {
            Transform ferry = Named("Ferry").Single(t => t.name == "Ferry");
            float surface = Named("WaterPlane").Single().GetComponent<Renderer>().bounds.max.y;
            Bounds hull = ferry.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Assert.Less(hull.min.y, surface - 0.5f, "The hull sits down in the lake, not on it.");
            Assert.AreEqual(surface + CH_Ferry.Freeboard, Floorboards(ferry, hull), 0.05f, "The floorboards stay just above the water: the lake never shows inside the boat.");
            Transform[] marks = Named("Departure: ").Where(t => t.name.EndsWith(" ferry")).ToArray();
            Assert.GreaterOrEqual(marks.Length, 2, "The sail-away has its ferry marks.");
            foreach (Transform mark in marks)
                Assert.AreEqual(ferry.position.y, mark.position.y, 0.01f, $"{mark.name} would lift or sink the boat.");
        }

        /// <summary>The floorboards along the hull's middle, measured along the boat's own length (it may lie across the map's axes).</summary>
        float Floorboards(Transform ferry, Bounds hull) {
            Transform centre = Named("Hull centre").Single();
            MeshFilter detail = ferry.GetComponentsInChildren<MeshFilter>().OrderByDescending(f => f.sharedMesh.vertexCount).First();
            Vector3 extents = detail.sharedMesh.bounds.extents;
            float length = 0f;
            for (int axis = 0; axis < 3; axis++) {
                Vector3 local = Vector3.zero;
                local[axis] = extents[axis];
                length += 2f * Mathf.Abs(Vector3.Dot(detail.transform.TransformVector(local), centre.forward));
            }
            return CH_Ferry.Floorboards(ferry.gameObject, centre.position, centre.forward, length, hull);
        }

        [Test] public void EveryBoatSlotAndStationCanBeReachedFromNavMesh() {
            var points = new List<(string name, Vector3 point)>();
            for (int i = 0; i < map.boatSlots.Length; i++) points.Add((map.boatSlots[i].name, map.boatSlots[i].position + Vector3.up * CH_Night.ReachLiftAboard));
            foreach (Transform grave in map.graves) points.Add((grave.name, grave.position + Vector3.up * CH_Night.ReachLiftAshore));
            points.Add((map.engineStation.name, CH_Night.StationReachPoint(CH_PuzzleKind.Engine, map.engineStation.position)));
            points.Add((map.bellLockStation.name, CH_Night.StationReachPoint(CH_PuzzleKind.BellLock, map.bellLockStation.position)));
            var failures = new List<string>();
            foreach (var (name, point) in points) {
                float reach = CH_Reach.Interaction;
                if (!NavMesh.SamplePosition(point, out NavMeshHit stand, reach + CH_Reach.Slack, NavMesh.AllAreas))
                    failures.Add($"{name}: no NavMesh within reach");
                else if (!CH_Reach.Reaches(stand.position + Vector3.up * CH_Reach.EyeHeight, point, reach))
                    failures.Add($"{name}: blocked from the nearest NavMesh at {stand.position:F1}");
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
