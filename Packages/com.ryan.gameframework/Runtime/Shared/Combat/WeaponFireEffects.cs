#if !UNITY_SERVER
using RyanAssets.Client.ClientAudio;
using RyanAssets.Clients.ClientEffects;
#endif
using UnityEngine;

namespace RyanAssets.Shared.Combat {
    /// <summary>
    /// What a fired shot looks and sounds like on a client: muzzle flash, tracer, impact, report.
    /// <para>
    /// Lifted out of <c>ToolGunShared.VisualizeBulletLocally</c> so a turret's shot is drawn by the
    /// same code as a handheld gun's rather than by a second, slightly different effect. The whole
    /// body is compiled out of a dedicated-server build, which has no renderers or audio listener;
    /// callers can therefore invoke it unconditionally from shared code.
    /// </para>
    /// </summary>
    public static class WeaponFireEffects {
        /// <summary>
        /// Raised on a client each time a shot is shown, for the local player's shots and everyone
        /// else's alike (handheld guns, turrets, units): muzzle position, impact point, impact normal,
        /// and whether the shot struck something. Games hang their own juice on it (impact particles,
        /// hit sounds, shake). Never raised on a dedicated server.
        /// </summary>
#pragma warning disable CS0414 // never raised in a dedicated-server build
        public static event System.Action<Vector3, Vector3, Vector3, bool> ShotShown;
#pragma warning restore CS0414

        /// <summary>
        /// Whether <see cref="Play"/> draws the kit's plain tracer: true unless something holds a
        /// <see cref="SuppressDefaultTracer"/> claim. The impact spark is drawn either way.
        /// </summary>
        public static bool DrawDefaultTracer => tracerClaims == 0;

        static int tracerClaims;

        /// <summary>
        /// For a game that draws its own tracers from <see cref="ShotShown"/>: turns the kit's plain tracer off
        /// until the returned claim is disposed, so each shot shows one streak, not two. Claims are counted, so
        /// two owners never switch it back on under each other; disposing a claim twice does nothing.
        /// </summary>
        public static System.IDisposable SuppressDefaultTracer() {
            tracerClaims++;
            return new TracerClaim();
        }

        sealed class TracerClaim : System.IDisposable {
            bool released;

            public void Dispose() {
                if (released) return;
                released = true;
                tracerClaims = Mathf.Max(0, tracerClaims - 1);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() {
            ShotShown = null;
            tracerClaims = 0;
        }

        /// <summary>
        /// Plays one shot's presentation. <paramref name="impactPoint"/> is where the tracer ends,
        /// and <paramref name="hasImpact"/> is false for a shot that reached maximum range without
        /// striking anything, which should leave no impact spark.
        /// </summary>
        public static void Play(
            Vector3 muzzlePosition,
            Vector3 impactPoint,
            Vector3 impactNormal,
            bool hasImpact,
            ParticleSystem muzzleFlash = null,
            AudioSource audioSource = null,
            AudioClip fireAudio = null) {
#if !UNITY_SERVER
            if (muzzleFlash != null)
                muzzleFlash.Play();

            GunVisualEffects.VisualizeBullet(muzzlePosition, impactPoint, impactNormal, hasImpact, DrawDefaultTracer);

            if (fireAudio != null && audioSource != null && audioSource.isActiveAndEnabled)
                MusicService.CreateOneShot(audioSource, fireAudio);
            else if (fireAudio != null)
                MusicService.CreateOneShot(fireAudio, muzzlePosition);

            ShotShown?.Invoke(muzzlePosition, impactPoint, impactNormal, hasImpact);
#endif
        }

        /// <summary>Convenience overload for callers that still hold the raw trace result.</summary>
        public static void Play(
            Vector3 muzzlePosition,
            RaycastHit hit,
            ParticleSystem muzzleFlash = null,
            AudioSource audioSource = null,
            AudioClip fireAudio = null) {
            Play(muzzlePosition, hit.point, hit.normal, hit.collider != null,
                muzzleFlash, audioSource, fireAudio);
        }
    }
}
