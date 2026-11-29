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
        [Tooltip("Where the steering elbow points at the helm: down and back along her side, not winged out.")]
        [SerializeField] Vector3 helmElbowPole = new(0.15f, -1f, -0.6f);
        [Tooltip("How far (degrees) a free hand's fingers curl at each joint, so it hangs relaxed with its palm to her thigh.")]
        [SerializeField, Range(0f, 60f)] float restCurl = 18f;
        [Tooltip("At the helm she bends from the waist only as far as her right hand needs to reach the tiller (degrees), never past this.")]
        [SerializeField, Range(0f, 70f)] float helmMaxLean = 45f;
        [Tooltip("And this far toward her right hand (degrees).")]
        [SerializeField, Range(0f, 30f)] float helmSideLean = 5f;
        [Tooltip("How much of that bend she takes back above the shoulders, so she still looks ahead over the bow (0 to 1).")]
        [SerializeField, Range(0f, 1f)] float helmHeadUp = 0.8f;
        [Tooltip("The neck's share of that look-up; the head turns the rest, so the neck stays inside her collar (0 to 1).")]
        [SerializeField, Range(0f, 1f)] float helmNeckShare = 0.35f;
        [Tooltip("Radius of the tiller extension's grip (metres): her palm rests on it and her fingers close round it. Set by the story set's builder.")]
        [SerializeField, Min(0.005f)] float gripRadius = 0.025f;
        internal float GripRadius => gripRadius;
        [Tooltip("How far out past the grip's middle her knuckles sit, as a fraction of its radius (1: over its far edge).")]
        [SerializeField, Range(0f, 1.5f)] float knucklesOver = 0.9f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        Renderer[] renderers;
        Transform handTarget;
        bool atHelm;
        // The hands' finger and thumb joints, put back to rest every frame before the right hand closes round the tiller.
        Transform[] joints = new Transform[0];
        Quaternion[] jointRest;
        // The right hand's fingers: knuckle, middle joint and tip, curled round the tiller at the helm.
        (Transform knuckle, Transform joint, Transform tip)[] fingers = new (Transform, Transform, Transform)[0];
        (Transform knuckle, Transform joint, Transform tip) thumb;
        Transform palm;
        // The left hand, which always hangs free.
        (Transform knuckle, Transform joint, Transform tip)[] leftFingers = new (Transform, Transform, Transform)[0];
        Transform leftPalm, leftThumb;

        public bool Visible { get; private set; }

        void Awake() => Initialise();

        /// <summary>Finds its parts (what Awake does; edit-mode callers, which get no Awake, call it themselves).</summary>
        internal void Initialise() {
            renderers = GetComponentsInChildren<Renderer>(true);
            var jointList = new System.Collections.Generic.List<Transform>();
            var grip = new System.Collections.Generic.List<(Transform, Transform, Transform)>();
            var free = new System.Collections.Generic.List<(Transform, Transform, Transform)>();
            foreach (Transform part in GetComponentsInChildren<Transform>(true)) {
                if (part.name == FingerJoint || part.name.Contains(FingerKnuckle) || part.name.Contains(ThumbKnuckle)) jointList.Add(part);
                if (part.name.StartsWith(RightFingerPrefix) && TipOf(part) is Transform tip) grip.Add((part, tip.parent, tip));
                if (part.name == RightPalm) palm = part;
                if (part.name == RightThumb && TipOf(part) is Transform thumbTip) thumb = (part, thumbTip.parent, thumbTip);
                if (part.name.StartsWith(LeftFingerPrefix) && TipOf(part) is Transform leftTip) free.Add((part, leftTip.parent, leftTip));
                if (part.name == LeftPalm) leftPalm = part;
                if (part.name == LeftThumb) leftThumb = TipOf(part);
            }
            joints = jointList.ToArray();
            jointRest = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) jointRest[i] = joints[i].localRotation;
            fingers = grip.ToArray();
            leftFingers = free.ToArray();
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
        void LateUpdate() => Pose();

        /// <summary>Lays the reach (and at the helm, the bend and the grip) over the animator's pose for this frame.</summary>
        internal void Pose() {
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = jointRest[i];
            if (!Visible || animator == null || !animator.isHuman) return;
            Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Relax(animator.GetBoneTransform(HumanBodyBones.LeftHand), leftPalm, leftFingers, leftThumb, -1f);
            bool gripping = atHelm && handTarget != null && fingers.Length > 0 && palm != null && thumb.tip != null;
            if (!gripping) Relax(hand, palm, fingers, thumb.tip, 1f);
            if (handTarget == null) return;
            if (!gripping) {
                Reach(upper, lower, hand, handTarget.position, transform.TransformDirection(elbowPole));
                return;
            }
            // The hand turned palm down onto the grip, fingers pointing out across it, and the wrist placed so the knuckles sit
            // over its far edge with the palm on top of it; she bends only as far as her arm needs to get there.
            Quaternion handAtGrip = HandOverTiller(hand);
            Vector3 wristGoal = WristOverTiller(hand, handAtGrip, handTarget.position);
            Bend(LeanToReach(upper, lower, hand, wristGoal));
            Reach(upper, lower, hand, wristGoal, transform.TransformDirection(helmElbowPole));
            hand.rotation = handAtGrip;
            foreach (var finger in fingers) Wrap(finger, handTarget.position, 1f);
            Wrap(thumb, handTarget.position, -1f); // the thumb closes round the near side
        }

        /// <summary>
        /// A free hand, hanging relaxed: turned about its fingers so the palm faces her thigh (<paramref name="side"/> 1 for the
        /// right hand, -1 for the left), the fingers curled a little at each joint.
        /// </summary>
        void Relax(Transform hand, Transform handPalm, (Transform knuckle, Transform joint, Transform tip)[] digits, Transform thumbTip, float side) {
            if (hand == null || handPalm == null || thumbTip == null || digits.Length == 0) return;
            Vector3 along = Vector3.zero;
            foreach (var digit in digits) along += digit.tip.position - digit.knuckle.position;
            along.Normalize();
            Vector3 inside = Vector3.ProjectOnPlane(handPalm.forward, along).normalized;
            if (Vector3.Dot(inside, thumbTip.position - handPalm.position) < 0f) inside = -inside;
            Vector3 thigh = Vector3.ProjectOnPlane(-transform.right * side, along);
            if (thigh.sqrMagnitude < 1e-4f) return;
            hand.rotation = Quaternion.FromToRotation(inside, thigh.normalized) * hand.rotation;
            Vector3 curlAxis = Vector3.Cross(along, thigh).normalized;
            foreach (var digit in digits) {
                digit.knuckle.rotation = Quaternion.AngleAxis(restCurl, curlAxis) * digit.knuckle.rotation;
                digit.joint.rotation = Quaternion.AngleAxis(restCurl, curlAxis) * digit.joint.rotation;
            }
        }

        /// <summary>The tip mark of a finger or thumb, under its middle joint (null if it has none).</summary>
        static Transform TipOf(Transform knuckle) {
            Transform joint = knuckle.Find(FingerJoint);
            return joint != null ? joint.Find(FingerTip) : null;
        }

        /// <summary>
        /// The grip's frame, from the hand target: it runs along the target's forward; its top (where the palm rests) is the
        /// side facing most nearly up; out across it is toward her right.
        /// </summary>
        Vector3 TillerAxis => handTarget.forward;
        Vector3 OverTiller {
            get {
                Vector3 over = Vector3.ProjectOnPlane(Vector3.up, TillerAxis);
                return over.sqrMagnitude > 1e-4f ? over.normalized : -transform.forward; // an upright grip: the palm on its back
            }
        }
        Vector3 AcrossTiller {
            get {
                Vector3 across = Vector3.Cross(OverTiller, TillerAxis).normalized;
                return Vector3.Dot(across, transform.right) >= 0f ? across : -across;
            }
        }

        Vector3 FingerDirection() {
            Vector3 sum = Vector3.zero;
            foreach (var finger in fingers) sum += finger.tip.position - finger.knuckle.position;
            return sum.normalized;
        }

        Vector3 Knuckles() {
            Vector3 sum = Vector3.zero;
            foreach (var finger in fingers) sum += finger.knuckle.position;
            return sum / fingers.Length;
        }

        /// <summary>
        /// The world rotation that turns the (resting, straight-fingered) hand palm down onto the grip with its fingers pointing out
        /// across it. The palm's inside is its thin side toward the thumb.
        /// </summary>
        Quaternion HandOverTiller(Transform hand) {
            Vector3 along = FingerDirection();
            Vector3 inside = Vector3.ProjectOnPlane(palm.forward, along).normalized;
            if (Vector3.Dot(inside, thumb.tip.position - palm.position) < 0f) inside = -inside;
            Quaternion now = Quaternion.LookRotation(along, -inside), wanted = Quaternion.LookRotation(AcrossTiller, OverTiller);
            return wanted * Quaternion.Inverse(now) * hand.rotation;
        }

        /// <summary>Where the wrist must be for the knuckles to sit over the grip's far edge, the palm resting on top of it.</summary>
        Vector3 WristOverTiller(Transform hand, Quaternion handAtGrip, Vector3 grip) {
            Quaternion turn = handAtGrip * Quaternion.Inverse(hand.rotation);
            Vector3 knucklesFromWrist = turn * (Knuckles() - hand.position);
            float palmHalfThickness = palm.lossyScale.z * 0.5f;
            Vector3 knuckles = grip + AcrossTiller * (gripRadius * knucklesOver) + OverTiller * (gripRadius + palmHalfThickness);
            return knuckles - knucklesFromWrist;
        }

        /// <summary>The least forward bend (in steps, up to <see cref="helmMaxLean"/>) that brings the shoulder within the arm's reach of <paramref name="wristGoal"/>.</summary>
        float LeanToReach(Transform upper, Transform lower, Transform hand, Vector3 wristGoal) {
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (spine == null) return 0f;
            float arm = (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)) * ArmStretch;
            for (float lean = 0f; lean < helmMaxLean; lean += LeanStep) {
                Vector3 shoulder = spine.position + Quaternion.AngleAxis(lean, transform.right) * (upper.position - spine.position);
                if (Vector3.Distance(shoulder, wristGoal) <= arm) return lean;
            }
            return helmMaxLean;
        }

        /// <summary>How straight the arm may get at the helm (a locked elbow looks stiff), and how finely the bend is searched (degrees).</summary>
        const float ArmStretch = 0.96f, LeanStep = 2.5f;

        /// <summary>
        /// Bends her forward from the waist by <paramref name="lean"/> and toward her right hand by <see cref="helmSideLean"/>, legs
        /// straight under the coat. Above the shoulders she takes back <see cref="helmHeadUp"/> of it, mostly in the head, so she
        /// looks ahead over the bow and her neck stays down in her collar.
        /// </summary>
        void Bend(float lean) {
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine), neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(lean, transform.right) * Quaternion.AngleAxis(-helmSideLean, transform.forward) * spine.rotation;
            float lookUp = lean * helmHeadUp;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-lookUp * helmNeckShare, transform.right) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-lookUp * (1f - helmNeckShare), transform.right) * head.rotation;
        }

        /// <summary>
        /// Closes one finger round the grip: in the finger's own slice across the grip, the knuckle-to-joint bone swings until
        /// the joint touches the grip's surface (a finger's width out), and the joint-to-tip bone follows the surface on round:
        /// out and under for the fingers (<paramref name="side"/> 1), in and under for the thumb (-1).
        /// </summary>
        void Wrap((Transform knuckle, Transform joint, Transform tip) finger, Vector3 grip, float side) {
            Vector3 axis = TillerAxis, knuckle = finger.knuckle.position;
            Vector3 centre = grip + axis * Vector3.Dot(knuckle - grip, axis);
            float radius = gripRadius + finger.joint.GetChild(0).lossyScale.x * 0.5f;
            float first = Vector3.Distance(knuckle, finger.joint.position), second = Vector3.Distance(finger.joint.position, finger.tip.position);
            Vector3 joint = AroundTiller(centre, radius, knuckle, first, side);
            finger.knuckle.rotation = Quaternion.FromToRotation(finger.joint.position - knuckle, joint - knuckle) * finger.knuckle.rotation;
            float onRound = Angle(centre, finger.joint.position, side) + 2f * Mathf.Asin(Mathf.Clamp01(second / (2f * radius))) * Mathf.Rad2Deg;
            Vector3 tip = OnTiller(centre, radius, onRound, side);
            finger.joint.rotation = Quaternion.FromToRotation(finger.tip.position - finger.joint.position, tip - finger.joint.position) * finger.joint.rotation;
        }

        /// <summary>A point round the grip's slice at <paramref name="degrees"/> from the top, going out (<paramref name="side"/> 1) or in (-1) and then under.</summary>
        Vector3 OnTiller(Vector3 centre, float radius, float degrees, float side) =>
            centre + (OverTiller * Mathf.Cos(degrees * Mathf.Deg2Rad) + AcrossTiller * (side * Mathf.Sin(degrees * Mathf.Deg2Rad))) * radius;

        /// <summary>How far round the grip's slice <paramref name="point"/> is, in degrees from the top toward out (or in, for <paramref name="side"/> -1).</summary>
        float Angle(Vector3 centre, Vector3 point, float side) {
            Vector3 offset = point - centre;
            return Mathf.Atan2(Vector3.Dot(offset, AcrossTiller * side), Vector3.Dot(offset, OverTiller)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// The point on the grip's slice <paramref name="length"/> from <paramref name="from"/>, further round than it; if the
        /// bone is too short to touch the surface it points straight at the grip's middle.
        /// </summary>
        Vector3 AroundTiller(Vector3 centre, float radius, Vector3 from, float length, float side) {
            float distance = Vector3.Distance(from, centre);
            if (length <= distance - radius || distance < 1e-4f) return from + (centre - from).normalized * length;
            float cos = Mathf.Clamp((distance * distance + radius * radius - length * length) / (2f * distance * radius), -1f, 1f);
            return OnTiller(centre, radius, Angle(centre, from, side) + Mathf.Acos(cos) * Mathf.Rad2Deg, side);
        }

        /// <summary>Names of the hand pieces CH_Authoring.BuildMaraActor builds: each finger is a knuckle with a joint and a tip under it.</summary>
        public const string FingerKnuckle = " finger ", ThumbKnuckle = " thumb", FingerJoint = "Joint", FingerTip = "Tip", PalmSuffix = " palm";
        const string RightFingerPrefix = nameof(HumanBodyBones.RightHand) + FingerKnuckle, RightPalm = nameof(HumanBodyBones.RightHand) + PalmSuffix;
        const string RightThumb = nameof(HumanBodyBones.RightHand) + ThumbKnuckle;
        const string LeftFingerPrefix = nameof(HumanBodyBones.LeftHand) + FingerKnuckle, LeftPalm = nameof(HumanBodyBones.LeftHand) + PalmSuffix;
        const string LeftThumb = nameof(HumanBodyBones.LeftHand) + ThumbKnuckle;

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
