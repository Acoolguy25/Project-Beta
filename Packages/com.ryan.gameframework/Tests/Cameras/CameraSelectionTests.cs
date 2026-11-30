using NUnit.Framework;
using RyanAssets.Shared.Declarations;

namespace RyanAssets.Cameras.Tests {
    /// <summary>Which camera mode the controller picks (indices follow GameCameraType).</summary>
    public class CameraSelectionTests {
        const int Spectate = (int) GameCameraType.SpectateCamera;
        const int ThirdPerson = (int) GameCameraType.ThirdPersonCamera;
        const int Death = (int) GameCameraType.DeathCamera;
        const int FirstPerson = (int) GameCameraType.FirstPersonCamera;
        const int Unlocked = -1;

        static bool[] Available(params int[] modes) {
            var available = new bool[FirstPerson + 1];
            foreach (int mode in modes) available[mode] = true;
            return available;
        }

        [Test]
        public void TheHighestAvailableModeWinsWhileAlive() {
            Assert.AreEqual(FirstPerson, CameraSelection.Best(Available(Spectate, ThirdPerson, FirstPerson), Unlocked, false));
        }

        [Test]
        public void DeathCameraBeatsFirstPersonWhileDead() {
            Assert.AreEqual(Death, CameraSelection.Best(Available(Death, FirstPerson), Unlocked, true));
        }

        [Test]
        public void FirstPersonComesBackOnRevive() {
            Assert.AreEqual(FirstPerson, CameraSelection.Best(Available(ThirdPerson, FirstPerson), Unlocked, false));
        }

        [Test]
        public void BodyModesAloneLeaveNothingWhileDead() {
            Assert.AreEqual(CameraSelection.None, CameraSelection.Best(Available(ThirdPerson, FirstPerson), Unlocked, true));
        }

        [Test]
        public void ALockWinsEvenWhileDead() {
            Assert.AreEqual(FirstPerson, CameraSelection.Best(Available(Death, FirstPerson), FirstPerson, true));
        }

        [Test]
        public void AnOutOfRangeLockIsIgnored() {
            Assert.AreEqual(Death, CameraSelection.Best(Available(Death, FirstPerson), 99, true));
        }

        [Test]
        public void TheFallbackBelowSkipsBodyModesWhileDead() {
            Assert.AreEqual(Spectate, CameraSelection.Below(Available(Spectate, ThirdPerson), Death, true));
            Assert.AreEqual(ThirdPerson, CameraSelection.Below(Available(Spectate, ThirdPerson), Death, false));
        }

        [Test]
        public void ARemovedCharacterLeavesSpectate() {
            // On removal the controller turns the body modes off and spectate on.
            Assert.AreEqual(Spectate, CameraSelection.Best(Available(Spectate), Unlocked, false));
            Assert.AreEqual(Spectate, CameraSelection.Best(Available(Spectate, FirstPerson), Unlocked, true));
        }
    }
}
