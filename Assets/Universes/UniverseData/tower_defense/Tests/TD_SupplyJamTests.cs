using NUnit.Framework;
using UnityEngine;

namespace Universes.UniverseData.tower_defense.Tests {
    /// <summary>The 2026-12 content round: Supply Depots, Jammers, Napalm and the new shop perks and skins.</summary>
    public class TD_SupplyJamTests {
        [SetUp]
        public void Meadow() => TD_Rules.UseMap(TD_MapId.Meadow);

        /// <summary>A sim with no wave running (no spawns), cash to spare.</summary>
        static TD_Simulation Sim() => new() { Cash = 100000 };

        /// <summary>The cell nearest the road at <paramref name="distance"/> along it (a cell a Jammer there reaches).</summary>
        static int CellBeside(float distance) => TD_Rules.NearestCell(TD_Rules.LaneTrack.Evaluate(distance));

        /// <summary>The cell furthest from <paramref name="point"/> (no Jammer near it reaches).</summary>
        static int CellFarFrom(Vector3 point) {
            int best = 0;
            for (int i = 1; i < TD_Rules.Slots.Length; i++)
                if ((TD_Rules.Slots[i] - point).sqrMagnitude > (TD_Rules.Slots[best] - point).sqrMagnitude) best = i;
            return best;
        }

        /// <summary>Holds an enemy where it is without stunning it (a stunned Jammer would jam nothing).</summary>
        static void Park(TD_SimEnemy e) {
            e.slowUntil = 1e6f;
            e.slowFactor = 0f;
        }

        // ---------------------------------------------------------------- Supply Depot

        [Test]
        public void ADepotNeverFiresAndPaysMoreEveryLevel() {
            var depot = TD_Rules.Tower(TD_TowerKind.Depot);
            Assert.IsFalse(depot.Fires);
            for (int k = 0; k < TD_Rules.Towers.Length; k++)
                if ((TD_TowerKind)k != TD_TowerKind.Depot) Assert.IsTrue(TD_Rules.Towers[k].Fires, ((TD_TowerKind)k).ToString());
            for (int level = 1; level < TD_Rules.MaxLevel; level++)
                Assert.Greater(TD_Rules.Income(TD_TowerKind.Depot, level + 1), TD_Rules.Income(TD_TowerKind.Depot, level));
            Assert.Greater(TD_Elites.Income(TD_TowerKind.Depot, 3, TD_TowerPath.First), TD_Rules.Income(TD_TowerKind.Depot, 3), "Trade Hub pays more");
            Assert.AreEqual(0, TD_Rules.Income(TD_TowerKind.Gunner, 3), "guns earn nothing");

            var sim = Sim();
            int slot = CellBeside(60f);
            Assert.AreEqual(TD_BuildResult.Built, sim.Build(slot, TD_TowerKind.Depot, 1, TD_TowerPerks.None, out _));
            sim.AddEnemy(TD_EnemyKind.Scout, 60f, 1f);
            sim.Tick(1f);
            Assert.AreEqual(0, sim.Events.shots.Count, "a depot has no gun");

            int before = sim.Cash;
            Assert.AreEqual(TD_Rules.Income(TD_TowerKind.Depot, 1), sim.PayIncome());
            Assert.AreEqual(before + TD_Rules.Income(TD_TowerKind.Depot, 1), sim.Cash);
        }

        [Test]
        public void ACommandPostBoostsGunsInReachWithoutStacking() {
            var sim = Sim();
            int gun = CellBeside(60f);
            Assert.AreEqual(0f, sim.AuraBonus(gun));
            sim.Build(gun, TD_TowerKind.Gunner, 1, TD_TowerPerks.None, out _);
            // Two Command Posts next to the gun: the aura is the best of them, not the sum.
            int placed = 0;
            for (int i = 0; i < TD_Rules.Slots.Length && placed < 2; i++) {
                if (i == gun || (TD_Rules.Slots[i] - TD_Rules.Slots[gun]).magnitude > TD_Rules.CellSize * 1.6f) continue;
                sim.Build(i, TD_TowerKind.Depot, 1, TD_TowerPerks.None, out _);
                sim.Build(i, TD_TowerKind.Depot, 1, TD_TowerPerks.None, out _);
                sim.Build(i, TD_TowerKind.Depot, 1, TD_TowerPerks.None, out _);
                Assert.AreEqual(TD_BuildResult.Specialised, sim.Specialise(i, TD_TowerPath.Second, TD_TowerPerks.None, out _));
                placed++;
            }
            Assert.AreEqual(2, placed);
            Assert.AreEqual(TD_Elites.Get(TD_TowerKind.Depot, TD_TowerPath.Second).auraDamage, sim.AuraBonus(gun), 1e-4f);
            Assert.AreEqual(0f, sim.AuraBonus(CellFarFrom(TD_Rules.Slots[gun])), "out of reach");
        }

        // ---------------------------------------------------------------- Jammer

