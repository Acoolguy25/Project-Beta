using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using Unity.Cinemachine;
using UnityEngine;

namespace RyanAssets.Cameras {
    /// <summary>
    /// The camera while the local character is dead: it backs up and rises from the body along the view it
    /// died with, then holds still looking at where the body fell. The way back is checked both ways (a
    /// sphere cast out from the body, and a ray back from the chosen spot, which catches walls the cast
    /// starts inside), so the camera stops short of walls and props instead of ending up inside or behind
    /// them. It does not track the body afterwards: a body that is hidden or moved on respawn used to drag
    /// the view round to face a wall.
    /// </summary>
    public class DeathController : ICamera {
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
        [Tooltip("Closer than this (metres, along the ground) to the body, the camera faces away from the wall it is boxed in by.")]
        [SerializeField, Min(0f)] float crampedDistance = 1.5f;
        [Tooltip("A side with room for this share of the pull-back is good enough; otherwise the roomiest side wins.")]
        [SerializeField, Range(0.1f, 1f)] float roomyShare = 0.7f;

        static readonly RaycastHit[] hits = new RaycastHit[16];
        Transform anchor;

        /// <summary>Remembers the body's camera anchor; no Cinemachine follow or look (see the class summary).</summary>
        public override void SetTarget(GameCharacter target) {
            anchor = target != null ? target.CharacterCamera : null;
            foreach (var cinemachine in GetComponentsInChildren<CinemachineCamera>(true))
                cinemachine.LookAt = cinemachine.Follow = null;
        }

        public override void EnableCamera(Transform oldCamera, GameCameraType oldCameraType) {
            base.EnableCamera(oldCamera, oldCameraType);
            if (anchor == null) return;
            Vector3 body = anchor.position;
            Vector3 spot = ClearSpotBehind(anchor, transform.forward, out Vector3 side);
            transform.position = spot;
            // Boxed in (the camera could barely leave the body): face out along the roomiest side instead,
            // since looking back at the body from there shows only the wall beside it.
            bool cramped = Vector3.ProjectOnPlane(body - spot, Vector3.up).magnitude < crampedDistance;
            transform.rotation = cramped ? ViewOver(spot, spot + side, side) : ViewOver(spot, body, transform.forward);
        }

        /// <summary>
        /// Faces where the body fell, tipped down no more than <see cref="maxPitch"/>, so the view keeps the
        /// horizon and the fight around the body instead of a close-up of the floor.
        /// </summary>
        Quaternion ViewOver(Vector3 spot, Vector3 body, Vector3 fallback) {
            Vector3 toBody = body - spot;
            Vector3 flat = Vector3.ProjectOnPlane(toBody, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(fallback, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            float pitch = Mathf.Atan2(-toBody.y, Mathf.Max(1e-3f, flat.magnitude)) * Mathf.Rad2Deg;
            return Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(Mathf.Clamp(pitch, 0f, maxPitch), 0f, 0f);
        }

        /// <summary>
        /// The spot <see cref="pullBack"/> behind and <see cref="rise"/> above <paramref name="body"/>. When something
        /// is in the way it tries the other sides (45 degrees apart, nearest to straight behind first) and
        /// takes the first with room for most of the pull-back, or else the roomiest.
        /// </summary>
        Vector3 ClearSpotBehind(Transform body, Vector3 looking, out Vector3 bestSide) {
            Vector3 back = Vector3.ProjectOnPlane(-looking, Vector3.up);
            if (back.sqrMagnitude < 1e-4f) back = -body.forward;
            back.Normalize();
            Vector3 best = body.position;
            bestSide = back;
            float bestShare = -1f;
            foreach (float turn in SearchTurns) {
                Vector3 side = Quaternion.AngleAxis(turn, Vector3.up) * back;
                Vector3 spot = ClearSpotAlong(body, side, out float share);
                if (share >= roomyShare) {
                    bestSide = side;
                    return spot;
                }
                if (share > bestShare) {
                    bestShare = share;
                    best = spot;
                    bestSide = side;
                }
            }
            return best;
        }

        static readonly float[] SearchTurns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        /// <summary>The pull-back along <paramref name="side"/>, stopped short of the first thing in the way; <paramref name="share"/> is how much of it was free.</summary>
        Vector3 ClearSpotAlong(Transform body, Vector3 side, out float share) {
            Vector3 origin = body.position;
            Vector3 offset = side * pullBack + Vector3.up * rise;
            float distance = offset.magnitude;
            share = 1f;
            if (distance < 1e-3f) return origin;
            Vector3 direction = offset / distance;
            float free = distance;
            Transform own = body.root;
            int count = Physics.SphereCastNonAlloc(origin, clearance, direction, hits, distance, blockers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                // Skip the body itself, and anything the cast started inside (distance 0 says nothing useful).
                if (hits[i].transform.root == own || hits[i].distance <= 0f) continue;
                free = Mathf.Min(free, hits[i].distance);
            }
            // Back from the spot to the body: a face the cast started behind (the body against a wall, or
            // inside a one-sided mesh collider) still blocks the view, so stop short of the nearest one.
            Vector3 spot = origin + direction * free;
            count = Physics.RaycastNonAlloc(spot, -direction, hits, free, blockers, QueryTriggerInteraction.Ignore);
            float nearest = free;
            for (int i = 0; i < count; i++)
                if (hits[i].transform.root != own) nearest = Mathf.Min(nearest, free - hits[i].distance);
            if (nearest < free) free = Mathf.Max(0f, nearest - clearance);
            share = free / distance;
            return origin + direction * free;
        }
    }
}
