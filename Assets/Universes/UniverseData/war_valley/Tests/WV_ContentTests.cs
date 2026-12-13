using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>Covers the December content: Demolition waves and sappers, the new abilities and the new standing orders.</summary>
    public sealed class WV_ContentTests {
        static WV_WaveTuning RotationOnly() => new WV_WaveTuning { SurgeEvery = 0, BossEvery = 0, WaveCount = 100 };

        [Test]
        public void Demolition_NeverComesBeforeItsFirstWave_AndThenRotatesIn() {
            WV_WaveTuning tuning = RotationOnly();
            bool seen = false;
            for (int wave = 1; wave <= 40; wave++) {
                WV_WaveTheme theme = WV_WavePlan.GetTheme(wave, tuning);
                if (wave < WV_Sappers.FirstWave)
                    Assert.That(theme, Is.Not.EqualTo(WV_WaveTheme.Demolition), $"wave {wave}");
                seen |= theme == WV_WaveTheme.Demolition;
            }
            Assert.That(seen, Is.True, "Demolition never rotated in by wave 40");
        }

        [Test]
        public void DemolitionWaves_ArmHalfTheirRunners_AndOtherWavesNone() {
            WV_WaveTuning tuning = RotationOnly();
            for (int wave = 1; wave <= 40; wave++) {
                WV_Wave built = WV_WavePlan.Build(wave, tuning);
                int runners = 0;
                foreach (WV_WaveGroup group in built.Groups) {
                    if (group.Kind == WV_Sappers.BodyKind)
                        runners += group.Count;
                }
                if (built.Theme == WV_WaveTheme.Demolition) {
                    Assert.That(runners, Is.GreaterThan(0), $"wave {wave} has no runners to arm");
                    Assert.That(built.SapperCount, Is.EqualTo(WV_Sappers.CountFor(runners)), $"wave {wave}");
                } else {
                    Assert.That(built.SapperCount, Is.Zero, $"wave {wave}");
                }
            }
        }

        [Test]
        public void SapperBlast_FallsOffTowardsTheRim() {
            Assert.That(WV_Sappers.DamageAt(100f, 0f), Is.EqualTo(100f).Within(1e-3f));
            Assert.That(WV_Sappers.DamageAt(100f, WV_Sappers.BlastRadius), Is.EqualTo(100f * WV_Sappers.EdgeShare).Within(1e-3f));
            Assert.That(WV_Sappers.CountFor(1), Is.EqualTo(1));
            Assert.That(WV_Sappers.CountFor(5), Is.EqualTo(3));
            Assert.That(WV_Sappers.CountFor(0), Is.Zero);
        }

        [Test]
        public void Barrage_ShellsLandInsideTheCircle_AndEverySalvoSomewhereNew() {
            Vector3 centre = new(750f, 50f, 750f);
            const float radius = 24f;
            var points = new HashSet<Vector2Int>();
            for (int salvo = 0; salvo < WV_Abilities.BarrageSalvos; salvo++) {
                Vector3[] shells = WV_Abilities.BarrageShells(centre, radius, salvo);
                Assert.That(shells.Length, Is.EqualTo(WV_Abilities.BarrageShellsPerSalvo));
                foreach (Vector3 shell in shells) {
                    Vector3 offset = shell - centre;
                    Assert.That(offset.y, Is.EqualTo(0f).Within(1e-3f));
                    Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.LessThanOrEqualTo(radius));
                    points.Add(Vector2Int.RoundToInt(new Vector2(offset.x, offset.z)));
                }
            }
            Assert.That(points.Count, Is.EqualTo(WV_Abilities.BarrageSalvos * WV_Abilities.BarrageShellsPerSalvo));
        }

        [Test]
        public void NewAbilities_QuoteTheirRankOneNumbers() {
            WV_AbilityDefinition barrage = WV_Abilities.Get(WV_AbilityId.Barrage);
            StringAssert.Contains($"{WV_Abilities.BarrageSalvos * WV_Abilities.BarrageShellsPerSalvo} shells", barrage.Description);
            StringAssert.Contains($"{barrage.RadiusAt(1):0} m", barrage.Description);

            WV_AbilityDefinition reinforce = WV_Abilities.Get(WV_AbilityId.Reinforcements);
            StringAssert.Contains($"{reinforce.PowerAt(1):0} free {WV_TroopCatalog.Get(WV_Abilities.ReinforcementKind).DisplayName}", reinforce.Description);

            WV_AbilityDefinition shock = WV_Abilities.Get(WV_AbilityId.ShockWave);
            StringAssert.Contains($"{shock.PowerAt(1):0} s", shock.Description);
            StringAssert.Contains($"{shock.RadiusAt(1):0} m", shock.Description);
        }

        [Test]
        public void NewOrders_AddTheirBonusesAtRank() {
            var ranks = new Dictionary<string, int> {
                ["perk_scavengers"] = 2, ["perk_medics"] = 1, ["perk_gunners"] = 3, ["perk_plating"] = 1, ["perk_prospectors"] = 2,
            };
            WV_CommanderModifiers bonus = WV_Perks.Sum(ranks.Keys, id => ranks.GetValueOrDefault(id));
            Assert.That(bonus.FundsPerKill, Is.EqualTo(8));
            Assert.That(bonus.TroopRegenPerSecond, Is.EqualTo(0.01f).Within(1e-4f));
            Assert.That(bonus.TurretDamageBonus, Is.EqualTo(0.24f).Within(1e-4f));
            Assert.That(bonus.VehicleHealthBonus, Is.EqualTo(0.08f).Within(1e-4f));
            Assert.That(bonus.IncomeBonus, Is.EqualTo(0.12f).Within(1e-4f));
        }

        [Test]
        public void ShopIds_AreUnique() {
            var ids = new HashSet<string>();
            foreach (WV_AbilityDefinition ability in WV_Abilities.All)
                Assert.That(ids.Add(ability.ShopId), Is.True, ability.ShopId);
            foreach (WV_PerkDefinition perk in WV_Perks.All)
                Assert.That(ids.Add(perk.ShopId), Is.True, perk.ShopId);
        }
    }
}
