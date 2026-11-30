#if !UNITY_SERVER
using NUnit.Framework;
using Universes.UniverseData.capture_the_flag.Client;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>The waypoint screen rules: the box round the screen centre the killer's skull keeps out of, and the arrow's turn.</summary>
    public sealed class CTF_WaypointsTests {
        static readonly Vector2 Screen = new(1600f, 800f);
        static readonly Vector2 Zone = new(0.3f, 0.7f);

        [Test]
        public void TheCentreIsInsideTheZone() =>
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(800f, 400f), Screen, Zone), Is.True);

        [Test]
        public void TheZoneEndsAtItsShareOfTheScreen() {
            // 0.3 of 1600 wide is 560..1040; 0.7 of 800 high is 120..680.
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(1030f, 400f), Screen, Zone), Is.True);
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(1050f, 400f), Screen, Zone), Is.False);
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(800f, 690f), Screen, Zone), Is.False);
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(800f, 110f), Screen, Zone), Is.False);
        }

        [Test]
        public void TheArrowTurnsFromUpTowardsTheDirection() {
            Assert.AreEqual(0f, CTF_Waypoints.ArrowDegrees(Vector2.up), 0.01f);
            // A marker pushed to the left edge points right, back in at the target.
            Assert.AreEqual(-90f, CTF_Waypoints.ArrowDegrees(Vector2.right), 0.01f);
            Assert.AreEqual(90f, CTF_Waypoints.ArrowDegrees(Vector2.left), 0.01f);
            Assert.AreEqual(-135f, CTF_Waypoints.ArrowDegrees(new Vector2(1f, -1f)), 0.01f);
        }

        [Test]
        public void AZeroZoneHoldsNothing() {
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(800f, 400f), Screen, Vector2.zero), Is.False);
            Assert.That(CTF_Waypoints.InCentreZone(new Vector2(800f, 400f), Screen, new Vector2(0.3f, 0f)), Is.False);
        }
    }
}
#endif
