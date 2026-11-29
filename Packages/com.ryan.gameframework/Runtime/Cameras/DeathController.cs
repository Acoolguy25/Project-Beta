using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using UnityEngine;

namespace RyanAssets.Cameras {
    /// <summary>
    /// The camera while the local character is dead: it backs up and rises from the body along the view it
    /// died with, then looks at it (the Cinemachine rotation composer on this mode does the looking). The
    /// way back is sphere-cast, so the camera stops short of walls and props instead of ending up inside
    /// them (it used to stay at the old eye, which a falling body could leave inside a tank or wall).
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

        static readonly RaycastHit[] hits = new RaycastHit[16];
        Transform anchor;

        public override void SetTarget(GameCharacter target) {
            base.SetTarget(target);
            anchor = target != null ? target.CharacterCamera : null;
        }

        public override void EnableCamera(Transform oldCamera, GameCameraType oldCameraType) {
            base.EnableCamera(oldCamera, oldCameraType);
            if (anchor != null) transform.position = ClearSpotBehind(anchor, transform.forward);
        }

        /// <summary>The spot <see cref="pullBack"/> behind and <see cref="rise"/> above <paramref name="body"/>, pulled in to the first thing in the way.</summary>
        Vector3 ClearSpotBehind(Transform body, Vector3 looking) {
            Vector3 back = Vector3.ProjectOnPlane(-looking, Vector3.up);
            if (back.sqrMagnitude < 1e-4f) back = -body.forward;
            Vector3 origin = body.position;
            Vector3 offset = back.normalized * pullBack + Vector3.up * rise;
            float distance = offset.magnitude;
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
            return origin + direction * free;
        }
    }
}
