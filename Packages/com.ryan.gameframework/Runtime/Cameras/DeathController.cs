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
        [Tooltip("Most the view tips down towards the body (degrees); steep enough to keep a body on the floor in frame from the raised spot.")]
        [SerializeField, Range(0f, 89f)] float maxPitch = 55f;
        [Tooltip("Closer than this (metres, along the ground) to the body, the camera is boxed in: it goes up over the body instead.")]
        [SerializeField, Min(0f)] float crampedDistance = 1.5f;
        [Tooltip("Boxed in: metres the camera rises over the body (stopping short of a ceiling).")]
        [SerializeField, Min(0f)] float crampedRise = 5f;
        [Tooltip("Boxed in: metres it also backs off along the roomiest side, so the view is not straight down.")]
        [SerializeField, Min(0f)] float crampedPullBack = 1.5f;
        [Tooltip("Boxed in: most the view tips down towards the body (degrees). Steeper than maxPitch, since the camera is right over the body.")]
        [SerializeField, Range(0f, 89f)] float crampedMaxPitch = 70f;
        [Tooltip("A side with room for this share of the pull-back is good enough; otherwise the roomiest side wins.")]
        [SerializeField, Range(0.1f, 1f)] float roomyShare = 0.7f;
        [Tooltip("The placement starts at least this high (metres) over the ground under the body, so a body on the floor does not put the camera at floor level.")]
        [SerializeField, Min(0f)] float minHeight = 2.5f;

        [Tooltip("Keep turning (not moving) to follow the falling body, so it stays in frame.")]
        [SerializeField] bool followBody = true;
        [Tooltip("How fast the view turns after the body (higher is snappier).")]
        [SerializeField, Min(0.1f)] float followSharpness = 6f;
        [Tooltip("With no visible mesh to frame, aim this many metres below the body's camera anchor (head height).")]
        [SerializeField, Min(0f)] float aimBelowAnchor = 0.8f;
        [Tooltip("Once the body comes to rest this far (metres) from where the camera was placed, the camera is placed again over it, " +
                 "so a ragdoll that slid down a slope or off a ledge is not left out of view. Kept at least 0.5 m above crampedDistance.")]
        [SerializeField, Min(0.5f)] float followRange = 8f;
        [Tooltip("Once the body comes to rest more than this many degrees below where the view can tip (its pitch limit), the " +
                 "camera is placed again over it, so a ragdoll that slid under the camera does not sit at the bottom edge. " +
                 "At most once per death, so a cramped spot cannot keep moving the camera.")]
        [SerializeField, Range(0f, 45f)] float belowViewPitch = 12f;
        [Tooltip("The body counts as at rest (so the camera may be placed again) below this speed, in metres per second. " +
                 "Kept at most half of teleportSpeed.")]
        [SerializeField, Min(0.1f)] float settleSpeed = 2f;
        [Tooltip("A body moving faster than this (metres per second) was teleported by a respawn, not knocked: the camera stops following it.")]
        [SerializeField, Min(1f)] float teleportSpeed = 120f;

        /// <summary>settleSpeed is kept to at most this share of teleportSpeed, and followRange this many metres above crampedDistance.</summary>
        const float SettleShareOfTeleport = 0.5f, FollowMarginOverCramped = 0.5f;

        void OnValidate() {
            // A body has to be able to settle without counting as teleported, and re-placing inside the cramped range
            // would re-place the camera every frame.
            settleSpeed = Mathf.Min(settleSpeed, teleportSpeed * SettleShareOfTeleport);
            followRange = Mathf.Max(followRange, crampedDistance + FollowMarginOverCramped);
        }

        Transform anchor, character;
        /// <summary>The dead character: once it is alive again (respawned) the camera stops following it.</summary>
        GameCharacter deadCharacter;
        readonly System.Collections.Generic.List<SkinnedMeshRenderer> skins = new();
        readonly System.Collections.Generic.List<Renderer> bodyRenderers = new();
        Vector3 fellAt, lastSeen;
        float pitchLimit;
        bool placed;
        /// <summary>The camera was already placed again this death for a body below the view: it is not done twice.</summary>
        bool reframed;

        DeathCameraPlacement.Settings Settings => new() {
            pullBack = pullBack, rise = rise, clearance = clearance, maxPitch = maxPitch, roomyShare = roomyShare, blockers = blockers, minHeight = minHeight,
        };

        /// <summary>Remembers the body's camera anchor. Holding still, no Cinemachine follow or look (see the class summary).</summary>
        public override void SetTarget(GameCharacter target) {
            if (!holdStill) {
                anchor = null;
                character = null;
                deadCharacter = null;
                base.SetTarget(target);
                return;
            }
            anchor = target != null ? target.CharacterCamera : null;
            character = target != null ? target.transform : null;
            deadCharacter = target;
            foreach (var cinemachine in GetComponentsInChildren<CinemachineCamera>(true))
                cinemachine.LookAt = cinemachine.Follow = null;
        }

        public override void EnableCamera(Transform oldCamera, GameCameraType oldCameraType) {
            base.EnableCamera(oldCamera, oldCameraType);
            if (anchor == null) return;
            // The character's own meshes only: its root may be a container shared with other players. Without a
            // character transform (a target set before this field existed) the anchor's children are the best guess.
            Transform own = character != null ? character : anchor;
            own.GetComponentsInChildren(skins);
            own.GetComponentsInChildren(bodyRenderers);
            reframed = false;
            Place(transform.forward);
        }

        /// <summary>Puts the camera behind and above the body, looking along <paramref name="looking"/>, and aims it at the body.</summary>
        void Place(Vector3 looking) {
            DeathCameraPlacement.Settings settings = Settings;
            Vector3 body = DeathCameraPlacement.Lifted(anchor.position, anchor.root, settings);
            Vector3 spot = DeathCameraPlacement.ClearSpotBehind(body, looking, anchor.forward, anchor.root, settings, out Vector3 side);
            // Boxed in (the camera could barely leave the body): a pull-back there showed only the wall beside
            // it, so rise over the body instead and look down at it from just off the roomiest side.
            bool cramped = DeathCameraPlacement.IsCramped(body, spot, crampedDistance);
            if (cramped) {
                settings.pullBack = crampedPullBack;
                settings.rise = crampedRise;
                spot = DeathCameraPlacement.ClearSpotAlong(body, side, anchor.root, settings, out _);
            }
            fellAt = lastSeen = anchor.position;
            pitchLimit = cramped ? crampedMaxPitch : maxPitch;
            placed = true;
            transform.position = spot;
            transform.rotation = DeathCameraPlacement.ViewOver(spot, BodyCentre(), cramped ? side : looking, pitchLimit);
        }

        public override void DisableCamera(Transform newCamera, GameCameraType newCameraType) {
            base.DisableCamera(newCamera, newCameraType);
            placed = false;
        }

        /// <summary>
        /// The middle of the body: the skeleton's root bone (the hips) when it is skinned, since a ragdoll's
        /// skinned bounds stay sized for the standing pose and sit metres above a body lying on the floor
        /// (the view aimed over the body and left it at the bottom edge). Otherwise the middle
        /// of its visible meshes, or a point under the anchor (head height) when none is drawn.
        /// </summary>
        Vector3 BodyCentre() {
            // The largest skinned mesh is the body; a first-person arms or held-item mesh is smaller. Local bounds,
            // not world ones: a ragdoll's world bounds stay sized for the standing pose, but both rank the same.
            SkinnedMeshRenderer body = null;
            float bodySize = 0f;
            foreach (SkinnedMeshRenderer skin in skins) {
                if (skin == null || skin.rootBone == null || !skin.gameObject.activeInHierarchy) continue;
                float size = skin.localBounds.size.sqrMagnitude;
                if (size > bodySize) {
                    body = skin;
                    bodySize = size;
                }
            }
            if (body != null) return body.rootBone.position;
            bool any = false;
            Bounds bounds = default;
            foreach (Renderer part in bodyRenderers) {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy || part is ParticleSystemRenderer) continue;
                if (any) bounds.Encapsulate(part.bounds);
                else {
                    bounds = part.bounds;
                    any = true;
                }
            }
            return any ? bounds.center : anchor.position + Vector3.down * aimBelowAnchor;
        }

        /// <summary>
        /// Turns after the ragdoll as it falls (the camera itself stays put); a body that comes to rest out of range or below the view gets
        /// the camera placed again over it, and one that is alive again (or was teleported) is left alone (see <see cref="DeathCameraPlacement.NextFollow"/>).
        /// </summary>
        void LateUpdate() {
            if (!followBody || !placed || anchor == null || !anchor.gameObject.activeInHierarchy) return;
            Vector3 now = anchor.position;
            bool revived = deadCharacter != null && !deadCharacter.IsDead;
            Vector3 aim = BodyCentre();
            bool belowView = !reframed && DeathCameraPlacement.PitchTo(transform.position, aim) > pitchLimit + belowViewPitch;
            DeathCameraPlacement.Follow step = DeathCameraPlacement.NextFollow(fellAt, lastSeen, now, Time.deltaTime, revived: revived,
                belowView: belowView, followRange, teleportSpeed, settleSpeed);
            lastSeen = now;
            if (step == DeathCameraPlacement.Follow.Stop) {
                placed = false;
                return;
            }
            if (step == DeathCameraPlacement.Follow.Replace) {
                reframed |= belowView;
                Place(transform.forward);
                aim = BodyCentre();
            }
            Quaternion want = DeathCameraPlacement.ViewOver(transform.position, aim, transform.forward, pitchLimit);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        }
    }
}
