using System;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>What a <see cref="TY_TimedEvent.Tick"/> changed.</summary>
    public enum TY_EventChange : byte { None, Started, Ended }

    /// <summary>
    /// A server-wide timed event (rush hour, lucky storm): every few minutes it runs for a short while. The server owns
    /// each one and steps it with its own clock and random numbers, so the rules stay plain and testable. Not saved:
    /// an event belongs to the running server, not to a player.
    /// </summary>
    [Serializable]
    public abstract class TY_TimedEvent {
        [Tooltip("Seconds from the end of one event to the start of the next (random in this range).")]
        public Vector2 interval = new(240f, 420f);
        [Tooltip("How long the event lasts, in seconds.")]
        [Min(1f)] public float duration = 30f;

        [NonSerialized] float nextAt = float.PositiveInfinity;
        [NonSerialized] float endsAt = float.NegativeInfinity;

        public bool IsActive(float now) => now < endsAt;

        /// <summary>Seconds the running event has left, 0 when none runs.</summary>
        public float Remaining(float now) => Mathf.Max(0f, endsAt - now);

        /// <summary>When the next event is due (for probes and the top message).</summary>
        public float NextAt => nextAt;

        /// <summary>Plans the next event; <paramref name="random01"/> picks a point in <see cref="interval"/>.</summary>
        public void Schedule(float now, float random01) {
            Validate();
            nextAt = now + Mathf.Lerp(interval.x, interval.y, Mathf.Clamp01(random01));
        }

        /// <summary>Starts the event right away (a test command).</summary>
        public void Begin(float now) {
            Validate();
            endsAt = now + duration;
            nextAt = float.PositiveInfinity;
        }

        /// <summary>
        /// Advances the event. While <paramref name="enabled"/> is false (nobody to earn, or another event running) a due
        /// event is pushed back instead of starting, so it never fires the moment someone claims a plot.
        /// </summary>
        public TY_EventChange Tick(float now, float random01, bool enabled) {
            if (endsAt > float.NegativeInfinity) {
                if (now < endsAt) return TY_EventChange.None;
                endsAt = float.NegativeInfinity;
                Schedule(now, random01);
                return TY_EventChange.Ended;
            }
            if (now < nextAt) return TY_EventChange.None;
            if (!enabled) {
                Schedule(now, random01);
                return TY_EventChange.None;
            }
            Begin(now);
            return TY_EventChange.Started;
        }

        /// <summary>Keeps the tuning sane (called on schedule and from the runner's OnValidate).</summary>
        public virtual void Validate() {
            interval.x = Mathf.Max(1f, interval.x);
            interval.y = Mathf.Max(interval.x, interval.y);
            duration = Mathf.Max(1f, duration);
        }
    }
}