        [Test]
        public void AJammerSilencesNearbyTowersUntilItIsStunnedOrGone() {
            Assert.IsTrue(TD_Rules.Jams(TD_EnemyKind.Jammer));
            Assert.Greater(TD_Rules.Range(TD_TowerKind.Sniper, 1), TD_Rules.Enemy(TD_EnemyKind.Jammer).jam, "Snipers outrange it");
            Assert.Greater(TD_Rules.FirstWave(TD_EnemyKind.Jammer), 1);

            var sim = Sim();
            const float at = 60f;
            int near = CellBeside(at);
            int far = CellFarFrom(TD_Rules.LaneTrack.Evaluate(at));
            sim.Build(near, TD_TowerKind.Gunner, 1, TD_TowerPerks.None, out _);
            sim.Build(far, TD_TowerKind.Gunner, 1, TD_TowerPerks.None, out _);
            var jammer = sim.AddEnemy(TD_EnemyKind.Jammer, at, 1f);
            Assert.IsTrue(sim.Jammed(near));
            Assert.IsFalse(sim.Jammed(far));

            float health = jammer.health;
            Park(jammer); // it stays beside the gun
            sim.Tick(0.5f);
            Assert.AreEqual(health, jammer.health, "the jammed gun beside it held its fire");

            sim.Emp(-1);
            Assert.IsFalse(sim.Jammed(near), "a stunned Jammer jams nothing");
            sim.Tick(0.5f);
            Assert.Less(jammer.health, health, "the gun fires once the Jammer is stunned");
        }

        // ---------------------------------------------------------------- Napalm

        [Test]
        public void NapalmBurnsGroundEnemiesOnTheLastStretchOnly() {
            var sim = Sim();
            Vector2 stretch = TD_Abilities.NapalmStretch();
            Assert.Greater(stretch.y, stretch.x);
            var burning = sim.AddEnemy(TD_EnemyKind.Tank, (stretch.x + stretch.y) * 0.5f, 1f);
            var early = sim.AddEnemy(TD_EnemyKind.Tank, 10f, 1f);
            var flyer = sim.AddEnemy(TD_EnemyKind.Chopper, (stretch.x + stretch.y) * 0.5f, 1f);
            float tank = burning.health, chopper = flyer.health;
            sim.Napalm(-1, 50f, 2f);
            Assert.IsTrue(sim.Burning);
            sim.Tick(0.2f);
            Assert.Less(burning.health, tank, "armour does not stop fire");
            Assert.AreEqual(tank, early.health, "far up the road");
            Assert.AreEqual(chopper, flyer.health, "flyers are above it");
            sim.Tick(2f);
            Assert.IsFalse(sim.Burning, "it burns out");
            for (int rank = 1; rank < 3; rank++) {
                Assert.Greater(TD_Abilities.NapalmDps(5, TD_Difficulty.Normal, rank + 1), TD_Abilities.NapalmDps(5, TD_Difficulty.Normal, rank));
                Assert.Greater(TD_Abilities.NapalmSeconds(rank + 1), TD_Abilities.NapalmSeconds(rank));
            }
        }

        // ---------------------------------------------------------------- shop

        [Test]
        public void LongBarrelsReachFurtherAndBountyHunterPaysMore() {
            var sim = Sim();
            float range = TD_Rules.Range(TD_TowerKind.Gunner, 1);
            // An enemy just outside a plain Gunner's reach but inside a Long Barrels III one.
            int slot = CellBeside(60f);
            var perks = TD_TowerPerks.None;
            perks.rangeBonus = TD_Shop.LongBarrelsBonus(3);
            sim.Build(slot, TD_TowerKind.Gunner, 1, perks, out _);
            float target = -1f;
            for (float d = 0f; d < TD_Rules.LaneTrack.Length; d += 0.25f) {
                float away = Vector3.Distance(TD_Rules.LaneTrack.Evaluate(d), TD_Rules.Slots[slot]);
                if (away > range * 1.03f && away < range * (1f + perks.rangeBonus) * 0.98f) { target = d; break; }
            }
            Assert.GreaterOrEqual(target, 0f, "a test spot exists");
            var e = sim.AddEnemy(TD_EnemyKind.Scout, target, 1f);
            Park(e);
            sim.Tick(0.3f);
            Assert.Greater(sim.Events.shots.Count, 0, "Long Barrels reach it");

            var bounty = Sim();
            var hunter = TD_TowerPerks.None;
            hunter.bountyBonus = TD_Shop.BountyBonus(3);
            bounty.Build(slot, TD_TowerKind.Sniper, 3, hunter, out _);
            var scout = bounty.AddEnemy(TD_EnemyKind.Scout, 60f, 0.1f);
            Park(scout);
            int before = bounty.Cash;
            bounty.Tick(2f);
            Assert.AreEqual(Mathf.RoundToInt(TD_Rules.KillReward(TD_EnemyKind.Scout, TD_Difficulty.Normal) * (1f + hunter.bountyBonus)), bounty.Cash - before);
        }

        [Test]
        public void PrismCyclesAndTheOtherSkinsHoldStill() {
            int prism = TD_Shop.SkinIndex(TD_Shop.PrismSkin);
            Assert.Greater(prism, 0);
            Assert.AreNotEqual(TD_Shop.SkinColor(prism, 0f), TD_Shop.SkinColor(prism, 1f));
            Assert.AreEqual(TD_Shop.SkinColor(1, 0f), TD_Shop.SkinColor(1, 3f));
            Assert.AreEqual(Color.clear, TD_Shop.SkinColor(0, 0f));
            foreach (var id in new[] { TD_Abilities.NapalmItem, TD_Shop.LongBarrelsItem, TD_Shop.BountyItem, TD_Shop.PrismSkin })
                Assert.IsTrue(TD_Shop.Catalog.TryGet(id, out _), id);
        }
    }
}
