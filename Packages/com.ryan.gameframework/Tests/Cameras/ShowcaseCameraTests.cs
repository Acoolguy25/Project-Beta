using NUnit.Framework;
using UnityEngine;

namespace RyanAssets.Cameras.Tests {
    /// <summary>Where the results shot sits on its circle.</summary>
    public class ShowcaseCameraTests {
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
    }
}
