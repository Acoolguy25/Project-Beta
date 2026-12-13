using RyanAssets.Characters.Client;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>
    /// The manor's background sound: wind that is loud in the yards and muffled indoors, a grandfather
    /// clock ticking in the foyer, and, during a round, now and then a floorboard or door creaking in a
    /// room near you while you are inside. The clock also carries the Midnight event: it races while the
    /// event counts down and strikes twelve when it runs out.
    /// </summary>
    public sealed class HS_Ambience : MonoBehaviour {
        [SerializeField] HS_ClientController controller;

        [Header("Wind (2D loop)")]
        [SerializeField] AudioSource wind;
        [SerializeField, Range(0f, 1f)] float windOutdoors = 0.5f;
        [SerializeField, Range(0f, 1f)] float windIndoors = 0.12f;
        [Tooltip("Seconds to fade between the indoor and outdoor wind level.")]
        [SerializeField, Min(0.05f)] float windFadeSeconds = 1.5f;

        [Header("Clock (3D loop, moved to HS_Map.clockPosition)")]
        [SerializeField] AudioSource clock;
        [Tooltip("Midnight event: the clock ticks this much faster, louder and further, so the whole house hears it count down.")]
        [SerializeField, Range(1f, 2f)] float midnightTickPitch = 1.35f;
        [SerializeField, Min(1f)] float midnightClockRange = 260f;
        [Tooltip("The clock striking twelve when the Midnight event runs out (3D at the clock; give it a range that covers the house).")]
        [SerializeField] SfxSound midnightBell = new();
        [Tooltip("Hiders' screens get a short flash of the event colour on the stroke.")]
        [SerializeField, Range(0f, 1f)] float midnightFlashAlpha = 0.25f;

        [Header("Creaks (indoors only)")]
        [SerializeField] SfxSound creaks = new();
        [Tooltip("Seconds between creaks: a random value in this range.")]
        [SerializeField] Vector2 creakInterval = new(6f, 16f);
        [Tooltip("How far from you a creak happens (world units): a random value in this range.")]
        [SerializeField] Vector2 creakDistance = new(8f, 28f);

        [Tooltip("How often to check whether you are indoors (seconds).")]
        [SerializeField, Min(0.05f)] float areaCheckInterval = 0.5f;

        HS_Map map;
        float clockPitch, clockVolume, clockRange;
        bool indoors, midnight;
        int midnightSecondsLeft;
        float nextAreaCheck, nextCreak;

        void Start() {
            map = GetComponentInParent<HS_Map>();
            // The HUD canvas moves and scales with the screen; the clock belongs to the house.
            clock.transform.SetParent(map.transform, false);
            clock.transform.position = map.clockPosition;
            clockPitch = clock.pitch;
            clockVolume = clock.volume;
            clockRange = clock.maxDistance;
            clock.Play();
            wind.volume = windOutdoors;
            wind.Play();
            ScheduleCreak();
        }

        void OnDestroy() {
            if (clock != null) Destroy(clock.gameObject);
        }

        void Update() {
            Vector3? listener = ListenerPosition();
            if (Time.unscaledTime >= nextAreaCheck) {
                nextAreaCheck = Time.unscaledTime + areaCheckInterval;
                indoors = listener.HasValue && map.IsIndoors(listener.Value);
            }
            wind.volume = Mathf.MoveTowards(wind.volume, indoors ? windIndoors : windOutdoors, Mathf.Abs(windOutdoors - windIndoors) * Time.deltaTime / windFadeSeconds);
            TrackMidnight();
            if (Time.unscaledTime < nextCreak) return;
            ScheduleCreak();
            if (indoors && listener.HasValue && InRound() && TryCreakSpot(listener.Value, out Vector3 at)) GameSfx.PlayAt(creaks, at);
        }

        /// <summary>
        /// The Midnight event speaks through the foyer clock: it ticks faster and carries through the house while the
        /// event counts down, and strikes twelve when it runs out (not when a round ends early and cuts it short).
        /// </summary>
        void TrackMidnight() {
            bool now = controller != null && controller.ActiveEvent == HS_RoundEvent.Midnight;
            if (now) midnightSecondsLeft = controller.EventSecondsLeft;
            if (midnight && !now && midnightSecondsLeft <= 1 && InRound()) Strike();
            midnight = now;
            clock.pitch = now ? clockPitch * midnightTickPitch : clockPitch;
            clock.volume = now ? 1f : clockVolume;
            clock.maxDistance = now ? Mathf.Max(clockRange, midnightClockRange) : clockRange;
        }

        void Strike() {
            GameSfx.PlayAt(midnightBell, map.clockPosition);
            if (controller.LocalRole == HS_Role.Hider) {
                Color c = controller.midnightColor;
                ScreenFx.Flash(new Color(c.r, c.g, c.b, midnightFlashAlpha), 0.6f);
            }
        }

        bool InRound() => controller != null && controller.HasState && controller.Phase is HS_Phase.Hiding or HS_Phase.Seeking;

        /// <summary>A spot on your floor, some way off, that is inside a room (not the yard or mid-air).</summary>
        bool TryCreakSpot(Vector3 listener, out Vector3 at) {
            for (int attempt = 0; attempt < CreakSpotAttempts; attempt++) {
                Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(creakDistance.x, creakDistance.y);
                at = listener + new Vector3(dir.x, 0f, dir.y);
                if (map.IsIndoors(at)) return true;
            }
            at = default;
            return false;
        }

        const int CreakSpotAttempts = 4;

        void ScheduleCreak() => nextCreak = Time.unscaledTime + Random.Range(creakInterval.x, creakInterval.y);

        static Vector3? ListenerPosition() {
            if (LocalPlayer.Character != null) return LocalPlayer.Character.transform.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : null;
        }
    }
}
