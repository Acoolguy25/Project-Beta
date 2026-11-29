using TMPro;
using UnityEngine;

namespace Universes.UniverseData.obby {
    /// <summary>
    /// The look of a "?" block: gold with question marks while the local player can still bump it, a plain
    /// spent block once they have, with a little hop when bumped. Presentation only; the server decides
    /// bumps and power-ups. Lives in the shared assembly because the prefab is also built on the server.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OB_PowerBlock : MonoBehaviour {
        [Tooltip("The drawn block (body and marks) that hops when bumped; the solid collider stays on the root.")]
        public Transform visual;
        public Renderer body;
        [Tooltip("Body material while the block can be bumped, and once it is spent.")]
        public Material freshMaterial, usedMaterial;
        [Tooltip("The question marks, hidden once the block is spent.")]
        public GameObject[] marks;

        [Header("Behind the top HUD")]
        [Tooltip("Transparent body a fresh block fades to while it sits behind the top HUD (the clock and coin pills), " +
                 "where the chase camera puts it whenever the racer stands under it. Its colour's alpha is the faded opacity.")]
        public Material ghostMaterial;
        [Tooltip("Viewport height (0 bottom, 1 top) above which the block's top counts as behind the top HUD.")]
        [Range(0.5f, 1f)] public float hudBandBottom = 0.8f;
        [Tooltip("How far (viewport height) the block's top must drop back below the band before it turns solid again, so it " +
                 "does not flicker at the edge.")]
        [Range(0f, 0.2f)] public float hudBandHysteresis = 0.04f;
        [Tooltip("Viewport width share, centred, that the top HUD covers; a block overlapping it by any amount counts.")]
        [Range(0f, 1f)] public float hudBandWidth = 0.32f;
        [Min(0.01f)] public float ghostFadeSeconds = 0.25f;
        [Min(0f)] public float bumpHeight = 0.45f;
        [Min(0.01f)] public float bumpSeconds = 0.28f;
        [Tooltip("Degrees per second the fresh block idly turns, so it catches the eye.")]
        public float idleSpin = 40f;

        public OB_PowerUp Power { get; private set; }
        public bool Used { get; private set; }

        float bumpedAt = float.NegativeInfinity;
        Vector3 rest;
        // 0 solid, 1 fully faded to the ghost look.
        float ghostAmount;
        bool behindHud;
        MaterialPropertyBlock ghostBlock;
        TMP_Text[] markTexts;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void Configure(OB_PowerUp power) {
            Power = power;
            SetUsed(false, false);
        }

        void Awake() {
            if (visual != null) rest = visual.localPosition;
        }

        /// <summary>Shows the block fresh or spent; <paramref name="bump"/> plays the hop (the local player just hit it).</summary>
        public void SetUsed(bool used, bool bump) {
            if (bump) bumpedAt = Time.time;
            Used = used;
            ApplyLook();
        }

        /// <summary>
        /// Body material and marks for the current state: spent (plain, no marks), fresh, or fresh and faded part or all of
        /// the way to the ghost look behind the HUD. The marks fade with the body, so a faded block still reads as "?".
        /// </summary>
        void ApplyLook() {
            if (marks != null)
                foreach (var mark in marks)
                    if (mark != null) mark.SetActive(!Used);
            bool faded = !Used && ghostMaterial != null && ghostAmount > 0f;
            Material material = Used ? usedMaterial : faded ? ghostMaterial : freshMaterial;
            if (body != null && material != null && body.sharedMaterial != material) body.sharedMaterial = material;
            if (body == null || ghostMaterial == null) return;
            Color ghost = ghostMaterial.GetColor(BaseColor);
            float alpha = faded ? Mathf.Lerp(1f, ghost.a, ghostAmount) : 1f;
            if (faded) {
                ghostBlock ??= new MaterialPropertyBlock();
                ghost.a = alpha;
                ghostBlock.SetColor(BaseColor, ghost);
                body.SetPropertyBlock(ghostBlock);
            } else {
                body.SetPropertyBlock(null);
            }
            markTexts ??= GetComponentsInChildren<TMP_Text>(true);
            foreach (var text in markTexts) text.alpha = alpha;
        }

#if !UNITY_SERVER
        void Update() {
            if (visual == null) return;
            float t = (Time.time - bumpedAt) / bumpSeconds;
            float hop = t is >= 0f and < 1f ? bumpHeight * Mathf.Sin(t * Mathf.PI) : 0f;
            visual.localPosition = rest + Vector3.up * hop;
            if (!Used && idleSpin != 0f) visual.localRotation = Quaternion.Euler(0f, Time.time * idleSpin % 360f, 0f);
            behindHud = BehindTopHud(behindHud ? hudBandBottom - hudBandHysteresis : hudBandBottom);
            float target = behindHud && !Used ? 1f : 0f;
            if (ghostAmount != target) {
                ghostAmount = Mathf.MoveTowards(ghostAmount, target, Time.deltaTime / ghostFadeSeconds);
                ApplyLook();
            }
            if (ghostAmount > 0f && !Used) HideMarksFacingAway();
        }

        /// <summary>Through the see-through body the far faces' marks would show mirrored, so only the near faces keep theirs.</summary>
        void HideMarksFacingAway() {
            Camera cam = Camera.main;
            if (cam == null || marks == null) return;
            foreach (var mark in marks) {
                if (mark == null) continue;
                // A mark's text sits on its face's -z side, facing out along -forward.
                Vector3 outward = -mark.transform.forward;
                mark.SetActive(Vector3.Dot(outward, cam.transform.position - mark.transform.position) > 0f);
            }
        }

        bool BehindTopHud(float bandBottom) {
            Camera cam = Camera.main;
            if (cam == null) return false;
            // The spinning cube reaches at most half its diagonal sideways; any of it inside the band counts.
            float reach = transform.lossyScale.x * 0.71f;
            Vector3 top = cam.WorldToViewportPoint(visual.position + Vector3.up * (transform.lossyScale.y * 0.5f));
            float halfWidth = Mathf.Abs(cam.WorldToViewportPoint(visual.position + cam.transform.right * reach).x -
                                        cam.WorldToViewportPoint(visual.position).x);
            return top.z > 0f && top.y > bandBottom && Mathf.Abs(top.x - 0.5f) < hudBandWidth * 0.5f + halfWidth;
        }
#endif
    }
}
