using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RyanAssets.Cameras.Tests {
    /// <summary>The death camera's placement against plain box colliders.</summary>
    public class DeathCameraPlacementTests {
        static readonly DeathCameraPlacement.Settings Settings = new() {
            pullBack = 5f, rise = 2.5f, clearance = 0.4f, maxPitch = 20f, roomyShare = 0.7f, blockers = Physics.DefaultRaycastLayers,
        };
        // The body stands at the origin facing +z, so "behind" is -z.
        static readonly Vector3 Body = new(0f, 1.5f, 0f);
        readonly List<GameObject> made = new();

        [TearDown]
        public void TearDown() {
            foreach (var go in made) Object.DestroyImmediate(go);
            made.Clear();
        }

        void Wall(Vector3 centre, Vector3 size) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = centre;
            go.transform.localScale = size;
            made.Add(go);
            Physics.SyncTransforms();
        }

        Vector3 Place(out Vector3 side) => DeathCameraPlacement.ClearSpotBehind(Body, Vector3.forward, Vector3.forward, null, Settings, out side);

        [Test]
        public void OpenGroundTakesTheFullPullBackStraightBehind() {
            Vector3 spot = Place(out Vector3 side);
            Assert.That(Vector3.Distance(spot, Body + Vector3.back * 5f + Vector3.up * 2.5f), Is.LessThan(1e-3f));
            Assert.That(Vector3.Dot(side, Vector3.back), Is.GreaterThan(0.999f));
        }

        [Test]
        public void AWallBehindStopsTheCameraShortOfIt() {
            Wall(new Vector3(0f, 2f, -2.5f), new Vector3(1f, 6f, 0.2f)); // narrow: the 45 degree sides pass it
            Vector3 straight = DeathCameraPlacement.ClearSpotAlong(Body, Vector3.back, null, Settings, out float share);
            Assert.That(share, Is.LessThan(0.7f));
            Assert.That(straight.z, Is.GreaterThan(-2.4f + Settings.clearance - 1e-3f), "stops before the wall's face");
            Vector3 spot = Place(out Vector3 side);
            Assert.That(Mathf.Abs(Vector3.SignedAngle(Vector3.back, side, Vector3.up)), Is.EqualTo(45f).Within(0.01f), "takes the nearest open side");
            Assert.That(spot.z, Is.LessThan(-2f));
        }

        [Test]
        public void ABoxOpenOnOneSideIsLeftThroughTheGap() {
            Wall(new Vector3(0f, 2f, -1.5f), new Vector3(6f, 6f, 0.2f));  // behind
            Wall(new Vector3(1.5f, 2f, 0f), new Vector3(0.2f, 6f, 6f));   // right
            Wall(new Vector3(-1.5f, 2f, 0f), new Vector3(0.2f, 6f, 6f));  // left
            Place(out Vector3 side);
            Assert.That(Vector3.Dot(side, Vector3.forward), Is.GreaterThan(0.999f), "only the front is open");
        }

        [Test]
        public void ABoxedInBodyGetsTheRoomiestSide() {
            Wall(new Vector3(0f, 2f, -1f), new Vector3(8f, 8f, 0.2f));
            Wall(new Vector3(0f, 2f, 3f), new Vector3(8f, 8f, 0.2f));
            Wall(new Vector3(1f, 2f, 0f), new Vector3(0.2f, 8f, 8f));
            Wall(new Vector3(-1f, 2f, 0f), new Vector3(0.2f, 8f, 8f));
            Wall(new Vector3(0f, 6f, 0f), new Vector3(8f, 0.2f, 8f));
            Vector3 spot = Place(out Vector3 side);
            Assert.That(Vector3.Dot(side, Vector3.forward), Is.GreaterThan(0.999f), "the front wall is farthest");
            Assert.That(spot.z, Is.InRange(0f, 3f));
        }

        [Test]
        public void ABodyOnTheFloorIsLiftedClearOfIt() {
            Wall(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 1f, 20f)); // floor top at y = 0
            var settings = Settings;
            settings.minHeight = 2.5f;
            Vector3 lifted = DeathCameraPlacement.Lifted(new Vector3(0f, 0.1f, 0f), null, settings);
            Assert.That(lifted.y, Is.EqualTo(2.5f).Within(1e-3f));
            Vector3 standing = DeathCameraPlacement.Lifted(new Vector3(0f, 4f, 0f), null, settings);
            Assert.That(standing.y, Is.EqualTo(4f).Within(1e-3f), "a body already high enough stays put");
            Vector3 sunk = DeathCameraPlacement.Lifted(new Vector3(0f, -0.3f, 0f), null, settings);
            Assert.That(sunk.y, Is.EqualTo(2.5f).Within(1e-3f), "an anchor sunk into the floor is lifted out of it");
        }

        [Test]
        public void TheViewNeverTipsDownPastMaxPitchOrUp() {
            float pitchDown = DeathCameraPlacement.ViewOver(new Vector3(0f, 30f, -1f), Vector3.zero, Vector3.forward, 20f).eulerAngles.x;
            Assert.That(pitchDown, Is.EqualTo(20f).Within(0.01f));
            float pitchUp = DeathCameraPlacement.ViewOver(new Vector3(0f, -5f, -5f), Vector3.zero, Vector3.forward, 20f).eulerAngles.x;
            Assert.That(Mathf.DeltaAngle(0f, pitchUp), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void StraightAboveTheTargetFacesTheFallback() {
            Quaternion view = DeathCameraPlacement.ViewOver(new Vector3(0f, 10f, 0f), Vector3.zero, Vector3.right, 20f);
            Vector3 flat = Vector3.ProjectOnPlane(view * Vector3.forward, Vector3.up).normalized;
            Assert.That(Vector3.Dot(flat, Vector3.right), Is.GreaterThan(0.999f));
        }

        [Test]
        public void ASpotRightOverTheBodyIsCramped() {
            Assert.IsTrue(DeathCameraPlacement.IsCramped(Vector3.zero, new Vector3(0.5f, 6f, 0.5f), 1.5f));
        }

        [Test]
        public void HeightAloneDoesNotMakeASpotRoomy() {
            Assert.IsTrue(DeathCameraPlacement.IsCramped(Vector3.zero, new Vector3(0f, 40f, 1f), 1.5f));
            Assert.IsFalse(DeathCameraPlacement.IsCramped(Vector3.zero, new Vector3(0f, 2f, 5f), 1.5f));
        }

        [Test]
        public void TheViewTipsDownToABodyOnTheFloorUpToTheLimit() {
            Vector3 spot = new(0f, 5f, -5f);
            float pitch = DeathCameraPlacement.ViewOver(spot, Vector3.zero, Vector3.forward, 55f).eulerAngles.x;
            Assert.AreEqual(45f, pitch, 0.01f);
            pitch = DeathCameraPlacement.ViewOver(spot, Vector3.zero, Vector3.forward, 20f).eulerAngles.x;
            Assert.AreEqual(20f, pitch, 0.01f);
        }

        static DeathCameraPlacement.Follow Step(Vector3 previous, Vector3 now, float deltaTime = 1f / 60f, bool revived = false, bool outOfFrame = false) =>
            DeathCameraPlacement.NextFollow(Vector3.zero, previous, now, deltaTime, revived, outOfFrame, followRange: 8f, teleportSpeed: 120f, settleSpeed: 2f);

        [Test]
        public void ABodyAtRestOutOfFrameIsPlacedAgainEvenInRange() {
            Vector3 near = new(1f, 0f, 0f);
            Assert.AreEqual(DeathCameraPlacement.Follow.Replace, Step(near, near, outOfFrame: true));
            // Still sliding: wait for it to stop first.
            Assert.AreEqual(DeathCameraPlacement.Follow.Turn, Step(near, near + new Vector3(0.1f, 0f, 0f), outOfFrame: true));
        }

        [Test]
        public void PitchToMeasuresHowFarTheViewTipsDown() {
            Assert.AreEqual(45f, DeathCameraPlacement.PitchTo(new Vector3(0f, 5f, -5f), Vector3.zero), 0.01f);
            Assert.AreEqual(-45f, DeathCameraPlacement.PitchTo(new Vector3(0f, -5f, -5f), Vector3.zero), 0.01f);
        }

        [Test]
        public void ABodyInRangeIsOnlyTurnedTowards() =>
            Assert.AreEqual(DeathCameraPlacement.Follow.Turn, Step(new Vector3(3f, 0f, 0f), new Vector3(3.01f, 0f, 0f)));

        [Test]
        public void AFallingBodyOutOfRangeWaitsUntilItLands() {
            // 20 m/s down: still falling, so no cut yet.
            Assert.AreEqual(DeathCameraPlacement.Follow.Turn, Step(new Vector3(0f, -12f, 0f), new Vector3(0f, -12.33f, 0f)));
            // At rest 12 m away: placed again, once.
            Assert.AreEqual(DeathCameraPlacement.Follow.Replace, Step(new Vector3(0f, -20f, 0f), new Vector3(0f, -20f, 0f)));
        }

        [Test]
        public void ARespawnTeleportStopsFollowingEvenNearby() {
            // A 6 m jump in one frame is a respawn beside the base, not a slide, though it is still inside the follow range.
            Assert.AreEqual(DeathCameraPlacement.Follow.Stop, Step(Vector3.zero, new Vector3(6f, 0f, 0f)));
            Assert.AreEqual(DeathCameraPlacement.Follow.Stop, Step(Vector3.zero, new Vector3(40f, 0f, 0f)));
        }

        [Test]
        public void ARespawnOnAHitchStopsFollowingOnceTheCharacterIsAlive() {
            // 12 m in a 0.2 s hitch reads as a 60 m/s fall, and the next frame the body is still and out of range...
            Assert.AreNotEqual(DeathCameraPlacement.Follow.Stop, Step(Vector3.zero, new Vector3(12f, 0f, 0f), 0.2f));
            // ...but it is alive, so the camera does not cut to the respawned body.
            Assert.AreEqual(DeathCameraPlacement.Follow.Stop, Step(new Vector3(12f, 0f, 0f), new Vector3(12f, 0f, 0f), revived: true));
        }

        [Test]
        public void ASlowFrameIsNotMistakenForATeleport() =>
            // 3 m in a 0.1 s hitch is 30 m/s: a fast fall, not a respawn.
            Assert.AreNotEqual(DeathCameraPlacement.Follow.Stop, Step(Vector3.zero, new Vector3(0f, -3f, 0f), 0.1f));
    }
}
