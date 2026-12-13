using UnityEngine;

namespace RyanAssets.Platformer {
    /// <summary>
    /// Makes a flag or banner ripple in the wind: a travelling wave across a grid mesh whose hoist edge (its lowest
    /// local x) stays fixed to the pole while the fly edge swings the most. Only vertices move, along the cloth's local
    /// z, on a private copy of the mesh, so the shared asset stays untouched.
    /// <para>
    /// Purely visual: it switches itself off in batch mode (a headless server), and an off-screen cloth costs nothing.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ClothRipple : MonoBehaviour {
        [SerializeField, Min(0f), Tooltip("Largest sideways swing at the fly edge, in metres.")]
        float amplitude = 0.14f;
        [SerializeField, Min(0.01f), Tooltip("Length of one ripple along the cloth, in metres.")]
        float wavelength = 1.1f;
        [SerializeField, Min(0f), Tooltip("How fast ripples run from the pole to the fly edge, in metres per second.")]
        float speed = 1.6f;
        [SerializeField, Min(0f), Tooltip("How much the swing grows and fades with each gust, as a share of it.")]
        float flutter = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("Share of the swing that also lifts and drops the cloth, so the ripple reads from straight in front too.")]
        float lift = 0.3f;

        MeshFilter filter;
        MeshRenderer meshRenderer;
        Mesh mesh;
        Vector3[] rest, moved;
        float hoistX, width;
        /// <summary>A per-cloth phase, so two flags on screen never wave in lockstep.</summary>
        float phase;

        void Awake() {
            filter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
            if (Application.isBatchMode || filter.sharedMesh == null) {
                enabled = false;
                return;
            }
            mesh = Instantiate(filter.sharedMesh);
            mesh.name = filter.sharedMesh.name + " (rippling)";
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            rest = mesh.vertices;
            moved = new Vector3[rest.Length];
            Bounds bounds = mesh.bounds;
            hoistX = bounds.min.x;
            width = Mathf.Max(0.01f, bounds.size.x);
            phase = Random.value * 10f;
        }

        void OnDestroy() {
            if (mesh != null) Destroy(mesh);
        }

        void LateUpdate() {
            if (!meshRenderer.isVisible) return;
            float time = Time.time + phase;
            float k = 2f * Mathf.PI / wavelength;
            float gust = 1f + flutter * Mathf.Sin(time * 0.9f);
            for (int i = 0; i < rest.Length; i++) {
                Vector3 vertex = rest[i];
                // 0 at the pole, 1 at the fly edge: the hoist is held, the free end swings widest.
                float along = (vertex.x - hoistX) / width;
                float hold = along * along * (3f - 2f * along);
                float phaseHere = k * (vertex.x - hoistX) - time * speed * k + vertex.y * 0.35f;
                vertex.z += Mathf.Sin(phaseHere) * amplitude * gust * hold;
                // A quarter-wave behind, so the fly edge traces a loop instead of sliding straight up and down.
                vertex.y += Mathf.Cos(phaseHere) * amplitude * lift * gust * hold;
                moved[i] = vertex;
            }
            mesh.vertices = moved;
            mesh.RecalculateNormals();
        }
    }
}
