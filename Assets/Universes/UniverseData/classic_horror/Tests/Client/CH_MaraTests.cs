using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Universes.UniverseData.classic_horror.Client;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>
    /// Mara at the helm in every shot that puts her there: her right hand closes round the tiller extension's grip (each
    /// fingertip ends on its surface), and she looks ahead without her neck rising out of her collar.
    /// </summary>
    public sealed class CH_MaraTests {
        const string ScenePath = "Assets/Universes/UniverseData/classic_horror/Scenes/classic_horror_start.unity";
        /// <summary>How far off the tiller's surface a fingertip may end (metres): about a finger's thickness.</summary>
        const float FingertipSlack = 0.02f;

        Scene scene;
        bool opened;
        CH_Map map;
        CH_Puppet mara;

        [OneTimeSetUp] public void Open() {
            scene = SceneManager.GetSceneByPath(ScenePath);
            opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CH_Map>(true)).Single();
            mara = Object.Instantiate(map.maraActorPrefab).GetComponent<CH_Puppet>();
            mara.Initialise(); // Awake does not run on an edit-mode instance
        }

        [OneTimeTearDown] public void Close() {
            if (mara != null) Object.DestroyImmediate(mara.gameObject);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        static float Radius(CH_Puppet puppet) => (float)typeof(CH_Puppet)
            .GetField("gripRadius", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(puppet);

        /// <summary>Every shot with Mara at the helm, posed on its first frame.</summary>
        System.Collections.Generic.IEnumerable<(string name, CH_CutsceneSet.Shot shot)> HelmShots() {
            foreach (CH_CutsceneSet.Scene cutscene in map.cutscenes.scenes)
                for (int i = 0; i < cutscene.shots.Length; i++)
                    if (cutscene.shots[i].maraPose == CH_CutsceneSet.ActorPose.Helm) yield return ($"{cutscene.phase} shot {i + 1}", cutscene.shots[i]);
        }

        void PoseAt(CH_CutsceneSet.Shot shot) {
            mara.Animate(shot.maraMark, shot.maraTarget, shot.maraPose, 0f);
            mara.animator.Rebind();
            mara.animator.Update(0f);
            mara.Pose();
        }

        [Test] public void HerFingersCloseRoundTheTiller() {
            Assert.IsNotEmpty(HelmShots().ToArray(), "Some shot puts Mara at the helm.");
            Transform[] tips = mara.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == CH_Puppet.FingerTip && t.parent.parent.name.StartsWith(nameof(HumanBodyBones.RightHand) + CH_Puppet.FingerKnuckle)).ToArray();
            Assert.AreEqual(4, tips.Length, "Her right hand has four fingers.");
            float radius = Radius(mara);
            foreach (var (name, shot) in HelmShots()) {
                PoseAt(shot);
                Vector3 grip = shot.maraTarget.position, axis = shot.maraTarget.forward, over = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                foreach (Transform tip in tips) {
                    Vector3 offset = Vector3.ProjectOnPlane(tip.position - grip, axis);
                    Assert.LessOrEqual(offset.magnitude, radius + FingertipSlack, $"{name}: {tip.parent.parent.name} ends {offset.magnitude:0.000} m from the tiller's middle (radius {radius:0.000}).");
                    Assert.Less(Vector3.Dot(offset, over), 0f, $"{name}: {tip.parent.parent.name} should curl round the grip, past its middle.");
                }
                Transform hand = mara.animator.GetBoneTransform(HumanBodyBones.RightHand);
                Assert.Greater(Vector3.Dot(hand.position - grip, over), 0f, $"{name}: her wrist is on top of the grip, the palm resting on it.");
            }
        }

        [Test] public void HerNeckStaysInHerCollar() {
            foreach (var (name, shot) in HelmShots()) {
                PoseAt(shot);
                Transform chest = mara.animator.GetBoneTransform(HumanBodyBones.Chest) ?? mara.animator.GetBoneTransform(HumanBodyBones.Spine);
                Transform neck = mara.animator.GetBoneTransform(HumanBodyBones.Neck), head = mara.animator.GetBoneTransform(HumanBodyBones.Head);
                float bend = Vector3.Angle(head.position - neck.position, neck.position - chest.position);
                Assert.Less(bend, NeckBend, $"{name}: her neck bends {bend:0} degrees off the line of her chest, out of her collar.");
            }
        }

        /// <summary>How far (degrees) the neck may bend away from the line of her chest before it shows as a stalk above the collar.</summary>
        const float NeckBend = 25f;
    }
}
