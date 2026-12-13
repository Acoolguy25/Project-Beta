using System;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>Adds a perk's <paramref name="amount"/> to <paramref name="modifiers"/>.</summary>
    public delegate void PerkApply(ref WV_CommanderModifiers modifiers, float amount);

    /// <summary>
    /// A standing order a commander equips before the round: a small, permanent bonus that stacks with
    /// the doctrines they pick during it. Rank N (1 to 3) is bought separately in the shop.
    /// </summary>
    public sealed class WV_PerkDefinition {
        public string ShopId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Icon { get; set; }
        public Color Tint { get; set; }
        public int[] Prices { get; set; }
        /// <summary>
        /// Bonus per rank: a share (0.1 = 10%), funds for <see cref="WV_Perks.DeepPockets"/>, funds per kill
        /// for Scavengers, or share of health regained per second for Field Medics.
        /// </summary>
        public float[] Amount { get; set; }
        /// <summary>Adds this perk at <paramref name="rank"/> to <paramref name="modifiers"/>.</summary>
        public PerkApply Apply { get; set; }

        public float AmountAt(int rank) => rank <= 0 ? 0f : Amount[Mathf.Clamp(rank, 1, Amount.Length) - 1];
    }

    /// <summary>The standing orders, the same on server and client.</summary>
    public static class WV_Perks {
        public const string DeepPockets = "perk_pockets";

        public static readonly WV_PerkDefinition[] All = {
            new() {
                ShopId = DeepPockets, Title = "Deep Pockets", Icon = "coins", Description = "More starting funds",
                Tint = new Color(0.95f, 0.75f, 0.25f), Prices = new[] { 200, 400, 700 }, Amount = new[] { 150f, 300f, 450f },
                Apply = (ref WV_CommanderModifiers _, float _) => { },
            },
            new() {
                ShopId = "perk_ranks", Title = "Hardened Ranks", Icon = "templar_shield", Description = "Tougher troops",
                Tint = new Color(0.35f, 0.6f, 0.95f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.06f, 0.12f, 0.18f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.TroopHealthBonus += amount,
            },
            new() {
                ShopId = "perk_drill", Title = "Sharp Drills", Icon = "crossed_swords", Description = "Harder-hitting troops",
                Tint = new Color(0.9f, 0.35f, 0.25f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.05f, 0.1f, 0.15f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.TroopDamageBonus += amount,
            },
            new() {
                ShopId = "perk_builders", Title = "Quick Builders", Icon = "barracks", Description = "Faster construction",
                Tint = new Color(0.3f, 0.75f, 0.45f), Prices = new[] { 200, 400, 650 }, Amount = new[] { 0.1f, 0.2f, 0.3f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.ConstructionSpeedBonus += amount,
            },
            new() {
                ShopId = "perk_fortify", Title = "Fortify", Icon = "castle", Description = "Sturdier buildings",
                Tint = new Color(0.6f, 0.55f, 0.85f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.08f, 0.16f, 0.24f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.StructureHealthBonus += amount,
            },
            new() {
                ShopId = "perk_bounty", Title = "War Bounty", Icon = "star_medal", Description = "Bigger wave bounties",
                Tint = new Color(0.95f, 0.6f, 0.2f), Prices = new[] { 300, 600, 900 }, Amount = new[] { 0.05f, 0.1f, 0.15f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.BountyBonus += amount,
            },
            new() {
                ShopId = "perk_recruiters", Title = "Recruiters", Icon = "meeple_army", Description = "Faster training",
                Tint = new Color(0.4f, 0.8f, 0.85f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.08f, 0.16f, 0.24f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.ProductionSpeedBonus += amount,
            },
            new() {
                ShopId = "perk_scavengers", Title = "Scavengers", Icon = "knapsack", Description = "Funds per enemy felled",
                Tint = new Color(0.75f, 0.6f, 0.35f), Prices = new[] { 300, 600, 950 }, Amount = new[] { 4f, 8f, 12f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.FundsPerKill += Mathf.RoundToInt(amount),
            },
            new() {
                ShopId = "perk_medics", Title = "Combat Medics", Icon = "health_capsule", Description = "Troops heal over time",
                Tint = new Color(0.4f, 0.85f, 0.55f), Prices = new[] { 300, 600, 950 }, Amount = new[] { 0.01f, 0.02f, 0.03f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.TroopRegenPerSecond += amount,
            },
            new() {
                ShopId = "perk_gunners", Title = "Gun Crews", Icon = "marksman_rifle", Description = "Harder-hitting towers",
                Tint = new Color(0.85f, 0.45f, 0.4f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.08f, 0.16f, 0.24f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.TurretDamageBonus += amount,
            },
            new() {
                ShopId = "perk_plating", Title = "Armor Plating", Icon = "battle_tank", Description = "Tougher vehicles",
                Tint = new Color(0.55f, 0.6f, 0.7f), Prices = new[] { 250, 500, 800 }, Amount = new[] { 0.08f, 0.16f, 0.24f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.VehicleHealthBonus += amount,
            },
            new() {
                ShopId = "perk_prospectors", Title = "Prospectors", Icon = "mountains", Description = "Mines pay more",
                Tint = new Color(0.9f, 0.8f, 0.4f), Prices = new[] { 300, 600, 950 }, Amount = new[] { 0.06f, 0.12f, 0.18f },
                Apply = (ref WV_CommanderModifiers m, float amount) => m.IncomeBonus += amount,
            },
        };

        /// <summary>
        /// The bonuses of <paramref name="equipped"/> (item ids) with <paramref name="rankOf"/> giving the
        /// rank held in each; unknown ids are skipped.
        /// </summary>
        public static WV_CommanderModifiers Sum(System.Collections.Generic.IEnumerable<string> equipped, Func<string, int> rankOf) {
            var total = default(WV_CommanderModifiers);
            foreach (string id in equipped) {
                foreach (WV_PerkDefinition perk in All) {
                    if (perk.ShopId != id) continue;
                    int rank = rankOf(id);
                    if (rank > 0) perk.Apply(ref total, perk.AmountAt(rank));
                }
            }
            return total;
        }

        /// <summary>Extra starting funds from Deep Pockets, 0 when it is not equipped.</summary>
        public static long StartingFunds(System.Collections.Generic.IEnumerable<string> equipped, Func<string, int> rankOf) {
            foreach (string id in equipped)
                if (id == DeepPockets) return (long)All[0].AmountAt(rankOf(id));
            return 0L;
        }
    }
}
