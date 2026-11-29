using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>
    /// Makes the flag's cloth ripple in the wind: a travelling wave across a grid mesh whose hoist edge
    /// stays fixed to the pole and whose fly edge swings the most. The grid is authored by
    /// Ryan/War Valley/Dress Flag; this only moves its vertices along the cloth's normal.
    /// <para>
    /// Purely visual: a headless server never runs it, and an off-screen flag does not pay for it.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WV_FlagCloth : MonoBehaviour {
        [SerializeField, Min(0f), Tooltip("Largest sideways swing at the fly edge, in metres.")]
        float amplitude = 0.38f;
        [SerializeField, Min(0.01f), Tooltip("Length of one ripple along the cloth, in metres.")]
        float wavelength = 3.2f;
        [SerializeField, Min(0f), Tooltip("How fast ripples run from the pole to the fly edge, in metres per second.")]
        float speed = 4.2f;
        [SerializeField, Min(0f), Tooltip("How much the fly edge droops and lifts with each gust, as a share of the swing.")]
        float flutter = 0.35f;

        MeshFilter filter;
        MeshRenderer meshRenderer;
        Mesh mesh;
        Vector3[] rest;
        Vector3[] moved;
        float hoistX;
        float width;
        /// <summary>A per-flag phase, so two flags on screen never wave in lockstep.</summary>
        float phase;

        void Awake() {
            filter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
            if (Application.isBatchMode || filter.sharedMesh == null) {
                enabled = false;
                return;
            }
            // A copy of the authored grid, so every flag moves its own vertices and the asset stays untouched.
            mesh = Instantiate(filter.sharedMesh);
            mesh.name = filter.sharedMesh.name + " (waving)";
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
            if (mesh != null)
                Destroy(mesh);
        }

        void LateUpdate() {
            if (!meshRenderer.isVisible)
                return;
            float time = Time.time + phase;
            float k = 2f * Mathf.PI / wavelength;
            float gust = 1f + flutter * Mathf.Sin(time * 0.9f);
            for (int i = 0; i < rest.Length; i++) {
                Vector3 vertex = rest[i];
                // 0 at the pole, 1 at the fly edge: the hoist is held, the free end swings widest.
                float along = (vertex.x - hoistX) / width;
                float hold = along * along * (3f - 2f * along);
                float wave = Mathf.Sin(k * (vertex.x - hoistX) - time * speed * k + vertex.y * 0.35f);
                vertex.z += wave * amplitude * gust * hold;
                // The fly edge sags a little between gusts, as real cloth does.
                vertex.y -= (gust - 1f + flutter) * 0.12f * hold;
                moved[i] = vertex;
            }
            mesh.vertices = moved;
            mesh.RecalculateNormals();
        }
    }
}
