using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RyanAssets.Cameras.Tests {
    /// <summary>Where the results shot sits on its circle.</summary>
    public class ShowcaseCameraTests {
        readonly List<GameObject> made = new();

        [TearDown]
        public void CleanUp() {
            for (int i = made.Count - 1; i >= 0; i--)
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            made.Clear();
        }

        Camera LiveCamera(string name = "Live") {
            var go = new GameObject(name) { tag = "MainCamera" };
            made.Add(go);
            return go.AddComponent<Camera>();
        }

        static void Message(ShowcaseCamera showcase, string name) =>
            typeof(ShowcaseCamera).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(showcase, null);

        ShowcaseCamera Showcase() {
            var go = new GameObject("Showcase");
            made.Add(go);
            return go.AddComponent<ShowcaseCamera>();
        }

        [Test]
        public void ShowMutesTheLiveCameraAndTakesItsTag() {
            Camera live = LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            Assert.IsTrue(showcase.Showing);
            Assert.IsFalse(live.enabled);
            Assert.AreSame(showcase.Shot, Camera.main, "billboards and confetti follow Camera.main");
        }

        [Test]
        public void HideHandsTheViewAndTagBack() {
            Camera live = LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            showcase.Hide();
            Assert.IsFalse(showcase.Showing);
            Assert.IsTrue(live.enabled);
        }

        [Test]
        public void DisablingTheComponentRestoresAndEnablingShowsAgain() {
            Camera live = LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            // EditMode does not send OnDisable/OnEnable to a plain MonoBehaviour: send them as Unity would.
            Message(showcase, "OnDisable");
            Assert.IsTrue(live.enabled);
            Message(showcase, "OnEnable");
            Assert.IsFalse(live.enabled);
            Assert.AreSame(showcase.Shot, Camera.main);
        }

        [Test]
        public void ASecondShowKeepsOneShotAndRestoresOnHide() {
            Camera live = LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            showcase.Show(Vector3.one, Vector3.right);
            showcase.Hide();
            Assert.IsTrue(live.enabled);
            Assert.AreEqual("MainCamera", live.tag);
        }

        [Test]
        public void ShowingWithNoLiveCameraStillWorks() {
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            Assert.IsTrue(showcase.Showing);
            showcase.Hide();
            Assert.IsFalse(showcase.Showing);
        }

        [Test]
        public void TheHeadingFollowsTheFlattenedDirection() {
            Assert.AreEqual(0f, ShowcaseCamera.HeadingOf(new Vector3(0f, 9f, 3f)), 1e-3f);
            Assert.AreEqual(90f, ShowcaseCamera.HeadingOf(new Vector3(2f, -4f, 0f)), 1e-3f);
            Assert.AreEqual(180f, Mathf.Abs(ShowcaseCamera.HeadingOf(Vector3.back)), 1e-3f);
        }

        [Test]
        public void AVerticalOrZeroDirectionStartsAtHeadingZero() {
            Assert.AreEqual(0f, ShowcaseCamera.HeadingOf(Vector3.up));
            Assert.AreEqual(0f, ShowcaseCamera.HeadingOf(Vector3.zero));
        }

        [Test]
        public void TheOrbitSpotIsOutAlongTheHeadingAndUp() {
            Vector3 focus = new(10f, 1f, -4f);
            Vector3 spot = ShowcaseCamera.OrbitSpot(focus, 90f, 20f, 12f);
            Assert.AreEqual(30f, spot.x, 1e-3f);
            Assert.AreEqual(13f, spot.y, 1e-3f);
            Assert.AreEqual(-4f, spot.z, 1e-3f);
        }

        [Test]
        public void TheOrbitKeepsItsDistanceAtEveryHeading() {
            for (float heading = 0f; heading < 360f; heading += 37f) {
                Vector3 flat = ShowcaseCamera.OrbitSpot(Vector3.zero, heading, 16f, 5f);
                flat.y = 0f;
                Assert.AreEqual(16f, flat.magnitude, 1e-3f);
            }
        }

        [Test]
        public void ACameraThatTurnsOnMidResultIsMutedToo() {
            LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            Camera respawned = LiveCamera("Respawned");
            Message(showcase, "LateUpdate");
            Assert.IsFalse(respawned.enabled);
            showcase.Hide();
            Assert.IsTrue(respawned.enabled);
            Assert.AreEqual("MainCamera", respawned.tag);
        }

        [Test]
        public void AMutedCameraDestroyedBeforeHideIsSkipped() {
            Camera live = LiveCamera();
            ShowcaseCamera showcase = Showcase();
            showcase.Show(Vector3.zero, Vector3.forward);
            Object.DestroyImmediate(live.gameObject);
            Assert.DoesNotThrow(showcase.Hide);
            Assert.AreEqual("Untagged", showcase.Shot.tag, "the shot gives the tag back");
        }

        [Test]
        public void AWallBetweenPullsTheShotInInFrontOfIt() {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            made.Add(wall);
            wall.transform.position = new Vector3(0f, 0f, 10f);
            wall.transform.localScale = new Vector3(20f, 20f, 1f);
            Physics.SyncTransforms();
            Vector3 spot = ShowcaseCamera.PulledIn(Vector3.zero, new Vector3(0f, 0f, 20f), 2f, 0.5f, Physics.DefaultRaycastLayers);
            Assert.Less(spot.z, 9.5f);
            Assert.Greater(spot.z, 8f);
        }

        [Test]
        public void AClearLineOrABlockerAtTheFocusLeavesTheSpot() {
            Vector3 wanted = new(0f, 0f, 20f);
            Assert.AreEqual(wanted, ShowcaseCamera.PulledIn(Vector3.zero, wanted, 2f, 0.5f, Physics.DefaultRaycastLayers));
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            made.Add(stand);
            Physics.SyncTransforms();
            Assert.AreEqual(wanted, ShowcaseCamera.PulledIn(Vector3.zero, wanted, 2f, 0.5f, Physics.DefaultRaycastLayers), "the stand being filmed is ignored");
        }
    }
}
