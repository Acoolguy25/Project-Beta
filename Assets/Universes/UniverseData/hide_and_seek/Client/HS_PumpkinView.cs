using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>
    /// One glowing pumpkin of the pumpkin hunt as every client sees it: it pops up when it lights, bobs and
    /// turns slowly, its halo breathes like a candle, and it shrinks away when someone takes it or the round
    /// ends. Built by <c>HS_Authoring</c> as the Pumpkin prefab (<see cref="HS_Map.pumpkinPrefab"/>);
    /// <see cref="HS_ClientController"/> places and removes it. The Gold Rush's gold pumpkin is the same prefab
    /// made bigger and gold (<see cref="MakeGolden"/>), and it chimes so players can find it by ear.
    /// </summary>
    public sealed class HS_PumpkinView : MonoBehaviour {
        [Tooltip("The jack-o'-lantern model (bobs and turns).")]
        [SerializeField] Transform body;
        [Tooltip("The soft additive halo around it (breathes).")]
        [SerializeField] Renderer halo;
        [Header("Motion")]
        [SerializeField, Min(0.05f)] float popSeconds = 0.35f;
        [SerializeField, Min(0.05f)] float shrinkSeconds = 0.3f;
        [SerializeField, Min(0f)] float bobHeight = 0.5f;
        [SerializeField, Min(0.1f)] float bobSeconds = 2.2f;
        [Tooltip("Degrees per second the pumpkin turns.")]
        [SerializeField] float spinSpeed = 40f;
        [Tooltip("The halo's brightness swings between this share of its authored colour and full (it is additive).")]
        [SerializeField, Range(0f, 1f)] float haloLow = 0.55f;
        [SerializeField, Min(0.1f)] float haloSeconds = 0.9f;
        [Header("Gold Rush")]
        [Tooltip("The gold pumpkin's size relative to an ordinary one.")]
        [SerializeField, Min(0.1f)] float goldenScale = 2f;
        [Tooltip("How gold the model and its beam turn (0 is plain white metal, 1 the full gold colour).")]
        [SerializeField, Range(0f, 1f)] float goldenTint = 1f;
        [Tooltip("The gold halo's brightness relative to an ordinary one's (additive, and gold reads brighter than orange, so keep it under 1).")]
        [SerializeField, Min(0f)] float goldenHaloBoost = 0.7f;
        [Tooltip("The gold material's shine (URP Lit metallic and smoothness).")]
        [SerializeField, Range(0f, 1f)] float goldenMetallic = 0.4f;
        [SerializeField, Range(0f, 1f)] float goldenSmoothness = 0.75f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Vector3 bodyPosition;
        Color haloColor;
        float bornAt, endedAt = -1f, phase, size = 1f;
        SfxSound chime;
        float chimeEvery, nextChimeAt;

        public int Id { get; private set; }
        public bool Ending => endedAt >= 0f;
        public bool Golden { get; private set; }

        void Awake() {
            if (body != null) bodyPosition = body.localPosition;
            if (halo != null) haloColor = halo.sharedMaterial.GetColor(BaseColor);
        }

        /// <summary>Lights pumpkin <paramref name="id"/> at <paramref name="position"/> (feet level).</summary>
        public void Place(int id, Vector3 position) {
            Id = id;
            transform.position = position;
            bornAt = Time.unscaledTime;
            endedAt = -1f;
            // Each pumpkin bobs out of step with the others.
            phase = Mathf.Repeat(id * 0.37f, 1f);
            transform.localScale = Vector3.zero;
        }

        /// <summary>
        /// Turns this pumpkin into the Gold Rush prize: bigger, shiny <paramref name="gold"/> with a gold halo,
        /// and playing <paramref name="chimeSound"/> where it stands every <paramref name="chimeSeconds"/>.
        /// </summary>
        public void MakeGolden(Color gold, SfxSound chimeSound, float chimeSeconds) {
            Golden = true;
            size = goldenScale;
            // Same brightness as the authored halo, shifted to gold, so the bigger halo glows without swallowing the model.
            float level = Mathf.Max(haloColor.r, haloColor.g, haloColor.b) * goldenHaloBoost;
            haloColor = new Color(gold.r * level, gold.g * level, gold.b * level, haloColor.a);
            // Gold all over: the model and the marker beam get a plain shiny gold copy of their material (a tint on the
            // orange texture only reads as a deeper orange). The halo keeps its own material, recoloured each frame.
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) {
                if (part == halo || part.sharedMaterial == null) continue;
                part.sharedMaterial = GoldMaterial(part.sharedMaterial, Color.Lerp(Color.white, gold, goldenTint), goldenMetallic, goldenSmoothness);
            }
            chime = chimeSound;
            chimeEvery = Mathf.Max(0.5f, chimeSeconds);
            nextChimeAt = Time.unscaledTime + chimeEvery;
        }

        static readonly System.Collections.Generic.Dictionary<Material, Material> goldCopies = new();
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), Metallic = Shader.PropertyToID("_Metallic"), Smoothness = Shader.PropertyToID("_Smoothness"),
            EmissionColor = Shader.PropertyToID("_EmissionColor");

        /// <summary>Forgets the gold copies when play starts again (domain reload may be off in the Editor).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGoldCopies() => goldCopies.Clear();

        /// <summary>A gold copy of <paramref name="source"/>, made once per source material and shared by every gold pumpkin.</summary>
        static Material GoldMaterial(Material source, Color gold, float metallic, float smoothness) {
            if (goldCopies.TryGetValue(source, out Material copy) && copy != null) return copy;
            copy = new Material(source) { name = source.name + " (Gold)" };
            if (copy.HasProperty(BaseMap)) copy.SetTexture(BaseMap, null);
            if (copy.HasProperty(BaseColor)) copy.SetColor(BaseColor, new Color(gold.r, gold.g, gold.b, source.GetColor(BaseColor).a));
            if (copy.HasProperty(EmissionColor)) {
                Color glow = source.GetColor(EmissionColor);
                float level = Mathf.Max(glow.r, glow.g, glow.b);
                copy.SetColor(EmissionColor, new Color(gold.r * level, gold.g * level, gold.b * level, glow.a));
            }
            if (copy.HasProperty(Metallic)) copy.SetFloat(Metallic, metallic);
            if (copy.HasProperty(Smoothness)) copy.SetFloat(Smoothness, smoothness);
            goldCopies[source] = copy;
            return copy;
        }

        /// <summary>Taken or put out: a short shrink, then it removes itself.</summary>
        public void End() {
            if (endedAt < 0f) endedAt = Time.unscaledTime;
        }

        void Update() {
            float now = Time.unscaledTime;
            float scale = EaseOutBack(Mathf.Clamp01((now - bornAt) / popSeconds));
            if (endedAt >= 0f) {
                float t = (now - endedAt) / shrinkSeconds;
                if (t >= 1f) {
                    Destroy(gameObject);
                    return;
                }
                scale *= 1f - t * t;
            }
            transform.localScale = Vector3.one * (scale * size);
            if (chime != null && endedAt < 0f && now >= nextChimeAt) {
                nextChimeAt = now + chimeEvery;
                GameSfx.PlayAt(chime, transform.position);
            }
            if (body != null) {
                float bob = Mathf.Sin((now / bobSeconds + phase) * Mathf.PI * 2f) * 0.5f + 0.5f;
                body.localPosition = bodyPosition + Vector3.up * bob * bobHeight;
                body.localRotation = Quaternion.Euler(0f, (now + phase * 10f) * spinSpeed, 0f);
            }
            if (halo != null) {
                block ??= new MaterialPropertyBlock();
                float k = Mathf.Lerp(haloLow, 1f, Mathf.Sin((now / haloSeconds + phase) * Mathf.PI * 2f) * 0.5f + 0.5f);
                block.SetColor(BaseColor, new Color(haloColor.r * k, haloColor.g * k, haloColor.b * k, haloColor.a));
                halo.SetPropertyBlock(block);
            }
        }

        static float EaseOutBack(float t) {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
