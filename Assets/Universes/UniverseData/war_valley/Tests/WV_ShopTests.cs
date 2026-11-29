using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RyanAssets.Retention;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>Covers War Valley's shop: its catalog, the ability and standing-order tables, and the gold a round pays.</summary>
    public sealed class WV_ShopTests {
        static readonly ShopCatalog Catalog = WV_ShopCatalog.Catalog;

        [Test]
        public void Catalog_HasEveryAbilityOrderAndPaint() {
            foreach (WV_AbilityDefinition ability in WV_Abilities.All)
                Assert.That(Catalog.TryGet(ability.ShopId, out ShopItem item) && item.slot == WV_ShopCatalog.AbilitySlot, ability.ShopId);
            foreach (WV_PerkDefinition perk in WV_Perks.All)
                Assert.That(Catalog.TryGet(perk.ShopId, out ShopItem item) && item.slot == WV_ShopCatalog.PerkSlot, perk.ShopId);
            Assert.That(Catalog.TryGet(WV_ShopCatalog.DefaultPaint, out ShopItem standard) && standard.IsFree, Is.True);
            Assert.That(Catalog.InSlot(WV_ShopCatalog.PaintSlot).Count(), Is.GreaterThanOrEqualTo(10));
        }

        [Test]
        public void Abilities_GetStrongerAndFasterWithEveryRank() {
            foreach (WV_AbilityDefinition ability in WV_Abilities.All) {
                Assert.That(ability.Prices.Length, Is.EqualTo(3), ability.Title);
                Assert.That(ability.Cooldowns.Length, Is.EqualTo(3), ability.Title);
                Assert.That(ability.Power.Length, Is.EqualTo(3), ability.Title);
                Assert.That(ability.Radius.Length, Is.EqualTo(3), ability.Title);
                for (int rank = 1; rank < 3; rank++) {
                    Assert.That(ability.CooldownAt(rank + 1), Is.LessThan(ability.CooldownAt(rank)), ability.Title);
                    Assert.That(ability.PowerAt(rank + 1), Is.GreaterThan(ability.PowerAt(rank)), ability.Title);
                }
            }
        }

        [Test]
        public void StarterAbility_IsFreeAndWornByANewCommander() {
            var save = new ShopInventorySave();
            ShopRules.Repair(Catalog, save);
            WV_AbilityDefinition starter = WV_Abilities.All.Single(a => a.Starter);
            Assert.That(save.equipped, Does.Contain(starter.ShopId));
            Catalog.TryGet(starter.ShopId, out ShopItem item);
            Assert.That(ShopRules.RankOf(save, item), Is.EqualTo(1));
        }

        [Test]
        public void Orders_AddUpAtTheirRank() {
            var ranks = new Dictionary<string, int> { ["perk_ranks"] = 3, ["perk_drill"] = 1 };
            WV_CommanderModifiers bonus = WV_Perks.Sum(new[] { "perk_ranks", "perk_drill", "ability_airstrike" }, id => ranks.GetValueOrDefault(id));
            Assert.That(bonus.TroopHealthBonus, Is.EqualTo(0.18f).Within(1e-4f));
            Assert.That(bonus.TroopDamageBonus, Is.EqualTo(0.05f).Within(1e-4f));
            Assert.That(bonus.StructureHealthBonus, Is.EqualTo(0f));
        }

        [Test]
        public void Orders_DeepPocketsPaysStartingFundsByRank() {
            Assert.That(WV_Perks.StartingFunds(new[] { WV_Perks.DeepPockets }, _ => 2), Is.EqualTo(300));
            Assert.That(WV_Perks.StartingFunds(new[] { "perk_ranks" }, _ => 3), Is.EqualTo(0));
        }

        [Test]
        public void Paint_MapsItemsToRobotColours() {
            Assert.That(WV_ShopCatalog.PaintColor("paint_crimson"), Is.EqualTo(TeamColor.Red));
            Assert.That(WV_ShopCatalog.PaintColor(WV_ShopCatalog.DefaultPaint), Is.EqualTo(TeamColor.None));
            Assert.That(WV_ShopCatalog.PaintColor("ability_airstrike"), Is.EqualTo(TeamColor.None));
        }

        [Test]
        public void CommanderBonuses_KeepOrdersOverDoctrinePicks() {
            WV_CommanderBonuses.Clear();
            WV_CommanderBonuses.SetOrders(5, new WV_CommanderModifiers { TroopHealthBonus = 0.1f });
            WV_CommanderBonuses.Set(5, new WV_CommanderModifiers { TroopHealthBonus = 0.2f });
            Assert.That(WV_CommanderBonuses.For(5).TroopHealthBonus, Is.EqualTo(0.3f).Within(1e-4f));
            WV_CommanderBonuses.Clear();
            Assert.That(WV_CommanderBonuses.For(5).TroopHealthBonus, Is.EqualTo(0f));
        }

        [Test]
        public void Round_PaysGoldEnoughToBuyARank() {
            var outcome = new WV_RoundOutcome {
                Tier = WV_DifficultyTier.Recruit, Victory = true, WaveReached = 20, WaveCount = 20, Held = 20, WavesPresent = 20,
                Kills = 200, Stars = 3, LowestFlagFraction = 0.9f, Front = WV_Front.None
            };
            int gold = WV_RoundSummary.Build(outcome, new WV_CampaignRewards(), new WV_DifficultyTuning(), new WV_FrontTuning()).Sum(l => l.Gold);
            Assert.That(gold, Is.GreaterThanOrEqualTo(300), "a clean win should buy about one ability rank");

            outcome.Victory = false;
            outcome.Held = outcome.WavesPresent = 8;
            outcome.Stars = 0;
            int loss = WV_RoundSummary.Build(outcome, new WV_CampaignRewards(), new WV_DifficultyTuning(), new WV_FrontTuning()).Sum(l => l.Gold);
            Assert.That(loss, Is.GreaterThan(0), "even a lost round pays something");
        }
    }
}
