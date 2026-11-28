using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// A character as a client-only puppet: a model and its walk, posed by cutscenes (the priest, Mara) and by the
    /// apparitions that are not really there. It never collides and is never networked.
    /// </summary>
    public sealed class CH_Puppet : MonoBehaviour {
        public Animator animator;
        [Tooltip("Its tread, played at its feet by the walk animation's footstep events.")]
        public SfxSound footstep = new();
        [Tooltip("A dim light on the face, so it reads in the dark; on only while the puppet is visible.")]
        public Light faceLight;
        [Tooltip("How far below its mark it starts when it rises out of the water, and sinks when it is dragged under.")]
        [SerializeField, Min(0f)] float riseDepth = 2.2f;
        [SerializeField, Min(0.1f)] float walkAnimationSpeed = 2.2f;
        [SerializeField, Min(0.1f)] float lungeAnimationSpeed = 7f;
        [Tooltip("Fraction of a Sink shot it stands before it is pulled toward its target and under.")]
        [SerializeField, Range(0f, 1f)] float sinkStart = 0.15f;
        [Tooltip("Fraction of a Rise shot by which it is fully out of the water (it drifts toward its target for the rest).")]
        [SerializeField, Range(0.1f, 1f)] float riseEnd = 0.625f;
        [Tooltip("Fraction of a Lunge shot it holds still, gathering, before it springs.")]
        [SerializeField, Range(0f, 1f)] float lungeStart = 0.35f;
        [Tooltip("Fraction of a Lunge shot the spring itself takes.")]
        [SerializeField, Range(0.05f, 1f)] float lungeLength = 0.4f;

        [Tooltip("Where the elbow points when a hand reaches for something (in the puppet's own frame): down and out.")]
        [SerializeField] Vector3 elbowPole = new(0.6f, -1f, -0.4f);
        [Tooltip("At the helm she bends from the waist to the low tiller, legs straight: how far forward and toward her right hand (degrees).")]
        [SerializeField, Range(0f, 70f)] float helmLean = 60f, helmSideLean = 5f;
        [Tooltip("How much of that bend her neck takes back, so she still looks ahead over the bow (0 to 1).")]
        [SerializeField, Range(0f, 1f)] float helmHeadUp = 0.8f;
        [Tooltip("How far (degrees) the right hand's fingers curl round the tiller at the helm.")]
        [SerializeField, Range(0f, 120f)] float gripCurl = 80f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        Renderer[] renderers;
        Transform handTarget;
        bool atHelm;
        // The right hand's fingers, curled round the tiller at the helm and put back after.
        Transform[] fingers = new Transform[0];
        Quaternion[] fingerRest;
        Vector3[] fingerRestAt;

        public bool Visible { get; private set; }

        void Awake() {
            renderers = GetComponentsInChildren<Renderer>(true);
            var grip = new System.Collections.Generic.List<Transform>();
            foreach (Transform part in GetComponentsInChildren<Transform>(true)) {
                if (part.name.StartsWith(FingerPrefix)) grip.Add(part);
            }
            fingers = grip.ToArray();
            fingerRest = new Quaternion[fingers.Length];
            fingerRestAt = new Vector3[fingers.Length];
            for (int i = 0; i < fingers.Length; i++) { fingerRest[i] = fingers[i].localRotation; fingerRestAt[i] = fingers[i].localPosition; }
            Hide();
        }

        public void Hide() {
            handTarget = null;
            atHelm = false;
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer part in renderers) part.enabled = false;
            if (faceLight != null) faceLight.enabled = false;
            Visible = false;
        }

        /// <summary>Stands it at <paramref name="position"/>, facing <paramref name="facing"/>.</summary>
        public void Place(Vector3 position, Vector3 facing, float animationSpeed = 0f) {
            if (!Visible) {
                foreach (Renderer part in renderers) part.enabled = true;
                if (faceLight != null) faceLight.enabled = true;
                Visible = true;
            }
            facing.y = 0f;
            transform.SetPositionAndRotation(position, facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing) : transform.rotation);
            if (animator == null) return;
            animator.SetBool(GroundedId, true);
            animator.SetFloat(SpeedId, animationSpeed);
            animator.SetFloat(MotionSpeedId, animationSpeed > 0f ? 1f : 0f);
        }

        // Animation events from the shared walk clips (a networked character's CharacterAnimator handles them there).
        public void OnFootstep(AnimationEvent animationEvent) {
            if (Visible && animationEvent.animatorClipInfo.weight > 0.5f && footstep.HasClips) GameSfx.PlayAt(footstep, transform.position);
        }

        public void OnLand(AnimationEvent animationEvent) { }

        // After the animator: the right arm reaches for the hand target (a two-bone reach, elbow down and out).
        void LateUpdate() {
            for (int i = 0; i < fingers.Length; i++) fingers[i].SetLocalPositionAndRotation(fingerRestAt[i], fingerRest[i]);
            if (!Visible || handTarget == null || animator == null || !animator.isHuman) return;
            if (atHelm) Bend();
            Reach(animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                animator.GetBoneTransform(HumanBodyBones.RightHand), handTarget.position, transform.TransformDirection(elbowPole));
            if (atHelm) Grip(handTarget.position);
        }

        /// <summary>
        /// Closes the hand round <paramref name="grip"/>: the tiller runs fore and aft beside her, so every finger curls about
        /// her forward axis, from its knuckle, round the side of the tiller the grip is on (under it, toward her, if level).
        /// </summary>
        void Grip(Vector3 grip) {
            if (fingers.Length == 0) return;
            Vector3 knuckles = Vector3.zero;
            foreach (Transform finger in fingers) knuckles += Knuckle(finger);
            knuckles /= fingers.Length;
            float angle = Vector3.Dot(grip - knuckles, transform.right) > 0f ? gripCurl : -gripCurl;
            foreach (Transform finger in fingers) finger.RotateAround(Knuckle(finger), transform.forward, angle);
        }

        /// <summary>A finger is a capsule along its own up, as long as twice its y scale: its knuckle is the top end.</summary>
        static Vector3 Knuckle(Transform finger) => finger.position - finger.up * (finger.lossyScale.y - finger.lossyScale.x * 0.5f);

        /// <summary>
        /// Bends her forward from the waist and toward her right hand by <see cref="helmLean"/> and <see cref="helmSideLean"/>,
        /// legs straight under the coat, her neck taking back <see cref="helmHeadUp"/> of it so she looks ahead: low enough for the right hand to reach a tiller at knee height.
        /// </summary>
        void Bend() {
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine), neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(helmLean, transform.right) * Quaternion.AngleAxis(-helmSideLean, transform.forward) * spine.rotation;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-helmLean * helmHeadUp, transform.right) * neck.rotation;
        }

        /// <summary>The right hand's finger pieces are named with this (built by CH_Authoring.BuildMaraActor).</summary>
        public const string FingerPrefix = nameof(HumanBodyBones.RightHand) + " finger";

        /// <summary>Bends <paramref name="upper"/> and <paramref name="lower"/> so <paramref name="hand"/> ends on <paramref name="goal"/>, or as near as the arm reaches.</summary>
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 goal, Vector3 pole) {
            if (upper == null || lower == null || hand == null) return;
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
            Vector3 toGoal = goal - upper.position;
            float distance = Mathf.Clamp(toGoal.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
            Vector3 direction = toGoal.normalized;
            Vector3 bendAxis = Vector3.Cross(direction, pole);
            if (bendAxis.sqrMagnitude < 1e-6f) bendAxis = Vector3.Cross(direction, Vector3.up);
            float shoulder = Mathf.Acos(Mathf.Clamp((a * a + distance * distance - b * b) / (2f * a * distance), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 elbow = upper.position + Quaternion.AngleAxis(-shoulder, bendAxis.normalized) * direction * a;
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, upper.position + direction * distance - lower.position) * lower.rotation;
        }

        /// <summary>Poses it on <paramref name="mark"/> (moving toward <paramref name="target"/>) <paramref name="progress"/> (0 to 1) through a shot.</summary>
        public void Animate(Transform mark, Transform target, CH_CutsceneSet.ActorPose pose, float progress) {
            if (mark == null || pose == CH_CutsceneSet.ActorPose.Hidden) { if (Visible) Hide(); return; }
            Vector3 start = mark.position;
            Vector3 end = target != null ? target.position : start;
            Vector3 facing = target != null && (end - start).sqrMagnitude > 0.01f ? end - start : mark.forward;
            handTarget = null;
            atHelm = pose == CH_CutsceneSet.ActorPose.Helm;
            switch (pose) {
                case CH_CutsceneSet.ActorPose.Stand:
                    Place(start, mark.forward);
                    break;
                case CH_CutsceneSet.ActorPose.Helm:
                    Place(start, mark.forward);
                    handTarget = target;
                    break;
                case CH_CutsceneSet.ActorPose.Walk:
                    Place(Vector3.Lerp(start, end, progress), facing, walkAnimationSpeed);
                    break;
                case CH_CutsceneSet.ActorPose.Rise:
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / riseEnd));
                    Place(Vector3.Lerp(start, end, progress) + Vector3.down * (riseDepth * (1f - rise)), facing);
                    break;
                case CH_CutsceneSet.ActorPose.Lunge:
                    float lunge = Mathf.Clamp01((progress - lungeStart) / lungeLength);
                    Place(Vector3.Lerp(start, end, lunge * lunge), facing, lunge > 0f && lunge < 1f ? lungeAnimationSpeed : 0f);
                    break;
                case CH_CutsceneSet.ActorPose.Sink:
                    // Facing what pulls it, dragged backwards off its feet and under.
                    float pulled = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sinkStart, 1f, progress));
                    Place(Vector3.Lerp(start, end, pulled) + Vector3.down * (riseDepth * pulled * pulled), mark.forward, pulled > 0f && pulled < 1f ? walkAnimationSpeed : 0f);
                    break;
            }
        }
    }
}
