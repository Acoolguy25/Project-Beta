#if !UNITY_SERVER
using NUnit.Framework;
using Universes.UniverseData.capture_the_flag.Client;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>Who clears the lens from how far: enemies only when the camera is inside them, teammates sooner, bodies in the death view.</summary>
    public sealed class CTF_NearCameraHiderTests {
        const float Near = 0.1f, Teammate = 1f, Body = 3f;

        static float For(bool dead, bool teammate, bool viewerDead) =>
            CTF_NearCameraHider.HideDistanceFor(dead, teammate, viewerDead, Near, Teammate, Body);

        [Test]
        public void ALivingEnemyStaysDrawnUntilTheCameraIsInIt() => Assert.AreEqual(Near, For(false, false, false));

        [Test]
        public void ALivingTeammateClearsTheLensSooner() => Assert.AreEqual(Teammate, For(false, true, false));

        [Test]
        public void ABodyYouJustDroppedKeepsFallingInView() {
            Assert.AreEqual(Near, For(true, false, false));
            Assert.AreEqual(Near, For(true, true, false));
        }

        [Test]
        public void BodiesClearTheDeathView() {
            Assert.AreEqual(Body, For(true, false, true));
            Assert.AreEqual(Body, For(true, true, true));
        }
    }
}
#endif
