using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using Unity.Cinemachine;
using UnityEngine;

namespace RyanAssets.Cameras {
    /// <summary>
    /// The camera while the local character is dead. With <see cref="holdStill"/> (the default) it backs up
    /// and rises from the body along the view it died with, then holds still looking at where the body fell
    /// (placement in <see cref="DeathCameraPlacement"/>). It does not track the body afterwards: a body that
    /// is hidden or moved on respawn used to drag the view round to face a wall. Without it, the mode's
    /// Cinemachine cameras follow and look at the body as every other mode does.
    /// </summary>
    public class DeathController : ICamera {
        [Tooltip("Place the camera once behind the body and hold it there. Off: Cinemachine follows and looks at the body.")]
        [SerializeField] bool holdStill = true;
        [Tooltip("Metres the camera backs away from the body, along the direction it was looking.")]
        [SerializeField, Min(0f)] float pullBack = 5f;
        [Tooltip("Metres the camera rises above the body's camera anchor.")]
        [SerializeField, Min(0f)] float rise = 2.5f;
        [Tooltip("Radius kept clear around the camera: it stops this far short of anything it would hit.")]
        [SerializeField, Min(0.05f)] float clearance = 0.4f;
        [Tooltip("What the camera may not pass through.")]
        [SerializeField] LayerMask blockers = Physics.DefaultRaycastLayers;
        [Tooltip("Most the view tips down towards the body (degrees).")]
        [SerializeField, Range(0f, 89f)] float maxPitch = 20f;
        [Tooltip("Closer than this (metres, along the ground) to the body, the camera is boxed in: it goes up over the body instead.")]
        [SerializeField, Min(0f)] float crampedDistance = 1.5f;
        [Tooltip("Boxed in: metres the camera rises over the body (stopping short of a ceiling).")]
        [SerializeField, Min(0f)] float crampedRise = 5f;
        [Tooltip("Boxed in: metres it also backs off along the roomiest side, so the view is not straight down.")]
        [SerializeField, Min(0f)] float crampedPullBack = 1.5f;
        [Tooltip("Boxed in: most the view tips down towards the body (degrees).")]
        [SerializeField, Range(0f, 89f)] float crampedMaxPitch = 55f;
        [Tooltip("A side with room for this share of the pull-back is good enough; otherwise the roomiest side wins.")]
        [SerializeField, Range(0.1f, 1f)] float roomyShare = 0.7f;
        [Tooltip("The placement starts at least this high (metres) over the ground under the body, so a body on the floor does not put the camera at floor level.")]
        [SerializeField, Min(0f)] float minHeight = 2.5f;

        [Tooltip("Keep turning (not moving) to follow the falling body, so it stays in frame.")]
        [SerializeField] bool followBody = true;
        [Tooltip("How fast the view turns after the body (higher is snappier).")]
        [SerializeField, Min(0.1f)] float followSharpness = 6f;
        [Tooltip("Metres below the body's camera anchor to aim at (the anchor is at head height; this frames the torso).")]
        [SerializeField, Min(0f)] float aimBelowAnchor = 0.8f;
        [Tooltip("Stop following once the body is this far (metres) from where it fell: a respawn moves or hides it.")]
        [SerializeField, Min(0.5f)] float followRange = 8f;

        Transform anchor;
        Vector3 fellAt;
        float pitchLimit;
        bool placed;

        DeathCameraPlacement.Settings Settings => new() {
            pullBack = pullBack, rise = rise, clearance = clearance, maxPitch = maxPitch, roomyShare = roomyShare, blockers = blockers, minHeight = minHeight,
        };

        /// <summary>Remembers the body's camera anchor. Holding still, no Cinemachine follow or look (see the class summary).</summary>
        public override void SetTarget(GameCharacter target) {
            if (!holdStill) {
                anchor = null;
                base.SetTarget(target);
                return;
            }
            anchor = target != null ? target.CharacterCamera : null;
            foreach (var cinemachine in GetComponentsInChildren<CinemachineCamera>(true))
                cinemachine.LookAt = cinemachine.Follow = null;
        }

        public override void EnableCamera(Transform oldCamera, GameCameraType oldCameraType) {
            base.EnableCamera(oldCamera, oldCameraType);
            if (anchor == null) return;
            DeathCameraPlacement.Settings settings = Settings;
            Vector3 body = DeathCameraPlacement.Lifted(anchor.position, anchor.root, settings);
            Vector3 spot = DeathCameraPlacement.ClearSpotBehind(body, transform.forward, anchor.forward, anchor.root, settings, out Vector3 side);
            // Boxed in (the camera could barely leave the body): a pull-back there showed only the wall beside
            // it, so rise over the body instead and look down at it from just off the roomiest side.
            bool cramped = Vector3.ProjectOnPlane(body - spot, Vector3.up).magnitude < crampedDistance;
            if (cramped) {
                settings.pullBack = crampedPullBack;
                settings.rise = crampedRise;
                spot = DeathCameraPlacement.ClearSpotAlong(body, side, anchor.root, settings, out _);
            }
            fellAt = anchor.position;
            pitchLimit = cramped ? crampedMaxPitch : maxPitch;
            placed = true;
            transform.position = spot;
            transform.rotation = cramped
                ? DeathCameraPlacement.ViewOver(spot, anchor.position, side, crampedMaxPitch)
                : DeathCameraPlacement.ViewOver(spot, body, transform.forward, maxPitch);
        }

        public override void DisableCamera(Transform newCamera, GameCameraType newCameraType) {
            base.DisableCamera(newCamera, newCameraType);
            placed = false;
        }

        /// <summary>Turns after the ragdoll as it falls (the camera itself stays put), until a respawn moves the body away.</summary>
        void LateUpdate() {
            if (!followBody || !placed || anchor == null || !anchor.gameObject.activeInHierarchy) return;
            if ((anchor.position - fellAt).sqrMagnitude > followRange * followRange) {
                placed = false;
                return;
            }
            Vector3 aim = anchor.position + Vector3.down * aimBelowAnchor;
            Quaternion want = DeathCameraPlacement.ViewOver(transform.position, aim, transform.forward, pitchLimit);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        }
    }
}
