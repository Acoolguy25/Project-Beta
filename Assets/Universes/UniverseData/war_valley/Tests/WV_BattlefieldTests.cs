using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>
    /// The maps in the start scene, read from the scene itself: every map is wired, they are far
    /// apart, and on each one the waves can walk from every entrance to the flag.
    /// </summary>
    public sealed class WV_BattlefieldTests {
        const string ScenePath = "Assets/Universes/UniverseData/war_valley/war_valley_start.unity";
        /// <summary>How far off a point the navmesh may lie and still count as under it.</summary>
        const float SampleRadius = 30f;

        static List<WV_Battlefield> OpenBattlefields() {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var found = new List<WV_Battlefield>();
            foreach (GameObject root in scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<WV_Battlefield>(true));
            return found;
        }

        [Test]
        public void EveryMap_IsInTheScene_Once() {
            List<WV_Battlefield> maps = OpenBattlefields();
            var ids = new HashSet<WV_BattlefieldId>();
            foreach (WV_Battlefield map in maps)
                Assert.That(ids.Add(map.Id), Is.True, $"{map.Id} appears twice");
            foreach (WV_BattlefieldId id in System.Enum.GetValues(typeof(WV_BattlefieldId)))
                Assert.That(ids, Does.Contain(id), $"{id} has no map in the start scene");
        }

        [Test]
        public void Maps_SitFarApart_SoNoneCanSeeOrReachAnother() {
            List<WV_Battlefield> maps = OpenBattlefields();
            for (int i = 0; i < maps.Count; i++)
            for (int j = i + 1; j < maps.Count; j++) {
                float apart = Vector3.Distance(maps[i].FlagPosition, maps[j].FlagPosition);
                Assert.That(apart, Is.GreaterThan(6000f), $"{maps[i].Id} and {maps[j].Id}");
            }
        }

        [Test]
        public void EveryEntrance_IsOnTheMapsEdge_AndApart() {
            foreach (WV_Battlefield map in OpenBattlefields()) {
                Rect area = map.GetComponent<WV_PlayArea>().MapArea;
                var seen = new HashSet<Vector3>();
                for (int i = 0; i < WV_WavePlan.ApproachCount; i++) {
                    Vector3 entrance = map.GetEntrance((WV_Approach)i);
                    string label = $"{map.Id} {(WV_Approach)i}";
                    Assert.That(seen.Add(entrance), Is.True, label);
                    Assert.That(area.Contains(new Vector2(entrance.x, entrance.z)), Is.True, $"{label} is off its map");
                    Assert.That(Vector3.Distance(entrance, map.FlagPosition), Is.GreaterThan(600f), label);
                }
            }
        }

        [Test]
        public void Waves_CanWalkFromEveryEntrance_ToTheFlag() {
            foreach (WV_Battlefield map in OpenBattlefields()) {
                Assert.That(NavMesh.SamplePosition(map.FlagPosition, out NavMeshHit flag, SampleRadius, NavMesh.AllAreas),
                    Is.True, $"{map.Id}: no navmesh at the flag");
                for (int i = 0; i < WV_WavePlan.ApproachCount; i++) {
                    string label = $"{map.Id} {(WV_Approach)i}";
                    Assert.That(NavMesh.SamplePosition(map.GetEntrance((WV_Approach)i), out NavMeshHit start, SampleRadius, NavMesh.AllAreas),
                        Is.True, $"{label}: no navmesh at the entrance");
                    var path = new NavMeshPath();
                    Assert.That(NavMesh.CalculatePath(start.position, flag.position, NavMesh.AllAreas, path), Is.True, label);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), label);
                }
            }
        }
    }
}
