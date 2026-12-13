using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// The blackout: once in some hunts the power fails, the house goes dark for a few seconds and a drawn knife
    /// only gives the murderer away up close. The server schedules it (<see cref="PickStart"/>) and sends the
    /// seconds left in every <see cref="MM_StateBroadcast"/>; clients dim the map's lights while it lasts.
    /// Pure rules shared by the server and the tests.
    /// </summary>
    public static class MM_Blackout {
        /// <summary>The lights come back at least this long before the hunt's clock runs out (seconds).</summary>
        public const float EndsBeforeClock = 15f;

        /// <summary>
        /// When the blackout starts, in seconds after the hunt began, or a negative number for no blackout this
        /// round. <paramref name="chanceRoll"/> and <paramref name="timeRoll"/> are uniform 0..1 rolls. The window
        /// is squeezed so the lights are back <see cref="EndsBeforeClock"/> before a hunt of
        /// <paramref name="huntSeconds"/> ends; a hunt too short for that gets none.
        /// </summary>
        public static float PickStart(float chance, float earliest, float latest, float duration, float huntSeconds,
            float chanceRoll, float timeRoll) {
            if (chance <= 0f || chanceRoll >= chance)
                return -1f;
            float last = Mathf.Min(latest, huntSeconds - duration - EndsBeforeClock);
            float first = Mathf.Max(0f, earliest);
            if (last < first)
                return -1f;
            return Mathf.Lerp(first, last, Mathf.Clamp01(timeRoll));
        }

        /// <summary>Seconds of darkness left at <paramref name="elapsed"/> seconds into the hunt (0 when the lights are on).</summary>
        public static float SecondsLeft(float start, float duration, float elapsed) {
            if (start < 0f || elapsed < start)
                return 0f;
            return Mathf.Max(0f, start + duration - elapsed);
        }
    }
}
