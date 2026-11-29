using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.capture_the_flag.Tests {
    /// <summary>The jump pads' aim and the overcharge power-up's damage.</summary>
    public sealed class CTF_PadsAndOverchargeTests {
        const float Gravity = 15f;

        /// <summary>Flies a launch with plain ballistics until it comes down to the landing height; returns where it lands and the highest point.</summary>
        static (Vector3 landing, float peak) Fly(Vector3 from, Vector3 velocity, float landingY, float damping = 0f, float delay = 0f) {
            const float step = 0.001f;
            Vector3 p = from, v = velocity;
            float peak = p.y, t = 0f;
            for (int i = 0; i < 20000; i++) {
                t += step;
                v.y -= Gravity * step;
                if (t > delay) {
                    float keep = Mathf.Exp(-damping * step);
                    v.x *= keep;
                    v.z *= keep;
                }
                p += v * step;
                peak = Mathf.Max(peak, p.y);
                if (v.y < 0f && p.y <= landingY) return (p, peak);
            }
            Assert.Fail("the launch never came down");
            return default;
        }

        [Test]
        public void LaunchLandsOnTheRaisedSpotAndPeaksAsAsked() {
            Vector3 from = new(-30f, 0f, 45f), to = new(-30f, 4f, 53f);
            Vector3 v = CTF_Rules.LaunchVelocity(from, to, 3f, Gravity);
            var (landing, peak) = Fly(from, v, to.y);
            Assert.That(Vector3.Distance(landing, to), Is.LessThan(0.1f), "lands on the catwalk spot");
            Assert.That(peak, Is.EqualTo(7f).Within(0.05f), "peaks 3 m above the higher end");
        }

        [Test]
        public void LaunchAllowsForMomentumFadingInTheAir() {
            Vector3 from = new(-54f, 0f, -56f), to = new(-65f, 4f, -57f);
            Vector3 v = CTF_Rules.LaunchVelocity(from, to, 3f, Gravity, 0.6f, 0.2f);
            Assert.That(Vector3.Distance(Fly(from, v, to.y, 0.6f, 0.2f).landing, to), Is.LessThan(0.15f), "the faded flight still reaches the bunker roof");
            Assert.That(CTF_Rules.CoastDistance(2f, 0f, 0f), Is.EqualTo(2f));
            Assert.That(CTF_Rules.CoastDistance(0.1f, 5f, 0.2f), Is.EqualTo(0.1f).Within(1e-5f), "inside the delay nothing fades");
        }

        [Test]
        public void BridgeHopClearsTheRail() {
            // As the arena aims it: rail top 8 m up at z = -4.7, the robot about 1.2 m wide either side of its centre.
            Vector3 from = new(0f, 0f, -10.5f), to = new(0f, 5f, -1.5f);
            Vector3 v = CTF_Rules.LaunchVelocity(from, to, 6f, Gravity, 0.6f, 0.2f);
            const float step = 0.001f;
            Vector3 p = from;
            float t = 0f, heightAtRail = float.NaN;
            while (p.z < -4.7f + 1.2f && t < 5f) {
                t += step;
                v.y -= Gravity * step;
                if (t > 0.2f) v.z *= Mathf.Exp(-0.6f * step);
                p += v * step;
                if (float.IsNaN(heightAtRail) && p.z >= -4.7f - 1.2f) heightAtRail = p.y;
            }
            Assert.That(heightAtRail, Is.GreaterThan(9f), "a metre over the rail");
            Assert.That(p.y, Is.GreaterThan(8f), "still over the rail when past it");
        }

        [Test]
        public void StraightUpLaunchHasNoSideways() {
            Vector3 v = CTF_Rules.LaunchVelocity(Vector3.zero, Vector3.zero, 5f, Gravity);
            Assert.That(new Vector2(v.x, v.z).magnitude, Is.LessThan(1e-4f));
            Assert.That(v.y, Is.EqualTo(Mathf.Sqrt(2f * Gravity * 5f)).Within(1e-3f));
        }

        [Test]
        public void OverchargeRaisesDamageWithoutRoundingItAway() {
            Assert.That(CTF_Rules.OverchargedDamage(100, 1.5f), Is.EqualTo(150), "sidearm: one hit and a graze, not one-shot (200 health)");
            Assert.That(CTF_Rules.OverchargedDamage(9, 1.5f), Is.EqualTo(14), "scattergun pellets round up");
            Assert.That(CTF_Rules.OverchargedDamage(1, 1.1f), Is.EqualTo(2), "a tiny boost still counts");
            Assert.That(CTF_Rules.OverchargedDamage(40, 0.5f), Is.EqualTo(40), "never a penalty");
            Assert.That(CTF_Rules.OverchargedDamage(0, 2f), Is.EqualTo(2), "a broken gun still deals damage");
        }

        [Test]
        public void OverchargedSidearmStaysATwoHitKill() {
            int damage = CTF_Loadouts.Get(CTF_Weapon.Sidearm).stats.damage;
            Assert.That(CTF_Rules.OverchargedDamage(damage, 1.5f), Is.LessThan(200));
        }

        [Test]
        public void OverchargeNeverTurnsAGunIntoAOneShot() {
            foreach (CTF_Weapon weapon in System.Enum.GetValues(typeof(CTF_Weapon))) {
                int damage = CTF_Loadouts.Get(weapon).stats.damage;
                int boosted = CTF_Rules.OverchargedDamage(damage, 1.5f, 199);
                Assert.That(boosted, Is.GreaterThanOrEqualTo(damage), $"{weapon}: never a penalty");
                if (damage < 200) Assert.That(boosted, Is.LessThan(200), $"{weapon}: still needs two hits");
            }
            Assert.That(CTF_Rules.OverchargedDamage(150, 1.5f, 199), Is.EqualTo(199), "the Marksman is capped one short of a kill");
            Assert.That(CTF_Rules.OverchargedDamage(250, 1.5f, 199), Is.EqualTo(250), "a gun past the cap keeps its own damage");
        }
    }
}
