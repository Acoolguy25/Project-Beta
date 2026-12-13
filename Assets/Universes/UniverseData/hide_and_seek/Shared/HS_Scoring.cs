using System;
using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek {
    /// <summary>
    /// Round points: what each play is worth. Points are paid as game XP as they are earned (so leaving
    /// mid-round keeps them), name the round's MVP and feed the "best round" record. Serialized on the
    /// server runner.
    /// </summary>
    [Serializable]
    public sealed class HS_ScoreTuning {
        [Header("Hiders")]
        [Tooltip("Points every Survival Interval seconds a hider stays hidden while the seekers hunt.")]
        [Min(0)] public int survivalPoints = 5;
        [Min(1f)] public float survivalInterval = 10f;
        [Tooltip("A seeker came this close (world units) and the hider got away...")]
        [Min(0f)] public float closeCallRange = 9f;
        [Tooltip("...then got this far away again without being tagged: a close call.")]
        [Min(0f)] public float closeCallEscapeRange = 22f;
        [Min(0)] public int closeCallPoints = 15;
        [Tooltip("Seconds before the same hider can score another close call.")]
        [Min(0f)] public float closeCallCooldown = 8f;
        [Tooltip("Close calls one hider can score in a round, so stepping in and out of an idle seeker's reach cannot be farmed.")]
        [Min(1)] public int closeCallsPerRound = 4;
        [Min(0)] public int tauntPoints = 3;
        [Min(0)] public int braveTauntPoints = 10;
        [Tooltip("A seeker walked up to your live decoy.")]
        [Min(0)] public int decoyFooledPoints = 12;
        [Tooltip("Paid once to the last hider left (of at least two).")]
        [Min(0)] public int lastHiderPoints = 25;
        [Tooltip("Paid at the end to every hider nobody found, with Survive Gold.")]
        [Min(0)] public int survivedPoints = 40;
        [Min(0)] public int survivedGold = 15;
        [Tooltip("Paid during a Shuffle event to a hider who reaches a different room in time.")]
        [Min(0)] public int shufflePoints = 20;
        [Tooltip("Paid at the end of a Freeze event to a hider who held still through it while a seeker came near (and was not found).")]
        [Min(0)] public int freezePoints = 20;
        [Tooltip("Paid when the Midnight event strikes twelve to a hider shut in a closet (behind a closed door).")]
        [Min(0)] public int midnightPoints = 15;
        [Tooltip("A hider grabbed the Gold Rush event's gold pumpkin.")]
        [Min(0)] public int goldenPoints = 40;

        [Header("Seekers")]
        [Min(0)] public int tagPoints = 25;
        [Tooltip("Extra points for the round's first tag.")]
        [Min(0)] public int firstFindPoints = 15;
        [Tooltip("A seeker's flashlight dazzled a hider someone else then tagged.")]
        [Min(0)] public int flashAssistPoints = 10;
        [Tooltip("Seconds after a dazzle wears off that a tag still counts as a flashlight assist.")]
        [Min(0f)] public float flashAssistGrace = 3f;
        [Tooltip("Paid at the end to the starting seekers when everyone was found.")]
        [Min(0)] public int seekerWinPoints = 30;
        [Tooltip("A seeker searched a room or yard they had not been in this round (where they start or were found is free), so a hunt " +
                 "that finds nobody still pays for the ground covered.")]
        [Min(0)] public int searchPoints = 4;
        [Tooltip("A seeker (or found hider) snuffed the gold pumpkin out before a hider could grab it.")]
        [Min(0)] public int goldenSnuffPoints = 15;
        [Tooltip("Rooms one seeker can be paid for in a round.")]
        [Min(0)] public int searchesPerRound = 8;

        [Header("End of round")]
        [Tooltip("XP for everyone who played the round, win or lose, so a round never ends at +0 (a seeker who found nobody).")]
        [Min(0)] public int playedXp = 15;
        [Tooltip("Bonus XP for the player with the most points.")]
        [Min(0)] public int mvpXp = 30;
        [Min(0)] public int mvpGold = 10;
        [Tooltip("Bonus XP per consecutive win (from the second win on), up to Win Streak Cap wins.")]
        [Min(0)] public int winStreakXpPerWin = 10;
        [Min(1)] public int winStreakCap = 5;
        [Tooltip("Game XP paid per round point.")]
        [Min(0f)] public float xpPerPoint = 1f;

        public int Xp(int points) => Mathf.Max(0, Mathf.RoundToInt(points * xpPerPoint));

        /// <summary>The streak bonus for a win that makes the streak <paramref name="streak"/> long (0 for the first win).</summary>
        public int WinStreakXp(int streak) => streak < 2 ? 0 : winStreakXpPerWin * Mathf.Min(streak, winStreakCap);

        /// <summary>Points for <paramref name="hiddenSeconds"/> spent hidden, counted in whole intervals.</summary>
        public int SurvivalPointsFor(float hiddenSeconds) => survivalInterval <= 0f ? 0 : Mathf.FloorToInt(Mathf.Max(0f, hiddenSeconds) / survivalInterval) * survivalPoints;

        public void Validate() {
            survivalInterval = Mathf.Max(1f, survivalInterval);
            closeCallRange = Mathf.Max(0f, closeCallRange);
            closeCallEscapeRange = Mathf.Max(closeCallRange, closeCallEscapeRange);
            closeCallsPerRound = Mathf.Max(1, closeCallsPerRound);
            winStreakCap = Mathf.Max(1, winStreakCap);
            xpPerPoint = Mathf.Max(0f, float.IsNaN(xpPerPoint) ? 1f : xpPerPoint);
        }
    }

    /// <summary>
    /// The rooms a seeker has searched this round. The first area they are seen in (where they start, or
    /// where they were found) is free; each new one after that pays, up to a cap. One per seeker per round.
    /// </summary>
    public sealed class HS_SearchLog {
        readonly HashSet<string> seen = new();

        /// <summary>Rooms paid for so far.</summary>
        public int Paid { get; private set; }

        /// <summary>The seeker is in <paramref name="area"/> now; true when that visit pays.</summary>
        public bool Visit(string area, int cap) {
            if (string.IsNullOrEmpty(area)) return false;
            bool first = seen.Count == 0;
            if (!seen.Add(area) || first || Paid >= cap) return false;
            Paid++;
            return true;
        }
    }

    /// <summary>
    /// A hider's close-call state: armed when a seeker comes within range, paid when the hider gets clear
    /// again while still hidden, at most <see cref="HS_ScoreTuning.closeCallsPerRound"/> times. One per hider per round.
    /// </summary>
    public struct HS_CloseCall {
        public bool armed;
        public float lastPaidAt;
        /// <summary>Close calls paid this round.</summary>
        public int paid;

        public static HS_CloseCall Fresh => new() { lastPaidAt = float.NegativeInfinity };

        /// <summary>Feeds the nearest seeker's distance at time <paramref name="now"/>; true when a close call completes.</summary>
        public bool Step(float nearestSeeker, float now, HS_ScoreTuning tuning) {
            if (paid >= tuning.closeCallsPerRound) return armed = false;
            if (nearestSeeker <= tuning.closeCallRange) {
                if (now - lastPaidAt >= tuning.closeCallCooldown) armed = true;
                return false;
            }
            if (!armed || nearestSeeker < tuning.closeCallEscapeRange) return false;
            armed = false;
            lastPaidAt = now;
            paid++;
            return true;
        }
    }

    /// <summary>
    /// Round points per player and the MVP: most points, ties going to whoever reached the score first.
    /// </summary>
    public sealed class HS_RoundLedger<TKey> {
        readonly Dictionary<TKey, (int points, long reachedAt)> scores = new();
        long sequence;

        public int Count => scores.Count;

        public void Clear() {
            scores.Clear();
            sequence = 0;
        }

        /// <summary>Adds points (negative amounts are ignored) and returns the player's round total.</summary>
        public int Add(TKey player, int points) {
            scores.TryGetValue(player, out var entry);
            if (points > 0) entry = (entry.points + points, ++sequence);
            else if (!scores.ContainsKey(player)) entry = (0, long.MaxValue);
            scores[player] = entry;
            return entry.points;
        }

        public int PointsOf(TKey player) => scores.TryGetValue(player, out var entry) ? entry.points : 0;

        /// <summary>The player with the most points (above zero), or false when nobody scored.</summary>
        public bool TryGetMvp(out TKey mvp, out int points) {
            mvp = default;
            points = 0;
            long bestAt = long.MaxValue;
            bool found = false;
            foreach (var pair in scores) {
                (int p, long at) = pair.Value;
                if (p <= 0 || p < points || (p == points && at >= bestAt)) continue;
                mvp = pair.Key;
                points = p;
                bestAt = at;
                found = true;
            }
            return found;
        }
    }

    /// <summary>Mid-round map events: how often, when, and for how long. Serialized on the server runner.</summary>
    [Serializable]
    public sealed class HS_EventTuning {
        [Tooltip("Chance that a round gets an event.")]
        [Range(0f, 1f)] public float chance = 0.8f;
        [Tooltip("When it starts, as a fraction of the seek phase gone (a random point in this range).")]
        public Vector2 startWindow = new(0.25f, 0.55f);
        [Tooltip("Blackout: the house goes dark.")]
        [Min(1)] public int blackoutSeconds = 18;
        [Tooltip("Frenzy: the seekers run faster.")]
        [Min(1)] public int frenzySeconds = 15;
        [Range(1f, 2f)] public float frenzySpeedScale = 1.25f;
        [Tooltip("Shuffle: hiders must reach a different room in time, or the seekers get a ping on them.")]
        [Min(5)] public int shuffleSeconds = 20;
        [Tooltip("Freeze: hiders who move are pinged, hiders who hold still to the end are paid.")]
        [Min(5)] public int freezeSeconds = 14;
        [Tooltip("Seconds at the start of a Freeze before moving counts, so everyone hears the call and can stop.")]
        [Min(0f)] public float freezeGraceSeconds = 3f;
        [Tooltip("How far (world units, horizontally) a hider may drift during a Freeze before it counts as moving. Turning and " +
                 "jumping on the spot never count.")]
        [Min(0.1f)] public float freezeMoveTolerance = 2.5f;
        [Tooltip("Holding still only pays when a seeker came this close (world units) during the Freeze: nerve near danger earns " +
                 "it, a hider tucked away across the map does not.")]
        [Min(0f)] public float freezeNearRange = 25f;
        [Tooltip("Midnight: the clock counts down; at twelve hiders in the open are pinged and hiders shut in a closet are paid.")]
        [Min(5)] public int midnightSeconds = 20;
        [Tooltip("Gold Rush: one gold pumpkin lights up far from everyone until a hider grabs it, a seeker snuffs it or time runs out.")]
        [Min(5)] public int goldenSeconds = 25;
        [Tooltip("The gold pumpkin never lights up closer than this to a player (fewer when the map has no such spot).")]
        [Min(0f)] public float goldenMinPlayerDistance = 45f;

        [Header("Weights")]
        [Tooltip("Relative chance of each event when one is rolled (0 turns it off, except on its featured day).")]
        [Min(0f)] public float blackoutWeight = 1f;
        [Min(0f)] public float frenzyWeight = 1f;
        [Min(0f)] public float shuffleWeight = 1f;
        [Min(0f)] public float freezeWeight = 1f;
        [Min(0f)] public float goldenWeight = 1f;
        [Min(0f)] public float midnightWeight = 1f;

        [Tooltip("Today's featured event (HS_Daily) multiplies the points for its play by this.")]
        [Min(1)] public int featuredPayMultiplier = 2;
        [Tooltip("Share of today's rounds that get the featured event. The rest roll an ordinary event among the others " +
                 "(with Chance), so the day has a theme but its rounds still differ.")]
        [Range(0f, 1f)] public float featuredShare = 0.6f;

        public int SecondsOf(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => blackoutSeconds,
            HS_RoundEvent.Frenzy => frenzySeconds,
            HS_RoundEvent.Shuffle => shuffleSeconds,
            HS_RoundEvent.Freeze => freezeSeconds,
            HS_RoundEvent.Golden => goldenSeconds,
            HS_RoundEvent.Midnight => midnightSeconds,
            _ => 0,
        };

        public float WeightOf(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => blackoutWeight,
            HS_RoundEvent.Frenzy => frenzyWeight,
            HS_RoundEvent.Shuffle => shuffleWeight,
            HS_RoundEvent.Freeze => freezeWeight,
            HS_RoundEvent.Golden => goldenWeight,
            HS_RoundEvent.Midnight => midnightWeight,
            _ => 0f,
        };

        public void Validate() {
            chance = Mathf.Clamp01(chance);
            float a = Mathf.Clamp01(Mathf.Min(startWindow.x, startWindow.y)), b = Mathf.Clamp01(Mathf.Max(startWindow.x, startWindow.y));
            startWindow = new Vector2(a, b);
            freezeGraceSeconds = Mathf.Clamp(freezeGraceSeconds, 0f, freezeSeconds - 1f);
            freezeMoveTolerance = Mathf.Max(0.1f, freezeMoveTolerance);
            freezeNearRange = Mathf.Max(0f, freezeNearRange);
            goldenMinPlayerDistance = Mathf.Max(0f, goldenMinPlayerDistance);
            blackoutWeight = Mathf.Max(0f, blackoutWeight);
            frenzyWeight = Mathf.Max(0f, frenzyWeight);
            shuffleWeight = Mathf.Max(0f, shuffleWeight);
            freezeWeight = Mathf.Max(0f, freezeWeight);
            goldenWeight = Mathf.Max(0f, goldenWeight);
            midnightWeight = Mathf.Max(0f, midnightWeight);
            featuredPayMultiplier = Mathf.Max(1, featuredPayMultiplier);
            featuredShare = Mathf.Clamp01(featuredShare);
        }
    }

    /// <summary>Picks a round's event and its start time; pure so it can be tested.</summary>
    public static class HS_RoundEvents {
        /// <summary>Every event, in enum order (the daily twist walks through these).</summary>
        public static readonly HS_RoundEvent[] All = { HS_RoundEvent.Blackout, HS_RoundEvent.Frenzy, HS_RoundEvent.Shuffle, HS_RoundEvent.Freeze, HS_RoundEvent.Golden, HS_RoundEvent.Midnight };

        /// <summary>
        /// This round's event (or None). Today's <paramref name="featured"/> event (<see cref="HS_Daily"/>) comes in
        /// <see cref="HS_EventTuning.featuredShare"/> of the rounds, whatever came before: it is the day's twist.
        /// Otherwise an ordinary event is rolled with <see cref="HS_EventTuning.chance"/> among the others, never
        /// the same as <paramref name="previous"/> when another one can be picked, so back-to-back rounds feel different.
        /// </summary>
        public static HS_RoundEvent Pick(System.Random random, HS_EventTuning tuning, HS_RoundEvent previous, HS_RoundEvent featured = HS_RoundEvent.None) {
            if (featured != HS_RoundEvent.None && random.NextDouble() < tuning.featuredShare) return featured;
            if (random.NextDouble() >= tuning.chance) return HS_RoundEvent.None;
            float total = 0f;
            foreach (HS_RoundEvent kind in All) total += Weight(tuning, kind, previous, featured);
            if (total <= 0f) {
                // Only the previous event has weight: allow a repeat rather than nothing.
                previous = HS_RoundEvent.None;
                foreach (HS_RoundEvent kind in All) total += Weight(tuning, kind, previous, featured);
                if (total <= 0f) return featured;
            }
            double roll = random.NextDouble() * total;
            foreach (HS_RoundEvent kind in All) {
                roll -= Weight(tuning, kind, previous, featured);
                if (roll < 0d) return kind;
            }
            return HS_RoundEvent.None;
        }

        static float Weight(HS_EventTuning tuning, HS_RoundEvent kind, HS_RoundEvent previous, HS_RoundEvent featured) {
            if (kind == previous || kind == featured) return 0f;
            return tuning.WeightOf(kind);
        }

        /// <summary>Seconds into the seek phase when the event starts (inside the tuning's window, leaving room for it to finish).</summary>
        public static float StartAfter(System.Random random, HS_EventTuning tuning, HS_RoundEvent kind, float seekSeconds) {
            float latest = Mathf.Max(0f, seekSeconds - tuning.SecondsOf(kind) - 1f);
            float t = Mathf.Lerp(tuning.startWindow.x, tuning.startWindow.y, (float)random.NextDouble()) * seekSeconds;
            return Mathf.Clamp(t, 0f, latest);
        }
    }
}
