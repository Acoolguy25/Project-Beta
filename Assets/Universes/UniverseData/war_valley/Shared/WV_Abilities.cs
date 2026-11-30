using System;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>The commander abilities a player can buy; the value is sent on the wire.</summary>
    public enum WV_AbilityId : byte {
        AirStrike = 0,
        FieldRepair = 1,
        RallyCry = 2,
        SupplyDrop = 3,
    }

    /// <summary>
    /// One commander ability and what each of its ranks does. Rank N (1 to 3) is bought separately in
    /// the shop; every table below has one entry per rank.
    /// </summary>
    public sealed class WV_AbilityDefinition {
        public WV_AbilityId Id { get; set; }
        public string ShopId { get; set; }
        public string Title { get; set; }
        /// <summary>Shop line with rank 1's numbers; later ranks are stronger and recharge faster.</summary>
        public string Description { get; set; }
        public string Icon { get; set; }
        public Color Tint { get; set; }
        /// <summary>A free rank 1 that every new commander starts out wearing.</summary>
        public bool Starter { get; set; }
        /// <summary>True when the player picks a point on the ground; false when it fires at once.</summary>
        public bool Targeted { get; set; }
        /// <summary>Gold price of each rank.</summary>
        public int[] Prices { get; set; }
        /// <summary>Seconds before it can be used again, per rank.</summary>
        public float[] Cooldowns { get; set; }
        /// <summary>Strength per rank: damage per bomb, share of health restored, or funds paid.</summary>
        public float[] Power { get; set; }
        /// <summary>Radius in metres per rank; 0 for abilities with no area.</summary>
        public float[] Radius { get; set; }

        public int Clamp(int rank) => Mathf.Clamp(rank, 1, Prices.Length) - 1;
        public float CooldownAt(int rank) => Cooldowns[Clamp(rank)];
        public float PowerAt(int rank) => Power[Clamp(rank)];
        public float RadiusAt(int rank) => Radius[Clamp(rank)];
    }

    /// <summary>The ability table, the same on server and client.</summary>
    public static class WV_Abilities {
        /// <summary>Seconds between the call and the bombs landing.</summary>
        public const float AirStrikeDelay = 1.6f;
        /// <summary>Bombs in one air strike, spread over its radius.</summary>
        public const int AirStrikeBombs = 7;

        public static readonly WV_AbilityDefinition[] All = {
            new() {
                Id = WV_AbilityId.AirStrike, ShopId = "ability_airstrike", Title = "Air Strike", Icon = "jet_fighter",
                Description = "7 bombs on a 16 m circle you pick", Tint = new Color(0.9f, 0.35f, 0.25f), Targeted = true,
                Prices = new[] { 300, 600, 1000 }, Cooldowns = new[] { 80f, 68f, 56f },
                Power = new[] { 320f, 480f, 700f }, Radius = new[] { 16f, 20f, 24f },
            },
            new() {
                Id = WV_AbilityId.FieldRepair, ShopId = "ability_repair", Title = "Field Repair", Icon = "castle",
                Description = "Repairs 35% to buildings in range", Tint = new Color(0.3f, 0.75f, 0.45f), Targeted = true,
                Prices = new[] { 250, 500, 900 }, Cooldowns = new[] { 60f, 50f, 40f },
                Power = new[] { 0.35f, 0.5f, 0.7f }, Radius = new[] { 36f, 44f, 54f },
            },
            new() {
                Id = WV_AbilityId.RallyCry, Starter = true, ShopId = "ability_rally", Title = "Rally Cry", Icon = "rally_troops",
                Description = "Heals every troop by 40%", Tint = new Color(0.95f, 0.75f, 0.25f), Targeted = false,
                Prices = new[] { 0, 400, 800 }, Cooldowns = new[] { 70f, 58f, 46f },
                Power = new[] { 0.4f, 0.65f, 1f }, Radius = new[] { 0f, 0f, 0f },
            },
            new() {
                Id = WV_AbilityId.SupplyDrop, ShopId = "ability_supply", Title = "Supply Drop", Icon = "coins",
                Description = "Drops $300 of funds at once", Tint = new Color(0.35f, 0.6f, 0.95f), Targeted = false,
                Prices = new[] { 300, 600, 1000 }, Cooldowns = new[] { 110f, 95f, 80f },
                Power = new[] { 300f, 500f, 800f }, Radius = new[] { 0f, 0f, 0f },
            },
        };

        public static WV_AbilityDefinition Get(WV_AbilityId id) {
            foreach (WV_AbilityDefinition ability in All)
                if (ability.Id == id) return ability;
            throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown ability.");
        }

        public static bool TryGetByShopId(string shopId, out WV_AbilityDefinition ability) {
            foreach (WV_AbilityDefinition candidate in All) {
                if (candidate.ShopId != shopId) continue;
                ability = candidate;
                return true;
            }
            ability = null;
            return false;
        }
    }
}
