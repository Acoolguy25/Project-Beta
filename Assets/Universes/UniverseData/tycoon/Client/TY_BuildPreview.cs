using RyanAssets.Characters.Client;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Client {
    /// <summary>
    /// Shows what a buy pad would build: while the local player stands near one of their own pads (the nearest), a see-through
    /// copy of its item hovers on the spot where it will go, tinted in the lane's colour. Without it a pad is
    /// only a name and a price; with it the player sees the Office appear on the back lot before paying.
    /// It also opens the pad's sign from its small price tag into the full card at the same distance, and holds that
    /// card beside the pad on the side away from the player, scaled up with camera distance, so neither the player's
    /// body nor the preview ever covers it.
    /// </summary>
    public sealed class TY_BuildPreview : MonoBehaviour {
        [Tooltip("How close (metres, on the ground plane) the player must be to a pad to see its preview.")]
        [SerializeField, Min(1f)] float showDistance = 7f;
        [Tooltip("Brightness swing of the preview's pulse, as a fraction of its alpha.")]
        [SerializeField, Range(0f, 0.5f)] float pulseDepth = 0.25f;
        [SerializeField, Min(0.1f)] float pulseSpeed = 2.4f;

        [Header("Open sign")]
        [Tooltip("How far (metres) the open sign sits beside its pad, on the side away from the player.")]
        [SerializeField, Min(0f)] float signSideOffset = 3.2f;
        [Tooltip("Height (metres) of the open sign over its pad.")]
        [SerializeField, Min(0f)] float signHeight = 3.2f;
        [Tooltip("Camera distance (metres) up to which the open sign keeps its authored size; farther away it grows to stay readable.")]
        [SerializeField, Min(1f)] float signScaleDistance = 11f;
        [Tooltip("Largest growth of the open sign over its authored size.")]
        [SerializeField, Min(1f)] float signMaxScale = 1.3f;
        [Tooltip("How far (metres, across the screen) the player must cross the pad before the sign swaps sides; stops it flickering.")]
        [SerializeField, Min(0f)] float signSwapMargin = 0.6f;
        [Tooltip("Room (metres) between the top of a preview that stands next to its pad and the open sign over it.")]
        [SerializeField, Min(0f)] float signGhostClearance = 0.8f;

        sealed class Slot {
            public int item = -1;
            public Transform pad;
            public TY_ButtonView view;
            public Vector3 signScale;
            public float signSide = 1f;
            public Bounds ghostBounds;
            public GameObject ghost;
            public Material material;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        const int GhostQueueLead = 10;

        Material template;
        Slot[] slots;

        public void Setup(Material ghostTemplate, int lanes) {
            template = ghostTemplate;
            slots = new Slot[lanes];
            for (int i = 0; i < lanes; i++) slots[i] = new Slot();
        }

        /// <summary>
        /// Points lane <paramref name="lane"/>'s preview at <paramref name="item"/> (-1 for none) on the plot
        /// whose item root is <paramref name="itemRoot"/>, with <paramref name="pad"/> as the thing the player walks to.
        /// </summary>
        public void Set(int lane, int item, GameObject prefab, Transform itemRoot, Transform pad, Color tint) {
            if (slots == null) return;
            Slot slot = slots[lane];
            if (slot.item == item && slot.pad == pad && (item < 0 || slot.ghost != null)) return;
            Clear(slot);
            slot.item = item;
            slot.pad = pad;
            slot.view = pad != null ? pad.GetComponent<TY_ButtonView>() : null;
            if (slot.view != null && slot.view.fullSign != null) slot.signScale = slot.view.fullSign.transform.localScale;
            if (item < 0 || prefab == null || template == null) return;

            TY_Item data = TY_Catalog.Items[item];
            slot.ghost = Instantiate(prefab, itemRoot);
            slot.ghost.name = $"Preview {data.name}";
            slot.ghost.transform.localPosition = data.itemPosition;
            slot.ghost.transform.localRotation = Quaternion.Euler(0f, data.itemYaw, 0f);
            slot.material = new Material(template);
            slot.material.SetColor(BaseColor, new Color(tint.r, tint.g, tint.b, 0.4f));
            slot.material.SetColor(EmissionColor, tint * 0.5f);
            // Drawn before every other see-through thing, so the pad's open sign always reads on top of it.
            slot.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - GhostQueueLead;
            Hologram(slot.ghost, slot.material);
            slot.ghostBounds = WorldBounds(slot.ghost);
            slot.ghost.SetActive(false);
        }

        /// <summary>Drops lane <paramref name="lane"/>'s preview if it belongs to <paramref name="pad"/> (the plot stopped being the player's).</summary>
        public void Release(int lane, Transform pad) {
            if (slots != null && slots[lane].pad == pad) Clear(slots[lane]);
        }

        public void Clear() {
            if (slots != null) foreach (Slot slot in slots) Clear(slot);
        }

        void Update() {
            if (slots == null) return;
            Transform player = LocalPlayer.Character != null ? LocalPlayer.Character.transform : null;
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseDepth;
            // Only the nearest pad in reach opens up: pads sit a few metres apart, so several would overlap.
            Slot nearest = null;
            float best = showDistance * showDistance;
            if (player != null)
                foreach (Slot slot in slots) {
                    if (slot.pad == null) continue;
                    float distance = Flat(player.position - slot.pad.position).sqrMagnitude;
                    if (distance < best) { best = distance; nearest = slot; }
                }
            foreach (Slot slot in slots) {
                bool near = slot == nearest;
                // The pad's sign opens into its full card at the same distance the preview appears.
                if (slot.view != null) {
                    slot.view.SetNear(near);
                    if (near) PlaceSign(slot, player);
                }
                if (slot.ghost == null) continue;
                if (slot.ghost.activeSelf != near) slot.ghost.SetActive(near);
                if (!near) continue;
                Color color = slot.material.GetColor(BaseColor);
                color.a = 0.4f * pulse;
                slot.material.SetColor(BaseColor, color);
            }
        }

        void OnDestroy() => Clear();

        /// <summary>
        /// Holds the nearest pad's open sign beside the pad, as the camera sees it: on the side away from the player, or
        /// from the preview when that stands right by the pad (a landmark's), and then above the preview's top.
        /// </summary>
        void PlaceSign(Slot slot, Transform player) {
            Camera view = Camera.main;
            if (view == null || slot.view.fullSign == null) return;
            Transform sign = slot.view.fullSign.transform;
            Vector3 right = Flat(view.transform.right).normalized;
            float height = signHeight;
            Vector3 avoid = player.position;
            if (slot.ghostBounds.size != Vector3.zero
                && Flat(slot.ghostBounds.center - slot.pad.position).magnitude < signSideOffset + slot.ghostBounds.extents.magnitude) {
                avoid = slot.ghostBounds.center;
                height = Mathf.Max(height, slot.ghostBounds.max.y - slot.pad.position.y + signGhostClearance);
            }
            float across = Vector3.Dot(Flat(slot.pad.position - avoid), right);
            if (Mathf.Abs(across) > signSwapMargin) slot.signSide = Mathf.Sign(across);
            sign.position = slot.pad.position + Vector3.up * height + right * (slot.signSide * signSideOffset);
            float grow = Mathf.Clamp(Vector3.Distance(view.transform.position, sign.position) / signScaleDistance, 1f, signMaxScale);
            sign.localScale = slot.signScale * grow;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static Bounds WorldBounds(GameObject root) {
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>()) {
                if (!renderer.enabled) continue;
                if (any) bounds.Encapsulate(renderer.bounds); else { bounds = renderer.bounds; any = true; }
            }
            return bounds;
        }

        static void Clear(Slot slot) {
            if (slot.ghost != null) Destroy(slot.ghost);
            if (slot.material != null) Destroy(slot.material);
            if (slot.view != null) slot.view.SetNear(false);
            slot.view = null;
            slot.ghost = null;
            slot.ghostBounds = default;
            slot.material = null;
            slot.item = -1;
        }

        /// <summary>Turns a built item into a see-through copy: one material, no lights, signs, labels or shadows.</summary>
        static void Hologram(GameObject ghost, Material material) {
            foreach (Light light in ghost.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (TMP_Text label in ghost.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
            foreach (SpriteRenderer sign in ghost.GetComponentsInChildren<SpriteRenderer>(true)) sign.gameObject.SetActive(false);
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>(true)) {
                if (renderer is ParticleSystemRenderer) { renderer.enabled = false; continue; }
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
        }
    }
}
