using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>Where the results camera looks: the winners' stand from the field side, or mid-field on a draw.</summary>
    public class CTF_ResultsShotTests {
        static readonly Vector3 Red = new(-80f, 0f, 0f), Blue = new(80f, 0f, 0f);

        [Test]
        public void RedWinsFilmsTheRedStandFromTheField() {
            CTF_MapMath.ResultsShot(Red, Blue, 3, 1, out Vector3 focus, out Vector3 from);
            Assert.AreEqual(Red, focus);
            Assert.Greater(from.x, 0f, "the camera starts on the field side, towards Blue");
        }

        [Test]
        public void BlueWinsFilmsTheBlueStandFromTheField() {
            CTF_MapMath.ResultsShot(Red, Blue, 0, 3, out Vector3 focus, out Vector3 from);
            Assert.AreEqual(Blue, focus);
            Assert.Less(from.x, 0f);
        }

        [Test]
        public void ADrawFilmsMidFieldSideOn() {
            CTF_MapMath.ResultsShot(Red, Blue, 2, 2, out Vector3 focus, out Vector3 from);
            Assert.AreEqual(Vector3.zero, focus);
            Assert.AreEqual(0f, Vector3.Dot(from, Blue - Red), 1e-3f, "square to the line between the stands");
            Assert.Greater(from.magnitude, 0f);
        }

        [Test]
        public void AFlagFacesAcrossTheFieldSoItsClothShowsBroadside() {
            Quaternion red = CTF_MapMath.FacingField(Red, Blue + Vector3.up * 3f);
            Assert.Greater(Vector3.Dot(red * Vector3.forward, Vector3.right), 0.999f, "flat, towards Blue");
            Assert.AreEqual(0f, Vector3.Dot(red * Vector3.right, Blue - Red), 1e-3f, "the cloth (local x) runs square to the field");
            Assert.AreEqual(Quaternion.identity, CTF_MapMath.FacingField(Red, Red));
        }

        [Test]
        public void EqualStandsOnADrawStillGiveAShot() {
            CTF_MapMath.ResultsShot(Red, Red, 1, 1, out Vector3 focus, out Vector3 from);
            Assert.AreEqual(Red, focus);
            Assert.AreEqual(Vector3.zero, from, "no direction: the camera starts at heading 0");
        }
    }
}
