using System;
using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders {
    /// <summary>
    /// A commander perk: a lasting edge for your team for the whole match, unlocked by Dot Invaders level
    /// and equipped from the perk panel. Its numbers live here, so the server, the panel and the tests
    /// all read the same table.
    /// </summary>
    public sealed class DI_PerkDefinition {
        /// <summary>Stable id: saved in the player's loadout and used as the unlock id.</summary>
        public readonly string Id;
        public readonly string Title;
        public readonly string Description;
        /// <summary>Theme icon name.</summary>
        public readonly string Icon;
        /// <summary>Level a level-unlocked perk comes with; 0 for a shop perk.</summary>
        public readonly int UnlockLevel;
        /// <summary>Gold a shop perk costs; 0 for a perk the player's level unlocks.</summary>
        public readonly int Price;
        public readonly DI_PerkEffects Effects;

        public bool IsShopPerk => Price > 0;

        public DI_PerkDefinition(string id, string title, string description, string icon, int unlockLevel, DI_PerkEffects effects, int price = 0) {
            Id = id;
            Title = title;
            Description = description;
            Icon = icon;
            UnlockLevel = unlockLevel;
            Effects = effects;
            Price = price;
        }

        public override string ToString() => Id;
    }

    /// <summary>What a team's equipped perks do, combined. <see cref="None"/> changes nothing.</summary>
    public struct DI_PerkEffects {
        /// <summary>Extra troops in the home base at the start.</summary>
        public int startTroops;
        /// <summary>Troop move speed multiplier.</summary>
        public float moveSpeed;
        /// <summary>Training speed multiplier of every base.</summary>
        public float production;
        /// <summary>Attackers needed per defender in your bases (a fortress multiplies on top).</summary>
        public float defence;
        /// <summary>Damage your troops deal to a garrison they land on.</summary>
        public float siege;
        /// <summary>Damage your troops deal in road clashes.</summary>
        public float clash;
        /// <summary>The team's once-per-match ability (one at most; see <see cref="DI_AbilityKind"/>).</summary>
        public DI_AbilityKind ability;

        public static DI_PerkEffects None => new() { moveSpeed = 1f, production = 1f, defence = 1f, siege = 1f, clash = 1f };

        /// <summary>Two sets together: bonuses add, multipliers multiply.</summary>
        public static DI_PerkEffects Combine(DI_PerkEffects a, DI_PerkEffects b) => new() {
            startTroops = a.startTroops + b.startTroops,
            moveSpeed = a.moveSpeed * b.moveSpeed,
            production = a.production * b.production,
            defence = a.defence * b.defence,
            siege = a.siege * b.siege,
            clash = a.clash * b.clash,
            ability = a.ability != DI_AbilityKind.None ? a.ability : b.ability,
        };
    }

    /// <summary>The once-per-match abilities. A player carries one, chosen by the perk they equip.</summary>
    public enum DI_AbilityKind {
        None = 0,
        /// <summary>Every base trains faster for a while.</summary>
        Overdrive = 1,
        /// <summary>Every base is reinforced at once.</summary>
        RallyCry = 2,
        /// <summary>Every base is much harder to take for a while.</summary>
        Bulwark = 3,
        /// <summary>The team's troops march much faster for a while, those already on the road included.</summary>
        Blitz = 4,
    }

    /// <summary>Tuning of the Rally Cry ability, exposed on the server runner.</summary>
    [Serializable]
    public sealed class DI_RallyTuning {
        public const float DefaultGarrisonShare = 0.5f;
        public const int DefaultMinimumTroops = 4;

        [Tooltip("Share of each base's garrison added by the cry.")]
        [Range(0f, 2f)] public float garrisonShare = DefaultGarrisonShare;
        [Tooltip("Fewest troops a base gains, so an empty base still gets help.")]
        [Min(0)] public int minimumTroops = DefaultMinimumTroops;
        [Tooltip("Seconds into the match before it can be used.")]
        [Range(0f, 120f)] public float lockedSeconds = 30f;
        [Tooltip("Seconds the cry's rings stay on the board; the troops arrive at once.")]
        [Range(0.2f, 5f)] public float showSeconds = 1.5f;
    }

    /// <summary>Tuning of the Bulwark ability, exposed on the server runner.</summary>
    [Serializable]
    public sealed class DI_BulwarkTuning {
        public const float DefaultDefence = 2f;
        public const float DefaultSeconds = 10f;

        [Tooltip("Attackers needed per defender in the team's bases while it runs (on top of perks and fortresses).")]
        [Range(1f, 5f)] public float defenceMultiplier = DefaultDefence;
        [Tooltip("How long the bulwark stands (seconds).")]
        [Range(1f, 60f)] public float seconds = DefaultSeconds;
        [Tooltip("Seconds into the match before it can be used.")]
        [Range(0f, 120f)] public float lockedSeconds = 45f;
    }

    /// <summary>Tuning of the Blitz ability, exposed on the server runner.</summary>
    [Serializable]
    public sealed class DI_BlitzTuning {
        public const float DefaultSpeed = 1.8f;
        public const float DefaultSeconds = 8f;

        [Tooltip("Troop speed multiplier of the team while Blitz runs (on top of perks and speed bases).")]
        [Range(1f, 4f)] public float speedMultiplier = DefaultSpeed;
        [Tooltip("How long Blitz lasts (seconds).")]
        [Range(1f, 30f)] public float seconds = DefaultSeconds;
        [Tooltip("Seconds into the match before it can be used, so it cannot decide the opening land grab.")]
        [Range(0f, 120f)] public float lockedSeconds = 30f;
    }

    /// <summary>Tuning of the Overdrive ability, exposed on the server runner.</summary>
    [Serializable]
    public sealed class DI_OverdriveTuning {
        public const float DefaultProductionMultiplier = 3f;
        public const float DefaultSeconds = 12f;

        [Tooltip("How much faster every base of the team trains while Overdrive runs.")]
        [Range(1f, 10f)] public float productionMultiplier = DefaultProductionMultiplier;
        [Tooltip("How long Overdrive lasts (seconds).")]
        [Range(1f, 60f)] public float seconds = DefaultSeconds;
        [Tooltip("Seconds into the match before Overdrive can be used, so it cannot snowball the opening.")]
        [Range(0f, 120f)] public float lockedSeconds = 20f;
    }

    /// <summary>Where a player's Overdrive stands, as the HUD shows it.</summary>
    public enum DI_AbilityState {
        /// <summary>Not equipped this match.</summary>
        None = 0,
        /// <summary>Equipped, not usable yet (the opening seconds).</summary>
        Locked = 1,
        Ready = 2,
        Active = 3,
        /// <summary>Used this match.</summary>
        Spent = 4,
    }

    /// <summary>The perk table, the slot rule and loadout checks.</summary>
    public static class DI_Perks {
        public const string HeadStart = "head_start";
        public const string QuickMarch = "quick_march";
        public const string SupplyLines = "supply_lines";
        public const string Overdrive = "overdrive";
        public const string IronWalls = "iron_walls";
        public const string SiegeBreakers = "siege_breakers";
        public const string Vanguard = "vanguard";
        // Shop perks: bought with gold instead of unlocked by level.
        public const string Reserves = "reserves";
        public const string ForcedMarch = "forced_march";
        public const string Citadel = "citadel";
        public const string Berserker = "berserker";
        public const string RallyCry = "rally_cry";
        public const string Bulwark = "bulwark";
        public const string Blitz = "blitz";
        /// <summary>Unlock id of the second perk slot (not a perk).</summary>
        public const string SecondSlot = "perk_slot_2";
        public const int SecondSlotLevel = 20;
        public const int MaxSlots = 2;

        const int HeadStartTroops = 10;
        const float QuickMarchSpeed = 1.15f;
        const float SupplyLinesProduction = 1.15f;
        const float IronWallsDefence = 1.25f;
        const float SiegeBreakersDamage = 1.3f;
        const float VanguardClash = 1.25f;
        const int ReservesTroops = 25;
        const float ForcedMarchSpeed = 1.3f;
        const float CitadelDefence = 1.5f;
        const float BerserkerClash = 1.5f;

        static DI_PerkEffects With(Func<DI_PerkEffects, DI_PerkEffects> change) => change(DI_PerkEffects.None);

        static readonly DI_PerkDefinition[] all = {
            new(HeadStart, "Head Start", $"+{HeadStartTroops} starting troops", "rally_troops", 2,
                With(e => { e.startTroops = HeadStartTroops; return e; })),
            new(QuickMarch, "Quick March", $"+{Percent(QuickMarchSpeed)} troop speed", "sprint", 3,
                With(e => { e.moveSpeed = QuickMarchSpeed; return e; })),
            new(SupplyLines, "Supply Lines", $"+{Percent(SupplyLinesProduction)} troop production", "barracks", 5,
                With(e => { e.production = SupplyLinesProduction; return e; })),
            new(Overdrive, "Overdrive",
                $"Bases make troops ×{DI_OverdriveTuning.DefaultProductionMultiplier:0.#} faster for {DI_OverdriveTuning.DefaultSeconds:0}s", "bolt", 7,
                With(e => { e.ability = DI_AbilityKind.Overdrive; return e; })),
            new(IronWalls, "Iron Walls", $"+{Percent(IronWallsDefence)} defence", "templar_shield", 9,
                With(e => { e.defence = IronWallsDefence; return e; })),
            new(SiegeBreakers, "Siege Breakers", $"+{Percent(SiegeBreakersDamage)} siege damage", "battle_tank", 12,
                With(e => { e.siege = SiegeBreakersDamage; return e; })),
            new(Vanguard, "Vanguard", $"+{Percent(VanguardClash)} road clash damage", "crossed_swords", 15,
                With(e => { e.clash = VanguardClash; return e; })),
            new(Reserves, "Reserves", $"+{ReservesTroops} starting troops", "meeple_army", 0,
                With(e => { e.startTroops = ReservesTroops; return e; }), 250),
            new(ForcedMarch, "Forced March", $"+{Percent(ForcedMarchSpeed)} troop speed", "run", 0,
                With(e => { e.moveSpeed = ForcedMarchSpeed; return e; }), 400),
            new(Citadel, "Citadel", $"+{Percent(CitadelDefence)} defence", "castle", 0,
                With(e => { e.defence = CitadelDefence; return e; }), 600),
            new(Berserker, "Berserker", $"+{Percent(BerserkerClash)} road clash damage", "dagger", 0,
                With(e => { e.clash = BerserkerClash; return e; }), 700),
            new(RallyCry, "Rally Cry",
                $"All bases +{Percent(1f + DI_RallyTuning.DefaultGarrisonShare)} troops, at least {DI_RallyTuning.DefaultMinimumTroops}. Replaces Overdrive.", "megaphone", 0,
                With(e => { e.ability = DI_AbilityKind.RallyCry; return e; }), 450),
            new(Bulwark, "Bulwark",
                $"Bases defend ×{DI_BulwarkTuning.DefaultDefence:0.#} for {DI_BulwarkTuning.DefaultSeconds:0}s. Replaces Overdrive.", "shield", 0,
                With(e => { e.ability = DI_AbilityKind.Bulwark; return e; }), 500),
            new(Blitz, "Blitz",
                $"Troops march ×{DI_BlitzTuning.DefaultSpeed:0.#} faster for {DI_BlitzTuning.DefaultSeconds:0}s. Replaces Overdrive.", "speed", 0,
                With(e => { e.ability = DI_AbilityKind.Blitz; return e; }), 550),
        };

        static string Percent(float multiplier) => $"{Mathf.RoundToInt((multiplier - 1f) * 100f)}%";

        public static IReadOnlyList<DI_PerkDefinition> All => all;

        public static DI_PerkDefinition Find(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (DI_PerkDefinition perk in all)
                if (perk.Id == id) return perk;
            return null;
        }

        /// <summary>Perk slots a player of <paramref name="level"/> has (0 before the first perk unlocks).</summary>
        public static int SlotsAt(int level) {
            if (level >= SecondSlotLevel) return MaxSlots;
            foreach (DI_PerkDefinition perk in all)
                if (!perk.IsShopPerk && level >= perk.UnlockLevel) return 1;
            return 0;
        }

        /// <summary>
        /// A perk the player can equip in the perk panel: a level perk once their level reaches it. Shop
        /// perks are never picked there; the shop equips them.
        /// </summary>
        public static bool IsUnlockedAt(string id, int level) => Find(id) is { IsShopPerk: false } perk && level >= perk.UnlockLevel;

        /// <summary>
        /// A valid loadout from <paramref name="requested"/>: known level perks the player has unlocked, no
        /// duplicates, at most the slots the level gives, in the requested order.
        /// </summary>
        public static List<string> Sanitize(IEnumerable<string> requested, int level) {
            var loadout = new List<string>();
            if (requested == null) return loadout;
            int slots = SlotsAt(level);
            foreach (string id in requested) {
                if (loadout.Count >= slots) break;
                if (IsUnlockedAt(id, level) && !loadout.Contains(id))
                    loadout.Add(id);
            }
            return loadout;
        }

        /// <summary>The combined effects of a loadout (unknown ids are ignored).</summary>
        public static DI_PerkEffects EffectsOf(IEnumerable<string> loadout) {
            DI_PerkEffects effects = DI_PerkEffects.None;
            if (loadout == null) return effects;
            foreach (string id in loadout)
                if (Find(id) is { } perk)
                    effects = DI_PerkEffects.Combine(effects, perk.Effects);
            return effects;
        }

        /// <summary>
        /// The loadout after choosing <paramref name="id"/>: equipped perks come off; otherwise it goes
        /// into a free slot, or replaces the oldest when every slot is full. What the perk panel sends.
        /// </summary>
        public static List<string> Toggle(IReadOnlyList<string> loadout, string id, int level) {
            var next = Sanitize(loadout, level);
            if (next.Remove(id)) return next;
            if (!IsUnlockedAt(id, level)) return next;
            if (next.Count >= SlotsAt(level) && next.Count > 0) next.RemoveAt(0);
            next.Add(id);
            return next;
        }
    }
}
