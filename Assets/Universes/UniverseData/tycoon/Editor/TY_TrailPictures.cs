#if !UNITY_SERVER
using UnityEngine;

namespace Universes.UniverseData.tycoon.Editor {
    /// <summary>
    /// Draws each trail as a small picture for its shop card: a swoosh in the trail's colour, thin and faint at its tail,
    /// bright at its head, with a few sparkles (the party trail scatters confetti instead). One running-figure glyph
    /// tinted eight ways read as placeholder art. Drawn in 2D, so the pictures come out the same on every rebuild.
    /// </summary>
    static class TY_TrailPictures {
        const int Size = 160, Supersample = 3;
        /// <summary>Where the swoosh starts (tail) and ends (head) across the picture, in pixels.</summary>
        const float TailX = 22f, HeadX = 132f;
        /// <summary>Radius (pixels) of the bright spark at the head.</summary>
        const float HeadRadius = 13f;
        const int Sparkles = 7;
        static readonly Color[] Confetti = {
            new(1f, 0.42f, 0.48f), new(0.3f, 0.71f, 1f), new(0.24f, 0.86f, 0.52f), new(1f, 0.84f, 0.29f), new(0.73f, 0.55f, 1f),
        };

        public static void DrawAll() {
            foreach (TY_Trail trail in TY_Cosmetics.Trails)
                // "None" gets a picture too (a quiet "no" sign), so its card's name sits on the same line as every other card's.
                TY_BrickPictures.Save(TY_Shop.PictureOf(trail), trail.tint.a > 0f ? Draw(trail) : DrawNone());
        }

        /// <summary>Colour of the "None" card's sign: the cards' muted grey, so it reads as an option, not a trail.</summary>
        static readonly Color NoneColor = new(0.62f, 0.66f, 0.74f);

        /// <summary>"No trail": a thin ring crossed by one diagonal, centred where the swooshes are.</summary>
        static Texture2D DrawNone() {
            const float radius = 34f, stroke = 4.5f;
            var centre = new Vector2(Size * 0.5f, Size * 0.5f);
            Vector2 diagonal = new Vector2(1f, -1f).normalized;
            return Rasterize(at => {
                Vector2 d = at - centre;
                bool ring = Mathf.Abs(d.magnitude - radius) < stroke * 0.5f;
                bool slash = d.magnitude < radius && Mathf.Abs(d.x * diagonal.y - d.y * diagonal.x) < stroke * 0.5f;
                return ring || slash ? NoneColor : Color.clear;
            });
        }

        /// <summary>Height of the swoosh's centre line at <paramref name="t"/> (0 tail, 1 head): a rising, gently waving arc.</summary>
        static float CentreY(float t) => 46f + 64f * t + 14f * Mathf.Sin(t * Mathf.PI * 1.6f);

        static Texture2D Draw(in TY_Trail trail) {
            bool party = trail.style == TY_TrailStyle.Confetti;
            Color tint = trail.tint;
            return Rasterize(at => Sample(at, tint, party));
        }

        /// <summary>A supersampled picture of <paramref name="sample"/> (the colour at a point in pixels).</summary>
        static Texture2D Rasterize(System.Func<Vector2, Color> sample) {
            var pixels = new Color[Size * Size];
            int n = Supersample * Supersample;
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++) {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < Supersample; sy++)
                        for (int sx = 0; sx < Supersample; sx++) {
                            Color c = sample(new Vector2(px + (sx + 0.5f) / Supersample, py + (sy + 0.5f) / Supersample));
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    pixels[py * Size + px] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / n) : Color.clear;
                }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>The colour at one sample point: sparkles (or confetti) over the head spark over the swoosh.</summary>
        static Color Sample(Vector2 at, Color tint, bool party) {
            for (int i = 0; i < Sparkles; i++) {
                float t = 0.08f + 0.13f * i;
                float side = (i % 2 == 0 ? 1f : -1f) * (10f + 6f * (i % 3));
                Vector2 d = at - new Vector2(Mathf.Lerp(TailX, HeadX, t), CentreY(t) + side);
                if (party) {
                    Vector2 r = Quaternion.Euler(0f, 0f, 35f * i) * d;
                    if (Mathf.Abs(r.x) < 5f && Mathf.Abs(r.y) < 2.6f) return Confetti[i % Confetti.Length];
                } else {
                    // A four-pointed star: thin along both axes, growing towards the head.
                    float star = 3f + 3f * t;
                    if (Mathf.Abs(d.x) * Mathf.Abs(d.y) < star * 0.6f && Mathf.Abs(d.x) + Mathf.Abs(d.y) < star * 1.6f)
                        return Color.Lerp(tint, Color.white, 0.6f);
                }
            }
            float toHead = Vector2.Distance(at, new Vector2(HeadX, CentreY(1f)));
            if (toHead < HeadRadius) return Color.Lerp(tint, Color.white, (1f - toHead / HeadRadius) * 0.85f);
            if (at.x < TailX || at.x > HeadX) return Color.clear;
            float tt = (at.x - TailX) / (HeadX - TailX);
            float half = 2f + 9f * tt;
            float off = Mathf.Abs(at.y - CentreY(tt));
            if (off > half) return Color.clear;
            Color body = party ? Confetti[Mathf.Min(Confetti.Length - 1, (int)(tt * Confetti.Length))] : tint;
            Color c = Color.Lerp(body, Color.white, (1f - off / half) * 0.45f);
            c.a = 0.2f + 0.8f * tt;
            return c;
        }
    }
}
#endif
