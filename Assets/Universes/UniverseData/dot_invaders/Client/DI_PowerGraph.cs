using UnityEngine;
using UnityEngine.UI;
#if !UNITY_SERVER
using System;
#endif

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// A stacked area chart of every team's power share over a match (<see cref="DI_PowerHistory"/>): one band
    /// per team in its colour, the viewer's own team at the bottom and brighter, with thin dark seams between
    /// bands. A UI graphic in the timeline card (DI_Authoring); it only redraws when given new data.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DI_PowerGraph : MaskableGraphic {
#if !UNITY_SERVER
        [Tooltip("Brightness of other teams' bands; your own band is drawn at full colour.")]
        [SerializeField, Range(0f, 1f)] float otherTeamAlpha = 0.55f;
        [Tooltip("Dark line between bands, in pixels.")]
        [SerializeField, Min(0f)] float seamWidth = 1.5f;
        [SerializeField] Color seamColor = new(0.04f, 0.05f, 0.08f, 0.9f);
        [Tooltip("Height in pixels of the bright edge drawn on top of your own band.")]
        [SerializeField, Min(0f)] float ownEdgeWidth = 2.5f;

        DI_PowerHistory history;
        Func<int, Color> teamColor;
        int ownTeam = -1;
        // Band order: your team first (bottom), then the others in the order they were seen.
        int[] order = Array.Empty<int>();

        public void SetData(DI_PowerHistory data, int yourTeam, Func<int, Color> colorOf) {
            history = data;
            ownTeam = yourTeam;
            teamColor = colorOf;
            int count = data != null ? data.Teams.Count : 0;
            order = new int[count];
            int next = 0, own = -1;
            for (int i = 0; i < count; i++)
                if (data.Teams[i] == yourTeam)
                    own = i;
            if (own >= 0)
                order[next++] = own;
            for (int i = 0; i < count; i++)
                if (i != own)
                    order[next++] = i;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            if (history == null || history.Count < 2 || teamColor == null || history.Duration <= 0f)
                return;
            Rect rect = GetPixelAdjustedRect();
            int samples = history.Count;
            var lower = new float[samples];
            // Fills first, then every seam on top: drawn in one pass, the next band covered half of each seam.
            var tops = new float[order.Length][];
            for (int k = 0; k < order.Length; k++) {
                int teamIndex = order[k];
                Color fill = teamColor(history.Teams[teamIndex]);
                fill.a = history.Teams[teamIndex] == ownTeam ? 1f : otherTeamAlpha;
                tops[k] = new float[samples];
                for (int s = 0; s < samples; s++)
                    tops[k][s] = lower[s] + history.ShareAt(s, teamIndex);
                for (int s = 0; s + 1 < samples; s++)
                    Quad(mesh, X(rect, s), Y(rect, lower[s]), X(rect, s + 1), Y(rect, lower[s + 1]), Y(rect, tops[k][s + 1]), Y(rect, tops[k][s]), fill);
                Array.Copy(tops[k], lower, samples);
            }
            // The own band's bright edge goes last, so no seam crosses it.
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < order.Length; k++) {
                    bool own = history.Teams[order[k]] == ownTeam;
                    if (own != (pass == 1))
                        continue;
                    float edge = own ? ownEdgeWidth : seamWidth;
                    if (edge <= 0f)
                        continue;
                    Color fill = teamColor(history.Teams[order[k]]);
                    Color edgeColor = own ? Color.Lerp(fill, Color.white, 0.6f) : seamColor;
                    for (int s = 0; s + 1 < samples; s++) {
                        float t0 = tops[k][s], t1 = tops[k][s + 1];
                        if (t0 >= 0.999f && t1 >= 0.999f)
                            continue;
                        // Mitred: each joint's thickness follows the slope on both sides of it, so steep
                        // stretches keep the line's width and neighbouring pieces meet without steps.
                        float h0 = EdgeHalfHeight(rect, s, tops[k], edge), h1 = EdgeHalfHeight(rect, s + 1, tops[k], edge);
                        Quad(mesh, X(rect, s), Y(rect, t0) - h0, X(rect, s + 1), Y(rect, t1) - h1, Y(rect, t1) + h1, Y(rect, t0) + h0, edgeColor);
                    }
                }
        }

        /// <summary>Half the vertical height a line of <paramref name="width"/> pixels needs at a joint of <paramref name="top"/>.</summary>
        float EdgeHalfHeight(Rect rect, int sample, float[] top, float width) {
            int before = Mathf.Max(0, sample - 1), after = Mathf.Min(top.Length - 1, sample + 1);
            float dx = X(rect, after) - X(rect, before);
            float dy = Y(rect, top[after]) - Y(rect, top[before]);
            float slope = dx > 0.01f ? dy / dx : 0f;
            return width * 0.5f * Mathf.Min(Mathf.Sqrt(1f + slope * slope), 4f);
        }

        float X(Rect rect, int sample) => rect.xMin + rect.width * Mathf.Clamp01(history.TimeAt(sample) / history.Duration);

        static float Y(Rect rect, float share) => rect.yMin + rect.height * Mathf.Clamp01(share);

        /// <summary>A four-sided strip between two x positions: bottom edge (y0, y1), top edge (y2 at x1, y3 at x0).</summary>
        static void Quad(VertexHelper mesh, float x0, float bottom0, float x1, float bottom1, float top1, float top0, Color color) {
            int start = mesh.currentVertCount;
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = new Vector3(x0, bottom0);
            mesh.AddVert(vertex);
            vertex.position = new Vector3(x1, bottom1);
            mesh.AddVert(vertex);
            vertex.position = new Vector3(x1, top1);
            mesh.AddVert(vertex);
            vertex.position = new Vector3(x0, top0);
            mesh.AddVert(vertex);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
#endif
    }
}
