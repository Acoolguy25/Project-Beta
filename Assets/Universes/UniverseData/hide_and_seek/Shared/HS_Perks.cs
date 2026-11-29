using System;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>Which role a perk is for: only the hiders' side, only the seekers' side, or both.</summary>
    public enum HS_PerkSide : byte { Any, Hider, Seeker }

    /// <summary>
    /// What an equipped shop perk changes. Every field is a multiplier (1 = no change) so perks combine
    /// with the level unlocks without special cases; <see cref="None"/> changes nothing.
    /// </summary>
    public readonly struct HS_PerkEffect {
        /// <summary>Round points of every kind (paid by the server, so it also scales XP).</summary>
        public readonly float points;
        /// <summary>Points for grabbing a pumpkin and filling a bag.</summary>
        public readonly float pumpkinPoints;
        /// <summary>Points for snuffing a pumpkin out.</summary>
        public readonly float snuffPoints;
        /// <summary>Distance at which a pumpkin is taken.</summary>
        public readonly float pumpkinReach;
        /// <summary>Radar range, and how much its positions are blurred.</summary>
        public readonly float radarRange, radarScatter;
        /// <summary>Flashlight beam width.</summary>
        public readonly float flashlightCone;
        /// <summary>Time between two uses of any ability (lower recharges faster).</summary>
        public readonly float cooldown;
        /// <summary>Hider speed while the seekers are still blindfolded.</summary>
        public readonly float hidingSpeed;

        public HS_PerkEffect(float points = 1f, float pumpkinPoints = 1f, float snuffPoints = 1f, float pumpkinReach = 1f,
            float radarRange = 1f, float radarScatter = 1f, float flashlightCone = 1f, float cooldown = 1f, float hidingSpeed = 1f) {
            this.points = points;
            this.pumpkinPoints = pumpkinPoints;
            this.snuffPoints = snuffPoints;
            this.pumpkinReach = pumpkinReach;
            this.radarRange = radarRange;
            this.radarScatter = radarScatter;
            this.flashlightCone = flashlightCone;
            this.cooldown = cooldown;
            this.hidingSpeed = hidingSpeed;
        }

        public static HS_PerkEffect None => new(1f);

        /// <summary>Two perks together: every multiplier multiplies.</summary>
        public HS_PerkEffect Then(HS_PerkEffect other) => new(
            points * other.points, pumpkinPoints * other.pumpkinPoints, snuffPoints * other.snuffPoints, pumpkinReach * other.pumpkinReach,
            radarRange * other.radarRange, radarScatter * other.radarScatter, flashlightCone * other.flashlightCone,
            cooldown * other.cooldown, hidingSpeed * other.hidingSpeed);
    }

    /// <summary>One shop perk: its id (never rename one that shipped), who may use it and what it does.</summary>
    public readonly struct HS_PerkInfo {
        public readonly string Id;
        public readonly HS_PerkSide Side;
        public readonly string Name;
        /// <summary>A few words for the shop card ("+50% pumpkin points").</summary>
        public readonly string Short;
        public readonly string Icon;
        public readonly int Price;
        public readonly HS_PerkEffect Effect;

        public HS_PerkInfo(string id, HS_PerkSide side, string name, string shortText, string icon, int price, HS_PerkEffect effect) {
            Id = id;
            Side = side;
            Name = name;
            Short = shortText;
            Icon = icon;
            Price = price;
            Effect = effect;
        }
    }

    /// <summary>
    /// The perks sold in the shop. A player equips one; it only works on its side (a seeker perk does nothing
    /// while the player hides), so the same pick is never a dead slot for a whole round.
    /// </summary>
    public static class HS_Perks {
        public static readonly HS_PerkInfo[] All = {
            new("lucky_charm", HS_PerkSide.Any, "Lucky Charm", "+10% points", "star", 250, new HS_PerkEffect(points: 1.1f)),
            new("quick_hands", HS_PerkSide.Any, "Quick Hands", "Tools recharge 12% faster", "hourglass", 300, new HS_PerkEffect(cooldown: 0.88f)),
            new("pumpkin_pouch", HS_PerkSide.Hider, "Pumpkin Pouch", "+50% pumpkin points", "local_fire_department", 200, new HS_PerkEffect(pumpkinPoints: 1.5f, pumpkinReach: 1.25f)),
            new("light_feet", HS_PerkSide.Hider, "Light Feet", "Faster while hiding", "sprint", 350, new HS_PerkEffect(hidingSpeed: 1.2f)),
            new("sharp_nose", HS_PerkSide.Seeker, "Sharp Nose", "Radar is wider and sharper", "radio", 350, new HS_PerkEffect(radarRange: 1.25f, radarScatter: 0.5f)),
            new("wide_beam", HS_PerkSide.Seeker, "Wide Beam", "Flashlight beam +30%", "bolt", 300, new HS_PerkEffect(flashlightCone: 1.3f)),
            new("snuffer", HS_PerkSide.Seeker, "Snuffer", "Snuff pumpkins from afar, x2 points", "campaign", 250, new HS_PerkEffect(snuffPoints: 2f, pumpkinReach: 1.4f)),
        };

        public static bool TryGet(string id, out HS_PerkInfo info) {
            foreach (HS_PerkInfo perk in All)
                if (perk.Id == id) {
                    info = perk;
                    return true;
                }
            info = default;
            return false;
        }

        /// <summary>Whether a perk with <paramref name="side"/> works for a player on the seekers' side (<paramref name="seeker"/>) or not.</summary>
        public static bool Works(HS_PerkSide side, bool seeker) => side == HS_PerkSide.Any || (side == HS_PerkSide.Seeker) == seeker;

        /// <summary>The shop slot a perk of <paramref name="side"/> is worn in (one perk per side, so a hider and a seeker pick can both be equipped).</summary>
        public static string SlotOf(HS_PerkSide side) => side switch {
            HS_PerkSide.Hider => HS_Shop.HiderPerkSlot,
            HS_PerkSide.Seeker => HS_Shop.SeekerPerkSlot,
            _ => HS_Shop.AnyPerkSlot,
        };

        /// <summary>
        /// The effect of the perks a player wears while playing the given side: the one for their side and the
        /// one that works on both. An empty or unknown id changes nothing.
        /// </summary>
        public static HS_PerkEffect EffectOf(string anyId, string sideId, bool seeker) =>
            EffectOf(anyId, seeker).Then(EffectOf(sideId, seeker));

        public static HS_PerkEffect EffectOf(string id, bool seeker) =>
            !string.IsNullOrEmpty(id) && TryGet(id, out HS_PerkInfo perk) && Works(perk.Side, seeker) ? perk.Effect : HS_PerkEffect.None;

        /// <summary>Points scaled by a multiplier, rounded to the nearest whole point and never less than one for a payment.</summary>
        public static int Scale(int points, float multiplier) => points <= 0 ? 0 : Math.Max(1, Mathf.RoundToInt(points * Mathf.Max(0f, multiplier)));
    }
}
