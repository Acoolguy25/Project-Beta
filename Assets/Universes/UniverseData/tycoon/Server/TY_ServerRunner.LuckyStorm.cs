using UnityEngine;
using Random = UnityEngine.Random;

namespace Universes.UniverseData.tycoon.Server {
    // The lucky storm: a server-wide timed event, like the rush hour, that makes every plot's droppers rain lucky bricks
    // for a short while. The two events never overlap. While it runs, TickLuckyBrick uses the storm's short wait and odds.
    public sealed partial class TY_ServerRunner {
        [Header("Lucky storm")]
        [Tooltip("Every ten minutes or so every plot rains lucky bricks for a short while (never during a rush hour).")]
        [SerializeField] TY_LuckyStorm luckyStorm = new();

        bool StormActive(float now) => luckyStorm.IsActive(now);

        void UpdateLuckyStorm(float now, bool anyOwner) {
            // Never during a rush hour, nor so close before one that the two would run back to back.
            float untilRush = rushHour.NextAt - now;
            bool clear = !rushHour.IsActive(now) && untilRush > luckyStorm.duration + StormRushGap;
            switch (luckyStorm.Tick(now, Random.value, anyOwner && clear)) {
                case TY_EventChange.Started: AnnounceStorm(true, now); break;
                case TY_EventChange.Ended: AnnounceStorm(false, now); break;
            }
        }

        /// <summary>Seconds kept free between the end of a lucky storm and the next rush hour.</summary>
        const float StormRushGap = 20f;

        /// <summary>Starts a lucky storm now (the StartLuckyStorm test command, see <see cref="TY_Commands"/>).</summary>
        public void StartLuckyStorm() {
            luckyStorm.Begin(Time.time);
            AnnounceStorm(true, Time.time);
        }

        public bool LuckyStormActive => StormActive(Time.time);

        /// <summary>Tells every player the storm started or ended, and moves every plot's next lucky brick to suit.</summary>
        void AnnounceStorm(bool started, float now) {
            foreach (Plot plot in plots) {
                if (plot.owner == null) continue;
                // The first storm brick drops within a second or two; after the storm the usual wait starts again.
                plot.nextLucky = now + (started ? Random.Range(0f, 1.5f) : LuckyWait(plot.owner));
            }
            foreach (var connection in players.Keys) SendWallet(connection);
            foreach (var pair in players) {
                Tycooner t = pair.Value;
                if (started) {
                    t.stormBricks = 0;
                    Event(pair.Key, TY_EventKind.LuckyStorm, t.plot, -1, Mathf.CeilToInt(luckyStorm.duration), "LUCKY STORM! Lucky bricks rain on every plot");
                } else {
                    string text = t.stormBricks > 0 ? $"Lucky storm over  ·  {t.stormBricks} lucky brick{(t.stormBricks == 1 ? "" : "s")}" : "Lucky storm over";
                    Event(pair.Key, TY_EventKind.LuckyStormOver, t.plot, -1, t.stormBricks, text);
                }
            }
        }
    }
}
