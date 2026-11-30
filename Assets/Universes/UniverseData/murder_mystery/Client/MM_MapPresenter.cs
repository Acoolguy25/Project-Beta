using System;
using RyanAssets.Client.ClientUI.Vote;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Client {
    /// <summary>
    /// How the client marks a new map: its name across the screen, on a dark backdrop that hides the old map
    /// going away (characters wait there until the round spawns them), and a whoosh. The time on screen is
    /// <see cref="MM_Maps.TitleSeconds"/>, which the server waits too.
    /// </summary>
    [Serializable]
    public sealed class MM_MapTitleSettings {
        [Tooltip("The map's name, shown across the middle of the screen when the round moves to a new map.")]
        public Color color = new(1f, 0.86f, 0.55f);
        [Tooltip("The name's size as a share of the screen-text's largest size (the countdown's). One fixed size, so every map's name reads the same; a long name still shrinks to fit.")]
        [Range(0.2f, 2f)] public float scale = 0.55f;
        [Tooltip("The map's one-line pitch under its name.")]
        public Color pitchColor = new(0.847f, 0.824f, 0.769f);
        [Tooltip("The pitch's size as a share of the name's.")]
        [Range(0.1f, 1f)] public float pitchScale = 0.24f;
        [Tooltip("The backdrop behind the name: held while the name shows, then faded out as the round starts.")]
        public Color backdrop = new(0.02f, 0.02f, 0.04f, 1f);
        [Tooltip("How long the backdrop takes to fade out at the end of the title (seconds).")]
        [Min(0.05f)] public float backdropFadeSeconds = 0.6f;
        [Range(0f, 1f)] public float whooshVolume = 0.6f;
    }

    /// <summary>
    /// Follows the server's map (<see cref="MM_MapBroadcast"/>, and the map in every state broadcast in case
    /// that one was missed): shows its root in the scene and names it on screen when it changes. It also
    /// gives the map vote its pictures (each <see cref="MM_MapSite.preview"/>).
    /// </summary>
    public sealed class MM_MapPresenter : IDisposable {
        readonly MM_MapTitleSettings title;

        public MM_MapPresenter(MM_MapTitleSettings title) {
            this.title = title ?? new MM_MapTitleSettings();
            MM_MapSite.Shown += OnShown;
            Sprite[] previews = new Sprite[MM_Maps.Count];
            for (int i = 0; i < previews.Length; i++) {
                previews[i] = MM_MapSite.Find((MM_MapId)i) is { } site ? site.preview : null;
                // A missing picture leaves a blank card on the map vote: say which map and how to fix it.
                if (previews[i] == null)
                    Debug.LogError($"[MM] No vote picture for the {(MM_MapId)i} map: run Ryan > Murder Mystery > Render Map Previews in the start scene.");
            }
            ClientVote.RegisterImages(MM_Maps.VoteImageSet, previews);
        }

        public void Dispose() {
            MM_MapSite.Shown -= OnShown;
            ClientVote.UnregisterImages(MM_Maps.VoteImageSet);
        }

        /// <summary>Shows <paramref name="map"/> unless it is already the one in the scene.</summary>
        public void Follow(MM_MapId map) {
            if (map != MM_MapSite.Current || MM_MapSite.Find(map) is { gameObject: { activeSelf: false } })
                MM_MapSite.Show(map);
        }

        /// <summary>
        /// The title clears this much before the server's wait ends, so it has fully gone (fade included) by the
        /// time the role card arrives, even when this client heard about the map a little late.
        /// </summary>
        const float TitleClearLeadSeconds = 0.6f;

        void OnShown(MM_MapId map) {
            float seconds = Mathf.Max(title.backdropFadeSeconds, MM_Maps.TitleSeconds - TitleClearLeadSeconds);
            float hold = Mathf.Max(0f, seconds - title.backdropFadeSeconds);
            ScreenFx.Flash(title.backdrop, title.backdropFadeSeconds, hold);
            ScreenFx.ShowText(TitleText(MM_Maps.Info(map)), title.color, seconds, title.scale);
            GameSfx.Play(SfxCue.Whoosh, title.whooshVolume);
        }

        /// <summary>The name, and under it the map's pitch in a smaller, quieter line.</summary>
        string TitleText(MM_MapInfo info) {
            if (string.IsNullOrEmpty(info.pitch))
                return info.name.ToUpperInvariant();
            int percent = Mathf.RoundToInt(title.pitchScale * 100f);
            return $"{info.name.ToUpperInvariant()}\n<size={percent}%><color=#{ColorUtility.ToHtmlStringRGB(title.pitchColor)}>{info.pitch}</color></size>";
        }
    }
}
