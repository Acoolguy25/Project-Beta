using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// The kit and keepsakes an investigator can carry into a night (ids are what the shop sells and the save stores). Kit and
    /// keepsakes work the same way; they only sit in different shop slots.
    /// </summary>
    public static class CH_PerkIds {
        public const string SecondWind = "perk_second_wind", FleetFoot = "perk_fleet_foot", QuietSoles = "perk_quiet_soles";
        public const string MuffledHands = "perk_muffled_hands", LastBreath = "perk_last_breath", KeenEye = "perk_keen_eye";
        public const string SaintMedal = "keepsake_medal", Flask = "keepsake_flask", Rosary = "keepsake_rosary", LilysRibbon = "keepsake_ribbon";
        public const string None = "";
    }

    /// <summary>
    /// What an investigator's chosen perk changes about their night, as plain numbers so the server runner and the tests read the
    /// same rules. <see cref="Neutral"/> changes nothing; every value is a modest edge, never a way to ignore the priest.
    /// </summary>
    public readonly struct CH_PerkEffects {
        /// <summary>Multiplies the stamina bar (more sprint).</summary>
        public readonly float StaminaScale;
        /// <summary>Added to the sprint speed (m/s). Kept small: the priest must stay slower than a sprint but faster than a walk.</summary>
        public readonly float SprintBonus;
        /// <summary>Multiplies how far he hears footsteps.</summary>
        public readonly float HearingScale;
        /// <summary>Multiplies how far he hears minigame work and mistakes.</summary>
        public readonly float WorkNoiseScale;
        /// <summary>Spawns added to the night's lives.</summary>
        public readonly int ExtraLives;
        /// <summary>Multiplies how far an item glows in the dark.</summary>
        public readonly float GlowScale;
        /// <summary>Multiplies how fast stamina comes back.</summary>
        public readonly float StaminaRegenScale;
        /// <summary>Seconds added to the shield after a (re)spawn, when he cannot catch you.</summary>
        public readonly float ShieldBonus;
        /// <summary>Face-to-face close calls (he flinches and holds) added to the night's ration.</summary>
        public readonly int ExtraWarnings;
        /// <summary>Seconds added to the head start when he tears open your hiding place.</summary>
        public readonly float DragOutHoldBonus;

        public CH_PerkEffects(float staminaScale = 1f, float sprintBonus = 0f, float hearingScale = 1f, float workNoiseScale = 1f, int extraLives = 0, float glowScale = 1f,
            float staminaRegenScale = 1f, float shieldBonus = 0f, int extraWarnings = 0, float dragOutHoldBonus = 0f) {
            StaminaScale = staminaScale;
            SprintBonus = sprintBonus;
            HearingScale = hearingScale;
            WorkNoiseScale = workNoiseScale;
            ExtraLives = extraLives;
            GlowScale = glowScale;
            StaminaRegenScale = staminaRegenScale;
            ShieldBonus = shieldBonus;
            ExtraWarnings = extraWarnings;
            DragOutHoldBonus = dragOutHoldBonus;
        }

        public static CH_PerkEffects Neutral => new(1f);

        /// <summary>What several perks do together: scales multiply, bonuses and extra lives add. An empty list is <see cref="Neutral"/>.</summary>
        public static CH_PerkEffects Combine(IEnumerable<string> perkIds) {
            CH_PerkEffects total = Neutral;
            if (perkIds == null) return total;
            foreach (string id in perkIds) {
                CH_PerkEffects e = Of(id);
                total = new CH_PerkEffects(total.StaminaScale * e.StaminaScale, total.SprintBonus + e.SprintBonus, total.HearingScale * e.HearingScale,
                    total.WorkNoiseScale * e.WorkNoiseScale, total.ExtraLives + e.ExtraLives, total.GlowScale * e.GlowScale,
                    total.StaminaRegenScale * e.StaminaRegenScale, total.ShieldBonus + e.ShieldBonus, total.ExtraWarnings + e.ExtraWarnings,
                    total.DragOutHoldBonus + e.DragOutHoldBonus);
            }
            return total;
        }

        /// <summary>The effects of <paramref name="perkId"/>; an unknown or empty id is <see cref="Neutral"/>.</summary>
        public static CH_PerkEffects Of(string perkId) => perkId switch {
            CH_PerkIds.SecondWind => new CH_PerkEffects(staminaScale: 1.3f),
            CH_PerkIds.FleetFoot => new CH_PerkEffects(sprintBonus: 0.5f),
            CH_PerkIds.QuietSoles => new CH_PerkEffects(hearingScale: 0.75f),
            CH_PerkIds.MuffledHands => new CH_PerkEffects(workNoiseScale: 0.7f),
            CH_PerkIds.LastBreath => new CH_PerkEffects(extraLives: 1),
            CH_PerkIds.KeenEye => new CH_PerkEffects(glowScale: 1.6f),
            CH_PerkIds.SaintMedal => new CH_PerkEffects(shieldBonus: 4f),
            CH_PerkIds.Flask => new CH_PerkEffects(staminaRegenScale: 1.35f),
            CH_PerkIds.Rosary => new CH_PerkEffects(extraWarnings: 2),
            CH_PerkIds.LilysRibbon => new CH_PerkEffects(dragOutHoldBonus: 0.8f),
            _ => Neutral
        };
    }
}

namespace Universes.UniverseData.classic_horror {
    /// <summary>The flashlight's beam colours the shop sells. The first (<see cref="Candle"/>) is every investigator's own.</summary>
    public static class CH_LanternSkins {
        public const string Candle = "lantern_candle", Moon = "lantern_moon", Marsh = "lantern_marsh", Blood = "lantern_blood";
        public const string Ember = "lantern_ember", Violet = "lantern_violet", Gold = "lantern_gold";
        public const string Crane = "lantern_crane";

        /// <summary>The flashlight prefab's own beam (<see cref="Candle"/>, the clear glass everyone starts with), for the shop's swatch.</summary>
        public static readonly Color ClearGlass = new(0.86f, 0.92f, 0.8f, 1f);

        /// <summary>The beam colour of <paramref name="skinId"/>; alpha 0 means "keep the flashlight's own colour" (unknown ids and the candle).</summary>
        public static Color BeamOf(string skinId) => skinId switch {
            Moon => new Color(0.72f, 0.86f, 1f, 1f),
            Marsh => new Color(0.55f, 0.8f, 0.58f, 1f),
            Blood => new Color(1f, 0.28f, 0.22f, 1f),
            Ember => new Color(1f, 0.58f, 0.18f, 1f),
            Violet => new Color(0.64f, 0.52f, 0.8f, 1f),
            Gold => new Color(1f, 0.86f, 0.42f, 1f),
            // The drowned light of the vestry lamp: a cold teal no other glass has.
            Crane => new Color(0.38f, 0.92f, 0.84f, 1f),
            _ => default
        };
    }
}
